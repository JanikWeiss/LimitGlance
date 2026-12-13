import Foundation

/// Beispielzustände für Screenshots und Vorschauen. Werden nie gespeichert.
public enum DemoScenario: String, CaseIterable, Sendable {
    /// Typischer Tag: 5 Std. 42 %, Woche 18 %, ein Modell-Limit
    case normal
    /// Fast aufgebraucht: 5 Std. 93 % (schneller als die Zeit), Woche 78 %, Zusatznutzung
    case critical
    /// Nutzungsbasiertes Enterprise: keine Zeitlimits, nur Ausgaben
    case usageBased
    /// Team ohne freigegebenes Nutzungs-Dashboard
    case dashboardDisabled
    /// Nicht angemeldet
    case signedOut
    /// Netzwerkfehler mit alten Werten
    case staleError

    public var signedIn: Bool { self != .signedOut }

    public var error: UsageError? { self == .staleError ? .network("offline") : nil }

    public func snapshot(now: Date) -> UsageSnapshot? {
        switch self {
        case .normal:
            return UsageSnapshot(
                fetchedAt: now.addingTimeInterval(-40),
                status: .limits,
                session: UsageLimit(kind: .session, percent: 42, resetsAt: now.addingTimeInterval(2 * 3600 + 14 * 60)),
                weekly: UsageLimit(kind: .weekly, percent: 18, resetsAt: now.addingTimeInterval(4 * 86400 + 3 * 3600)),
                models: [UsageLimit(kind: .modelWeekly, name: "Opus", percent: 11, resetsAt: now.addingTimeInterval(4 * 86400 + 3 * 3600))],
                extra: nil,
                organizationId: "demo",
                organizationName: "Beispiel GmbH",
                resets: [ResetCredit(kind: .full, count: 2, expiresAt: now.addingTimeInterval(2 * 86400 + 5 * 3600), usableNow: true)])
        case .critical:
            return UsageSnapshot(
                fetchedAt: now.addingTimeInterval(-90),
                status: .limits,
                session: UsageLimit(kind: .session, percent: 93, resetsAt: now.addingTimeInterval(3 * 3600 + 5 * 60)),
                weekly: UsageLimit(kind: .weekly, percent: 78, resetsAt: now.addingTimeInterval(1 * 86400 + 6 * 3600)),
                models: [
                    UsageLimit(kind: .modelWeekly, name: "Opus", percent: 64, resetsAt: now.addingTimeInterval(86400 + 6 * 3600)),
                    UsageLimit(kind: .modelWeekly, name: "Sonnet", percent: 22, resetsAt: now.addingTimeInterval(86400 + 6 * 3600)),
                ],
                extra: ExtraUsage(enabled: true, usedMinor: 1240, limitMinor: 5000, currency: "EUR"),
                organizationId: "demo",
                organizationName: "Beispiel GmbH",
                resets: [
                    ResetCredit(kind: .full, count: 1, expiresAt: now.addingTimeInterval(86400 + 4 * 3600), usableNow: true),
                    ResetCredit(kind: .model, modelName: "Opus", count: 2, expiresAt: now.addingTimeInterval(86 * 86400), usableNow: false),
                    ResetCredit(kind: .session, count: 1, expiresAt: nil, usableNow: true),
                ])
        case .usageBased:
            return UsageSnapshot(
                fetchedAt: now.addingTimeInterval(-20),
                status: .noWindowLimits, session: nil, weekly: nil, models: [],
                extra: ExtraUsage(enabled: true, usedMinor: 8812, limitMinor: nil, currency: "EUR"),
                organizationId: "demo", organizationName: "Beispiel AG")
        case .dashboardDisabled:
            return UsageSnapshot(
                fetchedAt: now.addingTimeInterval(-20),
                status: .dashboardDisabled, session: nil, weekly: nil, models: [], extra: nil,
                organizationId: "demo", organizationName: "Beispiel GmbH")
        case .signedOut:
            return nil
        case .staleError:
            var s = DemoScenario.normal.snapshot(now: now)!
            s.fetchedAt = now.addingTimeInterval(-25 * 60)
            return s
        }
    }
}
