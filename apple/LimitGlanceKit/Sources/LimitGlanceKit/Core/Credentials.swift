import Foundation

/// Anmeldedaten für claude.ai. Bleiben auf dem Gerät.
public struct Credentials: Codable, Hashable, Sendable {
    /// Wert des Cookies "sessionKey" (sk-ant-sid…).
    public var sessionKey: String
    /// Weitere nützliche Cookies (vor allem Cloudflare: cf_clearance, __cf_bm).
    public var cookies: [String: String]
    /// User-Agent des Anmeldebrowsers – Cloudflare bindet cf_clearance daran.
    public var userAgent: String
    public var organizationId: String?
    public var organizationName: String?

    public init(sessionKey: String, cookies: [String: String] = [:], userAgent: String = Credentials.defaultUserAgent,
                organizationId: String? = nil, organizationName: String? = nil) {
        self.sessionKey = sessionKey
        self.cookies = cookies
        self.userAgent = userAgent
        self.organizationId = organizationId
        self.organizationName = organizationName
    }

    public var isValid: Bool { !sessionKey.trimmingCharacters(in: .whitespaces).isEmpty }

    #if os(iOS)
    public static let defaultUserAgent =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 18_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.6 Mobile/15E148 Safari/604.1"
    #else
    public static let defaultUserAgent =
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.6 Safari/605.1.15"
    #endif

    public var cookieHeader: String {
        var parts = ["sessionKey=\(sessionKey)"]
        for (name, value) in cookies.sorted(by: { $0.key < $1.key }) where name != "sessionKey" && !value.isEmpty {
            parts.append("\(name)=\(value)")
        }
        return parts.joined(separator: "; ")
    }

    /// Nur Cookies, die für die Abfrage nötig sind. Tracking-Cookies werden nicht gespeichert.
    public static func isUsefulCookie(_ name: String) -> Bool {
        ["cf_clearance", "__cf_bm", "_cfuvid", "lastActiveOrg", "anthropic-device-id", "routingHint"].contains(name)
            || name.hasPrefix("__Secure-")
    }

    public static func from(cookies: [HTTPCookie], userAgent: String) -> Credentials? {
        // Nur Cookies von claude.ai selbst (nicht z. B. von "evilclaude.ai").
        let claude = cookies.filter { c in
            let d = c.domain.lowercased()
            return d == "claude.ai" || d == ".claude.ai" || d.hasSuffix(".claude.ai")
        }
        guard let session = claude.first(where: { $0.name == "sessionKey" }), !session.value.isEmpty else { return nil }
        var extra: [String: String] = [:]
        for c in claude where c.name != "sessionKey" && isUsefulCookie(c.name) { extra[c.name] = c.value }
        return Credentials(sessionKey: session.value, cookies: extra, userAgent: userAgent)
    }

    /// Übernimmt neue Werte aus Set-Cookie-Antworten (z. B. erneuerter sessionKey).
    public mutating func apply(responseCookies: [HTTPCookie], now: Date = Date()) {
        for c in responseCookies {
            let deleted = c.value.isEmpty || (c.expiresDate.map { $0 <= now } ?? false)
            if c.name == "sessionKey" {
                if !deleted { sessionKey = c.value }
            } else if Self.isUsefulCookie(c.name) {
                if deleted { cookies.removeValue(forKey: c.name) } else { cookies[c.name] = c.value }
            }
        }
    }
}
