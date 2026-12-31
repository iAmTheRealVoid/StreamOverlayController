namespace StreamOverlayController.UI;

internal sealed class TtsBlocklistDialog : Window
{
    private static readonly SolidColorBrush OuterBg = UiHelpers.CreateFrozenBrush(2, 6, 23);
    private static readonly SolidColorBrush CardBg = UiHelpers.CreateFrozenBrush(15, 23, 42);
    private static readonly SolidColorBrush BorderSubtle = UiHelpers.CreateFrozenBrush(30, 41, 59);
    private static readonly SolidColorBrush AccentBrush = UiHelpers.CreateFrozenBrush(56, 189, 248);
    private static readonly SolidColorBrush TextPrimary = UiHelpers.CreateFrozenBrush(248, 250, 252);
    private static readonly SolidColorBrush TextMuted = UiHelpers.CreateFrozenBrush(148, 163, 184);
    private static readonly SolidColorBrush DangerBg = UiHelpers.CreateFrozenBrush(42, 21, 25);
    private static readonly SolidColorBrush DangerBorder = UiHelpers.CreateFrozenBrush(127, 29, 29);
    private static readonly SolidColorBrush DangerFg = UiHelpers.CreateFrozenBrush(252, 165, 165);
    private static readonly SolidColorBrush SaveBg = UiHelpers.CreateFrozenBrush(22, 101, 52);
    private static readonly SolidColorBrush SaveBorder = UiHelpers.CreateFrozenBrush(34, 134, 75);

    private readonly TtsSpamFilter _spamFilter;
    private readonly TtsBlocklistConfig _config;

    private readonly WpfTextBox _cooldownBox;
    private readonly WpfTextBox _dupBox;
    private readonly WpfTextBox _autoHitsBox;
    private readonly WpfTextBox _autoDurBox;

    private readonly ObservableCollection<string> _blockedWords = [];
    private readonly ObservableCollection<string> _exactWords = [];
    private readonly ObservableCollection<string> _mutedUsers = [];
    private readonly StackPanel _autoMutesPanel;

