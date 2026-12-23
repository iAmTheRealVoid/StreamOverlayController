namespace StreamOverlayController.UI;

internal static class UiHelpers
{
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