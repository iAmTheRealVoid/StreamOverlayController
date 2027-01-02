namespace StreamOverlayController.UI;

public partial class GameControlView : WpfUserControl
{
    private sealed record CodeLabelOption(string Code, string Label)
    {
        public override string ToString() => Label;
    }

    private static readonly SolidColorBrush StatusActiveBg = UiHelpers.CreateFrozenBrush(124, 45, 18);
    private static readonly SolidColorBrush StatusActiveBorder = UiHelpers.CreateFrozenBrush(245, 158, 11);
    private static readonly SolidColorBrush StatusActiveFg = UiHelpers.CreateFrozenBrush(253, 230, 138);
    private static readonly SolidColorBrush StatusReadyBg = UiHelpers.CreateFrozenBrush(6, 78, 59);
    private static readonly SolidColorBrush StatusReadyBorder = UiHelpers.CreateFrozenBrush(16, 185, 129);
    private static readonly SolidColorBrush StatusReadyFg = UiHelpers.CreateFrozenBrush(167, 243, 208);
    private static readonly SolidColorBrush StatusInactiveBg = UiHelpers.CreateFrozenBrush(30, 41, 59);
    private static readonly SolidColorBrush StatusInactiveBorder = UiHelpers.CreateFrozenBrush(51, 65, 85);
    private static readonly SolidColorBrush StatusInactiveFg = UiHelpers.CreateFrozenBrush(148, 163, 184);

    private static readonly SolidColorBrush StepCardBg = UiHelpers.CreateFrozenBrush(15, 23, 42);
    private static readonly SolidColorBrush StepCardBorder = UiHelpers.CreateFrozenBrush(30, 41, 59);
    private static readonly SolidColorBrush MiniInputBg = UiHelpers.CreateFrozenBrush(2, 6, 23);
    private static readonly SolidColorBrush MiniInputFg = UiHelpers.CreateFrozenBrush(248, 250, 252);
    private static readonly SolidColorBrush DangerBtnBg = UiHelpers.CreateFrozenBrush(42, 21, 25);
    private static readonly SolidColorBrush DangerBtnBorder = UiHelpers.CreateFrozenBrush(127, 29, 29);
    private static readonly SolidColorBrush DangerBtnFg = UiHelpers.CreateFrozenBrush(252, 165, 165);
    private static readonly SolidColorBrush DragPlaceholderBg = CreateFrozenAlphaBrush(140, 15, 23, 42);
    private static readonly SolidColorBrush DragPlaceholderBorder = CreateFrozenAlphaBrush(130, 56, 189, 248);

    private static SolidColorBrush CreateFrozenAlphaBrush(byte a, byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(WpfColor.FromArgb(a, r, g, b));
        br.Freeze();
        return br;
    }

    private CodeLabelOption[] _triggerOptions = [];
    private CodeLabelOption[] _stepTypeOptions = [];
    private CodeLabelOption[] _guideThemeOptions = [];

    private GameActionService? _service;
    private Func<string, string>? _guideUrlProvider;
    private GameControlConfig _config = GameControlConfig.CreateEatTheEarthDefaults();
    private readonly ObservableCollection<GameActionRule> _rules = [];
    private readonly ObservableCollection<string> _activityLines = [];
    private bool _isLoadingUi;
    private bool _initialized;
    private bool _lastStatusActive;

    private GameActionStep? _draggingStep;
    private Border? _draggingStepBorder;
    private WpfPoint _stepDragStartPoint;
    private bool _isDraggingStepRow;

