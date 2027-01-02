namespace StreamOverlayController;

public sealed partial class LiveEngine
{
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

    private static string SanitizeMediaUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        string s = raw.Trim();
        if (s.StartsWith('/') && !s.StartsWith("//", StringComparison.Ordinal) &&
            !s.Contains('\\') && !s.Any(char.IsControl))
        {
            return s;
        }

        if (Uri.TryCreate(s, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            return uri.AbsoluteUri;

        return "";
    }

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

        if (!isTest && !silent)
        {
            _gameActions.HandleGift(cleanUser, cleanGift, count, totalCoins);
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
            string resolvedGiftImg = SanitizeMediaUrl(AssetCatalog.ResolveGiftWebUrl(cleanGift, giftImageUrl));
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

        if (!isTest)
        {
            _gameActions.HandleFollow(cleanUser);
        }

        string resolvedIconUrl = "";
        if (_useFollowerAvatar && !string.IsNullOrWhiteSpace(avatarUrl))
        {
            resolvedIconUrl = SanitizeMediaUrl(avatarUrl);
        }
        else if (!string.IsNullOrEmpty(_customFollowIconUrl))
        {
            resolvedIconUrl = SanitizeMediaUrl(_customFollowIconUrl);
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

        int effectiveDelta = reportedDelta;
        long milestoneReached = 0;
        long currentTotalLikes;
        lock (_stateLock)
        {
            bool isInitialJump = _totalLikes == 0 && totalLikeCountFromEvent > _nextLikeMilestone;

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
            currentTotalLikes = _totalLikes;

            while (_totalLikes >= _nextLikeMilestone)
            {
                if (!isInitialJump)
                    milestoneReached = _nextLikeMilestone;
                _nextLikeMilestone += 500;
            }
        }

        if (milestoneReached > 0 && !silent)
        {
            string likeSound = GetCustomLikeSoundUrl();
            _log(AppLocalization.Format("log_like_milestone", milestoneReached.ToString("N0"), cleanUser));
            BroadcastJson(new
            {
                type = "alert",
                alertType = "like_milestone",
                user = cleanUser,
                likeCount = effectiveDelta,
                totalLikes = milestoneReached,
                soundUrl = likeSound
            });
            PlayAlertSoundLocallyIfNoClient(likeSound);
        }

        if (!silent)
        {
            _gameActions.HandleLikeTotal(currentTotalLikes);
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
        _gameActions.ResetSessionTracking();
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
        string g = AppLocalization.Get("test_gifter_name");
        string l = AppLocalization.Get("test_liker_name");

        lock (_stateLock)
        {
            _userCoins.Clear();
            _userLikes.Clear();
            _userDisplayNames.Clear();
            _userAvatars.Clear();
            _lastFollowAlertAt.Clear();
            _lastGiftAlertAt.Clear();

            _userCoins[$"{g}1"] = 250;
            _userCoins[$"{g}2"] = 120;
            _userCoins[$"{g}3"] = 50;
            _userCoins[$"{g}4"] = 25;
            _userCoins[$"{g}5"] = 10;
            _userDisplayNames[$"{g}1"] = $"{g}1";
            _userDisplayNames[$"{g}2"] = $"{g}2";
            _userDisplayNames[$"{g}3"] = $"{g}3";
            _userDisplayNames[$"{g}4"] = $"{g}4";
            _userDisplayNames[$"{g}5"] = $"{g}5";

            _userLikes[$"{l}1"] = 1200;
            _userLikes[$"{l}2"] = 640;
            _userLikes[$"{l}3"] = 310;
            _userLikes[$"{l}4"] = 200;
            _userLikes[$"{l}5"] = 100;
            _userDisplayNames[$"{l}1"] = $"{l}1";
            _userDisplayNames[$"{l}2"] = $"{l}2";
            _userDisplayNames[$"{l}3"] = $"{l}3";
            _userDisplayNames[$"{l}4"] = $"{l}4";
            _userDisplayNames[$"{l}5"] = $"{l}5";

            _totalLikes = 0;
            _nextLikeMilestone = 500;
        }

        BroadcastLeaderboards();
        BroadcastStateSnapshot();
    }

    public void EnqueueChatMessage(string username, string message, string userId = "", bool isTest = false)
        => _ttsService.EnqueueChat(username, message, userId, isTest);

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
                .Take(5)
                .Select(kv => new KeyValuePair<string, long>(DisplayNameFor(kv.Key), kv.Value))
                .ToList();

            var topLikes = _userLikes
                .OrderByDescending(kv => kv.Value)
                .Take(5)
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
        }, coalesceKey: "leaderboards");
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
        BroadcastJson(BuildStateObject(), coalesceKey: "state");
        BroadcastLeaderboards();
    }
}