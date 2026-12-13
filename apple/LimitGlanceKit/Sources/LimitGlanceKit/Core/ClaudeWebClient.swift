import Foundation

/// Ausweichweg, wenn Cloudflare direkte Anfragen blockiert (z. B. über ein unsichtbares WKWebView).
public protocol BrowserFetcher: Sendable {
    func fetch(url: URL) async -> (status: Int, body: Data, cookies: [HTTPCookie])
}

/// Liest die Nutzungsdaten von claude.ai – dieselben wie unter Einstellungen > Nutzung.
/// Inoffiziell, siehe docs/API.md. Verhalten identisch zu ClaudeWebClient.cs.
public final class ClaudeWebClient: @unchecked Sendable {
    public static let baseURL = URL(string: "https://claude.ai")!

    private let session: URLSession
    public var browserFallback: BrowserFetcher?
    /// Organisationen, bei denen claude.ai die Abfrage der Resets (?cedar_ember=1) ablehnt.
    private var resetsQueryRejected = Set<String>()
    private let lock = NSLock()

    /// Zusatzparameter, mit dem claude.ai die gutgeschriebenen Resets mitliefert (Block "cedar_ember").
    public static let resetsQuery = "cedar_ember=1"

    public init(session: URLSession? = nil, browserFallback: BrowserFetcher? = nil) {
        if let session {
            self.session = session
        } else {
            let config = URLSessionConfiguration.ephemeral
            // Cookies verwalten wir selbst, passend zu den gespeicherten Anmeldedaten.
            config.httpShouldSetCookies = false
            config.httpCookieAcceptPolicy = .never
            config.httpCookieStorage = nil
            config.urlCache = nil
            config.timeoutIntervalForRequest = 20
            config.timeoutIntervalForResource = 30
            self.session = URLSession(configuration: config)
        }
        self.browserFallback = browserFallback
    }

    public func organizations(_ creds: inout Credentials) async throws -> [Organization] {
        let data: Data
        do {
            data = try await get("/api/organizations", &creds)
        } catch UsageError.server(403) {
            // Schon die Kontoliste verweigert → Sitzung ungültig.
            throw UsageError.unauthorized
        }
        do { return try UsageParser.parseOrganizations(data) } catch { throw UsageError.decoding }
    }

    public func usage(orgId: String, _ creds: inout Credentials) async throws -> UsageSnapshot {
        guard UsageParser.isSafeId(orgId) else { throw UsageError.server(404) }
        let data = try await usageData(orgId: orgId, &creds)
        var snap: UsageSnapshot
        do { snap = try UsageParser.parseUsage(data, fetchedAt: Date()) } catch { throw UsageError.decoding }

        if snap.extra == nil, !UsageParser.hasExtraUsageField(data) {
            // Ältere Antworten ohne extra_usage: Zusatznutzung über eigenen Endpunkt.
            if let overage = try? await get("/api/organizations/\(orgId)/overage_spend_limit", &creds, allowFallback: false),
               let extra = UsageParser.parseExtra(overage) {
                snap = (try? UsageParser.parseUsage(data, fetchedAt: snap.fetchedAt, fallbackExtra: extra)) ?? snap
            }
        }
        snap.organizationId = orgId
        return snap
    }

    /// Fragt die Nutzung mit Resets ab. Lehnt claude.ai den Zusatzparameter ab (400/403/404),
    /// einmal ohne ihn versuchen und sich das für diese Organisation merken.
    private func usageData(orgId: String, _ creds: inout Credentials) async throws -> Data {
        let path = "/api/organizations/\(orgId)/usage"
        let rejected = lock.withLock { resetsQueryRejected.contains(orgId) }
        if rejected { return try await get(path, &creds) }
        do {
            return try await get(path, &creds, query: Self.resetsQuery)
        } catch UsageError.server(let code) where code == 400 || code == 403 || code == 404 {
            let data = try await get(path, &creds)
            _ = lock.withLock { resetsQueryRejected.insert(orgId) }
            return data
        }
    }

    /// Holt den aktuellen Stand. Ohne gewählte Organisation wird die passende gesucht und in `creds` gemerkt.
    public func fetchSnapshot(_ creds: inout Credentials) async throws -> UsageSnapshot {
        guard creds.isValid else { throw UsageError.notSignedIn }

        if let orgId = creds.organizationId, !orgId.isEmpty {
            do {
                var s = try await usage(orgId: orgId, &creds)
                s.organizationName = creds.organizationName
                return s
            } catch UsageError.server(let code) where code == 403 || code == 404 {
                creds.organizationId = nil
            }
        }

        let orgs = try await organizations(&creds)
        let (org, snap) = try await chooseOrganization(orgs, &creds)
        creds.organizationId = org.uuid
        creds.organizationName = org.name
        var result = snap
        result.organizationName = org.name
        return result
    }

