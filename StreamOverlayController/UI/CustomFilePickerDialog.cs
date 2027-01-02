namespace StreamOverlayController.UI;

internal sealed class CustomFilePickerDialog : Window
{
    private sealed class FileEntryItem
    {
        public string FullPath { get; set; } = "";
        public Geometry IconData { get; set; } = FileIconGeom;
        public WpfBrush IconStroke { get; set; } = FileIconBrush;
        public string DisplayName { get; set; } = "";
        public bool IsDirectory { get; set; }
    }

    private static readonly Geometry UpIconGeom = Geometry.Parse("M12 19V5M5 12l7-7 7 7");
    private static readonly Geometry DesktopIconGeom = Geometry.Parse("M2 3h20v14H2zM8 21h8M12 17v4");
    private static readonly Geometry DownloadsIconGeom = Geometry.Parse("M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3");
    private static readonly Geometry DocsIconGeom = Geometry.Parse("M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6M16 13H8M16 17H8M10 9H8");
    private static readonly Geometry PicturesIconGeom = Geometry.Parse("M3 3h18v18H3zM8.5 8.5a1.5 1.5 0 1 0 0 .01M21 15l-5-5L5 21");
    private static readonly Geometry MusicIconGeom = Geometry.Parse("M9 18V5l12-2v13M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0zM21 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0z");
    private static readonly Geometry FolderIconGeom = Geometry.Parse("M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z");
    private static readonly Geometry FileIconGeom = Geometry.Parse("M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6");
    private static readonly WpfBrush FolderIconBrush = UiHelpers.CreateFrozenBrush(203, 213, 225);
    private static readonly WpfBrush FileIconBrush = UiHelpers.CreateFrozenBrush(148, 163, 184);

    private readonly string[] _allowedExtensions;
    private readonly WpfComboBox _driveCombo;
    private readonly WpfTextBox _pathBox;
    private readonly WpfListBox _fileList;
    private readonly WpfTextBox _selectedNameBox;
    private string _currentDir;

    public string SelectedFilePath { get; private set; } = "";

