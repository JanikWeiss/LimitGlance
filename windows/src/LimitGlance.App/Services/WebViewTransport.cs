using System.Text.Json;
using System.Windows;
using LimitGlance.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace LimitGlance.App.Services;

/// <summary>
/// Schickt die Anfragen an claude.ai über den eingebauten Edge-Browser (WebView2), in dem man sich angemeldet hat.
///
/// Warum: claude.ai lässt Anfragen eines normalen .NET-HTTP-Clients von Windows aus oft nicht durch (Cloudflare
/// erkennt, dass es kein Browser ist). Statt das zu umgehen, fragt die App einfach dort, wo man angemeldet ist:
/// im selben Browserprofil, mit denselben Cookies, per fetch() auf derselben Seite. Das ist genau der Weg,
/// auf dem auch claude.ai/settings/usage seine Zahlen lädt. Es wird nichts gelöst, gefälscht oder versteckt umgangen.
///
/// Das Browserfenster bleibt unsichtbar und wird nur einmal angelegt. Alles läuft im UI-Thread.
/// </summary>
public sealed class WebViewTransport : IRequestTransport
{
    private const string Origin = "https://claude.ai";
    // Kleine, statische Seite derselben Herkunft, damit fetch() als "same-origin" läuft.
    private const string AnchorUrl = Origin + "/robots.txt";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Window? _window;
    private WebView2? _web;
    private readonly Dictionary<string, TaskCompletionSource<TransportResponse>> _pending = new();

    public Task<TransportResponse> GetAsync(string url, Credentials creds, CancellationToken ct)
    {
        var dispatcher = Application.Current?.Dispatcher ?? throw new InvalidOperationException("Kein UI-Thread");
        return dispatcher.InvokeAsync(() => GetOnUiAsync(url, creds, ct)).Task.Unwrap();
    }

