import Foundation
import Network
import SwiftUI
import UserNotifications
#if canImport(WidgetKit)
import WidgetKit
#endif

/// Zentraler Zustand der App (Mac und iPhone): aktueller Stand, Fehler, Einstellungen
/// und die Hintergrundschleife, die regelmäßig aktualisiert.
@MainActor
public final class UsageStore: ObservableObject {
    public static let shared = UsageStore()

    @Published public private(set) var snapshot: UsageSnapshot?
    @Published public private(set) var lastError: UsageError?
    @Published public private(set) var isRefreshing = false
    @Published public private(set) var credentials: Credentials?
    @Published public var settings: AppSettings {
        didSet {
            if !isDemo { SharedStore.saveSettings(settings) }
            applySettings()
            if oldValue.colors != settings.colors, !isDemo { reloadWidgets() }
        }
    }
    /// Wird alle 30 Sekunden erhöht, damit z. B. das Menüleisten-Symbol neu gezeichnet wird.
    @Published public private(set) var tick = 0

    public let client = ClaudeWebClient()
    private var policy = RefreshPolicy()
    private var planner: NotificationPlanner
    private var loopTask: Task<Void, Never>?
    private var tickTimer: Timer?
    private var lastManualRefresh = Date.distantPast

    public var isSignedIn: Bool { credentials?.isValid == true }

    /// Hat das Gerät gerade Netz? Ohne Netz wird nicht abgefragt; kommt es zurück, wird gleich aktualisiert.
    @Published public private(set) var isOnline = true
    private let pathMonitor = NWPathMonitor()

