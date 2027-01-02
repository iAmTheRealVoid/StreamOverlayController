namespace StreamOverlayController;

internal sealed class TtsBlocklistConfig
{
    public int UserCooldownSeconds { get; set; } = 5;
    public int DuplicateWindowSeconds { get; set; } = 15;
    public int AutoMuteViolations { get; set; } = 3;
    public int AutoMuteWindowSeconds { get; set; } = 120;
    public int AutoMuteDurationSeconds { get; set; } = 300;
    public List<string> BlockedWords { get; set; } = [];
    public List<string> BlockedExactWords { get; set; } = [];
    public List<string> MutedUsers { get; set; } = [];
}

internal sealed class TtsSpamFilter
{

    private sealed class CompiledConfig
    {
        public int UserCooldownSeconds { get; init; } = 5;
        public int DuplicateWindowSeconds { get; init; } = 15;
        public int AutoMuteViolations { get; init; } = 3;
        public int AutoMuteWindowSeconds { get; init; } = 120;
        public int AutoMuteDurationSeconds { get; init; } = 300;
        public string[] BlockedWords { get; init; } = [];
        public string[] BlockedWordsCompact { get; init; } = [];
        public Regex[] BlockedExactPatterns { get; init; } = [];
        public HashSet<string> MutedUsers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Regex SyllableFloodRegex =
        new(@"([a-z]{2,12})\1{3,}", RegexOptions.Compiled);

    private static readonly Regex BenignFilterExceptionsRegex =
        new(@"\bfasza(?:n|s|ul|sag|saga|sagu|bb|bban)?\b", RegexOptions.Compiled);

    private readonly string _appDataConfigPath;
    private readonly string _defaultConfigPath;
    private readonly object _configLock = new();
    private readonly object _stateLock = new();

    private CompiledConfig _config = BuildCompiledDefaults();
    private DateTime _lastWriteUtc = DateTime.MinValue;
    private string _loadedPath = "";

    private readonly Dictionary<string, DateTime> _lastSpokenByUser = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _lastSameUserMsg = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _globalRecentMsgs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<DateTime>> _violationTimestamps = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _autoMutedUntil = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastPruneUtc = DateTime.MinValue;

    public TtsSpamFilter(string appDataDir)
    {
        _appDataConfigPath = Path.Combine(appDataDir, "tts-blocklist.json");
        _defaultConfigPath = UiHelpers.ResolveTtsConfigPath("tts-blocklist.json");
    }

    private static TtsBlocklistConfig CreateDefaultConfig() => new()
    {
        UserCooldownSeconds = 5,
        DuplicateWindowSeconds = 15,
        AutoMuteViolations = 3,
        AutoMuteWindowSeconds = 120,
        AutoMuteDurationSeconds = 300,
        BlockedWords =
        [
            "allah akbar", "kill yourself", "nigger", "neger", "nigga",
            "buzi", "nyomorek", "nxomorek", "fityma", "hitler",
            "fasz", "geci", "kurva", "bazdmeg", "kocsog",
            "cigany", "zsido", "retard"
        ],
        BlockedExactWords = ["naci", "kys"],
        MutedUsers = []
    };

    private static CompiledConfig BuildCompiledDefaults() => Compile(CreateDefaultConfig());

    private static CompiledConfig Compile(TtsBlocklistConfig raw)
    {
        var blocked = raw.BlockedWords
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(NormalizeForFilter)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var compact = blocked
            .Where(w => !w.Contains(' ') && w.Length >= 4)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var exact = raw.BlockedExactWords
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(NormalizeForFilter)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Distinct(StringComparer.Ordinal)
            .Select(w => new Regex($@"\b{Regex.Escape(w)}\b", RegexOptions.Compiled))
            .ToArray();

        var muted = new HashSet<string>(
            raw.MutedUsers
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim().TrimStart('@')),
            StringComparer.OrdinalIgnoreCase);

        return new CompiledConfig
        {
            UserCooldownSeconds = Math.Max(0, raw.UserCooldownSeconds),
            DuplicateWindowSeconds = Math.Max(0, raw.DuplicateWindowSeconds),
            AutoMuteViolations = Math.Max(1, raw.AutoMuteViolations),
            AutoMuteWindowSeconds = Math.Max(10, raw.AutoMuteWindowSeconds),
            AutoMuteDurationSeconds = Math.Max(10, raw.AutoMuteDurationSeconds),
            BlockedWords = blocked,
            BlockedWordsCompact = compact,
            BlockedExactPatterns = exact,
            MutedUsers = muted
        };
    }

