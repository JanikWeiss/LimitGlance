import Foundation

/// Übersetzt die Antworten von claude.ai in einen `UsageSnapshot`.
/// Gleiche Regeln wie die Windows-Version (windows/src/LimitGlance.Core/UsageParser.cs), siehe docs/API.md.
public enum UsageParser {
    public enum ParseError: Error { case notAnObject }

    public static func parseUsage(_ data: Data, fetchedAt: Date, fallbackExtra: ExtraUsage? = nil) throws -> UsageSnapshot {
        guard let root = try JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            throw ParseError.notAnObject
        }
        let limits = (root["limits"] as? [Any])?.compactMap { $0 as? [String: Any] } ?? []

        // 1) 5-Stunden-Fenster
        let session = readWindow(root, "five_hour", kind: .session, name: nil)
            ?? readLimitEntry(limits, kind: "session", as: .session)
        // 2) Woche
        let weekly = readWindow(root, "seven_day", kind: .weekly, name: nil)
            ?? readLimitEntry(limits, kind: "weekly_all", as: .weekly)

        // 3) Modell-Wochenlimits
        var models: [UsageLimit] = []
        for (field, name) in [("seven_day_opus", "Opus"), ("seven_day_sonnet", "Sonnet")] {
            if let m = readWindow(root, field, kind: .modelWeekly, name: name), !(m.percent == 0 && m.resetsAt == nil) {
                models.append(m)
            }
        }
        for entry in limits {
            if let kind = entry["kind"] as? String, kind != "weekly_scoped" { continue }
            guard let scope = entry["scope"] as? [String: Any],
                  let model = scope["model"] as? [String: Any],
                  let name = model["display_name"] as? String, !name.trimmingCharacters(in: .whitespaces).isEmpty,
                  let percent = number(entry["percent"]) else { continue }
            if models.contains(where: { $0.name?.caseInsensitiveCompare(name) == .orderedSame }) { continue }
            models.append(UsageLimit(kind: .modelWeekly, name: name, percent: percent,
                                     resetsAt: IsoDate.parse(entry["resets_at"] as? String)))
        }

        // 4) Zusatznutzung
        var extra: ExtraUsage? = (root["extra_usage"] as? [String: Any]).flatMap(parseExtra)
        if extra == nil, let f = fallbackExtra, f.enabled { extra = f }

        // 5) Status
        let dashboard = root["member_dashboard_available"] as? Bool
        let status: PlanStatus
        if session != nil || weekly != nil || !models.isEmpty { status = .limits }
        else if extra?.enabled == true { status = .noWindowLimits }
        else if dashboard == false { status = .dashboardDisabled }
        else { status = .noData }

