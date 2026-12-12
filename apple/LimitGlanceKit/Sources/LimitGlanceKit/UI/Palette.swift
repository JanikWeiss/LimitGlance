import SwiftUI

/// Farben – identisch zur Windows-App (Theme.cs).
public enum Palette {
    public static let session = Color(red: 0x2B / 255, green: 0xB0 / 255, blue: 0xA6 / 255)
    public static let weekly = Color(red: 0x6E / 255, green: 0x6A / 255, blue: 0xF0 / 255)
    public static let model = Color(red: 0x9B / 255, green: 0x8C / 255, blue: 0xF5 / 255)
    public static let extra = Color(red: 0xE5 / 255, green: 0x8F / 255, blue: 0xB0 / 255)
    public static let warning = Color(red: 0xF5 / 255, green: 0xA5 / 255, blue: 0x24 / 255)
    public static let critical = Color(red: 0xEF / 255, green: 0x44 / 255, blue: 0x44 / 255)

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
