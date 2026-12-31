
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

    public double VolumePercent =>
        Math.Clamp(DrawerVolumeSlider?.Value ?? 85, 0, 100);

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
        ObservableCollection<CardThemeOption> cardThemeOptions,
        ObservableCollection<GiftCatalogEntry> giftCatalog)
    {
        _engine = engine;
        _appDataDir = appDataDir;
        _activeBoxes = activeBoxes;
        _cardThemeOptions = cardThemeOptions;
        _giftCatalog = giftCatalog;

        _isInitializingUi = true;
        try
        {
            if (DrawerThemeComboBox is not null)
            {
                DrawerThemeComboBox.ItemsSource = _cardThemeOptions;
                if (_cardThemeOptions.Count > 0 && DrawerThemeComboBox.SelectedIndex < 0)
                    DrawerThemeComboBox.SelectedIndex = 0;
            }

            if (DrawerFontComboBox is not null)
            {
                DrawerFontComboBox.ItemsSource = TrendyFonts.ToList();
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
        int volumePercent = 90,
        string activeGiftSoundFileName = "",
        string activeFollowSoundFileName = "")
    {
        _isInitializingUi = true;
        try
        {
            if (DrawerVolumeSlider is not null)
                DrawerVolumeSlider.Value = Math.Clamp(volumePercent, 0, 100);

            UpdateSliderReadouts();

            if (ActiveAlertSoundNameText is not null)
                ActiveAlertSoundNameText.Text = string.IsNullOrWhiteSpace(activeGiftSoundFileName)
                    ? AppLocalization.Get("sound_default")
                    : activeGiftSoundFileName;

            if (ActiveFollowSoundNameText is not null && !string.IsNullOrWhiteSpace(activeFollowSoundFileName))
                ActiveFollowSoundNameText.Text = activeFollowSoundFileName;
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

    private bool _systemFontsLoaded;

    private void EnsureSystemFontsLoaded()
    {
        if (_systemFontsLoaded || DrawerFontComboBox is null)
            return;
        _systemFontsLoaded = true;

        try
        {
            string? selected = DrawerFontComboBox.SelectedItem as string;
            var systemFonts = Fonts.SystemFontFamilies
                .Select(f => f.Source)
                .OrderBy(n => n);

            var mergedFonts = TrendyFonts
                .Concat(systemFonts)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool prevInit = _isInitializingUi;
            _isInitializingUi = true;
            try
            {
                DrawerFontComboBox.ItemsSource = mergedFonts;
                if (!string.IsNullOrWhiteSpace(selected))
                    DrawerFontComboBox.SelectedItem = mergedFonts.FirstOrDefault(f => f.Equals(selected, StringComparison.OrdinalIgnoreCase)) ?? "Montserrat";
            }
            finally
            {
                _isInitializingUi = prevInit;
            }
        }
        catch
        {
        }
    }

    public void OpenDrawerForModule(string key)
    {
        EnsureSystemFontsLoaded();
        _activeDrawerModule = key.ToLowerInvariant();

        OverlayDrawerColumn.Width = new GridLength(380);
        OverlayCustomizerDrawer.Visibility = Visibility.Visible;

        DrawerTitleText.Text = _activeDrawerModule switch
        {
            "coins" => AppLocalization.Get("mod_coins_title"),
            "likes" => AppLocalization.Get("mod_likes_title"),
            "alert" => AppLocalization.Get("mod_alert_title"),
            _ => AppLocalization.Get("btn_customize")
        };

        bool isAlert = _activeDrawerModule == "alert";
        bool isLeaderboard = _activeDrawerModule is "coins" or "likes";

        DrawerLeaderboardPreviewBox.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerAlertPreviewBox.Visibility = isAlert ? Visibility.Visible : Visibility.Collapsed;

        DrawerHeaderEditSection.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerVisualStyleOptions.Visibility = Visibility.Visible;
        DrawerLeaderboardOptions.Visibility = isLeaderboard ? Visibility.Visible : Visibility.Collapsed;
        DrawerAlertOptions.Visibility = isAlert ? Visibility.Visible : Visibility.Collapsed;
        DrawerAddToCanvasBtn.Visibility = Visibility.Visible;

        if (Palette1Label is not null)
            Palette1Label.Text = isAlert ? AppLocalization.Get("palette_alert_name") : AppLocalization.Get("palette_lb_header");
        if (Palette2Label is not null)
            Palette2Label.Text = isAlert ? AppLocalization.Get("palette_alert_body") : AppLocalization.Get("palette_lb_user");
        if (Palette3Label is not null)
            Palette3Label.Text = isAlert ? AppLocalization.Get("palette_alert_val") : AppLocalization.Get("palette_lb_val");

        if (_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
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

    private void DrawerVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateSliderReadouts();

        if (_isInitializingUi)
            return;

        AlertVolumeChanged?.Invoke((DrawerVolumeSlider?.Value ?? 85) / 100.0);
    }
}
