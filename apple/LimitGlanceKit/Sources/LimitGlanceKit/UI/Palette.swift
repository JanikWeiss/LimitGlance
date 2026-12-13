import SwiftUI

/// Farben – identisch zur Windows-App (Theme.cs).
public enum Palette {
    /// Aktuelle Farben aus den Einstellungen (setzt UsageStore bzw. das Widget beim Laden).
    public static var colors = ColorSettings()

    /// Farbe aus Hex-Text, sonst die Standardfarbe.
    public static func color(hex: String, fallback: String) -> Color {
        let c = ColorSettings.rgb(hex) ?? ColorSettings.rgb(fallback)!
        return Color(.sRGB, red: c.r, green: c.g, blue: c.b, opacity: 1)
    }

    /// Farben neu aus den gespeicherten Einstellungen lesen (für das Widget).
    public static func loadFromSettings() {
        colors = SharedStore.loadSettings().colors ?? ColorSettings()
    }

    public static var session: Color { color(hex: colors.session, fallback: ColorSettings.defaultSession) }
    public static var weekly: Color { color(hex: colors.weekly, fallback: ColorSettings.defaultWeekly) }
    public static var warning: Color { color(hex: colors.warning, fallback: ColorSettings.defaultWarning) }
    public static var critical: Color { color(hex: colors.critical, fallback: ColorSettings.defaultCritical) }
    public static let model = Color(red: 0x9B / 255, green: 0x8C / 255, blue: 0xF5 / 255)
    public static let extra = Color(red: 0xE5 / 255, green: 0x8F / 255, blue: 0xB0 / 255)

    public static func color(for percent: Double, accent: Color) -> Color {
        switch Severity(percent: percent) {
        case .critical: return critical
        case .warning: return warning
        case .normal: return accent
        }
    }

    public static func accent(for kind: UsageLimit.Kind) -> Color {
        switch kind {
        case .session: return session
        case .weekly: return weekly
        case .modelWeekly: return model
        }
    }

    public static func title(for limit: UsageLimit) -> String {
        switch limit.kind {
        case .session: return L10n.t("limit.session")
        case .weekly: return L10n.t("limit.weekly")
        case .modelWeekly: return limit.name ?? L10n.t("limit.weekly")
        }
    }

    public static func shortTitle(for limit: UsageLimit) -> String {
        switch limit.kind {
        case .session: return L10n.t("limit.session.short")
        case .weekly: return L10n.t("limit.weekly.short")
        case .modelWeekly: return limit.name ?? ""
        }
    }
}

extension Palette {
    /// Hintergrund der Karten.
    public static var cardBackground: Color {
        #if os(iOS)
        return Color(uiColor: .secondarySystemGroupedBackground)
        #else
        return Color.primary.opacity(0.05)
        #endif
    }
}