    private CompiledConfig GetConfig()
    {
        lock (_configLock)
        {
            string activePath = EnsureConfigPath();
            if (string.IsNullOrEmpty(activePath) || !File.Exists(activePath))
                return _config;

            try
            {
                DateTime writeUtc = File.GetLastWriteTimeUtc(activePath);
                if (activePath == _loadedPath && writeUtc == _lastWriteUtc)
                    return _config;

                string json = File.ReadAllText(activePath, Encoding.UTF8);
                var parsed = JsonSerializer.Deserialize<TtsBlocklistConfig>(json, UiHelpers.JsonReadOptions);
                if (parsed is not null)
                {
                    parsed.BlockedWords ??= [];
                    parsed.BlockedExactWords ??= [];
                    parsed.MutedUsers ??= [];
                    _config = Compile(parsed);
                    _lastWriteUtc = writeUtc;
                    _loadedPath = activePath;
                }
            }
            catch
            {
                // Hibás vagy félkész JSON szerkesztésnél marad az előző érvényes lista
            }

            return _config;
        }
    }

    public TtsBlocklistConfig LoadEditableConfig()
    {
        lock (_configLock)
        {
            string activePath = EnsureConfigPath();
            if (!string.IsNullOrEmpty(activePath) && File.Exists(activePath))
            {
                try
                {
                    string json = File.ReadAllText(activePath, Encoding.UTF8);
                    var parsed = JsonSerializer.Deserialize<TtsBlocklistConfig>(json, UiHelpers.JsonReadOptions);
                    if (parsed is not null)
                    {
                        parsed.BlockedWords ??= [];
                        parsed.BlockedExactWords ??= [];
                        parsed.MutedUsers ??= [];
                        return parsed;
                    }
                }
                catch
                {
                }
            }

            return CreateDefaultConfig();
        }
    }

