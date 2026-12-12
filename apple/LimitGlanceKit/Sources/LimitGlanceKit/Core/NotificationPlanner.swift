import Foundation

public struct PlannedNotification: Hashable, Sendable {
    public var key: String
    public var title: String
    public var body: String
}

/// Entscheidet, wann eine Benachrichtigung fällig ist. Gleiches Verhalten wie NotificationPlanner.cs.
public struct NotificationPlanner: Sendable {
    public var notifySession = true
    public var notifyWeekly = true
    public var notifyReset = true

    public static let sessionThresholds: [Double] = [90]
    public static let weeklyThresholds: [Double] = [75, 90]

    public private(set) var sentKeys: [String] = []
    private var previous: [String: (percent: Double, reset: Date?)] = [:]

    public init(sentKeys: [String] = []) { self.sentKeys = sentKeys }

    public mutating func evaluate(_ snapshot: UsageSnapshot, now: Date) -> [PlannedNotification] {
        var result: [PlannedNotification] = []
        check(snapshot.session, id: "session", label: L10n.t("limit.session"), thresholds: Self.sessionThresholds,
              enabled: notifySession, now: now, into: &result)
        check(snapshot.weekly, id: "weekly", label: L10n.t("limit.weekly"), thresholds: Self.weeklyThresholds,
              enabled: notifyWeekly, now: now, into: &result)
        if sentKeys.count > 50 { sentKeys.removeFirst(sentKeys.count - 50) }
        return result
    }

    private mutating func check(_ limit: UsageLimit?, id: String, label: String, thresholds: [Double], enabled: Bool,
                                now: Date, into result: inout [PlannedNotification]) {
        guard let limit else { return }
        let percent = limit.effectivePercent(at: now)
        let windowKey = limit.resetsAt.map(IsoDate.format) ?? "none"

        if let prev = previous[id], notifyReset, prev.percent >= 90, percent < 50, prev.reset != limit.resetsAt {
            result.append(PlannedNotification(key: "\(id):reset:\(windowKey)",
                                              title: L10n.t("notify.reset.title", label),
                                              body: L10n.t("notify.reset.body")))
        }
        previous[id] = (percent, limit.resetsAt)

        guard enabled else { return }
        for t in thresholds.sorted(by: >) where percent >= t {
            let key = "\(id):\(windowKey):\(Int(t))"
            if sentKeys.contains(key) { break }
            for lower in thresholds where lower <= t {
                let k = "\(id):\(windowKey):\(Int(lower))"
                if !sentKeys.contains(k) { sentKeys.append(k) }
            }
            let remaining = limit.resetsAt.map { $0 > now ? TimeFormat.duration($0.timeIntervalSince(now)) : "–" } ?? "–"
            result.append(PlannedNotification(key: key,
                                              title: L10n.t("notify.threshold.title", label, Int(percent.rounded())),
                                              body: L10n.t("notify.threshold.body", remaining)))
            break
        }
    }
}
