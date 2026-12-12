using Microsoft.Win32;

namespace LimitGlance.App.Services;

/// <summary>Autostart über den Registry-Schlüssel "Run" des aktuellen Benutzers (keine Adminrechte nötig).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "LimitGlance";

    private static string ExePath => Environment.ProcessPath ?? "";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string s && s.Contains(ExePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, $"\"{ExePath}\" --autostart");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
