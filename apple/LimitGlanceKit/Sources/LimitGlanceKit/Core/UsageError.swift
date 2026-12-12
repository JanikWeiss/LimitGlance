import Foundation

public enum UsageError: Error, Equatable, Sendable {
    case notSignedIn
    case unauthorized
    case cloudflare
    case rateLimited(retryAfter: TimeInterval?)
    case network(String)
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

    public var isRateLimit: Bool {
        if case .rateLimited = self { return true }
        return false
    }
}
