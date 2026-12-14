import XCTest
@testable import LimitGlanceKit

/// Prüft den Parser gegen dieselben Testdaten wie die Windows-Version (fixtures/expected.json).
final class FixtureTests: XCTestCase {
    static let root: URL = {
        var url = URL(fileURLWithPath: #filePath)
        for _ in 0..<5 { url.deleteLastPathComponent() }
        return url
    }()

    private func data(_ name: String) throws -> Data {
        try Data(contentsOf: Self.root.appendingPathComponent("fixtures/\(name).json"))
    }

    private func expected() throws -> [String: Any] {
        try JSONSerialization.jsonObject(with: data("expected")) as! [String: Any]
    }

    private func statusName(_ s: PlanStatus) -> String { s.rawValue }

    func testAllUsageFixtures() throws {
        let exp = try expected()
        for name in ["pro_basic", "team_limits_array", "max_with_models", "enterprise_usage_based", "dashboard_disabled", "ultra_no_session", "limit_resets"] {
            let snap = try UsageParser.parseUsage(data(name), fetchedAt: IsoDate.parse("2026-12-12T16:00:00Z")!)
            let e = exp[name] as! [String: Any]
            XCTAssertEqual(statusName(snap.status), e["status"] as? String, name)
            assertLimit(e["session"], snap.session, name + ".session")
            assertLimit(e["weekly"], snap.weekly, name + ".weekly")
            let models = e["models"] as! [[String: Any]]
            XCTAssertEqual(models.count, snap.models.count, name + ".models")
            for (m, actual) in zip(models, snap.models) {
                XCTAssertEqual(m["name"] as? String, actual.name, name)
                assertLimit(m, actual, name + ".model")
            }
            assertExtra(e["extra"], snap.extra, name + ".extra")
            let resets = e["resets"] as! [[String: Any]]
            XCTAssertEqual(resets.count, snap.resets.count, name + ".resets")
            for (r, a) in zip(resets, snap.resets) {
                XCTAssertEqual(r["kind"] as? String, a.kind.rawValue, name)
                XCTAssertEqual(r["model"] as? String, a.modelName, name)
                XCTAssertEqual(r["count"] as? Int, a.count, name)
                XCTAssertEqual(r["usableNow"] as? Bool, a.usableNow, name)
                XCTAssertEqual(r["expiresAt"] as? String, a.expiresAt.map(IsoDate.format), name)
            }
        }
    }

    func testIneligibleOrMalformedResetsAreEmpty() throws {
        let now = IsoDate.parse("2026-12-12T16:00:00Z")!
        for json in [
            #"{"cedar_ember":{"eligible":false,"grants":[{"resets_left":2,"clears":["five_hour"]}]}}"#,
            #"{"cedar_ember":{"eligible":true,"grants":"x"}}"#,
            #"{"cedar_ember":null}"#,
            #"{"cedar_ember":{"eligible":true,"grants":[{"resets_left":30,"clears":["five_hour"]},{"resets_left":30,"clears":["seven_day"]}]}}"#,
            #"{"cedar_ember":{"eligible":true,"grants":[{"resets_left":1,"ends_at":"bald"}]}}"#,
        ] {
            XCTAssertTrue(try UsageParser.parseUsage(Data(json.utf8), fetchedAt: now).resets.isEmpty, json)
        }
    }

    func testOldSnapshotWithoutResetsStillDecodes() throws {
        let old = #"{"fetchedAt":0,"status":"limits","models":[]}"#
        let snap = try JSONDecoder().decode(UsageSnapshot.self, from: Data(old.utf8))
        XCTAssertTrue(snap.resets.isEmpty)
    }

    func testOverageEndpoint() throws {
        let exp = try expected()["overage_spend_limit"] as! [String: Any]
        assertExtra(exp["extra"], UsageParser.parseExtra(try data("overage_spend_limit")), "overage")
    }

    func testOrganizations() throws {
        let json = #"[{"uuid":"a","name":"Privat","capabilities":["chat"]},{"uuid":"b","name":"Firma"},{"name":"kaputt"}]"#
        let orgs = try UsageParser.parseOrganizations(Data(json.utf8))
        XCTAssertEqual(orgs.map(\.uuid), ["a", "b"])
    }

    func testUnsafeOrganizationIdsAreIgnored() throws {
        let json = #"[{"uuid":"0f1e2d3c-aaaa-bbbb-cccc-1234567890ab"},{"uuid":"../../logout"},{"uuid":"x?y=1"},{"uuid":"evil.example/"}]"#
        let orgs = try UsageParser.parseOrganizations(Data(json.utf8))
        XCTAssertEqual(orgs.map(\.uuid), ["0f1e2d3c-aaaa-bbbb-cccc-1234567890ab"])
        XCTAssertFalse(UsageParser.isSafeId("ä"))
        XCTAssertFalse(UsageParser.isSafeId(""))
    }

    func testOnlyClaudeCookiesAreTaken() {
        func cookie(_ name: String, _ value: String, _ domain: String) -> HTTPCookie {
            HTTPCookie(properties: [.name: name, .value: value, .domain: domain, .path: "/"])!
        }
        XCTAssertNil(Credentials.from(cookies: [cookie("sessionKey", "fremd", "evilclaude.ai")], userAgent: "UA"))
        let creds = Credentials.from(cookies: [cookie("sessionKey", "fremd", "evilclaude.ai"),
                                               cookie("sessionKey", "echt", ".claude.ai")], userAgent: "UA")
        XCTAssertEqual(creds?.sessionKey, "echt")
    }

    private func assertLimit(_ exp: Any?, _ actual: UsageLimit?, _ label: String) {
        guard let e = exp as? [String: Any] else {
            XCTAssertNil(actual, label)
            return
        }
        guard let actual else { return XCTFail("\(label) fehlt") }
        XCTAssertEqual(e["percent"] as? Double ?? -1, actual.percent, accuracy: 0.001, label)
        if let reset = e["resetsAt"] as? String {
            XCTAssertEqual(reset, actual.resetsAt.map(IsoDate.format), label)
        } else {
            XCTAssertNil(actual.resetsAt, label)
        }
    }

    private func assertExtra(_ exp: Any?, _ actual: ExtraUsage?, _ label: String) {
        guard let e = exp as? [String: Any] else {
            XCTAssertNil(actual, label)
            return
        }
        guard let actual else { return XCTFail("\(label) fehlt") }
        XCTAssertEqual(e["currency"] as? String, actual.currency, label)
        XCTAssertEqual(e["usedMinor"] as? Double, actual.usedMinor, label)
        XCTAssertEqual(e["limitMinor"] as? Double, actual.limitMinor, label)
    }
}

final class FormatAndPolicyTests: XCTestCase {
    let berlin = TimeZone(identifier: "Europe/Berlin")!
    let now = IsoDate.parse("2026-12-12T16:00:00Z")!

