using System.Globalization;

namespace LimitGlance.Core;

/// <summary>
/// Eigene Farben für 5 Stunden, Woche, Warnung und kritisch, als Hex-Text ("#2BB0A6").
/// Gleiches Format wie ColorSettings.swift. Ungültige Werte fallen auf die Standardfarbe zurück.
/// </summary>
public sealed class ColorSettings
{
    public const string DefaultSession = "#2BB0A6";
    public const string DefaultWeekly = "#6E6AF0";
    public const string DefaultWarning = "#F5A524";
    public const string DefaultCritical = "#EF4444";

    public string Session { get; set; } = DefaultSession;
    public string Weekly { get; set; } = DefaultWeekly;
    public string Warning { get; set; } = DefaultWarning;
    public string Critical { get; set; } = DefaultCritical;

    public bool IsDefault => Session == DefaultSession && Weekly == DefaultWeekly && Warning == DefaultWarning && Critical == DefaultCritical;

    /// <summary>Fertige Vorschläge (gleich wie auf Mac/iPhone).</summary>
    public static readonly string[] Presets =
    {
        "#2BB0A6", "#6E6AF0", "#3B82F6", "#22C55E", "#EAB308", "#F97316", "#EC4899", "#A855F7", "#64748B", "#F5A524", "#EF4444",
    };

    /// <summary>"#RRGGBB" oder "RRGGBB" → (R, G, B); null bei ungültigem Text.</summary>
    public static (byte R, byte G, byte B)? Rgb(string? hex)
    {
        var s = (hex ?? "").Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return null;
        return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static (byte R, byte G, byte B) RgbOr(string? hex, string fallback) => Rgb(hex) ?? Rgb(fallback)!.Value;

    /// <summary>(R, G, B) → "#RRGGBB" in Großbuchstaben.</summary>
    public static string Hex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

    /// <summary>
    /// Eingabe aus dem Hex-Feld aufräumen: "#abc", "abc", "#a1b2c3", "A1B2C3" (auch mit Leerzeichen)
    /// → "#A1B2C3". Null, wenn es kein gültiger Farbcode ist.
    /// </summary>
    public static string? NormalizeHex(string? input)
    {
        var s = (input ?? "").Trim().Replace(" ", "");
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 3) s = string.Concat(s.Select(ch => $"{ch}{ch}"));
        if (s.Length != 6 || !s.All(Uri.IsHexDigit)) return null;
        return "#" + s.ToUpperInvariant();
    }

    /// <summary>RGB → Farbton (0–360), Sättigung (0–1), Helligkeit (0–1).</summary>
    public static (double H, double S, double V) ToHsv(byte r, byte g, byte b)
    {
        double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var d = max - min;
        double h = 0;
        if (d > 0)
        {
            if (max == rf) h = 60 * (((gf - bf) / d) % 6);
            else if (max == gf) h = 60 * ((bf - rf) / d + 2);
            else h = 60 * ((rf - gf) / d + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }

    /// <summary>Farbton (0–360), Sättigung (0–1), Helligkeit (0–1) → RGB.</summary>
    public static (byte R, byte G, byte B) FromHsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        v = Math.Clamp(v, 0, 1);
        var c = v * s;
        var x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        var m = v - c;
        var (r, g, b) = (int)(h / 60) switch
        {
            0 => (c, x, 0.0),
            1 => (x, c, 0.0),
            2 => (0.0, c, x),
            3 => (0.0, x, c),
            4 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        static byte B(double f) => (byte)Math.Clamp(Math.Round(f * 255), 0, 255);
        return (B(r + m), B(g + m), B(b + m));
    }
}
