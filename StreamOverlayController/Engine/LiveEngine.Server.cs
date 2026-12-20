namespace StreamOverlayController;

public sealed partial class LiveEngine
{
    private static readonly JsonSerializerOptions BridgeJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private string _lastRoomId = "";
    private string _lastBridgeErrorMsg = "";
    private DateTime _lastBridgeErrorAtUtc = DateTime.MinValue;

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
    }

    public void StartOverlayServer(int port = 8787)
    {
        if (_httpListener is { IsListening: true })
            return;

        Port = port;
        _serverCts = new CancellationTokenSource();
        var ct = _serverCts.Token;

        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{Port}/");
        listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        listener.Start();
        _httpListener = listener;

        _log(AppLocalization.Format("log_overlay_started", LocalOverlayUrl));

        _serverTask = Task.Run(() => ServerLoopAsync(listener, ct), ct);
    }

    private async Task ServerLoopAsync(HttpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext? ctx = null;
            try
            {
                ctx = await listener.GetContextAsync().WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                continue;
            }

            if (ctx is not null)
            {
                _ = Task.Run(() => HandleHttpContextAsync(ctx, ct), ct);
            }
        }
    }

    private static bool IsLoopbackName(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || host == "127.0.0.1"
        || host.Equals("127.0.0.1.nip.io", StringComparison.OrdinalIgnoreCase)
        || host.Equals("localtest.me", StringComparison.OrdinalIgnoreCase);

    private static bool IsRequestAllowed(HttpListenerRequest req)
    {
        string hostOnly = (req.UserHostName ?? "").Split(':')[0];
        if (!IsLoopbackName(hostOnly))
            return false;

        string? origin = req.Headers["Origin"];
        if (string.IsNullOrEmpty(origin))
            return true;

        return Uri.TryCreate(origin, UriKind.Absolute, out var uri) && IsLoopbackName(uri.Host);
    }

    private async Task HandleHttpContextAsync(HttpListenerContext ctx, CancellationToken ct)
    {
        try
        {
            if (!IsRequestAllowed(ctx.Request))
            {
                ctx.Response.StatusCode = 403;
                ctx.Response.Close();
                return;
            }

            if (ctx.Request.IsWebSocketRequest)
            {
                var wsContext = await ctx.AcceptWebSocketAsync(subProtocol: null);
                await HandleWebSocketClientAsync(wsContext.WebSocket, ct);
                return;
            }

            string rawPath = Uri.UnescapeDataString(ctx.Request.Url?.AbsolutePath ?? "/");
            if (rawPath == "/" || string.IsNullOrWhiteSpace(rawPath))
            {
                rawPath = "/alert-overlay.html";
            }

            string relPath = rawPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string? fullPath = ResolveServedFilePath(relPath);

            if (fullPath is null || !File.Exists(fullPath))
            {
                ctx.Response.StatusCode = 404;
                byte[] notFound = Encoding.UTF8.GetBytes("Not found");
                ctx.Response.ContentType = "text/plain; charset=utf-8";
                ctx.Response.ContentLength64 = notFound.Length;
                await ctx.Response.OutputStream.WriteAsync(notFound, ct);
                ctx.Response.Close();
                return;
            }

            byte[] bytes = await File.ReadAllBytesAsync(fullPath, ct);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = GetContentType(fullPath);
            ctx.Response.Headers.Add("Cache-Control", "no-store");
            ctx.Response.Headers.Add("X-Content-Type-Options", "nosniff");
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes, ct);
            ctx.Response.Close();
        }
        catch
        {
            try { ctx.Response.Abort(); } catch { }
        }
    }

    private static readonly HashSet<string> WebExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".htm", ".css", ".js", ".json",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg",
        ".mp3", ".wav", ".ogg", ".woff2"
    };

    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".mp3", ".wav", ".ogg"
    };

    private string? ResolveServedFilePath(string relPath)
    {
        if (string.IsNullOrWhiteSpace(relPath))
            return null;

        string ext = Path.GetExtension(relPath);
        if (!WebExtensions.Contains(ext))
            return null;

        var roots = new List<(string Path, bool MediaOnly)>
        {
            (_overlayRoot, false),
            (Path.Combine(AppContext.BaseDirectory, "Assets"), false),
            (_appDataDir, true)
        };

        string? devAssets = AssetCatalog.AssetsRoot;
        if (devAssets is not null)
            roots.Add((devAssets, false));

        foreach (var (root, mediaOnly) in roots)
        {
            if (mediaOnly && !MediaExtensions.Contains(ext))
                continue;

            try
            {
                string fullRoot = Path.GetFullPath(root);
                if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
                    fullRoot += Path.DirectorySeparatorChar;

                string candidate = Path.GetFullPath(Path.Combine(fullRoot, relPath));
                if (candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                    return candidate;
            }
            catch
            {
            }
        }

        return null;
    }

    private static string GetContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" or ".htm" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".js" => "application/javascript; charset=utf-8",
        ".json" => "application/json; charset=utf-8",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".svg" => "image/svg+xml",
        ".mp3" => "audio/mpeg",
        ".wav" => "audio/wav",
        ".ogg" => "audio/ogg",
        _ => "application/octet-stream"
    };

    private async Task HandleWebSocketClientAsync(WebSocket socket, CancellationToken ct)
    {
        var client = new OverlayClient(socket);
        lock (_broadcastLock)
        {
            _clients.Add(client);
        }

        var writerTask = Task.Run(() => ClientWriterLoopAsync(client, ct), CancellationToken.None);
        EnqueueSnapshot(client);

        var buffer = new byte[1024];
        try
        {
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
            }
        }
        catch
        {
        }
        finally
        {
            lock (_broadcastLock)
            {
                _clients.Remove(client);
            }

            client.Outbox.Writer.TryComplete();
            try { await writerTask; } catch { }

            try
            {
                if (socket.State == WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None);
            }
            catch
            {
            }

            try { socket.Dispose(); } catch { }
        }
    }

    private static async Task ClientWriterLoopAsync(OverlayClient client, CancellationToken ct)
    {
        try
        {
            await foreach (byte[] bytes in client.Outbox.Reader.ReadAllAsync(ct))
            {
                if (client.Socket.State != WebSocketState.Open)
                    break;

                await client.Socket.SendAsync(
                    new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
            }
        }
        catch
        {
        }
    }

    private void EnqueueSnapshot(OverlayClient client)
    {
        client.Outbox.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(BuildStateObject()));
        client.Outbox.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(BuildLeaderboardsObject()));
    }

    private void BroadcastJson(object payload)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload);

        OverlayClient[] targets;
        lock (_broadcastLock)
        {
            _clients.RemoveAll(c => c.Socket.State != WebSocketState.Open);
            targets = [.. _clients];
        }

        foreach (var c in targets)
            c.Outbox.Writer.TryWrite(bytes);
    }

    public async Task RunBridgeAsync(
        string channel,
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

        string apiKey = (ApiKey ?? "").Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _log(AppLocalization.Get("log_bridge_missing_key"));
            onStatusChanged("offline", AppLocalization.Get("status_missing_key"));
            return;
        }

        StopBridgeProcess();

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
        psi.Environment["EULERSTREAM_API_KEY"] = apiKey;
        psi.Environment["APP_LANG"] = AppLocalization.CurrentLanguage;
        if (!string.IsNullOrWhiteSpace(TikTokSessionId))
            psi.Environment["TIKTOK_SESSION_ID"] = TikTokSessionId.Trim();
        if (!string.IsNullOrWhiteSpace(TikTokTargetIdc))
            psi.Environment["TIKTOK_TARGET_IDC"] = TikTokTargetIdc.Trim();

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        lock (_stateLock)
        {
            _bridgeProcess = process;
        }

        try
        {
            if (!process.Start())
            {
                _log(AppLocalization.Get("log_bridge_start_fail"));
                onStatusChanged("offline", AppLocalization.Get("status_node_error"));
                return;
            }

            onStatusChanged("waiting", AppLocalization.Format("status_watching_channel", cleanChannel));

            var errTask = Task.Run(async () =>
            {
                try
                {
                    while (!process.HasExited && !linkedCts.Token.IsCancellationRequested)
                    {
                        string? errLine = await process.StandardError.ReadLineAsync(linkedCts.Token);
                        if (errLine is null) break;

                        string trimmed = errLine.Trim();
                        if (string.IsNullOrWhiteSpace(trimmed))
                            continue;

                        bool debugEnabled = string.Equals(
                            Environment.GetEnvironmentVariable("BRIDGE_DEBUG"),
                            "1",
                            StringComparison.OrdinalIgnoreCase);

                        if (!debugEnabled && trimmed.StartsWith("[debug:web]", StringComparison.OrdinalIgnoreCase))
                            continue;

                        _log($"[Bridge stderr] {trimmed}");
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

                HandleBridgeStdoutLine(line.Trim(), onStatusChanged);
            }

            await Task.WhenAny(errTask, Task.Delay(300, CancellationToken.None));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            StopBridgeProcess();
            onStatusChanged("offline", AppLocalization.Get("status_connection_closed"));
        }
    }

    private void HandleBridgeStdoutLine(string line, Action<string, string> onStatusChanged)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<BridgeEventPayload>(line, BridgeJsonOptions);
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
                        if (!string.IsNullOrEmpty(payload.RoomId) && payload.RoomId != _lastRoomId)
                        {
                            _lastRoomId = payload.RoomId;
                            ResetSessionStats();
                        }
                    }
                    onStatusChanged(st, payload.Message ?? "");
                    break;

                case "chat":
                    EnqueueChatMessage(payload.User, payload.Text, isTest: false);
                    break;

                case "gift":
                    {
                        string giftName = payload.GiftName;
                        int coins = payload.Coins;

                        if (AssetCatalog.TryGetGiftById(payload.GiftId, out var known))
                        {
                            bool preferHu = AppLocalization.CurrentLanguage.Equals("hu", StringComparison.OrdinalIgnoreCase);
                            if (string.IsNullOrWhiteSpace(giftName) || giftName.StartsWith("Gift #", StringComparison.Ordinal))
                                giftName = preferHu || string.IsNullOrWhiteSpace(known.EnName) ? known.Name : known.EnName;
                            if (coins <= 1 && known.Coins > 1)
                                coins = known.Coins;
                        }

                        RegisterGift(payload.User, giftName, payload.Count, coins, payload.GiftImageUrl, payload.UserId, isTest: false, silent: payload.Silent);
                        break;
                    }

                case "follow":
                    RegisterFollow(payload.User, payload.AvatarUrl, isTest: false);
                    break;

                case "like":
                    RegisterLike(payload.User, payload.Count, payload.TotalLikes, payload.UserId, silent: payload.Silent);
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
                            _log(AppLocalization.Format("log_bridge_error_prefix", msg));
                        }
                    }
                    break;
            }
        }
        catch
        {
            _log($"[Bridge] {line}");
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

    private void StopBridgeProcess()
    {
        Process? proc;
        lock (_stateLock)
        {
            proc = _bridgeProcess;
            _bridgeProcess = null;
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
}