    private void Root_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject src)
        {
            DependencyObject? cur = src;
            while (cur is not null)
            {
                if (cur is WpfTextBoxBase or PasswordBox or WpfComboBox or System.Windows.Controls.Primitives.ButtonBase)
                    return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }

        if (Keyboard.FocusedElement is WpfTextBoxBase or PasswordBox)
            Keyboard.ClearFocus();
    }

    public GameControlView()
    {
        InitializeComponent();
        RulesListBox.ItemsSource = _rules;
        ActivityLogList.ItemsSource = _activityLines;
        EmergencyHotkeyCombo.ItemsSource = GameInputController.EmergencyHotkeys;
        ApplyLanguage();
    }

    internal void Initialize(GameActionService service, Func<string, string>? guideUrlProvider = null)
    {
        if (_initialized)
            return;
        _initialized = true;

        _service = service;
        _guideUrlProvider = guideUrlProvider;
        _service.StatusChanged += OnServiceStatusChanged;
        _service.EnabledChanged += OnServiceEnabledChanged;
        _service.ActivityLogged += OnServiceActivityLogged;

        LoadConfigIntoUi(_service.CurrentConfig);
    }

    private static CodeLabelOption[] BuildTriggerOptions() =>
    [
        new("follow", AppLocalization.Get("gc_trig_follow")),
        new("gift", AppLocalization.Get("gc_trig_gift")),
        new("like_milestone", AppLocalization.Get("gc_trig_like"))
    ];

    private static CodeLabelOption[] BuildStepTypeOptions() =>
    [
        new("key", AppLocalization.Get("gc_act_key")),
        new("left_click", AppLocalization.Get("gc_act_left_click")),
        new("right_click", AppLocalization.Get("gc_act_right_click")),
        new("scroll_up", AppLocalization.Get("gc_act_scroll_up")),
        new("scroll_down", AppLocalization.Get("gc_act_scroll_down")),
        new("delay", AppLocalization.Get("gc_act_delay"))
    ];

    private static CodeLabelOption[] BuildGuideThemeOptions() =>
    [
        new("transparent", AppLocalization.Get("gc_theme_transparent")),
        new("glass", AppLocalization.Get("gc_theme_glass")),
        new("dark", AppLocalization.Get("gc_theme_dark")),
        new("neon", AppLocalization.Get("gc_theme_neon"))
    ];

    internal void ApplyLanguage()
    {
        bool prevLoading = _isLoadingUi;
        _isLoadingUi = true;
        try
        {
            string? selectedTriggerCode = (RuleTriggerCombo.SelectedItem as CodeLabelOption)?.Code ?? SelectedRule?.TriggerType;
            string selectedGuideCode = (GuideThemeCombo.SelectedItem as CodeLabelOption)?.Code ?? "transparent";

            _triggerOptions = BuildTriggerOptions();
            _stepTypeOptions = BuildStepTypeOptions();
            _guideThemeOptions = BuildGuideThemeOptions();

            RuleTriggerCombo.ItemsSource = _triggerOptions;
            RuleTriggerCombo.SelectedItem = _triggerOptions
                .FirstOrDefault(o => o.Code.Equals(selectedTriggerCode, StringComparison.OrdinalIgnoreCase)) ?? _triggerOptions[0];

            GuideThemeCombo.ItemsSource = _guideThemeOptions;
            GuideThemeCombo.SelectedItem = _guideThemeOptions
                .FirstOrDefault(o => o.Code.Equals(selectedGuideCode, StringComparison.OrdinalIgnoreCase)) ?? _guideThemeOptions[0];

            HeaderTitleText.Text = AppLocalization.Get("gc_title");
            MasterEnableCheckBox.Content = AppLocalization.Get("gc_active");
            ResetDefaultsButton.Content = AppLocalization.Get("gc_defaults_btn");
            SaveConfigButton.Content = AppLocalization.Get("gc_save_btn");
            TargetWindowLabel.Text = AppLocalization.Get("gc_target_window_label");
            TargetWindowCombo.ToolTip = AppLocalization.Get("gc_target_window_tip");
            EmergencyHotkeyLabel.Text = AppLocalization.Get("gc_emergency_hotkey_label");
            BlockInputCheckBox.Content = AppLocalization.Get("gc_block_input");
            BlockInputCheckBox.ToolTip = AppLocalization.Get("gc_block_input_tip");
            TestCountdownCheckBox.Content = AppLocalization.Get("gc_test_countdown");
            TestCountdownCheckBox.ToolTip = AppLocalization.Get("gc_test_countdown_tip");
            GuideOverlayLabel.Text = AppLocalization.Get("gc_guide_label");
            CopyGuideUrlBtn.Content = AppLocalization.Get("gc_copy_url");
            RulesTitleText.Text = AppLocalization.Get("gc_rules_title");
            AddRuleButton.Content = AppLocalization.Get("gc_add_rule");
            RuleNameLabel.Text = AppLocalization.Get("gc_rule_name_label");
            RuleTriggerLabel.Text = AppLocalization.Get("gc_trigger_type_label");
            RuleCooldownLabel.Text = AppLocalization.Get("gc_cooldown_label");
            RuleMinCoinsLabel.Text = AppLocalization.Get("gc_min_coins_label");
            RuleMaxCoinsLabel.Text = AppLocalization.Get("gc_max_coins_label");
            RuleScaleGiftCheckBox.Content = AppLocalization.Get("gc_scale_gift");
            RuleLikeStepLabel.Text = AppLocalization.Get("gc_like_step_label");
            RuleBlockInputCheckBox.Content = AppLocalization.Get("gc_rule_block_input");
            StepsHeaderText.Text = AppLocalization.Get("gc_steps_header");
            StepsTipText.Text = AppLocalization.Get("gc_steps_tip");
            AddStepButton.Content = AppLocalization.Get("gc_add_step");
            DuplicateRuleButton.Content = AppLocalization.Get("gc_duplicate_btn");
            DeleteRuleButton.Content = AppLocalization.Get("gc_delete_btn");
            TestSelectedRuleButton.Content = AppLocalization.Get("gc_test_rule_btn");
            ActivityLogTitleText.Text = AppLocalization.Get("gc_activity_log_title");

            if (!_lastStatusActive)
            {
                bool enabled = MasterEnableCheckBox.IsChecked == true;
                UpdateStatusBadge(AppLocalization.Get(enabled ? "gc_status_ready" : "gc_status_inactive"), active: false);
            }

            foreach (var r in _rules)
                r.NotifyUiChanged();
            if (SelectedRule is { } rule)
                RebuildStepsUi(rule);
        }
        finally
        {
            _isLoadingUi = prevLoading;
        }
    }

    private void LoadConfigIntoUi(GameControlConfig cfg)
    {
        _isLoadingUi = true;
        try
        {
            _config = cfg;
            MasterEnableCheckBox.IsChecked = cfg.Enabled;
            BlockInputCheckBox.IsChecked = cfg.BlockUserInputDuringAction;
            TestCountdownCheckBox.IsChecked = cfg.TestUseCountdown;
            TargetWindowCombo.Text = cfg.TargetWindowFilter ?? "";
            EmergencyHotkeyCombo.SelectedItem = GameInputController.EmergencyHotkeys
                .FirstOrDefault(k => k.Equals(cfg.EmergencyHotkey, StringComparison.OrdinalIgnoreCase)) ?? "F9";

            _rules.Clear();
            foreach (var r in cfg.Rules)
                _rules.Add(r.Clone());

            UpdateStatusBadge(AppLocalization.Get(cfg.Enabled ? "gc_status_ready" : "gc_status_inactive"), active: false);

            if (_rules.Count > 0)
                RulesListBox.SelectedIndex = 0;
            else
                EditorContainer.IsEnabled = false;
        }
        finally
        {
            _isLoadingUi = false;
        }
    }

    private GameControlConfig CollectConfigFromUi()
    {
        return new GameControlConfig
        {
            Enabled = MasterEnableCheckBox.IsChecked == true,
            BlockUserInputDuringAction = BlockInputCheckBox.IsChecked == true,
            BlockAllInputDuringAction = true,
            TestUseCountdown = TestCountdownCheckBox.IsChecked == true,
            EmergencyHotkey = EmergencyHotkeyCombo.SelectedItem as string ?? "F9",
            TargetWindowFilter = (TargetWindowCombo.Text ?? "").Trim(),
            GlobalGapMs = 120,
            Rules = _rules.Select(r => r.Clone()).ToList()
        };
    }

    private void OnServiceStatusChanged(string text, bool active)
    {
        Dispatcher.BeginInvoke(() => UpdateStatusBadge(text, active));
    }

    private void OnServiceEnabledChanged(bool enabled)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _isLoadingUi = true;
            try
            {
                MasterEnableCheckBox.IsChecked = enabled;
                _config.Enabled = enabled;
            }
            finally
            {
                _isLoadingUi = false;
            }
        });
    }

    private void OnServiceActivityLogged(string line)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _activityLines.Insert(0, line);
            while (_activityLines.Count > 50)
                _activityLines.RemoveAt(_activityLines.Count - 1);
        });
    }

    private void UpdateStatusBadge(string text, bool active)
    {
        _lastStatusActive = active;
        StatusBadgeText.Text = text;
        if (active)
        {
            StatusBadge.Background = StatusActiveBg;
            StatusBadge.BorderBrush = StatusActiveBorder;
            StatusBadgeText.Foreground = StatusActiveFg;
        }
        else if (MasterEnableCheckBox.IsChecked == true)
        {
            StatusBadge.Background = StatusReadyBg;
            StatusBadge.BorderBrush = StatusReadyBorder;
            StatusBadgeText.Foreground = StatusReadyFg;
        }
        else
        {
            StatusBadge.Background = StatusInactiveBg;
            StatusBadge.BorderBrush = StatusInactiveBorder;
            StatusBadgeText.Foreground = StatusInactiveFg;
        }
    }

    private void MasterEnableCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi || _service is null)
            return;

        _service.UpdateConfig(CollectConfigFromUi(), persist: true);
    }

    private void SaveConfigButton_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null)
            return;

        var cfg = CollectConfigFromUi();
        _service.UpdateConfig(cfg, persist: true);
        OnServiceActivityLogged($"[{DateTime.Now:HH:mm:ss}] {AppLocalization.Format("gc_log_saved", cfg.Rules.Count)}");
    }

    private void ResetDefaultsButton_Click(object sender, RoutedEventArgs e)
    {
        var defaults = GameControlConfig.CreateEatTheEarthDefaults();
        defaults.Enabled = MasterEnableCheckBox.IsChecked == true;
        LoadConfigIntoUi(defaults);
        _service?.UpdateConfig(CollectConfigFromUi(), persist: true);
        OnServiceActivityLogged($"[{DateTime.Now:HH:mm:ss}] {AppLocalization.Get("gc_log_defaults_restored")}");
    }

    private void TargetWindowCombo_DropDownOpened(object? sender, EventArgs e)
    {
        string currentText = TargetWindowCombo.Text ?? "";
        var items = new List<string> { AppLocalization.Get("gc_target_window_any") };
        items.AddRange(GameInputController.GetOpenWindowTitles());
        TargetWindowCombo.ItemsSource = items;
        TargetWindowCombo.Text = currentText;
    }

    private void TargetWindowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TargetWindowCombo.SelectedItem is string selected &&
            selected.Equals(AppLocalization.Get("gc_target_window_any"), StringComparison.Ordinal))
        {
            Dispatcher.BeginInvoke(() =>
            {
                TargetWindowCombo.SelectedItem = null;
                TargetWindowCombo.Text = "";
            });
        }
    }

    private GameActionRule? SelectedRule => RulesListBox.SelectedItem as GameActionRule;

    private void RulesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        LoadSelectedRuleIntoEditor();
    }

    private void LoadSelectedRuleIntoEditor()
    {
        var rule = SelectedRule;
        if (rule is null)
        {
            EditorContainer.IsEnabled = false;
            StepsPanel.Children.Clear();
            return;
        }

        _isLoadingUi = true;
        try
        {
            EditorContainer.IsEnabled = true;
            RuleNameTextBox.Text = rule.Name;
            RuleCooldownTextBox.Text = rule.CooldownMs.ToString(CultureInfo.InvariantCulture);
            RuleMinCoinsTextBox.Text = rule.MinCoins.ToString(CultureInfo.InvariantCulture);
            RuleMaxCoinsTextBox.Text = rule.MaxCoins.ToString(CultureInfo.InvariantCulture);
            RuleLikeStepTextBox.Text = Math.Max(1, rule.LikeStep).ToString(CultureInfo.InvariantCulture);
            RuleScaleGiftCheckBox.IsChecked = rule.ScaleWithGiftCount;
            RuleBlockInputCheckBox.IsChecked = rule.BlockUserInput;

            RuleTriggerCombo.SelectedItem = _triggerOptions
                .FirstOrDefault(o => o.Code.Equals(rule.TriggerType, StringComparison.OrdinalIgnoreCase)) ?? _triggerOptions[0];

            UpdateTriggerParameterVisibility(rule.TriggerType);
            RebuildStepsUi(rule);
        }
        finally
        {
            _isLoadingUi = false;
        }
    }

    private void UpdateTriggerParameterVisibility(string triggerType)
    {
        GiftRangePanel.Visibility = triggerType == "gift" ? Visibility.Visible : Visibility.Collapsed;
        LikeStepPanel.Visibility = triggerType == "like_milestone" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void EditorField_Changed(object sender, TextChangedEventArgs e) => SyncEditorToSelectedRule();
    private void EditorCheckBox_Changed(object sender, RoutedEventArgs e) => SyncEditorToSelectedRule();

    private void RuleTriggerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUi)
            return;

        if (RuleTriggerCombo.SelectedItem is CodeLabelOption opt)
            UpdateTriggerParameterVisibility(opt.Code);

        SyncEditorToSelectedRule();
    }

    private void SyncEditorToSelectedRule()
    {
        if (_isLoadingUi || SelectedRule is not { } rule)
            return;

        rule.Name = RuleNameTextBox.Text ?? "";
        if (RuleTriggerCombo.SelectedItem is CodeLabelOption opt)
            rule.TriggerType = opt.Code;

        if (int.TryParse(RuleCooldownTextBox.Text, out int cd))
            rule.CooldownMs = Math.Clamp(cd, 0, 60000);
        if (int.TryParse(RuleMinCoinsTextBox.Text, out int minC))
            rule.MinCoins = Math.Max(1, minC);
        if (int.TryParse(RuleMaxCoinsTextBox.Text, out int maxC))
            rule.MaxCoins = Math.Max(0, maxC);
        if (int.TryParse(RuleLikeStepTextBox.Text, out int likeStep))
            rule.LikeStep = Math.Max(1, likeStep);

        rule.ScaleWithGiftCount = RuleScaleGiftCheckBox.IsChecked == true;
        rule.BlockUserInput = RuleBlockInputCheckBox.IsChecked == true;

        rule.NotifyUiChanged();
    }

    private void RebuildStepsUi(GameActionRule rule, int highlightIndex = -1, int moveDelta = 0)
    {
        StepsPanel.Children.Clear();

        for (int i = 0; i < rule.Steps.Count; i++)
        {
            int idx = i;
            var step = rule.Steps[i];
            bool isHighlighted = i == highlightIndex;

            var border = new Border
            {
                Background = isHighlighted
                    ? new SolidColorBrush(WpfColor.FromRgb(23, 37, 84))
                    : StepCardBg,
                BorderBrush = isHighlighted
                    ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
                    : StepCardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 6),
                Tag = step,
                Cursor = WpfCursors.Hand
            };

            border.PreviewMouseLeftButtonDown += StepRow_PreviewMouseLeftButtonDown;
            border.PreviewMouseMove += StepRow_PreviewMouseMove;
            border.PreviewMouseLeftButtonUp += StepRow_PreviewMouseLeftButtonUp;

            if (isHighlighted)
            {
                var bgAnim = new ColorAnimation(
                    WpfColor.FromRgb(23, 37, 84),
                    WpfColor.FromRgb(15, 23, 42),
                    TimeSpan.FromMilliseconds(450));
                ((SolidColorBrush)border.Background).BeginAnimation(SolidColorBrush.ColorProperty, bgAnim);

                var borderAnim = new ColorAnimation(
                    WpfColor.FromRgb(56, 189, 248),
                    WpfColor.FromRgb(30, 41, 59),
                    TimeSpan.FromMilliseconds(450));
                ((SolidColorBrush)border.BorderBrush).BeginAnimation(SolidColorBrush.ColorProperty, borderAnim);

                if (moveDelta != 0)
                {
                    var tt = new TranslateTransform(0, moveDelta * -16);
                    border.RenderTransform = tt;
                    var slideAnim = new DoubleAnimation(
                        moveDelta * -16,
                        0,
                        TimeSpan.FromMilliseconds(180))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    tt.BeginAnimation(TranslateTransform.YProperty, slideAnim);
                }

                border.Loaded += (_, _) => border.BringIntoView();
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(102) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var indexBadge = new TextBlock
            {
                Text = $"☰ {i + 1}",
                Tag = "step-index",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = StatusInactiveFg,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(2, 0, 4, 6),
                Cursor = WpfCursors.SizeNS
            };

            var typeCombo = new WpfComboBox
            {
                ItemsSource = _stepTypeOptions,
                SelectedItem = _stepTypeOptions.FirstOrDefault(o => o.Code == step.ActionType) ?? _stepTypeOptions[0],
                Height = 27,
                FontSize = 11.5
            };

            string currentKey = string.IsNullOrWhiteSpace(step.Key) ? "Y" : step.Key.Trim();
            var keyCombo = new WpfComboBox
            {
                IsEditable = true,
                ItemsSource = GameInputController.AvailableKeys,
                IsEnabled = step.ActionType == "key",
                Height = 27,
                FontSize = 11.5
            };

            string? matchedKey = GameInputController.AvailableKeys
                .FirstOrDefault(k => k.Equals(currentKey, StringComparison.OrdinalIgnoreCase));
            if (matchedKey is not null)
                keyCombo.SelectedItem = matchedKey;
            keyCombo.Text = matchedKey ?? currentKey;

            var typeCol = CreateMiniLabeledControl(AppLocalization.Get("gc_step_type"), typeCombo);
            var keyCol = CreateMiniLabeledControl(AppLocalization.Get("gc_step_key"), keyCombo);
            var repBox = CreateMiniLabeledBox(AppLocalization.Get("gc_step_repeat"), step.RepeatCount.ToString(CultureInfo.InvariantCulture));
            var holdBox = CreateMiniLabeledBox(AppLocalization.Get("gc_step_hold"), step.HoldMs.ToString(CultureInfo.InvariantCulture));
            var delayBox = CreateMiniLabeledBox(AppLocalization.Get("gc_step_delay"), step.DelayAfterMs.ToString(CultureInfo.InvariantCulture));

            holdBox.IsEnabled = step.ActionType is "key" or "left_click" or "right_click";
            repBox.IsEnabled = step.ActionType != "delay";

            typeCombo.SelectionChanged += (_, _) =>
            {
                if (typeCombo.SelectedItem is CodeLabelOption st)
                {
                    step.ActionType = st.Code;
                    keyCombo.IsEnabled = st.Code == "key";
                    holdBox.IsEnabled = st.Code is "key" or "left_click" or "right_click";
                    repBox.IsEnabled = st.Code != "delay";
                    rule.NotifyUiChanged();
                }
            };

            void SyncKeyValue()
            {
                string val = (keyCombo.Text ?? "").Trim();
                if (!string.Equals(step.Key, val, StringComparison.Ordinal))
                {
                    step.Key = val;
                    rule.NotifyUiChanged();
                }
            }

            keyCombo.SelectionChanged += (_, _) =>
            {
                if (keyCombo.SelectedItem is string k)
                {
                    step.Key = k;
                    rule.NotifyUiChanged();
                }
            };
            keyCombo.LostFocus += (_, _) => SyncKeyValue();
            keyCombo.AddHandler(WpfTextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => SyncKeyValue()));

            ((WpfTextBox)repBox.Tag).TextChanged += (_, _) =>
            {
                if (int.TryParse(((WpfTextBox)repBox.Tag).Text, out int v))
                {
                    step.RepeatCount = Math.Clamp(v, 1, 30);
                    rule.NotifyUiChanged();
                }
            };
            ((WpfTextBox)holdBox.Tag).TextChanged += (_, _) =>
            {
                if (int.TryParse(((WpfTextBox)holdBox.Tag).Text, out int v))
                {
                    step.HoldMs = Math.Clamp(v, 20, 10000);
                    rule.NotifyUiChanged();
                }
            };
            ((WpfTextBox)delayBox.Tag).TextChanged += (_, _) =>
            {
                if (int.TryParse(((WpfTextBox)delayBox.Tag).Text, out int v))
                {
                    step.DelayAfterMs = Math.Clamp(v, 0, 10000);
                    rule.NotifyUiChanged();
                }
            };

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            var upBtn = CreateMiniButton("↑", AppLocalization.Get("gc_step_up_tip"));
            upBtn.IsEnabled = idx > 0;
            upBtn.Click += (_, _) =>
            {
                if (idx <= 0) return;
                (rule.Steps[idx - 1], rule.Steps[idx]) = (rule.Steps[idx], rule.Steps[idx - 1]);
                RebuildStepsUi(rule, highlightIndex: idx - 1, moveDelta: -1);
                rule.NotifyUiChanged();
            };

            var downBtn = CreateMiniButton("↓", AppLocalization.Get("gc_step_down_tip"));
            downBtn.IsEnabled = idx < rule.Steps.Count - 1;
            downBtn.Click += (_, _) =>
            {
                if (idx >= rule.Steps.Count - 1) return;
                (rule.Steps[idx + 1], rule.Steps[idx]) = (rule.Steps[idx], rule.Steps[idx + 1]);
                RebuildStepsUi(rule, highlightIndex: idx + 1, moveDelta: +1);
                rule.NotifyUiChanged();
            };

            var delBtn = CreateMiniButton("✕", AppLocalization.Get("gc_step_del_tip"), isDanger: true);
            delBtn.Click += (_, _) =>
            {
                rule.Steps.RemoveAt(idx);
                RebuildStepsUi(rule);
                rule.NotifyUiChanged();
            };

            actions.Children.Add(upBtn);
            actions.Children.Add(downBtn);
            actions.Children.Add(delBtn);

            Grid.SetColumn(indexBadge, 0);
            Grid.SetColumn(typeCol, 1);
            Grid.SetColumn(keyCol, 2);
            Grid.SetColumn(repBox, 3);
            Grid.SetColumn(holdBox, 4);
            Grid.SetColumn(delayBox, 5);
            Grid.SetColumn(actions, 6);

            grid.Children.Add(indexBadge);
            grid.Children.Add(typeCol);
            grid.Children.Add(keyCol);
            grid.Children.Add(repBox);
            grid.Children.Add(holdBox);
            grid.Children.Add(delayBox);
            grid.Children.Add(actions);

            border.Child = grid;
            StepsPanel.Children.Add(border);
        }
    }

    private void StepRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border border || border.Tag is not GameActionStep step)
            return;

        if (e.OriginalSource is DependencyObject src)
        {
            DependencyObject? cur = src;
            while (cur is not null && cur != border)
            {
                if (cur is WpfTextBoxBase or PasswordBox or WpfComboBox or System.Windows.Controls.Primitives.ButtonBase)
                    return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }

        if (Keyboard.FocusedElement is WpfTextBoxBase or PasswordBox)
            Keyboard.ClearFocus();

        _draggingStep = step;
        _draggingStepBorder = border;
        _stepDragStartPoint = e.GetPosition(StepsListHostGrid);
        _isDraggingStepRow = false;
    }

    private void StepRow_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed ||
            _draggingStep is null ||
            _draggingStepBorder is null ||
            SelectedRule is not { } rule)
            return;

        var pos = e.GetPosition(StepsListHostGrid);
        if (!_isDraggingStepRow)
        {
            if (Math.Abs(pos.Y - _stepDragStartPoint.Y) < 6)
                return;

            _isDraggingStepRow = true;
            _draggingStepBorder.Background = DragPlaceholderBg;
            _draggingStepBorder.BorderBrush = DragPlaceholderBorder;
            if (_draggingStepBorder.Child is UIElement child)
                child.Visibility = Visibility.Hidden;

            int startIdx = rule.Steps.IndexOf(_draggingStep);
            FloatingStepGhostText.Text = $"{startIdx + 1}. {_draggingStep.DisplaySummary}";
            FloatingStepGhost.Width = Math.Max(200, StepsListHostGrid.ActualWidth - 4);
            FloatingStepGhost.Visibility = Visibility.Visible;
            _draggingStepBorder.CaptureMouse();
        }

        double ghostH = Math.Max(34, _draggingStepBorder.ActualHeight);
        Canvas.SetLeft(FloatingStepGhost, 2);
        Canvas.SetTop(FloatingStepGhost, Math.Clamp(pos.Y - (ghostH / 2.0), 0, Math.Max(0, StepsListHostGrid.ActualHeight - ghostH)));

        int currentIdx = rule.Steps.IndexOf(_draggingStep);
        if (currentIdx < 0)
            return;

        int targetIdx = 0;
        for (int i = 0; i < StepsPanel.Children.Count; i++)
        {
            if (StepsPanel.Children[i] is not Border rowBorder)
                continue;
            double midY = rowBorder.TranslatePoint(new WpfPoint(0, rowBorder.ActualHeight / 2.0), StepsListHostGrid).Y;
            if (pos.Y > midY)
                targetIdx = i;
        }
        targetIdx = Math.Clamp(targetIdx, 0, Math.Max(0, rule.Steps.Count - 1));

        if (targetIdx != currentIdx)
        {
            var movedStep = rule.Steps[currentIdx];
            rule.Steps.RemoveAt(currentIdx);
            rule.Steps.Insert(targetIdx, movedStep);

            var movedEl = StepsPanel.Children[currentIdx];
            StepsPanel.Children.RemoveAt(currentIdx);
            StepsPanel.Children.Insert(targetIdx, movedEl);

            for (int i = 0; i < StepsPanel.Children.Count; i++)
            {
                if (StepsPanel.Children[i] is Border rowBorder && rowBorder.Child is Grid rowGrid)
                {
                    foreach (UIElement el in rowGrid.Children)
                    {
                        if (el is TextBlock tb && Equals(tb.Tag, "step-index"))
                        {
                            tb.Text = $"☰ {i + 1}";
                            break;
                        }
                    }
                }
            }

            FloatingStepGhostText.Text = $"{targetIdx + 1}. {_draggingStep.DisplaySummary}";
            rule.NotifyUiChanged();
        }
    }

    private void StepRow_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingStepBorder is { IsMouseCaptured: true } captured)
            captured.ReleaseMouseCapture();

        FloatingStepGhost.Visibility = Visibility.Collapsed;

        bool wasDragging = _isDraggingStepRow;
        var dragged = _draggingStep;

        _draggingStep = null;
        _draggingStepBorder = null;
        _isDraggingStepRow = false;

        if (wasDragging && dragged is not null && SelectedRule is { } rule)
        {
            int finalIdx = rule.Steps.IndexOf(dragged);
            RebuildStepsUi(rule, highlightIndex: finalIdx);
            rule.NotifyUiChanged();
        }
    }

    private static StackPanel CreateMiniLabeledControl(string label, UIElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        sp.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10,
            Foreground = StatusInactiveFg,
            Margin = new Thickness(0, 0, 0, 2)
        });
        sp.Children.Add(control);
        return sp;
    }

    private static StackPanel CreateMiniLabeledBox(string label, string value)
    {
        var tb = new WpfTextBox
        {
            Text = value,
            Background = MiniInputBg,
            Foreground = MiniInputFg,
            BorderBrush = StatusInactiveBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5, 3, 5, 3),
            FontSize = 11.5,
            Height = 27,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var sp = CreateMiniLabeledControl(label, tb);
        sp.Tag = tb;
        return sp;
    }

    private WpfButton CreateMiniButton(string text, string tooltip, bool isDanger = false)
    {
        var btn = new WpfButton
        {
            Content = text,
            ToolTip = tooltip,
            Margin = new Thickness(4, 0, 0, 0),
            Style = TryFindResource("MiniIconButtonStyle") as Style
        };

        if (isDanger)
        {
            btn.Background = DangerBtnBg;
            btn.BorderBrush = DangerBtnBorder;
            btn.Foreground = DangerBtnFg;
        }

        return btn;
    }

    private void RuleEnabledCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUi || _service is null)
            return;

        _service.UpdateConfig(CollectConfigFromUi(), persist: true);
    }

    private void AddRuleButton_Click(object sender, RoutedEventArgs e)
    {
        var newRule = new GameActionRule
        {
            Name = AppLocalization.Get("gc_new_rule_name"),
            TriggerType = "follow",
            CooldownMs = 1500,
            BlockUserInput = true,
            Steps =
            [
                new GameActionStep { ActionType = "key", Key = "Y", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 100 }
            ]
        };
        _rules.Add(newRule);
        RulesListBox.SelectedItem = newRule;
    }

    private void AddStepButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRule is not { } rule)
            return;

        rule.Steps.Add(new GameActionStep { ActionType = "key", Key = "Y", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 100 });
        RebuildStepsUi(rule, highlightIndex: rule.Steps.Count - 1);
        rule.NotifyUiChanged();
    }

    private void DuplicateRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRule is not { } rule)
            return;

        var copy = rule.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name += AppLocalization.Get("gc_copy_suffix");
        _rules.Add(copy);
        RulesListBox.SelectedItem = copy;
    }

    private void DeleteRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRule is not { } rule)
            return;

        int idx = _rules.IndexOf(rule);
        _rules.Remove(rule);
        if (_rules.Count > 0)
            RulesListBox.SelectedIndex = Math.Clamp(idx, 0, _rules.Count - 1);
    }

    private void TestSelectedRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || SelectedRule is not { } rule)
            return;

        int countdown = TestCountdownCheckBox.IsChecked == true ? 3 : 0;
        _service.TriggerTestRule(rule, countdown);
    }

    private string BuildCurrentGuideUrl()
    {
        string theme = (GuideThemeCombo.SelectedItem as CodeLabelOption)?.Code ?? "transparent";
        return _guideUrlProvider?.Invoke(theme) ?? $"http://127.0.0.1.nip.io:8787/game-guide.html?theme={theme}";
    }

    private async void CopyGuideUrlBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string url = BuildCurrentGuideUrl();
            WpfClipboard.SetText(url);
            OnServiceActivityLogged($"[{DateTime.Now:HH:mm:ss}] {AppLocalization.Format("gc_log_guide_copied", url)}");
            CopyGuideUrlBtn.Content = AppLocalization.Get("gc_copied");
            await Task.Delay(1400);
        }
        catch (Exception ex)
        {
            OnServiceActivityLogged($"[{DateTime.Now:HH:mm:ss}] {AppLocalization.Format("gc_log_clipboard_err", ex.Message)}");
        }
        finally
        {
            CopyGuideUrlBtn.Content = AppLocalization.Get("gc_copy_url");
        }
    }
}
