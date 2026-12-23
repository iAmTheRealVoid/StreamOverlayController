using System.Text.RegularExpressions;
using System.Windows.Navigation;

namespace StreamOverlayController.UI;

public partial class OverlaysView : WpfUserControl
{
    private static readonly string[] TrendyFonts =
    [
        "Montserrat",
        "Poppins",
        "Bebas Neue",
        "Oswald",
        "Orbitron",
        "Rajdhani",
        "Rubik",
        "Inter",
        "Anton",
        "Segoe UI"
    ];

    private static readonly string[] HybridPresetColors =
    [
        "#F59E0B", "#EF4444", "#38BDF8", "#22C55E"
    ];

    private static readonly Regex AlertTokenRegex =
        new(@"(\[\[USER:[^\]]+\]\]|\[\[VAL:[^\]]+\]\]|\[\[GIFTICON\]\])", RegexOptions.Compiled);

    private readonly MyInstantsService _myInstants = new();
    private CancellationTokenSource? _myInstantsDebounceCts;

    private LiveEngine? _engine;
    private string _appDataDir = "";
    private Dictionary<string, BoxLayoutItem> _activeBoxes = new(StringComparer.OrdinalIgnoreCase);
    private ObservableCollection<TtsVoiceOption> _voiceOptions = [];
    private ObservableCollection<CardThemeOption> _cardThemeOptions = [];
    private ObservableCollection<GiftCatalogEntry> _giftCatalog = [];

    private string _activeDrawerModule = "coins";
    private string _activeAlertPreviewMode = "gift";
    private string _activeAudioSlot = "gift";
    private bool _isInitializingUi;
    private WpfTextBox? _lastFocusedTemplateBox;
    private DispatcherTimer? _galleryFeedbackTimer;
    private BitmapImage? _giftBoxPreviewBitmap;
    private BitmapImage? _followPreviewBitmap;
    private BitmapImage? _likePreviewBitmap;

    public event Action<string>? ModuleLayoutChanged;
    public event Action<string>? ModuleVisibilityToggled;
    public event Action? CustomFrameUploadRequested;
    public event Action? CustomFrameRemoveRequested;
    public event Action<string, string, string>? AlertTemplatesChanged;
    public event Action<string>? CustomAlertSoundChanged;
    public event Action<string>? CustomFollowSoundChanged;
    public event Action<string>? CustomLikeSoundChanged;
    public event Action<double>? AlertVolumeChanged;
    public event Action? TtsSettingsChanged;
    public event Action<string, int, int>? TestGiftTriggered;
    public event Action? TestFollowTriggered;
    public event Action<string>? LogRequested;

    public string GiftAlertTemplate
    {
        get => DrawerGiftAlertTemplateTextBox?.Text ?? AppLocalization.Get("default_tpl_gift");
        set
        {
            if (DrawerGiftAlertTemplateTextBox is not null)
                DrawerGiftAlertTemplateTextBox.Text = value;
        }
    }

    public string FollowAlertTemplate
    {
        get => DrawerFollowAlertTemplateTextBox?.Text ?? AppLocalization.Get("default_tpl_follow");
        set
        {
            if (DrawerFollowAlertTemplateTextBox is not null)
                DrawerFollowAlertTemplateTextBox.Text = value;
        }
    }

    public string LikeAlertTemplate
    {
        get => DrawerLikeAlertTemplateTextBox?.Text ?? AppLocalization.Get("default_tpl_like");
        set
        {
            if (DrawerLikeAlertTemplateTextBox is not null)
                DrawerLikeAlertTemplateTextBox.Text = value;
        }
    }

    public string SelectedTtsVoiceId =>
        (SettingsTtsVoiceComboBox?.SelectedItem as TtsVoiceOption)?.VoiceId ?? "hu-HU-TamasNeural";

    public bool IsTtsEnabled => TtsEnabledCheckBox?.IsChecked == true;
    public int TtsVolumePercent => (int)Math.Round(TtsVolumeSlider?.Value ?? 90);

    public double VolumePercent =>
        Math.Clamp(DrawerVolumeSlider?.Value ?? 85, 0, 100);

    public double TtsRate =>
        Math.Clamp(TtsRateSlider?.Value ?? 1.0, 0.5, 1.75);

    public int TtsPitchHz =>
        (int)Math.Round(Math.Clamp(TtsPitchSlider?.Value ?? 0, -20, 20));

    public OverlaysView()
    {
        InitializeComponent();

        if (DrawerGiftAlertTemplateTextBox is not null)
        {
            DrawerGiftAlertTemplateTextBox.GotFocus += (_, _) =>
            {
                _lastFocusedTemplateBox = DrawerGiftAlertTemplateTextBox;
                _activeAlertPreviewMode = "gift";
                UpdateDrawerLivePreview();
            };
        }

        if (DrawerFollowAlertTemplateTextBox is not null)
        {
            DrawerFollowAlertTemplateTextBox.GotFocus += (_, _) =>
            {
                _lastFocusedTemplateBox = DrawerFollowAlertTemplateTextBox;
                _activeAlertPreviewMode = "follow";
                UpdateDrawerLivePreview();
            };
        }

        if (DrawerLikeAlertTemplateTextBox is not null)
        {
            DrawerLikeAlertTemplateTextBox.GotFocus += (_, _) =>
            {
                _lastFocusedTemplateBox = DrawerLikeAlertTemplateTextBox;
                _activeAlertPreviewMode = "like";
                UpdateDrawerLivePreview();
            };
        }

        AppLocalization.LanguageChanged += _ => ApplyLanguage();
    }

    internal void Initialize(
        LiveEngine engine,
        string appDataDir,
        Dictionary<string, BoxLayoutItem> activeBoxes,
        ObservableCollection<TtsVoiceOption> voiceOptions,
        ObservableCollection<CardThemeOption> cardThemeOptions,
        ObservableCollection<GiftCatalogEntry> giftCatalog)
    {
        _engine = engine;
        _appDataDir = appDataDir;
        _activeBoxes = activeBoxes;
        _voiceOptions = voiceOptions;
        _cardThemeOptions = cardThemeOptions;
        _giftCatalog = giftCatalog;

        _isInitializingUi = true;
        try
        {
            if (SettingsTtsVoiceComboBox is not null)
            {
                SettingsTtsVoiceComboBox.ItemsSource = _voiceOptions;
                if (_voiceOptions.Count > 0 && SettingsTtsVoiceComboBox.SelectedIndex < 0)
                    SettingsTtsVoiceComboBox.SelectedIndex = 0;
            }

            if (DrawerThemeComboBox is not null)
            {
                DrawerThemeComboBox.ItemsSource = _cardThemeOptions;
                if (_cardThemeOptions.Count > 0 && DrawerThemeComboBox.SelectedIndex < 0)
                    DrawerThemeComboBox.SelectedIndex = 0;
            }

            if (DrawerFontComboBox is not null)
            {
                var systemFonts = Fonts.SystemFontFamilies
                    .Select(f => f.Source)
                    .OrderBy(n => n);

                var mergedFonts = TrendyFonts
                    .Concat(systemFonts)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                DrawerFontComboBox.ItemsSource = mergedFonts;
                DrawerFontComboBox.SelectedItem = "Montserrat";
            }

            LoadDrawerPreviewAssets();
            StartDrawerPreviewAnimations();
        }
        finally
        {
            _isInitializingUi = false;
        }

        ApplyLanguage();
        RefreshModuleCardButtons("");
    }

