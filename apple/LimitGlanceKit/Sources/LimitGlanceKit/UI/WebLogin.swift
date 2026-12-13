#if canImport(WebKit)
import SwiftUI
import WebKit

/// Anmeldung direkt bei claude.ai in einem eingebetteten Browserfenster.
/// Sobald claude.ai das Cookie "sessionKey" setzt, wird es übernommen und geprüft. Das Passwort sieht die App nie.
@MainActor
public final class WebLoginModel: NSObject, ObservableObject {
    public enum State: Equatable {
        case loading
        case waiting
        case validating
        case success(String)
        case failed(String)
    }

    @Published public var state: State = .loading
    public let webView: WKWebView
    private var timer: Timer?
    private var rejectedKey: String?
    /// Nach einem Fehler, der keine neue Anmeldung braucht (Netz, Drosselung): nicht jede Sekunde neu prüfen.
    private var retryNotBefore = Date.distantPast
    private let store: UsageStore
    private let onFinished: () -> Void

    public init(store: UsageStore, onFinished: @escaping () -> Void) {
        self.store = store
        self.onFinished = onFinished
        let config = WKWebViewConfiguration()
        config.websiteDataStore = .default()
        webView = WKWebView(frame: .zero, configuration: config)
        // Safari-Kennung, damit z. B. die Google-Anmeldung das Fenster nicht ablehnt.
        webView.customUserAgent = Credentials.defaultUserAgent
        super.init()
        webView.navigationDelegate = self
        webView.uiDelegate = self
    }

    public func start() {
        webView.load(URLRequest(url: URL(string: "https://claude.ai/login")!))
        timer?.invalidate()
        timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.checkCookies() }
        }
    }

    public func stop() {
        timer?.invalidate()
        timer = nil
    }

    private func checkCookies() {
        guard state != .validating else { return }
        if case .success = state { return }
        webView.configuration.websiteDataStore.httpCookieStore.getAllCookies { [weak self] cookies in
            Task { @MainActor in
                guard let self,
                      let creds = Credentials.from(cookies: cookies, userAgent: Credentials.defaultUserAgent),
                      creds.sessionKey != self.rejectedKey,
                      Date() >= self.retryNotBefore else { return }
                await self.validate(creds)
            }
        }
    }

    public func validate(_ creds: Credentials) async {
        guard state != .validating else { return }
        state = .validating
        do {
            let (checked, snap) = try await store.validate(creds)
            state = .success(checked.organizationName ?? "")
            store.signIn(checked, snapshot: snap)
            stop()
            try? await Task.sleep(nanoseconds: 700_000_000)
            onFinished()
        } catch let e as UsageError {
            if e.requiresSignIn { rejectedKey = creds.sessionKey } else { retryNotBefore = Date().addingTimeInterval(15) }
            state = .failed(e.message)
        } catch {
            state = .failed(error.localizedDescription)
        }
    }

    /// Browserdaten von claude.ai löschen (beim Abmelden), damit die nächste Anmeldung frisch beginnt.
    public static func clearWebsiteData() {
        let store = WKWebsiteDataStore.default()
        store.fetchDataRecords(ofTypes: WKWebsiteDataStore.allWebsiteDataTypes()) { records in
            let claude = records.filter { $0.displayName.contains("claude.ai") || $0.displayName.contains("anthropic") }
            store.removeData(ofTypes: WKWebsiteDataStore.allWebsiteDataTypes(), for: claude) {}
        }
    }
}

extension WebLoginModel: WKNavigationDelegate, WKUIDelegate {
    public func webView(_ webView: WKWebView, didStartProvisionalNavigation navigation: WKNavigation!) {
        if state == .waiting { state = .loading }
    }

    public func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        if state == .loading { state = .waiting }
        checkCookies()
    }

    /// Popups (z. B. Google-Anmeldung) im selben Fenster öffnen.
    public func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                        for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if navigationAction.targetFrame == nil { webView.load(navigationAction.request) }
        return nil
    }
}

#if os(macOS)
public struct WebViewContainer: NSViewRepresentable {
    let webView: WKWebView
    public init(webView: WKWebView) { self.webView = webView }
    public func makeNSView(context: Context) -> WKWebView { webView }
    public func updateNSView(_ nsView: WKWebView, context: Context) {}
}
#else
public struct WebViewContainer: UIViewRepresentable {
    let webView: WKWebView
    public init(webView: WKWebView) { self.webView = webView }
    public func makeUIView(context: Context) -> WKWebView { webView }
    public func updateUIView(_ uiView: WKWebView, context: Context) {}
}
#endif

/// Das komplette Anmeldefenster (Mac) bzw. -blatt (iPhone).
public struct LoginView: View {
    @StateObject private var model: WebLoginModel
    @State private var showManual = false
    @State private var manualKey = ""

    public init(store: UsageStore, onFinished: @escaping () -> Void) {
        _model = StateObject(wrappedValue: WebLoginModel(store: store, onFinished: onFinished))
    }

    public var body: some View {
        VStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 6) {
                Text(L10n.t("login.title")).font(.headline)
                Text(L10n.t("login.hint")).font(.callout).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                statusLine
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(16)
            Divider()
            ZStack(alignment: .top) {
                WebViewContainer(webView: model.webView)
                if model.state == .loading {
                    ProgressView().progressViewStyle(.linear).frame(maxWidth: .infinity)
                }
            }
            Divider()
            VStack(alignment: .leading, spacing: 8) {
                Button(L10n.t("login.manual")) { withAnimation { showManual.toggle() } }
                    .buttonStyle(.plain).font(.caption).foregroundStyle(.secondary)
                if showManual {
                    Text(L10n.t("login.manual.hint")).font(.caption2).foregroundStyle(.secondary)
                    HStack {
                        SecureField("sk-ant-sid…", text: $manualKey)
                            .textFieldStyle(.roundedBorder)
                        Button("OK") {
                            var key = manualKey.trimmingCharacters(in: .whitespacesAndNewlines)
                            if key.hasPrefix("sessionKey=") { key.removeFirst("sessionKey=".count) }
                            guard key.count > 20 else { return }
                            Task { await model.validate(Credentials(sessionKey: key)) }
                        }
                    }
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(12)
        }
        .onAppear { model.start() }
        .onDisappear { model.stop() }
    }

    @ViewBuilder private var statusLine: some View {
        switch model.state {
        case .validating:
            Label(L10n.t("login.validating"), systemImage: "hourglass").font(.callout.weight(.semibold))
        case .success(let name):
            Label(L10n.t("login.success", name), systemImage: "checkmark.circle.fill")
                .font(.callout.weight(.semibold)).foregroundStyle(.green)
        case .failed(let message):
            Label(message, systemImage: "exclamationmark.triangle.fill")
                .font(.callout.weight(.semibold)).foregroundStyle(.orange)
        default:
            EmptyView()
        }
    }
}
#endif
