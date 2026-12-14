using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LimitGlance.App.Services;

/// <summary>
/// Windows 11 versteckt neue Symbole zunächst hinter dem Pfeil ^ neben der Uhr. Ob ein Symbol direkt in der
/// Taskleiste steht, speichert Windows je Symbol unter HKCU\Control Panel\NotifyIconSettings (Wert "IsPromoted").
/// Das ist dieselbe Einstellung wie unter Einstellungen &gt; Personalisierung &gt; Taskleiste &gt; Andere Symbole.
///
/// LimitGlance setzt sie nur für die eigenen Symbole und nur, solange dort noch nie etwas gewählt wurde.
/// Hat man ein Symbol in den Windows-Einstellungen ausgeschaltet, bleibt es ausgeschaltet.
/// </summary>
public static class TrayPromotion
{
    private const string KeyPath = @"Control Panel\NotifyIconSettings";

    /// <summary>Gibt zurück, ob mindestens ein Symbol neu auf "immer anzeigen" gesetzt wurde.</summary>
    public static bool PromoteOwnIcons(IReadOnlyCollection<Guid> iconIds)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return false;
        var changed = false;
        int seen = 0, ours = 0;
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
            if (root is null) { Log.Info("Taskleiste: Einstellungen von Windows nicht gefunden"); return false; }
            foreach (var name in root.GetSubKeyNames())
            {
                seen++;
                using var sub = root.OpenSubKey(name, writable: false);
                if (sub is null) continue;
                if (!IsOurs(sub, exe, iconIds)) continue;
                ours++;
                if (sub.GetValue("IsPromoted") is not null) continue; // Nutzer hat schon entschieden
                using var w = root.OpenSubKey(name, writable: true);
                w?.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                changed = true;
            }
            Log.Info($"Taskleiste: {ours} eigene von {seen} Symbol-Einträgen, {(changed ? "auf immer anzeigen gesetzt" : "nichts geändert")}");
        }
        catch (Exception e)
        {
            Log.Error("Taskleiste: Symbole nicht dauerhaft sichtbar gemacht", e);
        }
        return changed;
    }

    private static bool IsOurs(RegistryKey sub, string exe, IReadOnlyCollection<Guid> iconIds)
    {
        if (sub.GetValue("IconGuid") is { } g && Guid.TryParse(g.ToString(), out var guid) && iconIds.Contains(guid))
            return true;
        if (sub.GetValue("ExecutablePath") is string path)
            return string.Equals(ResolveKnownFolder(path), exe, StringComparison.OrdinalIgnoreCase);
        return false;
    }

    /// <summary>Windows speichert Pfade teils als "{Ordner-GUID}\Rest", z. B. für Downloads. In echte Pfade umwandeln.</summary>
    private static string ResolveKnownFolder(string path)
    {
        if (!path.StartsWith('{')) return path;
        var end = path.IndexOf('}');
        if (end < 0 || !Guid.TryParse(path[..(end + 1)], out var folderId)) return path;
        if (SHGetKnownFolderPath(folderId, 0, IntPtr.Zero, out var ptr) != 0) return path;
        try { return Path.Combine(Marshal.PtrToStringUni(ptr) ?? "", path[(end + 1)..].TrimStart('\\')); }
        finally { Marshal.FreeCoTaskMem(ptr); }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);
}