    private void LoadDrawerPreviewAssets()
    {
        try
        {
            var coinBmp = UiHelpers.LoadAssetBitmap("coin.png");
            if (coinBmp is not null)
            {
                if (DrawerPreviewCoin1 is not null) DrawerPreviewCoin1.Source = coinBmp;
                if (DrawerPreviewCoin2 is not null) DrawerPreviewCoin2.Source = coinBmp;
                if (DrawerPreviewCoin3 is not null) DrawerPreviewCoin3.Source = coinBmp;
            }

            _giftBoxPreviewBitmap = UiHelpers.LoadAssetBitmap("gift-box.png");
            if (_giftBoxPreviewBitmap is not null && DrawerAlertMainImg is not null)
                DrawerAlertMainImg.Source = _giftBoxPreviewBitmap;

            _followPreviewBitmap = UiHelpers.LoadAssetBitmap("follow.png");
            _likePreviewBitmap = UiHelpers.LoadAssetBitmap("like.png");
        }
        catch
        {
        }
    }

    private void StartDrawerPreviewAnimations()
    {
        var coinSpin = new DoubleAnimation
        {
            From = 1.0,
            To = -1.0,
            Duration = TimeSpan.FromMilliseconds(950),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        DrawerCoinSpin1?.BeginAnimation(ScaleTransform.ScaleXProperty, coinSpin);
        DrawerCoinSpin2?.BeginAnimation(ScaleTransform.ScaleXProperty, coinSpin);
        DrawerCoinSpin3?.BeginAnimation(ScaleTransform.ScaleXProperty, coinSpin);

        var heartPulse = new DoubleAnimation
        {
            From = 1.0,
            To = 1.28,
            Duration = TimeSpan.FromMilliseconds(520),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        DrawerHeartPulse1?.BeginAnimation(ScaleTransform.ScaleXProperty, heartPulse);
        DrawerHeartPulse1?.BeginAnimation(ScaleTransform.ScaleYProperty, heartPulse);
        DrawerHeartPulse2?.BeginAnimation(ScaleTransform.ScaleXProperty, heartPulse);
        DrawerHeartPulse2?.BeginAnimation(ScaleTransform.ScaleYProperty, heartPulse);
        DrawerHeartPulse3?.BeginAnimation(ScaleTransform.ScaleXProperty, heartPulse);
        DrawerHeartPulse3?.BeginAnimation(ScaleTransform.ScaleYProperty, heartPulse);
    }

    public void ApplySettingsValues(
        string ttsVoiceId,
        int volumePercent = 90,
        string activeGiftSoundFileName = "",
        double ttsRate = 1.0,
        int ttsPitchHz = 0,
        string activeFollowSoundFileName = "",
        bool ttsEnabled = false,
        int ttsVolumePercent = 90)
    {
        _isInitializingUi = true;
        try
        {
            if (SettingsTtsVoiceComboBox is not null)
            {
                var match = _voiceOptions.FirstOrDefault(v =>
                    v.VoiceId.Equals(ttsVoiceId, StringComparison.OrdinalIgnoreCase));
                SettingsTtsVoiceComboBox.SelectedItem = match ?? _voiceOptions.FirstOrDefault();
            }

            if (TtsEnabledCheckBox is not null)
                TtsEnabledCheckBox.IsChecked = ttsEnabled;

            if (DrawerVolumeSlider is not null)
                DrawerVolumeSlider.Value = Math.Clamp(volumePercent, 0, 100);

            if (TtsRateSlider is not null)
                TtsRateSlider.Value = Math.Clamp(ttsRate, 0.50, 1.75);

            if (TtsPitchSlider is not null)
                TtsPitchSlider.Value = Math.Clamp(ttsPitchHz, -20, 20);

            if (TtsVolumeSlider is not null)
                TtsVolumeSlider.Value = Math.Clamp(ttsVolumePercent, 0, 100);

            UpdateTtsControlsEnabledState();
            UpdateSliderReadouts();

            if (ActiveAlertSoundNameText is not null)
                ActiveAlertSoundNameText.Text = string.IsNullOrWhiteSpace(activeGiftSoundFileName)
                    ? AppLocalization.Get("sound_default")
                    : activeGiftSoundFileName;

            if (ActiveFollowSoundNameText is not null && !string.IsNullOrWhiteSpace(activeFollowSoundFileName))
                ActiveFollowSoundNameText.Text = activeFollowSoundFileName;

            if (DrawerTtsVoicePreviewText is not null)
                DrawerTtsVoicePreviewText.Text = AppLocalization.Format("drawer_active_voice", SelectedTtsVoiceId);
        }
        finally
        {
            _isInitializingUi = false;
        }
    }

    public void SetFollowSoundDisplayName(string fileName)
    {
        if (ActiveFollowSoundNameText is not null)
            ActiveFollowSoundNameText.Text = string.IsNullOrWhiteSpace(fileName)
                ? AppLocalization.Get("sound_default")
                : fileName;
    }

    public void SetLikeSoundDisplayName(string fileName)
    {
        if (ActiveLikeSoundNameText is not null)
            ActiveLikeSoundNameText.Text = string.IsNullOrWhiteSpace(fileName)
                ? AppLocalization.Get("sound_default")
                : fileName;
    }

    private void UpdateSliderReadouts()
    {
        if (DrawerVolumeSlider is not null)
        {
            string volStr = $"{Math.Round(DrawerVolumeSlider.Value)}%";
            DrawerVolumeSlider.Tag = volStr;
            if (DrawerVolumeValueText is not null)
                DrawerVolumeValueText.Text = volStr;
        }

        if (TtsRateSlider is not null)
        {
            string rateStr = $"{TtsRateSlider.Value.ToString("0.00", CultureInfo.InvariantCulture)}x";
            TtsRateSlider.Tag = rateStr;
            if (TtsRateValueText is not null)
                TtsRateValueText.Text = rateStr;
        }

        if (TtsPitchSlider is not null)
        {
            int hz = (int)Math.Round(TtsPitchSlider.Value);
            string pitchStr = hz >= 0 ? $"+{hz} Hz" : $"{hz} Hz";
            TtsPitchSlider.Tag = pitchStr;
            if (TtsPitchValueText is not null)
                TtsPitchValueText.Text = pitchStr;
        }

        if (TtsVolumeSlider is not null)
        {
            string ttsVolStr = $"{Math.Round(TtsVolumeSlider.Value)}%";
            TtsVolumeSlider.Tag = ttsVolStr;
            if (TtsVolumeValueText is not null)
                TtsVolumeValueText.Text = ttsVolStr;
        }
    }

    public void ApplyLanguage()
    {
        string urlTip = AppLocalization.Get("card_url_tooltip");
        if (CardCoinsUrlBtn is not null) CardCoinsUrlBtn.ToolTip = urlTip;
        if (CardLikesUrlBtn is not null) CardLikesUrlBtn.ToolTip = urlTip;
        if (CardAlertUrlBtn is not null) CardAlertUrlBtn.ToolTip = urlTip;
        if (CardFrameUrlBtn is not null) CardFrameUrlBtn.ToolTip = urlTip;

        if (GalleryTitleText is not null) GalleryTitleText.Text = AppLocalization.Get("gallery_title");
        if (GallerySubtitleText is not null) GallerySubtitleText.Text = AppLocalization.Get("gallery_subtitle");

        if (CardCoinsTitle is not null) CardCoinsTitle.Text = AppLocalization.Get("mod_coins_title");
        if (CardCoinsDesc is not null) CardCoinsDesc.Text = AppLocalization.Get("mod_coins_desc");
        if (CardCoinsCustomizeBtn is not null) CardCoinsCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardLikesTitle is not null) CardLikesTitle.Text = AppLocalization.Get("mod_likes_title");
        if (CardLikesDesc is not null) CardLikesDesc.Text = AppLocalization.Get("mod_likes_desc");
        if (CardLikesCustomizeBtn is not null) CardLikesCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardAlertTitle is not null) CardAlertTitle.Text = AppLocalization.Get("mod_alert_title");
        if (CardAlertDesc is not null) CardAlertDesc.Text = AppLocalization.Get("mod_alert_desc");
        if (CardAlertCustomizeBtn is not null) CardAlertCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardTtsTitle is not null) CardTtsTitle.Text = AppLocalization.Get("mod_tts_title");
        if (CardTtsDesc is not null) CardTtsDesc.Text = AppLocalization.Get("mod_tts_desc");
        if (CardTtsCustomizeBtn is not null) CardTtsCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardFrameTitle is not null) CardFrameTitle.Text = AppLocalization.Get("mod_frame_title");
        if (CardFrameDesc is not null) CardFrameDesc.Text = AppLocalization.Get("mod_frame_desc");
        if (CardFrameUploadBtn is not null) CardFrameUploadBtn.Content = AppLocalization.Get("btn_upload_img");
        if (CardFrameRemoveBtn is not null) CardFrameRemoveBtn.Content = AppLocalization.Get("btn_delete");
        if (DrawerResetModuleBtn is not null) DrawerResetModuleBtn.Content = AppLocalization.Get("btn_reset");

        if (DrawerHeaderEditLabel is not null) DrawerHeaderEditLabel.Text = AppLocalization.Get("drawer_header_label");
        if (DrawerFontLabel is not null) DrawerFontLabel.Text = AppLocalization.Get("drawer_font_label");
        if (DrawerThemeLabel is not null) DrawerThemeLabel.Text = AppLocalization.Get("drawer_theme_label");
        if (DrawerPodiumColorsCheckBox is not null) DrawerPodiumColorsCheckBox.Content = AppLocalization.Get("drawer_podium_colors");

        if (AlertTplGiftLabel is not null) AlertTplGiftLabel.Text = AppLocalization.Get("alert_tpl_gift");
        if (AlertTplFollowLabel is not null) AlertTplFollowLabel.Text = AppLocalization.Get("alert_tpl_follow");
        if (AlertTplLikeLabel is not null) AlertTplLikeLabel.Text = AppLocalization.Get("alert_tpl_like");
        if (AlertPlaceholdersLabel is not null) AlertPlaceholdersLabel.Text = AppLocalization.Get("alert_placeholders");
        if (AlertTestHeaderLabel is not null) AlertTestHeaderLabel.Text = AppLocalization.Get("alert_test_header");
        if (AlertTestGiftBtnText is not null) AlertTestGiftBtnText.Text = AppLocalization.Get("alert_test_gift");
        if (AlertTestFollowBtnText is not null) AlertTestFollowBtnText.Text = AppLocalization.Get("alert_test_follow");
        if (AlertTestLikeBtnText is not null) AlertTestLikeBtnText.Text = AppLocalization.Get("alert_test_like");
        if (GiftSoundTitleLabel is not null) GiftSoundTitleLabel.Text = AppLocalization.Get("sound_gift_title");
        if (FollowSoundTitleLabel is not null) FollowSoundTitleLabel.Text = AppLocalization.Get("sound_follow_title");
        if (LikeSoundTitleLabel is not null) LikeSoundTitleLabel.Text = AppLocalization.Get("sound_like_title");
        if (DrawerVolumeLabel is not null) DrawerVolumeLabel.Text = AppLocalization.Get("drawer_volume_label");

        if (DrawerTtsPreviewHeaderText is not null) DrawerTtsPreviewHeaderText.Text = AppLocalization.Get("tts_preview_title");
        if (DrawerTtsVoicePreviewText is not null) DrawerTtsVoicePreviewText.Text = AppLocalization.Format("drawer_active_voice", SelectedTtsVoiceId);
        if (SettingsTtsVoiceLabel is not null) SettingsTtsVoiceLabel.Text = AppLocalization.Get("tts_voice_label");
        if (TtsRateLabel is not null) TtsRateLabel.Text = AppLocalization.Get("tts_rate_label");
        if (TtsPitchLabel is not null) TtsPitchLabel.Text = AppLocalization.Get("tts_pitch_label");
        if (TtsTestInputLabel is not null) TtsTestInputLabel.Text = AppLocalization.Get("tts_test_label");
        if (DrawerTtsTestTextBox is not null) DrawerTtsTestTextBox.Text = AppLocalization.Get("test_tts_message");
        if (SendTestChatBtn is not null) SendTestChatBtn.Content = AppLocalization.Get("tts_test_btn");
        if (TtsEnabledCheckBox is not null) TtsEnabledCheckBox.Content = AppLocalization.Get("tts_enabled_label");
        if (TtsVolumeLabel is not null) TtsVolumeLabel.Text = AppLocalization.Get("tts_volume_label");

        if (AudioUploadTitleText is not null) AudioUploadTitleText.Text = AppLocalization.Get("audio_upload_title");
        if (AudioUploadDescText is not null) AudioUploadDescText.Text = AppLocalization.Get("audio_upload_desc");
        if (AudioChooseFileBtnText is not null) AudioChooseFileBtnText.Text = AppLocalization.Get("audio_choose_file");

        RefreshCardThemeOptions();

        if (OverlayCustomizerDrawer is not null && OverlayCustomizerDrawer.Visibility == Visibility.Visible)
            OpenDrawerForModule(_activeDrawerModule);

        SyncDefaultTextsToCurrentLanguage();
        UpdateSliderReadouts();
    }

    private static bool IsAnyDefaultValue(string? current, string key)
    {
        if (string.IsNullOrWhiteSpace(current))
            return true;

        string trimmed = current.Trim();

        if (key == "default_tpl_like" &&
            (trimmed.Equals("{totallikecount} lájk mérföldkő elérve!", StringComparison.OrdinalIgnoreCase) ||
             trimmed.Equals("{totallikecount} likes milestone reached!", StringComparison.OrdinalIgnoreCase) ||
             trimmed.Equals("{totallikecount} Likes-Meilenstein erreicht!", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return trimmed.Equals(AppLocalization.GetForLang("hu", key), StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(AppLocalization.GetForLang("en", key), StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(AppLocalization.GetForLang("de", key), StringComparison.OrdinalIgnoreCase);
    }

    private void SyncDefaultTextsToCurrentLanguage()
    {
        bool prev = _isInitializingUi;
        _isInitializingUi = true;
        try
        {
            if (_activeBoxes.TryGetValue("coins", out var coinsBox) &&
                IsAnyDefaultValue(coinsBox.HeaderText, "default_header_coins"))
            {
                coinsBox.HeaderText = AppLocalization.Get("default_header_coins");
            }

            if (_activeBoxes.TryGetValue("likes", out var likesBox) &&
                IsAnyDefaultValue(likesBox.HeaderText, "default_header_likes"))
            {
                likesBox.HeaderText = AppLocalization.Get("default_header_likes");
            }

            if (_activeDrawerModule is "coins" or "likes" &&
                DrawerHeaderTextBox is not null &&
                _activeBoxes.TryGetValue(_activeDrawerModule, out var activeEditBox))
            {
                DrawerHeaderTextBox.Text = activeEditBox.HeaderText;
            }

            bool tplChanged = false;
            if (DrawerGiftAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerGiftAlertTemplateTextBox.Text, "default_tpl_gift"))
            {
                DrawerGiftAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_gift");
                tplChanged = true;
            }

            if (DrawerFollowAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerFollowAlertTemplateTextBox.Text, "default_tpl_follow"))
            {
                DrawerFollowAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_follow");
                tplChanged = true;
            }

            if (DrawerLikeAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerLikeAlertTemplateTextBox.Text, "default_tpl_like"))
            {
                DrawerLikeAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_like");
                tplChanged = true;
            }

            if (tplChanged)
                AlertTemplatesChanged?.Invoke(GiftAlertTemplate, FollowAlertTemplate, LikeAlertTemplate);
        }
        finally
        {
            _isInitializingUi = prev;
        }
    }

    private void RefreshCardThemeOptions()
    {
        if (_cardThemeOptions.Count == 0)
            return;

        string? selectedId = DrawerThemeComboBox?.SelectedValue as string;
        bool prev = _isInitializingUi;
        _isInitializingUi = true;
        try
        {
            foreach (var opt in _cardThemeOptions)
            {
                opt.Name = opt.Id.ToLowerInvariant() switch
                {
                    "glass" => AppLocalization.Get("theme_glass"),
                    "neon" => AppLocalization.Get("theme_neon"),
                    "dark" => AppLocalization.Get("theme_dark"),
                    _ => AppLocalization.Get("theme_transparent")
                };
            }

            if (DrawerThemeComboBox is not null)
            {
                DrawerThemeComboBox.Items.Refresh();
                if (!string.IsNullOrEmpty(selectedId))
                    DrawerThemeComboBox.SelectedValue = selectedId;
            }
        }
        finally
        {
            _isInitializingUi = prev;
        }
    }

    public void RefreshModuleCardButtons(string customFrameUrl)
    {
        UpdateGalleryAddBtn(CardCoinsAddBtn, "coins");
        UpdateGalleryAddBtn(CardLikesAddBtn, "likes");
        UpdateGalleryAddBtn(CardAlertAddBtn, "alert");

        if (CardFrameRemoveBtn is not null)
        {
            bool hasFrame = _activeBoxes.TryGetValue("frame", out var fb) && fb.Visible && !string.IsNullOrWhiteSpace(customFrameUrl);
            CardFrameRemoveBtn.Visibility = hasFrame ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void UpdateGalleryAddBtn(WpfButton? btn, string key)
    {
        if (btn is null || !_activeBoxes.TryGetValue(key, out var box))
            return;

        if (box.Visible)
        {
            btn.Content = AppLocalization.Get("btn_active_canvas");
            btn.Background = new SolidColorBrush(WpfColor.FromRgb(22, 101, 52));
            btn.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(34, 134, 75));
        }
        else
        {
            btn.Content = AppLocalization.Get("btn_add_canvas");
            btn.Background = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
            btn.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
        }
    }

    public void OpenDrawerForModule(string key)
    {
        _activeDrawerModule = key.ToLowerInvariant();

        OverlayDrawerColumn.Width = new GridLength(380);
        OverlayCustomizerDrawer.Visibility = Visibility.Visible;

        DrawerTitleText.Text = _activeDrawerModule switch
        {
            "coins" => AppLocalization.Get("mod_coins_title"),
            "likes" => AppLocalization.Get("mod_likes_title"),
            "alert" => AppLocalization.Get("mod_alert_title"),
            "tts" => AppLocalization.Get("mod_tts_title"),
            _ => AppLocalization.Get("btn_customize")
        };

        bool isTts = _activeDrawerModule == "tts";
        bool isAlert = _activeDrawerModule == "alert";
        bool isLeaderboard = _activeDrawerModule is "coins" or "likes";

        DrawerLeaderboardPreviewBox.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerAlertPreviewBox.Visibility = isAlert ? Visibility.Visible : Visibility.Collapsed;
        DrawerTtsPreviewBox.Visibility = isTts ? Visibility.Visible : Visibility.Collapsed;

        DrawerHeaderEditSection.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerVisualStyleOptions.Visibility = !isTts ? Visibility.Visible : Visibility.Collapsed;
        DrawerLeaderboardOptions.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerAlertOptions.Visibility = isAlert ? Visibility.Visible : Visibility.Collapsed;
        DrawerTtsOptions.Visibility = isTts ? Visibility.Visible : Visibility.Collapsed;
        DrawerAddToCanvasBtn.Visibility = !isTts ? Visibility.Visible : Visibility.Collapsed;

        if (Palette1Label is not null)
            Palette1Label.Text = isAlert ? AppLocalization.Get("palette_alert_name") : AppLocalization.Get("palette_lb_header");
        if (Palette2Label is not null)
            Palette2Label.Text = isAlert ? AppLocalization.Get("palette_alert_body") : AppLocalization.Get("palette_lb_user");
        if (Palette3Label is not null)
            Palette3Label.Text = isAlert ? AppLocalization.Get("palette_alert_val") : AppLocalization.Get("palette_lb_val");

        if (!isTts && _activeBoxes.TryGetValue(_activeDrawerModule, out var box))
        {
            if (string.IsNullOrWhiteSpace(box.HeaderText))
            {
                box.HeaderText = _activeDrawerModule == "coins"
                    ? AppLocalization.Get("default_header_coins")
                    : AppLocalization.Get("default_header_likes");
            }
            if (string.IsNullOrWhiteSpace(box.ValueColorHex))
            {
                box.ValueColorHex = box.ColorHex;
            }

            bool prev = _isInitializingUi;
            _isInitializingUi = true;
            try
            {
                if (DrawerHeaderTextBox is not null)
                    DrawerHeaderTextBox.Text = box.HeaderText;

                DrawerFontComboBox.SelectedItem = (DrawerFontComboBox.ItemsSource as IEnumerable<string>)?
                    .FirstOrDefault(f => f.Equals(box.FontFamily, StringComparison.OrdinalIgnoreCase))
                    ?? "Montserrat";
                DrawerThemeComboBox.SelectedValue = box.CardTheme;
                DrawerPodiumColorsCheckBox.IsChecked = box.UsePodiumColors;
                DrawerAddToCanvasBtn.Content = box.Visible
                    ? AppLocalization.Get("btn_active_canvas_remove")
                    : AppLocalization.Get("btn_add_canvas");
            }
            finally
            {
                _isInitializingUi = prev;
            }

            RebuildColorPalettes(box);
        }

        UpdateDrawerLivePreview();
    }

    private void RebuildColorPalettes(BoxLayoutItem box)
    {
        box.CustomPaletteColors ??= ["", ""];
        while (box.CustomPaletteColors.Count < 2)
            box.CustomPaletteColors.Add("");

        BuildSingleColorPalette(HeaderColorPalettePanel, box, box.ColorHex, hex =>
        {
            box.ColorHex = hex;
            RebuildColorPalettes(box);
            UpdateDrawerLivePreview();
            ModuleLayoutChanged?.Invoke(_activeDrawerModule);
        });

        BuildSingleColorPalette(UserColorPalettePanel, box, box.UserColorHex, hex =>
        {
            box.UserColorHex = hex;
            RebuildColorPalettes(box);
            UpdateDrawerLivePreview();
            ModuleLayoutChanged?.Invoke(_activeDrawerModule);
        });

        BuildSingleColorPalette(ValueColorPalettePanel, box, box.ValueColorHex, hex =>
        {
            box.ValueColorHex = hex;
            RebuildColorPalettes(box);
            UpdateDrawerLivePreview();
            ModuleLayoutChanged?.Invoke(_activeDrawerModule);
        });
    }

    private void BuildSingleColorPalette(
        WrapPanel? panel,
        BoxLayoutItem box,
        string selectedHex,
        Action<string> onColorSelected)
    {
        if (panel is null)
            return;

        panel.Children.Clear();
        string normSelected = (selectedHex ?? "").Trim().ToUpperInvariant();

        foreach (string hex in HybridPresetColors)
        {
            bool isSelected = normSelected.Equals(hex, StringComparison.OrdinalIgnoreCase);
            var btn = new WpfButton
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 6, 6),
                Background = UiHelpers.ParseBrushOrDefault(hex, WpfColor.FromRgb(248, 250, 252)),
                BorderBrush = isSelected
                    ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
                    : new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
                BorderThickness = isSelected ? new Thickness(2.4) : new Thickness(1.2),
                ToolTip = hex,
                Cursor = WpfCursors.Hand
            };

            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            btn.Template = new ControlTemplate(typeof(WpfButton)) { VisualTree = borderFactory };

            string captured = hex;
            btn.Click += (_, _) => onColorSelected(captured);
            panel.Children.Add(btn);
        }

        for (int i = 0; i < 2; i++)
        {
            int slotIndex = i;
            string slotHex = (box.CustomPaletteColors[slotIndex] ?? "").Trim().ToUpperInvariant();
            bool hasCustomColor = !string.IsNullOrWhiteSpace(slotHex);
            bool isSelected = hasCustomColor && normSelected.Equals(slotHex, StringComparison.OrdinalIgnoreCase);

            var slotBorder = new Border
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 6, 6),
                CornerRadius = new CornerRadius(7),
                Background = hasCustomColor
                    ? UiHelpers.ParseBrushOrDefault(slotHex, WpfColor.FromRgb(30, 41, 59))
                    : new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
                Cursor = WpfCursors.Hand,
                ToolTip = hasCustomColor
                    ? $"{slotHex} (Bal klikk: kiválasztás, Jobb klikk: átszínezés)"
                    : "Egyedi szín beállítása (ceruza)"
            };

            var dashCanvas = new Canvas { IsHitTestVisible = false };
            var dashRect = new System.Windows.Shapes.Rectangle
            {
                Width = 26,
                Height = 26,
                RadiusX = 7,
                RadiusY = 7,
                Stroke = isSelected
                    ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
                    : new SolidColorBrush(WpfColor.FromRgb(100, 116, 139)),
                StrokeThickness = isSelected ? 2.2 : 1.5,
                StrokeDashArray = [3, 2],
                Fill = WpfBrushes.Transparent
            };
            dashCanvas.Children.Add(dashRect);

            var pencilIcon = new TextBlock
            {
                Text = "✎",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Foreground = hasCustomColor
                    ? WpfBrushes.White
                    : new SolidColorBrush(WpfColor.FromRgb(148, 163, 184))
            };

            var slotGrid = new Grid();
            slotGrid.Children.Add(slotBorder);
            slotGrid.Children.Add(pencilIcon);
            slotGrid.Children.Add(dashCanvas);

            slotGrid.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (!hasCustomColor)
                {
                    string? picked = CustomColorPickerDialog.ShowPicker(
                        Window.GetWindow(this),
                        string.IsNullOrWhiteSpace(normSelected) ? "#9100FF" : normSelected);
                    if (!string.IsNullOrWhiteSpace(picked))
                    {
                        box.CustomPaletteColors[slotIndex] = picked.ToUpperInvariant();
                        onColorSelected(picked.ToUpperInvariant());
                    }
                }
                else
                {
                    onColorSelected(slotHex);
                }
            };

            slotGrid.MouseRightButtonDown += (_, e) =>
            {
                e.Handled = true;
                string initial = hasCustomColor ? slotHex : normSelected;
                string? picked = CustomColorPickerDialog.ShowPicker(
                    Window.GetWindow(this),
                    string.IsNullOrWhiteSpace(initial) ? "#9100FF" : initial);
                if (!string.IsNullOrWhiteSpace(picked))
                {
                    box.CustomPaletteColors[slotIndex] = picked.ToUpperInvariant();
                    onColorSelected(picked.ToUpperInvariant());
                }
            };

            panel.Children.Add(slotGrid);
        }
    }

    private void DrawerHeaderTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializingUi || !_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
            return;

        box.HeaderText = DrawerHeaderTextBox?.Text ?? "";
        UpdateDrawerLivePreview();
        ModuleLayoutChanged?.Invoke(_activeDrawerModule);
    }

    private void OpenOverlayDrawer_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string key)
            OpenDrawerForModule(key);
    }

    private void CloseOverlayDrawer_Click(object sender, RoutedEventArgs e)
    {
        OverlayDrawerColumn.Width = new GridLength(0);
        OverlayCustomizerDrawer.Visibility = Visibility.Collapsed;
    }

    private void CopyModuleUrl_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null || sender is not FrameworkElement fe || fe.Tag is not string module)
            return;

        string url = $"{_engine.LocalOverlayUrl.TrimEnd('/')}/core/overlay-host.html?module={module}";
        try
        {
            WpfClipboard.SetText(url);
            ShowGalleryFeedback(AppLocalization.Format("gallery_url_copied", url));
            LogRequested?.Invoke(AppLocalization.Format("log_module_url_copied", url));
        }
        catch
        {
        }
    }

    private void ShowGalleryFeedback(string text)
    {
        if (GalleryCopyFeedbackText is null)
            return;

        GalleryCopyFeedbackText.Text = text;
        GalleryCopyFeedbackText.Visibility = Visibility.Visible;

        _galleryFeedbackTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
        _galleryFeedbackTimer.Stop();
        _galleryFeedbackTimer.Tick -= GalleryFeedbackTimer_Tick;
        _galleryFeedbackTimer.Tick += GalleryFeedbackTimer_Tick;
        _galleryFeedbackTimer.Start();
    }

    private void GalleryFeedbackTimer_Tick(object? sender, EventArgs e)
    {
        _galleryFeedbackTimer?.Stop();
        if (GalleryCopyFeedbackText is not null)
            GalleryCopyFeedbackText.Visibility = Visibility.Collapsed;
    }

    private void ToggleModuleOnCanvas_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string key)
            ModuleVisibilityToggled?.Invoke(key);
    }

    private void DrawerToggleCanvas_Click(object sender, RoutedEventArgs e)
    {
        ModuleVisibilityToggled?.Invoke(_activeDrawerModule);
        if (_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
        {
            DrawerAddToCanvasBtn.Content = box.Visible
                ? AppLocalization.Get("btn_active_canvas_remove")
                : AppLocalization.Get("btn_add_canvas");
        }
    }

    private void UploadCustomFrame_Click(object sender, RoutedEventArgs e) => CustomFrameUploadRequested?.Invoke();
    private void RemoveCustomFrame_Click(object sender, RoutedEventArgs e) => CustomFrameRemoveRequested?.Invoke();

    private void DrawerResetModule_Click(object sender, RoutedEventArgs e)
    {
        string mod = _activeDrawerModule;
        if (mod == "tts")
        {
            _isInitializingUi = true;
            try
            {
                if (SettingsTtsVoiceComboBox is not null) SettingsTtsVoiceComboBox.SelectedIndex = 0;
                if (TtsRateSlider is not null) TtsRateSlider.Value = 1.00;
                if (TtsPitchSlider is not null) TtsPitchSlider.Value = 0;
                if (DrawerTtsTestTextBox is not null) DrawerTtsTestTextBox.Text = AppLocalization.Get("test_tts_message");
                UpdateSliderReadouts();
            }
            finally
            {
                _isInitializingUi = false;
            }

            TtsSettingsChanged?.Invoke();
            LogRequested?.Invoke(AppLocalization.Format("log_module_reset", AppLocalization.Get("mod_tts_title")));
            return;
        }

        if (!_activeBoxes.TryGetValue(mod, out var box))
            return;

        box.FontFamily = "Montserrat";
        box.CardTheme = "transparent";
        box.UserColorHex = "#F8FAFC";
        box.UsePodiumColors = true;

        if (mod == "coins")
        {
            box.HeaderText = AppLocalization.Get("default_header_coins");
            box.ColorHex = "#F59E0B";
            box.ValueColorHex = "#F59E0B";
        }
        else if (mod == "likes")
        {
            box.HeaderText = AppLocalization.Get("default_header_likes");
            box.ColorHex = "#EF4444";
            box.ValueColorHex = "#EF4444";
        }
        else if (mod == "alert")
        {
            box.ColorHex = "#38BDF8";
            box.UserColorHex = "#F8FAFC";
            box.ValueColorHex = "#F59E0B";

            if (ActiveAlertSoundNameText is not null)
                ActiveAlertSoundNameText.Text = AppLocalization.Get("sound_default");
            if (ActiveFollowSoundNameText is not null)
                ActiveFollowSoundNameText.Text = AppLocalization.Get("sound_default");
            if (ActiveLikeSoundNameText is not null)
                ActiveLikeSoundNameText.Text = AppLocalization.Get("sound_default");

            string gTpl = AppLocalization.Get("default_tpl_gift");
            string fTpl = AppLocalization.Get("default_tpl_follow");
            string lTpl = AppLocalization.Get("default_tpl_like");

            _isInitializingUi = true;
            try
            {
                if (DrawerGiftAlertTemplateTextBox is not null) DrawerGiftAlertTemplateTextBox.Text = gTpl;
                if (DrawerFollowAlertTemplateTextBox is not null) DrawerFollowAlertTemplateTextBox.Text = fTpl;
                if (DrawerLikeAlertTemplateTextBox is not null) DrawerLikeAlertTemplateTextBox.Text = lTpl;
                if (DrawerVolumeSlider is not null) DrawerVolumeSlider.Value = 85;
                UpdateSliderReadouts();
            }
            finally
            {
                _isInitializingUi = false;
            }

            CustomAlertSoundChanged?.Invoke("");
            CustomFollowSoundChanged?.Invoke("");
            CustomLikeSoundChanged?.Invoke("");
            AlertVolumeChanged?.Invoke(0.85);
            AlertTemplatesChanged?.Invoke(gTpl, fTpl, lTpl);
        }

        OpenDrawerForModule(mod);
        ModuleLayoutChanged?.Invoke(mod);
        LogRequested?.Invoke(AppLocalization.Format("log_module_reset", mod));
    }

    private void DrawerSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi || !_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
            return;

        if (DrawerFontComboBox?.SelectedItem is string font)
            box.FontFamily = font;
        if (DrawerThemeComboBox?.SelectedValue is string theme)
            box.CardTheme = theme;
        if (DrawerPodiumColorsCheckBox is not null)
            box.UsePodiumColors = DrawerPodiumColorsCheckBox.IsChecked ?? false;

        UpdateDrawerLivePreview();
        ModuleLayoutChanged?.Invoke(_activeDrawerModule);
    }

    private void UpdateDrawerLivePreview()
    {
        if (!_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
            return;

        var headerBrush = UiHelpers.ParseBrushOrDefault(box.ColorHex, WpfColor.FromRgb(245, 158, 11));
        var userBrush = UiHelpers.ParseBrushOrDefault(box.UserColorHex, WpfColor.FromRgb(248, 250, 252));
        var valBrush = UiHelpers.ParseBrushOrDefault(box.ValueColorHex, WpfColor.FromRgb(245, 158, 11));

        if (_activeDrawerModule is "coins" or "likes")
        {
            bool isCoins = _activeDrawerModule == "coins";
            ApplyCardThemeToBorder(DrawerLeaderboardPreviewBox, box.CardTheme);

            string fallbackTitle = isCoins
                ? AppLocalization.Get("default_header_coins")
                : AppLocalization.Get("default_header_likes");
            DrawerPreviewHeader.Text = string.IsNullOrWhiteSpace(box.HeaderText) ? fallbackTitle : box.HeaderText;
            DrawerPreviewHeader.Foreground = headerBrush;

            string pPrefix = isCoins
                ? AppLocalization.Get("test_gifter_name")
                : AppLocalization.Get("test_liker_name");
            DrawerPreviewUser1.Text = $"{pPrefix}1";
            DrawerPreviewUser2.Text = $"{pPrefix}2";
            DrawerPreviewUser3.Text = $"{pPrefix}3";

            DrawerPreviewUser1.Foreground = userBrush;
            DrawerPreviewUser2.Foreground = userBrush;
            DrawerPreviewUser3.Foreground = userBrush;

            ApplyRankBadgeStyle(DrawerPreviewRank1, 1, box.UsePodiumColors, userBrush);
            ApplyRankBadgeStyle(DrawerPreviewRank2, 2, box.UsePodiumColors, userBrush);
            ApplyRankBadgeStyle(DrawerPreviewRank3, 3, box.UsePodiumColors, userBrush);

            DrawerPreviewScore1.Text = isCoins ? "250 " : "1.2k ";
            DrawerPreviewScore2.Text = isCoins ? "120 " : "640 ";
            DrawerPreviewScore3.Text = isCoins ? "50 " : "310 ";
            DrawerPreviewScore1.Foreground = valBrush;
            DrawerPreviewScore2.Foreground = valBrush;
            DrawerPreviewScore3.Foreground = valBrush;

            DrawerPreviewCoin1.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;
            DrawerPreviewCoin2.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;
            DrawerPreviewCoin3.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;

            DrawerPreviewHeart1.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;
            DrawerPreviewHeart2.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;
            DrawerPreviewHeart3.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;

            UiHelpers.ApplyFontFamily(DrawerLeaderboardPreviewBox, box.FontFamily);
        }
        else if (_activeDrawerModule == "alert")
        {
            ApplyCardThemeToBorder(DrawerAlertPreviewBox, box.CardTheme);
            RenderAlertTemplatePreview();
            UiHelpers.ApplyFontFamily(DrawerAlertPreviewBox, box.FontFamily);
        }
    }

    private void RenderAlertTemplatePreview(GiftCatalogEntry? overrideGift = null)
    {
        if (DrawerAlertPreviewTokensPanel is null || !_activeBoxes.TryGetValue("alert", out var box))
            return;

        var nameBrush = UiHelpers.ParseBrushOrDefault(box.ColorHex, WpfColor.FromRgb(56, 189, 248));
        var bodyBrush = UiHelpers.ParseBrushOrDefault(box.UserColorHex, WpfColor.FromRgb(248, 250, 252));
        var valBrush = UiHelpers.ParseBrushOrDefault(box.ValueColorHex, WpfColor.FromRgb(245, 158, 11));

        string viewer = AppLocalization.Get("test_viewer_name");
        string follower = AppLocalization.Get("test_follower_name");
        var sampleGift = overrideGift
            ?? _giftCatalog.FirstOrDefault(g =>
                g.Name.Equals("Rózsa", StringComparison.OrdinalIgnoreCase) ||
                g.Name.Equals("Rose", StringComparison.OrdinalIgnoreCase))
            ?? _giftCatalog.FirstOrDefault();

        string giftName = sampleGift?.Name ?? AppLocalization.Get("default_gift_name");
        string mode = _activeAlertPreviewMode;
        string templateText;
        string activeName;

        if (mode == "follow")
        {
            templateText = FollowAlertTemplate;
            activeName = follower;
            if (DrawerAlertMainImg is not null && _followPreviewBitmap is not null)
                DrawerAlertMainImg.Source = _followPreviewBitmap;
        }
        else if (mode == "like")
        {
            templateText = LikeAlertTemplate;
            activeName = viewer;
            if (DrawerAlertMainImg is not null && _likePreviewBitmap is not null)
                DrawerAlertMainImg.Source = _likePreviewBitmap;
        }
        else
        {
            templateText = GiftAlertTemplate;
            activeName = viewer;
            if (DrawerAlertMainImg is not null && _giftBoxPreviewBitmap is not null)
                DrawerAlertMainImg.Source = _giftBoxPreviewBitmap;
        }

        string tokenized = templateText
            .Replace("{username}", $"[[USER:{activeName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{nickname}", $"[[USER:{activeName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{repeatcount}", "[[VAL:5]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{coins}", $"[[VAL:{(sampleGift?.Coins ?? 5).ToString(CultureInfo.InvariantCulture)}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{likecount}", "[[VAL:100]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{totallikecount}", "[[VAL:1 000]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{giftname}", $"[[VAL:{giftName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{gift}", "[[GIFTICON]]", StringComparison.OrdinalIgnoreCase);

        DrawerAlertPreviewTokensPanel.Children.Clear();

        foreach (string part in AlertTokenRegex.Split(tokenized))
        {
            if (string.IsNullOrEmpty(part))
                continue;

            if (part.StartsWith("[[USER:", StringComparison.Ordinal))
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part[7..^2],
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = nameBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else if (part.StartsWith("[[VAL:", StringComparison.Ordinal))
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part[6..^2],
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = valBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else if (part == "[[GIFTICON]]")
            {
                if (mode == "gift" && sampleGift?.PreviewImage is not null)
                {
                    DrawerAlertPreviewTokensPanel.Children.Add(new WpfImage
                    {
                        Source = sampleGift.PreviewImage,
                        Width = 24,
                        Height = 24,
                        Margin = new Thickness(3, 0, 3, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
            }
            else
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = bodyBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
        }
    }

    private static void ApplyRankBadgeStyle(FrameworkElement? rankElement, int rank, bool usePodiumColors, WpfBrush fallbackTextBrush)
    {
        if (rankElement is null)
            return;

        if (usePodiumColors && rank is >= 1 and <= 3)
        {
            WpfBrush bgBrush = rank switch
            {
                1 => new SolidColorBrush(WpfColor.FromRgb(250, 204, 21)),
                2 => new SolidColorBrush(WpfColor.FromRgb(203, 213, 225)),
                _ => new SolidColorBrush(WpfColor.FromRgb(217, 119, 6))
            };
            WpfBrush fgBrush = new SolidColorBrush(WpfColor.FromRgb(9, 13, 22));

            if (rankElement is Border b)
            {
                b.Background = bgBrush;
                b.BorderBrush = WpfBrushes.Transparent;
                b.BorderThickness = new Thickness(0);
                if (b.Child is TextBlock tb)
                    tb.Foreground = fgBrush;
            }
            else if (rankElement is TextBlock tb)
            {
                tb.Background = bgBrush;
                tb.Foreground = fgBrush;
            }
        }
        else
        {
            if (rankElement is Border b)
            {
                b.Background = WpfBrushes.Transparent;
                b.BorderBrush = WpfBrushes.Transparent;
                b.BorderThickness = new Thickness(0);
                if (b.Child is TextBlock tb)
                    tb.Foreground = fallbackTextBrush;
            }
            else if (rankElement is TextBlock tb)
            {
                tb.Background = WpfBrushes.Transparent;
                tb.Foreground = fallbackTextBrush;
            }
        }
    }

    private void AlertTemplate_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        if (sender == DrawerFollowAlertTemplateTextBox)
            _activeAlertPreviewMode = "follow";
        else if (sender == DrawerLikeAlertTemplateTextBox)
            _activeAlertPreviewMode = "like";
        else if (sender == DrawerGiftAlertTemplateTextBox)
            _activeAlertPreviewMode = "gift";

        UpdateDrawerLivePreview();
        AlertTemplatesChanged?.Invoke(GiftAlertTemplate, FollowAlertTemplate, LikeAlertTemplate);
    }

    private void InsertPlaceholder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string token)
            return;

        var target = _lastFocusedTemplateBox ?? DrawerGiftAlertTemplateTextBox;
        if (target is null)
            return;

        int caret = target.CaretIndex;
        target.Text = target.Text.Insert(caret, token);
        target.CaretIndex = caret + token.Length;
        target.Focus();
    }

    private void TestGiftOverlay_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null) return;

        _activeAlertPreviewMode = "gift";

        GiftCatalogEntry sample = _giftCatalog.Count > 0
            ? _giftCatalog[Random.Shared.Next(_giftCatalog.Count)]
            : new GiftCatalogEntry { Name = "Rózsa", Coins = 1 };

        RenderAlertTemplatePreview(sample);
        if (_activeBoxes.TryGetValue("alert", out var box))
            UiHelpers.ApplyFontFamily(DrawerAlertPreviewBox, box.FontFamily);

        string viewer = AppLocalization.Get("test_viewer_name");
        _engine.RegisterGift(viewer, sample.Name, 5, Math.Max(1, sample.Coins), sample.WebImageUrl, isTest: true);
        TestGiftTriggered?.Invoke(viewer, 5, Math.Max(1, sample.Coins));
    }

    private void TestFollowOverlay_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null) return;

        _activeAlertPreviewMode = "follow";
        UpdateDrawerLivePreview();

        string follower = AppLocalization.Get("test_follower_name");
        _engine.RegisterFollow(follower, "", isTest: true);
        TestFollowTriggered?.Invoke();
    }

    private void TestLikeOverlay_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null) return;

        _activeAlertPreviewMode = "like";
        UpdateDrawerLivePreview();

        _engine.TriggerTestLikeMilestone();
    }

    private void TestChatTextBox_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SendTestChat_Click(sender, e);
            e.Handled = true;
        }
    }

    private void SendTestChat_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null) return;

        string text = string.IsNullOrWhiteSpace(DrawerTtsTestTextBox?.Text)
            ? AppLocalization.Get("test_tts_message")
            : DrawerTtsTestTextBox.Text.Trim();

        TtsSettingsChanged?.Invoke();
        _engine.EnqueueChatMessage(AppLocalization.Get("test_viewer_name"), text, isTest: true);
    }

    private void DrawerVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderReadouts();

        if (_isInitializingUi)
            return;

        AlertVolumeChanged?.Invoke((DrawerVolumeSlider?.Value ?? 85) / 100.0);
        TtsSettingsChanged?.Invoke();
    }

    private void TtsProsodySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderReadouts();

        if (_isInitializingUi)
            return;

        TtsSettingsChanged?.Invoke();
    }

    private void SettingsTtsVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        if (DrawerTtsVoicePreviewText is not null)
            DrawerTtsVoicePreviewText.Text = AppLocalization.Format("drawer_active_voice", SelectedTtsVoiceId);

        TtsSettingsChanged?.Invoke();
    }
    private void UpdateTtsControlsEnabledState()
    {
        bool enabled = IsTtsEnabled;

        if (SettingsTtsVoiceComboBox is not null)
        {
            SettingsTtsVoiceComboBox.IsEnabled = enabled;
            SettingsTtsVoiceComboBox.Opacity = enabled ? 1.0 : 0.45;
        }

        if (TtsRateSlider is not null)
        {
            TtsRateSlider.IsEnabled = enabled;
            TtsRateSlider.Opacity = enabled ? 1.0 : 0.45;
        }

        if (TtsPitchSlider is not null)
        {
            TtsPitchSlider.IsEnabled = enabled;
            TtsPitchSlider.Opacity = enabled ? 1.0 : 0.45;
        }
        
        if (TtsVolumeSlider is not null)
        {
            TtsVolumeSlider.IsEnabled = enabled;
            TtsVolumeSlider.Opacity = enabled ? 1.0 : 0.45;
        }

        if (DrawerTtsTestTextBox is not null)
        {
            DrawerTtsTestTextBox.IsEnabled = enabled;
            DrawerTtsTestTextBox.Opacity = enabled ? 1.0 : 0.45;
        }

        if (SendTestChatBtn is not null)
        {
            SendTestChatBtn.IsEnabled = enabled;
            SendTestChatBtn.Opacity = enabled ? 1.0 : 0.45;
        }
    }

    private void TtsEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        UpdateTtsControlsEnabledState();

        if (_isInitializingUi)
            return;

        TtsSettingsChanged?.Invoke();
    }
    private void TtsVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        int percent = (int)Math.Round(e.NewValue);
        string label = $"{percent}%";

        if (TtsVolumeValueText is not null)
            TtsVolumeValueText.Text = label;

        if (TtsVolumeSlider is not null)
            TtsVolumeSlider.Tag = label;

        if (_isInitializingUi)
            return;

        TtsSettingsChanged?.Invoke();
    }
    private async void OpenAudioPickerModal_Click(object sender, RoutedEventArgs e)
    {
        _activeAudioSlot = (sender as FrameworkElement)?.Tag as string ?? "gift";

        if (AudioPickerModalTitle is not null)
            AudioPickerModalTitle.Text = _activeAudioSlot switch
            {
                "follow" => AppLocalization.Get("audio_modal_follow"),
                "like" => AppLocalization.Get("audio_modal_like"),
                _ => AppLocalization.Get("audio_modal_gift")
            };

        if (AudioPickerModalOverlay is not null)
            AudioPickerModalOverlay.Visibility = Visibility.Visible;

        MyInstantsSearchTextBox?.Focus();

        if (MyInstantsResultsControl?.ItemsSource is null)
            await LoadMyInstantsSoundsAsync(MyInstantsSearchTextBox?.Text ?? "");
    }

    private void CloseAudioPickerModal_Click(object sender, RoutedEventArgs e)
    {
        if (AudioPickerModalOverlay is not null)
            AudioPickerModalOverlay.Visibility = Visibility.Collapsed;
    }

    private void AudioPickerBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (AudioPickerModalOverlay is not null)
            AudioPickerModalOverlay.Visibility = Visibility.Collapsed;
    }

    private void AudioPickerCard_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void MyInstantsLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch
        {
        }
        e.Handled = true;
    }

    private void ApplySelectedAudioSlot(string slot, string displayName, string assetUrl)
    {
        switch (slot)
        {
            case "follow":
                if (ActiveFollowSoundNameText is not null)
                    ActiveFollowSoundNameText.Text = displayName;
                CustomFollowSoundChanged?.Invoke(assetUrl);
                break;

            case "like":
                if (ActiveLikeSoundNameText is not null)
                    ActiveLikeSoundNameText.Text = displayName;
                CustomLikeSoundChanged?.Invoke(assetUrl);
                break;

            default:
                if (ActiveAlertSoundNameText is not null)
                    ActiveAlertSoundNameText.Text = displayName;
                CustomAlertSoundChanged?.Invoke(assetUrl);
                break;
        }
    }

    private void InspectorUploadAlertSound_Click(object sender, RoutedEventArgs e)
    {
        string? pickedFile = CustomFilePickerDialog.ShowPicker(
            Window.GetWindow(this),
            AppLocalization.Get("picker_title_audio"),
            [".mp3", ".wav", ".ogg"]);

        if (string.IsNullOrWhiteSpace(pickedFile))
            return;

        try
        {
            string destDir = Path.Combine(_appDataDir, "assets");
            Directory.CreateDirectory(destDir);
            string fileName = Path.GetFileName(pickedFile);
            string destFile = Path.Combine(destDir, fileName);
            File.Copy(pickedFile, destFile, overwrite: true);

            if (AudioPickerModalOverlay is not null)
                AudioPickerModalOverlay.Visibility = Visibility.Collapsed;

            ApplySelectedAudioSlot(_activeAudioSlot, fileName, "/assets/" + Uri.EscapeDataString(fileName));
            LogRequested?.Invoke(AppLocalization.Format("log_alert_sound_set", fileName));
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[Alert] {ex.Message}");
        }
    }

    private void InspectorResetAlertSound_Click(object sender, RoutedEventArgs e)
    {
        string slot = (sender as FrameworkElement)?.Tag as string ?? "gift";
        ApplySelectedAudioSlot(slot, AppLocalization.Get("sound_default"), "");
        LogRequested?.Invoke(AppLocalization.Get("log_alert_sound_reset"));
    }

    private async void MyInstantsSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _myInstantsDebounceCts?.Cancel();
        _myInstantsDebounceCts = new CancellationTokenSource();
        var token = _myInstantsDebounceCts.Token;

        string query = MyInstantsSearchTextBox?.Text ?? "";

        try
        {
            await Task.Delay(350, token);
            await LoadMyInstantsSoundsAsync(query, token);
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async Task LoadMyInstantsSoundsAsync(string query, CancellationToken cancellationToken = default)
    {
        if (MyInstantsStatusText is not null)
        {
            MyInstantsStatusText.Text = AppLocalization.Get("myinstants_searching");
            MyInstantsStatusText.Visibility = Visibility.Visible;
        }

        try
        {
            var list = await _myInstants.SearchAsync(query, cancellationToken);

            if (MyInstantsResultsControl is not null)
                MyInstantsResultsControl.ItemsSource = list;

            if (MyInstantsStatusText is not null)
            {
                if (list.Count == 0)
                {
                    MyInstantsStatusText.Text = AppLocalization.Get("myinstants_no_results");
                    MyInstantsStatusText.Visibility = Visibility.Visible;
                }
                else
                {
                    MyInstantsStatusText.Visibility = Visibility.Collapsed;
                }
            }
        }
        catch (TaskCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (MyInstantsStatusText is not null)
            {
                MyInstantsStatusText.Text = AppLocalization.Format("myinstants_error", ex.Message);
                MyInstantsStatusText.Visibility = Visibility.Visible;
            }
        }
    }

    private async void MyInstantsPreview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string mp3Url && !string.IsNullOrWhiteSpace(mp3Url))
            await _myInstants.PreviewAsync(mp3Url, 0.8);
    }

    private async void MyInstantsSelect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not MyInstantSearchResult item)
            return;

        try
        {
            string destDir = Path.Combine(_appDataDir, "assets");
            string fileName = await _myInstants.DownloadToAssetsAsync(item, destDir);

            if (AudioPickerModalOverlay is not null)
                AudioPickerModalOverlay.Visibility = Visibility.Collapsed;

            ApplySelectedAudioSlot(_activeAudioSlot, item.Title, "/assets/" + Uri.EscapeDataString(fileName));
            LogRequested?.Invoke(AppLocalization.Format("log_alert_myinstants_set", item.Title));
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[Alert] {ex.Message}");
        }
    }

    internal static void ApplyCardThemeToBorder(Border border, string? theme)
    {
        switch ((theme ?? "transparent").ToLowerInvariant())
        {
            case "glass":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(180, 15, 23, 42));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 255, 255, 255));
                border.BorderThickness = new Thickness(1);
                break;
            case "neon":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(215, 7, 12, 28));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248));
                border.BorderThickness = new Thickness(1.6);
                break;
            case "dark":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(240, 9, 13, 22));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
                border.BorderThickness = new Thickness(1);
                break;
            default:
                border.Background = WpfBrushes.Transparent;
                border.BorderBrush = WpfBrushes.Transparent;
                border.BorderThickness = new Thickness(0);
                break;
        }
    }
    internal static string FormatSoundDisplayName(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return AppLocalization.Get("sound_default");

        string name = Path.GetFileName(url.Trim('/'));
        name = Uri.UnescapeDataString(name);
        if (name.StartsWith("mi_", StringComparison.OrdinalIgnoreCase))
            name = name[3..];

        name = Path.GetFileNameWithoutExtension(name).Replace('_', ' ').Trim();
        return string.IsNullOrWhiteSpace(name) ? AppLocalization.Get("sound_default") : name;
    }
}