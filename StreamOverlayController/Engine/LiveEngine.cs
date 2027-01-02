namespace StreamOverlayController;

public sealed partial class LiveEngine : IDisposable
{
    private sealed class OverlayClient(WebSocket socket)
    {
        private readonly object _lock = new();
        private readonly Dictionary<string, byte[]> _coalesced = new(StringComparer.Ordinal);
        private readonly Queue<byte[]> _events = new();
        private readonly Channel<bool> _signal = Channel.CreateBounded<bool>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        private bool _completed;

        public WebSocket Socket { get; } = socket;

        public void Enqueue(byte[] payload, string? coalesceKey = null)
        {
            lock (_lock)
            {
                if (_completed) return;
                if (!string.IsNullOrEmpty(coalesceKey))
                {
                    _coalesced[coalesceKey] = payload;
                }
                else
                {
                    while (_events.Count >= 120) _events.Dequeue();
                    _events.Enqueue(payload);
                }
            }
            _signal.Writer.TryWrite(true);
        }

        public void Complete()
        {
            lock (_lock) _completed = true;
            _signal.Writer.TryComplete();
        }

        public async ValueTask<List<byte[]>?> DrainAsync(CancellationToken ct)
        {
            while (true)
            {
                List<byte[]>? batch = null;
                lock (_lock)
                {
                    if (_coalesced.Count > 0 || _events.Count > 0)
                    {
                        batch = new List<byte[]>(_coalesced.Count + _events.Count);
                        foreach (var item in _coalesced.Values) batch.Add(item);
                        _coalesced.Clear();
                        while (_events.Count > 0) batch.Add(_events.Dequeue());
                        return batch;
                    }
                    if (_completed) return null;
                }

                if (!await _signal.Reader.WaitToReadAsync(ct))
                    return null;
                while (_signal.Reader.TryRead(out _)) { }
            }
        }
    }

    private readonly List<OverlayClient> _clients = [];
    private readonly Action<string> _log;
    private readonly string _appDataDir;
    private readonly string _overlayRoot;
    private readonly TikTokBridgeClient _bridgeClient;
    private readonly TtsService _ttsService;
    private readonly GameActionService _gameActions;
    private readonly object _stateLock = new();
    private readonly object _broadcastLock = new();

    private HttpListener? _httpListener;
    private CancellationTokenSource? _serverCts;
    private Task? _serverTask;

    private bool _useFollowerAvatar = true;
    private string _customFollowIconUrl = "";
    private string _customAlertSoundUrl = "";
    private string _customFollowSoundUrl = "";
    private string _customLikeSoundUrl = "";
    private string _overlayLayoutJson = "";

    private readonly Dictionary<string, long> _userCoins = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _userLikes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _userAvatars = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _lastFollowAlertAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _lastGiftAlertAt = new(StringComparer.OrdinalIgnoreCase);

    private long _totalLikes;
    private long _nextLikeMilestone = 500;
    private bool _disposed;

    public int Port { get; private set; } = 8787;
    public string LocalOverlayUrl => $"http://127.0.0.1.nip.io:{Port}/";
    public string ApiKey { get; set; } = "";
    public string TikTokSessionId { get; set; } = "";
    public string TikTokTargetIdc { get; set; } = "";
    public bool HasActiveSession => _bridgeClient.HasActiveSession;
    internal GameActionService GameActions => _gameActions;
    internal TtsService Tts => _ttsService;
    public event Action<List<KeyValuePair<string, long>>, List<KeyValuePair<string, long>>, long>? LeaderboardsUpdated;
    public event Action<string, string>? BridgeSystemEventReceived; // eventName, dataJson (fájlba, UI nélkül)
    public event Action<string, string>? AccessControlAlertDetected; // sourceLabel, rawData
    public event Action<string>? TtsMessageFiltered; // szűrt TTS üzenet (fájlba, UI nélkül)

