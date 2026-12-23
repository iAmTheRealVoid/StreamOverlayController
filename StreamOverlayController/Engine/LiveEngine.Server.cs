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
            if (rawPath.Equals("/api/modules", StringComparison.OrdinalIgnoreCase))
            {
                byte[] modulesJson = await BuildModulesJsonAsync(ct);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.Headers.Add("Cache-Control", "no-store");
                ctx.Response.Headers.Add("X-Content-Type-Options", "nosniff");
                ctx.Response.ContentLength64 = modulesJson.Length;
                await ctx.Response.OutputStream.WriteAsync(modulesJson, ct);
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

    public Task RunBridgeAsync(
        string channel,
        Action<string, string> onStatusChanged,
        CancellationToken cancellationToken)
        => _bridgeClient.RunAsync(channel, ApiKey, onStatusChanged, cancellationToken);
}