    /// <summary>Beim Abmelden: Cookies im Browserprofil löschen.</summary>
    public async Task ClearAsync()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null) return;
        await dispatcher.InvokeAsync(() =>
        {
            try { _web?.CoreWebView2?.CookieManager.DeleteAllCookies(); }
            catch (Exception e) { Log.Error("Browser-Cookies nicht gelöscht", e); }
        });
    }

    private async Task<TransportResponse> GetOnUiAsync(string url, Credentials creds, CancellationToken ct)
    {
        if (!url.StartsWith(Origin + "/api/", StringComparison.Ordinal))
            throw new ArgumentException("Nur Adressen unter claude.ai/api/ erlaubt", nameof(url));

        await _gate.WaitAsync(ct);
        try
        {
            var core = await EnsureAsync();
            SyncSessionCookie(core, creds);

            if (!(core.Source ?? "").StartsWith(Origin + "/", StringComparison.Ordinal))
                await NavigateAsync(core, AnchorUrl, ct);

            var id = Guid.NewGuid().ToString("N");
            var tcs = new TaskCompletionSource<TransportResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = tcs;
            try
            {
                var script = $$"""
                    (() => {
                      const id = {{JsonSerializer.Serialize(id)}};
                      const send = (s, b, ra) => window.chrome.webview.postMessage(JSON.stringify({ id, s, b, ra }));
                      fetch({{JsonSerializer.Serialize(url)}}, { credentials: "include", redirect: "manual", cache: "no-store",
                                                                headers: { "accept": "application/json" } })
                        .then(r => r.text().then(b => send(r.status, b, r.headers.get("retry-after"))))
                        .catch(e => send(0, String(e), null));
                      return true;
                    })()
                    """;
                await core.ExecuteScriptAsync(script);

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(25));
                await using (timeout.Token.Register(() => tcs.TrySetResult(new TransportResponse(0, "timeout"))))
                {
                    var response = await tcs.Task;
                    await ReadSessionCookieAsync(core, creds);
                    return response;
                }
            }
            finally
            {
                _pending.Remove(id);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<CoreWebView2> EnsureAsync()
    {
        if (_web?.CoreWebView2 is { } existing) return existing;

        _window = new Window
        {
            Width = 400, Height = 300, Left = -10000, Top = -10000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None,
            Visibility = Visibility.Hidden, Title = "LimitGlance (unsichtbar)",
        };
        _web = new WebView2();
        _window.Content = _web;
        _window.Show();
        _window.Hide();
        await _web.EnsureCoreWebView2Async(await WebViewEnvironment.CreateAsync());
        var core = _web.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.WebMessageReceived += OnMessage;
        core.ProcessFailed += (_, e) =>
        {
            Log.Error($"Unsichtbarer Browser abgestürzt ({e.ProcessFailedKind}), wird neu angelegt");
            foreach (var t in _pending.Values) t.TrySetResult(new TransportResponse(0, "browser process failed"));
            Reset();
        };
        Log.Info("Unsichtbarer Browser für Abrufe bereit");
        return core;
    }

    private void Reset()
    {
        try { _web?.Dispose(); } catch { }
        try { _window?.Close(); } catch { }
        _web = null;
        _window = null;
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Nur Antworten von claude.ai annehmen.
        if (!e.Source.StartsWith(Origin + "/", StringComparison.Ordinal)) return;
        try
        {
            using var doc = JsonDocument.Parse(e.TryGetWebMessageAsString());
            var root = doc.RootElement;
            var id = root.GetProperty("id").GetString() ?? "";
            if (!_pending.TryGetValue(id, out var tcs)) return;
            var status = root.GetProperty("s").GetInt32();
            var body = root.GetProperty("b").GetString() ?? "";
            TimeSpan? retry = null;
            if (root.TryGetProperty("ra", out var ra) && ra.ValueKind == JsonValueKind.String
                && int.TryParse(ra.GetString(), out var sec) && sec > 0)
                retry = TimeSpan.FromSeconds(sec);
            tcs.TrySetResult(new TransportResponse(status, body, retry));
        }
        catch (Exception ex)
        {
            Log.Error("Antwort aus dem Browser nicht lesbar", ex);
        }
    }

    private static async Task NavigateAsync(CoreWebView2 core, string url, CancellationToken ct)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(object? s, CoreWebView2NavigationCompletedEventArgs e) => done.TrySetResult(e.IsSuccess);
        core.NavigationCompleted += Handler;
        try
        {
            core.Navigate(url);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await using (timeout.Token.Register(() => done.TrySetResult(false)))
            {
                if (!await done.Task) Log.Info("Unsichtbarer Browser: claude.ai nicht vollständig geladen");
            }
        }
        finally
        {
            core.NavigationCompleted -= Handler;
        }
    }

    /// <summary>
    /// Der Browser hat seine eigenen Cookies. Fehlt dort die Anmeldung (z. B. nach einem Update), wird der
    /// gespeicherte sessionKey eingetragen. Sonst bleibt der Browser maßgeblich.
    /// </summary>
    private static void SyncSessionCookie(CoreWebView2 core, Credentials creds)
    {
        if (!creds.IsValid) return;
        var c = core.CookieManager.CreateCookie("sessionKey", creds.SessionKey, ".claude.ai", "/");
        c.IsSecure = true;
        c.IsHttpOnly = true;
        c.SameSite = CoreWebView2CookieSameSiteKind.Lax;
        core.CookieManager.AddOrUpdateCookie(c);
    }

    /// <summary>Erneuert claude.ai den sessionKey, wird der neue Wert übernommen und später gespeichert.</summary>
    private static async Task ReadSessionCookieAsync(CoreWebView2 core, Credentials creds)
    {
        try
        {
            var cookies = await core.CookieManager.GetCookiesAsync(Origin);
            var key = cookies.FirstOrDefault(c => c.Name == "sessionKey")?.Value;
            if (!string.IsNullOrEmpty(key)) creds.SessionKey = key;
        }
        catch { }
    }
}