    override func setUp() { L10n.germanOverride = true }
    override func tearDown() { L10n.germanOverride = nil }

    func testDurations() {
        XCTAssertEqual(TimeFormat.duration(30), "< 1 Min.")
        XCTAssertEqual(TimeFormat.duration(61), "2 Min.")
        XCTAssertEqual(TimeFormat.duration(2 * 3600 + 14 * 60), "2 Std. 14 Min.")
        XCTAssertEqual(TimeFormat.duration(3 * 86400 + 4 * 3600), "3 T. 4 Std.")
    }

    func testResetMoments() {
        XCTAssertEqual(TimeFormat.resetMoment(IsoDate.parse("2026-12-12T18:20:00Z")!, now: now, timeZone: berlin), "heute 19:20")
        XCTAssertEqual(TimeFormat.resetMoment(IsoDate.parse("2026-12-13T08:00:00Z")!, now: now, timeZone: berlin), "morgen 09:00")
        XCTAssertEqual(TimeFormat.resetMoment(IsoDate.parse("2026-12-15T09:00:00Z")!, now: now, timeZone: berlin), "Di. 10:00")
    }

    func testHexColors() {
        XCTAssertEqual(ColorSettings.rgb("#2BB0A6").map { [$0.r, $0.g, $0.b] }, [0x2B / 255.0, 0xB0 / 255.0, 0xA6 / 255.0])
        XCTAssertNil(ColorSettings.rgb("#12345"))
        XCTAssertNil(ColorSettings.rgb("#GGGGGG"))
        XCTAssertEqual(ColorSettings.hex(r: 0xEF / 255.0, g: 0x44 / 255.0, b: 0x44 / 255.0), "#EF4444")
        XCTAssertTrue(ColorSettings().isDefault)
    }

