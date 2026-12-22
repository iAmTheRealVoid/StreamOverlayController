namespace StreamOverlayController;

public sealed partial class LiveEngine
{
    private sealed record TtsQueueItem(string User, string UserId, string Text, string SpokenText, bool IsTest);

    private static readonly EdgeNeuralTtsProvider NeuralTts = new();
    private readonly Dictionary<string, string> _userDisplayNames = new(StringComparer.OrdinalIgnoreCase);

    private string ResolveUserKey(string displayName, string? userId)
    {
        string key = string.IsNullOrWhiteSpace(userId) ? displayName : userId.Trim();
        lock (_stateLock)
        {
            _userDisplayNames[key] = displayName;
        }
        return key;
    }

    private string DisplayNameFor(string key) =>
        _userDisplayNames.TryGetValue(key, out var n) ? n : key;

    public void RegisterGift(string username, string giftName, int repeatCount, int coinsPerGift, string giftImageUrl = "", string userId = "", bool isTest = false, bool silent = false)
    {
        string cleanUser = string.IsNullOrWhiteSpace(username) ? AppLocalization.Get("viewer_fallback") : username.Trim();
        string userKey = ResolveUserKey(cleanUser, userId);
        string cleanGift = string.IsNullOrWhiteSpace(giftName) ? AppLocalization.Get("default_gift_name") : giftName.Trim();
        int count = Math.Max(1, repeatCount);
        int unitCoins = Math.Max(1, coinsPerGift);
        long totalCoins = (long)count * unitCoins;

        lock (_stateLock)
        {
            _userCoins[userKey] = _userCoins.GetValueOrDefault(userKey, 0) + totalCoins;
        }

        if (!silent)
        {
            _log(AppLocalization.Format("log_gift_received", cleanUser, cleanGift, count, totalCoins));
        }

        DateTime now = DateTime.UtcNow;
        bool shouldAlert = isTest;
        if (!shouldAlert && !silent)
        {
            lock (_stateLock)
            {
                if (!_lastGiftAlertAt.TryGetValue(userKey, out var prev) || (now - prev).TotalSeconds >= 2.0)
                {
                    _lastGiftAlertAt[userKey] = now;
                    shouldAlert = true;
                }
            }
        }

        if (shouldAlert)
        {
            string resolvedGiftImg = AssetCatalog.ResolveGiftWebUrl(cleanGift, giftImageUrl);
            if (string.IsNullOrWhiteSpace(resolvedGiftImg))
                resolvedGiftImg = "/coin.png";
            BroadcastJson(new
            {
                type = "alert",
                alertType = "gift",
                user = cleanUser,
                giftName = cleanGift,
                giftImageUrl = resolvedGiftImg,
                repeatCount = count,
                coins = totalCoins,
                soundUrl = GetCustomAlertSoundUrl(),
                isTest
            });
            PlayAlertSoundLocallyIfNoClient(GetCustomAlertSoundUrl());
        }

        RequestLeaderboardBroadcast();
    }

    public void RegisterFollow(string username, string avatarUrl = "", bool isTest = false)
    {
        string cleanUser = string.IsNullOrWhiteSpace(username) ? AppLocalization.Get("viewer_fallback") : username.Trim();

        if (!string.IsNullOrWhiteSpace(avatarUrl))
        {
            lock (_stateLock)
            {
                _userAvatars[cleanUser] = avatarUrl.Trim();
            }
        }

        DateTime now = DateTime.UtcNow;
        bool allow = isTest;
        if (!allow)
        {
            lock (_stateLock)
            {
                if (!_lastFollowAlertAt.TryGetValue(cleanUser, out var prev) || (now - prev).TotalSeconds >= 10.0)
                {
                    _lastFollowAlertAt[cleanUser] = now;
                    allow = true;
                }
            }
        }

        if (!allow)
            return;

        _log(AppLocalization.Format("log_follow_received", cleanUser));

        string resolvedIconUrl = "";
        if (_useFollowerAvatar && !string.IsNullOrWhiteSpace(avatarUrl))
        {
            resolvedIconUrl = avatarUrl.Trim();
        }
        else if (!string.IsNullOrEmpty(_customFollowIconUrl))
        {
            resolvedIconUrl = _customFollowIconUrl;
        }

        BroadcastJson(new
        {
            type = "alert",
            alertType = "follow",
            user = cleanUser,
            avatarUrl = resolvedIconUrl,
            soundUrl = GetCustomFollowSoundUrl()
        });
        PlayAlertSoundLocallyIfNoClient(GetCustomFollowSoundUrl());
    }

