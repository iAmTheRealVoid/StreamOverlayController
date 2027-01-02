namespace StreamOverlayController.UI;

public partial class TtsView : WpfUserControl
{
    private sealed class TtsFeedEntry
    {
        public string TimeText { get; init; } = "";
        public string BadgeText { get; init; } = "";
        public WpfBrush BadgeBackground { get; init; } = WpfBrushes.Transparent;
        public WpfBrush BadgeForeground { get; init; } = WpfBrushes.White;
        public string User { get; init; } = "";
        public string UserKey { get; init; } = "";
        public string Message { get; init; } = "";
        public bool WasFiltered { get; init; }
        public string MuteTooltip => AppLocalization.Get("tts_feed_mute_tip");
    }

    private static readonly SolidColorBrush StatusActiveBg = UiHelpers.CreateFrozenBrush(6, 78, 59);
    private static readonly SolidColorBrush StatusActiveBorder = UiHelpers.CreateFrozenBrush(16, 185, 129);
    private static readonly SolidColorBrush StatusActiveFg = UiHelpers.CreateFrozenBrush(167, 243, 208);
    private static readonly SolidColorBrush StatusOffBg = UiHelpers.CreateFrozenBrush(30, 41, 59);
    private static readonly SolidColorBrush StatusOffBorder = UiHelpers.CreateFrozenBrush(51, 65, 85);
    private static readonly SolidColorBrush StatusOffFg = UiHelpers.CreateFrozenBrush(148, 163, 184);

    private static readonly SolidColorBrush SpokenBadgeBg = UiHelpers.CreateFrozenBrush(6, 78, 59, 180);
    private static readonly SolidColorBrush SpokenBadgeFg = UiHelpers.CreateFrozenBrush(110, 231, 183);
    private static readonly SolidColorBrush FilteredBadgeBg = UiHelpers.CreateFrozenBrush(127, 29, 29, 185);
    private static readonly SolidColorBrush FilteredBadgeFg = UiHelpers.CreateFrozenBrush(252, 165, 165);

    private static readonly SolidColorBrush FilterActiveBg = UiHelpers.CreateFrozenBrush(30, 64, 175);
    private static readonly SolidColorBrush FilterActiveBorder = UiHelpers.CreateFrozenBrush(56, 189, 248);

    private LiveEngine? _engine;
    private ObservableCollection<TtsVoiceOption> _voiceOptions = [];
    private readonly List<TtsFeedEntry> _allItems = [];
    private readonly ObservableCollection<TtsFeedEntry> _visibleItems = [];
    private string _activeFilter = "all";
    private bool _isLoadingUi;
    private bool _initialized;
    private DispatcherTimer? _feedbackTimer;

    public event Action? TtsSettingsChanged;

    public string SelectedTtsVoiceId =>
        (SettingsTtsVoiceComboBox?.SelectedItem as TtsVoiceOption)?.VoiceId ?? "hu-HU-TamasNeural";

    public bool IsTtsEnabled => TtsEnabledCheckBox?.IsChecked == true;
    public int TtsVolumePercent => (int)Math.Round(TtsVolumeSlider?.Value ?? 90);
    public double TtsRate => Math.Clamp(TtsRateSlider?.Value ?? 1.0, 0.5, 1.75);
    public int TtsPitchHz => (int)Math.Round(Math.Clamp(TtsPitchSlider?.Value ?? 0, -20, 20));

    public TtsView()
    {
        InitializeComponent();
        TtsFeedListBox.ItemsSource = _visibleItems;
        ApplyLanguage();
        UpdateSliderReadouts();
        UpdateControlsEnabledState();
        UpdateFilterButtonVisuals();
        UpdateEmptyState();
    }

    internal void Initialize(LiveEngine engine, ObservableCollection<TtsVoiceOption> voiceOptions)
    {
        if (_initialized)
            return;
        _initialized = true;

        _engine = engine;
        _voiceOptions = voiceOptions;

        if (SettingsTtsVoiceComboBox is not null)
        {
            SettingsTtsVoiceComboBox.ItemsSource = _voiceOptions;
            if (_voiceOptions.Count > 0 && SettingsTtsVoiceComboBox.SelectedIndex < 0)
                SettingsTtsVoiceComboBox.SelectedIndex = 0;
        }

        _engine.Tts.ActivityRecorded += OnTtsActivityRecorded;
        RefreshShieldSummary();
    }

