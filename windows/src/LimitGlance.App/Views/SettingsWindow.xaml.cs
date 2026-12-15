using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using LimitGlance.App.Services;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly int[] Intervals = { 5, 10, 15, 30 };
    private readonly UsageService _service;
    private bool _loading = true;

    public event Action? SettingsChanged;
    public event Action? SignedOut;

    public SettingsWindow(UsageService service)
    {
        InitializeComponent();
        _service = service;
        Title = $"LimitGlance – {T("settings.title")}";
        GeneralHeader.Text = T("settings.general");
        AutostartBox.Content = T("settings.autostart");
        IntervalLabel.Text = T("settings.interval");
        TrayStyleLabel.Text = T("settings.trayStyle");
        StyleTwoNumbers.Content = T("settings.trayStyle.twoNumbers");
        StyleTwoNumbers.ToolTip = T("settings.trayStyle.twoNumbers.hint");
        StyleBars.Content = T("settings.trayStyle.bars");
        StyleNumber.Content = T("settings.trayStyle.number");
        ColorsHeader.Text = T("settings.colors");
        ColorsFooter.Text = T("colors.footer.windows");
        ColorsResetButton.Content = T("colors.reset");
        BuildColorRows();
        NotifyHeader.Text = T("settings.notifications");
        NotifySessionBox.Content = T("settings.notify.session");
        NotifyWeeklyBox.Content = T("settings.notify.weekly");
        NotifyResetBox.Content = T("settings.notify.reset");
        AccountHeader.Text = T("settings.account");
        OrgLabel.Text = T("settings.organization");
        SignOutButton.Content = T("action.signOut");
        AboutHeader.Text = T("settings.about");
        VersionText.Text = $"LimitGlance {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
        DisclaimerText.Text = T("app.disclaimer");

        foreach (var m in Intervals) IntervalBox.Items.Add(T("settings.interval.minutes", m));
        var s = service.Settings;
        AutostartBox.IsChecked = Autostart.IsEnabled;
        IntervalBox.SelectedIndex = Math.Max(0, Array.IndexOf(Intervals, s.IntervalMinutes));
        StyleTwoNumbers.IsChecked = s.TrayStyle is not ("number" or "bars");
        StyleBars.IsChecked = s.TrayStyle == "bars";
        StyleNumber.IsChecked = s.TrayStyle == "number";
        NotifySessionBox.IsChecked = s.NotifySession;
        NotifyWeeklyBox.IsChecked = s.NotifyWeekly;
        NotifyResetBox.IsChecked = s.NotifyReset;
        SignOutButton.IsEnabled = service.IsSignedIn;

        SourceInitialized += (_, _) => Native.StyleWindow(this, rounded: false);
        Loaded += async (_, _) => { await LoadOrganizationsAsync(); _loading = false; };
    }

    private async Task LoadOrganizationsAsync()
    {
        OrgBox.IsEnabled = false;
        try
        {
            var orgs = await _service.LoadOrganizationsAsync();
            OrgBox.ItemsSource = orgs;
            OrgBox.SelectedItem = orgs.FirstOrDefault(o => o.Uuid == _service.Credentials?.OrganizationId);
            OrgBox.IsEnabled = orgs.Count > 1;
        }
        catch
        {
            OrgBox.IsEnabled = false;
        }
    }

    private void Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var s = _service.Settings;
        s.IntervalMinutes = Intervals[Math.Max(0, IntervalBox.SelectedIndex)];
        s.TrayStyle = StyleNumber.IsChecked == true ? "number" : StyleBars.IsChecked == true ? "bars" : "twoNumbers";
        s.NotifySession = NotifySessionBox.IsChecked == true;
        s.NotifyWeekly = NotifyWeeklyBox.IsChecked == true;
        s.NotifyReset = NotifyResetBox.IsChecked == true;
        try { Autostart.Set(AutostartBox.IsChecked == true); } catch { }
        Storage.SaveSettings(s);
        _service.ApplySettings();
        SettingsChanged?.Invoke();
    }

    // MARK: Farben – je Farbe eine Reihe runder Vorschläge, die gewählte hat einen Ring.

    private static readonly (string Key, Func<ColorSettings, string> Get, Action<ColorSettings, string> Set)[] ColorRoles =
    {
        ("colors.session", c => c.Session, (c, v) => c.Session = v),
        ("colors.weekly", c => c.Weekly, (c, v) => c.Weekly = v),
        ("colors.warning", c => c.Warning, (c, v) => c.Warning = v),
        ("colors.critical", c => c.Critical, (c, v) => c.Critical = v),
    };

    private void BuildColorRows()
    {
        ColorsPanel.Children.Clear();
        var current = _service.Settings.Colors ?? new ColorSettings();
        foreach (var role in ColorRoles)
        {
            var row = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
            row.Children.Add(new TextBlock { Text = T(role.Key), Margin = new Thickness(0, 0, 0, 5) });
            var swatches = new WrapPanel();
            var selected = role.Get(current).ToUpperInvariant();
            var presets = ColorSettings.Presets.Contains(selected) ? ColorSettings.Presets : ColorSettings.Presets.Append(selected).ToArray();
            foreach (var hex in presets)
            {
                var (r, g, b) = ColorSettings.RgbOr(hex, ColorSettings.DefaultSession);
                var isSelected = hex == selected;
                var swatch = new Button
                {
                    Width = 26, Height = 26, Margin = new Thickness(0, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = hex, Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
                    Template = SwatchTemplate(),
                    Content = new System.Windows.Shapes.Ellipse
                    {
                        Width = 18, Height = 18,
                        Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b)),
                        Stroke = isSelected ? (System.Windows.Media.Brush)FindResource("TextBrush") : null,
                        StrokeThickness = isSelected ? 2.5 : 0,
                    },
                };
                var chosen = hex;
                swatch.Click += (_, _) =>
                {
                    var c = _service.Settings.Colors ?? new ColorSettings();
                    role.Set(c, chosen);
                    SaveColors(c);
                };
                System.Windows.Automation.AutomationProperties.SetName(swatch, $"{T(role.Key)} {hex}");
                swatches.Children.Add(swatch);
            }
            swatches.Children.Add(CustomColorButton(role.Key, role.Get, role.Set));
            row.Children.Add(swatches);
            ColorsPanel.Children.Add(row);
        }
        ColorsResetButton.IsEnabled = _service.Settings.Colors is { IsDefault: false };
    }

    /// <summary>Kleines Farbrad am Ende der Reihe: öffnet die freie Farbwahl mit Rad und Hex-Code.</summary>
    private Button CustomColorButton(string key, Func<ColorSettings, string> get, Action<ColorSettings, string> set)
    {
        var button = new Button
        {
            Width = 26, Height = 26, Margin = new Thickness(4, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = T("colors.custom"), Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
            Template = SwatchTemplate(),
            Content = new System.Windows.Shapes.Ellipse
            {
                Width = 18, Height = 18,
                Fill = new System.Windows.Media.ImageBrush(ColorPickerWindow.WheelBitmap.Value),
            },
        };
        System.Windows.Automation.AutomationProperties.SetName(button, $"{T(key)}: {T("colors.custom")}");
        button.Click += (_, _) =>
        {
            var current = _service.Settings.Colors ?? new ColorSettings();
            var picker = new ColorPickerWindow(T(key), get(current)) { Owner = this };
            if (picker.ShowDialog() != true || picker.SelectedHex is not { } hex) return;
            var c = _service.Settings.Colors ?? new ColorSettings();
            set(c, hex);
            SaveColors(c);
        };
        return button;
    }

    private static ControlTemplate SwatchTemplate()
    {
        var t = new ControlTemplate(typeof(Button));
        var p = new FrameworkElementFactory(typeof(ContentPresenter));
        p.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        p.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        t.VisualTree = p;
        return t;
    }

    private void SaveColors(ColorSettings? c)
    {
        var s = _service.Settings;
        s.Colors = c is { IsDefault: true } ? null : c;
        Storage.SaveSettings(s);
        Theme.ApplyColors(s.Colors);
        BuildColorRows();
        SettingsChanged?.Invoke();
    }

    private void ColorsReset_Click(object sender, RoutedEventArgs e) => SaveColors(null);

    private async void Org_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || OrgBox.SelectedItem is not Organization org) return;
        if (org.Uuid == _service.Credentials?.OrganizationId) return;
        await _service.SwitchOrganizationAsync(org);
    }

    private void SignOut_Click(object sender, RoutedEventArgs e)
    {
        _service.SignOut();
        SignedOut?.Invoke();
        Close();
    }

    private void Github_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("https://github.com/JanikWeiss/LimitGlance") { UseShellExecute = true });
}
