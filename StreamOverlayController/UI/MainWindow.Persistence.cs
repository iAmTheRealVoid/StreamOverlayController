using Microsoft.Win32;

namespace StreamOverlayController;

public partial class MainWindow
{
    private const string WindowsRunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsRunAppName = "StreamOverlayController";

    private void LoadSettings()
    {
        AppSettings settings = new();

        try
        {
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, UiHelpers.JsonReadOptions);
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

        _studioAlertOutputDevice = settings.StudioAlertOutputDevice ?? "";
        PopulateStudioAlertOutputDevices();

        _debugMode = settings.DebugMode;
        if (SettingsDebugModeCheckBox is not null)
            SettingsDebugModeCheckBox.IsChecked = settings.DebugMode;
        ApplyDebugModeUi();

        string giftSoundName = UiHelpers.FormatSoundDisplayName(_customAlertSoundUrl);
        string followSoundName = UiHelpers.FormatSoundDisplayName(_customFollowSoundUrl);

        OverlaysViewControl.ApplySettingsValues(
            (int)Math.Round(_alertVolume * 100),
            giftSoundName,
            followSoundName);

        TtsViewControl.ApplySettingsValues(
            settings.TtsVoice ?? "hu-HU-TamasNeural",
            settings.TtsRate,
            settings.TtsPitchHz,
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
            TtsVoice = TtsViewControl.SelectedTtsVoiceId,
            Language = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu",
            CustomFollowIconUrl = _customFollowIconUrl,
            TtsEnabled = TtsViewControl.IsTtsEnabled,
            AutoConnectOnStartup = SettingsAutoConnectCheckBox?.IsChecked ?? false,
            StartWithWindows = SettingsStartWithWindowsCheckBox?.IsChecked ?? false,
            StartMinimized = SettingsStartMinimizedCheckBox?.IsChecked ?? false,
            TtsRate = TtsViewControl.TtsRate,
            TtsPitchHz = TtsViewControl.TtsPitchHz,
            TtsVolumePercent = TtsViewControl.TtsVolumePercent,
            StudioAlertOutputDevice = _studioAlertOutputDevice,
            DebugMode = _debugMode
        };
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(_appDataDir);
            var settings = CollectSettingsFromUi();
            ApplyWindowsAutoStart(settings.StartWithWindows);
            string json = JsonSerializer.Serialize(settings, UiHelpers.JsonWriteOptions);
            UiHelpers.WriteFileAtomic(_settingsPath, json);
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
            var data = JsonSerializer.Deserialize<DesignerLayoutData>(json, UiHelpers.JsonReadOptions);
            if (data is null)
            {
                ActivateLayoutProfile(_isPortraitMode);
                return;
            }

            _isPortraitMode = data.IsPortrait;
            _customFrameUrl = data.CustomFrameUrl ?? "";
            _customAlertSoundUrl = data.CustomAlertSoundUrl ?? "";
            _customFollowSoundUrl = data.CustomFollowSoundUrl ?? "";
            _customLikeSoundUrl = data.CustomLikeSoundUrl ?? "";
            _alertVolume = Math.Clamp(data.AlertVolume, 0.0, 1.0);

            if (!string.IsNullOrWhiteSpace(data.GiftAlertTemplate))
                _giftAlertTemplate = data.GiftAlertTemplate;
            if (!string.IsNullOrWhiteSpace(data.FollowAlertTemplate))
                _followAlertTemplate = data.FollowAlertTemplate;
            if (!string.IsNullOrWhiteSpace(data.LikeAlertTemplate))
                _likeAlertTemplate = data.LikeAlertTemplate;

            string giftSoundName = UiHelpers.FormatSoundDisplayName(_customAlertSoundUrl);
            string followSoundName = UiHelpers.FormatSoundDisplayName(_customFollowSoundUrl);
            string likeSoundName = UiHelpers.FormatSoundDisplayName(_customLikeSoundUrl);

            OverlaysViewControl.SetFollowSoundDisplayName(followSoundName);
            OverlaysViewControl.SetLikeSoundDisplayName(likeSoundName);

            OverlaysViewControl.ApplySettingsValues(
                (int)Math.Round(_alertVolume * 100),
                giftSoundName,
                followSoundName);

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

    private static BoxLayoutItem CloneForOutput(BoxLayoutItem item, bool forOverlayOutput)
    {
        var copy = item.Clone();
        if (forOverlayOutput && copy.Hidden)
            copy.Visible = false;
        return copy;
    }

    private DesignerLayoutData BuildDesignerLayoutData(bool forOverlayOutput = false)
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
            ActiveCoins = CloneForOutput(coins, forOverlayOutput),
            ActiveLikes = CloneForOutput(likes, forOverlayOutput),
            ActiveAlert = CloneForOutput(alert, forOverlayOutput),
            ActiveFrame = CloneForOutput(frame, forOverlayOutput),
            LandscapeCoins = CloneForOutput(GetBoxOrDefault(_landscapeBoxes, "coins"), forOverlayOutput),
            LandscapeLikes = CloneForOutput(GetBoxOrDefault(_landscapeBoxes, "likes"), forOverlayOutput),
            LandscapeAlert = CloneForOutput(GetBoxOrDefault(_landscapeBoxes, "alert"), forOverlayOutput),
            LandscapeFrame = CloneForOutput(GetBoxOrDefault(_landscapeBoxes, "frame"), forOverlayOutput),
            PortraitCoins = CloneForOutput(GetBoxOrDefault(_portraitBoxes, "coins"), forOverlayOutput),
            PortraitLikes = CloneForOutput(GetBoxOrDefault(_portraitBoxes, "likes"), forOverlayOutput),
            PortraitAlert = CloneForOutput(GetBoxOrDefault(_portraitBoxes, "alert"), forOverlayOutput),
            PortraitFrame = CloneForOutput(GetBoxOrDefault(_portraitBoxes, "frame"), forOverlayOutput)
        };
    }

    private string BuildLayoutJsonPayload()
    {
        return JsonSerializer.Serialize(BuildDesignerLayoutData(forOverlayOutput: true), UiHelpers.JsonReadOptions);
    }

    private void SaveLayout()
    {
        try
        {
            Directory.CreateDirectory(_appDataDir);
            string json = JsonSerializer.Serialize(BuildDesignerLayoutData(), UiHelpers.JsonWriteOptions);
            UiHelpers.WriteFileAtomic(_layoutPath, json);
        }
        catch (Exception ex)
        {
            AppendLog($"[Layout] Mentési hiba: {ex.Message}");
        }
    }
}