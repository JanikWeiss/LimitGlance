using System.Text.Json;
using System.Windows;
using LimitGlance.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace LimitGlance.App.Services;

/// <summary>
/// Ausweichweg, wenn Cloudflare direkte Anfragen blockiert: Die Adresse wird in einem unsichtbaren
/// WebView2 (dem Edge-Browser von Windows) geöffnet. Der besteht die Prüfung wie ein normaler Browser.
/// Anschließend werden die neuen Cloudflare-Cookies übernommen, damit die nächsten Abrufe wieder direkt klappen.
/// </summary>
public sealed class WebViewFetcher : IBrowserFetcher
{
    private readonly Func<Credentials?> _credentials;

    public WebViewFetcher(Func<Credentials?> credentials) => _credentials = credentials;

    public static async Task<CoreWebView2Environment> CreateEnvironmentAsync() =>
        await CoreWebView2Environment.CreateAsync(null, Storage.WebViewFolder);

    public Task<(int Status, string Body)> FetchAsync(string url, CancellationToken ct) =>
        Application.Current.Dispatcher.InvokeAsync(() => FetchOnUiAsync(url, ct)).Task.Unwrap();

    private async Task<(int, string)> FetchOnUiAsync(string url, CancellationToken ct)
    {
        var window = new Window
        {
            Width = 400, Height = 300, Left = -10000, Top = -10000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None,
            Visibility = Visibility.Hidden,
        };
        var webView = new WebView2();
        window.Content = webView;
        try
        {
            window.Show();
            window.Hide();
            await webView.EnsureCoreWebView2Async(await CreateEnvironmentAsync());
            var core = webView.CoreWebView2;

            var creds = _credentials();
            if (creds is not null && creds.IsValid)
            {
                var c = core.CookieManager.CreateCookie("sessionKey", creds.SessionKey, ".claude.ai", "/");
                c.IsSecure = true;
                c.IsHttpOnly = true;
                core.CookieManager.AddOrUpdateCookie(c);
            }

            core.Navigate(url);

            // Bis zu 25 Sekunden warten, bis statt der Cloudflare-Seite JSON angezeigt wird.
            var deadline = DateTime.UtcNow.AddSeconds(25);
            while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
            {
                await Task.Delay(700, ct);
                string raw;
                try { raw = await core.ExecuteScriptAsync("document.body ? document.body.innerText : ''"); }
                catch { continue; }
                var text = JsonSerializer.Deserialize<string>(raw) ?? "";
                var trimmed = text.TrimStart();
                if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
                {
                    await CopyCookiesAsync(core);
                    return (200, text);
                }
            }
            return (403, "<html>cloudflare</html>");
        }
        finally
        {
            webView.Dispose();
            window.Close();
        }
    }

    private async Task CopyCookiesAsync(CoreWebView2 core)
    {
        var creds = _credentials();
        if (creds is null) return;
        var cookies = await core.CookieManager.GetCookiesAsync("https://claude.ai");
        foreach (var c in cookies)
        {
            if (c.Name == "sessionKey") creds.SessionKey = c.Value;
            else if (Credentials.IsUsefulCookie(c.Name)) creds.Cookies[c.Name] = c.Value;
        }
        creds.UserAgent = core.Settings.UserAgent;
    }
}