    public void RegisterLike(string username, int likeCount, long totalLikeCountFromEvent = 0, string userId = "", bool silent = false)
    {
        string cleanUser = string.IsNullOrWhiteSpace(username) ? AppLocalization.Get("viewer_fallback") : username.Trim();
        string userKey = ResolveUserKey(cleanUser, userId);
        int reportedDelta = Math.Max(1, likeCount);

        long milestoneReached = 0;
        lock (_stateLock)
        {
            int effectiveDelta = reportedDelta;

            if (totalLikeCountFromEvent > 0)
            {
                if (_totalLikes > 0 && totalLikeCountFromEvent > _totalLikes)
                {
                    long totalDiff = totalLikeCountFromEvent - _totalLikes;
                    if (totalDiff > effectiveDelta && totalDiff <= 200)
                    {
                        effectiveDelta = (int)totalDiff;
                    }
                }

                if (totalLikeCountFromEvent > _totalLikes)
                    _totalLikes = totalLikeCountFromEvent;
                else
                    _totalLikes += reportedDelta;
            }
            else
            {
                _totalLikes += reportedDelta;
            }

            _userLikes[userKey] = _userLikes.GetValueOrDefault(userKey, 0) + effectiveDelta;

            while (_totalLikes >= _nextLikeMilestone)
            {
                milestoneReached = _nextLikeMilestone;
                _nextLikeMilestone += 500;
            }
        }

        RequestLeaderboardBroadcast();
    }

    public void TriggerTestLikeMilestone()
    {
        long milestone;
        string testViewer = AppLocalization.Get("test_viewer_name");
        lock (_stateLock)
        {
            milestone = _nextLikeMilestone > 0 ? _nextLikeMilestone : 1000;
        }

        string likeSound = GetCustomLikeSoundUrl();
        _log(AppLocalization.Format("log_test_like_milestone", milestone.ToString("N0")));
        BroadcastJson(new
        {
            type = "alert",
            alertType = "like_milestone",
            user = testViewer,
            likeCount = 50,
            totalLikes = milestone,
            soundUrl = likeSound,
            isTest = true
        });
        PlayAlertSoundLocallyIfNoClient(likeSound);
    }

    public void ResetSessionStats()
    {
        lock (_stateLock)
        {
            _userCoins.Clear();
            _userLikes.Clear();
            _userDisplayNames.Clear();
            _userAvatars.Clear();
            _lastFollowAlertAt.Clear();
            _lastGiftAlertAt.Clear();
            _totalLikes = 0;
            _nextLikeMilestone = 500;
        }

        BroadcastLeaderboards();
        BroadcastStateSnapshot();
    }

    public void LoadDefaultPreviewStats()
    {
        lock (_stateLock)
        {
            _userCoins.Clear();
            _userLikes.Clear();
            _userDisplayNames.Clear();
            _userAvatars.Clear();
            _lastFollowAlertAt.Clear();
            _lastGiftAlertAt.Clear();

            _userCoins["Bence"] = 250;
            _userCoins["Anna"] = 120;
            _userCoins["Máté"] = 50;
            _userDisplayNames["Bence"] = "Bence";
            _userDisplayNames["Anna"] = "Anna";
            _userDisplayNames["Máté"] = "Máté";

            _userLikes["Dóra"] = 1200;
            _userLikes["Péter"] = 640;
            _userLikes["Eszter"] = 310;
            _userDisplayNames["Dóra"] = "Dóra";
            _userDisplayNames["Péter"] = "Péter";
            _userDisplayNames["Eszter"] = "Eszter";

            _totalLikes = 0;
            _nextLikeMilestone = 500;
        }

        BroadcastLeaderboards();
        BroadcastStateSnapshot();
    }