    func testOldSettingsWithoutColorsStillDecode() throws {
        let old = #"{"intervalMinutes":5,"menuBarStyle":"bars","notifySession":true,"notifyWeekly":true,"notifyReset":false,"sentNotificationKeys":[]}"#
        let s = try JSONDecoder().decode(AppSettings.self, from: Data(old.utf8))
        XCTAssertEqual(s.intervalMinutes, 5)
        XCTAssertNil(s.colors)
    }

    func testResetCreditTexts() {
        let soon = ResetCredit(kind: .full, count: 2, expiresAt: IsoDate.parse("2026-12-14T10:00:00Z"), usableNow: true)
        let later = ResetCredit(kind: .model, modelName: "Fable", count: 2, expiresAt: IsoDate.parse("2027-03-09T07:59:00Z"), usableNow: false)
        let open = ResetCredit(kind: .model, count: 1, expiresAt: nil, usableNow: true)
        XCTAssertEqual(TimeFormat.resetTitle(soon), "Voller Reset")
        XCTAssertEqual(TimeFormat.resetDetail(soon, now: now, timeZone: berlin), "läuft ab Mo. 11:00")
        XCTAssertEqual(TimeFormat.resetTitle(later), "Fable-Reset")
        XCTAssertEqual(TimeFormat.resetDetail(later, now: now, timeZone: berlin), "läuft ab 09.03.2027 · gerade nicht einlösbar")
        XCTAssertEqual(TimeFormat.resetTitle(open), "Modell-Reset")
        XCTAssertEqual(TimeFormat.resetDetail(open, now: now, timeZone: berlin), "ohne Ablaufdatum")
    }

    func testMoney() {
        XCTAssertEqual(TimeFormat.money(1240, currency: "EUR"), "12,40 €")
    }

    func testPace() {
        let l = UsageLimit(kind: .session, percent: 95, resetsAt: now.addingTimeInterval(3600))
        XCTAssertEqual(l.elapsedFraction(at: now)!, 0.8, accuracy: 0.001)
        XCTAssertTrue(l.isAheadOfPace(at: now))
        XCTAssertEqual(UsageLimit(kind: .session, percent: 80, resetsAt: now.addingTimeInterval(-1)).effectivePercent(at: now), 0)
    }

    func testProjection() {
        // Gleiche Fälle wie FormatTests.ProjectionRunsOutOrLasts / ProjectionNeedsEnoughData in C#.
        let session = UsageLimit(kind: .session, percent: 64, resetsAt: now.addingTimeInterval(3 * 3600))
        let p = session.projection(at: now)!
        XCTAssertTrue(p.runsOut)
        XCTAssertEqual(p.runsOutAt!.timeIntervalSince(now), 67.5 * 60, accuracy: 0.01)
        XCTAssertEqual(TimeFormat.paceLine(session, now: now), "Bei diesem Tempo leer in 1 Std. 8 Min.")
        var slow = session; slow.percent = 30
        XCTAssertEqual(TimeFormat.paceLine(slow, now: now), "Reicht bei diesem Tempo bis zum Reset")
        var idle = session; idle.percent = 0
        XCTAssertEqual(TimeFormat.paceLine(idle, now: now), "Reicht bei diesem Tempo bis zum Reset")
        let weekly = UsageLimit(kind: .weekly, percent: 45, resetsAt: now.addingTimeInterval(6 * 86400))
        XCTAssertEqual(TimeFormat.paceLine(weekly, now: now), "Bei diesem Tempo leer in 1 T. 5 Std.")

        XCTAssertNil(UsageLimit(kind: .session, percent: 20, resetsAt: now.addingTimeInterval(290 * 60)).projection(at: now))
        XCTAssertNil(UsageLimit(kind: .weekly, percent: 20, resetsAt: now.addingTimeInterval(7 * 86400 - 8 * 3600)).projection(at: now))
        XCTAssertNil(UsageLimit(kind: .session, percent: 100, resetsAt: now.addingTimeInterval(3600)).projection(at: now))
        XCTAssertNil(UsageLimit(kind: .session, percent: 50, resetsAt: nil).projection(at: now))
        XCTAssertNil(UsageLimit(kind: .session, percent: 50, resetsAt: now.addingTimeInterval(-60)).projection(at: now))
    }

