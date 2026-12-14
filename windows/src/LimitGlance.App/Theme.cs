using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace LimitGlance.App;

/// <summary>Farben für helles und dunkles Windows-Design. Dieselben Akzentfarben wie auf dem Mac und iPhone.</summary>
public static class Theme
{
    // Diese vier lassen sich in den Einstellungen ändern (ApplyColors).
    public static Color Session { get; private set; } = Color.FromRgb(0x2B, 0xB0, 0xA6);
    public static Color Weekly { get; private set; } = Color.FromRgb(0x6E, 0x6A, 0xF0);
    public static Color Warning { get; private set; } = Color.FromRgb(0xF5, 0xA5, 0x24);
    public static Color Critical { get; private set; } = Color.FromRgb(0xEF, 0x44, 0x44);
    public static readonly Color Model = Color.FromRgb(0x9B, 0x8C, 0xF5);
    public static readonly Color Extra = Color.FromRgb(0xE5, 0x8F, 0xB0);

    public static bool IsDark { get; private set; }

    /// <summary>Ist die Taskleiste dunkel? (Kann sich vom App-Design unterscheiden.)</summary>
    public static bool TaskbarIsDark => TaskbarDarkOverride ?? ReadDword("SystemUsesLightTheme") is not 1;

    /// <summary>Nur für Screenshots: Taskleisten-Farbe erzwingen.</summary>
    public static bool? TaskbarDarkOverride { get; set; }

    public static Color ForSeverity(Core.Severity s, Color normal) => s switch
    {
        Core.Severity.Critical => Critical,
        Core.Severity.Warning => Warning,
        _ => normal,
    };

    /// <summary>Eigene Farben übernehmen (null = Standard) und die Pinsel der Oberfläche auffrischen.</summary>
    public static void ApplyColors(Core.ColorSettings? c)
    {
        c ??= new Core.ColorSettings();
        static Color From(string hex, string fallback)
        {
            var (r, g, b) = Core.ColorSettings.RgbOr(hex, fallback);
            return Color.FromRgb(r, g, b);
        }
        Session = From(c.Session, Core.ColorSettings.DefaultSession);
        Weekly = From(c.Weekly, Core.ColorSettings.DefaultWeekly);
        Warning = From(c.Warning, Core.ColorSettings.DefaultWarning);
        Critical = From(c.Critical, Core.ColorSettings.DefaultCritical);
        if (Application.Current is { } app)
        {
            app.Resources["AccentBrush"] = Freeze(new SolidColorBrush(Session));
            app.Resources["WarningBrush"] = Freeze(new SolidColorBrush(Warning));
        }
    }

    /// <param name="forceDark">Nur für Screenshots: helles oder dunkles Design erzwingen.</param>
    public static void Apply(bool? forceDark = null)
    {
        IsDark = forceDark ?? ReadDword("AppsUseLightTheme") is 0;
        var r = Application.Current.Resources;
        void Set(string key, string hex) => r[key] = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)));

        if (IsDark)
        {
            Set("WindowBrush", "#202020");
            Set("CardBrush", "#2B2B2B");
            Set("CardBorderBrush", "#19FFFFFF");
            Set("TextBrush", "#FFFFFF");
            Set("SubtleTextBrush", "#B4B4B4");
            Set("TrackBrush", "#22FFFFFF");
            Set("HoverBrush", "#14FFFFFF");
            Set("BannerBrush", "#3A2F1E");
        }
        else
        {
            Set("WindowBrush", "#F3F3F3");
            Set("CardBrush", "#FFFFFF");
            Set("CardBorderBrush", "#14000000");
            Set("TextBrush", "#1B1B1B");
            Set("SubtleTextBrush", "#5F5F5F");
            Set("TrackBrush", "#16000000");
            Set("HoverBrush", "#0C000000");
            Set("BannerBrush", "#FFF4E5");
        }
        r["AccentBrush"] = Freeze(new SolidColorBrush(Session));
        r["WarningBrush"] = Freeze(new SolidColorBrush(Warning));
    }

    /// <summary>Windows-Einstellung "Transparenzeffekte" (Personalisierung → Farben).</summary>
    public static bool TransparencyEnabled => ReadDword("EnableTransparency") is not 0;

    /// <summary>
    /// Farben für ein Fenster mit Acrylic-Hintergrund: Fenster selbst durchsichtig, Karten leicht getönt
    /// (wie die Karten in den Windows-11-Schnelleinstellungen), damit der Hintergrund durchscheint.
    /// </summary>
    public static void UseAcrylicColors(FrameworkElement window)
    {
        void Set(string key, string hex) => window.Resources[key] = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)));
        Set("WindowBrush", IsDark ? "#4C202020" : "#66F3F3F3");
        Set("CardBrush", IsDark ? "#0FFFFFFF" : "#B3FFFFFF");
    }

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    private static int? ReadDword(string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue(name) as int?;
        }
        catch { return null; }
    }
}