    public void EnqueueChatMessage(string username, string message, string userId = "", bool isTest = false)
    {
        // Feladó nevének tisztítása (számok és jelek nélkül, fallback: "néző")
        string cleanUser = CleanNameForSpeech(username);
        string rawTrimmed = (message ?? "").TrimStart();

        // Válasz vizsgálata: csak ha az üzenet elején @username áll
        var replyMatch = Regex.Match(rawTrimmed, @"^@([\p{L}\p{N}._]{2,})\s*(.*)$");

        string cleanText;
        string intro = "";

        if (replyMatch.Success)
        {
            string targetUser = CleanNameForSpeech(replyMatch.Groups[1].Value);
            cleanText = SanitizeForSpeech(replyMatch.Groups[2].Value);

            if (string.IsNullOrWhiteSpace(cleanText))
                return;

            string suffix = GuessHungarianNakNek(targetUser);
            string template = ReplyIntros[_ttsRng.Next(ReplyIntros.Length)];
            intro = string.Format(template, cleanUser, targetUser, suffix);
        }
        else
        {
            cleanText = SanitizeForSpeech(rawTrimmed);
            if (string.IsNullOrWhiteSpace(cleanText))
                return;

            // Ha ugyanaz a néző ír 20 mp-en belül, ne mondja újra a nevét
            string speakerKey = !string.IsNullOrWhiteSpace(userId) ? userId.Trim() : cleanUser;
            bool isSameSpeaker = speakerKey == _lastTtsSpeakerKey
                                 && (DateTime.UtcNow - _lastTtsSpokenAtUtc) < TimeSpan.FromSeconds(20);

            if (!isSameSpeaker)
            {
                if (cleanText.EndsWith('?'))
                    intro = string.Format(QuestionIntros[0], cleanUser);
                else
                    intro = string.Format(NormalIntros[_ttsRng.Next(NormalIntros.Length)], cleanUser);
            }

            _lastTtsSpeakerKey = speakerKey;
            _lastTtsSpokenAtUtc = DateTime.UtcNow;
        }

        // Reconnect burst védelem: online után 3 másodpercig max. 2 üzenet marad a sorban
        bool isReconnectBurst = (DateTime.UtcNow - _lastOnlineAtUtc) < TimeSpan.FromSeconds(3);
        int maxQueue = isReconnectBurst ? 2 : 25;

        while (_ttsQueue.Count >= maxQueue)
        {
            _ttsQueue.TryDequeue(out _);
        }

        string finalSpeech = string.IsNullOrEmpty(intro)
            ? cleanText
            : $"{intro}||BREAK||{cleanText}";

        _ttsQueue.Enqueue(new TtsQueueItem(cleanUser, userId?.Trim() ?? "", cleanText, finalSpeech, isTest));
        _ttsSignal.Release();
    }

    private string GetCustomAlertSoundUrl() =>
        string.IsNullOrEmpty(_customAlertSoundUrl) ? "/default-gift-alert.mp3" : _customAlertSoundUrl;

    private string GetCustomFollowSoundUrl() =>
        string.IsNullOrEmpty(_customFollowSoundUrl) ? "/default-follow-alert.mp3" : _customFollowSoundUrl;

    private string GetCustomLikeSoundUrl() =>
        string.IsNullOrEmpty(_customLikeSoundUrl) ? "/default-milestone-alert.mp3" : _customLikeSoundUrl;
    private void PlayAlertSoundLocallyIfNoClient(string? relativeUrl)
    {
        if (HasConnectedOverlayClients || string.IsNullOrWhiteSpace(relativeUrl))
            return;

        try
        {
            string rel = Uri.UnescapeDataString(relativeUrl.Trim())
                .TrimStart('/')
                .Replace('/', Path.DirectorySeparatorChar);
            string? fullPath = ResolveServedFilePath(rel);
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                return;

            double vol = 0.85;
            if (!string.IsNullOrWhiteSpace(_overlayLayoutJson))
            {
                using var doc = JsonDocument.Parse(_overlayLayoutJson);
                if (doc.RootElement.TryGetProperty("AlertVolume", out var vProp) &&
                    vProp.ValueKind == JsonValueKind.Number)
                {
                    vol = Math.Clamp(vProp.GetDouble(), 0.0, 1.0);
                }
            }

            if (vol > 0.001)
            {
                _ = Task.Run(() => LocalSoundPlayer.PlayAudioFileAsync(fullPath, vol, CancellationToken.None));
            }
        }
        catch
        {
        }
    }

