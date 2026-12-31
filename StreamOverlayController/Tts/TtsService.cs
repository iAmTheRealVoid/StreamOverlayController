namespace StreamOverlayController;

internal sealed record TtsActivityItem(
    DateTime Timestamp,
    string User,
    string UserKey,
    string Text,
    bool WasFiltered,
    string FilterReason);

internal sealed class TtsService : IDisposable
{
    private sealed record TtsQueueItem(string User, string UserKey, string UserId, string Text, string SpokenText, bool IsTest);

    private readonly EdgeNeuralTtsProvider _provider = new();
    private readonly TtsSpamFilter _spamFilter;

    internal TtsSpamFilter SpamFilter => _spamFilter;
    public event Action<TtsActivityItem>? ActivityRecorded;
    private readonly Channel<TtsQueueItem> _queue = Channel.CreateBounded<TtsQueueItem>(
        new BoundedChannelOptions(25)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _workerTask;

    private readonly string _appDataDir;
    private readonly Action<string> _log;
    private readonly Action<string>? _onFiltered;
    private readonly Func<DateTime> _getLastOnlineAtUtc;
    private readonly Func<bool> _hasConnectedOverlayClients;
    private readonly Action<object> _broadcastJson;

    private bool _enabled = true;
    private string _voice = "hu-HU-TamasNeural";
    private double _volume = 0.90;
    private double _rate = 1.0;
    private int _pitchHz = 0;

    private string _lastSpeakerKey = "";
    private DateTime _lastSpokenAtUtc = DateTime.MinValue;
    private DateTime _lastCacheCleanupUtc = DateTime.MinValue;
    private bool _disposed;

    public TtsService(
        string appDataDir,
        Action<string> log,
        Func<DateTime> getLastOnlineAtUtc,
        Func<bool> hasConnectedOverlayClients,
        Action<object> broadcastJson,
        Action<string>? onFiltered = null)
    {
        _appDataDir = appDataDir;
        _spamFilter = new TtsSpamFilter(appDataDir);
        _log = log;
        _onFiltered = onFiltered;
        _getLastOnlineAtUtc = getLastOnlineAtUtc;
        _hasConnectedOverlayClients = hasConnectedOverlayClients;
        _broadcastJson = broadcastJson;

        _workerTask = Task.Run(() => WorkerLoopAsync(_cts.Token));
    }

    public void UpdateSettings(bool enabled, string voice, double volume, double? rate = null, int? pitchHz = null)
    {
        _enabled = enabled;
        if (!string.IsNullOrWhiteSpace(voice))
            _voice = voice.Trim();
        _volume = Math.Clamp(volume, 0.0, 1.0);
        if (rate.HasValue)
            _rate = Math.Clamp(rate.Value, 0.5, 2.0);
        if (pitchHz.HasValue)
            _pitchHz = Math.Clamp(pitchHz.Value, -20, 20);
    }

    public void EnqueueChat(string username, string message, string userId = "", bool isTest = false)
    {
        var result = TtsTextProcessor.BuildSpeech(
            username,
            message,
            userId,
            _lastSpeakerKey,
            _lastSpokenAtUtc,
            out bool updateSpeakerState,
            isBlockedName: _spamFilter.IsBlockedNickname);

        if (result is null)
            return;

        if (!_spamFilter.ShouldAllowMessage(
                result.Value.SpeakerKey,
                username,
                message,
                result.Value.CleanText,
                isTest,
                out string blockReason))
        {
            _onFiltered?.Invoke($"[{blockReason}] ({username}) {message}");
            ActivityRecorded?.Invoke(new TtsActivityItem(
                DateTime.Now,
                result.Value.CleanUser,
                result.Value.SpeakerKey,
                string.IsNullOrWhiteSpace(message) ? result.Value.CleanText : message.Trim(),
                WasFiltered: true,
                FilterReason: blockReason));
            return;
        }

        if (updateSpeakerState)
        {
            _lastSpeakerKey = result.Value.SpeakerKey;
            _lastSpokenAtUtc = DateTime.UtcNow;
        }

        // Reconnect burst védelem: online után 3 másodpercig max. 2 üzenet marad a sorban
        bool isReconnectBurst = (DateTime.UtcNow - _getLastOnlineAtUtc()) < TimeSpan.FromSeconds(3);
        if (isReconnectBurst)
        {
            while (_queue.Reader.Count >= 2 && _queue.Reader.TryRead(out _)) { }
        }

        _queue.Writer.TryWrite(new TtsQueueItem(
            result.Value.CleanUser,
            result.Value.SpeakerKey,
            userId?.Trim() ?? "",
            result.Value.CleanText,
            result.Value.FinalSpeech,
            isTest));
    }

    private async Task WorkerLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var item in _queue.Reader.ReadAllAsync(ct))
            {
                if (ct.IsCancellationRequested || !_enabled)
                    continue;

                try
                {
                    byte[] mp3Bytes = await _provider.SynthesizeMp3Async(
                        item.SpokenText,
                        _voice,
                        _rate,
                        _pitchHz,
                        ct);

                    if (mp3Bytes is null || mp3Bytes.Length == 0)
                    {
                        _log(AppLocalization.Format("log_tts_synth_fail", item.User));
                        continue;
                    }

                    string fileName = $"tts_{Guid.NewGuid():N}.mp3";
                    string filePath = Path.Combine(_appDataDir, fileName);
                    await File.WriteAllBytesAsync(filePath, mp3Bytes, ct);
                    TrimAudioCache();

                    if (!item.IsTest)
                    {
                        _log(AppLocalization.Format("log_tts_spoken", item.User, item.Text));
                        ActivityRecorded?.Invoke(new TtsActivityItem(
                            DateTime.Now,
                            item.User,
                            item.UserKey,
                            item.Text,
                            WasFiltered: false,
                            FilterReason: ""));
                    }

                    _broadcastJson(new
                    {
                        type = "tts",
                        user = item.User,
                        text = item.Text,
                        audioUrl = "/" + fileName,
                        volume = _volume
                    });

                    if (!_hasConnectedOverlayClients() && _volume > 0.001)
                    {
                        try
                        {
                            await LocalSoundPlayer.PlayMp3BytesAsync(mp3Bytes, _volume, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            if (ct.IsCancellationRequested)
                                break;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _log(AppLocalization.Format("log_tts_error", ex.Message));
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void TrimAudioCache()
    {
        DateTime now = DateTime.UtcNow;
        if (now - _lastCacheCleanupUtc < TimeSpan.FromMinutes(1))
            return;
        _lastCacheCleanupUtc = now;

        try
        {
            var files = new DirectoryInfo(_appDataDir)
                .GetFiles("tts_*.mp3")
                .OrderBy(f => f.LastWriteTimeUtc)
                .ToArray();

            long totalBytes = files.Sum(f => f.Length);
            foreach (var file in files)
            {
                TimeSpan age = now - file.LastWriteTimeUtc;
                if (age < TimeSpan.FromMinutes(2)
                    || (age < TimeSpan.FromHours(1) && totalBytes <= 32 * 1024 * 1024))
                    break;

                long len = file.Length;
                file.Delete();
                totalBytes -= len;
            }
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try
        {
            _queue.Writer.TryComplete();
            _cts.Cancel();
            _workerTask.Wait(TimeSpan.FromSeconds(1));
            _cts.Dispose();
        }
        catch
        {
        }
    }
}