namespace StreamOverlayController;

public sealed class TikTokBridgeClient : IDisposable
{
    private readonly string _nodeExePath;
    private readonly string _bridgeScriptPath;
    private readonly string _bridgeWorkingDir;
    private readonly Action<string> _log;
    private readonly object _lock = new();

    private Process? _bridgeProcess;
    private CancellationTokenSource? _bridgeProcessCts;

    private string _lastRoomId = "";
    private string _lastBridgeErrorMsg = "";
    private DateTime _lastBridgeErrorAtUtc = DateTime.MinValue;
    private string _activeApiKey = "";

    private static string RedactSecret(string text, string secret)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(secret) || secret.Length < 6)
            return text;

        string clean = text.Replace(secret, "[REDACTED]", StringComparison.Ordinal);
        string encoded = Uri.EscapeDataString(secret);
        if (!string.Equals(encoded, secret, StringComparison.Ordinal))
            clean = clean.Replace(encoded, "[REDACTED]", StringComparison.Ordinal);
        return clean;
    }

    public string LastRoomId => _lastRoomId;
    public DateTime LastOnlineAtUtc { get; private set; } = DateTime.MinValue;
    public bool HasActiveSession => !string.IsNullOrEmpty(_lastRoomId);

    // Események, amikre a LiveEngine feliratkozik
    public event Action<string, string, string>? StatusChanged; // state, message, roomId
    public event Action? SessionRoomChanged;
    public event Action<string, string, string>? ChatReceived; // user, text, userId
    public event Action<string, string, int, int, string, string, long, bool>? GiftReceived; // user, giftName, count, coins, giftImageUrl, userId, giftId, silent
    public event Action<string, string>? FollowReceived; // user, avatarUrl
    public event Action<string, int, long, string, bool>? LikeReceived; // user, count, totalLikes, userId, silent
    public event Action<string, string>? SystemEventReceived; // eventName, dataJson (UI nélkül, fájlba)

    private sealed class BridgeEventPayload
    {
        public string Type { get; set; } = "";
        public string State { get; set; } = "";
        public string Message { get; set; } = "";
        public string User { get; set; } = "";
        public string Text { get; set; } = "";
        public string GiftName { get; set; } = "";
        public string GiftImageUrl { get; set; } = "";
        public string AvatarUrl { get; set; } = "";
        public int Count { get; set; } = 1;
        public int Coins { get; set; } = 1;
        public long TotalLikes { get; set; }
        public string UserId { get; set; } = "";
        public long GiftId { get; set; }
        public string RoomId { get; set; } = "";
        public bool Silent { get; set; }
        public string EventName { get; set; } = "";
        public string DataJson { get; set; } = "";
    }

    public TikTokBridgeClient(
        string nodeExePath,
        string bridgeScriptPath,
        string bridgeWorkingDir,
        Action<string> log)
    {
        _nodeExePath = nodeExePath;
        _bridgeScriptPath = bridgeScriptPath;
        _bridgeWorkingDir = bridgeWorkingDir;
        _log = log;
    }

    public async Task RunAsync(
        string channel,
        string apiKey,
        Action<string, string> onStatusChanged,
        CancellationToken cancellationToken)
    {
        string cleanChannel = (channel ?? "").Trim().TrimStart('@');
        if (string.IsNullOrWhiteSpace(cleanChannel))
        {
            onStatusChanged("offline", AppLocalization.Get("status_missing_channel"));
            return;
        }

        if (!File.Exists(_bridgeScriptPath))
        {
            _log(AppLocalization.Format("log_bridge_missing_js", _bridgeScriptPath));
            onStatusChanged("offline", AppLocalization.Get("status_missing_js"));
            return;
        }

        if (!IsNodeAvailable())
        {
            _log(AppLocalization.Get("log_bridge_missing_node"));
            onStatusChanged("offline", AppLocalization.Get("status_missing_node"));
            return;
        }

        if (!HasBridgeDependencies())
        {
            _log(AppLocalization.Get("log_bridge_missing_deps"));
            onStatusChanged("offline", AppLocalization.Get("status_missing_deps"));
            return;
        }

        string cleanKey = (apiKey ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanKey))
        {
            _log(AppLocalization.Get("log_bridge_missing_key"));
            onStatusChanged("offline", AppLocalization.Get("status_missing_key"));
            return;
        }

        Stop();

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _bridgeProcessCts = linkedCts;

        var psi = new ProcessStartInfo
        {
            FileName = _nodeExePath,
            WorkingDirectory = _bridgeWorkingDir,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add(_bridgeScriptPath);
        psi.ArgumentList.Add(cleanChannel);
        psi.Environment["EULERSTREAM_API_KEY"] = cleanKey;
        psi.Environment["APP_LANG"] = AppLocalization.CurrentLanguage;
        psi.Environment["BRIDGE_DEBUG"] = "1";

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        lock (_lock)
        {
            _bridgeProcess = process;
            _activeApiKey = cleanKey;
        }

        try
        {
            if (!process.Start())
            {
                _log(AppLocalization.Get("log_bridge_start_fail"));
                onStatusChanged("offline", AppLocalization.Get("status_node_error"));
                return;
            }

            _log($"[debug:bridge] Start PID={process.Id} ch={cleanChannel} node={_nodeExePath}");

            onStatusChanged("waiting", AppLocalization.Format("status_watching_channel", cleanChannel));

            var errTask = Task.Run(async () =>
            {
                string lastErrLine = "";
                try
                {
                    while (!process.HasExited && !linkedCts.Token.IsCancellationRequested)
                    {
                        string? errLine = await process.StandardError.ReadLineAsync(linkedCts.Token);
                        if (errLine is null) break;

                        string trimmed = errLine.Trim();
                        if (string.IsNullOrWhiteSpace(trimmed))
                            continue;

                        // Deduplikáljuk az egymás utáni azonos [debug:web] / [debug:probe] sorokat, hogy ne spameljen
                        if (trimmed.StartsWith("[debug:web]", StringComparison.OrdinalIgnoreCase) ||
                            trimmed.StartsWith("[debug:probe]", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.Equals(trimmed, lastErrLine, StringComparison.Ordinal))
                                continue;
                            lastErrLine = trimmed;
                        }
                        else
                        {
                            lastErrLine = "";
                        }

                        _log($"[Bridge stderr] {RedactSecret(trimmed, _activeApiKey)}");
                    }
                }
                catch (OperationCanceledException)
                {
                }
                catch
                {
                }
            }, linkedCts.Token);

            while (!linkedCts.Token.IsCancellationRequested)
            {
                string? line = await process.StandardOutput.ReadLineAsync(linkedCts.Token);
                if (line is null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                HandleStdoutLine(line.Trim(), onStatusChanged);
            }

            _log($"[debug:bridge] Exit HasExited={process.HasExited} ExitCode={(process.HasExited ? process.ExitCode : -1)}");

            await Task.WhenAny(errTask, Task.Delay(300, CancellationToken.None));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _activeApiKey = "";
            Stop();
            onStatusChanged("offline", AppLocalization.Get("status_connection_closed"));
        }
    }

    private void HandleStdoutLine(string line, Action<string, string> onStatusChanged)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<BridgeEventPayload>(line, UiHelpers.JsonReadOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.Type))
                return;

            switch (payload.Type.Trim().ToLowerInvariant())
            {
                case "status":
                    string st = (payload.State ?? "offline").Trim().ToLowerInvariant();
                    if (!string.IsNullOrWhiteSpace(payload.Message))
                    {
                        _log($"[Bridge] {payload.Message}");
                    }
                    if (st is "online" or "live")
                    {
                        _lastBridgeErrorMsg = "";
                        LastOnlineAtUtc = DateTime.UtcNow;
                        if (!string.IsNullOrEmpty(payload.RoomId) && payload.RoomId != _lastRoomId)
                        {
                            _lastRoomId = payload.RoomId;
                            SessionRoomChanged?.Invoke();
                        }
                    }
                    StatusChanged?.Invoke(st, payload.Message ?? "", payload.RoomId ?? "");
                    onStatusChanged(st, payload.Message ?? "");
                    break;

                case "chat":
                    ChatReceived?.Invoke(payload.User, payload.Text, payload.UserId);
                    break;

                case "gift":
                    GiftReceived?.Invoke(
                        payload.User,
                        payload.GiftName,
                        payload.Count,
                        payload.Coins,
                        payload.GiftImageUrl,
                        payload.UserId,
                        payload.GiftId,
                        payload.Silent);
                    break;

                case "follow":
                    FollowReceived?.Invoke(payload.User, payload.AvatarUrl);
                    break;

                case "like":
                    LikeReceived?.Invoke(
                        payload.User,
                        payload.Count,
                        payload.TotalLikes,
                        payload.UserId,
                        payload.Silent);
                    break;

                case "sys_event":
                    SystemEventReceived?.Invoke(payload.EventName ?? "", payload.DataJson ?? "");
                    break;

                case "error":
                    if (!string.IsNullOrWhiteSpace(payload.Message))
                    {
                        string msg = payload.Message.Trim();
                        DateTime now = DateTime.UtcNow;
                        bool isDuplicateRecent =
                            string.Equals(msg, _lastBridgeErrorMsg, StringComparison.Ordinal) &&
                            (now - _lastBridgeErrorAtUtc) < TimeSpan.FromSeconds(15);

                        if (!isDuplicateRecent)
                        {
                            _lastBridgeErrorMsg = msg;
                            _lastBridgeErrorAtUtc = now;
                            _log(AppLocalization.Format("log_bridge_error_prefix", RedactSecret(msg, _activeApiKey)));
                        }
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            _log($"[Bridge DBG] JSON parse hiba: {ex.Message} | line={RedactSecret(line, _activeApiKey)}");
        }
    }

    private bool IsNodeAvailable()
    {
        if (!_nodeExePath.Equals("node", StringComparison.OrdinalIgnoreCase))
            return File.Exists(_nodeExePath);

        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = "node",
                Arguments = "--version",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            return p is not null && p.WaitForExit(3000) && p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private bool HasBridgeDependencies()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(_bridgeScriptPath) ?? _bridgeWorkingDir);
        for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "node_modules", "tiktok-live-connector")))
                return true;
        }
        return false;
    }

    public void Stop()
    {
        Process? proc;
        lock (_lock)
        {
            proc = _bridgeProcess;
            _bridgeProcess = null;
            _activeApiKey = "";
        }

        if (proc is null)
            return;

        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(1500);
            }
        }
        catch
        {
        }
        finally
        {
            try { proc.Dispose(); } catch { }
        }
    }

    public void Dispose()
    {
        Stop();
        try { _bridgeProcessCts?.Dispose(); } catch { }
    }
}