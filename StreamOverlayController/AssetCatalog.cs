namespace StreamOverlayController;

internal static class AssetCatalog
{
    private sealed class GiftJsonRoot
    {
        public List<GiftJsonItem>? Gifts { get; set; }
    }

    private sealed class GiftJsonItem
    {
        public long Id { get; set; }
        public string Slug { get; set; } = "";
        public string Name { get; set; } = "";
        public string EnName { get; set; } = "";
        public string File { get; set; } = "";
        public int Coins { get; set; } = 1;
    }

    private static readonly Lazy<string?> AssetsRootLazy = new(FindAssetsRoot);
    private static List<GiftJsonItem>? _cachedGifts;
    private static readonly object CacheLock = new();

    internal static string? AssetsRoot => AssetsRootLazy.Value;

    /// <summary>
    /// Megkeres egy fájlt az Assets mappán belül (pl. "coin.png" vagy "gifts/rose.png").
    /// Ha az almappában nem található, az Assets gyökerében is ellenőrzi.
    /// </summary>
    internal static string? ResolvePath(string relativePath)
    {
        string? root = AssetsRoot;
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(relativePath))
            return null;

        string normalized = relativePath.TrimStart('/', '\\')
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        string direct = Path.Combine(root, normalized);
        if (File.Exists(direct))
            return direct;

        string fileNameOnly = Path.GetFileName(normalized);
        if (!string.Equals(normalized, fileNameOnly, StringComparison.OrdinalIgnoreCase))
        {
            string inRoot = Path.Combine(root, fileNameOnly);
            if (File.Exists(inRoot))
                return inRoot;
        }

