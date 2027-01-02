using Microsoft.Web.WebView2.Core;

namespace StreamOverlayController;

public partial class TikTokLoginDialog : Window
{
    public string SessionId { get; private set; } = "";
    public string TargetIdc { get; private set; } = "";
    public string Username { get; private set; } = "";

    private readonly string _userDataFolder;
    private bool _completed;

    public TikTokLoginDialog(string appDataDir)
    {
        InitializeComponent();
        DialogTitleText.Text = AppLocalization.Get("tiktok_dialog_title");
        StatusText.Text = AppLocalization.Get("tiktok_dialog_hint");
        _userDataFolder = Path.Combine(appDataDir, "WebView2_TikTokLogin");
        Loaded += TikTokLoginDialog_Loaded;
    }

    private async void TikTokLoginDialog_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: _userDataFolder);
            await Browser.EnsureCoreWebView2Async(env);
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            Browser.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
            Browser.CoreWebView2.Settings.AreHostObjectsAllowed = false;

            Browser.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
            Browser.Source = new Uri("https://www.tiktok.com/login");
        }
        catch (Exception ex)
        {
            StatusText.Text = $"WebView2 hiba: {ex.Message}";
            StatusText.Foreground = new SolidColorBrush(WpfColor.FromRgb(248, 113, 113));
        }
    }

    private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_completed)
            return;

        try
        {
            var cookies = await Browser.CoreWebView2.CookieManager.GetCookiesAsync("https://www.tiktok.com");
            string sessionId = cookies.FirstOrDefault(c => c.Name == "sessionid")?.Value ?? "";
            string targetIdc = cookies.FirstOrDefault(c => c.Name == "tt-target-idc")?.Value ?? "";

            if (string.IsNullOrWhiteSpace(sessionId))
                return;

            SessionId = sessionId;
            TargetIdc = targetIdc;

            string url = Browser.Source?.ToString() ?? "";
            var m = Regex.Match(url, @"tiktok\.com/@([A-Za-z0-9._-]+)", RegexOptions.IgnoreCase);
            string candidateUsername;
            if (m.Success)
            {
                candidateUsername = m.Groups[1].Value;
            }
            else
            {
                string raw = await Browser.CoreWebView2.ExecuteScriptAsync(
                    "(() => { try { return window.__UNIVERSAL_DATA_FOR_REHYDRATION__?.['__DEFAULT_SCOPE__']?.['webapp.app-context']?.user?.uniqueId || ''; } catch { return ''; } })()");
                candidateUsername = raw?.Trim().Trim('"') ?? "";
            }
            Username = Regex.IsMatch(candidateUsername, @"^[A-Za-z0-9._-]+$") ? candidateUsername : "";

            _completed = true;
            DialogResult = true;
            Close();
        }
        catch
        {
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}