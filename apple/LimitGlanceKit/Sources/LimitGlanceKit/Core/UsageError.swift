import Foundation

public enum UsageError: Error, Equatable, Sendable {
    case notSignedIn
    case unauthorized
    case cloudflare
    case rateLimited(retryAfter: TimeInterval?)
    case network(String)
    /// Das Gerät hat gerade kein Netz (WLAN aus, Flugmodus, nach dem Aufwachen). Kein Fehler von claude.ai.
    case offline
    case server(Int)
    case decoding
    case noOrganization

    public var message: String {
        switch self {
        case .notSignedIn: return L10n.t("error.notSignedIn")
        case .unauthorized: return L10n.t("error.unauthorized")
        case .cloudflare: return L10n.t("error.cloudflare")
        case .rateLimited(let wait): return L10n.t("error.rateLimited", TimeFormat.duration(wait ?? 300))
        case .network: return L10n.t("error.network")
        case .offline: return L10n.t("error.offline")
        case .server(let code): return L10n.t("error.server", code)
        case .decoding: return L10n.t("error.decoding")
        case .noOrganization: return L10n.t("error.noOrganization")
        }
    }

    public var requiresSignIn: Bool {
        switch self {
        case .notSignedIn, .unauthorized: return true
        default: return false
        }
    }

    /// Fehler, die am eigenen Netz liegen (nicht an claude.ai).
    public var isOffline: Bool { self == .offline }

    /// Ordnet einen Fehler von URLSession zu: kein Netz → .offline, sonst .network.
    public static func fromTransport(_ error: Error) -> UsageError {
        if let u = error as? URLError,
           [.notConnectedToInternet, .networkConnectionLost, .dataNotAllowed, .internationalRoamingOff].contains(u.code) {
            return .offline
        }
        return .network(error.localizedDescription)
    }

    public var isRateLimit: Bool {
        if case .rateLimited = self { return true }
        return false
    }
}
