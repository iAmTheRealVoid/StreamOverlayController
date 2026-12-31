namespace StreamOverlayController.Services;

public sealed class MyInstantSearchResult
{
    public string Title { get; set; } = "";
    public string Mp3Url { get; set; } = "";
}

public sealed class MyInstantsService : IDisposable
{
    private static readonly HttpClient Http = CreateHttpClient();
    private const int MaxHtmlBytes = 2 * 1024 * 1024;
    private const int MaxAudioBytes = 12 * 1024 * 1024;

    private CancellationTokenSource? _previewCts;

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        return client;
    }

    public async Task<List<MyInstantSearchResult>> SearchAsync(string query, CancellationToken ct = default)
    {
        string trimmed = (query ?? "").Trim();
        string url = string.IsNullOrWhiteSpace(trimmed)
            ? "https://www.myinstants.com/en/index/hu/"
            : $"https://www.myinstants.com/en/search/?name={Uri.EscapeDataString(trimmed)}";

        string html = Encoding.UTF8.GetString(await DownloadAsync(new Uri(url), MaxHtmlBytes, ct));

        var matches = Regex.Matches(
            html,
            @"play\('(?<mp3>/media/sounds/[^']+\.mp3)'[^>]*\).*?class=""instant-link[^""]*""[^>]*>(?<title>[^<]+)</a>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

        var list = new List<MyInstantSearchResult>();
        foreach (Match m in matches)
        {
            string rawMp3 = m.Groups["mp3"].Value.Trim();
            string title = WebUtility.HtmlDecode(m.Groups["title"].Value).Trim();
            if (string.IsNullOrWhiteSpace(rawMp3) || string.IsNullOrWhiteSpace(title))
                continue;

            string fullMp3 = rawMp3.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? rawMp3
                : "https://www.myinstants.com" + rawMp3;

            if (list.All(x => x.Mp3Url != fullMp3))
                list.Add(new MyInstantSearchResult { Title = title, Mp3Url = fullMp3 });

            if (list.Count >= 25)
                break;
        }

        return list;
    }

    public async Task PreviewAsync(string mp3Url, double volume = 0.8)
    {
        if (string.IsNullOrWhiteSpace(mp3Url))
            return;

        try
        {
            _previewCts?.Cancel();
            _previewCts?.Dispose();
        }
        catch
        {
        }

        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;

        try
        {
            byte[] bytes = await DownloadAudioAsync(mp3Url, token);
            await LocalSoundPlayer.PlayMp3BytesAsync(bytes, volume, token);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    public async Task<string> DownloadToAssetsAsync(MyInstantSearchResult item, string assetsDir, CancellationToken ct = default)
    {
        Directory.CreateDirectory(assetsDir);
        byte[] bytes = await DownloadAudioAsync(item.Mp3Url, ct);

        string safeName = Regex.Replace(item.Title, @"[^\w\-]", "_");
        if (safeName.Length > 60) safeName = safeName[..60];
        string fileName = $"mi_{safeName}_{Guid.NewGuid():N}.mp3";
        string destFile = Path.Combine(assetsDir, fileName);

        await File.WriteAllBytesAsync(destFile, bytes, ct);
        return fileName;
    }

    private static async Task<byte[]> DownloadAudioAsync(string rawUrl, CancellationToken ct)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var url)
            || !url.AbsolutePath.StartsWith("/media/sounds/", StringComparison.Ordinal)
            || !url.AbsolutePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsupported sound URL.");

        byte[] bytes = await DownloadAsync(url, MaxAudioBytes, ct);
        bool id3 = bytes.Length > 10 && bytes.AsSpan(0, 3).SequenceEqual("ID3"u8);
        bool mpeg = bytes.Length > 4 && bytes[0] == 0xff && (bytes[1] & 0xe0) == 0xe0;
        if (!id3 && !mpeg)
            throw new InvalidDataException("Unsupported audio data.");
        return bytes;
    }

    private static async Task<byte[]> DownloadAsync(Uri url, int limit, CancellationToken ct)
    {
        if (url.Scheme != Uri.UriSchemeHttps
            || !url.Host.Equals("www.myinstants.com", StringComparison.OrdinalIgnoreCase)
            || !url.IsDefaultPort || !string.IsNullOrEmpty(url.UserInfo))
            throw new InvalidDataException("Unexpected MyInstants destination.");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("The response exceeds the download size limit.");

        await using var remote = await response.Content.ReadAsStreamAsync(deadline.Token);
        using var memory = new MemoryStream();
        byte[] buffer = new byte[16384];
        int read;
        while ((read = await remote.ReadAsync(buffer, deadline.Token)) > 0)
        {
            if (memory.Length + read > limit)
                throw new InvalidDataException("The response exceeds the download size limit.");
            memory.Write(buffer, 0, read);
        }
        return memory.ToArray();
    }

    public void Dispose()
    {
        try
        {
            _previewCts?.Cancel();
            _previewCts?.Dispose();
        }
        catch
        {
        }
    }
}