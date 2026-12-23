namespace StreamOverlayController;

public partial class MainWindow : Window
{
    private void PushLayoutAndAssetsToEngine()
    {
        _engine.UpdateOverlayState(
            BuildLayoutJsonPayload(),
            true,
            _customFollowIconUrl,
            _customAlertSoundUrl,
            _customFollowSoundUrl,
            _customLikeSoundUrl);
    }
    private void NotifyLayoutChanged(bool persistToDisk = false)
    {
        PushLayoutAndAssetsToEngine();
        if (persistToDisk)
            SaveLayout();
    }
    private const int DefaultOverlayPort = 8787;
    private const string SettingsFileName = "settings.json";
    private const string LayoutFileName = "layout.json";
    private string _customFollowIconUrl = "";

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly LiveEngine _engine;
    private readonly string _appDataDir;
    private readonly string _logsDir;
    private readonly string _settingsPath;
    private readonly string _layoutPath;
    private readonly object _fileLogLock = new();

    public sealed class StyledLogEntry
    {
        public string Timestamp { get; init; } = "";
        public string TagLabel { get; init; } = "";
        public string Message { get; init; } = "";
        public WpfBrush BadgeBackground { get; init; } = WpfBrushes.Transparent;
        public WpfBrush TagForeground { get; init; } = WpfBrushes.LightGray;
        public WpfBrush MessageForeground { get; init; } = WpfBrushes.White;
    }

    private readonly ObservableCollection<StyledLogEntry> _liveFeedEntries = [];
    private readonly ObservableCollection<StyledLogEntry> _connectionLogEntries = [];
    private readonly ObservableCollection<StyledLogEntry> _activityLogEntries = [];
    private readonly ObservableCollection<StyledLogEntry> _uiSettingsLogEntries = [];
    private readonly ObservableCollection<StyledLogEntry> _debugLogEntries = [];
    private string _activeLogCategory = "connection";

    private readonly ObservableCollection<TtsVoiceOption> _voiceOptions = [];
    private readonly ObservableCollection<LanguageOption> _languageOptions = [];
    private readonly ObservableCollection<CardThemeOption> _cardThemeOptions = [];
    private readonly ObservableCollection<GiftCatalogEntry> _giftCatalog = [];

    private CancellationTokenSource? _bridgeCts;
    private LiveState _currentLiveState = LiveState.Offline;
    private bool _isInitializingUi = true;
    private bool _isClosing;
    private bool _isExplicitExit;
    private NotifyIcon? _trayIcon;

    private readonly Dictionary<string, BoxLayoutItem> _landscapeBoxes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BoxLayoutItem> _portraitBoxes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BoxLayoutItem> _activeBoxes = new(StringComparer.OrdinalIgnoreCase);

    private string _selectedBoxKey = "coins";
    private bool _isPortraitMode = true;
    private string _customFrameUrl = "";
    private string _customAlertSoundUrl = "";
    private string _customFollowSoundUrl = "";
    private string _customLikeSoundUrl = "";
    private double _alertVolume = 0.85;
    private string _giftAlertTemplate = AppLocalization.Get("default_tpl_gift");
    private string _followAlertTemplate = "{username} mostantól a közösség tagja!";
    private string _likeAlertTemplate = "{totallikecount} lájk mérföldkő elérve!";
    private DispatcherTimer? _settingsFeedbackTimer;

