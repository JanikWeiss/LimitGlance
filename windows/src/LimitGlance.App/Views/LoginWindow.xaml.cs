using System.Windows;
using System.Windows.Threading;
using LimitGlance.App.Services;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App.Views;

/// <summary>
/// Anmeldung direkt bei claude.ai in einem eingebetteten Edge-Fenster (WebView2).
/// Sobald claude.ai das Cookie "sessionKey" setzt, wird es übernommen und geprüft. Das Passwort sieht die App nie.
/// </summary>
public partial class LoginWindow : Window
{
    private readonly UsageService _service;
    private readonly DispatcherTimer _cookieTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _validating;
    private string? _rejectedKey;

    public LoginWindow(UsageService service)
    {
        InitializeComponent();
        _service = service;
        TitleText.Text = T("login.title");
        HintText.Text = T("login.hint");
        ManualToggle.Content = T("login.manual");
        ManualHint.Text = T("login.manual.hint");
        SourceInitialized += (_, _) => Native.StyleWindow(this, rounded: false);
        Loaded += async (_, _) => await InitAsync();
        Closed += (_, _) => _cookieTimer.Stop();
        _cookieTimer.Tick += async (_, _) => await CheckCookiesAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            await Web.EnsureCoreWebView2Async(await WebViewFetcher.CreateEnvironmentAsync());
            Web.CoreWebView2.NavigationCompleted += (_, _) => Loading.Visibility = Visibility.Collapsed;
            Web.CoreWebView2.NavigationStarting += (_, _) => Loading.Visibility = Visibility.Visible;
            Web.CoreWebView2.Navigate("https://claude.ai/login");
            _cookieTimer.Start();
        }
        catch (Exception e)
        {
            // Meist fehlt die WebView2-Laufzeit (auf Windows 10/11 normalerweise vorinstalliert).
            ShowStatus("WebView2: " + e.Message, error: true);
            ManualPanel.Visibility = Visibility.Visible;
        }
    }

    private async Task CheckCookiesAsync()
    {
        if (_validating || Web.CoreWebView2 is null) return;
        var cookies = await Web.CoreWebView2.CookieManager.GetCookiesAsync("https://claude.ai");
        var session = cookies.FirstOrDefault(c => c.Name == "sessionKey");
        if (session is null || string.IsNullOrEmpty(session.Value) || session.Value == _rejectedKey) return;

        var creds = Credentials.FromCookies(cookies.Select(c => new KeyValuePair<string, string>(c.Name, c.Value)),
            Web.CoreWebView2.Settings.UserAgent);
        await ValidateAsync(creds);
    }

    private async Task ValidateAsync(Credentials creds)
    {
        _validating = true;
        _cookieTimer.Stop();
        ShowStatus(T("login.validating"));
        try
        {
            var snap = await _service.ValidateAsync(creds);
            ShowStatus(T("login.success", creds.OrganizationName ?? ""));
            _service.SignIn(creds, snap);
            await Task.Delay(700);
            DialogResult = true;
        }
        catch (UsageException e)
        {
            ShowStatus(e.UserMessage, error: true);
            _validating = false;
            // Abgelehnte Sitzung merken und weiter auf eine neue Anmeldung im Fenster warten.
            // Bei anderen Fehlern (Netz, Drosselung) nicht jede Sekunde neu versuchen.
            if (e.RequiresSignIn) _rejectedKey = creds.SessionKey;
            else _cookieTimer.Interval = TimeSpan.FromSeconds(15);
            _cookieTimer.Start();
        }
        catch (InvalidOperationException)
        {
            // Fenster wurde nicht als Dialog geöffnet
            Close();
        }
    }

    private void ShowStatus(string text, bool error = false)
    {
        StatusText.Text = text;
        StatusText.Foreground = error ? new System.Windows.Media.SolidColorBrush(Theme.Critical) : (System.Windows.Media.Brush)FindResource("TextBrush");
        StatusText.Visibility = Visibility.Visible;
    }

    private void ManualToggle_Click(object sender, RoutedEventArgs e) =>
        ManualPanel.Visibility = ManualPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private async void ManualOk_Click(object sender, RoutedEventArgs e)
    {
        var key = ManualKey.Password.Trim();
        if (key.StartsWith("sessionKey=", StringComparison.Ordinal)) key = key["sessionKey=".Length..];
        if (key.Length < 20) return;
        await ValidateAsync(new Credentials { SessionKey = key });
    }
}
