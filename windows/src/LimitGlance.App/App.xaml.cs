using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using LimitGlance.App.Services;
using LimitGlance.App.Views;
using Microsoft.Win32;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App;

/// <summary>
/// Einstiegspunkt: Die App hat kein Hauptfenster, nur das Symbol unten rechts in der Taskleiste.
/// Linksklick öffnet das Popup, Rechtsklick das Menü.
/// </summary>
public partial class App : Application
{
    private Mutex? _singleInstance;
    private TaskbarIcon? _tray;
    private TaskbarIcon? _trayWeekly; // nur bei Stil "twoNumbers": zweites Symbol mit der Wochenzahl
    private UsageService? _service;
    private FlyoutWindow? _flyout;
    private SettingsWindow? _settings;
    private LoginWindow? _login;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        InstallCrashHandlers();

        // Vorschaubilder mit Beispieldaten erzeugen und beenden: LimitGlance.exe --render-screenshots <Ordner>
        var renderIndex = Array.IndexOf(e.Args, "--render-screenshots");
        if (renderIndex >= 0 && renderIndex + 1 < e.Args.Length)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _rendering = true;
            Dispatcher.BeginInvoke(async () =>
            {
                var code = 0;
                try { await Screenshots.RunAsync(e.Args[renderIndex + 1]); }
                catch (Exception ex) { Console.Error.WriteLine(ex); code = 1; }
                Shutdown(code);
            });
            return;
        }

        _singleInstance = new Mutex(true, @"Local\LimitGlance.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            // Läuft schon (vielleicht nur als Symbol im Überlauf der Taskleiste versteckt):
            // die laufende App bitten, sich zu zeigen, statt wortlos nichts zu tun.
            try
            {
                if (EventWaitHandle.TryOpenExisting(ShowSignalName, out var signal)) { signal.Set(); signal.Dispose(); }
            }
            catch { }
            Shutdown();
            return;
        }
        ListenForSecondStart();

        Log.Info($"Start {typeof(App).Assembly.GetName().Version} auf {Environment.OSVersion.VersionString}, {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
        var settings = Storage.LoadSettings();
        Theme.ApplyColors(settings.Colors);
        Theme.Apply();
        _service = new UsageService(settings);
        _flyout = new FlyoutWindow(_service);
        _flyout.SignInRequested += ShowLogin;
        _flyout.SettingsRequested += ShowSettings;

        CreateTrayIcons(settings.TrayStyle == "twoNumbers");
        ScheduleTrayPromotion();

        _service.Changed += UpdateTray;
        _service.NotificationDue += n =>
            _tray?.ShowNotification(n.Title, n.Body, NotificationIcon.Info);
        UpdateTray();

        SystemEvents.PowerModeChanged += (_, args) =>
        {
            // Nach dem Standby ein paar Sekunden warten, bis das WLAN wieder verbunden ist.
            if (args.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                _service.Kick();
            });
        };
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            Theme.Apply();
            UpdateTray();
        });

        // Das Symbol jede Minute neu zeichnen (z. B. fällt der Balken nach einem Reset auf 0).
        var redraw = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        redraw.Tick += (_, _) => UpdateTray();
        redraw.Start();

        _service.Start();
        Log.Info($"Bereit nach {(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds:F0} ms (Start bis Symbole)");

        if (!_service.IsSignedIn)
        {
            // Beim ersten Start direkt anmelden lassen.
            ShowLogin();
        }
        else if (!settings.FirstRunDone)
        {
            settings.FirstRunDone = true;
            Storage.SaveSettings(settings);
        }
    }

    private const string ShowSignalName = @"Local\LimitGlance.Show";
    private EventWaitHandle? _showSignal;

    /// <summary>Wartet im Hintergrund darauf, dass LimitGlance ein zweites Mal gestartet wird, und zeigt dann das Popup bzw. die Anmeldung.</summary>
    private void ListenForSecondStart()
    {
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        var thread = new Thread(() =>
        {
            try
            {
                while (_showSignal.WaitOne())
                    Dispatcher.BeginInvoke(() =>
                    {
                        Log.Info("Zweiter Start erkannt, zeige App");
                        if (_service is { IsSignedIn: false }) ShowLogin();
                        else _flyout?.ShowFlyout();
                    });
            }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true, Name = "LimitGlance.ShowSignal" };
        thread.Start();
    }

    private bool _showingError;
    private bool _rendering;

    /// <summary>
    /// Fängt Fehler ab, die sonst die ganze App wortlos beenden würden: Fehler im UI-Thread werden geloggt
    /// und angezeigt, die App läuft weiter. Fehler in anderen Threads werden vor dem Beenden noch geloggt.
    /// </summary>
    private void InstallCrashHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Unbehandelter Fehler im UI-Thread", args.Exception);
            args.Handled = true;
            if (_rendering)
            {
                // Vorschaubilder in CI: Fehler sichtbar machen und mit Fehlercode beenden statt eine Meldung zu zeigen.
                Console.Error.WriteLine(args.Exception);
                Shutdown(1);
                return;
            }
            ShowError(args.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error($"Unbehandelter Fehler (App wird beendet: {args.IsTerminating})", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unbeobachteter Fehler in einer Hintergrundaufgabe", args.Exception);
            args.SetObserved();
        };
    }

    private void ShowError(Exception ex)
    {
        if (_showingError) return; // nicht mehrere Meldungen übereinander stapeln
        _showingError = true;
        try
        {
            var inner = ex is AggregateException { InnerException: { } i } ? i : ex;
            MessageBox.Show(T("error.unexpected.body", inner.Message, Log.FilePath), T("error.unexpected.title"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }
        finally { _showingError = false; }
    }

    private ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        MenuItem Item(string text, Action action)
        {
            var mi = new MenuItem { Header = text };
            mi.Click += (_, _) => action();
            return mi;
        }
        menu.Items.Add(Item(T("action.refresh"), () => _ = _service?.RefreshNowAsync()));
        menu.Items.Add(Item(T("action.openUsagePage"), () =>
            Process.Start(new ProcessStartInfo("https://claude.ai/settings/usage") { UseShellExecute = true })));
        menu.Items.Add(Item(T("action.settings"), ShowSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(T("action.quit"), Quit));
        return menu;
    }

    private void ToggleFlyout()
    {
        if (_flyout is null) return;
        if (_flyout.IsVisible) _flyout.HideFlyout();
        else if (!_flyout.JustHidden) _flyout.ShowFlyout();
    }

    private static Guid SessionIconId => H.NotifyIcon.Core.TrayIcon.CreateUniqueGuidFromString(Environment.ProcessPath + "#session");
    private static Guid WeeklyIconId => H.NotifyIcon.Core.TrayIcon.CreateUniqueGuidFromString(Environment.ProcessPath + "#weekly");

    private TaskbarIcon NewTrayIcon(Guid id)
    {
        // Feste ID je Symbol, damit Windows sich Position und "immer anzeigen" merkt.
        var icon = new TaskbarIcon
        {
            Id = id,
            ToolTipText = "LimitGlance",
            NoLeftClickDelay = true,
            ContextMenu = BuildMenu(),
        };
        icon.TrayLeftMouseUp += (_, _) => ToggleFlyout();
        icon.ForceCreate(enablesEfficiencyMode: false);
        return icon;
    }

    /// <summary>
    /// Legt die Symbole an. Windows setzt ein neues Symbol links neben die vorhandenen. Damit links 5 Stunden und
    /// rechts die Woche steht, wird zuerst das Wochen-Symbol angelegt und danach das 5-Stunden-Symbol.
    /// </summary>
    private void CreateTrayIcons(bool withWeekly)
    {
        _tray?.Dispose();
        _trayWeekly?.Dispose();
        _tray = null;
        _trayWeekly = null;
        if (withWeekly) _trayWeekly = NewTrayIcon(WeeklyIconId);
        _tray = NewTrayIcon(SessionIconId);
    }

    /// <summary>Kurz nach dem Anlegen kennt Windows die Symbole; dann einmalig auf "immer anzeigen" setzen.</summary>
    private void ScheduleTrayPromotion()
    {
        foreach (var seconds in new[] { 3, 20 })
        {
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (TrayPromotion.PromoteOwnIcons(new[] { SessionIconId, WeeklyIconId }))
                {
                    // Neu anmelden, damit Windows die Einstellung sofort anwendet.
                    CreateTrayIcons(_trayWeekly is not null);
                    UpdateTray();
                }
            };
            timer.Start();
        }
    }

    private void UpdateTray()
    {
        if (_service is null) return;
        var wantWeekly = _service.Settings.TrayStyle == "twoNumbers";
        if (_tray is null || wantWeekly != (_trayWeekly is not null))
        {
            CreateTrayIcons(wantWeekly);
            ScheduleTrayPromotion();
        }

        TrayIconRenderer.Apply(_tray!, TrayIconRenderer.Render(_service.Snapshot, _service.Settings.TrayStyle,
            _service.IsSignedIn, _service.LastError is not null, TrayIconRenderer.TrayPixelSize));
        var tip = FlyoutViewModel.Tooltip(_service);
        _tray!.ToolTipText = tip;
        if (_trayWeekly is not null)
        {
            TrayIconRenderer.Apply(_trayWeekly, TrayIconRenderer.RenderWeekly(_service.Snapshot, _service.IsSignedIn, TrayIconRenderer.TrayPixelSize));
            _trayWeekly.ToolTipText = tip;
        }
    }

    private void ShowLogin()
    {
        if (_service is null) return;
        if (_login is not null) { _login.Activate(); return; }
        _login = new LoginWindow(_service);
        _login.Closed += (_, _) => _login = null;
        _login.ShowDialog();
        if (_service.IsSignedIn) _flyout?.ShowFlyout();
    }

    private void ShowSettings()
    {
        if (_service is null) return;
        if (_settings is not null) { _settings.Activate(); return; }
        _settings = new SettingsWindow(_service);
        _settings.SettingsChanged += () => { UpdateTray(); _service.Kick(); };
        _settings.SignedOut += UpdateTray;
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    private void Quit()
    {
        _trayWeekly?.Dispose();
        _tray?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Info($"Beendet (Code {e.ApplicationExitCode})");
        _trayWeekly?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        _showSignal?.Dispose();
        base.OnExit(e);
    }
}
