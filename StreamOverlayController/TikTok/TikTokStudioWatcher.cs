namespace StreamOverlayController;

public sealed class TikTokStudioWatcher : IDisposable
{
    private const string PrimaryMarker = "received IMMsgAccessControl msg";
    private const string ImAccessControlMarker = "\"WebcastAccessControlMessage\":";
    private const string SuspendedMarker = "[end live]: room suspended";
    private const int PollIntervalMs = 2000;
    private const int AlertCooldownSeconds = 60;

    private static readonly Regex ImAccessControlRegex =
        new("\"WebcastAccessControlMessage\"\\s*:\\s*([1-9]\\d*)", RegexOptions.Compiled);

    private readonly string _logDir;
    private readonly Action<string, string>? _onRawMatch; // category, line
    private readonly object _lock = new();

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private string? _activeFile;
    private long _offset;
    private string _partialTail = "";
    private bool _hasAttachedOnce;
    private DateTime _lastAlertAtUtc = DateTime.MinValue;
    private bool _disposed;

    public string LogDirectory => _logDir;

    /// <summary>
    /// Fires when TikTok LIVE Studio logs an in-app verification check (e.g. IMMsgAccessControl).
    /// Arguments: (sourceLabel, matchedLine)
    /// </summary>
    public event Action<string, string>? VerificationDetected;

    /// <summary>
    /// Fires when TikTok LIVE Studio logs a forced room suspension.
    /// Argument: matchedLine
    /// </summary>
    public event Action<string>? RoomSuspendedDetected;

    public TikTokStudioWatcher(string? logDir = null, Action<string, string>? onRawMatch = null)
    {
        _logDir = string.IsNullOrWhiteSpace(logDir)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TikTok LIVE Studio",
                "logs")
            : logDir;
        _onRawMatch = onRawMatch;
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_disposed || _loopTask is not null)
                return;

            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _loopTask = Task.Run(() => WatchLoopAsync(ct), ct);
        }
    }

    private async Task WatchLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                PollOnce();
            }
            catch
            {
            }

            try
            {
                await Task.Delay(PollIntervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void PollOnce()
    {
        if (!Directory.Exists(_logDir))
            return;

        string? latestFile = FindLatestRendererLog();
        if (string.IsNullOrEmpty(latestFile))
            return;

        FileInfo info;
        try
        {
            info = new FileInfo(latestFile);
            if (!info.Exists)
                return;
        }
        catch
        {
            return;
        }

        if (!string.Equals(latestFile, _activeFile, StringComparison.OrdinalIgnoreCase))
        {
            _activeFile = latestFile;
            _partialTail = "";

            if (!_hasAttachedOnce)
            {
                // Első csatlakozáskor a fájl végére ugrunk, hogy régi logokból soha ne legyen téves riasztás
                _offset = info.Length;
                _hasAttachedOnce = true;
                _onRawMatch?.Invoke("watcher", $"Figyelés indult (EOF @ {_offset}): {Path.GetFileName(latestFile)}");
                return;
            }

            // Logrotáció esetén az új fájlt az elejétől olvassuk
            _offset = 0;
            _onRawMatch?.Invoke("watcher", $"Logrotáció követése: {Path.GetFileName(latestFile)}");
        }

        // Ha a fájl csonkolódott / újralétrehozódott
        if (info.Length < _offset)
        {
            _offset = 0;
            _partialTail = "";
        }

        if (info.Length == _offset)
            return;

        using var fs = new FileStream(
            latestFile,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        fs.Seek(_offset, SeekOrigin.Begin);
        long bytesToRead = fs.Length - _offset;
        if (bytesToRead <= 0)
            return;

        // Biztonsági korlát egyetlen olvasásra (ne zabáljon memóriát óriási burst esetén)
        const int maxChunk = 1024 * 1024;
        if (bytesToRead > maxChunk)
            bytesToRead = maxChunk;

        byte[] buffer = new byte[bytesToRead];
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int n = fs.Read(buffer, totalRead, buffer.Length - totalRead);
            if (n <= 0)
                break;
            totalRead += n;
        }

        _offset += totalRead;
        if (totalRead <= 0)
            return;

        string chunk = _partialTail + Encoding.UTF8.GetString(buffer, 0, totalRead);
        int lastNewLine = chunk.LastIndexOf('\n');
        if (lastNewLine < 0)
        {
            _partialTail = chunk.Length > 8192 ? "" : chunk;
            return;
        }

        string completePart = chunk[..lastNewLine];
        _partialTail = chunk[(lastNewLine + 1)..];
        if (_partialTail.Length > 8192)
            _partialTail = "";

        foreach (string rawLine in completePart.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (line.Length > 0)
                InspectLine(line);
        }
    }

    private string? FindLatestRendererLog()
    {
        string? bestPath = null;
        DateTime bestWrite = DateTime.MinValue;

        foreach (string path in Directory.EnumerateFiles(_logDir, "LS-renderer*.log"))
        {
            DateTime write;
            try
            {
                write = File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                continue;
            }

            if (write > bestWrite)
            {
                bestWrite = write;
                bestPath = path;
            }
        }

        return bestPath;
    }

    private void InspectLine(string line)
    {
        if (line.Contains(PrimaryMarker, StringComparison.OrdinalIgnoreCase))
        {
            _onRawMatch?.Invoke("match:access_control", line);
            RaiseVerification("TikTok Studio (IMMsgAccessControl)", line);
            return;
        }

        if (line.Contains(ImAccessControlMarker, StringComparison.OrdinalIgnoreCase) &&
            ImAccessControlRegex.IsMatch(line))
        {
            _onRawMatch?.Invoke("match:im_access_control", line);
            RaiseVerification("TikTok Studio (WebcastAccessControlMessage)", line);
            return;
        }

        if (line.Contains(SuspendedMarker, StringComparison.OrdinalIgnoreCase))
        {
            _onRawMatch?.Invoke("match:suspended", line);
            RoomSuspendedDetected?.Invoke(line);
        }
    }

    private void RaiseVerification(string sourceLabel, string line)
    {
        DateTime now = DateTime.UtcNow;
        lock (_lock)
        {
            if ((now - _lastAlertAtUtc).TotalSeconds < AlertCooldownSeconds)
                return;
            _lastAlertAtUtc = now;
        }

        VerificationDetected?.Invoke(sourceLabel, line);
    }

    public void Dispose()
    {
        CancellationTokenSource? cts;
        lock (_lock)
        {
            if (_disposed)
                return;
            _disposed = true;
            cts = _cts;
            _cts = null;
            _loopTask = null;
        }

        try { cts?.Cancel(); } catch { }
        try { cts?.Dispose(); } catch { }
    }
}

