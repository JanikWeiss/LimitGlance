using System.Diagnostics;
using System.Reflection;
using System.Windows;
using LimitGlance.App.Services;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly int[] Intervals = { 1, 2, 3, 5, 10, 15 };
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