    public bool HasConnectedOverlayClients
    {
        get
        {
            lock (_broadcastLock)
            {
                _clients.RemoveAll(c => c.Socket.State != WebSocketState.Open);
                return _clients.Count > 0;
            }
        }
    }

    public LiveEngine(Action<string> log)
    {
        _log = log ?? (_ => { });

        _appDataDir = UiHelpers.GetAppDataDir();

        CleanupOldTtsFiles();

        _overlayRoot = ResolveOverlayDirectory()
                       ?? Path.Combine(AppContext.BaseDirectory, "Overlay");
        Directory.CreateDirectory(_overlayRoot);

        var (bridgeScriptPath, bridgeWorkingDir) = ResolveBridgeScript();
        string nodeExePath = ResolveNodeExecutable();

        _bridgeClient = new TikTokBridgeClient(nodeExePath, bridgeScriptPath, bridgeWorkingDir, _log);
        _bridgeClient.SessionRoomChanged += ResetSessionStats;
        _bridgeClient.ChatReceived += (user, text, userId) => EnqueueChatMessage(user, text, userId, isTest: false);
        _bridgeClient.FollowReceived += (user, avatarUrl) => RegisterFollow(user, avatarUrl, isTest: false);
        _bridgeClient.LikeReceived += (user, count, totalLikes, userId, silent) =>
            RegisterLike(user, count, totalLikes, userId, silent);
        _bridgeClient.SystemEventReceived += (eventName, dataJson) =>
        {
            BridgeSystemEventReceived?.Invoke(eventName, dataJson);
            if (eventName.Contains("ACCESS_CONTROL", StringComparison.OrdinalIgnoreCase) ||
                eventName.Contains("WebcastAccessControlMessage", StringComparison.OrdinalIgnoreCase))
            {
                AccessControlAlertDetected?.Invoke($"Bridge ({eventName})", dataJson);
            }
        };
        _bridgeClient.GiftReceived += (user, giftName, count, coins, giftImageUrl, userId, giftId, silent) =>
        {
            if (AssetCatalog.TryGetGiftById(giftId, out var known))
            {
                bool preferHu = AppLocalization.CurrentLanguage.Equals("hu", StringComparison.OrdinalIgnoreCase);
                if (string.IsNullOrWhiteSpace(giftName) || giftName.StartsWith("Gift #", StringComparison.Ordinal))
                    giftName = preferHu || string.IsNullOrWhiteSpace(known.EnName) ? known.Name : known.EnName;
                if (coins <= 1 && known.Coins > 1)
                    coins = known.Coins;
            }

            RegisterGift(user, giftName, count, coins, giftImageUrl, userId, isTest: false, silent: silent);
        };

        _ttsService = new TtsService(
            _appDataDir,
            _log,
            () => _bridgeClient.LastOnlineAtUtc,
            () => HasConnectedOverlayClients,
            BroadcastJson,
            msg => TtsMessageFiltered?.Invoke(msg));

        _gameActions = new GameActionService(_appDataDir, _log);
        _gameActions.ConfigChanged += () => BroadcastJson(_gameActions.BuildGameGuidePayload(), coalesceKey: "game_guide");
        _gameActions.RuleTriggered += ruleId => BroadcastJson(new { type = "game_guide_trigger", ruleId });
    }

    public string GetGameGuideUrl(string theme = "transparent")
    {
        string safeTheme = string.IsNullOrWhiteSpace(theme) ? "transparent" : theme.Trim().ToLowerInvariant();
        return $"{LocalOverlayUrl}game-guide.html?theme={Uri.EscapeDataString(safeTheme)}";
    }

