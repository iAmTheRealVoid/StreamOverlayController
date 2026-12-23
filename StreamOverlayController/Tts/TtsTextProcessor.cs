using System.Text;

namespace StreamOverlayController;

internal static class TtsTextProcessor
{
    private static readonly Random Rng = new();
    private static readonly object DictLock = new();

    private static readonly string[] NormalIntros = ["{0}: ", "{0} írja: ", "{0} mondja: "];
    private static readonly string[] QuestionIntros = ["{0} kérdezi: "];
    private static readonly string[] ReplyIntros = ["{0} válaszolja {1}{2}: ", "{0} üzeni {1}{2}: "];

    private static Dictionary<string, string> _speechReplacements = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _lastDictWriteUtc = DateTime.MinValue;

    private static Dictionary<string, string> GetDictionary()
    {
        string path = ResolveDictionaryPath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return _speechReplacements;

        try
        {
            DateTime writeUtc = File.GetLastWriteTimeUtc(path);
            if (writeUtc == _lastDictWriteUtc && _speechReplacements.Count > 0)
                return _speechReplacements;

            lock (DictLock)
            {
                writeUtc = File.GetLastWriteTimeUtc(path);
                if (writeUtc != _lastDictWriteUtc || _speechReplacements.Count == 0)
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    if (loaded is not null)
                    {
                        _speechReplacements = new Dictionary<string, string>(loaded, StringComparer.OrdinalIgnoreCase);
                        _lastDictWriteUtc = writeUtc;
                    }
                }
            }
        }
        catch
        {
            // Ha épp félkész mentés/elírás van a JSON-ban, marad az előző jó szótár
        }

        return _speechReplacements;
    }

    private static string ResolveDictionaryPath()
    {
        string inTts = Path.Combine(AppContext.BaseDirectory, "Tts", "tts-dictionary.json");
        if (File.Exists(inTts))
            return inTts;

        string root = Path.Combine(AppContext.BaseDirectory, "tts-dictionary.json");
        if (File.Exists(root))
            return root;

        return inTts;
    }

    public static (string CleanUser, string CleanText, string FinalSpeech, string SpeakerKey)? BuildSpeech(
        string? username,
        string? message,
        string? userId,
        string lastSpeakerKey,
        DateTime lastSpokenAtUtc,
        out bool updateSpeakerState)
    {
        updateSpeakerState = false;

        string cleanUser = CleanNameForSpeech(username);
        string rawTrimmed = (message ?? "").TrimStart();

        var replyMatch = Regex.Match(rawTrimmed, @"^@([\p{L}\p{N}._]{2,})\s*(.*)$");

        string cleanText;
        string intro = "";
        string speakerKey = !string.IsNullOrWhiteSpace(userId) ? userId.Trim() : cleanUser;

        if (replyMatch.Success)
        {
            string targetUser = CleanNameForSpeech(replyMatch.Groups[1].Value);
            cleanText = SanitizeForSpeech(replyMatch.Groups[2].Value);

            if (string.IsNullOrWhiteSpace(cleanText))
                return null;

            string suffix = GuessHungarianNakNek(targetUser);
            string template = ReplyIntros[Rng.Next(ReplyIntros.Length)];
            intro = string.Format(template, cleanUser, targetUser, suffix);
        }
        else
        {
            cleanText = SanitizeForSpeech(rawTrimmed);
            if (string.IsNullOrWhiteSpace(cleanText))
                return null;

            // IDEIGLENES: minden mondatnál mondja ki a nevet teszteléshez.
            if (cleanText.EndsWith('?'))
                intro = string.Format(QuestionIntros[0], cleanUser);
            else
                intro = string.Format(NormalIntros[Rng.Next(NormalIntros.Length)], cleanUser);

            updateSpeakerState = true;
        }

        string finalSpeech = string.IsNullOrEmpty(intro)
            ? cleanText
            : $"{intro}||BREAK||{cleanText}";

        return (cleanUser, cleanText, finalSpeech, speakerKey);
    }

    public static string CleanNameForSpeech(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return "néző";

        // Díszített Unicode betűtípusok (pl. 𝓐𝓷𝓷𝓾𝓼𝓴𝓪) visszaalakítása sima betűkké
        string normalized = rawName.Normalize(NormalizationForm.FormKC);

        string cleaned = Regex.Replace(normalized, @"[^\p{L}\s]", " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

        return string.IsNullOrWhiteSpace(cleaned) ? "néző" : cleaned;
    }

    public static string GuessHungarianNakNek(string name)
    {
        const string backVowels = "aáoóuúAÁOÓUÚ";
        const string frontVowels = "eéiíöőüűEÉIÍÖŐÜŰ";

        for (int i = name.Length - 1; i >= 0; i--)
        {
            if (backVowels.Contains(name[i])) return "nak";
            if (frontVowels.Contains(name[i])) return "nek";
        }

        return "nek";
    }

    public static string SanitizeForSpeech(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        string s = raw.Normalize(NormalizationForm.FormKC);

        // 1. Linkek törlése
        s = Regex.Replace(s, @"https?://\S+|www\.\S+", "", RegexOptions.IgnoreCase);

        // 2. Emojik és piktogramok törlése
        s = Regex.Replace(s, @"[\p{Cs}\p{So}\p{Sk}]", "");

        // 3. Kóbor @ jelek eltávolítása
        s = s.Replace("@", "");

        // 4. Hosszú hahotázás lerövidítése 1 rövid alakra
        s = Regex.Replace(s, @"\b(ha){2,}\w*\b", "haha", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(he){2,}\w*\b", "hehe", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(hi){2,}\w*\b", "hihi", RegexOptions.IgnoreCase);

        // 4b. Kontextusfüggő "ez" -> "ízí" (csak önállóan vagy gaming szavak mellett)
        if (Regex.IsMatch(s, @"^\s*ez\s*[!.?]*$", RegexOptions.IgnoreCase))
        {
            s = "ízí";
        }
        else
        {
            s = Regex.Replace(s, @"\b(gg|ggwp|wp|so|too)\s+ez\b", "$1 ízí", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bez\s+(gg|ggwp|wp|win|game|clap|pz|pizi|peasy)\b", "ízí $1", RegexOptions.IgnoreCase);
        }

        // 5. Külső szótár alapú cserék (tts-dictionary.json, élő újratöltéssel)
        var dict = GetDictionary();
        if (dict.Count > 0)
        {
            s = Regex.Replace(s, @"\b[\p{L}\p{N}]+\b", match =>
                dict.TryGetValue(match.Value, out var replacement)
                    ? replacement
                    : match.Value);
        }

        // 6. Ismétlődő írásjelek összevonása max. 1-re
        s = Regex.Replace(s, @"([!?.,;:])\1+", "$1");

        // 7. Elnyújtott betűismétlés csökkentése max. 2-re
        s = Regex.Replace(s, @"(\p{L})\1{2,}", "$1$1");

        // 8. Felesleges szóközök összevonása
        s = Regex.Replace(s, @"\s+", " ").Trim();

        // 9. Ha nem maradt betű vagy szám, ne olvassa fel
        if (!Regex.IsMatch(s, @"[\p{L}\p{N}]"))
            return "";

        // 10. Hosszú üzenet levágása (max 160 karakter)
        const int maxLen = 160;
        if (s.Length > maxLen)
            s = s[..maxLen].TrimEnd();

        return s;
    }
}