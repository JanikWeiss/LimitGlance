using System.Diagnostics;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LimitGlance.App.Services;

namespace LimitGlance.App.Views;

/// <summary>Das Popup über dem Taskleistensymbol.</summary>
public partial class FlyoutWindow : Window
{
    private readonly UsageService _service;
    private readonly FlyoutViewModel _vm = new();
    private readonly DispatcherTimer _ticker;
    private DateTime _hiddenAt = DateTime.MinValue;

    public event Action? SignInRequested;
    public event Action? SettingsRequested;

    public FlyoutWindow(UsageService service)
    {
        InitializeComponent();
        _service = service;
        DataContext = _vm;
        _ticker = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => _vm.Update(_service), Dispatcher);
        _service.Changed += OnServiceChanged;
        Deactivated += (_, _) => HideFlyout();
        // Wie andere Windows-Popups: Esc schließt.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Escape) return;
            e.Handled = true;
            HideFlyout();
        };
        SourceInitialized += (_, _) =>
        {
            Native.StyleWindow(this);
            // Windows 11: durchscheinender Acrylic-Hintergrund wie bei den Popups des Systems.
            if (UseBackdrop && Native.TryApplyAcrylic(this, ForceBackdrop))
            {
                Theme.UseAcrylicColors(this);
                HasBackdrop = true;
            }
        };
        // Hell/Dunkel gewechselt: Titelleisten-Farbe und Acrylic-Tönung nachziehen (nach Theme.Apply in App).
        Microsoft.Win32.UserPreferenceChangedEventHandler onPrefs = (_, _) => Dispatcher.BeginInvoke(() =>
        {
            Native.StyleWindow(this);
            if (HasBackdrop) Theme.UseAcrylicColors(this);
        });
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += onPrefs;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.UserPreferenceChanged -= onPrefs;
        _vm.Update(_service);
    }

    /// <summary>Acrylic-Hintergrund verwenden (aus für die gezeichneten Vorschaubilder, die keinen Desktop dahinter haben).</summary>
    public static bool UseBackdrop { get; set; } = true;

    /// <summary>Nur für Tests: Acrylic auch dann, wenn Transparenzeffekte in Windows aus sind.</summary>
    public static bool ForceBackdrop { get; set; }

    /// <summary>Hat dieses Fenster den Acrylic-Hintergrund bekommen?</summary>
    public bool HasBackdrop { get; private set; }

    /// <summary>Klick aufs Symbol, während das Popup gerade per Fokusverlust zugegangen ist, soll es nicht sofort wieder öffnen.</summary>
    public bool JustHidden => (DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300;

    private void OnServiceChanged()
    {
        _vm.Update(_service);
        var rotating = _service.IsRefreshing;
        if (rotating)
        {
            RefreshRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        else
        {
            RefreshRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
        }
    }

    public void ShowFlyout()
    {
        var watch = Stopwatch.StartNew();
        _vm.Update(_service);
        // Erst an die richtige Stelle, dann zeigen: Das Fenster selbst wird nie bewegt (das ruckelt unter Windows,
        // weil jeder Schritt ein Fenster-Verschieben wäre). Animiert wird nur der Inhalt, das macht die Grafikkarte.
        UpdateLayout();
        PlaceNearTray();
        Show();
        PlaceNearTray(); // Höhe steht erst nach dem ersten Anzeigen sicher fest
        Activate();
        _ticker.Start();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
        RootShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => LastOpenMs = watch.Elapsed.TotalMilliseconds);

        // Stand älter als 5 Minuten? Dann auffrischen (nicht öfter, siehe RefreshPolicy).
        _ = _service.RefreshIfStaleAsync();
    }

    /// <summary>Wie lange das letzte Öffnen bis zum fertigen Aufbau gedauert hat (für den Leistungstest).</summary>
    public double LastOpenMs { get; private set; }

    public void HideFlyout()
    {
        if (!IsVisible) return;
        _ticker.Stop();
        Hide();
        _hiddenAt = DateTime.UtcNow;
    }

    /// <summary>Unten rechts über der Taskleiste (oder an der Seite, an der die Taskleiste liegt).</summary>
    private void PlaceNearTray()
    {
        var work = SystemParameters.WorkArea;
        var screenW = SystemParameters.PrimaryScreenWidth;
        var screenH = SystemParameters.PrimaryScreenHeight;
        const double margin = 12;
        var h = ActualHeight > 0 ? ActualHeight : 400;
        var w = ActualWidth > 0 ? ActualWidth : Width;

        var left = work.Right - w - margin;
        var top = work.Bottom - h - margin;
        if (work.Top > 0) top = work.Top + margin;                 // Taskleiste oben
        if (work.Left > 0) left = work.Left + margin;              // Taskleiste links
        else if (work.Right < screenW) left = work.Right - w - margin; // Taskleiste rechts
        _ = screenH;
        Left = left;
        Top = top;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await _service.RefreshNowAsync();

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        HideFlyout();
        SettingsRequested?.Invoke();
    }

    private void SignIn_Click(object sender, RoutedEventArgs e)
    {
        HideFlyout();
        SignInRequested?.Invoke();
    }

    private void OpenUsage_Click(object sender, RoutedEventArgs e)
    {
        HideFlyout();
        Process.Start(new ProcessStartInfo("https://claude.ai/settings/usage") { UseShellExecute = true });
    }
}