    private (List<KeyValuePair<string, long>> TopCoins, List<KeyValuePair<string, long>> TopLikes, long TotalLikes) GetLeaderboardSnapshot()
    {
        lock (_stateLock)
        {
            var topCoins = _userCoins
                .OrderByDescending(kv => kv.Value)
                .Take(3)
                .Select(kv => new KeyValuePair<string, long>(DisplayNameFor(kv.Key), kv.Value))
                .ToList();

            var topLikes = _userLikes
                .OrderByDescending(kv => kv.Value)
                .Take(3)
                .Select(kv => new KeyValuePair<string, long>(DisplayNameFor(kv.Key), kv.Value))
                .ToList();

            return (topCoins, topLikes, _totalLikes);
        }
    }

    private object BuildLeaderboardsObject()
    {
        var (topCoins, topLikes, totalLikes) = GetLeaderboardSnapshot();
        return new
        {
            type = "leaderboards",
            topCoins = topCoins.Select((kv, idx) => new { rank = idx + 1, user = kv.Key, coins = kv.Value }).ToList(),
            topLikes = topLikes.Select((kv, idx) => new { rank = idx + 1, user = kv.Key, likes = kv.Value }).ToList(),
            totalLikes
        };
    }

    private void BroadcastLeaderboards()
    {
        var (topCoins, topLikes, totalLikes) = GetLeaderboardSnapshot();
        LeaderboardsUpdated?.Invoke(topCoins, topLikes, totalLikes);
        BroadcastJson(new
        {
            type = "leaderboards",
            topCoins = topCoins.Select((kv, idx) => new { rank = idx + 1, user = kv.Key, coins = kv.Value }).ToList(),
            topLikes = topLikes.Select((kv, idx) => new { rank = idx + 1, user = kv.Key, likes = kv.Value }).ToList(),
            totalLikes
        });
    }

    private int _leaderboardDirty;

    private void RequestLeaderboardBroadcast()
    {
        if (Interlocked.Exchange(ref _leaderboardDirty, 1) == 1)
            return;

        _ = Task.Run(async () =>
        {
            await Task.Delay(250);
            Interlocked.Exchange(ref _leaderboardDirty, 0);
            BroadcastLeaderboards();
        });
    }

    private object BuildStateObject() => new
    {
        type = "state",
        followIconUrl = _customFollowIconUrl,
        useFollowerAvatar = _useFollowerAvatar,
        alertSoundUrl = GetCustomAlertSoundUrl(),
        followSoundUrl = GetCustomFollowSoundUrl(),
        layout = ParseLayoutElement(_overlayLayoutJson)
    };

    private void BroadcastStateSnapshot()
    {
        BroadcastJson(BuildStateObject());
        BroadcastLeaderboards();
    }

