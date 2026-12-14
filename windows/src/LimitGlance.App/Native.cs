using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LimitGlance.App;

/// <summary>Kleine Windows-11-Feinheiten: runde Ecken, Mica-Hintergrund, dunkle Titelleiste.</summary>
internal static class Native
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWCP_ROUND = 2;

    [DllImport("user32.dll")]
    internal static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForSystem();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void StyleWindow(Window window, bool rounded = true)
    {
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        try
        {
            var dark = Theme.IsDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            if (rounded)
            {
                var corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            }
        }
        catch
        {
            // Ältere Windows-Versionen: einfach eckig.
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    private const int DWMSBT_NONE = 1;
    private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic, wie die Popups von Windows 11 (Schnelleinstellungen, Kalender)

    /// <summary>Ab Windows 11 22H2 (Build 22621) gibt es den Systemhintergrund per DWM.</summary>
    public static bool SupportsBackdrop => Environment.OSVersion.Version.Build >= 22621;

    /// <summary>
    /// Gibt dem Fenster den durchscheinenden Acrylic-Hintergrund von Windows 11. Nur ab 22H2 und nur, wenn
    /// "Transparenzeffekte" in Windows eingeschaltet sind (<paramref name="force"/> übergeht das, nur für Tests).
    /// Klappt etwas nicht, bleibt alles wie vorher (einfarbiger Hintergrund) und es kommt false zurück.
    /// </summary>
    public static bool TryApplyAcrylic(Window window, bool force = false)
    {
        if (!SupportsBackdrop || (!force && !Theme.TransparencyEnabled)) return false;
        try
        {
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is not { } target) return false;
            var type = DWMSBT_TRANSIENTWINDOW;
            if (DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref type, sizeof(int)) != 0) return false;
            var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            if (DwmExtendFrameIntoClientArea(hwnd, ref margins) != 0)
            {
                var none = DWMSBT_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
                return false;
            }
            target.BackgroundColor = System.Windows.Media.Colors.Transparent;
            return true;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT p);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    /// <summary>Mausposition in Bildschirm-Pixeln.</summary>
    public static Point CursorPixels() => GetCursorPos(out var p) ? new Point(p.X, p.Y) : new Point(0, 0);
}
