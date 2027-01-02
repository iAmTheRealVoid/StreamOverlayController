namespace StreamOverlayController;

public sealed partial class LiveEngine
{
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
        || host.Equals("127.0.0.1.nip.io", StringComparison.OrdinalIgnoreCase);

    private bool IsRequestAllowed(HttpListenerRequest req)
    {
        if (req.RemoteEndPoint is not { Address: var address } || !IPAddress.IsLoopback(address))
            return false;
        if (req.Url is not { } target || !IsLoopbackName(target.Host) || target.Port != Port)
            return false;

        string? origin = req.Headers["Origin"];
        return string.IsNullOrEmpty(origin) || Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && uri.Scheme == "http" && uri.Host.Equals(target.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == Port;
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
                bool atCapacity;
                lock (_broadcastLock)
                {
                    _clients.RemoveAll(c => c.Socket.State != WebSocketState.Open);
                    atCapacity = _clients.Count >= MaxWebSocketClients;
                }

                if (atCapacity)
                {
                    ctx.Response.StatusCode = 503;
                    ctx.Response.Close();
                    return;
                }

                var wsContext = await ctx.AcceptWebSocketAsync(subProtocol: null);
                await HandleWebSocketClientAsync(wsContext.WebSocket, ct);
                return;
            }

            if (ctx.Request.HttpMethod is not ("GET" or "HEAD"))
            {
                ctx.Response.StatusCode = 405;
                ctx.Response.Close();
                return;
            }

            bool head = ctx.Request.HttpMethod == "HEAD";
            ctx.Response.Headers.Add("Content-Security-Policy",
                "default-src 'none'; script-src 'self' https://cdnjs.cloudflare.com; "
                + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
                + "img-src 'self' data: https:; media-src 'self' blob: data:; "
                + "font-src 'self' https://fonts.gstatic.com; connect-src 'self' "
                + $"ws://localhost:{Port} ws://127.0.0.1:{Port} ws://127.0.0.1.nip.io:{Port}; "
                + "base-uri 'none'; form-action 'none'");
            string rawPath = Uri.UnescapeDataString(ctx.Request.Url?.AbsolutePath ?? "/");
            if (rawPath.Equals("/api/modules", StringComparison.OrdinalIgnoreCase))
            {
                byte[] modulesJson = await BuildModulesJsonAsync(ct);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.Headers.Add("Cache-Control", "no-store");
                ctx.Response.Headers.Add("X-Content-Type-Options", "nosniff");
                ctx.Response.ContentLength64 = modulesJson.Length;
                if (!head) await ctx.Response.OutputStream.WriteAsync(modulesJson, ct);
                ctx.Response.Close();
                return;
            }
            if (rawPath.Equals("/api/game-guide", StringComparison.OrdinalIgnoreCase))
            {
                byte[] guideJson = JsonSerializer.SerializeToUtf8Bytes(_gameActions.BuildGameGuidePayload());
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.Headers.Add("Cache-Control", "no-store");
                ctx.Response.Headers.Add("X-Content-Type-Options", "nosniff");
                ctx.Response.ContentLength64 = guideJson.Length;
                if (!head) await ctx.Response.OutputStream.WriteAsync(guideJson, ct);
                ctx.Response.Close();
                return;
            }
            if (rawPath == "/" || string.IsNullOrWhiteSpace(rawPath))
            {
                rawPath = "/core/overlay-host.html";
            }

            string relPath = rawPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string? fullPath = ResolveServedFilePath(relPath);

            if (fullPath is null || !File.Exists(fullPath))
            {
                ctx.Response.StatusCode = 404;
                byte[] notFound = Encoding.UTF8.GetBytes("Not found");
                ctx.Response.ContentType = "text/plain; charset=utf-8";
                ctx.Response.ContentLength64 = notFound.Length;
                if (!head) await ctx.Response.OutputStream.WriteAsync(notFound, ct);
                ctx.Response.Close();
                return;
            }

            if (new FileInfo(fullPath).Length > MaxServedFileBytes)
            {
                ctx.Response.StatusCode = 413;
                ctx.Response.Close();
                return;
            }

            byte[] bytes = await File.ReadAllBytesAsync(fullPath, ct);
            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            bool isStaticImage = ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".svg";
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = GetContentType(fullPath);
            ctx.Response.Headers.Add("Cache-Control", isStaticImage ? "public, max-age=3600" : "no-store");
            ctx.Response.Headers.Add("X-Content-Type-Options", "nosniff");
            ctx.Response.ContentLength64 = bytes.Length;
            if (!head) await ctx.Response.OutputStream.WriteAsync(bytes, ct);
            ctx.Response.Close();
        }
        catch
        {
            try { ctx.Response.Abort(); } catch { }
        }
    }

    private const long MaxServedFileBytes = 25 * 1024 * 1024;
    private const int MaxWebSocketClients = 32;

    private static readonly HashSet<string> WebExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".htm", ".css", ".js", ".json",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg",
        ".mp3", ".wav", ".ogg", ".woff2"
    };

    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".mp3", ".wav", ".ogg"
    };

    private string? ResolveServedFilePath(string relPath)
    {
        if (string.IsNullOrWhiteSpace(relPath) || relPath.Contains('\0') || Path.IsPathRooted(relPath))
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
    private async Task<byte[]> BuildModulesJsonAsync(CancellationToken ct)
    {
        string modulesDir = Path.Combine(_overlayRoot, "modules");
        if (!Directory.Exists(modulesDir))
            return "[]"u8.ToArray();

        var modules = new List<JsonElement>();

        foreach (string dir in Directory.EnumerateDirectories(modulesDir))
        {
            string manifestPath = Path.Combine(dir, "module.json");
            if (!File.Exists(manifestPath))
                continue;

            try
            {
                string json = await File.ReadAllTextAsync(manifestPath, Encoding.UTF8, ct);
                using var doc = JsonDocument.Parse(json);
                modules.Add(doc.RootElement.Clone());
            }
            catch
            {
                // Hibás vagy félkész module.json esetén csak kihagyjuk, ne akadjon meg a többi
            }
        }

        return JsonSerializer.SerializeToUtf8Bytes(modules);
    }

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

            client.Complete();
            try { await writerTask; } catch { }

            try
            {
                if (socket.State == WebSocketState.CloseReceived)
                {
                    using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closed", closeTimeout.Token);
                }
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
            while (await client.DrainAsync(ct) is { } batch)
            {
                foreach (byte[] bytes in batch)
                {
                    if (client.Socket.State != WebSocketState.Open)
                        return;

                    using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    sendTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                    await client.Socket.SendAsync(
                        new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, sendTimeout.Token);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch
        {
            try { client.Socket.Abort(); } catch { }
        }
    }

    private void EnqueueSnapshot(OverlayClient client)
    {
        client.Enqueue(JsonSerializer.SerializeToUtf8Bytes(BuildStateObject()), "state");
        client.Enqueue(JsonSerializer.SerializeToUtf8Bytes(BuildLeaderboardsObject()), "leaderboards");
        client.Enqueue(JsonSerializer.SerializeToUtf8Bytes(_gameActions.BuildGameGuidePayload()), "game_guide");
    }

    private void BroadcastJson(object payload) => BroadcastJson(payload, null);

    private void BroadcastJson(object payload, string? coalesceKey)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload);

        OverlayClient[] targets;
        lock (_broadcastLock)
        {
            _clients.RemoveAll(c => c.Socket.State != WebSocketState.Open);
            targets = [.. _clients];
        }

        foreach (var c in targets)
            c.Enqueue(bytes, coalesceKey);
    }

    public Task RunBridgeAsync(
        string channel,
        Action<string, string> onStatusChanged,
        CancellationToken cancellationToken)
        => _bridgeClient.RunAsync(channel, ApiKey, onStatusChanged, cancellationToken);
}