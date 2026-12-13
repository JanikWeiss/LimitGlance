using System.IO;
using System.Text;

namespace LimitGlance.App.Services;

/// <summary>
/// Einfache Logdatei unter %LOCALAPPDATA%\LimitGlance\limitglance.log, damit sich Fehler auf fremden PCs nachvollziehen lassen.
/// Es werden nie Anmeldedaten, Cookies oder Antworten von claude.ai geschrieben, nur Ablauf und Fehlermeldungen.
/// Die Datei wird bei über 1 MB in limitglance.old.log umbenannt.
/// </summary>
public static class Log
{
    private static readonly object Gate = new();
    public static string FilePath => Path.Combine(Storage.Folder, "limitglance.log");

    public static void Info(string message) => Write("INFO ", message);

    public static void Error(string context, Exception? e = null) =>
        Write("ERROR", e is null ? context : context + Environment.NewLine + e);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                var file = FilePath;
                var info = new FileInfo(file);
                if (info.Exists && info.Length > 1_000_000)
                    File.Move(file, Path.Combine(Storage.Folder, "limitglance.old.log"), overwrite: true);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch
        {
            // Loggen darf die App nie zum Absturz bringen.
        }
    }
}
