namespace StreamOverlayController.Tts;

public sealed class EdgeNeuralTtsProvider : ITtsProvider
{
    private const string TrustedClientToken = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
    private const string ChromiumFullVersion = "143.0.3650.75";
    private const string SecMsGecVersion = "1-143.0.3650.75";
    private const long WinEpochTicksOffset = 11644473600L;

    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private static DateTime _lastRequestFinishedUtc = DateTime.MinValue;
    private static readonly TimeSpan MinDelayBetweenRequests = TimeSpan.FromMilliseconds(500);

    public string ProviderId => "edge-neural";

    public string DisplayName => "Microsoft Edge Neural TTS";

    public Task<byte[]> SynthesizeMp3Async(
        string text,
        string voiceName,
        CancellationToken cancellationToken = default)
        => SynthesizeMp3Async(text, voiceName, 1.0, 0, cancellationToken);

    public async Task<byte[]> SynthesizeMp3Async(
        string text,
        string voiceName,
        double rate,
        int pitchHz = 0,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            TimeSpan elapsed = DateTime.UtcNow - _lastRequestFinishedUtc;
            if (elapsed < MinDelayBetweenRequests)
            {
                await Task.Delay(MinDelayBetweenRequests - elapsed, cancellationToken);
            }

            const int maxAttempts = 4;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    return await SynthesizeSingleAttemptAsync(text, voiceName, rate, pitchHz, cancellationToken);
                }
                catch (WebSocketException ex) when (
                    attempt < maxAttempts &&
                    ex.Message.Contains("429", StringComparison.Ordinal))
                {
                    int baseDelayMs = attempt switch
                    {
                        1 => 1200,
                        2 => 2500,
                        _ => 4500
                    };
                    int jitterMs = Random.Shared.Next(150, 450);
                    await Task.Delay(TimeSpan.FromMilliseconds(baseDelayMs + jitterMs), cancellationToken);
                }
            }

            return [];
        }
        finally
        {
            _lastRequestFinishedUtc = DateTime.UtcNow;
            RequestGate.Release();
        }
    }

    private static async Task<byte[]> SynthesizeSingleAttemptAsync(
        string text,
        string voiceName,
        double rate,
        int pitchHz,
        CancellationToken cancellationToken)
    {
        string cleanVoice = string.IsNullOrWhiteSpace(voiceName) ? "hu-HU-TamasNeural" : voiceName.Trim();
        if (!Regex.IsMatch(cleanVoice, @"^[A-Za-z0-9-]+$"))
            cleanVoice = "hu-HU-TamasNeural";
        string lang = ExtractLocale(cleanVoice);
        string safeVoice = EscapeXml(cleanVoice);
        string safeLang = EscapeXml(lang);
        string ratePercent = FormatRatePercent(rate);
        string pitchAttr = FormatPitchHz(pitchHz);
        string escapedText = EscapeXml(text.Trim())
            .Replace("||BREAK||", " ");

        string requestId = Guid.NewGuid().ToString("N");
        string muid = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        string timestamp = DateTime.UtcNow.ToString(
            "ddd MMM dd yyyy HH:mm:ss 'GMT+0000 (Coordinated Universal Time)'",
            CultureInfo.InvariantCulture);

        string secMsGec = GenerateSecMsGec();
        string wsUrl =
            $"wss://api.msedgeservices.com/tts/cognitiveservices/websocket/v1" +
            $"?Ocp-Apim-Subscription-Key={TrustedClientToken}" +
            $"&Sec-MS-GEC={secMsGec}" +
            $"&Sec-MS-GEC-Version={SecMsGecVersion}" +
            $"&ConnectionId={requestId}";

        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Pragma", "no-cache");
        ws.Options.SetRequestHeader("Cache-Control", "no-cache");
        ws.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold");
        ws.Options.SetRequestHeader("Cookie", $"muid={muid};");
        ws.Options.SetRequestHeader(
            "User-Agent",
            $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/{ChromiumFullVersion}");
        ws.Options.SetRequestHeader("Accept-Encoding", "gzip, deflate, br");
        ws.Options.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");

        await ws.ConnectAsync(new Uri(wsUrl), cancellationToken);

        string configMessage =
            $"X-Timestamp:{timestamp}\r\n" +
            "Content-Type:application/json; charset=utf-8\r\n" +
            "Path:speech.config\r\n\r\n" +
            "{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},\"outputFormat\":\"audio-24khz-48kbitrate-mono-mp3\"}}}}";

        await SendTextAsync(ws, configMessage, cancellationToken);

        string ssml =
            $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='{safeLang}'>" +
            $"<voice name='{safeVoice}'>" +
            $"<prosody pitch='{pitchAttr}' rate='{ratePercent}' volume='+0%'>{escapedText}</prosody>" +
            "</voice></speak>";

        string ssmlMessage =
            $"X-RequestId:{requestId}\r\n" +
            "Content-Type:application/ssml+xml\r\n" +
            $"X-Timestamp:{timestamp}Z\r\n" +
            "Path:ssml\r\n\r\n" +
            ssml;

        await SendTextAsync(ws, ssmlMessage, cancellationToken);

        using var audioStream = new MemoryStream();
        var buffer = new byte[16384];

        while (ws.State == WebSocketState.Open)
        {
            using var msgBuffer = new MemoryStream();
            WebSocketReceiveResult result;

            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, cancellationToken);
                    return audioStream.ToArray();
                }

                if (result.Count > 0)
                {
                    msgBuffer.Write(buffer, 0, result.Count);
                }
            }
            while (!result.EndOfMessage);

            byte[] packet = msgBuffer.ToArray();

            if (result.MessageType == WebSocketMessageType.Text)
            {
                string textFrame = Encoding.UTF8.GetString(packet);
                if (textFrame.Contains("Path:turn.end", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
            }
            else if (result.MessageType == WebSocketMessageType.Binary && packet.Length > 2)
            {
                int headerLen = (packet[0] << 8) | packet[1];
                int audioOffset = 2 + headerLen;
                if (audioOffset < packet.Length)
                {
                    string header = Encoding.ASCII.GetString(packet, 2, headerLen);
                    if (header.Contains("Path:audio", StringComparison.OrdinalIgnoreCase))
                    {
                        audioStream.Write(packet, audioOffset, packet.Length - audioOffset);
                    }
                }
            }
        }

        if (ws.State == WebSocketState.Open)
        {
            try
            {
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
            }
            catch
            {
            }
        }

        return audioStream.ToArray();
    }

    private static string GenerateSecMsGec()
    {
        long unixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long ticks = unixSeconds + WinEpochTicksOffset;
        ticks -= ticks % 300;
        long windowsFileTimeTicks = ticks * 10_000_000L;

        string strToHash = $"{windowsFileTimeTicks}{TrustedClientToken}";
        byte[] hashBytes = SHA256.HashData(Encoding.ASCII.GetBytes(strToHash));
        return Convert.ToHexString(hashBytes);
    }

    private static Task SendTextAsync(ClientWebSocket ws, string message, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        return ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
    }

    private static string ExtractLocale(string voiceName)
    {
        var parts = voiceName.Split('-');
        return parts.Length >= 2 ? $"{parts[0]}-{parts[1]}" : "hu-HU";
    }

    private static string FormatRatePercent(double rate)
    {
        int pct = (int)Math.Round((rate - 1.0) * 100.0);
        return pct >= 0 ? $"+{pct}%" : $"{pct}%";
    }

    private static string FormatPitchHz(int pitchHz)
    {
        int clamped = Math.Clamp(pitchHz, -20, 20);
        return clamped >= 0 ? $"+{clamped}Hz" : $"{clamped}Hz";
    }

    private static string EscapeXml(string s) => s
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&apos;");
}