    public void ApplySettingsValues(
        string ttsVoiceId,
        double ttsRate = 1.0,
        int ttsPitchHz = 0,
        bool ttsEnabled = false,
        int ttsVolumePercent = 90)
    {
        _isLoadingUi = true;
        try
        {
            if (SettingsTtsVoiceComboBox is not null)
            {
                var match = _voiceOptions.FirstOrDefault(v =>
                    v.VoiceId.Equals(ttsVoiceId, StringComparison.OrdinalIgnoreCase));
                SettingsTtsVoiceComboBox.SelectedItem = match ?? _voiceOptions.FirstOrDefault();
            }

            if (TtsRateSlider is not null)
                TtsRateSlider.Value = Math.Clamp(ttsRate, 0.50, 1.75);
            if (TtsPitchSlider is not null)
                TtsPitchSlider.Value = Math.Clamp(ttsPitchHz, -20, 20);
            if (TtsVolumeSlider is not null)
                TtsVolumeSlider.Value = Math.Clamp(ttsVolumePercent, 0, 100);
            if (TtsEnabledCheckBox is not null)
                TtsEnabledCheckBox.IsChecked = ttsEnabled;

            UpdateSliderReadouts();
            UpdateControlsEnabledState();
            RefreshShieldSummary();
        }
        finally
        {
            _isLoadingUi = false;
        }
    }

    public void ApplyLanguage()
    {
        bool prev = _isLoadingUi;
        _isLoadingUi = true;
        try
        {
            HeaderTitleText.Text = AppLocalization.Get("tts_page_title");
            TtsEnabledCheckBox.Content = AppLocalization.Get("tts_enabled_label");
            ResetTtsButton.Content = AppLocalization.Get("btn_reset");
            VoiceCardTitleText.Text = AppLocalization.Get("tts_card_voice_title");
            SettingsTtsVoiceLabel.Text = AppLocalization.Get("tts_voice_label");
            TtsRateLabel.Text = AppLocalization.Get("tts_rate_label");
            TtsPitchLabel.Text = AppLocalization.Get("tts_pitch_label");
            TtsVolumeLabel.Text = AppLocalization.Get("tts_volume_label");
            TestCardTitleText.Text = AppLocalization.Get("tts_card_test_title");
            TtsTestInputLabel.Text = AppLocalization.Get("tts_test_label");
            DrawerTtsTestTextBox.Text = AppLocalization.Get("test_tts_message");
            SendTestChatBtn.Content = AppLocalization.Get("tts_test_btn");
            ShieldCardTitleText.Text = AppLocalization.Get("tts_card_shield_title");
            OpenBlocklistBtnText.Text = AppLocalization.Get("tts_btn_blocklist");
            OpenDictionaryBtnText.Text = AppLocalization.Get("tts_btn_dictionary");
            FeedTitleText.Text = AppLocalization.Get("tts_feed_title");
            FilterAllBtn.Content = AppLocalization.Get("tts_feed_filter_all");
            FilterSpokenBtn.Content = AppLocalization.Get("tts_feed_filter_spoken");
            FilterFilteredBtn.Content = AppLocalization.Get("tts_feed_filter_filtered");
            ClearFeedBtn.Content = AppLocalization.Get("tts_feed_clear");
            FeedEmptyText.Text = AppLocalization.Get("tts_feed_empty");

            UpdateStatusBadge();
            RefreshShieldSummary();
            TtsFeedListBox.Items.Refresh();
        }
        finally
        {
            _isLoadingUi = prev;
        }
    }

    private void OnTtsActivityRecorded(TtsActivityItem item)
    {
        Dispatcher.BeginInvoke(() =>
        {
            string badge = item.WasFiltered
                ? $"{AppLocalization.Get("tts_badge_filtered")}: {item.FilterReason}"
                : AppLocalization.Get("tts_badge_spoken");

            var entry = new TtsFeedEntry
            {
                TimeText = item.Timestamp.ToString("HH:mm:ss"),
                BadgeText = badge,
                BadgeBackground = item.WasFiltered ? FilteredBadgeBg : SpokenBadgeBg,
                BadgeForeground = item.WasFiltered ? FilteredBadgeFg : SpokenBadgeFg,
                User = item.User,
                UserKey = string.IsNullOrWhiteSpace(item.UserKey) ? item.User : item.UserKey,
                Message = item.Text,
                WasFiltered = item.WasFiltered
            };

            _allItems.Insert(0, entry);
            while (_allItems.Count > 50)
                _allItems.RemoveAt(_allItems.Count - 1);

            if (MatchesActiveFilter(entry))
                _visibleItems.Insert(0, entry);
            while (_visibleItems.Count > 50)
                _visibleItems.RemoveAt(_visibleItems.Count - 1);

            UpdateEmptyState();
            RefreshShieldSummary();
        });
    }

