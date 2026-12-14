namespace StreamOverlayController;
public sealed partial class LiveEngine : IDisposable
{
    private sealed class OverlayClient(WebSocket socket)
    {
        public WebSocket Socket { get; } = socket;
        public Channel<byte[]> Outbox { get; } = Channel.CreateBounded<byte[]>(
            new BoundedChannelOptions(200)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true
            });
    }

    private readonly List<OverlayClient> _clients = [];
    private readonly Action<string> _log;
    private readonly string _appDataDir;
    private readonly string _overlayRoot;
    private readonly string _bridgeScriptPath;
    private readonly string _bridgeWorkingDir;
    private readonly string _nodeExePath;
    private readonly object _stateLock = new();
    private readonly object _broadcastLock = new();

    private readonly ConcurrentQueue<TtsQueueItem> _ttsQueue = new();
    private readonly SemaphoreSlim _ttsSignal = new(0);
    private readonly CancellationTokenSource _lifecycleCts = new();
    private readonly Task _ttsWorkerTask;

    private HttpListener? _httpListener;
    private CancellationTokenSource? _serverCts;
    private Task? _serverTask;

    private Process? _bridgeProcess;
    private CancellationTokenSource? _bridgeProcessCts;

    private bool _ttsEnabled = true;
    private string _ttsVoice = "hu-HU-TamasNeural";
    private double _ttsVolume = 0.90;
    private double _ttsRate = 1.0;
    private int _ttsPitchHz = 0;
    private bool _localAudioPreview;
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

        _appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StreamOverlayController");
        Directory.CreateDirectory(_appDataDir);

        _overlayRoot = ResolveOverlayDirectory()
                       ?? Path.Combine(AppContext.BaseDirectory, "Overlay");
        Directory.CreateDirectory(_overlayRoot);

        (_bridgeScriptPath, _bridgeWorkingDir) = ResolveBridgeScript();
        _nodeExePath = ResolveNodeExecutable();

        _ttsWorkerTask = Task.Run(() => TtsWorkerLoopAsync(_lifecycleCts.Token));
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

    private static string? ResolveDotEnvValue(string key, string bridgeWorkingDir)
    {
        string[] searchDirs =
        [
            bridgeWorkingDir,
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        ];

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in searchDirs)
        {
            var dir = new DirectoryInfo(start);
            for (int depth = 0; depth < 6 && dir is not null; depth++, dir = dir.Parent)
            {
                string envFile = Path.Combine(dir.FullName, ".env");
                if (!visited.Add(envFile) || !File.Exists(envFile))
                    continue;

                try
                {
                    foreach (var rawLine in File.ReadAllLines(envFile, Encoding.UTF8))
                    {
                        string line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                            continue;

                        int eq = line.IndexOf('=');
                        if (eq <= 0)
                            continue;

                        string k = line[..eq].Trim();
                        if (!k.Equals(key, StringComparison.OrdinalIgnoreCase))
                            continue;

                        string v = line[(eq + 1)..].Trim().Trim('"', '\'');
                        if (!string.IsNullOrWhiteSpace(v))
                            return v;
                    }
                }
                catch
                {
                }
            }
        }

        return Environment.GetEnvironmentVariable(key);
    }

    public void UpdateTtsSettings(bool enabled, string voice, double volume, double? rate = null, int? pitchHz = null)
    {
        _ttsEnabled = enabled;
        if (!string.IsNullOrWhiteSpace(voice))
            _ttsVoice = voice.Trim();
        _ttsVolume = Math.Clamp(volume, 0.0, 1.0);
        if (rate.HasValue)
            _ttsRate = Math.Clamp(rate.Value, 0.5, 2.0);
        if (pitchHz.HasValue)
            _ttsPitchHz = Math.Clamp(pitchHz.Value, -20, 20);
    }

    public void SetLocalAudioPreviewEnabled(bool enabled)
    {
        _localAudioPreview = enabled;
    }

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
        _customFollowIconUrl = customFollowIconUrl ?? "";
        _customAlertSoundUrl = customAlertSoundUrl ?? "";
        _customFollowSoundUrl = customFollowSoundUrl ?? "";
        _customLikeSoundUrl = customLikeSoundUrl ?? "";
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
            .Select(Uri.EscapeDataString);

        return "/" + string.Join('/', segments);   // pl. "/assets/Szia%20Vil%C3%A1g%20%231.mp3"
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
            _bridgeProcessCts?.Cancel();
            _bridgeProcessCts?.Dispose();
        }
        catch
        {
        }

        StopBridgeProcess();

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
            _lifecycleCts.Cancel();
            _ttsSignal.Release();
            _ttsWorkerTask.Wait(TimeSpan.FromSeconds(1));
            _lifecycleCts.Dispose();
            _ttsSignal.Dispose();
        }
        catch
        {
        }

        lock (_broadcastLock)
        {
            foreach (var c in _clients)
            {
                try { c.Outbox.Writer.TryComplete(); } catch { }
                try { c.Socket.Dispose(); } catch { }
            }
            _clients.Clear();
        }
    }
}