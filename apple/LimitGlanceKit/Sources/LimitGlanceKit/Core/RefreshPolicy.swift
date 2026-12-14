import Foundation

/// Wann wird das nächste Mal aktualisiert? Gleiches Verhalten wie RefreshPolicy.cs.
public struct RefreshPolicy: Sendable {
    public static let minimumInterval: TimeInterval = 5 * 60
    public static let maximumBackoff: TimeInterval = 30 * 60

    public var interval: TimeInterval = 5 * 60
    public private(set) var consecutiveFailures = 0

    public init(interval: TimeInterval = 5 * 60) { self.interval = interval }

    public mutating func recordSuccess() { consecutiveFailures = 0 }
    public mutating func recordFailure() { consecutiveFailures = min(consecutiveFailures + 1, 10) }

    public func nextDelay(snapshot: UsageSnapshot?, now: Date, lastError: UsageError? = nil) -> TimeInterval {
        let base = max(interval, Self.minimumInterval)
        if case .rateLimited(let wait)? = lastError {
            let b = backoff(base)
            if let w = wait, w > b { return min(w, 2 * 3600) }
            return b
        }
        // Ohne Netz nicht länger warten: Die App fragt ohnehin erst wieder, wenn das Netz zurück ist.
        if lastError == .offline { return base }
        if let e = lastError {
            return e.requiresSignIn ? 3600 : backoff(base)
        }
        if let reset = snapshot?.nextReset(after: now) {
            let untilReset = reset.timeIntervalSince(now) + 20
            if untilReset > 0, untilReset < base { return untilReset }
        }
        return base
    }

    private func backoff(_ base: TimeInterval) -> TimeInterval {
        guard consecutiveFailures > 0 else { return base }
        return min(base * pow(2, Double(consecutiveFailures - 1)), Self.maximumBackoff)
    }
}
