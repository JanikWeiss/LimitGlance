import AppKit
import LimitGlanceKit
import SwiftUI

/// Öffnet das Anmelde- und das Einstellungsfenster. Menüleisten-Apps müssen sich dafür selbst in den Vordergrund holen.
@MainActor
final class WindowManager {
    static let shared = WindowManager()

    private var loginWindow: NSWindow?
    private var settingsWindow: NSWindow?

    func showLogin() {
        if let w = loginWindow {
            bringToFront(w)
            return
        }
        let view = LoginView(store: UsageStore.shared) { [weak self] in
            self?.loginWindow?.close()
        }
        .frame(minWidth: 460, idealWidth: 480, minHeight: 640, idealHeight: 760)
        let w = makeWindow(title: L10n.t("login.title"), view: view, resizable: true)
        w.setContentSize(NSSize(width: 480, height: 760))
        loginWindow = w
        observeClose(w) { [weak self] in self?.loginWindow = nil }
        bringToFront(w)
    }

    func showSettings() {
        if let w = settingsWindow {
            bringToFront(w)
            return
        }
        let w = makeWindow(title: "LimitGlance – \(L10n.t("settings.title"))",
                           view: MacSettingsView(store: UsageStore.shared), resizable: false)
        settingsWindow = w
        observeClose(w) { [weak self] in self?.settingsWindow = nil }
        bringToFront(w)
    }

    private func makeWindow<V: View>(title: String, view: V, resizable: Bool) -> NSWindow {
        let controller = NSHostingController(rootView: view)
        let w = NSWindow(contentViewController: controller)
        w.title = title
        w.styleMask = resizable ? [.titled, .closable, .resizable, .miniaturizable] : [.titled, .closable]
        w.isReleasedWhenClosed = false
        w.center()
        return w
    }

    private func observeClose(_ w: NSWindow, _ action: @escaping () -> Void) {
        var token: NSObjectProtocol?
        token = NotificationCenter.default.addObserver(forName: NSWindow.willCloseNotification, object: w, queue: .main) { _ in
            action()
            if let token { NotificationCenter.default.removeObserver(token) }
        }
    }

    private func bringToFront(_ w: NSWindow) {
        NSApp.activate(ignoringOtherApps: true)
        w.makeKeyAndOrderFront(nil)
        w.orderFrontRegardless()
    }
}