    public func chooseOrganization(_ orgs: [Organization], _ creds: inout Credentials) async throws -> (Organization, UsageSnapshot) {
        guard !orgs.isEmpty else { throw UsageError.noOrganization }
        var candidates: [(Organization, UsageSnapshot)] = []
        var lastError: UsageError?
        for org in orgs.prefix(6) {
            do {
                let snap = try await usage(orgId: org.uuid, &creds)
                if snap.status == .limits { return (org, snap) }
                candidates.append((org, snap))
            } catch let e as UsageError where !e.requiresSignIn && !e.isRateLimit {
                lastError = e
            }
        }
        func rank(_ s: PlanStatus) -> Int {
            switch s {
            case .noWindowLimits: return 0
            case .dashboardDisabled: return 1
            default: return 2
            }
        }
        if let best = candidates.min(by: { rank($0.1.status) < rank($1.1.status) }) { return best }
        if lastError == .server(403) {
            let org = orgs[0]
            return (org, UsageSnapshot(fetchedAt: Date(), status: .dashboardDisabled, session: nil, weekly: nil,
                                       models: [], extra: nil, organizationId: org.uuid))
        }
        throw lastError ?? .noOrganization
    }

    // MARK: - HTTP

    private func get(_ path: String, _ creds: inout Credentials, query: String? = nil, allowFallback: Bool = true) async throws -> Data {
        guard creds.isValid else { throw UsageError.notSignedIn }
        var url = Self.baseURL.appendingPathComponent(String(path.dropFirst()))
        if let query, var comps = URLComponents(url: url, resolvingAgainstBaseURL: false) {
            comps.percentEncodedQuery = query
            url = comps.url ?? url
        }
        var req = URLRequest(url: url)
        req.httpMethod = "GET"
        for (k, v) in Self.headers(for: creds) { req.setValue(v, forHTTPHeaderField: k) }

        let data: Data
        let response: URLResponse
        do {
            (data, response) = try await session.data(for: req, delegate: NoRedirects.shared)
        } catch {
            throw UsageError.network(error.localizedDescription)
        }
        guard let http = response as? HTTPURLResponse else { throw UsageError.network("no http") }

        let headerFields = http.allHeaderFields.reduce(into: [String: String]()) { acc, kv in
            if let k = kv.key as? String, let v = kv.value as? String { acc[k] = v }
        }
        creds.apply(responseCookies: HTTPCookie.cookies(withResponseHeaderFields: headerFields, for: url))

        let retryAfter = (headerFields.first { $0.key.lowercased() == "retry-after" }?.value).flatMap(TimeInterval.init)
        guard let error = Self.classify(status: http.statusCode, body: data, retryAfter: retryAfter) else { return data }

        if error == .cloudflare, allowFallback, let browser = browserFallback {
            let (status, body, cookies) = await browser.fetch(url: url)
            creds.apply(responseCookies: cookies)
            if let e2 = Self.classify(status: status, body: body, retryAfter: nil) { throw e2 }
            return body
        }
        throw error
    }

    /// Weiterleitungen nicht folgen: Der selbst gesetzte Cookie-Header (mit sessionKey) würde sonst
    /// unverändert an das Weiterleitungsziel geschickt, auch wenn das nicht claude.ai ist.
    /// Die 3xx-Antwort wird stattdessen als Fehler gemeldet.
    final class NoRedirects: NSObject, URLSessionTaskDelegate, @unchecked Sendable {
        static let shared = NoRedirects()
        func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                        newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
            completionHandler(nil)
        }
    }

    public static func headers(for creds: Credentials) -> [String: String] {
        [
            "Accept": "*/*",
            "Accept-Language": L10n.isGerman ? "de-DE,de;q=0.9,en;q=0.8" : "en-US,en;q=0.9",
            "User-Agent": creds.userAgent.isEmpty ? Credentials.defaultUserAgent : creds.userAgent,
            "anthropic-client-platform": "web_claude_ai",
            "Origin": "https://claude.ai",
            "Referer": "https://claude.ai/settings/usage",
            "Sec-Fetch-Dest": "empty",
            "Sec-Fetch-Mode": "cors",
            "Sec-Fetch-Site": "same-origin",
            "Cookie": creds.cookieHeader,
        ]
    }

    /// Ordnet eine HTTP-Antwort einem Fehler zu, oder nil bei Erfolg.
    public static func classify(status: Int, body: Data, retryAfter: TimeInterval?) -> UsageError? {
        let text = String(decoding: body.prefix(4096), as: UTF8.self)
        let html = text.range(of: "<!DOCTYPE html", options: .caseInsensitive) != nil
            || text.range(of: "<html", options: .caseInsensitive) != nil
        switch status {
        case 200..<300:
            return html ? .cloudflare : nil
        case 429:
            return .rateLimited(retryAfter: retryAfter)
        case 403 where html, 503 where html:
            return .cloudflare
        case 401:
            return .unauthorized
        case 403:
            if text.contains("account_session_invalid") || text.contains("authentication_error") { return .unauthorized }
            return .server(403)
        default:
            return .server(status)
        }
    }
}