    private CustomFilePickerDialog(string title, string[] allowedExtensions, string initialDir)
    {
        Title = title;
        Width = 740;
        Height = 490;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(WpfColor.FromRgb(11, 18, 32));
        Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252));

        _allowedExtensions = allowedExtensions
            .Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : "." + e.ToLowerInvariant())
            .ToArray();

        _currentDir = Directory.Exists(initialDir)
            ? initialDir
            : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        var outerBorder = new Border
        {
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(WpfColor.FromRgb(11, 18, 32)),
            Padding = new Thickness(16)
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Fejléc
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };

        var closeBtn = CreateRoundedButton("✕", "#1E293B", "#334155", 8);
        closeBtn.Width = 32;
        closeBtn.Height = 28;
        closeBtn.Padding = new Thickness(0);
        closeBtn.Click += (_, _) => { DialogResult = false; Close(); };
        DockPanel.SetDock(closeBtn, Dock.Right);

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 15.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(closeBtn);
        header.Children.Add(titleBlock);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Navigációs sáv
        var navPanel = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var upContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        upContent.Children.Add(new WpfPath
        {
            Data = UpIconGeom,
            Stroke = UiHelpers.CreateFrozenBrush(248, 250, 252),
            StrokeThickness = 1.7,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 12,
            Height = 12,
            Stretch = Stretch.Uniform,
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        upContent.Children.Add(new TextBlock
        {
            Text = AppLocalization.Get("picker_up"),
            Foreground = UiHelpers.CreateFrozenBrush(248, 250, 252),
            VerticalAlignment = VerticalAlignment.Center
        });
        var upBtn = CreateRoundedButton(upContent, "#1E293B", "#334155", 8);
        upBtn.Margin = new Thickness(0, 0, 6, 0);
        upBtn.Click += (_, _) =>
        {
            var parent = Directory.GetParent(_currentDir);
            if (parent?.Exists == true)
                NavigateTo(parent.FullName);
        };
        DockPanel.SetDock(upBtn, Dock.Left);

        _driveCombo = CreateDarkDriveComboBox();
        _driveCombo.Width = 84;
        _driveCombo.Margin = new Thickness(0, 0, 6, 0);
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
            _driveCombo.Items.Add(drive.Name);
        _driveCombo.SelectionChanged += (_, _) =>
        {
            if (_driveCombo.SelectedItem is string drv && Directory.Exists(drv))
                NavigateTo(drv);
        };
        DockPanel.SetDock(_driveCombo, Dock.Left);

        _pathBox = CreateRoundedTextBox(isReadOnly: true, margin: new Thickness(0));
        _pathBox.Foreground = new SolidColorBrush(WpfColor.FromRgb(203, 213, 225));
        navPanel.Children.Add(upBtn);
        navPanel.Children.Add(_driveCombo);
        navPanel.Children.Add(_pathBox);
        Grid.SetRow(navPanel, 1);
        root.Children.Add(navPanel);

        // Középső rész: bal oldalt gyorshelyek, jobb oldalt fájllista
        var midGrid = new Grid();
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var placesStack = new StackPanel();
        AddQuickPlace(placesStack, DesktopIconGeom, AppLocalization.Get("picker_desktop"), Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
        AddQuickPlace(placesStack, DownloadsIconGeom, AppLocalization.Get("picker_downloads"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        AddQuickPlace(placesStack, DocsIconGeom, AppLocalization.Get("picker_documents"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        AddQuickPlace(placesStack, PicturesIconGeom, AppLocalization.Get("picker_pictures"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        AddQuickPlace(placesStack, MusicIconGeom, AppLocalization.Get("picker_music"), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));

        var placesBorder = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(6),
            Child = placesStack
        };
        Grid.SetColumn(placesBorder, 0);
        midGrid.Children.Add(placesBorder);

        var listBorder = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4, 4, 2, 4)
        };

        _fileList = new WpfListBox
        {
            Background = WpfBrushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = WpfBrushes.White,
            Template = BuildDiscordScrollListBoxTemplate()
        };

        var factory = new FrameworkElementFactory(typeof(StackPanel));
        factory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        factory.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 4, 6, 4));
        factory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var iconBox = new FrameworkElementFactory(typeof(Border));
        iconBox.SetValue(FrameworkElement.WidthProperty, 22.0);
        iconBox.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        iconBox.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var iconFactory = new FrameworkElementFactory(typeof(WpfPath));
        iconFactory.SetBinding(WpfPath.DataProperty, new WpfBinding(nameof(FileEntryItem.IconData)));
        iconFactory.SetBinding(WpfPath.StrokeProperty, new WpfBinding(nameof(FileEntryItem.IconStroke)));
        iconFactory.SetValue(WpfPath.StrokeThicknessProperty, 1.6);
        iconFactory.SetValue(WpfPath.StrokeLineJoinProperty, PenLineJoin.Round);
        iconFactory.SetValue(WpfPath.StrokeStartLineCapProperty, PenLineCap.Round);
        iconFactory.SetValue(WpfPath.StrokeEndLineCapProperty, PenLineCap.Round);
        iconFactory.SetValue(FrameworkElement.WidthProperty, 14.0);
        iconFactory.SetValue(FrameworkElement.HeightProperty, 14.0);
        iconFactory.SetValue(WpfPath.StretchProperty, Stretch.Uniform);
        iconFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        iconFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        iconBox.AppendChild(iconFactory);

        var nameFactory = new FrameworkElementFactory(typeof(TextBlock));
        nameFactory.SetBinding(TextBlock.TextProperty, new WpfBinding(nameof(FileEntryItem.DisplayName)));
        nameFactory.SetValue(TextBlock.FontSizeProperty, 13.0);
        nameFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        nameFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        factory.AppendChild(iconBox);
        factory.AppendChild(nameFactory);
        _fileList.ItemTemplate = new DataTemplate { VisualTree = factory };

        _fileList.SelectionChanged += (_, _) =>
        {
            if (_fileList.SelectedItem is FileEntryItem item && !item.IsDirectory)
            {
                SelectedFilePath = item.FullPath;
                _selectedNameBox!.Text = Path.GetFileName(item.FullPath) ?? "";
            }
        };
        _fileList.MouseDoubleClick += (_, _) =>
        {
            if (_fileList.SelectedItem is FileEntryItem item)
            {
                if (item.IsDirectory)
                {
                    NavigateTo(item.FullPath);
                }
                else
                {
                    SelectedFilePath = item.FullPath;
                    DialogResult = true;
                    Close();
                }
            }
        };

        listBorder.Child = _fileList;
        Grid.SetColumn(listBorder, 2);
        midGrid.Children.Add(listBorder);

        Grid.SetRow(midGrid, 2);
        root.Children.Add(midGrid);

        // Alsó sáv
        var bottomPanel = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var cancelBtn = CreateRoundedButton(AppLocalization.Get("btn_cancel"), "#1E293B", "#334155", 8);
        cancelBtn.Click += (_, _) => { DialogResult = false; Close(); };
        DockPanel.SetDock(cancelBtn, Dock.Right);

        var openBtn = CreateRoundedButton(AppLocalization.Get("picker_select"), "#166534", "#22864B", 8);
        openBtn.Margin = new Thickness(0, 0, 8, 0);
        openBtn.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(SelectedFilePath) && File.Exists(SelectedFilePath))
            {
                DialogResult = true;
                Close();
            }
        };
        DockPanel.SetDock(openBtn, Dock.Right);

        _selectedNameBox = CreateRoundedTextBox(isReadOnly: true, margin: new Thickness(0, 0, 10, 0));

        bottomPanel.Children.Add(cancelBtn);
        bottomPanel.Children.Add(openBtn);
        bottomPanel.Children.Add(_selectedNameBox);
        Grid.SetRow(bottomPanel, 3);
        root.Children.Add(bottomPanel);

        outerBorder.Child = root;
        Content = outerBorder;

        NavigateTo(_currentDir);
    }

    public static string? ShowPicker(Window? owner, string title, string[] allowedExtensions, string initialDir = "")
    {
        var dlg = new CustomFilePickerDialog(title, allowedExtensions, initialDir);
        if (owner is not null)
            dlg.Owner = owner;
        return dlg.ShowDialog() == true ? dlg.SelectedFilePath : null;
    }

    private void AddQuickPlace(StackPanel host, Geometry iconData, string label, string targetPath)
    {
        if (!Directory.Exists(targetPath))
            return;

        var contentGrid = new Grid();
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var glyphBlock = new WpfPath
        {
            Data = iconData,
            Stroke = FileIconBrush,
            StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 13.5,
            Height = 13.5,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(glyphBlock, 0);

        var labelBlock = new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(labelBlock, 1);

        contentGrid.Children.Add(glyphBlock);
        contentGrid.Children.Add(labelBlock);

        var btn = CreateRoundedButton(contentGrid, "Transparent", "Transparent", 7);
        btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        btn.Padding = new Thickness(6, 7, 6, 7);
        btn.Margin = new Thickness(0, 0, 0, 3);
        btn.Click += (_, _) => NavigateTo(targetPath);
        host.Children.Add(btn);
    }

    private void NavigateTo(string dir)
    {
        try
        {
            if (!Directory.Exists(dir))
                return;

            _currentDir = dir;
            _pathBox.Text = dir;

            string root = Path.GetPathRoot(dir) ?? "";
            if (!string.IsNullOrEmpty(root))
                _driveCombo.SelectedItem = root;

            var items = new List<FileEntryItem>();
            foreach (var sub in Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase))
            {
                var di = new DirectoryInfo(sub);
                if ((di.Attributes & FileAttributes.Hidden) != 0)
                    continue;
                items.Add(new FileEntryItem
                {
                    FullPath = sub,
                    IconData = FolderIconGeom,
                    IconStroke = FolderIconBrush,
                    DisplayName = di.Name,
                    IsDirectory = true
                });
            }

            foreach (var file in Directory.GetFiles(dir).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (_allowedExtensions.Length > 0 && !_allowedExtensions.Contains(ext))
                    continue;

                var fi = new FileInfo(file);
                items.Add(new FileEntryItem
                {
                    FullPath = file,
                    IconData = FileIconGeom,
                    IconStroke = FileIconBrush,
                    DisplayName = fi.Name,
                    IsDirectory = false
                });
            }

            _fileList.ItemsSource = items;
            SelectedFilePath = "";
            _selectedNameBox.Text = "";
        }
        catch
        {
        }
    }

    private static WpfTextBox CreateRoundedTextBox(bool isReadOnly, Thickness margin)
    {
        var tb = new WpfTextBox
        {
            IsReadOnly = isReadOnly,
            Margin = margin,
            Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            Foreground = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = VerticalAlignment.Center
        };

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));

        var scrollViewer = new FrameworkElementFactory(typeof(ScrollViewer));
        scrollViewer.SetValue(FrameworkElement.NameProperty, "PART_ContentHost");
        scrollViewer.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        border.AppendChild(scrollViewer);
        tb.Template = new ControlTemplate(typeof(WpfTextBox)) { VisualTree = border };
        return tb;
    }

    private static WpfComboBox CreateDarkDriveComboBox()
    {
        var combo = new WpfComboBox
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            FontSize = 12.5
        };

        var itemContainerStyle = new Style(typeof(ComboBoxItem));
        itemContainerStyle.Setters.Add(new Setter(WpfControl.BackgroundProperty, new SolidColorBrush(WpfColor.FromRgb(15, 23, 42))));
        itemContainerStyle.Setters.Add(new Setter(WpfControl.ForegroundProperty, new SolidColorBrush(WpfColor.FromRgb(248, 250, 252))));
        itemContainerStyle.Setters.Add(new Setter(WpfControl.PaddingProperty, new Thickness(10, 6, 10, 6)));
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(WpfControl.BackgroundProperty, new SolidColorBrush(WpfColor.FromRgb(30, 41, 59))));
        itemContainerStyle.Triggers.Add(hoverTrigger);
        combo.ItemContainerStyle = itemContainerStyle;

        var grid = new FrameworkElementFactory(typeof(Grid));

        var toggle = new FrameworkElementFactory(typeof(ToggleButton));
        toggle.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
        toggle.SetBinding(ToggleButton.IsCheckedProperty, new WpfBinding("IsDropDownOpen")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent),
            Mode = System.Windows.Data.BindingMode.TwoWay
        });

        var toggleBorder = new FrameworkElementFactory(typeof(Border));
        toggleBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)));
        toggleBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)));
        toggleBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        toggleBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));

        var dock = new FrameworkElementFactory(typeof(DockPanel));
        dock.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 5, 10, 5));

        var arrow = new FrameworkElementFactory(typeof(WpfPath));
        arrow.SetValue(DockPanel.DockProperty, Dock.Right);
        arrow.SetValue(WpfPath.DataProperty, Geometry.Parse("M 0 0 L 4 4 L 8 0"));
        arrow.SetValue(WpfPath.StrokeProperty, new SolidColorBrush(WpfColor.FromRgb(203, 213, 225)));
        arrow.SetValue(WpfPath.StrokeThicknessProperty, 1.5);
        arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        label.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)));
        label.SetBinding(TextBlock.TextProperty, new WpfBinding("SelectedItem")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpfComboBox), 1),
            TargetNullValue = ""
        });

        dock.AppendChild(arrow);
        dock.AppendChild(label);
        toggleBorder.AppendChild(dock);

        toggle.SetValue(WpfControl.TemplateProperty, new ControlTemplate(typeof(ToggleButton))
        {
            VisualTree = toggleBorder
        });

        var popup = new FrameworkElementFactory(typeof(Popup));
        popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
        popup.SetValue(Popup.AllowsTransparencyProperty, true);
        popup.SetBinding(Popup.IsOpenProperty, new WpfBinding("IsDropDownOpen")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent),
            Mode = System.Windows.Data.BindingMode.TwoWay
        });
        popup.SetBinding(FrameworkElement.MinWidthProperty, new WpfBinding("ActualWidth")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });

        var popBorder = new FrameworkElementFactory(typeof(Border));
        popBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)));
        popBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(WpfColor.FromRgb(56, 189, 248)));
        popBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        popBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        popBorder.SetValue(Border.MarginProperty, new Thickness(0, 4, 0, 0));
        popBorder.SetValue(Border.PaddingProperty, new Thickness(3));

        var itemsHost = new FrameworkElementFactory(typeof(ItemsPresenter));
        popBorder.AppendChild(itemsHost);
        popup.AppendChild(popBorder);

        grid.AppendChild(toggle);
        grid.AppendChild(popup);

        combo.Template = new ControlTemplate(typeof(WpfComboBox)) { VisualTree = grid };
        return combo;
    }

    private static ControlTemplate BuildDiscordScrollListBoxTemplate()
    {
        var discordSbStyle = System.Windows.Application.Current?.TryFindResource("DiscordScrollBarStyle") as Style;

        var svTemplate = new ControlTemplate(typeof(ScrollViewer));
        var svGrid = new FrameworkElementFactory(typeof(Grid));

        var col0 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
        svGrid.AppendChild(col0);
        svGrid.AppendChild(col1);

        var content = new FrameworkElementFactory(typeof(ScrollContentPresenter));
        content.SetValue(Grid.ColumnProperty, 0);

        var vScroll = new FrameworkElementFactory(typeof(WpfScrollBar));
        vScroll.SetValue(Grid.ColumnProperty, 1);
        vScroll.SetValue(WpfScrollBar.OrientationProperty, Orientation.Vertical);
        if (discordSbStyle is not null)
            vScroll.SetValue(FrameworkElement.StyleProperty, discordSbStyle);
        vScroll.SetBinding(RangeBase.MinimumProperty, new WpfBinding("VerticalOffset") { Mode = System.Windows.Data.BindingMode.OneWay, RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        vScroll.SetBinding(RangeBase.MaximumProperty, new WpfBinding("ScrollableHeight") { Mode = System.Windows.Data.BindingMode.OneWay, RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        vScroll.SetBinding(RangeBase.ValueProperty, new WpfBinding("VerticalOffset") { Mode = System.Windows.Data.BindingMode.OneWay, RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        vScroll.SetBinding(UIElement.VisibilityProperty, new WpfBinding("ComputedVerticalScrollBarVisibility") { Mode = System.Windows.Data.BindingMode.OneWay, RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

        svGrid.AppendChild(content);
        svGrid.AppendChild(vScroll);
        svTemplate.VisualTree = svGrid;

        var scrollViewer = new FrameworkElementFactory(typeof(ScrollViewer));
        scrollViewer.SetValue(FrameworkElement.FocusableProperty, false);
        scrollViewer.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        scrollViewer.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        scrollViewer.SetValue(WpfControl.TemplateProperty, svTemplate);

        var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
        scrollViewer.AppendChild(itemsPresenter);

        return new ControlTemplate(typeof(WpfListBox)) { VisualTree = scrollViewer };
    }

    private static WpfButton CreateRoundedButton(object content, string bgHex, string borderHex, double cornerRadius)
    {
        WpfBrush bg = bgHex == "Transparent"
            ? WpfBrushes.Transparent
            : new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(bgHex));
        WpfBrush border = borderHex == "Transparent"
            ? WpfBrushes.Transparent
            : new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(borderHex));

        var btn = new WpfButton
        {
            Content = content,
            Background = bg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            Padding = new Thickness(12, 6, 12, 6),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var b = new FrameworkElementFactory(typeof(Border));
        b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        b.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
        b.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
        b.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
        b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(WpfControl.HorizontalContentAlignmentProperty));
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(WpfControl.VerticalContentAlignmentProperty));

        b.AppendChild(cp);
        btn.Template = new ControlTemplate(typeof(WpfButton)) { VisualTree = b };
        return btn;
    }
}