using System.Net.Http;

namespace StreamOverlayController.Services;
public sealed class MyInstantSearchResult
{
    public string Title { get; set; } = "";
    public string Mp3Url { get; set; } = "";
}

public sealed class MyInstantsService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(12)
    };

    private CancellationTokenSource? _previewCts;

    public async Task<List<MyInstantSearchResult>> SearchAsync(string query, CancellationToken ct = default)
    {
        string trimmed = (query ?? "").Trim();
        string url = string.IsNullOrWhiteSpace(trimmed)
            ? "https://www.myinstants.com/en/index/hu/"
            : $"https://www.myinstants.com/en/search/?name={Uri.EscapeDataString(trimmed)}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

        using var resp = await Http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        string html = await resp.Content.ReadAsStringAsync(ct);

        var matches = Regex.Matches(
            html,
            @"play\('(?<mp3>/media/sounds/[^']+\.mp3)'[^>]*\).*?class=""instant-link[^""]*""[^>]*>(?<title>[^<]+)</a>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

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
            byte[] bytes = await Http.GetByteArrayAsync(mp3Url, token);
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
        byte[] bytes = await Http.GetByteArrayAsync(item.Mp3Url, ct);

        string safeName = Regex.Replace(item.Title, @"[^\w\-]", "_");
        string fileName = $"mi_{safeName}.mp3";
        string destFile = Path.Combine(assetsDir, fileName);

        await File.WriteAllBytesAsync(destFile, bytes, ct);
        return fileName;
    }
}