        return null;
    }

    /// <summary>
    /// Visszaadja az ajándék webes URL-jét az overlay számára (/gifts/...) név, angol név vagy slug alapján.
    /// </summary>
    internal static string ResolveGiftWebUrl(string giftName, string rawGiftImageUrl = "")
    {
        if (!string.IsNullOrWhiteSpace(rawGiftImageUrl) &&
            (rawGiftImageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             rawGiftImageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
             rawGiftImageUrl.StartsWith("/gifts/", StringComparison.OrdinalIgnoreCase)))
        {
            return rawGiftImageUrl;
        }

        if (string.IsNullOrWhiteSpace(giftName))
            return "";

        var items = GetOrLoadGiftItems();
        var match = items.FirstOrDefault(g =>
            !string.IsNullOrWhiteSpace(g.File) &&
            (string.Equals(g.Name, giftName, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(g.EnName, giftName, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(g.Slug, giftName, StringComparison.OrdinalIgnoreCase)));

        if (match is not null)
            return "/gifts/" + match.File;

        // Tartalék: keresés a PNG fájlnevek között az Assets/gifts mappában
        string? giftsDir = GetGiftsDirectory();
        if (giftsDir is not null && Directory.Exists(giftsDir))
        {
            string targetNorm = Regex.Replace(giftName.ToLowerInvariant(), @"[^a-z0-9]+", "");
            string? fileMatch = Directory.GetFiles(giftsDir, "*.png").FirstOrDefault(f =>
            {
                string withoutId = Regex.Replace(Path.GetFileNameWithoutExtension(f), @"[-_]\d+$", "");
                string fileNorm = Regex.Replace(withoutId.ToLowerInvariant(), @"[^a-z0-9]+", "");
                return fileNorm == targetNorm || fileNorm.Contains(targetNorm);
            });

            if (fileMatch is not null)
                return "/gifts/" + Path.GetFileName(fileMatch);
        }

        return "";
    }

    /// <summary>
    /// Betölti az UI katalóguslistát a választott nyelven (magyar vagy angol névvel).
    /// </summary>
    internal static List<GiftCatalogEntry> BuildUiCatalog(bool useHungarian)
    {
        var result = new List<GiftCatalogEntry>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var items = GetOrLoadGiftItems()
            .OrderBy(g => useHungarian ? g.Name : (string.IsNullOrWhiteSpace(g.EnName) ? g.Name : g.EnName),
                     StringComparer.CurrentCultureIgnoreCase);

        foreach (var item in items)
        {
            string displayName = useHungarian
                ? (string.IsNullOrWhiteSpace(item.Name) ? item.EnName : item.Name)
                : (string.IsNullOrWhiteSpace(item.EnName) ? item.Name : item.EnName);

            displayName = (displayName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(displayName) || !seenNames.Add(displayName))
                continue;

            string? fullPath = string.IsNullOrWhiteSpace(item.File)
                ? null
                : ResolvePath($"gifts/{item.File}");

            result.Add(new GiftCatalogEntry
            {
                Name = displayName,
                FullImagePath = fullPath ?? "",
                WebImageUrl = string.IsNullOrWhiteSpace(item.File) ? "" : "/gifts/" + item.File,
                Coins = Math.Max(1, item.Coins),
                PreviewImage = LoadFrozenBitmap(fullPath)
            });
        }

        if (result.Count == 0)
        {
            string? giftsDir = GetGiftsDirectory();
            if (giftsDir is not null && Directory.Exists(giftsDir))
            {
                foreach (var file in Directory.GetFiles(giftsDir, "*.png").OrderBy(f => f))
                {
                    string withoutId = Regex.Replace(Path.GetFileNameWithoutExtension(file), @"[-_]\d+$", "");
                    string cleanName = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
                        withoutId.Replace('-', ' ').Replace('_', ' ').Trim().ToLowerInvariant());

                    if (string.IsNullOrWhiteSpace(cleanName) || !seenNames.Add(cleanName))
                        continue;

                    result.Add(new GiftCatalogEntry
                    {
                        Name = cleanName,
                        FullImagePath = file,
                        WebImageUrl = "/gifts/" + Path.GetFileName(file),
                        Coins = 1,
                        PreviewImage = LoadFrozenBitmap(file)
                    });
                }
            }
        }

        if (result.Count == 0)
        {
            result.Add(new GiftCatalogEntry { Name = "Rózsa", Coins = 1 });
            result.Add(new GiftCatalogEntry { Name = "TikTok", Coins = 1 });
            result.Add(new GiftCatalogEntry { Name = "Parfüm", Coins = 20 });
            result.Add(new GiftCatalogEntry { Name = "Galaxis", Coins = 1000 });
        }

        return result;
    }
    internal static bool TryGetGiftById(long id, out (string Name, string EnName, int Coins) gift)
    {
        var item = id > 0 ? GetOrLoadGiftItems().FirstOrDefault(g => g.Id == id) : null;
        gift = item is null ? default : (item.Name, item.EnName, Math.Max(1, item.Coins));
        return item is not null;
    }
    private static List<GiftJsonItem> GetOrLoadGiftItems()
    {
        lock (CacheLock)
        {
            if (_cachedGifts is not null)
                return _cachedGifts;

            _cachedGifts = [];
            string? jsonPath = ResolvePath("gifts.json") ?? ResolvePath("gifts/gifts.json");
            if (jsonPath is null)
                return _cachedGifts;

            try
            {
                string json = File.ReadAllText(jsonPath);
                var root = JsonSerializer.Deserialize<GiftJsonRoot>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (root?.Gifts is not null)
                    _cachedGifts = root.Gifts;
            }
            catch
            {
            }

            return _cachedGifts;
        }

    }

    private static string? GetGiftsDirectory()
    {
        string? root = AssetsRoot;
        if (root is null)
            return null;

        string sub = Path.Combine(root, "gifts");
        return Directory.Exists(sub) ? sub : root;
    }

    internal static BitmapImage? LoadFrozenBitmap(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindAssetsRoot()
    {
        string direct = Path.Combine(AppContext.BaseDirectory, "Assets");
        if (Directory.Exists(direct))
            return direct;

        string? projectRoot = LiveEngine.FindProjectRoot(AppContext.BaseDirectory)
                              ?? LiveEngine.FindProjectRoot(Directory.GetCurrentDirectory());
        if (projectRoot is not null)
        {
            string fromRoot = Path.Combine(projectRoot, "Assets");
            if (Directory.Exists(fromRoot))
                return fromRoot;
        }

        return null;
    }
}