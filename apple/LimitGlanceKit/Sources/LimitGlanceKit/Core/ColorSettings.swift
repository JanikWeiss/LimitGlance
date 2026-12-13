import Foundation

/// Eigene Farben für 5 Stunden, Woche, Warnung und kritisch. Als Hex-Text gespeichert ("#2BB0A6"),
/// gleiches Format wie die Windows-App. Ungültige Werte fallen auf die Standardfarbe zurück.
public struct ColorSettings: Codable, Hashable, Sendable {
    public static let defaultSession = "#2BB0A6"
    public static let defaultWeekly = "#6E6AF0"
    public static let defaultWarning = "#F5A524"
    public static let defaultCritical = "#EF4444"

    public var session: String = defaultSession
    public var weekly: String = defaultWeekly
    public var warning: String = defaultWarning
    public var critical: String = defaultCritical

    public init() {}

    public init(session: String, weekly: String, warning: String, critical: String) {
        self.session = session
        self.weekly = weekly
        self.warning = warning
        self.critical = critical
    }

    public var isDefault: Bool { self == ColorSettings() }

    /// "#RRGGBB" (oder "RRGGBB") → Rot, Grün, Blau als 0…1. nil bei ungültigem Text.
    public static func rgb(_ hex: String) -> (r: Double, g: Double, b: Double)? {
        var s = hex.trimmingCharacters(in: .whitespaces)
        if s.hasPrefix("#") { s.removeFirst() }
        guard s.count == 6, let v = UInt32(s, radix: 16) else { return nil }
        return (Double((v >> 16) & 0xFF) / 255, Double((v >> 8) & 0xFF) / 255, Double(v & 0xFF) / 255)
    }

    /// Rot, Grün, Blau (0…1) → "#RRGGBB".
    public static func hex(r: Double, g: Double, b: Double) -> String {
        func c(_ x: Double) -> Int { Int((min(max(x, 0), 1) * 255).rounded()) }
        return String(format: "#%02X%02X%02X", c(r), c(g), c(b))
    }

    /// Fertige Vorschläge für die Einstellungen (gleich wie unter Windows).
    public static let presets: [String] = [
        "#2BB0A6", "#6E6AF0", "#3B82F6", "#22C55E", "#EAB308", "#F97316", "#EC4899", "#A855F7", "#64748B", "#F5A524", "#EF4444",
    ]
}