    private bool MatchesActiveFilter(TtsFeedEntry entry) => _activeFilter switch
    {
        "spoken" => !entry.WasFiltered,
        "filtered" => entry.WasFiltered,
        _ => true
    };

    private void RebuildVisibleFeed()
    {
        _visibleItems.Clear();
        foreach (var entry in _allItems)
        {
            if (MatchesActiveFilter(entry))
                _visibleItems.Add(entry);
        }
        UpdateEmptyState();
    }

    private void UpdateEmptyState()
    {
        if (FeedEmptyText is not null)
            FeedEmptyText.Visibility = _visibleItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateFilterButtonVisuals()
    {
        StyleFilterBtn(FilterAllBtn, _activeFilter == "all");
        StyleFilterBtn(FilterSpokenBtn, _activeFilter == "spoken");
        StyleFilterBtn(FilterFilteredBtn, _activeFilter == "filtered");
    }

    private static void StyleFilterBtn(WpfButton? btn, bool active)
    {
        if (btn is null)
            return;
        btn.Background = active ? FilterActiveBg : StatusOffBg;
        btn.BorderBrush = active ? FilterActiveBorder : StatusOffBorder;
    }

    private void RefreshShieldSummary()
    {
        if (_engine is null || ShieldSummaryText is null)
            return;

        var (cd, dup, words, muted, autoMuted) = _engine.Tts.SpamFilter.GetSummaryStats();
        int dictCount = TtsTextProcessor.GetDictionaryEntryCount();
        ShieldSummaryText.Text = AppLocalization.Format("tts_shield_summary_fmt", cd, dup, words, dictCount, muted, autoMuted);
    }

    private void UpdateStatusBadge()
    {
        bool enabled = IsTtsEnabled;
        StatusBadgeText.Text = AppLocalization.Get(enabled ? "tts_status_active" : "tts_status_off");
        StatusBadge.Background = enabled ? StatusActiveBg : StatusOffBg;
        StatusBadge.BorderBrush = enabled ? StatusActiveBorder : StatusOffBorder;
        StatusBadgeText.Foreground = enabled ? StatusActiveFg : StatusOffFg;
    }

    private void UpdateSliderReadouts()
    {
        if (TtsRateSlider is not null)
        {
            string s = $"{TtsRateSlider.Value.ToString("0.00", CultureInfo.InvariantCulture)}x";
            TtsRateSlider.Tag = s;
            if (TtsRateValueText is not null) TtsRateValueText.Text = s;
        }
        if (TtsPitchSlider is not null)
        {
            int hz = (int)Math.Round(TtsPitchSlider.Value);
            string s = hz >= 0 ? $"+{hz} Hz" : $"{hz} Hz";
            TtsPitchSlider.Tag = s;
            if (TtsPitchValueText is not null) TtsPitchValueText.Text = s;
        }
        if (TtsVolumeSlider is not null)
        {
            string s = $"{(int)Math.Round(TtsVolumeSlider.Value)}%";
            TtsVolumeSlider.Tag = s;
            if (TtsVolumeValueText is not null) TtsVolumeValueText.Text = s;
        }
    }

    private void UpdateControlsEnabledState()
    {
        bool enabled = IsTtsEnabled;
        double opacity = enabled ? 1.0 : 0.45;

        if (SettingsTtsVoiceComboBox is not null) { SettingsTtsVoiceComboBox.IsEnabled = enabled; SettingsTtsVoiceComboBox.Opacity = opacity; }
        if (TtsRateSlider is not null) { TtsRateSlider.IsEnabled = enabled; TtsRateSlider.Opacity = opacity; }
        if (TtsPitchSlider is not null) { TtsPitchSlider.IsEnabled = enabled; TtsPitchSlider.Opacity = opacity; }
        if (TtsVolumeSlider is not null) { TtsVolumeSlider.IsEnabled = enabled; TtsVolumeSlider.Opacity = opacity; }
        if (DrawerTtsTestTextBox is not null) { DrawerTtsTestTextBox.IsEnabled = enabled; DrawerTtsTestTextBox.Opacity = opacity; }
        if (SendTestChatBtn is not null) { SendTestChatBtn.IsEnabled = enabled; SendTestChatBtn.Opacity = opacity; }

        UpdateStatusBadge();
    }

    private void ShowFeedFeedback(string text)
    {
        FeedFeedbackText.Text = text;
        FeedFeedbackText.Visibility = Visibility.Visible;

        _feedbackTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _feedbackTimer.Stop();
        _feedbackTimer.Tick -= FeedbackTimer_Tick;
        _feedbackTimer.Tick += FeedbackTimer_Tick;
        _feedbackTimer.Start();
    }

    private void FeedbackTimer_Tick(object? sender, EventArgs e)
    {
        _feedbackTimer?.Stop();
        FeedFeedbackText.Visibility = Visibility.Collapsed;
    }

    private void TtsEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi)
            return;

