namespace StreamOverlayController.UI;

internal sealed class TtsDictionaryDialog : Window
{
    private sealed record DictEntry(string Key, string Value);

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

    private readonly LiveEngine _engine;
    private readonly Dictionary<string, string> _entries;
    private readonly ObservableCollection<DictEntry> _visibleEntries = [];

    private readonly WpfTextBox _searchBox;
    private readonly WpfTextBox _keyBox;
    private readonly WpfTextBox _valBox;
    private readonly TextBlock _countText;

    public TtsDictionaryDialog(Window owner, LiveEngine engine)
    {
        Owner = owner;
        _engine = engine;
        _entries = TtsTextProcessor.LoadEditableDictionary();

        Title = AppLocalization.Get("tts_dict_title");
        Width = 740;
        Height = 580;
        MinWidth = 600;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = OuterBg;
        Foreground = TextPrimary;

        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Add/edit row
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

        var searchHost = new Grid { Margin = new Thickness(0, 0, 0, 10) };

        _searchBox = new WpfTextBox
        {
            Height = 32,
            Padding = new Thickness(32, 0, 10, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = AppLocalization.Get("tts_dict_search_placeholder")
        };

        var searchIcon = new WpfPath
        {
            Data = Geometry.Parse("M 6,1 A 5,5 0 1 1 5.999,1 M 9.8,9.8 L 13,13"),
            Width = 14,
            Height = 14,
            Stroke = TextMuted,
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(11, 0, 0, 0),
            IsHitTestVisible = false
        };

        var searchPlaceholder = new TextBlock
        {
            Text = AppLocalization.Get("tts_dict_search_placeholder"),
            Foreground = TextMuted,
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(34, 0, 10, 0),
            IsHitTestVisible = false
        };

        _searchBox.TextChanged += (_, _) =>
        {
            searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
            RefreshVisibleList();
        };

        searchHost.Children.Add(_searchBox);
        searchHost.Children.Add(searchIcon);
        searchHost.Children.Add(searchPlaceholder);
        Grid.SetRow(searchHost, 0);
        rootGrid.Children.Add(searchHost);

        // Add/edit card
        var editCard = new Border
        {
            Background = CardBg,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var editGrid = new Grid();
        editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var keyCol = new StackPanel();
        keyCol.Children.Add(new TextBlock { Text = AppLocalization.Get("tts_dict_key_label"), FontSize = 11, Foreground = TextMuted, Margin = new Thickness(0, 0, 0, 3) });
        _keyBox = new WpfTextBox { Height = 30, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        keyCol.Children.Add(_keyBox);
        Grid.SetColumn(keyCol, 0);
        editGrid.Children.Add(keyCol);

        var valCol = new StackPanel();
        valCol.Children.Add(new TextBlock { Text = AppLocalization.Get("tts_dict_val_label"), FontSize = 11, Foreground = TextMuted, Margin = new Thickness(0, 0, 0, 3) });
        _valBox = new WpfTextBox { Height = 30, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        valCol.Children.Add(_valBox);
        Grid.SetColumn(valCol, 2);
        editGrid.Children.Add(valCol);

        var testBtn = new WpfButton
        {
            Content = "▶",
            ToolTip = AppLocalization.Get("tts_dict_test_tip"),
            Style = TryFindResource("MiniIconButtonStyle") as Style,
            Width = 30,
            Height = 30,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        testBtn.Click += (_, _) => SpeakPreview(_valBox.Text);
        Grid.SetColumn(testBtn, 3);
        editGrid.Children.Add(testBtn);

        var addBtn = new WpfButton
        {
            Content = AppLocalization.Get("tts_dict_add_btn"),
            Style = TryFindResource("ActionButtonStyle") as Style,
            Height = 30,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        addBtn.Click += (_, _) => AddOrUpdateEntry();
        _keyBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { AddOrUpdateEntry(); e.Handled = true; } };
        _valBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { AddOrUpdateEntry(); e.Handled = true; } };
        Grid.SetColumn(addBtn, 4);
        editGrid.Children.Add(addBtn);

        editCard.Child = editGrid;
        Grid.SetRow(editCard, 1);
        rootGrid.Children.Add(editCard);

        // Entries list
        var listCard = new Border
        {
            Background = CardBg,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 12)
        };

        var itemsList = new ItemsControl { ItemsSource = _visibleEntries };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Style = TryFindResource("DiscordScrollViewerStyle") as Style,
            Content = itemsList
        };

        itemsList.ItemTemplate = BuildRowTemplate();
        listCard.Child = scroller;
        Grid.SetRow(listCard, 2);
        rootGrid.Children.Add(listCard);

        // Footer
        var footer = new DockPanel();
        _countText = new TextBlock
        {
            FontSize = 12,
            Foreground = TextMuted,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(_countText, Dock.Left);
        footer.Children.Add(_countText);

        var btns = new StackPanel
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
            Content = AppLocalization.Get("tts_dict_save_btn"),
            Style = TryFindResource("ActionButtonStyle") as Style,
            Background = SaveBg,
            BorderBrush = SaveBorder,
            Foreground = WpfBrushes.White,
            Padding = new Thickness(16, 6, 16, 6)
        };
        saveBtn.Click += (_, _) =>
        {
            TtsTextProcessor.SaveDictionary(_entries);
            DialogResult = true;
            Close();
        };

        btns.Children.Add(cancelBtn);
        btns.Children.Add(saveBtn);
        footer.Children.Add(btns);
        Grid.SetRow(footer, 3);
        rootGrid.Children.Add(footer);

        Content = UiHelpers.CreateDarkDialogShell(this, AppLocalization.Get("tts_dict_title"), rootGrid);

        RefreshVisibleList();
    }

    private DataTemplate BuildRowTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, OuterBg);
        border.SetValue(Border.BorderBrushProperty, BorderSubtle);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetValue(Border.PaddingProperty, new Thickness(10, 5, 6, 5));
        border.SetValue(Border.MarginProperty, new Thickness(0, 0, 0, 5));
        border.SetValue(FrameworkElement.CursorProperty, WpfCursors.Hand);
        border.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler((sender, _) =>
        {
            if (sender is FrameworkElement { DataContext: DictEntry entry })
            {
                _keyBox.Text = entry.Key;
                _valBox.Text = entry.Value;
            }
        }));