    public bool ShouldStartMinimized => SettingsStartMinimizedCheckBox?.IsChecked == true;
    public MainWindow()
    {
        InitializeComponent();

        if (LiveFeedItemsControl is not null)
            LiveFeedItemsControl.ItemsSource = _liveFeedEntries;

        _appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StreamOverlayController");
        Directory.CreateDirectory(_appDataDir);
        _logsDir = Path.Combine(_appDataDir, "logs");
        Directory.CreateDirectory(_logsDir);

        _settingsPath = Path.Combine(_appDataDir, SettingsFileName);
        _layoutPath = Path.Combine(_appDataDir, LayoutFileName);

        InitializeSystemTrayIcon();

        _engine = new LiveEngine(AppendLog);

        InitializeComboOptions();
        InitializeDefaultBoxLayouts();

        LoadSettings();
        string loadedLang = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu";
        AppLocalization.SetLanguage(loadedLang);
        ApplyUiLanguage(loadedLang);
        LoadGiftCatalog();

        _engine.StartOverlayServer(DefaultOverlayPort);

        OverlaysViewControl.Initialize(
            _engine,
            _appDataDir,
            _activeBoxes,
            _voiceOptions,
            _cardThemeOptions,
            _giftCatalog);
        WireOverlaysViewEvents();

        LoadLayout();

        InitializeEnhancedFeatures();

        OverlaysViewControl.GiftAlertTemplate = _giftAlertTemplate;
        OverlaysViewControl.FollowAlertTemplate = _followAlertTemplate;
        OverlaysViewControl.LikeAlertTemplate = _likeAlertTemplate;

        _isInitializingUi = false;

        SetActiveMainPanel("home");
        SelectLogCategory("connection");
        ApplyAllBoxLayoutsToCanvas();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
        RefreshSourcesList();
        NotifyLayoutChanged();;
        UpdateLiveStatusIndicator(LiveState.Offline, "");
        _engine.LoadDefaultPreviewStats();
        UpdateOverlayUrlText();

        if (ShouldStartMinimized && _trayIcon is not null)
        {
            _trayIcon.Visible = true;
            _trayIcon.ShowBalloonTip(
                2000,
                "Stream Overlay Controller",
                AppLocalization.Get("tray_minimized_tip"),
                ToolTipIcon.Info);
        }

        if (SettingsAutoConnectCheckBox?.IsChecked == true && !string.IsNullOrWhiteSpace(SettingsChannelTextBox?.Text))
        {
            _ = Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(400);
                if (!_isClosing && _currentLiveState == LiveState.Offline)
                {
                    await StartBridgeConnectionAsync();
                }
            });
        }
        _ = UpdateCheckerDialog.CheckInBackgroundAsync(this, AppendLog, ExitApplicationCompletely);
    }

    private void WireOverlaysViewEvents()
    {
        OverlaysViewControl.ModuleLayoutChanged += key =>
        {
            ApplyBoxLayoutToCanvas(key);
            SaveCurrentActiveIntoCurrentProfile();
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.ModuleVisibilityToggled += key =>
        {
            if (!_activeBoxes.TryGetValue(key, out var box))
                return;

            box.Visible = !box.Visible;
            ApplyBoxLayoutToCanvas(key);
            RefreshSourcesList();
            OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
            UpdateFloatingInspectorBar();
            SaveCurrentActiveIntoCurrentProfile();
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.CustomFrameUploadRequested += () => UploadCustomFrame();
        OverlaysViewControl.CustomFrameRemoveRequested += () => RemoveCustomFrame();

        OverlaysViewControl.AlertTemplatesChanged += (giftTpl, followTpl, likeTpl) =>
        {
            _giftAlertTemplate = giftTpl;
            _followAlertTemplate = followTpl;
            _likeAlertTemplate = likeTpl;
            RefreshCanvasTestDisplay();
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.CustomAlertSoundChanged += soundUrl =>
        {
            _customAlertSoundUrl = soundUrl;
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.CustomFollowSoundChanged += soundUrl =>
        {
            _customFollowSoundUrl = soundUrl;
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.CustomLikeSoundChanged += soundUrl =>
        {
            _customLikeSoundUrl = soundUrl;
            NotifyLayoutChanged();;
            SaveLayout();
        };

        OverlaysViewControl.AlertVolumeChanged += vol =>
        {
            _alertVolume = Math.Clamp(vol, 0.0, 1.0);
            NotifyLayoutChanged();;
            SaveSettings();
            SaveLayout();
        };

        OverlaysViewControl.TtsSettingsChanged += () =>
        {
            ApplyTtsSettingsFromUi();
            SaveSettings();
        };

        OverlaysViewControl.LogRequested += AppendLog;
    }

    private void InitializeSystemTrayIcon()
    {
        Icon appIcon;
        try
        {
            string icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            appIcon = File.Exists(icoPath) ? new Icon(icoPath) : SystemIcons.Application;
        }
        catch
        {
            appIcon = SystemIcons.Application;
        }

        var menu = new System.Windows.Forms.ContextMenuStrip
        {
            Renderer = new DarkTrayMenuRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            AutoSize = true,
            Padding = new Padding(2, 4, 2, 4)
        };

        var openItem = new ToolStripMenuItem(AppLocalization.Get("tray_open"), null, (_, _) => RestoreFromSystemTray())
        {
            ForeColor = System.Drawing.Color.FromArgb(248, 250, 252),
            Font = new Font("Segoe UI", 10f, System.Drawing.FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 6, 12, 6)
        };

        var exitItem = new ToolStripMenuItem(AppLocalization.Get("tray_exit"), null, (_, _) => ExitApplicationCompletely())
        {
            ForeColor = System.Drawing.Color.FromArgb(248, 113, 113),
            Font = new Font("Segoe UI", 10f, System.Drawing.FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 6, 12, 6)
        };

        menu.HandleCreated += (_, _) => TryApplyWin11RoundedCorner(menu.Handle);
        menu.Opening += (_, _) =>
        {
            openItem.Text = AppLocalization.Get("tray_open");
            exitItem.Text = AppLocalization.Get("tray_exit");
        };
        menu.Opened += (_, _) =>
        {
            TryApplyWin11RoundedCorner(menu.Handle);
            ApplyRoundedRegionFallback((System.Windows.Forms.ContextMenuStrip)menu, 10);
        };

        menu.Items.Add(openItem);
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Icon = appIcon,
            Text = "Stream Overlay Controller",
            ContextMenuStrip = menu,
            Visible = false
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromSystemTray();
    }

    private static void TryApplyWin11RoundedCorner(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return;

        try
        {
            const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
            const int DWMWCP_ROUND = 2;
            int preference = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
        }
    }

    private static void ApplyRoundedRegionFallback(System.Windows.Forms.Control ctrl, int radius)
    {
        if (ctrl.Width <= 0 || ctrl.Height <= 0)
            return;

        try
        {
            using var path = CreateRoundedRectanglePath(0, 0, ctrl.Width, ctrl.Height, radius);
            var oldRegion = ctrl.Region;
            ctrl.Region = new System.Drawing.Region(path);
            oldRegion?.Dispose();
        }
        catch
        {
        }
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRectanglePath(float x, float y, float w, float h, float r)
    {
        float d = r * 2f;
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DarkTrayMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly System.Drawing.Color BgColor = System.Drawing.Color.FromArgb(24, 24, 28);
        private static readonly System.Drawing.Color HoverColor = System.Drawing.Color.FromArgb(42, 42, 48);
        private static readonly System.Drawing.Color BorderColor = System.Drawing.Color.FromArgb(63, 63, 70);
        private static readonly System.Drawing.Color AccentColor = System.Drawing.Color.FromArgb(56, 189, 248);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new System.Drawing.SolidBrush(BgColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new System.Drawing.Pen(BorderColor, 1f);
            using var path = CreateRoundedRectanglePath(0.5f, 0.5f, e.AffectedBounds.Width - 1.5f, e.AffectedBounds.Height - 1.5f, 10f);
            e.Graphics.DrawPath(pen, path);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var cr = e.Item.ContentRectangle;
            var rect = new System.Drawing.RectangleF(cr.X + 4, cr.Y + 2, cr.Width - 9, cr.Height - 4);
            if (e.Item.Selected)
            {
                using var fill = new System.Drawing.SolidBrush(HoverColor);
                using var pen = new System.Drawing.Pen(AccentColor, 1.2f);
                using var path = CreateRoundedRectanglePath(rect.X, rect.Y, rect.Width, rect.Height, 6f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
            else
            {
                using var fill = new System.Drawing.SolidBrush(BgColor);
                e.Graphics.FillRectangle(fill, cr);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var textRect = new System.Drawing.Rectangle(14, -2, e.Item.Width - 18, e.Item.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.Text,
                e.TextFont,
                textRect,
                e.TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(45, 45, 52), 1f);
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }
    }

    private void HideToSystemTray()
    {
        Hide();
        ShowInTaskbar = false;

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = true;
            _trayIcon.ShowBalloonTip(
                2000,
                "Stream Overlay Controller",
                AppLocalization.Get("tray_minimized_tip"),
                ToolTipIcon.Info);
        }
    }

    private void RestoreFromSystemTray()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplicationCompletely()
    {
        _isExplicitExit = true;
        Close();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (RootWindowGrid is not null)
        {
            RootWindowGrid.Margin = WindowState == WindowState.Maximized
                ? new Thickness(7)
                : new Thickness(0);
        }
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void MaximizeRestoreWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void ExitToTrayButton_Click(object sender, RoutedEventArgs e)
        => HideToSystemTray();

    private void ExitButton_Click(object sender, RoutedEventArgs e)
        => ExitApplicationCompletely();

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateCanvasZoom();

        if (TryFindResource("PulseHeartStoryboard") is Storyboard heartSb)
        {
            heartSb.Begin(HeartIcon1, true);
            heartSb.Begin(HeartIcon2, true);
            heartSb.Begin(HeartIcon3, true);
        }
    }

    private void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape && ConfirmResetOverlay is not null && ConfirmResetOverlay.Visibility == Visibility.Visible)
        {
            ConfirmResetOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete && DesignerPanel.Visibility == Visibility.Visible && !IsTextInputFocused())
        {
            if (_activeBoxes.TryGetValue(_selectedBoxKey, out var box) && !box.Locked && box.Visible)
            {
                box.Visible = false;
                ApplyBoxLayoutToCanvas(_selectedBoxKey);
                RefreshSourcesList();
                OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
                NotifyLayoutChanged();;
                SaveLayout();
                e.Handled = true;
            }
        }
    }

    private bool IsTextInputFocused() => Keyboard.FocusedElement is WpfTextBoxBase or WpfTextBox or PasswordBox;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExplicitExit)
        {
            e.Cancel = true;
            HideToSystemTray();
            return;
        }

        _isClosing = true;
        _settingsFeedbackTimer?.Stop();

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        try
        {
            _bridgeCts?.Cancel();
            _bridgeCts?.Dispose();
            _bridgeCts = null;
        }
        catch
        {
        }

        SaveSettings();
        SaveLayout();

        try
        {
            _engine.Dispose();
        }
        catch
        {
        }

        base.OnClosing(e);
    }

    private void InitializeComboOptions()
    {
        _voiceOptions.Clear();
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "hu-HU-TamasNeural", DisplayName = "Magyar - Tamás (Férfi, Neural)", LanguageCode = "hu-HU" });
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "hu-HU-NoemiNeural", DisplayName = "Magyar - Noémi (Női, Neural)", LanguageCode = "hu-HU" });
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "en-US-GuyNeural", DisplayName = "English - Guy (Male, Neural)", LanguageCode = "en-US" });
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "en-US-JennyNeural", DisplayName = "English - Jenny (Female, Neural)", LanguageCode = "en-US" });
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "de-DE-ConradNeural", DisplayName = "Deutsch - Conrad (Neural)", LanguageCode = "de-DE" });
        _voiceOptions.Add(new TtsVoiceOption { VoiceId = "de-DE-KatjaNeural", DisplayName = "Deutsch - Katja (Neural)", LanguageCode = "de-DE" });

        _languageOptions.Clear();
        _languageOptions.Add(new LanguageOption { Code = "hu", DisplayName = "Magyar (HU)" });
        _languageOptions.Add(new LanguageOption { Code = "en", DisplayName = "English (EN)" });
        _languageOptions.Add(new LanguageOption { Code = "de", DisplayName = "Deutsch (DE)" });

        if (SettingsLanguageComboBox is not null)
        {
            SettingsLanguageComboBox.ItemsSource = _languageOptions;
            SettingsLanguageComboBox.SelectedIndex = 0;
        }

        _cardThemeOptions.Clear();
        _cardThemeOptions.Add(new CardThemeOption { Id = "transparent", Name = "Átlátszó" });
        _cardThemeOptions.Add(new CardThemeOption { Id = "glass", Name = "Üveg (Glass)" });
        _cardThemeOptions.Add(new CardThemeOption { Id = "neon", Name = "Neon" });
        _cardThemeOptions.Add(new CardThemeOption { Id = "dark", Name = "Sötét kártya" });
    }

    private void UpdateOverlayUrlText()
    {
        if (SettingsOverlayUrlTextBox is not null)
            SettingsOverlayUrlTextBox.Text = _engine.LocalOverlayUrl;
    }

    private static bool IsRawDebugMessage(string message)
    {
        return message.Contains("[Bridge stderr]", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("[debug:", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("\"method\":\"Webcast", StringComparison.OrdinalIgnoreCase);
    }

    private void WriteLogToDisk(string filePrefix, string timestampedLine)
    {
        try
        {
            string filePath = Path.Combine(_logsDir, $"{filePrefix}_{DateTime.Now:yyyy-MM-dd}.log");
            lock (_fileLogLock)
            {
                File.AppendAllText(filePath, timestampedLine + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    private void AppendLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        string trimmed = message.Trim();
        string timestamped = $"[{DateTime.Now:HH:mm:ss}] {trimmed}";
        bool isDebug = IsRawDebugMessage(trimmed);

        WriteLogToDisk(isDebug ? "bridge_debug" : "events", timestamped);

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => AppendLogOnUi(trimmed, timestamped, isDebug));
            return;
        }

        AppendLogOnUi(trimmed, timestamped, isDebug);
    }

    private static StyledLogEntry CreateStyledLogEntry(string rawMessage)
    {
        string time = $"[{DateTime.Now:HH:mm:ss}]";
        string tag = "Rendszer";
        string body = rawMessage;

        if (rawMessage.StartsWith('['))
        {
            int endIdx = rawMessage.IndexOf(']');
            if (endIdx > 1)
            {
                tag = rawMessage[1..endIdx].Trim();
                body = rawMessage[(endIdx + 1)..].Trim();
            }
        }

        WpfColor tagFg;
        WpfColor badgeBg;
        WpfColor msgFg = WpfColor.FromRgb(226, 232, 240);

        if (tag.Contains("Ajándék", StringComparison.OrdinalIgnoreCase) ||
            tag.Contains("Gift", StringComparison.OrdinalIgnoreCase) ||
            tag.Contains("Geschenk", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(251, 191, 36);
            badgeBg = WpfColor.FromArgb(45, 245, 158, 11);
            msgFg = WpfColor.FromRgb(254, 243, 199);
        }
        else if (tag.Contains("Chat", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(56, 189, 248);
            badgeBg = WpfColor.FromArgb(45, 56, 189, 248);
        }
        else if (tag.Contains("Követés", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("Follow", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(192, 132, 252);
            badgeBg = WpfColor.FromArgb(45, 168, 85, 247);
        }
        else if (tag.Contains("Lájk", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("Like", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(248, 113, 113);
            badgeBg = WpfColor.FromArgb(45, 239, 68, 68);
        }
        else if (tag.Contains("TTS", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(52, 211, 153);
            badgeBg = WpfColor.FromArgb(40, 16, 185, 129);
        }
        else if (tag.Contains("hiba", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("stderr", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(252, 165, 165);
            badgeBg = WpfColor.FromArgb(55, 220, 38, 38);
        }
        else
        {
            tagFg = WpfColor.FromRgb(148, 163, 184);
            badgeBg = WpfColor.FromArgb(40, 100, 116, 139);
        }

        return new StyledLogEntry
        {
            Timestamp = time,
            TagLabel = tag,
            Message = body,
            BadgeBackground = new SolidColorBrush(badgeBg),
            TagForeground = new SolidColorBrush(tagFg),
            MessageForeground = new SolidColorBrush(msgFg)
        };
    }

    private void AppendLogOnUi(string rawMessage, string timestamped, bool isDebug)
    {
        var entry = CreateStyledLogEntry(rawMessage);

        if (isDebug)
        {
            AddBoundedLog(_debugLogEntries, entry);
            return;
        }

        // A [TTS] ismétlések ne duplikálják a chatet a főképernyőn (a Logok fülön ott maradnak)
        if (!rawMessage.StartsWith("[TTS]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_liveFeedEntries, entry);
            LiveFeedScrollViewer?.ScrollToEnd();
        }

        if (rawMessage.Contains("[Stream", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Bridge]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Bridge hiba]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Overlay]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Kapcsolat]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Connection]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Verbindung]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_connectionLogEntries, entry);
        }
        else if (rawMessage.Contains("[Chat]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Ajándék]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Gift]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Geschenk]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Követés]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Follow]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Lájk", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Teszt Lájk", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Like", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[TTS]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_activityLogEntries, entry);
        }
        else
        {
            AddBoundedLog(_uiSettingsLogEntries, entry);
        }

        CategoryLogScrollViewer?.ScrollToEnd();
    }

    private static void AddBoundedLog(ObservableCollection<StyledLogEntry> target, StyledLogEntry item)
    {
        target.Add(item);
        while (target.Count > 350)
            target.RemoveAt(0);
    }

    private void RefreshCategoryLogBox()
    {
        if (CategoryLogItemsControl is null)
            return;

        CategoryLogItemsControl.ItemsSource = _activeLogCategory switch
        {
            "activity" => _activityLogEntries,
            "uisettings" => _uiSettingsLogEntries,
            "debug" => _debugLogEntries,
            _ => _connectionLogEntries
        };

        CategoryLogScrollViewer?.ScrollToEnd();
    }

    private void SelectLogCategory(string category)
    {
        _activeLogCategory = category;

        StyleNavPill(TabConnectionLogButton, category == "connection");
        StyleNavPill(TabActivityLogButton, category == "activity");
        StyleNavPill(TabUiSettingsLogButton, category == "uisettings");
        StyleNavPill(TabDebugLogButton, category == "debug");

        if (ActiveLogCategoryDescription is not null)
        {
            ActiveLogCategoryDescription.Text = category switch
            {
                "activity" => AppLocalization.Get("logs_desc_act"),
                "uisettings" => AppLocalization.Get("logs_desc_ui"),
                "debug" => AppLocalization.Get("logs_desc_raw"),
                _ => AppLocalization.Get("logs_desc_conn")
            };
        }

        RefreshCategoryLogBox();
    }

    private static void StyleNavPill(WpfButton? btn, bool active)
    {
        if (btn is null)
            return;
        btn.Background = active
            ? new SolidColorBrush(WpfColor.FromRgb(30, 64, 175))
            : new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
        btn.BorderBrush = active
            ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
            : new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
    }

    private void SelectLogTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender == TabActivityLogButton)
            SelectLogCategory("activity");
        else if (sender == TabUiSettingsLogButton)
            SelectLogCategory("uisettings");
        else if (sender == TabDebugLogButton)
            SelectLogCategory("debug");
        else
            SelectLogCategory("connection");
    }

    private void ClearCurrentLogCategory_Click(object sender, RoutedEventArgs e)
    {
        if (_activeLogCategory == "activity")
            _activityLogEntries.Clear();
        else if (_activeLogCategory == "uisettings")
            _uiSettingsLogEntries.Clear();
        else if (_activeLogCategory == "debug")
            _debugLogEntries.Clear();
        else
            _connectionLogEntries.Clear();

        RefreshCategoryLogBox();
    }

    private void UpdateLiveStatusIndicator(LiveState state, string detailMessage)
    {
        _currentLiveState = state;

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => UpdateLiveStatusIndicator(state, detailMessage));
            return;
        }

        string ch = (SettingsChannelTextBox?.Text ?? "").Trim().TrimStart('@');
        if (ActiveChannelLabel is not null)
        {
            ActiveChannelLabel.Text = string.IsNullOrWhiteSpace(ch) ? AppLocalization.Get("home_no_channel") : $"@{ch}";
            ActiveChannelLabel.Foreground = string.IsNullOrWhiteSpace(ch)
                ? new SolidColorBrush(WpfColor.FromRgb(148, 163, 184))
                : new SolidColorBrush(WpfColor.FromRgb(248, 250, 252));
        }

        switch (state)
        {
            case LiveState.Live:
                LiveDot.Fill = new SolidColorBrush(WpfColor.FromRgb(22, 163, 74));
                LiveStatusText.Text = AppLocalization.Get("status_live");
                LiveStatusText.Foreground = new SolidColorBrush(WpfColor.FromRgb(74, 222, 128));
                SetCanvasLiveMode(true);
                break;

            case LiveState.Waiting:
                LiveDot.Fill = new SolidColorBrush(WpfColor.FromRgb(251, 191, 36));
                LiveStatusText.Text = AppLocalization.Get("status_waiting");
                LiveStatusText.Foreground = new SolidColorBrush(WpfColor.FromRgb(251, 191, 36));
                SetCanvasLiveMode(false);
                break;

            default:
                LiveDot.Fill = new SolidColorBrush(WpfColor.FromRgb(100, 116, 139));
                LiveStatusText.Text = "Offline";
                LiveStatusText.Foreground = new SolidColorBrush(WpfColor.FromRgb(148, 163, 184));
                SetCanvasLiveMode(false);
                break;
        }

        UpdateConnectionActionButtons(state);
    }
    private static void SetConnectionActionButtonVisual(WpfButton? btn, bool active, WpfColor bg, WpfColor border, WpfColor fg)
    {
        if (btn is null)
            return;

        if (active)
        {
            btn.Background = new SolidColorBrush(bg);
            btn.BorderBrush = new SolidColorBrush(border);
            btn.Foreground = new SolidColorBrush(fg);
        }
        else
        {
            btn.Background = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
            btn.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
            btn.Foreground = new SolidColorBrush(WpfColor.FromRgb(100, 116, 139));
        }
    }

    private void UpdateConnectionActionButtons(LiveState state)
    {
        bool isConnectedOrConnecting = state != LiveState.Offline || _bridgeCts is not null;

        SetConnectionActionButtonVisual(
            ConnectButton,
            !isConnectedOrConnecting,
            WpfColor.FromRgb(22, 101, 52),
            WpfColor.FromRgb(34, 134, 75),
            WpfColor.FromRgb(240, 253, 244));

        SetConnectionActionButtonVisual(
            ReconnectButton,
            isConnectedOrConnecting,
            WpfColor.FromRgb(30, 64, 175),
            WpfColor.FromRgb(37, 99, 235),
            WpfColor.FromRgb(239, 246, 255));

        SetConnectionActionButtonVisual(
            StopButton,
            isConnectedOrConnecting,
            WpfColor.FromRgb(153, 27, 27),
            WpfColor.FromRgb(185, 28, 28),
            WpfColor.FromRgb(254, 242, 242));
    }
    private async Task StartBridgeConnectionAsync()
    {
        string channel = (SettingsChannelTextBox?.Text ?? "").Trim().TrimStart('@');
        if (string.IsNullOrWhiteSpace(channel))
        {
            AppendLog(AppLocalization.Get("log_stream_no_channel"));
            SetActiveMainPanel("settings");
            return;
        }

        SaveSettings();

        try
        {
            _bridgeCts?.Cancel();
            _bridgeCts?.Dispose();
        }
        catch
        {
        }

        var myCts = new CancellationTokenSource();
        _bridgeCts = myCts;
        var ct = myCts.Token;

        UpdateLiveStatusIndicator(LiveState.Waiting, $"@{channel}");
        AppendLog(AppLocalization.Format("log_stream_watching", channel));

        try
        {
            await _engine.RunBridgeAsync(channel, (stateStr, msg) =>
            {
                LiveState mapped = stateStr.ToLowerInvariant() switch
                {
                    "online" or "live" => LiveState.Live,
                    "waiting" or "reconnecting" => LiveState.Waiting,
                    _ => LiveState.Offline
                };
                UpdateLiveStatusIndicator(mapped, msg);
            }, ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppendLog(AppLocalization.Format("log_stream_error", ex.Message));
        }
        finally
        {
            if (ReferenceEquals(_bridgeCts, myCts))
            {
                _bridgeCts = null;
                myCts.Dispose();
                if (!_isClosing)
                    UpdateLiveStatusIndicator(LiveState.Offline, "");
            }
        }
    }
    private void StopBridgeConnection()
    {
        try
        {
            _bridgeCts?.Cancel();
            _bridgeCts?.Dispose();
            _bridgeCts = null;
        }
        catch
        {
        }

        UpdateLiveStatusIndicator(LiveState.Offline, "");
        AppendLog(AppLocalization.Get("log_stream_stopped"));
    }
    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentLiveState != LiveState.Offline || _bridgeCts is not null)
        {
            AppendLog(AppLocalization.Get("log_conn_already_active"));
            return;
        }

        ResetCanvasTestState();
        await StartBridgeConnectionAsync();
    }

    private async void ReconnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentLiveState == LiveState.Offline && _bridgeCts is null)
        {
            AppendLog(AppLocalization.Get("log_conn_nothing_to_reconnect"));
            return;
        }

        StopBridgeConnection();
        await Task.Delay(250);
        await StartBridgeConnectionAsync();
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentLiveState == LiveState.Offline && _bridgeCts is null)
        {
            AppendLog(AppLocalization.Get("log_conn_nothing_to_disconnect"));
            return;
        }

        StopBridgeConnection();
    }

    private void SetActiveMainPanel(string panel)
    {
        HomePanel.Visibility = panel == "home" ? Visibility.Visible : Visibility.Collapsed;
        OverlaysViewControl.Visibility = panel == "overlays" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = panel == "settings" ? Visibility.Visible : Visibility.Collapsed;
        LogsMenuPanel.Visibility = panel == "logs" ? Visibility.Visible : Visibility.Collapsed;
        DesignerPanel.Visibility = panel == "designer" ? Visibility.Visible : Visibility.Collapsed;

        HighlightSidebarButton(NavHomeButton, panel == "home");
        HighlightSidebarButton(OverlaysMenuButton, panel == "overlays");
        HighlightSidebarButton(DesignerButton, panel == "designer");
        HighlightSidebarButton(SettingsButton, panel == "settings");
        HighlightSidebarButton(LogsMenuButton, panel == "logs");

        if (panel == "designer")
        {
            UpdateCanvasZoom();
            RefreshSourcesList();
        }
    }

    private static void HighlightSidebarButton(WpfButton? btn, bool active)
    {
        if (btn is null)
            return;
        btn.Background = active
            ? new SolidColorBrush(WpfColor.FromRgb(17, 28, 51))
            : WpfBrushes.Transparent;
        btn.BorderBrush = active
            ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
            : WpfBrushes.Transparent;
        btn.Foreground = active
            ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
            : new SolidColorBrush(WpfColor.FromRgb(226, 232, 240));
    }

    private void NavHomeButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("home");
    private void OverlaysMenuButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("overlays");
    private void DesignerButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("designer");
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("settings");
    private void LogsMenuButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("logs");

    private void ApplyUiLanguage(string lang)
    {
        AppLocalization.SetLanguage(lang);

        if (NavHomeLabel is not null) NavHomeLabel.Text = AppLocalization.Get("nav_home");
        if (NavOverlaysLabel is not null) NavOverlaysLabel.Text = AppLocalization.Get("nav_overlays");
        if (NavCanvasLabel is not null) NavCanvasLabel.Text = AppLocalization.Get("nav_canvas");
        if (NavSettingsLabel is not null) NavSettingsLabel.Text = AppLocalization.Get("nav_settings");
        if (NavLogsLabel is not null) NavLogsLabel.Text = AppLocalization.Get("nav_logs");
        if (NavExitLabel is not null) NavExitLabel.Text = AppLocalization.Get("nav_exit");

        if (ActiveChannelTitleLabel is not null) ActiveChannelTitleLabel.Text = AppLocalization.Get("home_active_channel");
        if (ConnectButton is not null) ConnectButton.Content = AppLocalization.Get("home_connect");
        if (ReconnectButton is not null) ReconnectButton.Content = AppLocalization.Get("home_reconnect");
        if (StopButton is not null) StopButton.Content = AppLocalization.Get("home_disconnect");
        if (HomeLiveEventsTitleLabel is not null) HomeLiveEventsTitleLabel.Text = AppLocalization.Get("home_live_events");

        if (StudioViewHeaderLabel is not null) StudioViewHeaderLabel.Text = AppLocalization.Get("canvas_studio_view");
        if (SourcesListHeaderLabel is not null) SourcesListHeaderLabel.Text = AppLocalization.Get("canvas_sources");
        if (AddSourceMenuBtn is not null) AddSourceMenuBtn.Content = AppLocalization.Get("canvas_add_source");
        if (ResetDesignerBtn is not null) ResetDesignerBtn.Content = AppLocalization.Get("canvas_reset");
        if (SaveDesignerBtn is not null) SaveDesignerBtn.Content = AppLocalization.Get("canvas_save");

        if (AddSourceCoinsMenuItem is not null) AddSourceCoinsMenuItem.Header = AppLocalization.Get("mod_coins_title");
        if (AddSourceLikesMenuItem is not null) AddSourceLikesMenuItem.Header = AppLocalization.Get("mod_likes_title");
        if (AddSourceAlertMenuItem is not null) AddSourceAlertMenuItem.Header = AppLocalization.Get("mod_alert_title");
        if (AddSourceFrameMenuItem is not null) AddSourceFrameMenuItem.Header = AppLocalization.Get("canvas_menu_upload_frame");

        if (InspectorRotLeftBtn is not null) InspectorRotLeftBtn.ToolTip = AppLocalization.Get("inspector_rot_left_tip");
        if (InspectorRotResetBtn is not null) InspectorRotResetBtn.ToolTip = AppLocalization.Get("inspector_rot_reset_tip");
        if (InspectorRotRightBtn is not null) InspectorRotRightBtn.ToolTip = AppLocalization.Get("inspector_rot_right_tip");
        if (InspectorLockBtn is not null) InspectorLockBtn.ToolTip = AppLocalization.Get("inspector_lock_tip");
        if (InspectorHideBtn is not null) InspectorHideBtn.ToolTip = AppLocalization.Get("inspector_hide_tip");
        if (InspectorSettingsBtn is not null) InspectorSettingsBtn.Content = AppLocalization.Get("inspector_settings_btn");

        if (CanvasTestLabelText is not null) CanvasTestLabelText.Text = AppLocalization.Get("canvas_test_label");
        if (CanvasTestGiftBtn is not null) CanvasTestGiftBtn.Content = AppLocalization.Get("canvas_test_gift");
        if (CanvasTestFollowBtn is not null) CanvasTestFollowBtn.Content = AppLocalization.Get("canvas_test_follow");
        if (CanvasTestLikeBtn is not null) CanvasTestLikeBtn.Content = AppLocalization.Get("canvas_test_like");
        if (CanvasResetTestBtn is not null) CanvasResetTestBtn.ToolTip = AppLocalization.Get("canvas_test_reset_tip");

        if (SettingsTitleText is not null) SettingsTitleText.Text = AppLocalization.Get("settings_title");
        if (TikTokAuthTitleText is not null)
            TikTokAuthTitleText.Text = AppLocalization.Get("tiktok_auth_title");

        UpdateTikTokAuthUi(!string.IsNullOrWhiteSpace(_engine.TikTokSessionId));
        if (SettingsChannelLabel is not null) SettingsChannelLabel.Text = AppLocalization.Get("settings_channel");
        if (SettingsApiKeyLabel is not null)
            SettingsApiKeyLabel.Text = AppLocalization.Get("settings_api_key");
        if (SettingsLanguageLabel is not null) SettingsLanguageLabel.Text = AppLocalization.Get("settings_lang");
        if (SettingsOverlayUrlLabel is not null) SettingsOverlayUrlLabel.Text = AppLocalization.Get("settings_url");
        if (CopyOverlayUrlButton is not null) CopyOverlayUrlButton.Content = AppLocalization.Get("settings_copy_url");
        if (SettingsAutoConnectCheckBox is not null) SettingsAutoConnectCheckBox.Content = AppLocalization.Get("settings_autoconnect");
        if (SettingsStartWithWindowsCheckBox is not null) SettingsStartWithWindowsCheckBox.Content = AppLocalization.Get("settings_autostart");
        if (SettingsStartMinimizedCheckBox is not null) SettingsStartMinimizedCheckBox.Content = AppLocalization.Get("settings_start_minimized");
        if (SaveSettingsButton is not null) SaveSettingsButton.Content = AppLocalization.Get("settings_save");
        if (ResetDefaultsButton is not null) ResetDefaultsButton.Content = AppLocalization.Get("settings_defaults");
        if (SettingsVersionText is not null) SettingsVersionText.Text = AppLocalization.Format("settings_version_label", UpdateCheckerDialog.CurrentVersionString);
        if (CheckUpdatesButton is not null) CheckUpdatesButton.Content = AppLocalization.Get("settings_check_updates");

        if (ResetModalTitleText is not null) ResetModalTitleText.Text = AppLocalization.Get("reset_modal_title");
        if (ResetModalBodyText is not null) ResetModalBodyText.Text = AppLocalization.Get("reset_modal_body");
        if (ResetModalCancelBtn is not null) ResetModalCancelBtn.Content = AppLocalization.Get("btn_cancel");
        if (ResetModalConfirmBtn is not null) ResetModalConfirmBtn.Content = AppLocalization.Get("reset_modal_confirm");

        if (WinMinimizeBtn is not null) WinMinimizeBtn.ToolTip = AppLocalization.Get("win_min_tip");
        if (WinMaximizeBtn is not null) WinMaximizeBtn.ToolTip = AppLocalization.Get("win_max_tip");
        if (WinCloseTrayBtn is not null) WinCloseTrayBtn.ToolTip = AppLocalization.Get("win_hide_tray_tip");
        if (TabDebugLogButton is not null) TabDebugLogButton.Content = AppLocalization.Get("logs_tab_raw");
        if (TabConnectionLogButton is not null) TabConnectionLogButton.Content = AppLocalization.Get("logs_tab_conn");
        if (TabActivityLogButton is not null) TabActivityLogButton.Content = AppLocalization.Get("logs_tab_act");
        if (TabUiSettingsLogButton is not null) TabUiSettingsLogButton.Content = AppLocalization.Get("logs_tab_ui");
        if (ClearLogButton is not null) ClearLogButton.Content = AppLocalization.Get("logs_clear");

        OverlaysViewControl.ApplyLanguage();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);

        UpdateLiveStatusIndicator(_currentLiveState, "");
        SelectLogCategory(_activeLogCategory);
        RefreshSourcesList();
    }

    private void ShowSettingsFeedback(string text)
    {
        if (SettingsFeedbackText is null)
            return;

        SettingsFeedbackText.Text = text;
        SettingsFeedbackText.Visibility = Visibility.Visible;

        _settingsFeedbackTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _settingsFeedbackTimer.Stop();
        _settingsFeedbackTimer.Tick -= SettingsFeedbackTimer_Tick;
        _settingsFeedbackTimer.Tick += SettingsFeedbackTimer_Tick;
        _settingsFeedbackTimer.Start();
    }

    private void SettingsFeedbackTimer_Tick(object? sender, EventArgs e)
    {
        _settingsFeedbackTimer?.Stop();
        if (SettingsFeedbackText is not null)
            SettingsFeedbackText.Visibility = Visibility.Collapsed;
    }

    private void CopyOverlayUrl_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            WpfClipboard.SetText(_engine.LocalOverlayUrl);
            ShowSettingsFeedback(AppLocalization.Format("settings_url_copied", _engine.LocalOverlayUrl));
            AppendLog(AppLocalization.Format("log_overlay_url_copied", _engine.LocalOverlayUrl));
        }
        catch
        {
        }
    }

    private void SettingsField_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        UpdateLiveStatusIndicator(_currentLiveState, "");
        SaveSettings();
    }
    private void UpdateTikTokAuthUi(bool isLoggedIn)
    {
        if (TikTokAuthStatusText is not null)
        {
            TikTokAuthStatusText.Text = AppLocalization.Get(
                isLoggedIn ? "tiktok_auth_logged_in" : "tiktok_auth_logged_out");
            TikTokAuthStatusText.Foreground = isLoggedIn
                ? new SolidColorBrush(WpfColor.FromRgb(74, 222, 128))
                : new SolidColorBrush(WpfColor.FromRgb(148, 163, 184));
        }

        if (TikTokLoginButton is not null)
            TikTokLoginButton.Content = AppLocalization.Get(
                isLoggedIn ? "tiktok_switch_btn" : "tiktok_login_btn");

        if (TikTokLogoutButton is not null)
        {
            TikTokLogoutButton.Content = AppLocalization.Get("tiktok_logout_btn");
            TikTokLogoutButton.Visibility = isLoggedIn ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void TikTokLoginButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new TikTokLoginDialog(_appDataDir) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _engine.TikTokSessionId = dlg.SessionId;
            _engine.TikTokTargetIdc = dlg.TargetIdc;

            if (!string.IsNullOrWhiteSpace(dlg.Username) && SettingsChannelTextBox is not null)
                SettingsChannelTextBox.Text = dlg.Username;

            UpdateTikTokAuthUi(true);
            SaveSettings();
            ShowSettingsFeedback("TikTok fiók sikeresen mentve!");
            AppendLog("[Beállítások] TikTok bejelentkezés sikeres.");
        }
    }

    private void TikTokLogoutButton_Click(object sender, RoutedEventArgs e)
    {
        _engine.TikTokSessionId = "";
        _engine.TikTokTargetIdc = "";
        SaveSettings();

        // WebView2 TikTok profil / sütik törlése, hogy tiszta lappal induljon a következő belépés
        try
        {
            var webViewDataDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "StreamOverlayController",
                "WebView2_TikTokLogin");

            if (System.IO.Directory.Exists(webViewDataDir))
                System.IO.Directory.Delete(webViewDataDir, recursive: true);
        }
        catch
        {
            // Ha épp zárolva van egy fájl, nem omlasztjuk össze az appot
        }

        UpdateTikTokAuthUi(false);
    }
    private static bool IsAnyDefaultLocalization(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        string trimmed = value.Trim();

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

    private void SyncOverlayDefaultTextsToLanguage()
    {
        string coinsHeader = AppLocalization.Get("default_header_coins");
        string likesHeader = AppLocalization.Get("default_header_likes");

        foreach (var dict in new[] { _activeBoxes, _landscapeBoxes, _portraitBoxes })
        {
            if (dict.TryGetValue("coins", out var cBox) && IsAnyDefaultLocalization(cBox.HeaderText, "default_header_coins"))
                cBox.HeaderText = coinsHeader;

            if (dict.TryGetValue("likes", out var lBox) && IsAnyDefaultLocalization(lBox.HeaderText, "default_header_likes"))
                lBox.HeaderText = likesHeader;
        }

        if (IsAnyDefaultLocalization(_giftAlertTemplate, "default_tpl_gift"))
            _giftAlertTemplate = AppLocalization.Get("default_tpl_gift");

        if (IsAnyDefaultLocalization(_followAlertTemplate, "default_tpl_follow"))
            _followAlertTemplate = AppLocalization.Get("default_tpl_follow");

        if (IsAnyDefaultLocalization(_likeAlertTemplate, "default_tpl_like"))
            _likeAlertTemplate = AppLocalization.Get("default_tpl_like");

        OverlaysViewControl.GiftAlertTemplate = _giftAlertTemplate;
        OverlaysViewControl.FollowAlertTemplate = _followAlertTemplate;
        OverlaysViewControl.LikeAlertTemplate = _likeAlertTemplate;
    }

    private void SettingsLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        string lang = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu";
        ApplyUiLanguage(lang);
        LoadGiftCatalog();
        SyncOverlayDefaultTextsToLanguage();

        ApplyAllBoxLayoutsToCanvas();
        RefreshCanvasTestDisplay();
        RefreshSourcesList();
        NotifyLayoutChanged();;

        SaveSettings();
        SaveLayout();
    }

    private void SettingsApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        _engine.ApiKey = SettingsApiKeyBox.Password;
        SaveSettings();
    }
    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        UpdateLiveStatusIndicator(_currentLiveState, "");
        ShowSettingsFeedback(AppLocalization.Get("settings_saved_feedback"));
        AppendLog(AppLocalization.Get("log_settings_saved"));
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmResetOverlay is not null)
            ConfirmResetOverlay.Visibility = Visibility.Visible;
    }
    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (CheckUpdatesButton is not null)
            CheckUpdatesButton.IsEnabled = false;

        ShowSettingsFeedback(AppLocalization.Get("settings_checking_updates"));

        try
        {
            bool? hasUpdate = await UpdateCheckerDialog.CheckManuallyAsync(this, AppendLog, ExitApplicationCompletely);
            if (hasUpdate == false)
            {
                ShowSettingsFeedback(AppLocalization.Format("settings_up_to_date", UpdateCheckerDialog.CurrentVersionString));
            }
            else if (hasUpdate is null)
            {
                ShowSettingsFeedback(AppLocalization.Get("settings_update_check_failed"));
            }
        }
        finally
        {
            if (CheckUpdatesButton is not null)
                CheckUpdatesButton.IsEnabled = true;
        }
    }
    private void CancelAppReset_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmResetOverlay is not null)
            ConfirmResetOverlay.Visibility = Visibility.Collapsed;
    }

    private void ConfirmAppReset_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmResetOverlay is not null)
            ConfirmResetOverlay.Visibility = Visibility.Collapsed;

        StopBridgeConnection();

        _isInitializingUi = true;
        try
        {
            if (SettingsChannelTextBox is not null) SettingsChannelTextBox.Text = "";
            if (SettingsAutoConnectCheckBox is not null) SettingsAutoConnectCheckBox.IsChecked = false;
            if (SettingsStartWithWindowsCheckBox is not null) SettingsStartWithWindowsCheckBox.IsChecked = false;
            if (SettingsStartMinimizedCheckBox is not null) SettingsStartMinimizedCheckBox.IsChecked = false;
            OverlaysViewControl.ApplySettingsValues("hu-HU-TamasNeural", 85, "", 1.0, 0, "", false, 90);
        }
        finally
        {
            _isInitializingUi = false;
        }

        foreach (var box in _activeBoxes.Values)
            box.Visible = false;
        foreach (var box in _landscapeBoxes.Values)
            box.Visible = false;
        foreach (var box in _portraitBoxes.Values)
            box.Visible = false;

        ApplyAllBoxLayoutsToCanvas();
        RefreshSourcesList();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
        UpdateFloatingInspectorBar();

        ApplyTtsSettingsFromUi();
        SaveSettings();
        NotifyLayoutChanged();;
        SaveLayout();

        UpdateLiveStatusIndicator(_currentLiveState, "");
        ShowSettingsFeedback(AppLocalization.Get("settings_reset_feedback"));
        AppendLog(AppLocalization.Get("log_settings_reset"));
    }

    private void ApplyTtsSettingsFromUi()
    {
        bool ttsEnabled = OverlaysViewControl.IsTtsEnabled;
        string voice = OverlaysViewControl.SelectedTtsVoiceId;
        double volume = OverlaysViewControl.TtsVolumePercent / 100.0;
        double rate = OverlaysViewControl.TtsRate;
        int pitchHz = OverlaysViewControl.TtsPitchHz;

        _engine.UpdateTtsSettings(ttsEnabled, voice, volume, rate, pitchHz);
    }

    private void LoadGiftCatalog()
    {
        _giftCatalog.Clear();
        string lang = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code
                      ?? AppLocalization.CurrentLanguage;
        bool useHungarian = string.Equals(lang, "hu", StringComparison.OrdinalIgnoreCase);

        foreach (var entry in AssetCatalog.BuildUiCatalog(useHungarian))
            _giftCatalog.Add(entry);
    }
}