        UpdateControlsEnabledState();
        TtsSettingsChanged?.Invoke();
    }

    private void SettingsTtsVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi)
            return;

        TtsSettingsChanged?.Invoke();
    }

    private void TtsProsodySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoadingUi)
            return;

        UpdateSliderReadouts();
        TtsSettingsChanged?.Invoke();
    }

    private void TtsVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoadingUi)
            return;

        UpdateSliderReadouts();
        TtsSettingsChanged?.Invoke();
    }

    private void ResetTtsButton_Click(object sender, RoutedEventArgs e)
    {
        _isLoadingUi = true;
        try
        {
            if (SettingsTtsVoiceComboBox is not null && _voiceOptions.Count > 0)
                SettingsTtsVoiceComboBox.SelectedIndex = 0;
            if (TtsRateSlider is not null) TtsRateSlider.Value = 1.00;
            if (TtsPitchSlider is not null) TtsPitchSlider.Value = 0;
            if (TtsVolumeSlider is not null) TtsVolumeSlider.Value = 90;
            if (DrawerTtsTestTextBox is not null) DrawerTtsTestTextBox.Text = AppLocalization.Get("test_tts_message");
            UpdateSliderReadouts();
        }
        finally
        {
            _isLoadingUi = false;
        }

        TtsSettingsChanged?.Invoke();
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
        if (_engine is null)
            return;

        string text = string.IsNullOrWhiteSpace(DrawerTtsTestTextBox?.Text)
            ? AppLocalization.Get("test_tts_message")
            : DrawerTtsTestTextBox.Text.Trim();

        TtsSettingsChanged?.Invoke();
        _engine.EnqueueChatMessage(AppLocalization.Get("test_viewer_name"), text, isTest: true);
    }

    private void OpenBlocklistBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null)
            return;

        var owner = Window.GetWindow(this);
        var dlg = new TtsBlocklistDialog(owner, _engine.Tts.SpamFilter);
        if (dlg.ShowDialog() == true)
            RefreshShieldSummary();
        else
            RefreshShieldSummary();
    }

    private void OpenDictionaryBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null)
            return;

        var owner = Window.GetWindow(this);
        var dlg = new TtsDictionaryDialog(owner, _engine);
        dlg.ShowDialog();
        RefreshShieldSummary();
    }

    private void FeedFilterBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string filter })
        {
            _activeFilter = filter;
            UpdateFilterButtonVisuals();
            RebuildVisibleFeed();
        }
    }

    private void ClearFeedBtn_Click(object sender, RoutedEventArgs e)
    {
        _allItems.Clear();
        _visibleItems.Clear();
        UpdateEmptyState();
    }

    private void MuteFeedUserBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_engine is null || sender is not FrameworkElement { Tag: TtsFeedEntry entry })
            return;

        string key = string.IsNullOrWhiteSpace(entry.UserKey) ? entry.User : entry.UserKey;
        _engine.Tts.SpamFilter.MuteUser(key);
        RefreshShieldSummary();
        ShowFeedFeedback(AppLocalization.Format("tts_feed_muted_feedback", entry.User));
    }
}

