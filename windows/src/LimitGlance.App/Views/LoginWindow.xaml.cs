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
            Log.Info("Anmeldefenster: starte WebView2");
            await Web.EnsureCoreWebView2Async(await WebViewFetcher.CreateEnvironmentAsync());
            Log.Info($"Anmeldefenster: WebView2 {Web.CoreWebView2.Environment.BrowserVersionString} bereit");
            Web.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                Loading.Visibility = Visibility.Collapsed;
                if (!args.IsSuccess) Log.Info($"Anmeldefenster: Seite nicht geladen ({args.WebErrorStatus}, HTTP {args.HttpStatusCode})");
            };
            Web.CoreWebView2.NavigationStarting += (_, args) =>
            {
                Loading.Visibility = Visibility.Visible;
                // Nur die Adresse ohne Parameter loggen, damit keine Codes oder Tokens in der Datei landen.
                if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var u)) Log.Info($"Anmeldefenster: öffne {u.Host}{u.AbsolutePath}");
            };
            Web.CoreWebView2.ProcessFailed += (_, args) =>
            {
                Log.Error($"Anmeldefenster: WebView2-Prozess abgestürzt ({args.ProcessFailedKind}, {args.Reason}, Code {args.ExitCode})");
                _cookieTimer.Stop();
                ShowStatus(T("login.webviewFailed"), error: true);
                ManualPanel.Visibility = Visibility.Visible;
            };
            Web.CoreWebView2.Navigate("https://claude.ai/login");
            _cookieTimer.Start();
        }
        catch (Exception e)
        {
            // Meist fehlt die WebView2-Laufzeit (auf Windows 10/11 normalerweise vorinstalliert).
            Log.Error("Anmeldefenster: WebView2 konnte nicht gestartet werden", e);
            ShowStatus("WebView2: " + e.Message, error: true);
            ManualPanel.Visibility = Visibility.Visible;
        }
    }

    private async Task CheckCookiesAsync()
    {
        if (_validating || Web.CoreWebView2 is null) return;
        List<Microsoft.Web.WebView2.Core.CoreWebView2Cookie> cookies;
        try { cookies = await Web.CoreWebView2.CookieManager.GetCookiesAsync("https://claude.ai"); }
        catch (Exception e)
        {
            // z. B. wenn der Browserprozess gerade neu startet oder das Fenster geschlossen wird
            Log.Error("Anmeldefenster: Cookies nicht lesbar", e);
            return;
        }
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
            Log.Info("Anmeldung erkannt, prüfe Zugang");
            var snap = await _service.ValidateAsync(creds);
            Log.Info("Anmeldung erfolgreich");
            ShowStatus(T("login.success", creds.OrganizationName ?? ""));
            _service.SignIn(creds, snap);
            await Task.Delay(700);
            try { DialogResult = true; }
            catch (InvalidOperationException) { Close(); } // Fenster wurde nicht als Dialog geöffnet
        }
        catch (UsageException e)
        {
            Log.Error($"Anmeldung abgelehnt: {e.Kind}, HTTP {e.StatusCode?.ToString() ?? "-"}");
            ShowStatus(e.UserMessage, error: true);
            _validating = false;
            // Abgelehnte Sitzung merken und weiter auf eine neue Anmeldung im Fenster warten.
            // Bei anderen Fehlern (Netz, Drosselung) nicht jede Sekunde neu versuchen.
            if (e.RequiresSignIn) _rejectedKey = creds.SessionKey;
            else _cookieTimer.Interval = TimeSpan.FromSeconds(15);
            _cookieTimer.Start();
        }
        catch (Exception e)
        {
            // Unerwartete Fehler (Netz, Zeitüberschreitung, unbekannte Antwort): anzeigen und später erneut versuchen,
            // statt die App zu beenden.
            Log.Error("Anmeldung: Prüfung fehlgeschlagen", e);
            ShowStatus(e.Message, error: true);
            _validating = false;
            _cookieTimer.Interval = TimeSpan.FromSeconds(15);
            _cookieTimer.Start();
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