    private init() {
        let s = SharedStore.loadSettings()
        settings = s
        planner = NotificationPlanner(sentKeys: s.sentNotificationKeys)
        credentials = SharedStore.loadCredentials()
        snapshot = credentials == nil ? nil : SharedStore.loadSnapshot()
        applySettings()
        tickTimer = Timer.scheduledTimer(withTimeInterval: 30, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.tick &+= 1 }
        }
        pathMonitor.pathUpdateHandler = { [weak self] path in
            let online = path.status == .satisfied
            Task { @MainActor in self?.networkChanged(online: online) }
        }
        pathMonitor.start(queue: DispatchQueue(label: "LimitGlance.network", qos: .utility))
    }

    private func networkChanged(online: Bool) {
        let cameBack = online && !isOnline
        isOnline = online
        guard cameBack, !isDemo, loopTask != nil else { return }
        // Netz ist zurück (z. B. nach dem Aufwachen oder Flugmodus): kurz warten, bis WLAN und DNS bereit sind,
        // dann aktualisieren. Nur wenn der letzte Versuch am Netz scheiterte; die 5-Minuten-Regel bleibt.
        switch lastError {
        case .some(.offline), .some(.network):
            Task { [weak self] in
                try? await Task.sleep(nanoseconds: 3_000_000_000)
                self?.start()
            }
        default:
            break
        }
    }

    private func applySettings() {
        policy.interval = TimeInterval(max(5, settings.intervalMinutes) * 60)
        planner.notifySession = settings.notifySession
        planner.notifyWeekly = settings.notifyWeekly
        planner.notifyReset = settings.notifyReset
        Palette.colors = settings.colors ?? ColorSettings()
    }

    // MARK: - Demo (für Screenshots, speichert nichts)

    /// True, solange Beispieldaten angezeigt werden. Dann wird nichts abgerufen und nichts gespeichert.
    @Published public private(set) var isDemo = false

    public func enterDemo(_ scenario: DemoScenario) {
        isDemo = true
        stop()
        let snap = scenario.snapshot(now: Date())
        credentials = scenario.signedIn
            ? Credentials(sessionKey: "demo", organizationId: "demo", organizationName: snap?.organizationName)
            : nil
        snapshot = snap
        lastError = scenario.error
    }

    // MARK: - Schleife

    private var lastAttempt = Date.distantPast

    public func start() {
        guard !isDemo else { return }
        loopTask?.cancel()
        loopTask = Task { [weak self] in
            while !Task.isCancelled {
                guard let self else { return }
                // Neustart (Aufwachen, Einstellungen): nicht sofort erneut abfragen, wenn der letzte
                // Versuch weniger als eine Minute her ist. Gleiches Verhalten wie UsageService.cs.
                let sinceLast = Date().timeIntervalSince(self.lastAttempt)
                if self.isSignedIn, sinceLast >= 60 { await self.refresh() }
                var delay = self.policy.nextDelay(snapshot: self.snapshot, now: Date(), lastError: self.lastError)
                if sinceLast < 60, sinceLast < delay { delay -= sinceLast }
                try? await Task.sleep(nanoseconds: UInt64(delay * 1_000_000_000))
            }
        }
    }

    public func stop() {
        loopTask?.cancel()
        loopTask = nil
    }

    /// Manuell aktualisieren (höchstens alle 10 Sekunden).
    public func refreshNow() async {
        guard Date().timeIntervalSince(lastManualRefresh) > 10 else { return }
        lastManualRefresh = Date()
        await refresh()
    }

    /// Aktualisieren, wenn der Stand älter als `maxAge` ist (z. B. beim Öffnen).
    public func refreshIfStale(maxAge: TimeInterval = 5 * 60) async {
        if let s = snapshot, Date().timeIntervalSince(s.fetchedAt) < maxAge { return }
        // Nach einem Fehler nicht bei jedem Öffnen sofort neu fragen, sondern den Abstand der Schleife abwarten.
        if Date().timeIntervalSince(lastAttempt) < maxAge { return }
        await refresh()
    }

    public func refresh() async {
        guard !isDemo, !isRefreshing, var creds = credentials, creds.isValid else { return }
        // Ohne Netz gar nicht erst fragen. Zählt nicht als Fehlversuch und nicht als Abfrage.
        guard isOnline else {
            if lastError?.requiresSignIn != true { lastError = .offline }
            return
        }
        let startKey = creds.sessionKey
        let previousAttempt = lastAttempt
        isRefreshing = true
        lastAttempt = Date()
        defer { isRefreshing = false }
        do {
            let snap = try await client.fetchSnapshot(&creds)
            snapshot = snap
            lastError = nil
            policy.recordSuccess()
            SharedStore.saveSnapshot(snap)
            deliver(planner.evaluate(snap, now: Date()))
            settings.sentNotificationKeys = planner.sentKeys
            reloadWidgets()
        } catch let e as UsageError where e.isOffline {
            // Netz weg: claude.ai wurde nicht erreicht, also kein Versuch im Sinne der 5-Minuten-Regel.
            lastError = e
            lastAttempt = previousAttempt
        } catch let e as UsageError {
            lastError = e
            policy.recordFailure()
        } catch {
            lastError = .network(error.localizedDescription)
            policy.recordFailure()
        }
        // Cookies können sich geändert haben (erneuerter sessionKey, Cloudflare).
        // Nur übernehmen, wenn währenddessen nicht abgemeldet oder ein anderes Konto angemeldet wurde.
        if credentials?.sessionKey == startKey {
            credentials = creds
            SharedStore.saveCredentials(creds)
        }
    }

    // MARK: - Anmeldung

    public func signIn(_ creds: Credentials, snapshot first: UsageSnapshot?) {
        credentials = creds
        SharedStore.saveCredentials(creds)
        if let first {
            snapshot = first
            SharedStore.saveSnapshot(first)
        }
        lastError = nil
        policy.recordSuccess()
        requestNotificationPermission()
        reloadWidgets()
        start()
    }

    public func signOut() {
        credentials = nil
        snapshot = nil
        lastError = nil
        SharedStore.saveCredentials(nil)
        reloadWidgets()
    }

    /// Prüft neue Anmeldedaten und liefert den ersten Stand (Anmeldefenster).
    public func validate(_ creds: Credentials) async throws -> (Credentials, UsageSnapshot) {
        var c = creds
        let snap = try await client.fetchSnapshot(&c)
        return (c, snap)
    }

    public func organizations() async -> [Organization] {
        guard !isDemo, var creds = credentials else { return [] }
        let orgs = (try? await client.organizations(&creds)) ?? []
        return orgs
    }

    public func switchOrganization(_ org: Organization) async {
        guard !isDemo, var creds = credentials else { return }
        creds.organizationId = org.uuid
        creds.organizationName = org.name
        credentials = creds
        SharedStore.saveCredentials(creds)
        await refresh()
    }

    // MARK: - Benachrichtigungen & Widgets

    public func requestNotificationPermission() {
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { _, _ in }
    }

    private func deliver(_ notes: [PlannedNotification]) {
        let center = UNUserNotificationCenter.current()
        for n in notes {
            let content = UNMutableNotificationContent()
            content.title = n.title
            content.body = n.body
            content.sound = .default
            center.add(UNNotificationRequest(identifier: n.key, content: content, trigger: nil))
        }
    }

    public func reloadWidgets() {
        #if canImport(WidgetKit) && os(iOS)
        WidgetCenter.shared.reloadAllTimelines()
        #endif
    }

    /// Daten neu aus dem gemeinsamen Speicher lesen (z. B. nachdem das Widget aktualisiert hat).
    public func reloadFromDisk() {
        if let s = SharedStore.loadSnapshot(), s.fetchedAt > (snapshot?.fetchedAt ?? .distantPast) {
            snapshot = s
        }
        if let c = SharedStore.loadCredentials(), c.isValid { credentials = c }
    }
}
