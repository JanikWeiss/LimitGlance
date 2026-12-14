import Foundation

/// Formatiert Restzeiten und Reset-Zeitpunkte. Gleiches Verhalten wie TimeFormat.cs.
public enum TimeFormat {
    /// "2 Std. 14 Min." bzw. "3 T. 4 Std." – höchstens zwei Einheiten, auf ganze Minuten aufgerundet.
    public static func duration(_ interval: TimeInterval) -> String {
        if interval < 60 { return L10n.t("unit.lessThanMinute") }
        let totalMinutes = Int((interval / 60).rounded(.up))
        let days = totalMinutes / (24 * 60)
        let hours = totalMinutes % (24 * 60) / 60
        let minutes = totalMinutes % 60
        if days > 0 {
            return hours > 0 ? "\(L10n.t("unit.days", days)) \(L10n.t("unit.hours", hours))" : L10n.t("unit.days", days)
        }
        if hours > 0 {
            return minutes > 0 ? "\(L10n.t("unit.hours", hours)) \(L10n.t("unit.minutes", minutes))" : L10n.t("unit.hours", hours)
        }
        return L10n.t("unit.minutes", minutes)
    }

    /// "heute 18:20", "morgen 09:00" oder "Mo. 09:00".
    public static func resetMoment(_ reset: Date, now: Date, timeZone: TimeZone = .current) -> String {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = timeZone
        let time = DateFormatter()
        time.locale = L10n.locale
        time.timeZone = timeZone
        if L10n.isGerman { time.dateFormat = "HH:mm" } else { time.timeStyle = .short; time.dateStyle = .none }
        let timeText = time.string(from: reset)

        let dayDiff = cal.dateComponents([.day], from: cal.startOfDay(for: now), to: cal.startOfDay(for: reset)).day ?? 0
        if dayDiff <= 0 { return L10n.t("reset.today", timeText) }
        if dayDiff == 1 { return L10n.t("reset.tomorrow", timeText) }
        let wd = DateFormatter()
        wd.locale = L10n.locale
        wd.timeZone = timeZone
        wd.dateFormat = "EEE"
        var weekday = wd.string(from: reset)
        if L10n.isGerman, !weekday.hasSuffix(".") { weekday += "." }
        return "\(weekday) \(timeText)"
    }

    /// Innerhalb einer Woche wie `resetMoment` ("Mo. 09:00"), sonst als Datum ("09.03.2027").
    public static func expiryMoment(_ date: Date, now: Date, timeZone: TimeZone = .current) -> String {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = timeZone
        let dayDiff = cal.dateComponents([.day], from: cal.startOfDay(for: now), to: cal.startOfDay(for: date)).day ?? 0
        if dayDiff < 7 { return resetMoment(date, now: now, timeZone: timeZone) }
        let f = DateFormatter()
        f.locale = L10n.isGerman ? L10n.locale : Locale(identifier: "en_US_POSIX")
        f.timeZone = timeZone
        f.dateFormat = L10n.isGerman ? "dd.MM.yyyy" : "MMM d, yyyy"
        return f.string(from: date)
    }

    /// "Voller Reset", "Fable-Reset", …
    public static func resetTitle(_ r: ResetCredit) -> String {
        switch r.kind {
        case .session: return L10n.t("resets.kind.session")
        case .weekly: return L10n.t("resets.kind.weekly")
        case .full: return L10n.t("resets.kind.full")
        case .model: return r.modelName.map { L10n.t("resets.kind.model", $0) } ?? L10n.t("resets.kind.modelGeneric")
        case .other: return L10n.t("resets.kind.other")
        }
    }

    /// "läuft ab Mo. 09:00 · gerade nicht einlösbar"
    public static func resetDetail(_ r: ResetCredit, now: Date, timeZone: TimeZone = .current) -> String {
        var parts = [r.expiresAt.map { L10n.t("resets.expires", expiryMoment($0, now: now, timeZone: timeZone)) } ?? L10n.t("resets.noExpiry")]
        if !r.usableNow { parts.append(L10n.t("resets.notNow")) }
        return parts.joined(separator: " · ")
    }

    /// "Reset in 2 Std. 14 Min. · heute 18:20"
    public static func resetLine(_ limit: UsageLimit, now: Date, timeZone: TimeZone = .current) -> String {
        guard let reset = limit.resetsAt else { return L10n.t("reset.notStarted") }
        if reset <= now { return L10n.t("reset.now") }
        return "\(L10n.t("reset.in", duration(reset.timeIntervalSince(now)))) · \(resetMoment(reset, now: now, timeZone: timeZone))"
    }

    /// "Bei diesem Tempo leer in 1 Std. 20 Min." oder "Reicht bei diesem Tempo bis zum Reset"; nil, wenn noch keine Prognose möglich ist.
    public static func paceLine(_ limit: UsageLimit, now: Date) -> String? {
        guard let p = limit.projection(at: now) else { return nil }
        if p.runsOut, let at = p.runsOutAt { return L10n.t("pace.runsOut", duration(at.timeIntervalSince(now))) }
        return L10n.t("pace.lasts")
    }

    public static func updatedAgo(_ fetchedAt: Date, now: Date) -> String {
        let age = now.timeIntervalSince(fetchedAt)
        return age < 60 ? L10n.t("updated.justNow") : L10n.t("updated.ago", duration(age))
    }

    public static func money(_ minorUnits: Double, currency: String) -> String {
        let f = NumberFormatter()
        f.numberStyle = .currency
        f.locale = L10n.locale
        f.currencyCode = currency
        f.currencySymbol = ["EUR": "€", "USD": "$", "GBP": "£"][currency] ?? currency
        f.minimumFractionDigits = 2
        f.maximumFractionDigits = 2
        let text = f.string(from: NSNumber(value: minorUnits / 100)) ?? String(format: "%.2f %@", minorUnits / 100, currency)
        // Geschützte Leerzeichen durch normale ersetzen (einheitlich mit Windows)
        return text.replacingOccurrences(of: "\u{00A0}", with: " ").replacingOccurrences(of: "\u{202F}", with: " ")
    }

    public static func percent(_ value: Double) -> String {
        "\(Int(value.rounded())) %"
    }
}