    public TtsBlocklistDialog(Window owner, TtsSpamFilter spamFilter)
    {
        Owner = owner;
        _spamFilter = spamFilter;
        _config = spamFilter.LoadEditableConfig();

        foreach (string w in _config.BlockedWords.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            _blockedWords.Add(w);
        foreach (string w in _config.BlockedExactWords.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            _exactWords.Add(w);
        foreach (string u in _config.MutedUsers.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            _mutedUsers.Add(u);

        Title = AppLocalization.Get("tts_bl_title");
        Width = 820;
        Height = 610;
        MinWidth = 680;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = OuterBg;
        Foreground = TextPrimary;

        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Numeric row
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 3 columns
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Active auto-mutes
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Buttons

        var numGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 4; i++)
            numGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _cooldownBox = CreateNumberInput(AppLocalization.Get("tts_bl_cooldown_label"), _config.UserCooldownSeconds, numGrid, 0);
        _dupBox = CreateNumberInput(AppLocalization.Get("tts_bl_dup_label"), _config.DuplicateWindowSeconds, numGrid, 1);
        _autoHitsBox = CreateNumberInput(AppLocalization.Get("tts_bl_automute_hits_label"), _config.AutoMuteViolations, numGrid, 2);
        _autoDurBox = CreateNumberInput(AppLocalization.Get("tts_bl_automute_dur_label"), _config.AutoMuteDurationSeconds, numGrid, 3);
        Grid.SetRow(numGrid, 0);
        rootGrid.Children.Add(numGrid);

        var colsGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        colsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        colsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        colsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        colsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        colsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var wordsCard = CreateListCard(
            AppLocalization.Get("tts_bl_words_header"),
            AppLocalization.Get("tts_bl_add_placeholder"),
            _blockedWords,
            stripAt: false);
        Grid.SetColumn(wordsCard, 0);
        colsGrid.Children.Add(wordsCard);

        var exactCard = CreateListCard(
            AppLocalization.Get("tts_bl_exact_header"),
            AppLocalization.Get("tts_bl_add_placeholder"),
            _exactWords,
            stripAt: false);
        Grid.SetColumn(exactCard, 2);
        colsGrid.Children.Add(exactCard);

        var mutedCard = CreateListCard(
            AppLocalization.Get("tts_bl_muted_header"),
            AppLocalization.Get("tts_bl_add_user_placeholder"),
            _mutedUsers,
            stripAt: true);
        Grid.SetColumn(mutedCard, 4);
        colsGrid.Children.Add(mutedCard);

        Grid.SetRow(colsGrid, 1);
        rootGrid.Children.Add(colsGrid);

        // Active temporary auto-mutes bar
        var autoBorder = new Border
        {
            Background = CardBg,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var autoStack = new StackPanel();
        autoStack.Children.Add(new TextBlock
        {
            Text = AppLocalization.Get("tts_bl_automutes_header"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextMuted,
            Margin = new Thickness(0, 0, 0, 6)
        });
        _autoMutesPanel = new StackPanel();
        autoStack.Children.Add(_autoMutesPanel);
        autoBorder.Child = autoStack;
        Grid.SetRow(autoBorder, 2);
        rootGrid.Children.Add(autoBorder);

        RefreshAutoMutesUi();

        // Bottom buttons
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var cancelBtn = new WpfButton
        {
            Content = AppLocalization.Get("btn_cancel"),
            Style = TryFindResource("ActionButtonStyle") as Style,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 8, 0)
        };
        cancelBtn.Click += (_, _) => { DialogResult = false; Close(); };

        var saveBtn = new WpfButton
        {
            Content = AppLocalization.Get("tts_bl_save_btn"),
            Style = TryFindResource("ActionButtonStyle") as Style,
            Background = SaveBg,
            BorderBrush = SaveBorder,
            Foreground = WpfBrushes.White,
            Padding = new Thickness(16, 6, 16, 6)
        };
        saveBtn.Click += (_, _) => SaveAndClose();

        footer.Children.Add(cancelBtn);
        footer.Children.Add(saveBtn);
        Grid.SetRow(footer, 3);
        rootGrid.Children.Add(footer);

        Content = UiHelpers.CreateDarkDialogShell(this, AppLocalization.Get("tts_bl_title"), rootGrid);
    }

    private static WpfTextBox CreateNumberInput(string label, int value, Grid parent, int col)
    {
        var panel = new StackPanel { Margin = new Thickness(col == 0 ? 0 : 8, 0, 0, 0) };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            Foreground = TextMuted,
            Margin = new Thickness(0, 0, 0, 4)
        });
        var tb = new WpfTextBox
        {
            Text = value.ToString(CultureInfo.InvariantCulture),
            Height = 31,
            Padding = new Thickness(9, 0, 9, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(tb);
        Grid.SetColumn(panel, col);
        parent.Children.Add(panel);
        return tb;
    }

    private Border CreateListCard(string header, string tooltip, ObservableCollection<string> items, bool stripAt)
    {
        var card = new Border
        {
            Background = CardBg,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10)
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var headerTb = new TextBlock
        {
            Text = header,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = AccentBrush,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(headerTb, 0);
        grid.Children.Add(headerTb);

        var inputDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var addBtn = new WpfButton
        {
            Content = AppLocalization.Get("tts_bl_add_btn"),
            Style = TryFindResource("ActionButtonStyle") as Style,
            Width = 32,
            Height = 30,
            Padding = new Thickness(0),
            Margin = new Thickness(6, 0, 0, 0),
            FontWeight = FontWeights.Bold
        };
        DockPanel.SetDock(addBtn, Dock.Right);
        var inputBox = new WpfTextBox
        {
            Height = 30,
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = tooltip
        };
        inputDock.Children.Add(addBtn);
        inputDock.Children.Add(inputBox);
        Grid.SetRow(inputDock, 1);
        grid.Children.Add(inputDock);

        void TryAddItem()
        {
            string val = (inputBox.Text ?? "").Trim();
            if (stripAt) val = val.TrimStart('@');
            if (val.Length == 0)
                return;
            if (!items.Any(x => x.Equals(val, StringComparison.OrdinalIgnoreCase)))
                items.Add(val);
            inputBox.Text = "";
        }

        addBtn.Click += (_, _) => TryAddItem();
        inputBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                TryAddItem();
                e.Handled = true;
            }
        };

        var itemsHost = new ItemsControl { ItemsSource = items };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Style = TryFindResource("DiscordScrollViewerStyle") as Style,
            Content = itemsHost
        };

        var itemFactory = new FrameworkElementFactory(typeof(Border));
        itemFactory.SetValue(Border.BackgroundProperty, OuterBg);
        itemFactory.SetValue(Border.BorderBrushProperty, BorderSubtle);
        itemFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        itemFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        itemFactory.SetValue(Border.PaddingProperty, new Thickness(8, 4, 5, 4));
        itemFactory.SetValue(Border.MarginProperty, new Thickness(0, 0, 0, 5));

        var rowFactory = new FrameworkElementFactory(typeof(DockPanel));
        var delFactory = new FrameworkElementFactory(typeof(WpfButton));
        delFactory.SetValue(ContentControl.ContentProperty, "✕");
        delFactory.SetValue(FrameworkElement.ToolTipProperty, AppLocalization.Get("tts_bl_remove_tip"));
        delFactory.SetValue(FrameworkElement.WidthProperty, 22.0);
        delFactory.SetValue(FrameworkElement.HeightProperty, 22.0);
        delFactory.SetValue(WpfControl.BackgroundProperty, DangerBg);
        delFactory.SetValue(WpfControl.BorderBrushProperty, DangerBorder);
        delFactory.SetValue(WpfControl.ForegroundProperty, DangerFg);
        delFactory.SetValue(FrameworkElement.TagProperty, new WpfBinding());
        if (TryFindResource("MiniIconButtonStyle") is Style miniStyle)
            delFactory.SetValue(FrameworkElement.StyleProperty, miniStyle);
        delFactory.SetValue(DockPanel.DockProperty, Dock.Right);
        delFactory.AddHandler(WpfButton.ClickEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is FrameworkElement { Tag: string s })
                items.Remove(s);
        }));

        var labelFactory = new FrameworkElementFactory(typeof(TextBlock));
        labelFactory.SetBinding(TextBlock.TextProperty, new WpfBinding());
        labelFactory.SetValue(TextBlock.ForegroundProperty, TextPrimary);
        labelFactory.SetValue(TextBlock.FontSizeProperty, 12.0);
        labelFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        labelFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        rowFactory.AppendChild(delFactory);
        rowFactory.AppendChild(labelFactory);
        itemFactory.AppendChild(rowFactory);
        itemsHost.ItemTemplate = new DataTemplate { VisualTree = itemFactory };

        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);
        card.Child = grid;
        return card;
    }

    private void RefreshAutoMutesUi()
    {
        _autoMutesPanel.Children.Clear();
        var active = _spamFilter.GetActiveAutoMutes();
        if (active.Count == 0)
        {
            _autoMutesPanel.Children.Add(new TextBlock
            {
                Text = AppLocalization.Get("tts_bl_none_active"),
                FontSize = 11.5,
                Foreground = TextMuted
            });
            return;
        }

        var wrap = new WrapPanel();
        foreach (var (userKey, remaining) in active)
        {
            var pill = new Border
            {
                Background = OuterBg,
                BorderBrush = DangerBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4, 6, 4),
                Margin = new Thickness(0, 0, 8, 6)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = $"{userKey} ({remaining}s)",
                FontSize = 11.5,
                Foreground = DangerFg,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            var unmuteBtn = new WpfButton
            {
                Content = AppLocalization.Get("tts_bl_unmute_btn"),
                Style = TryFindResource("ActionButtonStyle") as Style,
                Padding = new Thickness(7, 2, 7, 2),
                FontSize = 10.5,
                Margin = new Thickness(0, 0, 4, 0)
            };
            string keyCopy = userKey;
            unmuteBtn.Click += (_, _) =>
            {
                _spamFilter.ClearAutoMute(keyCopy);
                RefreshAutoMutesUi();
            };

            var permBtn = new WpfButton
            {
                Content = AppLocalization.Get("tts_bl_perm_mute_btn"),
                Style = TryFindResource("ActionButtonStyle") as Style,
                Background = DangerBg,
                BorderBrush = DangerBorder,
                Foreground = DangerFg,
                Padding = new Thickness(7, 2, 7, 2),
                FontSize = 10.5
            };
            permBtn.Click += (_, _) =>
            {
                if (!_mutedUsers.Any(u => u.Equals(keyCopy, StringComparison.OrdinalIgnoreCase)))
                    _mutedUsers.Add(keyCopy);
                _spamFilter.ClearAutoMute(keyCopy);
                RefreshAutoMutesUi();
            };

            row.Children.Add(unmuteBtn);
            row.Children.Add(permBtn);
            pill.Child = row;
            wrap.Children.Add(pill);
        }

        _autoMutesPanel.Children.Add(wrap);
    }

    private void SaveAndClose()
    {
        if (int.TryParse(_cooldownBox.Text, out int cd))
            _config.UserCooldownSeconds = Math.Clamp(cd, 0, 300);
        if (int.TryParse(_dupBox.Text, out int dup))
            _config.DuplicateWindowSeconds = Math.Clamp(dup, 0, 600);
        if (int.TryParse(_autoHitsBox.Text, out int hits))
            _config.AutoMuteViolations = Math.Clamp(hits, 1, 20);
        if (int.TryParse(_autoDurBox.Text, out int dur))
            _config.AutoMuteDurationSeconds = Math.Clamp(dur, 10, 86400);

        _config.BlockedWords = [.. _blockedWords];
        _config.BlockedExactWords = [.. _exactWords];
        _config.MutedUsers = [.. _mutedUsers];

        _spamFilter.SaveConfig(_config);
        DialogResult = true;
        Close();
    }
}

