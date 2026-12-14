using System.Windows;
using LimitGlance.Core;

namespace LimitGlance.App.Services;

/// <summary>
/// Hält den aktuellen Stand und aktualisiert ihn im Hintergrund (Intervall aus den Einstellungen,
/// bei Fehlern mit wachsender Pause, kurz nach jedem Reset einmal extra).
/// </summary>
public sealed class UsageService
{
    private readonly ClaudeWebClient _client;
    private readonly WebViewTransport _transport = new();
    private readonly RefreshPolicy _policy = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _loopCts;
    private DateTimeOffset _lastManualRefresh = DateTimeOffset.MinValue;

    public Credentials? Credentials { get; private set; }
    public UsageSnapshot? Snapshot { get; private set; }
    public UsageException? LastError { get; private set; }
    public bool IsRefreshing { get; private set; }
    public AppSettings Settings { get; }
    public NotificationPlanner Notifications { get; } = new();

    /// <summary>Wird auf dem UI-Thread ausgelöst, wenn sich etwas geändert hat.</summary>
    public event Action? Changed;
    public event Action<PlannedNotification>? NotificationDue;

    public UsageService(AppSettings settings)
    {
        Settings = settings;
        Credentials = Storage.LoadCredentials();
        Snapshot = Credentials is null ? null : Storage.LoadSnapshot();
        _client = new ClaudeWebClient(transport: _transport);
        ApplySettings();
        Notifications.Restore(settings.SentNotificationKeys);
        // Netz zurück (WLAN wieder verbunden, nach dem Standby): gleich aktualisieren, wenn es vorher daran scheiterte.
        System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (_, e) =>
        {
            if (!e.IsAvailable || IsDemo) return;
            if (LastError?.Kind is not (UsageErrorKind.Offline or UsageErrorKind.Network)) return;
            Application.Current?.Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                Log.Info("Netz wieder da, aktualisiere");
                Start();
            });
        };
    }

    /// <summary>Hat der Rechner gerade irgendeine Netzverbindung?</summary>
    private static bool IsOnline()
    {
        try { return System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(); }
        catch { return true; }
    }

    public bool IsSignedIn => Credentials?.IsValid == true;

    /// <summary>True, solange Beispieldaten angezeigt werden (Screenshots). Dann wird nichts abgerufen und nichts gespeichert.</summary>
    public bool IsDemo { get; private set; }

    public void EnterDemo(DemoScenario scenario)
    {
        IsDemo = true;
        _loopCts?.Cancel();
        var snap = scenario.Snapshot(DateTimeOffset.UtcNow);
        Credentials = scenario.SignedIn()
            ? new Credentials { SessionKey = "demo", OrganizationId = "demo", OrganizationName = snap?.OrganizationName }
            : null;
        Snapshot = snap;
        LastError = scenario.Error();
        IsRefreshing = false;
        RaiseChanged();
    }

    public void ApplySettings()
    {
        _policy.Interval = TimeSpan.FromMinutes(Math.Max(5, Settings.IntervalMinutes));
        Notifications.NotifySession = Settings.NotifySession;
        Notifications.NotifyWeekly = Settings.NotifyWeekly;
        Notifications.NotifyReset = Settings.NotifyReset;
    }

    public void Start()
    {
        if (IsDemo) return;
        _loopCts?.Cancel();
        _loopCts = new CancellationTokenSource();
        _ = LoopAsync(_loopCts.Token);
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // Neustart der Schleife (Einstellungen geändert, Aufwachen): nicht sofort erneut abfragen,
            // wenn der letzte Versuch weniger als eine Minute her ist. So bleibt es bei wenigen Anfragen.
            var sinceLast = DateTimeOffset.UtcNow - _lastAttempt;
            if (IsSignedIn && sinceLast >= TimeSpan.FromMinutes(1)) await RefreshAsync();
            var delay = _policy.NextDelay(Snapshot, DateTimeOffset.UtcNow, LastError);
            if (sinceLast < TimeSpan.FromMinutes(1) && sinceLast < delay) delay -= sinceLast;
            try { await Task.Delay(delay, ct); }
            catch (TaskCanceledException) { return; }
        }
    }

    /// <summary>Manuelles Aktualisieren (höchstens alle 10 Sekunden).</summary>
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;

    /// <summary>Beim Öffnen des Popups: nur abrufen, wenn der Stand älter als 5 Minuten ist und kein Versuch gerade erst lief.</summary>
    public async Task RefreshIfStaleAsync()
    {
        if (Snapshot is { } s && DateTimeOffset.UtcNow - s.FetchedAt < RefreshPolicy.MinimumInterval) return;
        if (DateTimeOffset.UtcNow - _lastAttempt < TimeSpan.FromMinutes(1)) return;
        await RefreshAsync();
    }

    public async Task RefreshNowAsync()
    {
        if (DateTimeOffset.UtcNow - _lastManualRefresh < TimeSpan.FromSeconds(10)) return;
        _lastManualRefresh = DateTimeOffset.UtcNow;
        await RefreshAsync();
    }

    /// <summary>Startet die Schleife neu, z. B. nach dem Aufwachen aus dem Standby.</summary>
    public void Kick() => Start();

    public async Task RefreshAsync()
    {
        if (IsDemo || !await _gate.WaitAsync(0)) return;
        try
        {
            if (Credentials is not { IsValid: true } creds) return;
            // Ohne Netz gar nicht erst fragen. Zählt nicht als Fehlversuch und nicht als Abfrage.
            if (!IsOnline())
            {
                if (LastError is not { RequiresSignIn: true }) LastError = new UsageException(UsageErrorKind.Offline);
                RaiseChanged();
                return;
            }
            _lastAttempt = DateTimeOffset.UtcNow;
            IsRefreshing = true;
            RaiseChanged();
            try
            {
                var snap = await _client.FetchSnapshotAsync(creds);
                Snapshot = snap;
                LastError = null;
                _policy.RecordSuccess();
                Storage.SaveSnapshot(snap);
                foreach (var n in Notifications.Evaluate(snap, DateTimeOffset.UtcNow))
                    Application.Current.Dispatcher.Invoke(() => NotificationDue?.Invoke(n));
                Settings.SentNotificationKeys = Notifications.SentKeys.TakeLast(50).ToList();
                Storage.SaveSettings(Settings);
            }
            catch (UsageException e) when (e.Kind == UsageErrorKind.Network && !IsOnline())
            {
                // Netz ist während des Abrufs weggefallen: wie offline behandeln, kein Fehlversuch.
                Log.Info("Abruf ohne Netz abgebrochen");
                LastError = new UsageException(UsageErrorKind.Offline);
            }
            catch (UsageException e)
            {
                Log.Error($"Abruf fehlgeschlagen: {e.Kind}, HTTP {e.StatusCode?.ToString() ?? "-"}");
                LastError = e;
                _policy.RecordFailure();
            }
            catch (Exception e)
            {
                Log.Error("Abruf fehlgeschlagen (unerwartet)", e);
                LastError = new UsageException(UsageErrorKind.Network, e.Message, inner: e);
                _policy.RecordFailure();
            }
            finally
            {
                // Cookies können sich geändert haben (erneuerter sessionKey, Cloudflare).
                if (Credentials is not null) Storage.SaveCredentials(Credentials);
                IsRefreshing = false;
            }
            RaiseChanged();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void SignIn(Credentials creds, UsageSnapshot? firstSnapshot)
    {
        Credentials = creds;
        Storage.SaveCredentials(creds);
        if (firstSnapshot is not null)
        {
            Snapshot = firstSnapshot;
            Storage.SaveSnapshot(firstSnapshot);
        }
        LastError = null;
        _policy.RecordSuccess();
        RaiseChanged();
        Start();
    }

    public void SignOut()
    {
        Credentials = null;
        Snapshot = null;
        LastError = null;
        Storage.SaveCredentials(null);
        _ = _transport.ClearAsync();
        // Browserdaten des Login-Fensters löschen, damit die nächste Anmeldung frisch beginnt.
        try { if (System.IO.Directory.Exists(Storage.WebViewFolder)) System.IO.Directory.Delete(Storage.WebViewFolder, true); }
        catch { /* wird ggf. noch benutzt; beim nächsten Login egal */ }
        RaiseChanged();
    }

    public async Task<IReadOnlyList<Organization>> LoadOrganizationsAsync()
    {
        if (IsDemo || Credentials is not { IsValid: true } creds) return Array.Empty<Organization>();
        return await _client.GetOrganizationsAsync(creds);
    }

    public async Task SwitchOrganizationAsync(Organization org)
    {
        if (IsDemo || Credentials is null) return;
        Credentials.OrganizationId = org.Uuid;
        Credentials.OrganizationName = org.Name;
        Storage.SaveCredentials(Credentials);
        _lastManualRefresh = DateTimeOffset.MinValue;
        await RefreshAsync();
    }

    /// <summary>Prüft neue Anmeldedaten (vom Login-Fenster) und liefert den ersten Stand.</summary>
    public Task<UsageSnapshot> ValidateAsync(Credentials creds) => _client.FetchSnapshotAsync(creds);

    private void RaiseChanged()
    {
        var d = Application.Current?.Dispatcher;
        if (d is null) return;
        if (d.CheckAccess()) Changed?.Invoke();
        else d.BeginInvoke(() => Changed?.Invoke());
    }
}
