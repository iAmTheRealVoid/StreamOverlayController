namespace StreamOverlayController.UI;

/// <summary>
/// Felül maradó, fókuszlopás nélküli piros figyelmeztető sáv TikTok ellenőrzéshez.
/// Nem aktiválódik, így játék közben sem veszi el a billentyűzet/egér fókuszt.
/// </summary>
public sealed class StudioAlertWindow : Window
{
    private const int DefaultCountdownSeconds = 300; // ~5 perces időablak
    private const int RepeatChimeIntervalSeconds = 30;

    private static readonly SolidColorBrush BgBrush = UiHelpers.CreateFrozenBrush(127, 29, 29, 245);
    private static readonly SolidColorBrush BorderBrushFrozen = UiHelpers.CreateFrozenBrush(248, 113, 113);
    private static readonly SolidColorBrush CountdownBrush = UiHelpers.CreateFrozenBrush(254, 240, 138);
    private static readonly SolidColorBrush DetailBrush = UiHelpers.CreateFrozenBrush(254, 226, 226);
    private static readonly SolidColorBrush OkBgBrush = UiHelpers.CreateFrozenBrush(185, 28, 28);
    private static readonly SolidColorBrush OkBorderBrush = UiHelpers.CreateFrozenBrush(252, 165, 165);

    private readonly TextBlock _titleText;
    private readonly TextBlock _countdownText;
    private readonly TextBlock _detailText;
    private readonly WpfButton _okBtn;
    private readonly DispatcherTimer _timer;
    private DateTime _deadlineUtc;
    private DateTime _lastChimeUtc;
    private string _outputDeviceName = "";

    public StudioAlertWindow()
    {
        Title = AppLocalization.Get("studio_alert_window_title");
        ShowActivated = false;
        Width = 492;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = WpfBrushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var border = new Border
        {
            Background = BgBrush,
            BorderBrush = BorderBrushFrozen,
            BorderThickness = new Thickness(2.5),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(16),
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 16,
                ShadowDepth = 3,
                Opacity = 0.65
            }
        };

