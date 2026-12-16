using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace StreamOverlayController.UI;

internal sealed class UpdateCheckerDialog : Window
{
    public static string CurrentVersionString
    {
        get
        {
            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            return ver is null ? "1.0.0" : $"{ver.Major}.{ver.Minor}.{ver.Build}";
        }
    }

    private const string LatestReleaseApiUrl = "https://api.github.com/repos/iAmTheRealVoid/StreamOverlayController/releases/latest";
    private const string LatestReleasePageUrl = "https://github.com/iAmTheRealVoid/StreamOverlayController/releases/latest";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly string _downloadUrl;
    private readonly bool _isInstallerAsset;
    private readonly Action<string>? _log;
    private readonly Action? _requestAppExit;

    private readonly WpfButton _updateBtn;
    private readonly WpfButton _laterBtn;
    private readonly TextBlock _statusText;
    private readonly System.Windows.Controls.ProgressBar _progressBar;

    static UpdateCheckerDialog()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd($"StreamOverlayController/{CurrentVersionString}");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    private UpdateCheckerDialog(
        string newVersionTag,
        string releaseNotes,
        string downloadUrl,
        bool isInstallerAsset,
        Action<string>? log,
        Action? requestAppExit)
    {
        _downloadUrl = downloadUrl;
        _isInstallerAsset = isInstallerAsset;
        _log = log;
        _requestAppExit = requestAppExit;

        Title = AppLocalization.Get("update_title");
        Width = 470;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Background = WpfBrushes.Transparent;
        Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252));
        ShowInTaskbar = false;

        var outerBorder = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(11, 18, 32)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20),
            Margin = new Thickness(14),
            Effect = new DropShadowEffect
            {
                BlurRadius = 24,
                ShadowDepth = 6,
                Opacity = 0.75,
                Color = Colors.Black
            }
        };

        var stack = new StackPanel();

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        };

        var closeBtn = new WpfButton
        {
            Content = "✕",
            Width = 32,
            Height = 28,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            Cursor = WpfCursors.Hand
        };
        UiHelpers.ApplyRoundedButtonTemplate(closeBtn, 8);
        closeBtn.Click += (_, _) => Close();
        DockPanel.SetDock(closeBtn, Dock.Right);

        var versionBadge = new Border
        {
            Background = new SolidColorBrush(WpfColor.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(34, 134, 75)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = newVersionTag,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(240, 253, 244)),
                FontWeight = FontWeights.Bold,
                FontSize = 11.5
            }
        };
        DockPanel.SetDock(versionBadge, Dock.Right);

        var titleBlock = new TextBlock
        {
            Text = AppLocalization.Get("update_title"),
            FontSize = 16.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            VerticalAlignment = VerticalAlignment.Center
        };

        header.Children.Add(closeBtn);
        header.Children.Add(versionBadge);
        header.Children.Add(titleBlock);
        stack.Children.Add(header);

        stack.Children.Add(new TextBlock
        {
            Text = AppLocalization.Format("update_body", CurrentVersionString, newVersionTag),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(203, 213, 225)),
            FontSize = 13,
            LineHeight = 19,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        });

        if (!string.IsNullOrWhiteSpace(releaseNotes))
        {
            var notesScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = new TextBlock
                {
                    Text = releaseNotes.Trim(),
                    Foreground = new SolidColorBrush(WpfColor.FromRgb(148, 163, 184)),
                    FontSize = 12,
                    LineHeight = 17,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 8, 0)
                }
            };

            var notesBorder = new Border
            {
                Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 8, 6, 8),
                MaxHeight = 130,
                Margin = new Thickness(0, 0, 0, 14),
                Child = notesScroll
            };
            stack.Children.Add(notesBorder);
        }

        _statusText = new TextBlock
        {
            Foreground = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248)),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 6),
            Visibility = Visibility.Collapsed
        };
        stack.Children.Add(_statusText);

        _progressBar = new System.Windows.Controls.ProgressBar
        {
            Height = 6,
            Minimum = 0,
            Maximum = 100,
            Background = new SolidColorBrush(WpfColor.FromRgb(15, 23, 42)),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 14),
            Visibility = Visibility.Collapsed
        };
        stack.Children.Add(_progressBar);

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        _laterBtn = new WpfButton
        {
            Content = AppLocalization.Get("update_later"),
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(WpfColor.FromRgb(30, 41, 59)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85)),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 250, 252)),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Cursor = WpfCursors.Hand
        };
        UiHelpers.ApplyRoundedButtonTemplate(_laterBtn, 8);
        _laterBtn.Click += (_, _) => Close();

        _updateBtn = new WpfButton
        {
            Content = AppLocalization.Get("update_now"),
            Padding = new Thickness(14, 6, 14, 6),
            Background = new SolidColorBrush(WpfColor.FromRgb(22, 101, 52)),
            BorderBrush = new SolidColorBrush(WpfColor.FromRgb(34, 134, 75)),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(WpfColor.FromRgb(240, 253, 244)),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Cursor = WpfCursors.Hand
        };
        UiHelpers.ApplyRoundedButtonTemplate(_updateBtn, 8);
        _updateBtn.Click += async (_, _) => await StartUpdateAsync();

        btnRow.Children.Add(_laterBtn);
        btnRow.Children.Add(_updateBtn);
        stack.Children.Add(btnRow);

        outerBorder.Child = stack;
        Content = outerBorder;
    }

    private async Task StartUpdateAsync()
    {
        if (!_isInstallerAsset || string.IsNullOrWhiteSpace(_downloadUrl))
        {
            Process.Start(new ProcessStartInfo(LatestReleasePageUrl) { UseShellExecute = true });
            Close();
            return;
        }

        _updateBtn.IsEnabled = false;
        _laterBtn.IsEnabled = false;
        _statusText.Text = AppLocalization.Get("update_downloading");
        _statusText.Visibility = Visibility.Visible;
        _progressBar.Visibility = Visibility.Visible;

        try
        {
            string tempInstallerPath = Path.Combine(Path.GetTempPath(), $"StreamOverlayController-Update-{Guid.NewGuid():N}.exe");

            using var response = await Http.GetAsync(_downloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(tempInstallerPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            byte[] buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                totalRead += bytesRead;

                if (totalBytes.HasValue && totalBytes.Value > 0)
                {
                    double pct = (double)totalRead / totalBytes.Value * 100.0;
                    _progressBar.Value = pct;
                    _statusText.Text = AppLocalization.Format("update_downloading_pct", (int)pct);
                }
            }

            await fileStream.FlushAsync();
            fileStream.Close();

            _statusText.Text = AppLocalization.Get("update_installing");
            _log?.Invoke(AppLocalization.Get("log_update_starting"));

            Process.Start(new ProcessStartInfo
            {
                FileName = tempInstallerPath,
                Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true
            });

            _requestAppExit?.Invoke();
        }
        catch (Exception ex)
        {
            _log?.Invoke(AppLocalization.Format("log_update_error", ex.Message));
            Process.Start(new ProcessStartInfo(LatestReleasePageUrl) { UseShellExecute = true });
            Close();
        }
    }

    public static Task CheckInBackgroundAsync(Window owner, Action<string>? log, Action requestAppExit)
        => RunCheckAsync(owner, log, requestAppExit, delayMs: 2500);

    public static Task<bool?> CheckManuallyAsync(Window owner, Action<string>? log, Action requestAppExit)
        => RunCheckAsync(owner, log, requestAppExit, delayMs: 0);

    private static async Task<bool?> RunCheckAsync(Window owner, Action<string>? log, Action requestAppExit, int delayMs)
    {
        try
        {
            if (delayMs > 0)
                await Task.Delay(delayMs);

            string json = await Http.GetStringAsync(LatestReleaseApiUrl);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tagName = root.TryGetProperty("tag_name", out var tagProp) ? (tagProp.GetString() ?? "") : "";
            string body = root.TryGetProperty("body", out var bodyProp) ? (bodyProp.GetString() ?? "") : "";

            if (!IsNewerVersion(tagName, CurrentVersionString))
                return false;

            string installerUrl = "";
            if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var nameProp) ? (nameProp.GetString() ?? "") : "";
                    string url = asset.TryGetProperty("browser_download_url", out var urlProp) ? (urlProp.GetString() ?? "") : "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(url))
                    {
                        installerUrl = url;
                        break;
                    }
                }
            }

            bool hasExe = !string.IsNullOrWhiteSpace(installerUrl);
            string targetUrl = hasExe ? installerUrl : LatestReleasePageUrl;

            await owner.Dispatcher.InvokeAsync(() =>
            {
                if (!owner.IsLoaded)
                    return;

                var dialog = new UpdateCheckerDialog(tagName, body, targetUrl, hasExe, log, requestAppExit);
                if (owner.IsVisible)
                    dialog.Owner = owner;
                dialog.ShowDialog();
            });

            return true;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsNewerVersion(string remoteTag, string localVersionStr)
    {
        string cleanRemote = remoteTag.Trim().TrimStart('v', 'V');
        int dashIdx = cleanRemote.IndexOf('-');
        if (dashIdx > 0)
            cleanRemote = cleanRemote[..dashIdx];

        if (Version.TryParse(cleanRemote, out var remoteVer) &&
            Version.TryParse(localVersionStr, out var localVer))
        {
            return remoteVer > localVer;
        }

        return false;
    }
}