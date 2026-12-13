using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LimitGlance.Core;

namespace LimitGlance.App.Services;

public sealed class AppSettings
{
    public int IntervalMinutes { get; set; } = 5;
    public string TrayStyle { get; set; } = "twoNumbers"; // "twoNumbers", "bars" oder "number"
    public bool NotifySession { get; set; } = true;
    public bool NotifyWeekly { get; set; } = true;
    public bool NotifyReset { get; set; } = true;
    public List<string> SentNotificationKeys { get; set; } = new();
    public bool FirstRunDone { get; set; }
    /// <summary>Eigene Farben; null = Standardfarben.</summary>
    public ColorSettings? Colors { get; set; }
}

/// <summary>
/// Speichert alles unter %LOCALAPPDATA%\LimitGlance. Die Anmeldedaten werden mit DPAPI verschlüsselt,
/// sind also nur für das eigene Windows-Benutzerkonto lesbar.
/// </summary>
public static class Storage
{
    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LimitGlance");

    public static string WebViewFolder => Path.Combine(Folder, "WebView2");
    private static string CredentialsFile => Path.Combine(Folder, "credentials.bin");
    private static string SettingsFile => Path.Combine(Folder, "settings.json");
    private static string SnapshotFile => Path.Combine(Folder, "last-usage.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("LimitGlance.v1");

    static Storage() => Directory.CreateDirectory(Folder);

    public static Credentials? LoadCredentials()
    {
        try
        {
            if (!File.Exists(CredentialsFile)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(CredentialsFile), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Credentials>(plain);
        }
        catch
        {
            return null;
        }
    }

    public static void SaveCredentials(Credentials? creds)
    {
        if (creds is null)
        {
            TryDelete(CredentialsFile);
            TryDelete(SnapshotFile);
            return;
        }
        var plain = JsonSerializer.SerializeToUtf8Bytes(creds);
        var cipher = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        WriteAtomic(CredentialsFile, cipher);
    }

    public static AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public static void SaveSettings(AppSettings s) =>
        WriteAtomic(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(s, Json));

    public static UsageSnapshot? LoadSnapshot()
    {
        try
        {
            if (File.Exists(SnapshotFile))
                return JsonSerializer.Deserialize<UsageSnapshot>(File.ReadAllText(SnapshotFile));
        }
        catch { }
        return null;
    }

    public static void SaveSnapshot(UsageSnapshot s)
    {
        try { WriteAtomic(SnapshotFile, JsonSerializer.SerializeToUtf8Bytes(s, Json)); } catch { }
    }

    private static void WriteAtomic(string path, byte[] data)
    {
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, path, overwrite: true);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
