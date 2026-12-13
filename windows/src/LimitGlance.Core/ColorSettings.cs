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
}
