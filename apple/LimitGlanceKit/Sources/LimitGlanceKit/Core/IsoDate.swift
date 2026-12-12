import Foundation

/// Liest die ISO-8601-Zeitstempel der API (mit/ohne Sekundenbruchteile, Z oder +00:00).
public enum IsoDate {
    private static let formatter: ISO8601DateFormatter = {
        let f = ISO8601DateFormatter()
        f.formatOptions = [.withInternetDateTime]
        return f
    }()

    private static let lock = NSLock()

    public static func parse(_ value: String?) -> Date? {
        guard var s = value?.trimmingCharacters(in: .whitespaces), !s.isEmpty else { return nil }
        // Sekundenbruchteile entfernen (auf ganze Sekunden abrunden), damit der Countdown nicht springt.
        if let dot = s.firstIndex(of: ".") {
            var end = s.index(after: dot)
            while end < s.endIndex, s[end].isNumber { end = s.index(after: end) }
            s.removeSubrange(dot..<end)
        }
        lock.lock(); defer { lock.unlock() }
        return formatter.date(from: s)
    }

    public static func format(_ date: Date) -> String {
        lock.lock(); defer { lock.unlock() }
        return formatter.string(from: date)
    }
}
