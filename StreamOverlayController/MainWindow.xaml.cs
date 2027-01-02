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
    private readonly TikTokStudioWatcher _studioWatcher;
    private StudioAlertWindow? _studioAlertWindow;
    private DispatcherTimer? _studioAlertTestTimer;
    private int _studioAlertTestRemaining;
    private string _studioAlertOutputDevice = "";
    private bool _debugMode;
    private bool _suppressStudioOutputSelection;
    private DateTime _lastVerificationAlertUtc = DateTime.MinValue;
    private readonly object _verificationAlertLock = new();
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

    private string _selectedBoxKey = "";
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

        _appDataDir = UiHelpers.GetAppDataDir();
        _logsDir = Path.Combine(_appDataDir, "logs");
        Directory.CreateDirectory(_logsDir);

        _settingsPath = Path.Combine(_appDataDir, SettingsFileName);
        _layoutPath = Path.Combine(_appDataDir, LayoutFileName);

        InitializeSystemTrayIcon();

        _engine = new LiveEngine(AppendLog);
        _engine.BridgeSystemEventReceived += (eventName, dataJson) =>
        {
            WriteLogToDisk("bridge_events", $"[{DateTime.Now:HH:mm:ss}] [{eventName}] {dataJson}");
            if (_debugMode)
            {
                string preview = dataJson.Length > 180 ? dataJson[..180] + "..." : dataJson;
                AppendDebugOnlyUiLog($"[Debug:Sys] {eventName}: {preview}");
            }
        };
        _engine.TtsMessageFiltered += line =>
        {
            WriteLogToDisk("tts_filter", $"[{DateTime.Now:HH:mm:ss}] {line}");
            if (_debugMode)
                AppendDebugOnlyUiLog($"[Debug:TTS] {line}");
        };
        _engine.AccessControlAlertDetected += HandleVerificationDetected;

        _studioWatcher = new TikTokStudioWatcher(
            onRawMatch: (cat, line) =>
            {
                WriteLogToDisk("studio_watcher", $"[{DateTime.Now:HH:mm:ss}] [{cat}] {line}");
                if (_debugMode)
                    AppendDebugOnlyUiLog($"[Debug:Studio] [{cat}] {line}");
            });
        _studioWatcher.VerificationDetected += HandleVerificationDetected;
        _studioWatcher.RoomSuspendedDetected += line =>
            AppendLog(AppLocalization.Format("studio_alert_log_suspended", line));
        _studioWatcher.Start();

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
            _cardThemeOptions,
            _giftCatalog);
        WireOverlaysViewEvents();
        TtsViewControl.Initialize(_engine, _voiceOptions);
        TtsViewControl.TtsSettingsChanged += () =>
        {
            ApplyTtsSettingsFromUi();
            SaveSettings();
        };
        GameControlViewControl.Initialize(_engine.GameActions, theme => _engine.GetGameGuideUrl(theme));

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
        NotifyLayoutChanged();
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
            NotifyLayoutChanged();
            SaveLayout();
        };

        OverlaysViewControl.ModuleVisibilityToggled += key =>
        {
            if (!_activeBoxes.TryGetValue(key, out var box))
                return;

            box.Visible = !box.Visible;
            if (box.Visible)
                box.Hidden = false;
            ApplyBoxLayoutToCanvas(key);
            RefreshSourcesList();
            OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
            UpdateFloatingInspectorBar();
            SaveCurrentActiveIntoCurrentProfile();
            NotifyLayoutChanged();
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
            NotifyLayoutChanged();
            SaveLayout();
        };

        OverlaysViewControl.CustomAlertSoundChanged += soundUrl =>
        {
            _customAlertSoundUrl = soundUrl;
            NotifyLayoutChanged();
            SaveLayout();
        };

        OverlaysViewControl.CustomFollowSoundChanged += soundUrl =>
        {
            _customFollowSoundUrl = soundUrl;
            NotifyLayoutChanged();
            SaveLayout();
        };

        OverlaysViewControl.CustomLikeSoundChanged += soundUrl =>
        {
            _customLikeSoundUrl = soundUrl;
            NotifyLayoutChanged();
            SaveLayout();
        };

        OverlaysViewControl.AlertVolumeChanged += vol =>
        {
            _alertVolume = Math.Clamp(vol, 0.0, 1.0);
            NotifyLayoutChanged();
            SaveSettings();
            SaveLayout();
        };

        OverlaysViewControl.LogRequested += AppendLog;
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
        _engine.GameActions.InitializeHooksOnUiThread();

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
                NotifyLayoutChanged();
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
            _studioWatcher.Dispose();
        }
        catch
        {
        }

        try
        {
            _studioAlertTestTimer?.Stop();
            _studioAlertTestTimer = null;
        }
        catch
        {
        }

        try
        {
            _studioAlertWindow?.Close();
            _studioAlertWindow = null;
        }
        catch
        {
        }

        try
        {
            _engine.Dispose();
        }
        catch
        {
        }

        base.OnClosing(e);
    }

    private void HandleVerificationDetected(string sourceLabel, string rawLine)
    {
        DateTime now = DateTime.UtcNow;
        lock (_verificationAlertLock)
        {
            if ((now - _lastVerificationAlertUtc).TotalSeconds < 60)
                return;
            _lastVerificationAlertUtc = now;
        }

        WriteLogToDisk("studio_watcher", $"[{DateTime.Now:HH:mm:ss}] [ALERT] {sourceLabel} | {rawLine}");
        AppendLog(AppLocalization.Format("studio_alert_log_detected", sourceLabel));

        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosing)
                return;

            _studioAlertWindow ??= new StudioAlertWindow();
            _studioAlertWindow.ShowAlert(sourceLabel, _studioAlertOutputDevice);
        });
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

        PopulateStudioAlertOutputDevices();
    }

    private void PopulateStudioAlertOutputDevices()
    {
        if (StudioAlertOutputComboBox is null)
            return;

        _suppressStudioOutputSelection = true;
        try
        {
            string selected = _studioAlertOutputDevice ?? "";
            StudioAlertOutputComboBox.Items.Clear();

            var defaultItem = new ComboBoxItem
            {
                Content = AppLocalization.Get("settings_studio_alert_output_default"),
                Tag = ""
            };
            StudioAlertOutputComboBox.Items.Add(defaultItem);

            ComboBoxItem? match = defaultItem;
            foreach (string dev in StudioAlertWindow.GetAvailableOutputDevices())
            {
                var item = new ComboBoxItem
                {
                    Content = dev,
                    Tag = dev
                };
                StudioAlertOutputComboBox.Items.Add(item);
                if (!string.IsNullOrEmpty(selected) &&
                    dev.Equals(selected, StringComparison.OrdinalIgnoreCase))
                {
                    match = item;
                }
            }

            StudioAlertOutputComboBox.SelectedItem = match;
        }
        finally
        {
            _suppressStudioOutputSelection = false;
        }
    }

    private void StudioAlertOutputComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressStudioOutputSelection)
            return;

        _studioAlertOutputDevice = (StudioAlertOutputComboBox?.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        SaveSettings();
    }

    private void UpdateOverlayUrlText()
    {
        if (SettingsOverlayUrlTextBox is not null)
            SettingsOverlayUrlTextBox.Text = _engine.LocalOverlayUrl;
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
        TtsViewControl.Visibility = panel == "tts" ? Visibility.Visible : Visibility.Collapsed;
        GameControlViewControl.Visibility = panel == "game" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = panel == "settings" ? Visibility.Visible : Visibility.Collapsed;
        LogsMenuPanel.Visibility = panel == "logs" ? Visibility.Visible : Visibility.Collapsed;
        DesignerPanel.Visibility = panel == "designer" ? Visibility.Visible : Visibility.Collapsed;

        HighlightSidebarButton(NavHomeButton, panel == "home");
        HighlightSidebarButton(OverlaysMenuButton, panel == "overlays");
        HighlightSidebarButton(DesignerButton, panel == "designer");
        HighlightSidebarButton(TtsMenuButton, panel == "tts");
        HighlightSidebarButton(GameControlMenuButton, panel == "game");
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
    private void TtsMenuButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("tts");
    private void GameControlMenuButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("game");
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("settings");
    private void LogsMenuButton_Click(object sender, RoutedEventArgs e) => SetActiveMainPanel("logs");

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

    private void SettingsDebugModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        _debugMode = SettingsDebugModeCheckBox?.IsChecked == true;
        ApplyDebugModeUi();
        SaveSettings();
        AppendLog(AppLocalization.Format(
            "log_debug_mode_toggled",
            AppLocalization.Get(_debugMode ? "settings_debug_on" : "settings_debug_off")));
    }

    private void OpenLogsFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_logsDir);
            string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            var psi = new ProcessStartInfo(explorerPath) { UseShellExecute = false };
            psi.ArgumentList.Add(_logsDir);
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            AppendLog($"[Beállítások] Log mappa megnyitási hiba: {ex.Message}");
        }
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
            OverlaysViewControl.ApplySettingsValues(85, "", "");
            TtsViewControl.ApplySettingsValues("hu-HU-TamasNeural", 1.0, 0, false, 90);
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
        NotifyLayoutChanged();
        SaveLayout();

        UpdateLiveStatusIndicator(_currentLiveState, "");
        ShowSettingsFeedback(AppLocalization.Get("settings_reset_feedback"));
        AppendLog(AppLocalization.Get("log_settings_reset"));
    }

    private void TestStudioAlert_Click(object sender, RoutedEventArgs e)
    {
        if (_studioAlertTestTimer is { IsEnabled: true })
        {
            _studioAlertTestTimer.Stop();
            _studioAlertTestRemaining = 0;
            if (TestStudioAlertBtnText is not null)
                TestStudioAlertBtnText.Text = AppLocalization.Get("settings_studio_alert_test_btn");
            return;
        }

        _studioAlertTestRemaining = 7;
        if (TestStudioAlertBtnText is not null)
            TestStudioAlertBtnText.Text = AppLocalization.Format("settings_studio_alert_test_countdown_fmt", _studioAlertTestRemaining);

        _studioAlertTestTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _studioAlertTestTimer.Tick -= StudioAlertTestTimer_Tick;
        _studioAlertTestTimer.Tick += StudioAlertTestTimer_Tick;
        _studioAlertTestTimer.Start();
    }

    private void StudioAlertTestTimer_Tick(object? sender, EventArgs e)
    {
        _studioAlertTestRemaining--;
        if (_studioAlertTestRemaining <= 0)
        {
            _studioAlertTestTimer?.Stop();
            if (TestStudioAlertBtnText is not null)
                TestStudioAlertBtnText.Text = AppLocalization.Get("settings_studio_alert_test_btn");

            _studioAlertWindow ??= new StudioAlertWindow();
            _studioAlertWindow.ShowAlert(AppLocalization.Get("studio_alert_test_source"), _studioAlertOutputDevice);
            return;
        }

        if (TestStudioAlertBtnText is not null)
            TestStudioAlertBtnText.Text = AppLocalization.Format("settings_studio_alert_test_countdown_fmt", _studioAlertTestRemaining);
    }

    private void ApplyTtsSettingsFromUi()
    {
        bool ttsEnabled = TtsViewControl.IsTtsEnabled;
        string voice = TtsViewControl.SelectedTtsVoiceId;
        double volume = TtsViewControl.TtsVolumePercent / 100.0;
        double rate = TtsViewControl.TtsRate;
        int pitchHz = TtsViewControl.TtsPitchHz;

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
