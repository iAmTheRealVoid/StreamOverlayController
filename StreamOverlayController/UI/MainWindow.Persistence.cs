using Microsoft.Win32;

namespace StreamOverlayController;

public partial class MainWindow
{
    private const string WindowsRunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsRunAppName = "StreamOverlayController";

    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions JsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private void LoadSettings()
    {
        AppSettings settings = new();

        try
        {
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonReadOptions);
                if (loaded is not null)
                    settings = loaded;
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[Beállítások] Betöltési hiba: {ex.Message}");
        }

        ApplySettingsToUi(settings);
        ApplyWindowsAutoStart(settings.StartWithWindows);
        ApplyTtsSettingsFromUi();
    }

    private void ApplySettingsToUi(AppSettings settings)
    {
        string key = SecretStore.Unprotect(settings.EulerApiKeyProtected);
        _engine.ApiKey = key;
        if (SettingsApiKeyBox is not null)
            SettingsApiKeyBox.Password = key;

        string ttSession = SecretStore.Unprotect(settings.TikTokSessionIdProtected);
        _engine.TikTokSessionId = ttSession;
        _engine.TikTokTargetIdc = settings.TikTokTargetIdc ?? "";
        UpdateTikTokAuthUi(!string.IsNullOrWhiteSpace(ttSession));

        _customFollowIconUrl = settings.CustomFollowIconUrl ?? "";
        if (SettingsChannelTextBox is not null)
            SettingsChannelTextBox.Text = settings.Channel ?? "";

        if (SettingsLanguageComboBox is not null)
        {
            var matchLang = _languageOptions.FirstOrDefault(l =>
                l.Code.Equals(settings.Language, StringComparison.OrdinalIgnoreCase));
            SettingsLanguageComboBox.SelectedItem = matchLang ?? _languageOptions.FirstOrDefault();
        }

        if (SettingsAutoConnectCheckBox is not null)
            SettingsAutoConnectCheckBox.IsChecked = settings.AutoConnectOnStartup;

        if (SettingsStartWithWindowsCheckBox is not null)
            SettingsStartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;

        if (SettingsStartMinimizedCheckBox is not null)
            SettingsStartMinimizedCheckBox.IsChecked = settings.StartMinimized;

        string soundName = string.IsNullOrWhiteSpace(_customAlertSoundUrl)
            ? ""
            : Path.GetFileName(_customAlertSoundUrl.Trim('/'));

        OverlaysViewControl.ApplySettingsValues(
            settings.TtsVoice ?? "hu-HU-TamasNeural",
            (int)Math.Round(_alertVolume * 100),
            soundName,
            settings.TtsRate,
            settings.TtsPitchHz,
            "",
            settings.TtsEnabled,
            settings.TtsVolumePercent);
    }

    private AppSettings CollectSettingsFromUi()
    {
        return new AppSettings
        {
            Channel = (SettingsChannelTextBox?.Text ?? "").Trim().TrimStart('@'),
            EulerApiKeyProtected = SecretStore.Protect(SettingsApiKeyBox?.Password),
            TikTokSessionIdProtected = SecretStore.Protect(_engine.TikTokSessionId),
            TikTokTargetIdc = _engine.TikTokTargetIdc ?? "",
            TtsVoice = OverlaysViewControl.SelectedTtsVoiceId,
            Language = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu",
            CustomFollowIconUrl = _customFollowIconUrl,
            TtsEnabled = OverlaysViewControl.IsTtsEnabled,
            AutoConnectOnStartup = SettingsAutoConnectCheckBox?.IsChecked ?? false,
            StartWithWindows = SettingsStartWithWindowsCheckBox?.IsChecked ?? false,
            StartMinimized = SettingsStartMinimizedCheckBox?.IsChecked ?? false,
            TtsRate = OverlaysViewControl.TtsRate,
            TtsPitchHz = OverlaysViewControl.TtsPitchHz,
            TtsVolumePercent = OverlaysViewControl.TtsVolumePercent
        };
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(_appDataDir);
            var settings = CollectSettingsFromUi();
            ApplyWindowsAutoStart(settings.StartWithWindows);
            string json = JsonSerializer.Serialize(settings, JsonWriteOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch (Exception ex)
        {
            AppendLog($"[Beállítások] Mentési hiba: {ex.Message}");
        }
    }

    private void ApplyWindowsAutoStart(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(WindowsRunRegistryPath, writable: true);
            if (key is null)
                return;

            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(WindowsRunAppName, $"\"{exePath}\"");
                }
            }
            else
            {
                if (key.GetValue(WindowsRunAppName) is not null)
                {
                    key.DeleteValue(WindowsRunAppName, throwOnMissingValue: false);
                }
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[Beállítások] Windows auto-start hiba: {ex.Message}");
        }
    }

    private void LoadLayout()
    {
        InitializeDefaultBoxLayouts();

        try
        {
            if (!File.Exists(_layoutPath))
            {
                ActivateLayoutProfile(_isPortraitMode);
                return;
            }

            string json = File.ReadAllText(_layoutPath);
            var data = JsonSerializer.Deserialize<DesignerLayoutData>(json, JsonReadOptions);
            if (data is null)
            {
                ActivateLayoutProfile(_isPortraitMode);
                return;
            }

            _isPortraitMode = data.IsPortrait;
            _customFrameUrl = data.CustomFrameUrl ?? "";
            _customAlertSoundUrl = data.CustomAlertSoundUrl ?? "";
            _alertVolume = Math.Clamp(data.AlertVolume, 0.0, 1.0);

            if (!string.IsNullOrWhiteSpace(data.GiftAlertTemplate))
                _giftAlertTemplate = data.GiftAlertTemplate;
            if (!string.IsNullOrWhiteSpace(data.FollowAlertTemplate))
                _followAlertTemplate = data.FollowAlertTemplate;
            if (!string.IsNullOrWhiteSpace(data.LikeAlertTemplate))
                _likeAlertTemplate = data.LikeAlertTemplate;

            string soundName = string.IsNullOrWhiteSpace(_customAlertSoundUrl)
                ? ""
                : Path.GetFileName(_customAlertSoundUrl.Trim('/'));
            _customFollowSoundUrl = data.CustomFollowSoundUrl ?? "";
            string followSoundName = string.IsNullOrWhiteSpace(_customFollowSoundUrl)
                ? ""
                : Path.GetFileName(_customFollowSoundUrl.Trim('/'));
            OverlaysViewControl.SetFollowSoundDisplayName(followSoundName);

            _customLikeSoundUrl = data.CustomLikeSoundUrl ?? "";
            string likeSoundName = string.IsNullOrWhiteSpace(_customLikeSoundUrl)
                ? ""
                : Path.GetFileName(_customLikeSoundUrl.Trim('/'));
            OverlaysViewControl.SetLikeSoundDisplayName(likeSoundName);

            OverlaysViewControl.ApplySettingsValues(
                OverlaysViewControl.SelectedTtsVoiceId,
                (int)Math.Round(_alertVolume * 100),
                soundName,
                OverlaysViewControl.TtsRate,
                OverlaysViewControl.TtsPitchHz,
                followSoundName,
                OverlaysViewControl.IsTtsEnabled,
                OverlaysViewControl.TtsVolumePercent);

            ApplyProfileToDictionary(_landscapeBoxes, data.LandscapeCoins, data.LandscapeLikes, data.LandscapeAlert, data.LandscapeFrame);
            ApplyProfileToDictionary(_portraitBoxes, data.PortraitCoins, data.PortraitLikes, data.PortraitAlert, data.PortraitFrame);

            if (_isPortraitMode)
                ApplyProfileToDictionary(_portraitBoxes, data.ActiveCoins, data.ActiveLikes, data.ActiveAlert, data.ActiveFrame);
            else
                ApplyProfileToDictionary(_landscapeBoxes, data.ActiveCoins, data.ActiveLikes, data.ActiveAlert, data.ActiveFrame);

            ActivateLayoutProfile(_isPortraitMode);
            RestoreFrameImageIfExists();
        }
        catch (Exception ex)
        {
            AppendLog($"[Layout] Betöltési hiba: {ex.Message}");
            ActivateLayoutProfile(_isPortraitMode);
        }
    }

    private static void ApplyProfileToDictionary(
        Dictionary<string, BoxLayoutItem> target,
        BoxLayoutItem? coins,
        BoxLayoutItem? likes,
        BoxLayoutItem? alert,
        BoxLayoutItem? frame)
    {
        if (coins is not null) target["coins"] = coins.Clone();
        if (likes is not null) target["likes"] = likes.Clone();
        if (alert is not null) target["alert"] = alert.Clone();
        if (frame is not null) target["frame"] = frame.Clone();
    }

    private DesignerLayoutData BuildDesignerLayoutData()
    {
        SaveCurrentActiveIntoCurrentProfile();

        double cw = _isPortraitMode ? 360 : 640;
        double ch = _isPortraitMode ? 640 : 360;

        BoxLayoutItem coins = GetBoxOrDefault(_activeBoxes, "coins");
        BoxLayoutItem likes = GetBoxOrDefault(_activeBoxes, "likes");
        BoxLayoutItem alert = GetBoxOrDefault(_activeBoxes, "alert");
        BoxLayoutItem frame = GetBoxOrDefault(_activeBoxes, "frame");
        double alertActualW = (DesignerAlertBox?.ActualWidth ?? 0) > 0 ? DesignerAlertBox!.ActualWidth : 280;
        double alertCenterX = alert.Left + (alertActualW * alert.Scale) / 2.0;

        return new DesignerLayoutData
        {
            IsPortrait = _isPortraitMode,
            Language = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu",
            CanvasWidth = cw,
            CanvasHeight = ch,
            CoinsLeft = coins.Left,
            CoinsTop = coins.Top,
            CoinsScale = coins.Scale,
            LikesLeft = likes.Left,
            LikesTop = likes.Top,
            LikesScale = likes.Scale,
            AlertCenterX = alertCenterX,
            AlertLeft = alert.Left,
            AlertTop = alert.Top,
            AlertScale = alert.Scale,
            CustomFrameUrl = _customFrameUrl ?? "",
            CustomAlertSoundUrl = _customAlertSoundUrl ?? "",
            CustomFollowSoundUrl = _customFollowSoundUrl ?? "",
            CustomLikeSoundUrl = _customLikeSoundUrl ?? "",
            AlertVolume = _alertVolume,
            GiftAlertTemplate = _giftAlertTemplate,
            FollowAlertTemplate = _followAlertTemplate,
            LikeAlertTemplate = _likeAlertTemplate,
            ActiveCoins = coins.Clone(),
            ActiveLikes = likes.Clone(),
            ActiveAlert = alert.Clone(),
            ActiveFrame = frame.Clone(),
            LandscapeCoins = GetBoxOrDefault(_landscapeBoxes, "coins").Clone(),
            LandscapeLikes = GetBoxOrDefault(_landscapeBoxes, "likes").Clone(),
            LandscapeAlert = GetBoxOrDefault(_landscapeBoxes, "alert").Clone(),
            LandscapeFrame = GetBoxOrDefault(_landscapeBoxes, "frame").Clone(),
            PortraitCoins = GetBoxOrDefault(_portraitBoxes, "coins").Clone(),
            PortraitLikes = GetBoxOrDefault(_portraitBoxes, "likes").Clone(),
            PortraitAlert = GetBoxOrDefault(_portraitBoxes, "alert").Clone(),
            PortraitFrame = GetBoxOrDefault(_portraitBoxes, "frame").Clone()
        };
    }

    private string BuildLayoutJsonPayload()
    {
        return JsonSerializer.Serialize(BuildDesignerLayoutData(), JsonReadOptions);
    }

    private void SaveLayout()
    {
        try
        {
            Directory.CreateDirectory(_appDataDir);
            string json = JsonSerializer.Serialize(BuildDesignerLayoutData(), JsonWriteOptions);
            File.WriteAllText(_layoutPath, json);
        }
        catch (Exception ex)
        {
            AppendLog($"[Layout] Mentési hiba: {ex.Message}");
        }
    }
}