namespace StreamOverlayController;

public partial class MainWindow
{
    private string _canvasDragMode = "";
    private string _canvasDragKey = "";
    private string _canvasResizeCorner = "";
    private WpfPoint _canvasDragStartPt;
    private double _canvasDragStartLeft;
    private double _canvasDragStartTop;
    private double _canvasDragStartScale = 1.0;
    private double _canvasDragStartWidth;
    private double _canvasDragStartHeight;
    private readonly ObservableCollection<SourceLayerViewModel> _sourceLayers = [];
    private string? _draggingSourceKey;
    private WpfPoint _sourceDragStartPoint;
    private bool _isDraggingSourceRow;
    private bool _canvasTestActive;
    private bool _isCanvasLiveMode;
    private string _canvasTestAlertMode = "gift"; // "gift" | "follow" | "like"
    private string _canvasTestAlertUser = "TesztAjándékozó1";
    private string _canvasTestGiftName = "Rózsa";
    private int _canvasTestGiftStreak;
    private BitmapImage? _canvasTestGiftImage;
    private BitmapImage? _canvasGiftBoxBitmap;
    private BitmapImage? _canvasFollowIconBitmap;
    private BitmapImage? _canvasLikeIconBitmap;
    private double _lastAlertBoxWidth;

    private void InitializeEnhancedFeatures()
    {
        if (SourcesItemsControl is not null)
            SourcesItemsControl.ItemsSource = _sourceLayers;

        if (DesignerAlertBox is not null)
        {
            DesignerAlertBox.SizeChanged += DesignerAlertBox_SizeChanged;
        }

        SetupCanvasPreviewAnimations();
        RefreshSourcesList();
        _engine.LeaderboardsUpdated += (topCoins, topLikes, totalLikes) =>
        {
            Dispatcher.BeginInvoke(() => UpdateCanvasLeaderboards(topCoins, topLikes));
        };
    }