        return UsageSnapshot(fetchedAt: fetchedAt, status: status, session: session, weekly: weekly,
                             models: models, extra: extra, resets: parseResets(root, now: fetchedAt))
    }

    /// Gutgeschriebene Resets aus dem Block "cedar_ember" (nur mit ?cedar_ember=1 abgefragt).
    /// Gezählt werden Gutschriften, die nicht pausiert, schon gestartet und noch nicht abgelaufen sind.
    /// Gleiche Art wird zusammengefasst, sortiert nach Ablauf (ohne Ablauf zuletzt).
    static func parseResets(_ root: [String: Any], now: Date) -> [ResetCredit] {
        guard let block = root["cedar_ember"] as? [String: Any], (block["eligible"] as? Bool) == true,
              let grants = block["grants"] as? [Any], grants.count <= 200 else { return [] }
        // Modelle mit eigenem Wochenlimit (für den Namen eines Modell-Resets)
        var scoped: [String] = []
        for case let e as [String: Any] in (root["limits"] as? [Any]) ?? [] where (e["kind"] as? String) == "weekly_scoped" {
            if let name = ((e["scope"] as? [String: Any])?["model"] as? [String: Any])?["display_name"] as? String,
               !name.isEmpty, !scoped.contains(name) { scoped.append(name) }
        }
        var groups: [ResetCredit] = []
        for case let g as [String: Any] in grants {
            guard let leftValue = number(g["resets_left"]), leftValue >= 1, leftValue <= 50,
                  leftValue == leftValue.rounded() else { continue }
            if (g["paused"] as? Bool) == true { continue }
            if let s = g["starts_at"] as? String {
                guard let start = IsoDate.parse(s) else { continue }
                if start > now { continue }
            }
            var end: Date?
            if let e = g["ends_at"] as? String {
                guard let parsed = IsoDate.parse(e) else { continue }
                if parsed <= now { continue }
                end = parsed
            }
            let clears = (g["clears"] as? [Any])?.compactMap { $0 as? String } ?? []
            let (kind, model) = resetKind(clears, scopedModels: scoped)
            let usable = (g["usable_now"] as? Bool) == true
            if let i = groups.firstIndex(where: { $0.kind == kind && $0.modelName == model }) {
                groups[i].count += Int(leftValue)
                groups[i].usableNow = groups[i].usableNow || usable
                if let end, groups[i].expiresAt.map({ end < $0 }) ?? true { groups[i].expiresAt = end }
            } else {
                groups.append(ResetCredit(kind: kind, modelName: model, count: Int(leftValue), expiresAt: end, usableNow: usable))
            }
        }
        if groups.reduce(0, { $0 + $1.count }) > 50 { return [] }
        // stabil sortieren (wie C#): bei gleichem Ablauf bleibt die Reihenfolge der Antwort
        return groups.enumerated().sorted {
            let a = $0.element.expiresAt ?? .distantFuture, b = $1.element.expiresAt ?? .distantFuture
            return a != b ? a < b : $0.offset < $1.offset
        }.map(\.element)
    }

    private static func resetKind(_ clears: [String], scopedModels: [String]) -> (ResetCredit.Kind, String?) {
        let five = clears.contains("five_hour")
        let week = clears.contains("seven_day")
        if five && week { return (.full, nil) }
        if week { return (.weekly, nil) }
        if clears.contains(where: { $0.hasPrefix("seven_day_") }) {
            // Modell-Reset: Name nur, wenn es genau ein Modell-Limit gibt
            return (.model, scopedModels.count == 1 ? scopedModels[0] : nil)
        }
        if five { return (.session, nil) }
        return (.other, nil)
    }

    /// True, wenn die Antwort ein Feld "extra_usage" enthält (auch wenn es null ist).
    public static func hasExtraUsageField(_ data: Data) -> Bool {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { return false }
        return root.keys.contains("extra_usage")
    }

    public static func parseExtra(_ e: [String: Any]) -> ExtraUsage? {
        let currency = ((e["currency"] as? String) ?? (e["spend_limit_currency"] as? String) ?? "USD").uppercased()
        var limit = number(e["monthly_limit"]) ?? number(e["monthly_credit_limit"]) ?? number(e["spend_limit_amount_cents"])
        if let l = limit, l <= 0 { limit = nil }
        let used = number(e["used_credits"]) ?? number(e["balance_cents"])
        let enabled = (e["is_enabled"] as? Bool) ?? ((limit ?? 0) > 0)
        guard enabled else { return nil }
        return ExtraUsage(enabled: true, usedMinor: used, limitMinor: limit, currency: currency,
                          outOfCredits: (e["out_of_credits"] as? Bool) ?? false)
    }

    public static func parseExtra(_ data: Data) -> ExtraUsage? {
        guard let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { return nil }
        return parseExtra(obj)
    }

    /// Organisations-IDs werden in die Adresse eingesetzt. Nur Buchstaben, Ziffern und Bindestriche
    /// zulassen, damit eine manipulierte ID (z. B. mit "/", "?" oder "..") keine andere Adresse bilden kann.
    public static func isSafeId(_ id: String?) -> Bool {
        guard let id, !id.isEmpty, id.count <= 64 else { return false }
        return id.unicodeScalars.allSatisfy { ($0.isASCII && CharacterSet.alphanumerics.contains($0)) || $0 == "-" }
    }

    public static func parseOrganizations(_ data: Data) throws -> [Organization] {
        guard let arr = try JSONSerialization.jsonObject(with: data) as? [Any] else { return [] }
        return arr.compactMap { item in
            // Die ID landet später im URL-Pfad, daher nur sichere Zeichen zulassen.
            guard let o = item as? [String: Any], let uuid = o["uuid"] as? String, isSafeId(uuid) else { return nil }
            let caps = (o["capabilities"] as? [Any])?.compactMap { $0 as? String } ?? []
            return Organization(uuid: uuid, name: (o["name"] as? String) ?? uuid, capabilities: caps)
        }
    }

    private static func readWindow(_ root: [String: Any], _ field: String, kind: UsageLimit.Kind, name: String?) -> UsageLimit? {
        guard let w = root[field] as? [String: Any], let util = number(w["utilization"]) else { return nil }
        return UsageLimit(kind: kind, name: name, percent: util, resetsAt: IsoDate.parse(w["resets_at"] as? String))
    }

    private static func readLimitEntry(_ limits: [[String: Any]], kind: String, as target: UsageLimit.Kind) -> UsageLimit? {
        for e in limits {
            guard (e["kind"] as? String) == kind else { continue }
            if e["scope"] is [String: Any] { continue }
            guard let percent = number(e["percent"]) else { continue }
            return UsageLimit(kind: target, percent: percent, resetsAt: IsoDate.parse(e["resets_at"] as? String))
        }
        return nil
    }

    private static func number(_ value: Any?) -> Double? {
        switch value {
        case let n as NSNumber:
            // Wahrheitswerte sind in JSONSerialization auch NSNumber – die wollen wir hier nicht.
            if CFGetTypeID(n) == CFBooleanGetTypeID() { return nil }
            return n.doubleValue
        case let s as String:
            return Double(s)
        default:
            return nil
        }
    }
}
