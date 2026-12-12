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
        SourceInitialized += (_, _) => Native.StyleWindow(this);
        _vm.Update(_service);
    }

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
        _vm.Update(_service);
        Opacity = 0;
        Show();
        UpdateLayout();
        PlaceNearTray();
        Activate();
        _ticker.Start();

        // sanft einblenden und leicht hochgleiten
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160));
        BeginAnimation(OpacityProperty, fade);
        var targetTop = Top;
        var slide = new DoubleAnimation(targetTop + 12, targetTop, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        BeginAnimation(TopProperty, slide);

        // Daten älter als eine Minute? Dann gleich auffrischen.
        if (_service.Snapshot is { } s && DateTimeOffset.UtcNow - s.FetchedAt > TimeSpan.FromMinutes(1))
            _ = _service.RefreshAsync();
    }

    public void HideFlyout()
    {
        if (!IsVisible) return;
        _ticker.Stop();
        BeginAnimation(TopProperty, null);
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