    private void DesignerAlertBox_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DesignerAlertBox is null || !_activeBoxes.TryGetValue("alert", out var alertBox))
            return;

        if (_canvasDragMode == "move" || _canvasDragMode == "resize")
        {
            _lastAlertBoxWidth = e.NewSize.Width;
            return;
        }

        if (_lastAlertBoxWidth > 1 && e.NewSize.Width > 1 && Math.Abs(e.NewSize.Width - _lastAlertBoxWidth) > 0.5)
        {
            double deltaW = (e.NewSize.Width - _lastAlertBoxWidth) * alertBox.Scale;
            alertBox.Left = Math.Round(alertBox.Left - (deltaW / 2.0), 1);
            Canvas.SetLeft(DesignerAlertBox, alertBox.Left);
        }

        _lastAlertBoxWidth = e.NewSize.Width;
    }
    private void SetupCanvasPreviewAnimations()
    {
        try
        {
            BitmapImage? coinBmp = UiHelpers.LoadAssetBitmap("coin.png");

            var spinAnim = new DoubleAnimation
            {
                From = 1.0,
                To = -1.0,
                Duration = TimeSpan.FromMilliseconds(950),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever
            };

            if (DesignerCoinsBox is not null)
            {
                foreach (var img in UiHelpers.FindVisualChildren<WpfImage>(DesignerCoinsBox))
                {
                    if (coinBmp is not null)
                        img.Source = coinBmp;
                    img.RenderTransformOrigin = new WpfPoint(0.5, 0.5);
                    var st = new ScaleTransform(1, 1);
                    img.RenderTransform = st;
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, spinAnim);
                }
            }

            _canvasGiftBoxBitmap = UiHelpers.LoadAssetBitmap("gift-box.png");
            if (DesignerGiftBoxImage is not null && _canvasGiftBoxBitmap is not null)
                DesignerGiftBoxImage.Source = _canvasGiftBoxBitmap;

            _canvasFollowIconBitmap = UiHelpers.LoadAssetBitmap("follow.png");
            _canvasLikeIconBitmap = UiHelpers.LoadAssetBitmap("like.png");

            if (DesignerGiftItemImage is not null)
            {
                var roseEntry = _giftCatalog.FirstOrDefault(g =>
                                    g.Name.Equals("Rózsa", StringComparison.OrdinalIgnoreCase) ||
                                    g.Name.Equals("Rose", StringComparison.OrdinalIgnoreCase))
                                ?? _giftCatalog.FirstOrDefault(g => g.PreviewImage is not null);

                if (roseEntry?.PreviewImage is not null)
                    DesignerGiftItemImage.Source = roseEntry.PreviewImage;
            }
        }
        catch
        {
        }
    }

    private void InitializeDefaultBoxLayouts()
    {
        _landscapeBoxes.Clear();
        _portraitBoxes.Clear();
        _activeBoxes.Clear();

        _landscapeBoxes["coins"] = new BoxLayoutItem
        {
            Left = 24,
            Top = 18,
            Scale = 0.90,
            Rotation = 0,
            ZIndex = 12,
            Visible = false,
            Locked = false,
            HeaderText = "Ajándékozók",
            FontFamily = "Montserrat",
            ColorHex = "#F59E0B",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#F59E0B",
            CardTheme = "transparent",
            UsePodiumColors = true,
            TextAlign = "left",
            ValueAlign = "right"
        };
        _landscapeBoxes["likes"] = new BoxLayoutItem
        {
            Left = 420,
            Top = 18,
            Scale = 0.90,
            Rotation = 0,
            ZIndex = 11,
            Visible = false,
            Locked = false,
            HeaderText = "Kedvelők",
            FontFamily = "Montserrat",
            ColorHex = "#EF4444",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#EF4444",
            CardTheme = "transparent",
            UsePodiumColors = true,
            TextAlign = "left",
            ValueAlign = "right"
        };
        _landscapeBoxes["alert"] = new BoxLayoutItem
        {
            Left = 175,
            Top = 260,
            Scale = 0.90,
            Rotation = 0,
            ZIndex = 20,
            Visible = false,
            Locked = false,
            FontFamily = "Montserrat",
            ColorHex = "#38BDF8",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#F59E0B",
            CardTheme = "transparent",
            TextAlign = "center",
            ValueAlign = "center"
        };
        _landscapeBoxes["frame"] = new BoxLayoutItem
        {
            Left = 0,
            Top = 0,
            Scale = 1.0,
            Rotation = 0,
            ZIndex = 5,
            Visible = false,
            Locked = false,
            FontFamily = "Montserrat",
            ColorHex = "#A855F7",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#A855F7",
            CardTheme = "transparent"
        };

        _portraitBoxes["coins"] = new BoxLayoutItem
        {
            Left = 14,
            Top = 16,
            Scale = 0.85,
            Rotation = 0,
            ZIndex = 12,
            Visible = false,
            Locked = false,
            HeaderText = "Ajándékozók",
            FontFamily = "Montserrat",
            ColorHex = "#F59E0B",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#F59E0B",
            CardTheme = "transparent",
            UsePodiumColors = true,
            TextAlign = "left",
            ValueAlign = "right"
        };
        _portraitBoxes["likes"] = new BoxLayoutItem
        {
            Left = 186,
            Top = 16,
            Scale = 0.85,
            Rotation = 0,
            ZIndex = 11,
            Visible = false,
            Locked = false,
            HeaderText = "Kedvelők",
            FontFamily = "Montserrat",
            ColorHex = "#EF4444",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#EF4444",
            CardTheme = "transparent",
            UsePodiumColors = true,
            TextAlign = "left",
            ValueAlign = "right"
        };
        _portraitBoxes["alert"] = new BoxLayoutItem
        {
            Left = 24,
            Top = 260,
            Scale = 0.82,
            Rotation = 0,
            ZIndex = 20,
            Visible = false,
            Locked = false,
            FontFamily = "Montserrat",
            ColorHex = "#38BDF8",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#F59E0B",
            CardTheme = "transparent",
            TextAlign = "center",
            ValueAlign = "center"
        };
        _portraitBoxes["frame"] = new BoxLayoutItem
        {
            Left = 0,
            Top = 0,
            Scale = 1.0,
            Rotation = 0,
            ZIndex = 5,
            Visible = false,
            Locked = false,
            FontFamily = "Montserrat",
            ColorHex = "#A855F7",
            UserColorHex = "#F8FAFC",
            ValueColorHex = "#A855F7",
            CardTheme = "transparent"
        };

        foreach (var kv in _portraitBoxes)
            _activeBoxes[kv.Key] = kv.Value.Clone();
    }

    private static BoxLayoutItem GetBoxOrDefault(Dictionary<string, BoxLayoutItem> dict, string key)
    {
        if (dict.TryGetValue(key, out var item) && item is not null)
            return item;
        return new BoxLayoutItem();
    }

    private void SaveCurrentActiveIntoCurrentProfile()
    {
        var target = _isPortraitMode ? _portraitBoxes : _landscapeBoxes;
        foreach (var kv in _activeBoxes)
            target[kv.Key] = kv.Value.Clone();
    }

    private void ActivateLayoutProfile(bool portrait)
    {
        _isPortraitMode = portrait;
        var source = portrait ? _portraitBoxes : _landscapeBoxes;

        foreach (var key in new[] { "coins", "likes", "alert", "frame" })
            _activeBoxes[key] = GetBoxOrDefault(source, key).Clone();

        double w = portrait ? 360 : 640;
        double h = portrait ? 640 : 360;

        if (OverlayDesignerCanvas is not null)
        {
            OverlayDesignerCanvas.Width = w;
            OverlayDesignerCanvas.Height = h;
        }
        if (DesignerCanvasFrame is not null)
        {
            DesignerCanvasFrame.Width = w + 2;
            DesignerCanvasFrame.Height = h + 2;
        }
        if (DesignerFrameImage is not null)
        {
            DesignerFrameImage.Width = w;
            DesignerFrameImage.Height = h;
        }

        if (PortraitAspectBtn is not null && LandscapeAspectBtn is not null)
        {
            PortraitAspectBtn.Background = portrait
                ? new SolidColorBrush(WpfColor.FromRgb(30, 64, 175))
                : new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
            LandscapeAspectBtn.Background = !portrait
                ? new SolidColorBrush(WpfColor.FromRgb(30, 64, 175))
                : new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
        }

        UpdateCanvasZoom();
        ApplyAllBoxLayoutsToCanvas();
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
    }

    private void CanvasViewportGrid_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateCanvasZoom();

    private void UpdateCanvasZoom()
    {
        if (CanvasViewportGrid is null || OverlayDesignerCanvas is null || DesignerCanvasFrame is null || CanvasZoomTransform is null)
            return;

        double availW = Math.Max(140, CanvasViewportGrid.ActualWidth - 32);
        double availH = Math.Max(140, CanvasViewportGrid.ActualHeight - 32);
        double cw = Math.Max(100, OverlayDesignerCanvas.Width);
        double ch = Math.Max(100, OverlayDesignerCanvas.Height);

        double zoom = Math.Min(availW / cw, availH / ch);
        zoom = Math.Clamp(zoom, 0.35, 2.0);

        CanvasZoomTransform.ScaleX = zoom;
        CanvasZoomTransform.ScaleY = zoom;
        DesignerCanvasFrame.Width = cw * zoom + 2;
        DesignerCanvasFrame.Height = ch * zoom + 2;
    }

    private Border? GetDesignerBorder(string key) => key.ToLowerInvariant() switch
    {
        "coins" => DesignerCoinsBox,
        "likes" => DesignerLikesBox,
        "alert" => DesignerAlertBox,
        "frame" => DesignerFrameBox,
        _ => null
    };

    private Grid? GetHandlesGrid(string key) => key.ToLowerInvariant() switch
    {
        "coins" => CoinsHandles,
        "likes" => LikesHandles,
        "alert" => AlertHandles,
        "frame" => FrameHandles,
        _ => null
    };

    private void ApplyAllBoxLayoutsToCanvas()
    {
        foreach (var key in new[] { "coins", "likes", "alert", "frame" })
            ApplyBoxLayoutToCanvas(key);
    }

    private UIElement? GetDesignerContentElement(string key) => key.ToLowerInvariant() switch
    {
        "coins" => DesignerCoinsContent,
        "likes" => DesignerLikesContent,
        "alert" => DesignerAlertContent,
        "frame" => DesignerFrameImage,
        _ => null
    };

    private UIElement? GetHiddenOutlineElement(string key) => key.ToLowerInvariant() switch
    {
        "coins" => CoinsHiddenOutline,
        "likes" => LikesHiddenOutline,
        "alert" => AlertHiddenOutline,
        "frame" => FrameHiddenOutline,
        _ => null
    };

    private void ApplyBoxLayoutToCanvas(string key)
    {
        if (!_activeBoxes.TryGetValue(key, out var item))
            return;

        var border = GetDesignerBorder(key);
        if (border is null)
            return;

        Canvas.SetLeft(border, item.Left);
        Canvas.SetTop(border, item.Top);
        WpfPanel.SetZIndex(border, item.ZIndex);
        border.Visibility = item.Visible ? Visibility.Visible : Visibility.Collapsed;

        var contentEl = GetDesignerContentElement(key);
        if (contentEl is not null)
            contentEl.Visibility = item.Hidden ? Visibility.Hidden : Visibility.Visible;

        var hiddenOutline = GetHiddenOutlineElement(key);
        if (hiddenOutline is not null)
            hiddenOutline.Visibility = item.Hidden ? Visibility.Visible : Visibility.Collapsed;

        double s = Math.Clamp(item.Scale, 0.25, 3.0);
        if (key == "coins" && CoinsScaleTransform is not null && CoinsRotateTransform is not null)
        {
            CoinsScaleTransform.ScaleX = s;
            CoinsScaleTransform.ScaleY = s;
            CoinsRotateTransform.Angle = item.Rotation;
        }
        else if (key == "likes" && LikesScaleTransform is not null && LikesRotateTransform is not null)
        {
            LikesScaleTransform.ScaleX = s;
            LikesScaleTransform.ScaleY = s;
            LikesRotateTransform.Angle = item.Rotation;
        }
        else if (key == "alert" && AlertScaleTransform is not null && AlertRotateTransform is not null)
        {
            AlertScaleTransform.ScaleX = s;
            AlertScaleTransform.ScaleY = s;
            AlertRotateTransform.Angle = item.Rotation;
        }
        else if (key == "frame" && FrameScaleTransform is not null && FrameRotateTransform is not null)
        {
            FrameScaleTransform.ScaleX = s;
            FrameScaleTransform.ScaleY = s;
            FrameRotateTransform.Angle = item.Rotation;
        }

        bool isSelected = key.Equals(_selectedBoxKey, StringComparison.OrdinalIgnoreCase);
        if (item.Hidden)
        {
            border.Background = new SolidColorBrush(WpfColor.FromArgb(18, 148, 163, 184));
            border.BorderBrush = isSelected
                ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
                : WpfBrushes.Transparent;
            border.BorderThickness = new Thickness(1.5);
        }
        else
        {
            if (key != "frame")
                OverlaysView.ApplyCardThemeToBorder(border, item.CardTheme);

            if (isSelected)
            {
                border.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248));
                border.BorderThickness = new Thickness(1.5);
            }
        }

        var handles = GetHandlesGrid(key);
        if (handles is not null)
            handles.Visibility = isSelected && !item.Locked ? Visibility.Visible : Visibility.Collapsed;

        if (key == "coins")
        {
            var accent = UiHelpers.ParseBrushOrDefault(item.ColorHex, WpfColor.FromRgb(245, 158, 11));
            var userBrush = UiHelpers.ParseBrushOrDefault(item.UserColorHex, WpfColor.FromRgb(248, 250, 252));
            var valBrush = UiHelpers.ParseBrushOrDefault(item.ValueColorHex, WpfColor.FromRgb(245, 158, 11));

            if (DesignerCoinsHeaderText is not null)
            {
                DesignerCoinsHeaderText.Text = string.IsNullOrWhiteSpace(item.HeaderText) ? "Ajándékozók" : item.HeaderText;
                DesignerCoinsHeaderText.Foreground = accent;
            }
            if (DesignerCoinsUser1Text is not null) DesignerCoinsUser1Text.Foreground = userBrush;
            if (DesignerCoinsUser2Text is not null) DesignerCoinsUser2Text.Foreground = userBrush;
            if (DesignerCoinsUser3Text is not null) DesignerCoinsUser3Text.Foreground = userBrush;
            if (DesignerCoinsRank4Text is not null) DesignerCoinsRank4Text.Foreground = userBrush;
            if (DesignerCoinsRank5Text is not null) DesignerCoinsRank5Text.Foreground = userBrush;
            if (DesignerCoinsUser4Text is not null) DesignerCoinsUser4Text.Foreground = userBrush;
            if (DesignerCoinsUser5Text is not null) DesignerCoinsUser5Text.Foreground = userBrush;

            if (DesignerCoinsVal1Text is not null) DesignerCoinsVal1Text.Foreground = valBrush;
            if (DesignerCoinsVal2Text is not null) DesignerCoinsVal2Text.Foreground = valBrush;
            if (DesignerCoinsVal3Text is not null) DesignerCoinsVal3Text.Foreground = valBrush;
            if (DesignerCoinsVal4Text is not null) DesignerCoinsVal4Text.Foreground = valBrush;
            if (DesignerCoinsVal5Text is not null) DesignerCoinsVal5Text.Foreground = valBrush;

            UiHelpers.ApplyFontFamily(border, item.FontFamily);
        }
        else if (key == "likes")
        {
            var accent = UiHelpers.ParseBrushOrDefault(item.ColorHex, WpfColor.FromRgb(239, 68, 68));
            var userBrush = UiHelpers.ParseBrushOrDefault(item.UserColorHex, WpfColor.FromRgb(248, 250, 252));
            var valBrush = UiHelpers.ParseBrushOrDefault(item.ValueColorHex, WpfColor.FromRgb(239, 68, 68));

            if (DesignerLikesHeaderText is not null)
            {
                DesignerLikesHeaderText.Text = string.IsNullOrWhiteSpace(item.HeaderText) ? "Kedvelők" : item.HeaderText;
                DesignerLikesHeaderText.Foreground = accent;
            }
            if (DesignerLikesUser1Text is not null) DesignerLikesUser1Text.Foreground = userBrush;
            if (DesignerLikesUser2Text is not null) DesignerLikesUser2Text.Foreground = userBrush;
            if (DesignerLikesUser3Text is not null) DesignerLikesUser3Text.Foreground = userBrush;
            if (DesignerLikesRank4Text is not null) DesignerLikesRank4Text.Foreground = userBrush;
            if (DesignerLikesRank5Text is not null) DesignerLikesRank5Text.Foreground = userBrush;
            if (DesignerLikesUser4Text is not null) DesignerLikesUser4Text.Foreground = userBrush;
            if (DesignerLikesUser5Text is not null) DesignerLikesUser5Text.Foreground = userBrush;

            if (DesignerLikesVal1Text is not null) DesignerLikesVal1Text.Foreground = valBrush;
            if (DesignerLikesVal2Text is not null) DesignerLikesVal2Text.Foreground = valBrush;
            if (DesignerLikesVal3Text is not null) DesignerLikesVal3Text.Foreground = valBrush;
            if (DesignerLikesVal4Text is not null) DesignerLikesVal4Text.Foreground = valBrush;
            if (DesignerLikesVal5Text is not null) DesignerLikesVal5Text.Foreground = valBrush;

            UiHelpers.ApplyFontFamily(border, item.FontFamily);
        }
        else if (key == "alert")
        {
            var userBrush = UiHelpers.ParseBrushOrDefault(item.ColorHex, WpfColor.FromRgb(56, 189, 248));
            var bodyBrush = UiHelpers.ParseBrushOrDefault(item.UserColorHex, WpfColor.FromRgb(248, 250, 252));

            if (DesignerAlertPrefixText is not null) DesignerAlertPrefixText.Foreground = userBrush;
            if (DesignerAlertSuffixText is not null) DesignerAlertSuffixText.Foreground = bodyBrush;

            UiHelpers.ApplyFontFamily(border, item.FontFamily);
        }
    }

    private void SelectDesignerBox(string key)
    {
        if (!_activeBoxes.ContainsKey(key))
            return;

        _selectedBoxKey = key;
        ApplyAllBoxLayoutsToCanvas();
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
    }

    private void UpdateFloatingInspectorBar()
    {
        if (FloatingInspectorBar is null)
            return;

        if (!_activeBoxes.TryGetValue(_selectedBoxKey, out var box) || !box.Visible)
        {
            FloatingInspectorBar.Visibility = Visibility.Collapsed;
            return;
        }

        FloatingInspectorBar.Visibility = Visibility.Visible;
        if (InspectorSelectedNameText is not null)
            InspectorSelectedNameText.Text = GetLayerTitle(_selectedBoxKey);
        if (InspectorLockIconPath is not null)
        {
            InspectorLockIconPath.Data = Geometry.Parse(box.Locked
                ? "M12,17A2,2 0 0,0 14,15C14,13.89 13.1,13 12,13A2,2 0 0,0 10,15A2,2 0 0,0 12,17M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V10C4,8.89 4.9,8 6,8H7V6A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18M12,3A3,3 0 0,0 9,6V8H15V6A3,3 0 0,0 12,3Z"
                : "M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6C4.89,22 4,21.1 4,20V10A2,2 0 0,1 6,8H15V6A3,3 0 0,0 12,3A3,3 0 0,0 9,6H7A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18Z");
        }
        if (InspectorHideIconPath is not null)
        {
            InspectorHideIconPath.Data = Geometry.Parse(box.Hidden
                ? "M2,5.27L3.28,4L20,20.72L18.73,22L15.65,18.92C14.5,19.3 13.28,19.5 12,19.5C7,19.5 2.73,16.39 1,12C1.69,10.24 2.79,8.69 4.19,7.46L2,5.27M12,9A3,3 0 0,1 15,12C15,12.35 14.94,12.69 14.83,13L11,9.17C11.31,9.06 11.65,9 12,9M12,4.5C17,4.5 21.27,7.61 23,12C22.18,14.08 20.79,15.88 19,17.19L17.58,15.76C18.94,14.82 20.06,13.54 20.82,12C19.17,8.64 15.76,6.5 12,6.5C10.91,6.5 9.84,6.68 8.84,7L7.3,5.47C8.74,4.85 10.33,4.5 12,4.5Z"
                : "M12,4.5C7,4.5 2.73,7.61 1,12C2.73,16.39 7,19.5 12,19.5C17,19.5 21.27,16.39 23,12C21.27,7.61 17,4.5 12,4.5M12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9Z");
            InspectorHideIconPath.Fill = box.Hidden
                ? new SolidColorBrush(WpfColor.FromRgb(239, 68, 68))
                : new SolidColorBrush(WpfColor.FromRgb(248, 250, 252));
        }
    }

    private void ClearDesignerSelection()
    {
        _selectedBoxKey = "";
        ApplyAllBoxLayoutsToCanvas();
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
    }

    private void DesignerBackground_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ClearDesignerSelection();
    }

    private void SourcesListBackground_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ClearDesignerSelection();
    }

    private void DesignerBox_MouseEnter(object sender, WpfMouseEventArgs e)
    {
        if (sender is Border border && border.Tag is string key && !key.Equals(_selectedBoxKey, StringComparison.OrdinalIgnoreCase))
            border.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(140, 56, 189, 248));
    }

    private void DesignerBox_MouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (sender is Border border && border.Tag is string key && !key.Equals(_selectedBoxKey, StringComparison.OrdinalIgnoreCase))
        {
            if (_activeBoxes.TryGetValue(key, out var item))
            {
                if (item.Hidden)
                {
                    border.Background = new SolidColorBrush(WpfColor.FromArgb(18, 148, 163, 184));
                    border.BorderBrush = WpfBrushes.Transparent;
                }
                else if (key != "frame")
                {
                    OverlaysView.ApplyCardThemeToBorder(border, item.CardTheme);
                }
                else
                {
                    border.BorderBrush = WpfBrushes.Transparent;
                }
            }
        }
    }

    private void DesignerBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (OverlayDesignerCanvas is null || sender is not Border border || border.Tag is not string key)
            return;

        SelectDesignerBox(key);
        e.Handled = true;

        if (!_activeBoxes.TryGetValue(key, out var item) || item.Locked)
            return;

        _canvasDragMode = "move";
        _canvasDragKey = key;
        _canvasDragStartPt = e.GetPosition(OverlayDesignerCanvas);
        _canvasDragStartLeft = item.Left;
        _canvasDragStartTop = item.Top;

        border.CaptureMouse();
    }

    private void ResizeHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (OverlayDesignerCanvas is null || sender is not Border handle || handle.Tag is not string key)
            return;

        var border = GetDesignerBorder(key);
        if (border is null || !_activeBoxes.TryGetValue(key, out var item) || item.Locked)
            return;

        SelectDesignerBox(key);
        e.Handled = true;

        _canvasDragMode = "resize";
        _canvasDragKey = key;
        _canvasResizeCorner = handle.Uid ?? "se";
        _canvasDragStartPt = e.GetPosition(OverlayDesignerCanvas);
        _canvasDragStartScale = item.Scale;
        _canvasDragStartLeft = item.Left;
        _canvasDragStartTop = item.Top;
        _canvasDragStartWidth = border.ActualWidth;
        _canvasDragStartHeight = border.ActualHeight;

        border.CaptureMouse();
    }

    private void DesignerBox_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (OverlayDesignerCanvas is null || string.IsNullOrEmpty(_canvasDragMode) || string.IsNullOrEmpty(_canvasDragKey))
            return;
        if (!_activeBoxes.TryGetValue(_canvasDragKey, out var item))
            return;

        var border = GetDesignerBorder(_canvasDragKey);
        if (border is null)
            return;

        var cur = e.GetPosition(OverlayDesignerCanvas);
        double dx = cur.X - _canvasDragStartPt.X;
        double dy = cur.Y - _canvasDragStartPt.Y;

        double cw = OverlayDesignerCanvas.Width;
        double ch = OverlayDesignerCanvas.Height;
        const double snapThreshold = 5.0;

        if (_canvasDragMode == "move")
        {
            double nextLeft = Math.Round(_canvasDragStartLeft + dx, 1);
            double nextTop = Math.Round(_canvasDragStartTop + dy, 1);

            double bw = Math.Max(20, border.ActualWidth) * item.Scale;
            double bh = Math.Max(20, border.ActualHeight) * item.Scale;

            var vTargets = new List<(double TargetX, double LineX)>
            {
                (cw / 2.0 - bw / 2.0, cw / 2.0)
            };

            var hTargets = new List<(double TargetY, double LineY)>
            {
                (ch / 2.0 - bh / 2.0, ch / 2.0)
            };

            foreach (var kv in _activeBoxes)
            {
                if (kv.Key.Equals(_canvasDragKey, StringComparison.OrdinalIgnoreCase) || !kv.Value.Visible)
                    continue;

                var otherBorder = GetDesignerBorder(kv.Key);
                if (otherBorder is null) continue;

                double ow = Math.Max(20, otherBorder.ActualWidth) * kv.Value.Scale;
                double oh = Math.Max(20, otherBorder.ActualHeight) * kv.Value.Scale;
                double oLeft = kv.Value.Left;
                double oRight = oLeft + ow;
                double oCenterX = oLeft + ow / 2.0;
                double oTop = kv.Value.Top;
                double oBottom = oTop + oh;
                double oCenterY = oTop + oh / 2.0;

                vTargets.Add((oLeft, oLeft));
                vTargets.Add((oRight - bw, oRight));
                vTargets.Add((oCenterX - bw / 2.0, oCenterX));

                hTargets.Add((oTop, oTop));
                hTargets.Add((oBottom - bh, oBottom));
                hTargets.Add((oCenterY - bh / 2.0, oCenterY));
            }

            double bestDistX = snapThreshold;
            double? snappedLineX = null;
            foreach (var t in vTargets)
            {
                double d = Math.Abs(nextLeft - t.TargetX);
                if (d < bestDistX)
                {
                    bestDistX = d;
                    nextLeft = Math.Round(t.TargetX, 1);
                    snappedLineX = t.LineX;
                }
            }

            double bestDistY = snapThreshold;
            double? snappedLineY = null;
            foreach (var t in hTargets)
            {
                double d = Math.Abs(nextTop - t.TargetY);
                if (d < bestDistY)
                {
                    bestDistY = d;
                    nextTop = Math.Round(t.TargetY, 1);
                    snappedLineY = t.LineY;
                }
            }

            if (SnapVerticalGuide is not null)
            {
                if (snappedLineX.HasValue)
                {
                    SnapVerticalGuide.X1 = snappedLineX.Value;
                    SnapVerticalGuide.X2 = snappedLineX.Value;
                    SnapVerticalGuide.Y1 = 0;
                    SnapVerticalGuide.Y2 = ch;
                    SnapVerticalGuide.Visibility = Visibility.Visible;
                }
                else
                {
                    SnapVerticalGuide.Visibility = Visibility.Collapsed;
                }
            }

            if (SnapHorizontalGuide is not null)
            {
                if (snappedLineY.HasValue)
                {
                    SnapHorizontalGuide.X1 = 0;
                    SnapHorizontalGuide.X2 = cw;
                    SnapHorizontalGuide.Y1 = snappedLineY.Value;
                    SnapHorizontalGuide.Y2 = snappedLineY.Value;
                    SnapHorizontalGuide.Visibility = Visibility.Visible;
                }
                else
                {
                    SnapHorizontalGuide.Visibility = Visibility.Collapsed;
                }
            }

            item.Left = nextLeft;
            item.Top = nextTop;
            ApplyBoxLayoutToCanvas(_canvasDragKey);
        }
        else if (_canvasDragMode == "resize")
        {
            double signX = _canvasResizeCorner.Contains('w') ? -1 : 1;
            double signY = _canvasResizeCorner.Contains('n') ? -1 : 1;
            double delta = (dx * signX + dy * signY) / 220.0;
            double nextScale = Math.Clamp(_canvasDragStartScale + delta, 0.25, 3.0);

            double baseW = Math.Max(20, _canvasDragStartWidth);
            double baseH = Math.Max(20, _canvasDragStartHeight);

            double startRight = _canvasDragStartLeft + baseW * _canvasDragStartScale;
            double startBottom = _canvasDragStartTop + baseH * _canvasDragStartScale;

            var xLines = new List<double> { cw / 2.0 };
            var yLines = new List<double> { ch / 2.0 };

            foreach (var kv in _activeBoxes)
            {
                if (kv.Key.Equals(_canvasDragKey, StringComparison.OrdinalIgnoreCase) || !kv.Value.Visible)
                    continue;

                var otherBorder = GetDesignerBorder(kv.Key);
                if (otherBorder is null) continue;

                double ow = Math.Max(20, otherBorder.ActualWidth) * kv.Value.Scale;
                double oh = Math.Max(20, otherBorder.ActualHeight) * kv.Value.Scale;
                double oLeft = kv.Value.Left;
                double oRight = oLeft + ow;
                double oTop = kv.Value.Top;
                double oBottom = oTop + oh;

                xLines.Add(oLeft);
                xLines.Add(oRight);
                yLines.Add(oTop);
                yLines.Add(oBottom);
            }

            double curW = baseW * nextScale;
            double curH = baseH * nextScale;
            double curLeft = _canvasResizeCorner.Contains('w') ? startRight - curW : _canvasDragStartLeft;
            double curRight = _canvasResizeCorner.Contains('w') ? startRight : _canvasDragStartLeft + curW;
            double curTop = _canvasResizeCorner.Contains('n') ? startBottom - curH : _canvasDragStartTop;
            double curBottom = _canvasResizeCorner.Contains('n') ? startBottom : _canvasDragStartTop + curH;

            double activeEdgeX = _canvasResizeCorner.Contains('w') ? curLeft : curRight;
            double activeEdgeY = _canvasResizeCorner.Contains('n') ? curTop : curBottom;

            double bestDist = snapThreshold;
            double? snappedLineX = null;
            double? snappedLineY = null;
            double snappedScale = nextScale;

            foreach (double lx in xLines)
            {
                double dist = Math.Abs(activeEdgeX - lx);
                if (dist < bestDist)
                {
                    double targetW = _canvasResizeCorner.Contains('w') ? (startRight - lx) : (lx - _canvasDragStartLeft);
                    double candidateScale = targetW / baseW;
                    if (candidateScale >= 0.25 && candidateScale <= 3.0)
                    {
                        bestDist = dist;
                        snappedScale = candidateScale;
                        snappedLineX = lx;
                        snappedLineY = null;
                    }
                }
            }

            foreach (double ly in yLines)
            {
                double dist = Math.Abs(activeEdgeY - ly);
                if (dist < bestDist)
                {
                    double targetH = _canvasResizeCorner.Contains('n') ? (startBottom - ly) : (ly - _canvasDragStartTop);
                    double candidateScale = targetH / baseH;
                    if (candidateScale >= 0.25 && candidateScale <= 3.0)
                    {
                        bestDist = dist;
                        snappedScale = candidateScale;
                        snappedLineY = ly;
                        snappedLineX = null;
                    }
                }
            }

            nextScale = Math.Round(snappedScale, 3);
            double finalW = baseW * nextScale;
            double finalH = baseH * nextScale;

            double nextLeft = _canvasResizeCorner.Contains('w')
                ? Math.Round(startRight - finalW, 1)
                : _canvasDragStartLeft;

            double nextTop = _canvasResizeCorner.Contains('n')
                ? Math.Round(startBottom - finalH, 1)
                : _canvasDragStartTop;

            if (SnapVerticalGuide is not null)
            {
                if (snappedLineX.HasValue)
                {
                    SnapVerticalGuide.X1 = snappedLineX.Value;
                    SnapVerticalGuide.X2 = snappedLineX.Value;
                    SnapVerticalGuide.Y1 = 0;
                    SnapVerticalGuide.Y2 = ch;
                    SnapVerticalGuide.Visibility = Visibility.Visible;
                }
                else
                {
                    SnapVerticalGuide.Visibility = Visibility.Collapsed;
                }
            }

            if (SnapHorizontalGuide is not null)
            {
                if (snappedLineY.HasValue)
                {
                    SnapHorizontalGuide.X1 = 0;
                    SnapHorizontalGuide.X2 = cw;
                    SnapHorizontalGuide.Y1 = snappedLineY.Value;
                    SnapHorizontalGuide.Y2 = snappedLineY.Value;
                    SnapHorizontalGuide.Visibility = Visibility.Visible;
                }
                else
                {
                    SnapHorizontalGuide.Visibility = Visibility.Collapsed;
                }
            }

            item.Scale = nextScale;
            item.Left = nextLeft;
            item.Top = nextTop;
            ApplyBoxLayoutToCanvas(_canvasDragKey);
        }
    }

    private void DesignerBox_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (string.IsNullOrEmpty(_canvasDragMode))
            return;

        if (sender is Border border)
            border.ReleaseMouseCapture();

        if (SnapVerticalGuide is not null) SnapVerticalGuide.Visibility = Visibility.Collapsed;
        if (SnapHorizontalGuide is not null) SnapHorizontalGuide.Visibility = Visibility.Collapsed;

        _canvasDragMode = "";
        _canvasDragKey = "";

        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void SetPortraitAspect_Click(object sender, RoutedEventArgs e)
    {
        if (_isPortraitMode) return;
        SaveCurrentActiveIntoCurrentProfile();
        ActivateLayoutProfile(true);
        NotifyLayoutChanged(persistToDisk: true);
        SaveLayout();
    }

    private void SetLandscapeAspect_Click(object sender, RoutedEventArgs e)
    {
        if (!_isPortraitMode) return;
        SaveCurrentActiveIntoCurrentProfile();
        ActivateLayoutProfile(false);
        NotifyLayoutChanged(persistToDisk: true);
        SaveLayout();
    }

    private void InspectorRotateLeft_Click(object sender, RoutedEventArgs e) => RotateSelectedBox(-15);
    private void InspectorRotateRight_Click(object sender, RoutedEventArgs e) => RotateSelectedBox(15);
    private void InspectorRotateReset_Click(object sender, RoutedEventArgs e) => SetSelectedBoxRotation(0);

    private void RotateSelectedBox(double delta)
    {
        if (!_activeBoxes.TryGetValue(_selectedBoxKey, out var box) || box.Locked)
            return;
        SetSelectedBoxRotation(box.Rotation + delta);
    }

    private void SetSelectedBoxRotation(double angle)
    {
        if (!_activeBoxes.TryGetValue(_selectedBoxKey, out var box) || box.Locked)
            return;

        while (angle > 180) angle -= 360;
        while (angle < -180) angle += 360;
        box.Rotation = Math.Round(angle, 1);

        ApplyBoxLayoutToCanvas(_selectedBoxKey);
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void InspectorToggleLock_Click(object sender, RoutedEventArgs e)
    {
        if (!_activeBoxes.TryGetValue(_selectedBoxKey, out var box))
            return;

        box.Locked = !box.Locked;
        ApplyBoxLayoutToCanvas(_selectedBoxKey);
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void InspectorHideSelected_Click(object sender, RoutedEventArgs e)
    {
        if (!_activeBoxes.TryGetValue(_selectedBoxKey, out var box))
            return;

        box.Hidden = !box.Hidden;
        ApplyBoxLayoutToCanvas(_selectedBoxKey);
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void OpenSelectedInGallery_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBoxKey))
            return;
        SetActiveMainPanel("overlays");
        OverlaysViewControl.OpenDrawerForModule(_selectedBoxKey);
    }

    private void ResetDesignerLayout_Click(object sender, RoutedEventArgs e)
    {
        foreach (var box in _activeBoxes.Values)
        {
            box.Visible = false;
            box.Hidden = false;
        }
        foreach (var box in _landscapeBoxes.Values)
        {
            box.Visible = false;
            box.Hidden = false;
        }
        foreach (var box in _portraitBoxes.Values)
        {
            box.Visible = false;
            box.Hidden = false;
        }

        ApplyAllBoxLayoutsToCanvas();
        RefreshSourcesList();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
        UpdateFloatingInspectorBar();
        NotifyLayoutChanged(persistToDisk: true);
        SaveLayout();
        AppendLog(AppLocalization.Get("log_canvas_cleared"));
    }

    private void SaveDesignerLayout_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged(persistToDisk: true);
        SaveLayout();
        AppendLog(AppLocalization.Get("log_canvas_saved"));
    }

    private void UploadCustomFrame_Click(object sender, RoutedEventArgs e) => UploadCustomFrame();

    private void UploadCustomFrame()
    {
        string? pickedFile = CustomFilePickerDialog.ShowPicker(
            this,
            AppLocalization.Get("picker_title_image"),
            [".png", ".jpg", ".jpeg", ".gif", ".webp"]);

        if (string.IsNullOrWhiteSpace(pickedFile))
            return;

        try
        {
            string ext = Path.GetExtension(pickedFile).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".gif" or ".webp"))
            {
                AppendLog("[Keret hiba] Nem támogatott képformátum.");
                return;
            }
            if (new FileInfo(pickedFile).Length > 25L * 1024 * 1024)
            {
                AppendLog("[Keret hiba] A kiválasztott fájl túl nagy (max. 25 MB).");
                return;
            }

            string destDir = Path.Combine(_appDataDir, "assets");
            Directory.CreateDirectory(destDir);
            string destFile = Path.Combine(destDir, Path.GetFileName(pickedFile));
            File.Copy(pickedFile, destFile, overwrite: true);

            _customFrameUrl = "/assets/" + Uri.EscapeDataString(Path.GetFileName(destFile));
            if (_activeBoxes.TryGetValue("frame", out var frameBox))
                frameBox.Visible = true;

            ApplyFrameImageFromPath(destFile);
            ApplyBoxLayoutToCanvas("frame");
            RefreshSourcesList();
            OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
            NotifyLayoutChanged(persistToDisk: true);
            SaveLayout();
        }
        catch (Exception ex)
        {
            AppendLog($"[Keret hiba] {ex.Message}");
        }
    }

    private void RemoveCustomFrame()
    {
        _customFrameUrl = "";
        if (DesignerFrameImage is not null)
            DesignerFrameImage.Source = null;
        if (_activeBoxes.TryGetValue("frame", out var frameBox))
            frameBox.Visible = false;

        ApplyBoxLayoutToCanvas("frame");
        RefreshSourcesList();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
        NotifyLayoutChanged(persistToDisk: true);
        SaveLayout();
    }

    private void RestoreFrameImageIfExists()
    {
        if (string.IsNullOrWhiteSpace(_customFrameUrl))
            return;

        string decoded = Uri.UnescapeDataString(_customFrameUrl.Trim('/'));
        string fileName = Path.GetFileName(decoded);
        if (string.IsNullOrWhiteSpace(fileName))
            return;

        string assetsRoot = Path.GetFullPath(Path.Combine(_appDataDir, "assets"));
        if (!assetsRoot.EndsWith(Path.DirectorySeparatorChar))
            assetsRoot += Path.DirectorySeparatorChar;

        string fullPath = Path.GetFullPath(Path.Combine(assetsRoot, fileName));
        if (fullPath.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
            ApplyFrameImageFromPath(fullPath);
    }

    private void ApplyFrameImageFromPath(string filePath)
    {
        if (DesignerFrameImage is null || !File.Exists(filePath))
            return;

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(filePath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            DesignerFrameImage.Source = bmp;
        }
        catch
        {
        }
    }

    // --- BAL OLDALI FORRÁSOK LISTA & DRAG-AND-DROP ---

    private void RefreshSourcesList()
    {
        if (SourcesItemsControl is null)
            return;

        var ordered = _activeBoxes
            .Where(kv => kv.Value.Visible)
            .Select(kv => new SourceLayerViewModel
            {
                Key = kv.Key,
                Title = GetLayerTitle(kv.Key),
                ZIndex = kv.Value.ZIndex,
                IsVisible = !kv.Value.Hidden,
                IsLocked = kv.Value.Locked,
                IsSelected = kv.Key.Equals(_selectedBoxKey, StringComparison.OrdinalIgnoreCase),
                IsDragPlaceholder = false
            })
            .OrderByDescending(x => x.ZIndex)
            .ToList();

        _sourceLayers.Clear();
        foreach (var item in ordered)
            _sourceLayers.Add(item);
    }

    private static string GetLayerTitle(string key) => key.ToLowerInvariant() switch
    {
        "coins" => AppLocalization.Get("mod_coins_title"),
        "likes" => AppLocalization.Get("mod_likes_title"),
        "alert" => AppLocalization.Get("mod_alert_title"),
        "frame" => AppLocalization.Get("mod_frame_title"),
        _ => key
    };

    private void SourcesSplitter_DragDelta(object sender, DragDeltaEventArgs e) => UpdateCanvasZoom();
    private void SourcesSplitter_DragCompleted(object sender, DragCompletedEventArgs e) => UpdateCanvasZoom();

    private void AddSourceMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        if (AddSourceContextMenu is not null)
        {
            AddSourceContextMenu.PlacementTarget = AddSourceMenuBtn;
            AddSourceContextMenu.IsOpen = true;
        }
    }

    private void AddSourceFromMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string key)
            return;
        if (!_activeBoxes.TryGetValue(key, out var box))
            return;

        box.Visible = true;
        box.Hidden = false;
        SelectDesignerBox(key);
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void SourceRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (SourcesListHostGrid is null || sender is not Border border || border.Tag is not string key)
            return;

        // Ha a sorban lévő gombra (beállítások, szem, lakat) kattintott a felhasználó, ne építsük újra a listát kattintás előtt
        if (e.OriginalSource is DependencyObject src)
        {
            DependencyObject? cur = src;
            while (cur is not null && cur != border)
            {
                if (cur is System.Windows.Controls.Primitives.ButtonBase)
                    return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }

        SelectDesignerBox(key);
        _draggingSourceKey = key;
        _sourceDragStartPoint = e.GetPosition(SourcesListHostGrid);
        _isDraggingSourceRow = false;
    }

    private void SourceRow_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (SourcesListHostGrid is null || e.LeftButton != MouseButtonState.Pressed || string.IsNullOrWhiteSpace(_draggingSourceKey))
            return;

        var pos = e.GetPosition(SourcesListHostGrid);
        if (!_isDraggingSourceRow)
        {
            if (Math.Abs(pos.Y - _sourceDragStartPoint.Y) < 6)
                return;

            _isDraggingSourceRow = true;

            var draggedItem = _sourceLayers.FirstOrDefault(x => x.Key.Equals(_draggingSourceKey, StringComparison.OrdinalIgnoreCase));
            if (draggedItem is not null)
            {
                int idx = _sourceLayers.IndexOf(draggedItem);
                _sourceLayers[idx] = new SourceLayerViewModel
                {
                    Key = draggedItem.Key,
                    Title = draggedItem.Title,
                    ZIndex = draggedItem.ZIndex,
                    IsVisible = draggedItem.IsVisible,
                    IsLocked = draggedItem.IsLocked,
                    IsSelected = true,
                    IsDragPlaceholder = true
                };
            }

            if (FloatingSourceGhost is not null && FloatingSourceGhostTitle is not null)
            {
                FloatingSourceGhostTitle.Text = GetLayerTitle(_draggingSourceKey);
                FloatingSourceGhost.Width = Math.Max(160, SourcesListHostGrid.ActualWidth - 4);
                FloatingSourceGhost.Visibility = Visibility.Visible;
            }
            if (sender is UIElement uie)
                uie.CaptureMouse();
        }

        if (FloatingSourceGhost is not null)
        {
            Canvas.SetLeft(FloatingSourceGhost, 2);
            Canvas.SetTop(FloatingSourceGhost, Math.Clamp(pos.Y - 16, 0, Math.Max(0, SourcesListHostGrid.ActualHeight - 34)));
        }

        int currentIdx = _sourceLayers.ToList().FindIndex(x => x.Key.Equals(_draggingSourceKey, StringComparison.OrdinalIgnoreCase));
        int targetIdx = Math.Clamp((int)(pos.Y / 38.0), 0, Math.Max(0, _sourceLayers.Count - 1));

        if (currentIdx >= 0 && targetIdx != currentIdx)
        {
            var placeholder = _sourceLayers[currentIdx];
            _sourceLayers.RemoveAt(currentIdx);
            _sourceLayers.Insert(targetIdx, placeholder);
        }
    }

    private void SourceRow_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement uie && uie.IsMouseCaptured)
            uie.ReleaseMouseCapture();

        if (FloatingSourceGhost is not null)
            FloatingSourceGhost.Visibility = Visibility.Collapsed;

        if (_isDraggingSourceRow && !string.IsNullOrWhiteSpace(_draggingSourceKey))
        {
            int z = 25;
            foreach (var vm in _sourceLayers)
            {
                if (_activeBoxes.TryGetValue(vm.Key, out var b))
                {
                    b.ZIndex = z;
                    z -= 3;
                }
            }

            ApplyAllBoxLayoutsToCanvas();
            RefreshSourcesList();
            SaveCurrentActiveIntoCurrentProfile();
            NotifyLayoutChanged();
            SaveLayout();
        }

        _draggingSourceKey = null;
        _isDraggingSourceRow = false;
    }

    private void SourceRowSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string key)
        {
            e.Handled = true;
            SetActiveMainPanel("overlays");
            OverlaysViewControl.OpenDrawerForModule(key);
        }
    }

    private void ToggleLayerVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string key || !_activeBoxes.TryGetValue(key, out var box))
            return;

        e.Handled = true;
        box.Hidden = !box.Hidden;
        ApplyBoxLayoutToCanvas(key);
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    private void ToggleLayerLock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string key || !_activeBoxes.TryGetValue(key, out var box))
            return;

        e.Handled = true;
        box.Locked = !box.Locked;
        ApplyBoxLayoutToCanvas(key);
        RefreshSourcesList();
        UpdateFloatingInspectorBar();
        SaveCurrentActiveIntoCurrentProfile();
        NotifyLayoutChanged();
        SaveLayout();
    }

    // --- VÁSZON FÖLÖTTI TARTÓS TESZT SÁV ---

    private void CanvasTestGift_Click(object sender, RoutedEventArgs e)
    {
        if (_isCanvasLiveMode)
            return;
        if (!_canvasTestActive)
        {
            _canvasTestActive = true;
            _canvasTestGiftStreak = 0;
            _engine.ResetSessionStats();
        }

        GiftCatalogEntry sample = _giftCatalog.Count > 0
            ? _giftCatalog[Random.Shared.Next(_giftCatalog.Count)]
            : new GiftCatalogEntry { Name = "Rózsa", Coins = 1 };

        string gPrefix = AppLocalization.Get("test_gifter_name");
        string[] testNames = [$"{gPrefix}1", $"{gPrefix}2", $"{gPrefix}3", $"{gPrefix}4", $"{gPrefix}5"];
        string viewer = _canvasTestGiftStreak > 0 && _canvasTestAlertMode == "gift"
            ? _canvasTestAlertUser
            : testNames[Random.Shared.Next(testNames.Length)];

        if (_canvasTestAlertMode == "gift" && viewer == _canvasTestAlertUser && sample.Name == _canvasTestGiftName)
            _canvasTestGiftStreak++;
        else
            _canvasTestGiftStreak = 1;

        _canvasTestAlertMode = "gift";
        _canvasTestAlertUser = viewer;
        _canvasTestGiftName = sample.Name;
        _canvasTestGiftImage = sample.PreviewImage;

        int coins = Math.Max(1, sample.Coins);

        RefreshCanvasTestDisplay();
        _engine.RegisterGift(viewer, sample.Name, _canvasTestGiftStreak, coins, sample.WebImageUrl, isTest: true);
    }

    private void CanvasTestFollow_Click(object sender, RoutedEventArgs e)
    {
        if (_isCanvasLiveMode)
            return;
        if (!_canvasTestActive)
        {
            _canvasTestActive = true;
        }

        string fPrefix = AppLocalization.Get("test_follower_name");
        string[] followers = [$"{fPrefix}1", $"{fPrefix}2", $"{fPrefix}3", $"{fPrefix}4", $"{fPrefix}5"];
        string follower = followers[Random.Shared.Next(followers.Length)];

        _canvasTestAlertMode = "follow";
        _canvasTestAlertUser = follower;
        _canvasTestGiftStreak = 0;

        RefreshCanvasTestDisplay();
        _engine.RegisterFollow(follower, "", isTest: true);
    }

    private void CanvasTestLike_Click(object sender, RoutedEventArgs e)
    {
        if (_isCanvasLiveMode)
            return;
        if (!_canvasTestActive)
        {
            _canvasTestActive = true;
            _engine.ResetSessionStats();
        }

        string lPrefix = AppLocalization.Get("test_liker_name");
        string[] likers = [$"{lPrefix}1", $"{lPrefix}2", $"{lPrefix}3", $"{lPrefix}4", $"{lPrefix}5"];
        string liker = likers[Random.Shared.Next(likers.Length)];

        _canvasTestAlertMode = "like";
        _canvasTestAlertUser = liker;
        _canvasTestGiftStreak = 0;

        RefreshCanvasTestDisplay();
        _engine.RegisterLike(liker, 100, 0, liker);
        _engine.TriggerTestLikeMilestone();
    }

    private void CanvasResetTest_Click(object sender, RoutedEventArgs e) => ResetCanvasTestState();

    internal void ResetCanvasTestState()
    {
        _canvasTestActive = false;
        _canvasTestGiftStreak = 0;
        _canvasTestAlertMode = "gift";

        if (CanvasResetTestBtn is not null)
            CanvasResetTestBtn.Visibility = Visibility.Collapsed;

        if (!_isCanvasLiveMode && !_engine.HasActiveSession)
            _engine.LoadDefaultPreviewStats();

        if (DesignerGiftBoxImage is not null)
        {
            if (_canvasGiftBoxBitmap is not null)
                DesignerGiftBoxImage.Source = _canvasGiftBoxBitmap;
            DesignerGiftBoxImage.Visibility = Visibility.Visible;
        }
        if (DesignerCustomFollowImage is not null) DesignerCustomFollowImage.Visibility = Visibility.Collapsed;
        if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Collapsed;
        if (DesignerAlertPrefixText is not null)
        {
            string gName = $"{AppLocalization.Get("test_gifter_name")}1";
            DesignerAlertPrefixText.Text = AppLocalization.CurrentLanguage switch
            {
                "en" => $"{gName} sent 1x Rose ",
                "de" => $"{gName} hat 1x Rose ",
                _ => $"{gName} 1 db Rózsa "
            };
        }
        if (DesignerGiftItemImage is not null)
        {
            var roseEntry = _giftCatalog.FirstOrDefault(g =>
                g.Name.Equals("Rózsa", StringComparison.OrdinalIgnoreCase) ||
                g.Name.Equals("Rose", StringComparison.OrdinalIgnoreCase));
            if (roseEntry?.PreviewImage is not null)
                DesignerGiftItemImage.Source = roseEntry.PreviewImage;
            DesignerGiftItemImage.Visibility = Visibility.Visible;
        }
        if (DesignerAlertSuffixText is not null)
        {
            DesignerAlertSuffixText.Text = AppLocalization.CurrentLanguage switch
            {
                "en" => "!",
                "de" => " gesendet!",
                _ => " küldött!"
            };
            DesignerAlertSuffixText.Visibility = Visibility.Visible;
        }
    }

    private void RefreshCanvasTestDisplay()
    {
        if (CanvasResetTestBtn is not null)
            CanvasResetTestBtn.Visibility = Visibility.Visible;

        if (_canvasTestAlertMode == "follow")
        {
            if (DesignerGiftBoxImage is not null) DesignerGiftBoxImage.Visibility = Visibility.Collapsed;
            if (_canvasFollowIconBitmap is not null && DesignerCustomFollowImage is not null)
            {
                DesignerCustomFollowImage.Source = _canvasFollowIconBitmap;
                DesignerCustomFollowImage.Visibility = Visibility.Visible;
                if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (DesignerCustomFollowImage is not null) DesignerCustomFollowImage.Visibility = Visibility.Collapsed;
                if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Visible;
            }

            if (DesignerGiftItemImage is not null) DesignerGiftItemImage.Visibility = Visibility.Collapsed;
            if (DesignerAlertSuffixText is not null) DesignerAlertSuffixText.Visibility = Visibility.Collapsed;

            string text = _followAlertTemplate
                .Replace("{username}", _canvasTestAlertUser, StringComparison.OrdinalIgnoreCase)
                .Replace("{nickname}", _canvasTestAlertUser, StringComparison.OrdinalIgnoreCase);

            if (DesignerAlertPrefixText is not null) DesignerAlertPrefixText.Text = text;
        }
        else if (_canvasTestAlertMode == "like")
        {
            if (DesignerGiftBoxImage is not null) DesignerGiftBoxImage.Visibility = Visibility.Collapsed;
            if (_canvasLikeIconBitmap is not null && DesignerCustomFollowImage is not null)
            {
                DesignerCustomFollowImage.Source = _canvasLikeIconBitmap;
                DesignerCustomFollowImage.Visibility = Visibility.Visible;
                if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (DesignerCustomFollowImage is not null) DesignerCustomFollowImage.Visibility = Visibility.Collapsed;
                if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Visible;
            }

            if (DesignerGiftItemImage is not null) DesignerGiftItemImage.Visibility = Visibility.Collapsed;
            if (DesignerAlertSuffixText is not null) DesignerAlertSuffixText.Visibility = Visibility.Collapsed;

            string text = _likeAlertTemplate
                .Replace("{username}", _canvasTestAlertUser, StringComparison.OrdinalIgnoreCase)
                .Replace("{totallikecount}", "500", StringComparison.OrdinalIgnoreCase)
                .Replace("{likecount}", "100", StringComparison.OrdinalIgnoreCase);

            if (DesignerAlertPrefixText is not null) DesignerAlertPrefixText.Text = text;
        }
        else
        {
            if (DesignerGiftBoxImage is not null)
            {
                if (_canvasGiftBoxBitmap is not null)
                    DesignerGiftBoxImage.Source = _canvasGiftBoxBitmap;
                DesignerGiftBoxImage.Visibility = Visibility.Visible;
            }
            if (DesignerCustomFollowImage is not null) DesignerCustomFollowImage.Visibility = Visibility.Collapsed;
            if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Collapsed;

            string raw = _giftAlertTemplate
                .Replace("{username}", _canvasTestAlertUser, StringComparison.OrdinalIgnoreCase)
                .Replace("{nickname}", _canvasTestAlertUser, StringComparison.OrdinalIgnoreCase)
                .Replace("{repeatcount}", Math.Max(1, _canvasTestGiftStreak).ToString(), StringComparison.OrdinalIgnoreCase)
                .Replace("{coins}", Math.Max(1, _canvasTestGiftStreak).ToString(), StringComparison.OrdinalIgnoreCase)
                .Replace("{giftname}", _canvasTestGiftName, StringComparison.OrdinalIgnoreCase);

            int iconIdx = raw.IndexOf("{gift}", StringComparison.OrdinalIgnoreCase);
            if (iconIdx >= 0)
            {
                string before = raw[..iconIdx];
                string after = raw[(iconIdx + "{gift}".Length)..];

                if (DesignerAlertPrefixText is not null) DesignerAlertPrefixText.Text = before;
                if (DesignerAlertSuffixText is not null)
                {
                    DesignerAlertSuffixText.Text = after;
                    DesignerAlertSuffixText.Visibility = string.IsNullOrEmpty(after) ? Visibility.Collapsed : Visibility.Visible;
                }
                if (DesignerGiftItemImage is not null)
                {
                    DesignerGiftItemImage.Source = _canvasTestGiftImage;
                    DesignerGiftItemImage.Visibility = _canvasTestGiftImage is not null ? Visibility.Visible : Visibility.Collapsed;
                }
            }
            else
            {
                if (DesignerAlertPrefixText is not null) DesignerAlertPrefixText.Text = raw;
                if (DesignerAlertSuffixText is not null) DesignerAlertSuffixText.Visibility = Visibility.Collapsed;
                if (DesignerGiftItemImage is not null) DesignerGiftItemImage.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static void UpdateLeaderboardRow(
        DockPanel? row,
        TextBlock? userTb,
        TextBlock? valTb,
        KeyValuePair<string, long> entry,
        bool hasData)
    {
        if (row is null) return;
        row.Visibility = hasData ? Visibility.Visible : Visibility.Collapsed;
        if (!hasData) return;

        if (userTb is not null) userTb.Text = entry.Key;
        if (valTb is not null) valTb.Text = entry.Value.ToString("N0");
    }

    internal void SetCanvasLiveMode(bool isLive)
    {
        if (_isCanvasLiveMode == isLive)
        {
            UpdateCanvasTestButtonsState();
            return;
        }

        _isCanvasLiveMode = isLive;

        if (isLive)
        {
            _canvasTestActive = false;
            _canvasTestGiftStreak = 0;
            _canvasTestGiftImage = null;

            if (CanvasResetTestBtn is not null)
                CanvasResetTestBtn.Visibility = Visibility.Collapsed;

            ClearCanvasAlertPreview();
        }
        else
        {
            ResetCanvasTestState();
        }

        UpdateCanvasTestButtonsState();
    }

    private void UpdateCanvasTestButtonsState()
    {
        bool allowTest = !_isCanvasLiveMode;

        if (CanvasTestGiftBtn is not null) CanvasTestGiftBtn.IsEnabled = allowTest;
        if (CanvasTestFollowBtn is not null) CanvasTestFollowBtn.IsEnabled = allowTest;
        if (CanvasTestLikeBtn is not null) CanvasTestLikeBtn.IsEnabled = allowTest;
        if (CanvasResetTestBtn is not null)
        {
            CanvasResetTestBtn.IsEnabled = allowTest;
            if (!allowTest)
                CanvasResetTestBtn.Visibility = Visibility.Collapsed;
        }
    }

    private void ClearCanvasAlertPreview()
    {
        if (DesignerGiftBoxImage is not null) DesignerGiftBoxImage.Visibility = Visibility.Collapsed;
        if (DesignerCustomFollowImage is not null) DesignerCustomFollowImage.Visibility = Visibility.Collapsed;
        if (DesignerLikeMilestoneImage is not null) DesignerLikeMilestoneImage.Visibility = Visibility.Collapsed;
        if (DesignerFollowBadge is not null) DesignerFollowBadge.Visibility = Visibility.Collapsed;
        if (DesignerGiftItemImage is not null)
        {
            DesignerGiftItemImage.Source = null;
            DesignerGiftItemImage.Visibility = Visibility.Collapsed;
        }

        if (DesignerAlertPrefixText is not null)
            DesignerAlertPrefixText.Text = "Alert Box";

        if (DesignerAlertSuffixText is not null)
        {
            DesignerAlertSuffixText.Text = "";
            DesignerAlertSuffixText.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateCanvasLeaderboards(
    List<KeyValuePair<string, long>> topCoins,
    List<KeyValuePair<string, long>> topLikes)
    {
        UpdateLeaderboardRow(DesignerCoinsRow1, DesignerCoinsUser1Text, DesignerCoinsVal1Text, topCoins.ElementAtOrDefault(0), topCoins.Count >= 1);
        UpdateLeaderboardRow(DesignerCoinsRow2, DesignerCoinsUser2Text, DesignerCoinsVal2Text, topCoins.ElementAtOrDefault(1), topCoins.Count >= 2);
        UpdateLeaderboardRow(DesignerCoinsRow3, DesignerCoinsUser3Text, DesignerCoinsVal3Text, topCoins.ElementAtOrDefault(2), topCoins.Count >= 3);
        UpdateLeaderboardRow(DesignerCoinsRow4, DesignerCoinsUser4Text, DesignerCoinsVal4Text, topCoins.ElementAtOrDefault(3), topCoins.Count >= 4);
        UpdateLeaderboardRow(DesignerCoinsRow5, DesignerCoinsUser5Text, DesignerCoinsVal5Text, topCoins.ElementAtOrDefault(4), topCoins.Count >= 5);

        UpdateLeaderboardRow(DesignerLikesRow1, DesignerLikesUser1Text, DesignerLikesVal1Text, topLikes.ElementAtOrDefault(0), topLikes.Count >= 1);
        UpdateLeaderboardRow(DesignerLikesRow2, DesignerLikesUser2Text, DesignerLikesVal2Text, topLikes.ElementAtOrDefault(1), topLikes.Count >= 2);
        UpdateLeaderboardRow(DesignerLikesRow3, DesignerLikesUser3Text, DesignerLikesVal3Text, topLikes.ElementAtOrDefault(2), topLikes.Count >= 3);
        UpdateLeaderboardRow(DesignerLikesRow4, DesignerLikesUser4Text, DesignerLikesVal4Text, topLikes.ElementAtOrDefault(3), topLikes.Count >= 4);
        UpdateLeaderboardRow(DesignerLikesRow5, DesignerLikesUser5Text, DesignerLikesVal5Text, topLikes.ElementAtOrDefault(4), topLikes.Count >= 5);
    }
}