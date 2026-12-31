using System.Windows.Shell;

namespace StreamOverlayController.UI;

internal static class UiHelpers
{
    internal static readonly JsonSerializerOptions JsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    internal static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true
    };

    internal static string GetAppDataDir()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StreamOverlayController");
        Directory.CreateDirectory(dir);
        return dir;
    }

    internal static void WriteFileAtomic(string path, string content)
    {
        string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, content, Encoding.UTF8);
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
            }
        }
    }

    internal static string ResolveTtsConfigPath(string fileName)
    {
        string inTts = Path.Combine(AppContext.BaseDirectory, "Tts", fileName);
        if (File.Exists(inTts))
            return inTts;

        string root = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(root))
            return root;

        return inTts;
    }

    internal static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b, byte a = 255)
    {
        var brush = new SolidColorBrush(WpfColor.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    internal static WpfColor ParseColor(string? hex, WpfColor fallback = default)
    {
        if (fallback == default)
            fallback = WpfColor.FromRgb(145, 0, 255);

        if (!string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return (WpfColor)WpfColorConverter.ConvertFromString(hex.Trim());
            }
            catch
            {
            }
        }
        return fallback;
    }

    internal static WpfBrush ParseBrushOrDefault(string? hex, WpfColor fallback)
        => new SolidColorBrush(ParseColor(hex, fallback));

    internal static IEnumerable<T> FindVisualChildren<T>(DependencyObject? depObj) where T : DependencyObject
    {
        if (depObj is null)
            yield break;

        int count = VisualTreeHelper.GetChildrenCount(depObj);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(depObj, i);
            if (child is T t)
                yield return t;

            foreach (var childOfChild in FindVisualChildren<T>(child))
                yield return childOfChild;
        }
    }

    internal static void ApplyFontFamily(DependencyObject? root, string? fontName)
    {
        if (root is null || string.IsNullOrWhiteSpace(fontName))
            return;

        try
        {
            var ff = new WpfFontFamily(fontName);
            foreach (var tb in FindVisualChildren<TextBlock>(root))
            {
                if (tb.Text is not ("👑" or "❤" or "🎁"))
                    tb.FontFamily = ff;
            }
        }
        catch
        {
        }
    }

    internal static void ApplyRoundedButtonTemplate(WpfButton btn, double cornerRadius = 8)
    {
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
        borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
        borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        contentFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);

        btn.Template = new ControlTemplate(typeof(WpfButton)) { VisualTree = borderFactory };
    }

    internal static Border CreateDarkDialogShell(Window window, string title, UIElement bodyContent, double padding = 16)
    {
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 36,
            ResizeBorderThickness = new Thickness(6),
            CornerRadius = new CornerRadius(8),
            GlassFrameThickness = new Thickness(1),
            UseAeroCaptionButtons = false
        });

        var outerBg = CreateFrozenBrush(2, 6, 23);
        var borderOuter = CreateFrozenBrush(51, 65, 85);
        var headerDivider = CreateFrozenBrush(30, 41, 59);
        var titleFg = CreateFrozenBrush(203, 213, 225);
        var closeFg = CreateFrozenBrush(148, 163, 184);
        var closeHoverBg = CreateFrozenBrush(220, 38, 38);

        var outerBorder = new Border
        {
            Background = outerBg,
            BorderBrush = borderOuter,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true
        };

        window.StateChanged += (_, _) =>
        {
            outerBorder.Margin = window.WindowState == WindowState.Maximized
                ? new Thickness(7)
                : new Thickness(0);
        };

        var shellGrid = new Grid();
        shellGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        shellGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var headerBorder = new Border
        {
            Background = outerBg,
            BorderBrush = headerDivider,
            BorderThickness = new Thickness(0, 0, 0, 1)
        };

        var headerGrid = new Grid();
        headerGrid.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = titleFg,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 48, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var closeBtn = new WpfButton
        {
            Width = 36,
            Height = 28,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            Background = WpfBrushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = closeFg,
            ToolTip = AppLocalization.Get("btn_cancel")
        };
        WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);

        var bdFactory = new FrameworkElementFactory(typeof(Border), "Bd");
        bdFactory.SetValue(Border.BackgroundProperty, WpfBrushes.Transparent);
        bdFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));

        var pathFactory = new FrameworkElementFactory(typeof(WpfPath));
        pathFactory.SetValue(WpfPath.DataProperty, Geometry.Parse("M 0,0 L 9,9 M 9,0 L 0,9"));
        pathFactory.SetValue(WpfPath.StrokeProperty, new TemplateBindingExtension(WpfControl.ForegroundProperty));
        pathFactory.SetValue(WpfPath.StrokeThicknessProperty, 1.3);
        pathFactory.SetValue(WpfPath.StrokeStartLineCapProperty, PenLineCap.Round);
        pathFactory.SetValue(WpfPath.StrokeEndLineCapProperty, PenLineCap.Round);
        pathFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        pathFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bdFactory.AppendChild(pathFactory);

        var closeTemplate = new ControlTemplate(typeof(WpfButton)) { VisualTree = bdFactory };
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, closeHoverBg, "Bd"));
        hoverTrigger.Setters.Add(new Setter(WpfControl.ForegroundProperty, WpfBrushes.White));
        closeTemplate.Triggers.Add(hoverTrigger);

        var closeStyle = new Style(typeof(WpfButton));
        closeStyle.Setters.Add(new Setter(WpfControl.TemplateProperty, closeTemplate));
        closeBtn.Style = closeStyle;
        closeBtn.Click += (_, _) => window.Close();

        headerGrid.Children.Add(closeBtn);
        headerBorder.Child = headerGrid;
        Grid.SetRow(headerBorder, 0);
        shellGrid.Children.Add(headerBorder);

        var bodyBorder = new Border
        {
            Padding = new Thickness(padding),
            Child = bodyContent
        };
        Grid.SetRow(bodyBorder, 1);
        shellGrid.Children.Add(bodyBorder);

        outerBorder.Child = shellGrid;
        return outerBorder;
    }

    internal static string? ResolveAssetFilePath(string fileName)
        => AssetCatalog.ResolvePath(fileName);

    internal static BitmapImage? LoadAssetBitmap(string fileName)
        => AssetCatalog.LoadFrozenBitmap(ResolveAssetFilePath(fileName));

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