    func testRefreshPolicy() {
        XCTAssertEqual(RefreshPolicy(interval: 60).nextDelay(snapshot: nil, now: now), 300) // nie öfter als alle 5 Minuten
        var p = RefreshPolicy(interval: 300)
        XCTAssertEqual(p.nextDelay(snapshot: nil, now: now), 300)
        p.recordFailure(); p.recordFailure()
        XCTAssertEqual(p.nextDelay(snapshot: nil, now: now, lastError: .network("x")), 600)
        XCTAssertEqual(p.nextDelay(snapshot: nil, now: now, lastError: .rateLimited(retryAfter: 1200)), 1200)
        // Ohne Netz kein Hochzählen der Pause: Die App fragt wieder, sobald das Netz zurück ist.
        XCTAssertEqual(p.nextDelay(snapshot: nil, now: now, lastError: .offline), 300)
    }

    func testOfflineErrors() {
        XCTAssertEqual(UsageError.fromTransport(URLError(.notConnectedToInternet)), .offline)
        XCTAssertEqual(UsageError.fromTransport(URLError(.networkConnectionLost)), .offline)
        XCTAssertFalse(UsageError.fromTransport(URLError(.timedOut)).isOffline)
        XCTAssertFalse(UsageError.offline.requiresSignIn)
        XCTAssertEqual(UsageError.offline.message, "Offline. LimitGlance aktualisiert, sobald du wieder online bist.")
    }

    func testNotifications() {
        var n = NotificationPlanner()
        func snap(_ p: Double, _ reset: Date) -> UsageSnapshot {
            UsageSnapshot(fetchedAt: now, status: .limits, session: UsageLimit(kind: .session, percent: p, resetsAt: reset),
                          weekly: nil, models: [], extra: nil)
        }
        let r = now.addingTimeInterval(3600)
        XCTAssertTrue(n.evaluate(snap(50, r), now: now).isEmpty)
        let first = n.evaluate(snap(91, r), now: now)
        XCTAssertEqual(first.map(\.title), ["5-Stunden-Fenster: 91 % verbraucht"])
        XCTAssertTrue(n.evaluate(snap(95, r), now: now).isEmpty)
    }

    func testCookieUpdates() {
        var c = Credentials(sessionKey: "old")
        let url = URL(string: "https://claude.ai/api/organizations")!
        let cookies = HTTPCookie.cookies(withResponseHeaderFields: ["Set-Cookie": "sessionKey=new; Path=/; Secure, cf_clearance=abc; Path=/"], for: url)
        c.apply(responseCookies: cookies)
        XCTAssertEqual(c.sessionKey, "new")
        XCTAssertEqual(c.cookies["cf_clearance"], "abc")
        XCTAssertEqual(c.cookieHeader, "sessionKey=new; cf_clearance=abc")
    }

    func testClassify() {
        XCTAssertNil(ClaudeWebClient.classify(status: 200, body: Data("{}".utf8), retryAfter: nil))
        XCTAssertEqual(ClaudeWebClient.classify(status: 403, body: Data("<!DOCTYPE html>".utf8), retryAfter: nil), .cloudflare)
        XCTAssertEqual(ClaudeWebClient.classify(status: 401, body: Data(), retryAfter: nil), .unauthorized)
        XCTAssertEqual(ClaudeWebClient.classify(status: 403, body: Data("{\"error\":{\"type\":\"permission_error\"}}".utf8), retryAfter: nil), .server(403))
        XCTAssertEqual(ClaudeWebClient.classify(status: 429, body: Data(), retryAfter: 30), .rateLimited(retryAfter: 30))
    }
}
