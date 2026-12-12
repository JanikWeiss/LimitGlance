using System.Globalization;
using System.Text.RegularExpressions;

namespace LimitGlance.Core;

/// <summary>Liest die ISO-8601-Zeitstempel der API robust ein (mit/ohne Sekundenbruchteile, Z oder +00:00).</summary>
public static partial class IsoDate
{
    [GeneratedRegex(@"\.\d+")]
    private static partial Regex Fraction();

    public static DateTimeOffset? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        // Sekundenbruchteile entfernen: Die Anzeige rechnet in ganzen Sekunden,
        // und so springt der Countdown nicht zwischen .645 und .159 hin und her.
        var trimmed = Fraction().Replace(value.Trim(), "", 1);
        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var result))
            return result;
        return null;
    }

    public static string Format(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
