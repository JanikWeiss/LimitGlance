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

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT p);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    /// <summary>Mausposition in Bildschirm-Pixeln.</summary>
    public static Point CursorPixels() => GetCursorPos(out var p) ? new Point(p.X, p.Y) : new Point(0, 0);
}