    private static string CleanNameForSpeech(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return "néző";

        // Csak betűk és szóközök maradnak (számok, emojik, spéci karakterek ki)
        string cleaned = Regex.Replace(rawName, @"[^\p{L}\s]", " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

        return string.IsNullOrWhiteSpace(cleaned) ? "néző" : cleaned;
    }

    private static string GuessHungarianNakNek(string name)
    {
        const string backVowels = "aáoóuúAÁOÓUÚ";
        const string frontVowels = "eéiíöőüűEÉIÍÖŐÜŰ";

        for (int i = name.Length - 1; i >= 0; i--)
        {
            if (backVowels.Contains(name[i])) return "nak";
            if (frontVowels.Contains(name[i])) return "nek";
        }

        return "nek"; // fallback, ha nincs magánhangzó (pl. "néző" -> "nézőnek")
    }

    private static string SanitizeForSpeech(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        string s = raw;

        // 1. Linkek törlése
        s = Regex.Replace(s, @"https?://\S+|www\.\S+", "", RegexOptions.IgnoreCase);

        // 2. Emojik és piktogramok törlése
        s = Regex.Replace(s, @"[\p{Cs}\p{So}\p{Sk}]", "");

        // 3. Kóbor @ jelek eltávolítása
        s = s.Replace("@", "");

        // 4. Hosszú hahotázás lerövidítése 1 rövid alakra (önálló üzenetként is felolvassa 1x)
        s = Regex.Replace(s, @"\b(ha){2,}\w*\b", "haha", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(he){2,}\w*\b", "hehe", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(hi){2,}\w*\b", "hihi", RegexOptions.IgnoreCase);

        // 5. Szótár alapú cserék (rövidítések + gaming szavak + xd törlése)
        s = Regex.Replace(s, @"\b[\p{L}\p{N}]+\b", match =>
            SpeechReplacements.TryGetValue(match.Value, out var replacement)
                ? replacement
                : match.Value);

        // 6. Ismétlődő írásjelek összevonása max. 1-re (pl. "???" -> "?", ",,,," -> ",")
        s = Regex.Replace(s, @"([!?.,;:])\1+", "$1");

        // 7. Elnyújtott betűismétlés csökkentése max. 2-re (pl. "sziaaaaa" -> "sziaa")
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
    private static readonly Random _ttsRng = new();
    private string _lastTtsSpeakerKey = "";
    private DateTime _lastTtsSpokenAtUtc = DateTime.MinValue;

    private static readonly string[] NormalIntros = ["{0}: ", "{0} írja: ", "{0} mondja: "];
    private static readonly string[] QuestionIntros = ["{0} kérdezi: "];
    private static readonly string[] ReplyIntros = ["{0} válaszolja {1}{2}: ", "{0} üzeni {1}{2}: "];

    private static readonly Dictionary<string, string> SpeechReplacements = new(StringComparer.OrdinalIgnoreCase)
    {
        // Chat rövidítések
        ["sztem"] = "szerintem",
        ["am"] = "amúgy",
        ["amg"] = "amúgy",
        ["vmi"] = "valami",
        ["vk"] = "valaki",
        ["vki"] = "valaki",
        ["pls"] = "légyszi",
        ["plz"] = "légyszi",
        ["thx"] = "köszi",
        ["ty"] = "köszi",
        ["nm"] = "nincs mit",
        ["bp"] = "Budapest",

        // Gaming szavak
        ["gg"] = "dzsídízsí",
        ["ggwp"] = "szép volt",
        ["wp"] = "szép játék",
        ["ez"] = "ízí",
        ["nt"] = "szép próbálkozás",
        ["glhf"] = "sok sikert",
        ["brb"] = "mindjárt jövök",
        ["aim"] = "éjm",
        ["clutch"] = "klaccs",
        ["dc"] = "diszkord",

        // Gaming nevek + ragozott alakok (pl. r6, r6zol, r6-ot)
        ["r6"] = "erhat",
        ["r6zol"] = "erhatozol",
        ["r6ozol"] = "erhatozol",
        ["r6ra"] = "erhatra",
        ["r6ot"] = "erhatot",

        // Nevetések (a lol marad, xd törlődik)
        ["xd"] = "",
        ["xdd"] = "",
        ["xddd"] = "",
    };

    private async Task TtsWorkerLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _ttsSignal.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            while (_ttsQueue.TryDequeue(out var item))
            {
                if (ct.IsCancellationRequested || !_ttsEnabled)
                    continue;

                try
                {
                    byte[] mp3Bytes = await NeuralTts.SynthesizeMp3Async(
                        item.SpokenText,
                        _ttsVoice,
                        _ttsRate,
                        _ttsPitchHz,
                        ct);

                    if (mp3Bytes is null || mp3Bytes.Length == 0)
                    {
                        _log(AppLocalization.Format("log_tts_synth_fail", item.User));
                        continue;
                    }

                    string fileName = $"tts_{Guid.NewGuid():N}.mp3";
                    string filePath = Path.Combine(_appDataDir, fileName);
                    await File.WriteAllBytesAsync(filePath, mp3Bytes, ct);

                    if (!item.IsTest)
                    {
                        _log(AppLocalization.Format("log_tts_spoken", item.User, item.Text));
                    }

                    BroadcastJson(new
                    {
                        type = "tts",
                        user = item.User,
                        text = item.Text,
                        audioUrl = "/" + fileName,
                        volume = _ttsVolume
                    });

                    if (!HasConnectedOverlayClients && _ttsVolume > 0.001)
                    {
                        try
                        {
                            await LocalSoundPlayer.PlayMp3BytesAsync(mp3Bytes, _ttsVolume, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            if (ct.IsCancellationRequested)
                                break;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _log(AppLocalization.Format("log_tts_error", ex.Message));
                }
            }
        }
    }
}