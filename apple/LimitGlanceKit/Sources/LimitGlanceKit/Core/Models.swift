import Foundation

/// Ein einzelnes Limit (5-Stunden-Fenster, Woche oder Modell-Woche) mit Auslastung und Reset-Zeitpunkt.
public struct UsageLimit: Codable, Hashable, Identifiable, Sendable {
    public enum Kind: String, Codable, Sendable {
        case session
        case weekly
        case modelWeekly
    }

    public static let sessionWindow: TimeInterval = 5 * 3600
    public static let weeklyWindow: TimeInterval = 7 * 86400

    public var kind: Kind
    /// Modellname bei modelbezogenen Wochenlimits (z. B. "Opus").
    public var name: String?
    /// Auslastung 0–100.
    public var percent: Double
    public var resetsAt: Date?

    public init(kind: Kind, name: String? = nil, percent: Double, resetsAt: Date?) {
        self.kind = kind
        self.name = name
        self.percent = percent
        self.resetsAt = resetsAt
    }

    public var id: String { kind.rawValue + ":" + (name ?? "") }

    public var window: TimeInterval { kind == .session ? Self.sessionWindow : Self.weeklyWindow }

    /// Auslastung zum Zeitpunkt `now`. Nach dem Reset 0, bis frische Daten da sind.
    public func effectivePercent(at now: Date) -> Double {
        if let r = resetsAt, now >= r { return 0 }
        return min(max(percent, 0), 100)
    }

    /// Wie viel des Zeitfensters vergangen ist (0…1), oder nil ohne bekannten Reset.
    public func elapsedFraction(at now: Date) -> Double? {
        guard let r = resetsAt, now < r else { return nil }
        let fraction = 1 - r.timeIntervalSince(now) / window
        return min(max(fraction, 0), 1)
    }

    /// Verbrauch läuft der Zeit davon (mehr als 5 Prozentpunkte über der Diagonale).
    public func isAheadOfPace(at now: Date) -> Bool {
        guard let f = elapsedFraction(at: now) else { return false }
        return effectivePercent(at: now) / 100 > f + 0.05
    }
}

/// Zusatznutzung bzw. Ausgabenlimit. Beträge in der kleinsten Währungseinheit (Cent).
public struct ExtraUsage: Codable, Hashable, Sendable {
    public var enabled: Bool
    public var usedMinor: Double?
    public var limitMinor: Double?
    public var currency: String
    public var outOfCredits: Bool

    public init(enabled: Bool, usedMinor: Double?, limitMinor: Double?, currency: String, outOfCredits: Bool = false) {
        self.enabled = enabled
        self.usedMinor = usedMinor
        self.limitMinor = limitMinor
        self.currency = currency
        self.outOfCredits = outOfCredits
    }

    public var percent: Double? {
        guard let u = usedMinor, let l = limitMinor, l > 0 else { return nil }
        return min(max(u / l * 100, 0), 100)
    }
}

/// Welche Art von Daten das Konto liefert.
public enum PlanStatus: String, Codable, Sendable {
    /// 5-Stunden- und/oder Wochenlimits vorhanden.
    case limits
    /// Nutzungsbasierter Plan (z. B. neues Enterprise): nur Ausgaben, keine Zeitfenster.
    case noWindowLimits
    /// Team/Enterprise: Admin hat das Nutzungs-Dashboard für Mitglieder nicht freigegeben.
    case dashboardDisabled
    /// Gar keine Daten (z. B. Free).
    case noData
}

public struct Organization: Codable, Hashable, Identifiable, Sendable {
    public var uuid: String
    public var name: String
    public var capabilities: [String]
    public var id: String { uuid }

    public init(uuid: String, name: String, capabilities: [String] = []) {
        self.uuid = uuid
        self.name = name
        self.capabilities = capabilities
    }
}

/// Alles, was die App zu einem Zeitpunkt über die Nutzung weiß.
public struct UsageSnapshot: Codable, Hashable, Sendable {
    public var fetchedAt: Date
    public var status: PlanStatus
    public var session: UsageLimit?
    public var weekly: UsageLimit?
    public var models: [UsageLimit]
    public var extra: ExtraUsage?
    public var organizationId: String?
    public var organizationName: String?

    public init(fetchedAt: Date, status: PlanStatus, session: UsageLimit?, weekly: UsageLimit?,
                models: [UsageLimit], extra: ExtraUsage?, organizationId: String? = nil, organizationName: String? = nil) {
        self.fetchedAt = fetchedAt
        self.status = status
        self.session = session
        self.weekly = weekly
        self.models = models
        self.extra = extra
        self.organizationId = organizationId
        self.organizationName = organizationName
    }

    public var allLimits: [UsageLimit] {
        [session, weekly].compactMap { $0 } + models
    }

    /// Nächster Reset-Zeitpunkt in der Zukunft.
    public func nextReset(after now: Date) -> Date? {
        allLimits.compactMap(\.resetsAt).filter { $0 > now }.min()
    }

    /// Beispieldaten für Vorschauen und Widget-Platzhalter.
    public static func sample(now: Date = Date()) -> UsageSnapshot {
        UsageSnapshot(
            fetchedAt: now,
            status: .limits,
            session: UsageLimit(kind: .session, percent: 42, resetsAt: now.addingTimeInterval(2 * 3600 + 14 * 60)),
            weekly: UsageLimit(kind: .weekly, percent: 18, resetsAt: now.addingTimeInterval(3 * 86400 + 4 * 3600)),
            models: [UsageLimit(kind: .modelWeekly, name: "Opus", percent: 8, resetsAt: now.addingTimeInterval(3 * 86400))],
            extra: nil,
            organizationName: "Beispiel"
        )
    }
}

public enum Severity: Sendable {
    case normal, warning, critical

    public init(percent: Double) {
        switch percent {
        case 90...: self = .critical
        case 75...: self = .warning
        default: self = .normal
        }
    }
}