    public static string? FindProjectRoot(string startDir)
    {
        try
        {
            var dir = new DirectoryInfo(startDir);
            for (int i = 0; i < 7 && dir is not null; i++, dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "tiktok-bridge.js")) ||
                    Directory.Exists(Path.Combine(dir.FullName, "Overlay")) ||
                    Directory.GetFiles(dir.FullName, "*.csproj").Length > 0)
                {
                    return dir.FullName;
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private string? ResolveOverlayDirectory()
    {
        string direct = Path.Combine(AppContext.BaseDirectory, "Overlay");
        if (Directory.Exists(direct))
            return direct;

        string? root = FindProjectRoot(AppContext.BaseDirectory)
                       ?? FindProjectRoot(Directory.GetCurrentDirectory());
        if (root is not null)
        {
            string fromRoot = Path.Combine(root, "Overlay");
            if (Directory.Exists(fromRoot))
                return fromRoot;
        }
        return null;
    }

    private (string ScriptPath, string WorkingDir) ResolveBridgeScript()
    {
        string direct = Path.Combine(AppContext.BaseDirectory, "tiktok-bridge.js");
        if (File.Exists(direct))
            return (direct, AppContext.BaseDirectory);

        string? root = FindProjectRoot(AppContext.BaseDirectory)
                       ?? FindProjectRoot(Directory.GetCurrentDirectory());
        if (root is not null)
        {
            string fromRoot = Path.Combine(root, "tiktok-bridge.js");
            if (File.Exists(fromRoot))
                return (fromRoot, root);
        }

        return (direct, AppContext.BaseDirectory);
    }

    private static string ResolveNodeExecutable()
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "node.exe"),
            @"C:\Program Files\nodejs\node.exe",
            @"C:\Program Files (x86)\nodejs\node.exe"
        ];

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        return "node";
    }

    private void CleanupOldTtsFiles()
    {
        try
        {
            if (!Directory.Exists(_appDataDir))
                return;

            DateTime cutoff = DateTime.UtcNow.AddMinutes(-1);
            foreach (string file in Directory.EnumerateFiles(_appDataDir, "tts_*.mp3"))
            {
                try
                {
                    if (File.GetCreationTimeUtc(file) < cutoff)
                        File.Delete(file);
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
    }

    public void UpdateTtsSettings(bool enabled, string voice, double volume, double? rate = null, int? pitchHz = null)
        => _ttsService.UpdateSettings(enabled, voice, volume, rate, pitchHz);

    public void SetUseFollowerAvatar(bool enabled)
    {
        _useFollowerAvatar = enabled;
    }

    public void UpdateOverlayState(
        string layoutJson,
        bool useFollowerAvatar,
        string customFollowIconUrl,
        string customAlertSoundUrl,
        string customFollowSoundUrl = "",
        string customLikeSoundUrl = "")
    {
        _overlayLayoutJson = layoutJson ?? "{}";
        _useFollowerAvatar = useFollowerAvatar;
        _customFollowIconUrl = NormalizeAssetUrl(customFollowIconUrl);
        _customAlertSoundUrl = NormalizeAssetUrl(customAlertSoundUrl);
        _customFollowSoundUrl = NormalizeAssetUrl(customFollowSoundUrl);
        _customLikeSoundUrl = NormalizeAssetUrl(customLikeSoundUrl);
        BroadcastStateSnapshot();
    }

    private static string NormalizeAssetUrl(string? url)
    {
        string t = (url ?? "").Trim();
        if (t.Length == 0)
            return "";

        if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return t;

        var segments = t.Replace('\\', '/')
            .Trim('/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => Uri.EscapeDataString(Uri.UnescapeDataString(s)));

        return "/" + string.Join('/', segments);
    }

    private static object? ParseLayoutElement(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try
        {
            _bridgeClient.Dispose();
        }
        catch
        {
        }

        try
        {
            _serverCts?.Cancel();
            _httpListener?.Stop();
            _httpListener?.Close();
            _serverCts?.Dispose();
        }
        catch
        {
        }

        try
        {
            _ttsService.Dispose();
        }
        catch
        {
        }

        try
        {
            _gameActions.Dispose();
        }
        catch
        {
        }

        lock (_broadcastLock)
        {
            foreach (var c in _clients)
            {
                try { c.Complete(); } catch { }
                try { c.Socket.Dispose(); } catch { }
            }
            _clients.Clear();
        }

        CleanupOldTtsFiles();
    }
}