        var root = new StackPanel();

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(new WpfPath
        {
            Data = Geometry.Parse("M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0zM12 9v4M12 17h.01"),
            Stroke = WpfBrushes.White,
            StrokeThickness = 2.0,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 18,
            Height = 18,
            Stretch = Stretch.Uniform,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        _titleText = new TextBlock
        {
            Text = AppLocalization.Get("studio_alert_heading"),
            FontSize = 17,
            FontWeight = FontWeights.ExtraBold,
            Foreground = WpfBrushes.White,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(_titleText);
        Grid.SetColumn(titleRow, 0);
        topRow.Children.Add(titleRow);

        _countdownText = new TextBlock
        {
            Text = "05:00",
            FontSize = 20,
            FontWeight = FontWeights.Black,
            Foreground = CountdownBrush,
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_countdownText, 1);
        topRow.Children.Add(_countdownText);
        root.Children.Add(topRow);

        _detailText = new TextBlock
        {
            Text = AppLocalization.Get("studio_alert_default_detail"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = DetailBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 10)
        };
        root.Children.Add(_detailText);

        _okBtn = new WpfButton
        {
            Content = AppLocalization.Get("studio_alert_ok_btn"),
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(14, 6, 14, 6),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = WpfBrushes.White,
            Background = OkBgBrush,
            BorderBrush = OkBorderBrush,
            BorderThickness = new Thickness(1),
            Cursor = WpfCursors.Hand,
            Focusable = false
        };
        UiHelpers.ApplyRoundedButtonTemplate(_okBtn, 8);
        _okBtn.Click += (_, _) => HideAlert();
        root.Children.Add(_okBtn);

        border.Child = root;
        Content = border;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateCountdown();

        Loaded += (_, _) => PositionTopCenter();
    }

    public void ShowAlert(string sourceLabel, string? outputDeviceName = null, int countdownSeconds = DefaultCountdownSeconds)
    {
        Title = AppLocalization.Get("studio_alert_window_title");
        _titleText.Text = AppLocalization.Get("studio_alert_heading");
        _okBtn.Content = AppLocalization.Get("studio_alert_ok_btn");
        _outputDeviceName = outputDeviceName ?? "";
        _deadlineUtc = DateTime.UtcNow.AddSeconds(Math.Max(10, countdownSeconds));
        _lastChimeUtc = DateTime.UtcNow;
        _detailText.Text = AppLocalization.Format("studio_alert_detail_fmt", sourceLabel, DateTime.Now.ToString("HH:mm:ss"));

        UpdateCountdown();
        PositionTopCenter();

        if (!IsVisible)
            Show();

        PositionTopCenter();
        EnsureTopmostNoActivate();
        _timer.Start();

        string deviceSnapshot = _outputDeviceName;
        _ = Task.Run(() => PlayUrgentChimeSafe(deviceSnapshot));
    }

    public void HideAlert()
    {
        _timer.Stop();
        if (IsVisible)
            Hide();
    }

    private void UpdateCountdown()
    {
        DateTime now = DateTime.UtcNow;
        TimeSpan remaining = _deadlineUtc - now;
        if (remaining <= TimeSpan.Zero)
        {
            HideAlert();
            return;
        }

        _countdownText.Text = $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
        EnsureTopmostNoActivate();

        if ((now - _lastChimeUtc).TotalSeconds >= RepeatChimeIntervalSeconds)
        {
            _lastChimeUtc = now;
            string deviceSnapshot = _outputDeviceName;
            _ = Task.Run(() => PlayUrgentChimeSafe(deviceSnapshot));
        }
    }

    private void EnsureTopmostNoActivate()
    {
        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOACTIVATE = 0x0010;
        const uint SWP_SHOWWINDOW = 0x0040;
        _ = SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private static System.Windows.Forms.Screen? FindTargetScreen()
    {
        try
        {
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.ProcessName.StartsWith("TikTok LIVE Studio", StringComparison.OrdinalIgnoreCase) &&
                        proc.MainWindowHandle != IntPtr.Zero)
                    {
                        return System.Windows.Forms.Screen.FromHandle(proc.MainWindowHandle);
                    }
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
        }

        return System.Windows.Forms.Screen.PrimaryScreen;
    }

    private void PositionTopCenter()
    {
        var screen = FindTargetScreen();
        if (screen is null)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - Width) / 2.0;
            Top = area.Top + 12;
            return;
        }

        var workPx = screen.WorkingArea;
        double scaleX = 1.0;
        double scaleY = 1.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is { } target)
        {
            scaleX = target.TransformFromDevice.M11;
            scaleY = target.TransformFromDevice.M22;
        }
        else
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            if (dpi.DpiScaleX > 0) scaleX = 1.0 / dpi.DpiScaleX;
            if (dpi.DpiScaleY > 0) scaleY = 1.0 / dpi.DpiScaleY;
        }

        double workLeft = workPx.Left * scaleX;
        double workTop = workPx.Top * scaleY;
        double workWidth = workPx.Width * scaleX;

        Left = workLeft + (workWidth - Width) / 2.0;
        Top = workTop + 12;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _timer.Stop();
        base.OnClosing(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW -> soha ne lopjon fókuszt játéktól
        const int GWL_EXSTYLE = -20;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOOLWINDOW = 0x00000080;

        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            int style = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }
    }

    public static List<string> GetAvailableOutputDevices()
    {
        var result = new List<string>();
        try
        {
            int count = WaveOut.DeviceCount;
            for (int i = 0; i < count; i++)
            {
                string name = (WaveOut.GetCapabilities(i).ProductName ?? "").Trim();
                if (name.Length > 0 && !result.Any(x => x.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    result.Add(name);
            }
        }
        catch
        {
        }
        return result;
    }

    private static int ResolveWaveOutDeviceNumber(string? deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            return -1;

        try
        {
            string target = deviceName.Trim();
            int count = WaveOut.DeviceCount;
            for (int i = 0; i < count; i++)
            {
                string name = (WaveOut.GetCapabilities(i).ProductName ?? "").Trim();
                if (name.Equals(target, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            for (int i = 0; i < count; i++)
            {
                string name = (WaveOut.GetCapabilities(i).ProductName ?? "").Trim();
                if (name.StartsWith(target, StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        catch
        {
        }

        return -1;
    }

    private static void PlayUrgentChimeSafe(string? outputDeviceName)
    {
        try
        {
            // 3 rövid, határozott riasztó sípszó (külső fájl és internet nélkül működik)
            const int sampleRate = 22050;
            const double beepSec = 0.16;
            const double gapSec = 0.10;
            int totalSamples = (int)(sampleRate * (3 * beepSec + 2 * gapSec));
            byte[] pcm = new byte[totalSamples * 2];

            double[] freqs = [880.0, 1174.66, 1567.98];
            int sampleOffset = 0;

            for (int b = 0; b < 3; b++)
            {
                int beepSamples = (int)(sampleRate * beepSec);
                double freq = freqs[b];
                for (int i = 0; i < beepSamples && sampleOffset < totalSamples; i++, sampleOffset++)
                {
                    double t = i / (double)sampleRate;
                    double env = Math.Min(1.0, i / 120.0) * Math.Min(1.0, (beepSamples - i) / 220.0);
                    short val = (short)(Math.Sin(2.0 * Math.PI * freq * t) * 0.48 * env * short.MaxValue);
                    pcm[sampleOffset * 2] = (byte)(val & 0xFF);
                    pcm[sampleOffset * 2 + 1] = (byte)((val >> 8) & 0xFF);
                }

                if (b < 2)
                    sampleOffset += (int)(sampleRate * gapSec);
            }

            using var ms = new MemoryStream(pcm);
            using var raw = new RawSourceWaveStream(ms, new WaveFormat(sampleRate, 16, 1));
            using var waveOut = new WaveOutEvent
            {
                DeviceNumber = ResolveWaveOutDeviceNumber(outputDeviceName),
                Volume = 0.75f
            };
            using var done = new ManualResetEventSlim(false);
            waveOut.PlaybackStopped += (_, _) => done.Set();
            waveOut.Init(raw);
            waveOut.Play();
            done.Wait(2500);
        }
        catch
        {
            try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
        }
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