    public void SaveConfig(TtsBlocklistConfig config)
    {
        config.BlockedWords = (config.BlockedWords ?? [])
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(w => w.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        config.BlockedExactWords = (config.BlockedExactWords ?? [])
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(w => w.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        config.MutedUsers = (config.MutedUsers ?? [])
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim().TrimStart('@'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        config.UserCooldownSeconds = Math.Max(0, config.UserCooldownSeconds);
        config.DuplicateWindowSeconds = Math.Max(0, config.DuplicateWindowSeconds);
        config.AutoMuteViolations = Math.Max(1, config.AutoMuteViolations);
        config.AutoMuteWindowSeconds = Math.Max(10, config.AutoMuteWindowSeconds);
        config.AutoMuteDurationSeconds = Math.Max(10, config.AutoMuteDurationSeconds);

        lock (_configLock)
        {
            string? dir = Path.GetDirectoryName(_appDataConfigPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(config, UiHelpers.JsonWriteOptions);
            UiHelpers.WriteFileAtomic(_appDataConfigPath, json);
            _config = Compile(config);
            _loadedPath = _appDataConfigPath;
            _lastWriteUtc = File.GetLastWriteTimeUtc(_appDataConfigPath);
        }
    }

    public bool MuteUser(string userKeyOrName)
    {
        string clean = (userKeyOrName ?? "").Trim().TrimStart('@');
        if (clean.Length == 0)
            return false;

        var cfg = LoadEditableConfig();
        if (cfg.MutedUsers.Any(u => u.Equals(clean, StringComparison.OrdinalIgnoreCase)))
            return false;

        cfg.MutedUsers.Add(clean);
        SaveConfig(cfg);
        return true;
    }

    public bool UnmuteUser(string userKeyOrName)
    {
        string clean = (userKeyOrName ?? "").Trim().TrimStart('@');
        if (clean.Length == 0)
            return false;

        bool removed;
        var cfg = LoadEditableConfig();
        removed = cfg.MutedUsers.RemoveAll(u => u.Equals(clean, StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed)
            SaveConfig(cfg);

        lock (_stateLock)
        {
            removed |= _autoMutedUntil.Remove(clean);
            _violationTimestamps.Remove(clean);
        }

        return removed;
    }

    public void ClearAutoMute(string userKey)
    {
        string clean = (userKey ?? "").Trim().TrimStart('@');
        if (clean.Length == 0)
            return;

        lock (_stateLock)
        {
            _autoMutedUntil.Remove(clean);
            _violationTimestamps.Remove(clean);
        }
    }

    public List<(string UserKey, int RemainingSeconds)> GetActiveAutoMutes()
    {
        DateTime now = DateTime.UtcNow;
        var list = new List<(string UserKey, int RemainingSeconds)>();
        lock (_stateLock)
        {
            PruneDateDict(_autoMutedUntil, now);
            foreach (var kv in _autoMutedUntil)
            {
                int sec = (int)Math.Ceiling((kv.Value - now).TotalSeconds);
                if (sec > 0)
                    list.Add((kv.Key, sec));
            }
        }

        list.Sort((a, b) => b.RemainingSeconds.CompareTo(a.RemainingSeconds));
        return list;
    }

    public (int CooldownSec, int DupSec, int BlockedWordsCount, int MutedCount, int ActiveAutoMuteCount) GetSummaryStats()
    {
        var cfg = GetConfig();
        int autoCount = GetActiveAutoMutes().Count;
        return (
            cfg.UserCooldownSeconds,
            cfg.DuplicateWindowSeconds,
            cfg.BlockedWords.Length + cfg.BlockedExactPatterns.Length,
            cfg.MutedUsers.Count,
            autoCount);
    }

    private string EnsureConfigPath()
    {
        if (File.Exists(_appDataConfigPath))
            return _appDataConfigPath;

        if (File.Exists(_defaultConfigPath))
        {
            try
            {
                string? dir = Path.GetDirectoryName(_appDataConfigPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.Copy(_defaultConfigPath, _appDataConfigPath, overwrite: false);
                return _appDataConfigPath;
            }
            catch
            {
                return _defaultConfigPath;
            }
        }

        return "";
    }

    public static string NormalizeForFilter(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        string s = TtsTextProcessor.NormalizeConfusableText(input, forUsername: true)
            .ToLowerInvariant();

        var sb = new StringBuilder(s.Length);
        char prev = '\0';
        int runLen = 0;

        foreach (char rawCh in s)
        {
            char ch = rawCh switch
            {
                'á' or 'à' or 'â' or 'ã' or 'ä' or 'å' or '4' or '@' => 'a',
                'é' or 'è' or 'ê' or 'ë' or '3' => 'e',
                'í' or 'ì' or 'î' or 'ï' or '1' => 'i',
                'ó' or 'ò' or 'ô' or 'õ' or 'ö' or 'ő' or '0' => 'o',
                'ú' or 'ù' or 'û' or 'ü' or 'ű' => 'u',
                '5' or '$' => 's',
                '7' => 't',
                _ => rawCh
            };

            if (char.IsAsciiLetter(ch))
            {
                if (ch == prev)
                {
                    runLen++;
                    // 3+ egymást követő azonos betű összevonása 1-re (pl. buuuziii -> buzi)
                    if (runLen >= 3)
                        continue;
                }
                else
                {
                    prev = ch;
                    runLen = 1;
                }

                sb.Append(ch);
            }
            else
            {
                prev = '\0';
                runLen = 0;
                if (sb.Length > 0 && sb[^1] != ' ')
                    sb.Append(' ');
            }
        }

        string collapsed = sb.ToString().Trim();
        // Ha a 3+ ismétlés miatt maradt 2 azonos betű (pl. buuzii), egy extra 1-re összevonható változat helyett
        // itt explicit összevonjuk a 3+-os szekvenciákat már az eredeti inputban.
        return Regex.Replace(collapsed, @"([a-z])\1+", m => m.Length >= 3 ? m.Groups[1].Value : m.Value);
    }

    private static string CollapseRepeatsAggressive(string normalized)
        => Regex.Replace(normalized, @"([a-z])\1+", "$1");

    public bool IsBlockedNickname(string? rawOrCleanedName)
    {
        if (string.IsNullOrWhiteSpace(rawOrCleanedName))
            return false;

        var cfg = GetConfig();
        return MatchesBlockedWords(cfg, rawOrCleanedName);
    }

    public bool ShouldAllowMessage(
        string userKey,
        string? username,
        string? rawMessage,
        string cleanedMessage,
        bool isTest,
        out string blockReason)
    {
        blockReason = "";
        if (isTest)
            return true;

        var cfg = GetConfig();
        DateTime now = DateTime.UtcNow;
        string normalizedUserKey = string.IsNullOrWhiteSpace(userKey) ? "unknown" : userKey.Trim();
        string normalizedUserName = (username ?? "").Trim().TrimStart('@');

        lock (_stateLock)
        {
            PruneOldEntries(now);

            if (cfg.MutedUsers.Contains(normalizedUserKey) ||
                (!string.IsNullOrEmpty(normalizedUserName) && cfg.MutedUsers.Contains(normalizedUserName)))
            {
                blockReason = "muted_user";
                return false;
            }

            if (_autoMutedUntil.TryGetValue(normalizedUserKey, out DateTime mutedUntil))
            {
                if (now < mutedUntil)
                {
                    blockReason = "auto_muted";
                    return false;
                }
                _autoMutedUntil.Remove(normalizedUserKey);
            }

            if (ContainsBlockedScriptOrSymbol(rawMessage))
            {
                RecordViolation(cfg, normalizedUserKey, now);
                blockReason = "non_latin_script";
                return false;
            }

            if (MatchesBlockedWords(cfg, rawMessage) || MatchesBlockedWords(cfg, cleanedMessage))
            {
                RecordViolation(cfg, normalizedUserKey, now);
                blockReason = "blocked_word";
                return false;
            }

            if (IsWordFlood(cleanedMessage))
            {
                RecordViolation(cfg, normalizedUserKey, now);
                blockReason = "word_flood";
                return false;
            }

            if (IsSyllableFlood(cleanedMessage))
            {
                RecordViolation(cfg, normalizedUserKey, now);
                blockReason = "syllable_flood";
                return false;
            }

            string canonical = CanonicalizeForDuplicate(cleanedMessage);
            if (cfg.DuplicateWindowSeconds > 0 && canonical.Length > 0)
            {
                TimeSpan dupWindow = TimeSpan.FromSeconds(cfg.DuplicateWindowSeconds);
                string userMsgKey = $"{normalizedUserKey}\u0001{canonical}";

                if (_lastSameUserMsg.TryGetValue(userMsgKey, out DateTime lastUserMsgAt) &&
                    now - lastUserMsgAt < dupWindow)
                {
                    blockReason = "duplicate_user";
                    return false;
                }

                if (canonical.Length >= 8 &&
                    _globalRecentMsgs.TryGetValue(canonical, out DateTime lastGlobalAt) &&
                    now - lastGlobalAt < dupWindow)
                {
                    blockReason = "duplicate_global";
                    return false;
                }
            }

            if (cfg.UserCooldownSeconds > 0 &&
                _lastSpokenByUser.TryGetValue(normalizedUserKey, out DateTime lastSpokenAt) &&
                now - lastSpokenAt < TimeSpan.FromSeconds(cfg.UserCooldownSeconds))
            {
                blockReason = "user_cooldown";
                return false;
            }

            _lastSpokenByUser[normalizedUserKey] = now;
            if (canonical.Length > 0)
            {
                _lastSameUserMsg[$"{normalizedUserKey}\u0001{canonical}"] = now;
                _globalRecentMsgs[canonical] = now;
            }

            return true;
        }
    }

    private void RecordViolation(CompiledConfig cfg, string userKey, DateTime now)
    {
        if (!_violationTimestamps.TryGetValue(userKey, out var list))
        {
            list = [];
            _violationTimestamps[userKey] = list;
        }

        DateTime cutoff = now.AddSeconds(-cfg.AutoMuteWindowSeconds);
        list.RemoveAll(ts => ts < cutoff);
        list.Add(now);

        if (list.Count >= cfg.AutoMuteViolations)
        {
            _autoMutedUntil[userKey] = now.AddSeconds(cfg.AutoMuteDurationSeconds);
            list.Clear();
        }
    }

    private void PruneOldEntries(DateTime now)
    {
        if (now - _lastPruneUtc < TimeSpan.FromMinutes(1))
            return;
        _lastPruneUtc = now;

        DateTime cutoff = now.AddMinutes(-10);
        PruneDateDict(_lastSpokenByUser, cutoff);
        PruneDateDict(_lastSameUserMsg, cutoff);
        PruneDateDict(_globalRecentMsgs, cutoff);
        PruneDateDict(_autoMutedUntil, now);

        List<string>? staleViolations = null;
        foreach (var kv in _violationTimestamps)
        {
            kv.Value.RemoveAll(ts => ts < cutoff);
            if (kv.Value.Count == 0)
                (staleViolations ??= []).Add(kv.Key);
        }
        if (staleViolations is not null)
        {
            foreach (string key in staleViolations)
                _violationTimestamps.Remove(key);
        }
    }

    private static void PruneDateDict(Dictionary<string, DateTime> dict, DateTime cutoff)
    {
        List<string>? toRemove = null;
        foreach (var kv in dict)
        {
            if (kv.Value < cutoff)
                (toRemove ??= []).Add(kv.Key);
        }
        if (toRemove is not null)
        {
            foreach (string key in toRemove)
                dict.Remove(key);
        }
    }

    private static bool MatchesBlockedWords(CompiledConfig cfg, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string spaced = NormalizeForFilter(text);
        if (spaced.Length == 0)
            return false;

        spaced = Regex.Replace(BenignFilterExceptionsRegex.Replace(spaced, " "), @"\s+", " ").Trim();
        if (spaced.Length == 0)
            return false;

        string compact = spaced.Replace(" ", "");
        string squeezedSpaced = CollapseRepeatsAggressive(spaced);
        string squeezedCompact = squeezedSpaced.Replace(" ", "");

        foreach (string word in cfg.BlockedWords)
        {
            if (spaced.Contains(word, StringComparison.Ordinal))
                return true;

            string squeezedWord = CollapseRepeatsAggressive(word);
            if (squeezedWord.Length >= 4 && squeezedSpaced.Contains(squeezedWord, StringComparison.Ordinal))
                return true;
        }

        foreach (string word in cfg.BlockedWordsCompact)
        {
            if (compact.Contains(word, StringComparison.Ordinal))
                return true;

            string squeezedWord = CollapseRepeatsAggressive(word);
            if (squeezedWord.Length >= 4 && squeezedCompact.Contains(squeezedWord, StringComparison.Ordinal))
                return true;
        }

        foreach (Regex rx in cfg.BlockedExactPatterns)
        {
            if (rx.IsMatch(spaced))
                return true;
        }

        return false;
    }

    private static bool ContainsBlockedScriptOrSymbol(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return false;

        int nonLatinCount = 0;
        foreach (char c in raw)
        {
            if (c is '\u534D' or '\u5350') // 卍, 卐
                return true;

            if (IsBlockedScriptChar(c))
            {
                nonLatinCount++;
                if (nonLatinCount >= 2)
                    return true;
            }
        }

        return false;
    }

    private static bool IsBlockedScriptChar(char c)
    {
        return (c >= '\u3040' && c <= '\u30FF') || // Hiragana + Katakana
               (c >= '\u3400' && c <= '\u4DBF') || // CJK Extension A
               (c >= '\u4E00' && c <= '\u9FFF') || // CJK Unified Ideographs
               (c >= '\uFF66' && c <= '\uFF9F') || // Halfwidth Katakana
               (c >= '\uAC00' && c <= '\uD7AF') || // Hangul Syllables
               (c >= '\u0590' && c <= '\u06FF') || // Hebrew + Arabic
               (c >= '\u0750' && c <= '\u077F') || // Arabic Supplement
               (c >= '\uFB50' && c <= '\uFDFF') || // Arabic Presentation Forms-A
               (c >= '\uFE70' && c <= '\uFEFF') || // Arabic Presentation Forms-B
               (c >= '\u0400' && c <= '\u04FF') || // Cyrillic
               (c >= '\u0900' && c <= '\u097F') || // Devanagari
               (c >= '\u0E00' && c <= '\u0E7F') || // Thai
               (c >= '\u1000' && c <= '\u109F') || // Myanmar
               (c >= '\u1200' && c <= '\u137F');   // Ethiopic
    }

    private static bool IsWordFlood(string cleanedMessage)
    {
        if (string.IsNullOrWhiteSpace(cleanedMessage))
            return false;

        var words = Regex.Matches(cleanedMessage.ToLowerInvariant(), @"[\p{L}\p{N}]+")
            .Select(m => m.Value)
            .ToArray();

        if (words.Length < 5)
            return false;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int maxWordCount = 0;
        foreach (string w in words)
        {
            int next = counts.GetValueOrDefault(w, 0) + 1;
            counts[w] = next;
            if (next > maxWordCount)
                maxWordCount = next;
        }

        if (maxWordCount >= 4 && (double)maxWordCount / words.Length >= 0.55)
            return true;

        if (words.Length >= 6 && (double)counts.Count / words.Length <= 0.35)
            return true;

        var bigrams = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < words.Length - 1; i++)
        {
            string bg = $"{words[i]} {words[i + 1]}";
            int next = bigrams.GetValueOrDefault(bg, 0) + 1;
            if (next >= 3)
                return true;
            bigrams[bg] = next;
        }

        return false;
    }

    private static bool IsSyllableFlood(string cleanedMessage)
    {
        if (string.IsNullOrWhiteSpace(cleanedMessage))
            return false;

        string normalized = NormalizeForFilter(cleanedMessage);
        if (normalized.Length < 12)
            return false;

        foreach (string token in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length >= 12 && SyllableFloodRegex.IsMatch(token))
                return true;
        }

        string compact = normalized.Replace(" ", "");
        return compact.Length >= 12 && SyllableFloodRegex.IsMatch(compact);
    }

    private static string CanonicalizeForDuplicate(string cleanedMessage)
    {
        if (string.IsNullOrWhiteSpace(cleanedMessage))
            return "";

        string normalized = NormalizeForFilter(cleanedMessage);
        return normalized.Replace(" ", "");
    }
}

