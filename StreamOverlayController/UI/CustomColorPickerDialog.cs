using System.Windows.Shapes;

namespace StreamOverlayController.UI;

internal sealed class CustomColorPickerDialog : Window
{
    private readonly Border _svArea;
    private readonly Grid _svBaseHueLayer;
    private readonly Ellipse _svThumb;
    private readonly Canvas _svCanvas;

    private readonly Border _hueTrack;
    private readonly Border _hueThumb;
    private readonly Canvas _hueCanvas;

    private readonly WpfTextBox _hexBox;
    private readonly Border _previewDot;

    private double _hue = 265.0;       // 0..360
    private double _saturation = 1.0;  // 0..1
    private double _value = 1.0;       // 0..1

    private bool _isDraggingSv;
    private bool _isDraggingHue;
    private bool _suppressHexSync;

    public string SelectedHex { get; private set; }

    private CustomColorPickerDialog(string initialHex)
    {
        Title = "Szín kiválasztása";
        Width = 310;
        Height = 425;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Background = WpfBrushes.Transparent;
        Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252));

        WpfColor startColor = UiHelpers.ParseColor(initialHex);
        RgbToHsv(startColor, out _hue, out _saturation, out _value);
        SelectedHex = $"#{startColor.R:X2}{startColor.G:X2}{startColor.B:X2}";

        var outer = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(17, 19, 26)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(45, 55, 72)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16)
        };

        var stack = new StackPanel();

        // Fejléc (húzható)
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        };

        var closeBtn = new WpfButton
        {
            Content = "✕",
            Width = 28,
            Height = 28,
            Background = new SolidColorBrush(WpfColor.FromRgb(30, 34, 45)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(203, 213, 225)),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        UiHelpers.ApplyRoundedButtonTemplate(closeBtn, 8);
        closeBtn.Click += (_, _) => { DialogResult = false; Close(); };
        DockPanel.SetDock(closeBtn, Dock.Right);

        _previewDot = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            BorderBrush = WpfBrushes.White,
            BorderThickness = new Thickness(1.5),
            Background = new SolidColorBrush(startColor),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(_previewDot, Dock.Left);

        header.Children.Add(closeBtn);
        header.Children.Add(_previewDot);
        header.Children.Add(new TextBlock
        {
            Text = "Színkeverő",
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        stack.Children.Add(header);

        // 1. 2D Telítettség / Fényesség (SV) négyzet
        _svArea = new Border
        {
            Height = 205,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Cursor = System.Windows.Input.Cursors.Cross
        };

        _svBaseHueLayer = new Grid
        {
            Background = new SolidColorBrush(HsvToColor(_hue, 1.0, 1.0))
        };

        // Balról jobbra: fehér -> átlátszó (telítettség)
        var satOverlay = new Border
        {
            Background = new LinearGradientBrush(
                WpfColor.FromArgb(255, 255, 255, 255),
                WpfColor.FromArgb(0, 255, 255, 255),
                new WpfPoint(0, 0.5),
                new WpfPoint(1, 0.5))
        };

        // Fentről lefelé: átlátszó -> fekete (fényesség)
        var valOverlay = new Border
        {
            Background = new LinearGradientBrush(
                WpfColor.FromArgb(0, 0, 0, 0),
                WpfColor.FromArgb(255, 0, 0, 0),
                new WpfPoint(0.5, 0),
                new WpfPoint(0.5, 1))
        };

        _svCanvas = new Canvas { IsHitTestVisible = false };
        _svThumb = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = WpfBrushes.White,
            StrokeThickness = 2.4,
            Fill = WpfBrushes.Transparent
        };
        _svCanvas.Children.Add(_svThumb);

        _svBaseHueLayer.Children.Add(satOverlay);
        _svBaseHueLayer.Children.Add(valOverlay);
        _svBaseHueLayer.Children.Add(_svCanvas);
        _svArea.Child = _svBaseHueLayer;

        _svArea.MouseLeftButtonDown += SvArea_MouseDown;
        _svArea.MouseMove += SvArea_MouseMove;
        _svArea.MouseLeftButtonUp += SvArea_MouseUp;
        _svArea.SizeChanged += (_, _) => UpdateVisualsFromHsv(syncHexBox: false);

        stack.Children.Add(_svArea);

        // 2. Szivárvány Hue csúszka
        var hueContainer = new Grid
        {
            Height = 24,
            Margin = new Thickness(0, 14, 0, 14),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var hueStops = new GradientStopCollection
        {
            new GradientStop(WpfColor.FromRgb(255, 0, 0), 0.00),
            new GradientStop(WpfColor.FromRgb(255, 255, 0), 0.17),
            new GradientStop(WpfColor.FromRgb(0, 255, 0), 0.33),
            new GradientStop(WpfColor.FromRgb(0, 255, 255), 0.50),
            new GradientStop(WpfColor.FromRgb(0, 0, 255), 0.67),
            new GradientStop(WpfColor.FromRgb(255, 0, 255), 0.83),
            new GradientStop(WpfColor.FromRgb(255, 0, 0), 1.00)
        };

        _hueTrack = new Border
        {
            Height = 12,
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush(hueStops, new WpfPoint(0, 0.5), new WpfPoint(1, 0.5))
        };

        _hueCanvas = new Canvas { IsHitTestVisible = false };
        _hueThumb = new Border
        {
            Width = 10,
            Height = 20,
            CornerRadius = new CornerRadius(4),
            Background = WpfBrushes.White,
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            BorderThickness = new Thickness(1)
        };
        _hueCanvas.Children.Add(_hueThumb);

        hueContainer.Children.Add(_hueTrack);
        hueContainer.Children.Add(_hueCanvas);

        hueContainer.MouseLeftButtonDown += Hue_MouseDown;
        hueContainer.MouseMove += Hue_MouseMove;
        hueContainer.MouseLeftButtonUp += Hue_MouseUp;
        hueContainer.SizeChanged += (_, _) => UpdateVisualsFromHsv(syncHexBox: false);

        stack.Children.Add(hueContainer);

        // 3. HEX beviteli mező (Discord stílusú # előtaggal, lekerekített kerettel)
        var hexBorder = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(13, 15, 22)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(59, 91, 219)),
            BorderThickness = new Thickness(1.4),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 7, 12, 7),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var hexDock = new DockPanel();
        var hashLabel = new TextBlock
        {
            Text = "#",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(WpfColor.FromRgb(148, 163, 184)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        DockPanel.SetDock(hashLabel, Dock.Left);

        _hexBox = new WpfTextBox
        {
            Text = SelectedHex.TrimStart('#'),
            MaxLength = 6,
            FontSize = 15,
            FontWeight = FontWeights.Medium,
            Background = WpfBrushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            CaretBrush = WpfBrushes.White,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _hexBox.TextChanged += HexBox_TextChanged;

        hexDock.Children.Add(hashLabel);
        hexDock.Children.Add(_hexBox);
        hexBorder.Child = hexDock;
        stack.Children.Add(hexBorder);

        // 4. Kiválasztás gomb alul
        var selectBtn = new WpfButton
        {
            Content = "Kiválasztás",
            Height = 36,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(WpfColor.FromRgb(88, 101, 242)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(114, 137, 218)),
            BorderThickness = new Thickness(1),
            Foreground = WpfBrushes.White,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        UiHelpers.ApplyRoundedButtonTemplate(selectBtn, 10);
        selectBtn.Click += (_, _) =>
        {
            DialogResult = true;
            Close();
        };
        stack.Children.Add(selectBtn);

        outer.Child = stack;
        Content = outer;

        Loaded += (_, _) => UpdateVisualsFromHsv(syncHexBox: true);
    }

    public static string? ShowPicker(Window? owner, string initialHex)
    {
        var dlg = new CustomColorPickerDialog(initialHex);
        if (owner is not null)
            dlg.Owner = owner;
        return dlg.ShowDialog() == true ? dlg.SelectedHex : null;
    }

    private void SvArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSv = true;
        _svArea.CaptureMouse();
        UpdateSvFromPoint(e.GetPosition(_svArea));
    }

    private void SvArea_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_isDraggingSv)
            UpdateSvFromPoint(e.GetPosition(_svArea));
    }

    private void SvArea_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingSv)
        {
            _isDraggingSv = false;
            _svArea.ReleaseMouseCapture();
        }
    }

    private void UpdateSvFromPoint(WpfPoint pt)
    {
        double w = Math.Max(1, _svArea.ActualWidth);
        double h = Math.Max(1, _svArea.ActualHeight);

        _saturation = Math.Clamp(pt.X / w, 0.0, 1.0);
        _value = Math.Clamp(1.0 - (pt.Y / h), 0.0, 1.0);
        UpdateVisualsFromHsv(syncHexBox: true);
    }

    private void Hue_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingHue = true;
        ((UIElement)sender).CaptureMouse();
        UpdateHueFromPoint(e.GetPosition(_hueTrack));
    }

    private void Hue_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_isDraggingHue)
            UpdateHueFromPoint(e.GetPosition(_hueTrack));
    }

    private void Hue_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingHue)
        {
            _isDraggingHue = false;
            ((UIElement)sender).ReleaseMouseCapture();
        }
    }

    private void UpdateHueFromPoint(WpfPoint pt)
    {
        double w = Math.Max(1, _hueTrack.ActualWidth);
        double ratio = Math.Clamp(pt.X / w, 0.0, 1.0);
        _hue = ratio * 360.0;
        UpdateVisualsFromHsv(syncHexBox: true);
    }

    private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressHexSync)
            return;

        string raw = (_hexBox.Text ?? "").Trim().TrimStart('#');
        if (raw.Length != 6)
            return;

        try
        {
            var c = UiHelpers.ParseColor("#" + raw);
            RgbToHsv(c, out _hue, out _saturation, out _value);
            UpdateVisualsFromHsv(syncHexBox: false);
        }
        catch
        {
        }
    }

    private void UpdateVisualsFromHsv(bool syncHexBox)
    {
        WpfColor pureHue = HsvToColor(_hue, 1.0, 1.0);
        _svBaseHueLayer.Background = new SolidColorBrush(pureHue);

        WpfColor current = HsvToColor(_hue, _saturation, _value);
        SelectedHex = $"#{current.R:X2}{current.G:X2}{current.B:X2}";
        _previewDot.Background = new SolidColorBrush(current);

        if (syncHexBox)
        {
            _suppressHexSync = true;
            _hexBox.Text = SelectedHex.TrimStart('#');
            _suppressHexSync = false;
        }

        double svW = _svArea.ActualWidth;
        double svH = _svArea.ActualHeight;
        if (svW > 0 && svH > 0)
        {
            double x = (_saturation * svW) - (_svThumb.Width / 2.0);
            double y = ((1.0 - _value) * svH) - (_svThumb.Height / 2.0);
            Canvas.SetLeft(_svThumb, x);
            Canvas.SetTop(_svThumb, y);
        }

        double hueW = _hueTrack.ActualWidth;
        if (hueW > 0)
        {
            double hx = ((_hue / 360.0) * hueW) - (_hueThumb.Width / 2.0);
            Canvas.SetLeft(_hueThumb, Math.Clamp(hx, 0, Math.Max(0, hueW - _hueThumb.Width)));
            Canvas.SetTop(_hueThumb, 2);
        }
    }

    private static WpfColor HsvToColor(double h, double s, double v)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        double c = v * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = v - c;

        double r1 = 0, g1 = 0, b1 = 0;
        if (h < 60) { r1 = c; g1 = x; }
        else if (h < 120) { r1 = x; g1 = c; }
        else if (h < 180) { g1 = c; b1 = x; }
        else if (h < 240) { g1 = x; b1 = c; }
        else if (h < 300) { r1 = x; b1 = c; }
        else { r1 = c; b1 = x; }

        return WpfColor.FromRgb(
            (byte)Math.Round((r1 + m) * 255.0),
            (byte)Math.Round((g1 + m) * 255.0),
            (byte)Math.Round((b1 + m) * 255.0));
    }

    private static void RgbToHsv(WpfColor color, out double h, out double s, out double v)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        v = max;
        s = max <= 0.0001 ? 0.0 : delta / max;

        if (delta <= 0.0001)
        {
            h = 0.0;
        }
        else if (Math.Abs(max - r) < 0.0001)
        {
            h = 60.0 * (((g - b) / delta) % 6.0);
        }
        else if (Math.Abs(max - g) < 0.0001)
        {
            h = 60.0 * (((b - r) / delta) + 2.0);
        }
        else
        {
            h = 60.0 * (((r - g) / delta) + 4.0);
        }

        if (h < 0)
            h += 360.0;
    }
}