        var grid = new FrameworkElementFactory(typeof(Grid));
        var col0 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(26));
        var col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col2.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        var col3 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col3.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
        var col4 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col4.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
        grid.AppendChild(col0);
        grid.AppendChild(col1);
        grid.AppendChild(col2);
        grid.AppendChild(col3);
        grid.AppendChild(col4);

        var keyTb = new FrameworkElementFactory(typeof(TextBlock));
        keyTb.SetBinding(TextBlock.TextProperty, new WpfBinding(nameof(DictEntry.Key)));
        keyTb.SetValue(TextBlock.ForegroundProperty, AccentBrush);
        keyTb.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        keyTb.SetValue(TextBlock.FontSizeProperty, 12.5);
        keyTb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        keyTb.SetValue(Grid.ColumnProperty, 0);

        var arrowTb = new FrameworkElementFactory(typeof(TextBlock));
        arrowTb.SetValue(TextBlock.TextProperty, "→");
        arrowTb.SetValue(TextBlock.ForegroundProperty, TextMuted);
        arrowTb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        arrowTb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        arrowTb.SetValue(Grid.ColumnProperty, 1);

        var valTb = new FrameworkElementFactory(typeof(TextBlock));
        valTb.SetBinding(TextBlock.TextProperty, new WpfBinding(nameof(DictEntry.Value)));
        valTb.SetValue(TextBlock.ForegroundProperty, TextPrimary);
        valTb.SetValue(TextBlock.FontSizeProperty, 12.5);
        valTb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        valTb.SetValue(Grid.ColumnProperty, 2);

        var miniStyle = TryFindResource("MiniIconButtonStyle") as Style;

        var playBtn = new FrameworkElementFactory(typeof(WpfButton));
        playBtn.SetValue(ContentControl.ContentProperty, "▶");
        playBtn.SetValue(FrameworkElement.ToolTipProperty, AppLocalization.Get("tts_dict_test_tip"));
        playBtn.SetValue(FrameworkElement.WidthProperty, 24.0);
        playBtn.SetValue(FrameworkElement.HeightProperty, 24.0);
        playBtn.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 0, 4, 0));
        if (miniStyle is not null)
            playBtn.SetValue(FrameworkElement.StyleProperty, miniStyle);
        playBtn.SetValue(Grid.ColumnProperty, 3);
        playBtn.AddHandler(WpfButton.ClickEvent, new RoutedEventHandler((sender, e) =>
        {
            e.Handled = true;
            if (sender is FrameworkElement { DataContext: DictEntry entry })
                SpeakPreview(entry.Value);
        }));

        var delBtn = new FrameworkElementFactory(typeof(WpfButton));
        delBtn.SetValue(ContentControl.ContentProperty, "✕");
        delBtn.SetValue(FrameworkElement.ToolTipProperty, AppLocalization.Get("tts_dict_remove_tip"));
        delBtn.SetValue(FrameworkElement.WidthProperty, 24.0);
        delBtn.SetValue(FrameworkElement.HeightProperty, 24.0);
        delBtn.SetValue(WpfControl.BackgroundProperty, DangerBg);
        delBtn.SetValue(WpfControl.BorderBrushProperty, DangerBorder);
        delBtn.SetValue(WpfControl.ForegroundProperty, DangerFg);
        if (miniStyle is not null)
            delBtn.SetValue(FrameworkElement.StyleProperty, miniStyle);
        delBtn.SetValue(Grid.ColumnProperty, 4);
        delBtn.AddHandler(WpfButton.ClickEvent, new RoutedEventHandler((sender, e) =>
        {
            e.Handled = true;
            if (sender is FrameworkElement { DataContext: DictEntry entry })
            {
                _entries.Remove(entry.Key);
                RefreshVisibleList();
            }
        }));

        grid.AppendChild(keyTb);
        grid.AppendChild(arrowTb);
        grid.AppendChild(valTb);
        grid.AppendChild(playBtn);
        grid.AppendChild(delBtn);
        border.AppendChild(grid);
        return new DataTemplate { VisualTree = border };
    }

    private void AddOrUpdateEntry()
    {
        string key = (_keyBox.Text ?? "").Trim();
        string val = (_valBox.Text ?? "").Trim();
        if (key.Length == 0 || val.Length == 0)
            return;

        _entries[key] = val;
        _keyBox.Text = "";
        _valBox.Text = "";
        RefreshVisibleList();
    }

    private void RefreshVisibleList()
    {
        string query = (_searchBox.Text ?? "").Trim();
        _visibleEntries.Clear();

        foreach (var kv in _entries.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (query.Length == 0 ||
                kv.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                kv.Value.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                _visibleEntries.Add(new DictEntry(kv.Key, kv.Value));
            }
        }

        _countText.Text = AppLocalization.Format("tts_dict_count_fmt", _visibleEntries.Count, _entries.Count);
    }

    private void SpeakPreview(string? text)
    {
        string clean = (text ?? "").Trim();
        if (clean.Length == 0)
            return;

        _engine.EnqueueChatMessage(AppLocalization.Get("test_viewer_name"), clean, isTest: true);
    }
}

