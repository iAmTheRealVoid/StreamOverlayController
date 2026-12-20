namespace StreamOverlayController;

public sealed partial class LiveEngine
{
    private sealed record TtsQueueItem(string User, string Text, bool IsTest);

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
        int delta = Math.Max(1, likeCount);

        long milestoneReached = 0;
        lock (_stateLock)
        {
            _userLikes[userKey] = _userLikes.GetValueOrDefault(userKey, 0) + delta;

            if (totalLikeCountFromEvent > _totalLikes)
                _totalLikes = totalLikeCountFromEvent;
            else
                _totalLikes += delta;

            while (_totalLikes >= _nextLikeMilestone)
            {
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
                totalLikes = milestoneReached,
                soundUrl = likeSound
            });
            PlayAlertSoundLocallyIfNoClient(likeSound);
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

    public void EnqueueChatMessage(string username, string message, bool isTest = false)
    {
        string cleanUser = string.IsNullOrWhiteSpace(username) ? AppLocalization.Get("viewer_fallback") : username.Trim();
        string cleanText = SanitizeForSpeech(message);
        if (string.IsNullOrWhiteSpace(cleanText))
            return;

        if (!isTest)
        {
            _log($"[Chat] {cleanUser}: {cleanText}");
        }

        BroadcastJson(new
        {
            type = "chat",
            user = cleanUser,
            text = cleanText
        });

        if (!_ttsEnabled)
            return;

        if (_ttsQueue.Count >= 25)
        {
            _ttsQueue.TryDequeue(out _);
        }

        _ttsQueue.Enqueue(new TtsQueueItem(cleanUser, cleanText, isTest));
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

    private static string SanitizeForSpeech(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        string cleaned = Regex.Replace(raw, @"https?://\S+", " link ", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"[^\p{L}\p{N}\s\.,!\?\-:]", " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        if (cleaned.Length > 220)
            cleaned = cleaned[..220].Trim();
        return cleaned;
    }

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

                string spokenText = AppLocalization.Format("tts_spoken_format", item.User, item.Text);
                try
                {
                    byte[] mp3Bytes = await NeuralTts.SynthesizeMp3Async(
                        spokenText,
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