import AppKit
import LimitGlanceKit
import SwiftUI
import UserNotifications

/// macOS: Die App lebt nur in der Menüleiste (kein Dock-Symbol, siehe LSUIElement in project.yml).
@main
struct LimitGlanceMacApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @StateObject private var store = UsageStore.shared

    var body: some Scene {
        MenuBarExtra {
            PopoverView(store: store)
        } label: {
            MenuBarLabel(store: store)
        }
        .menuBarExtraStyle(.window)
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate, UNUserNotificationCenterDelegate {
    func applicationDidFinishLaunching(_ notification: Notification) {
        if let dir = MacScreenshots.outputDirectory {
            Task { @MainActor in
                await MacScreenshots.run(into: dir)
                exit(0)
            }
            return
        }
        UNUserNotificationCenter.current().delegate = self
        Task { @MainActor in
            let store = UsageStore.shared
            store.start()
            if !store.isSignedIn {
                WindowManager.shared.showLogin()
            }
        }
        // Nach dem Aufwachen aus dem Ruhezustand aktualisieren. Ein paar Sekunden warten, bis das WLAN wieder
        // verbunden ist; ist es dann noch nicht da, holt die App das nach, sobald das Netz zurückkommt.
        NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didWakeNotification, object: nil, queue: .main
        ) { _ in
            Task { @MainActor in
                try? await Task.sleep(nanoseconds: 5_000_000_000)
                UsageStore.shared.start()
            }
        }
    }

    // Benachrichtigungen auch anzeigen, während die App "aktiv" ist (Menüleisten-Apps sind das fast immer).
    func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void) {
        completionHandler([.banner, .sound])
    }
}

/// Das Symbol in der Menüleiste.
struct MenuBarLabel: View {
    @ObservedObject var store: UsageStore

    var body: some View {
        let _ = store.tick // alle 30 s neu zeichnen (z. B. nach einem Reset)
        Image(nsImage: MenuBarIcon.make(
            snapshot: store.snapshot,
            style: store.settings.menuBarStyle,
            signedIn: store.isSignedIn,
            hasError: store.lastError != nil
        ))
        .accessibilityLabel(Text(spokenLabel))
    }

    /// Was VoiceOver beim Menüleisten-Symbol vorliest, z. B. "LimitGlance, 5 Std. 42 %, Woche 18 %".
    private var spokenLabel: String {
        var parts = [L10n.t("app.name")]
        let now = Date()
        if let s = store.snapshot?.session {
            parts.append("\(L10n.t("limit.session.short")) \(TimeFormat.percent(s.effectivePercent(at: now)))")
        }
        if let w = store.snapshot?.weekly {
            parts.append("\(L10n.t("limit.weekly.short")) \(TimeFormat.percent(w.effectivePercent(at: now)))")
        }
        return parts.joined(separator: ", ")
    }
}

/// Inhalt des Fensters, das beim Klick auf das Menüleisten-Symbol aufgeht.
struct PopoverView: View {
    @ObservedObject var store: UsageStore
    @State private var spin = false

    var body: some View {
        VStack(spacing: 12) {
            header
            DashboardView(store: store, onSignIn: { WindowManager.shared.showLogin() })
            footer
        }
        .padding(14)
        .frame(width: 340)
        .onAppear { Task { await store.refreshIfStale() } }
    }

    private var header: some View {
        HStack(spacing: 8) {
            Image(nsImage: NSApp.applicationIconImage)
                .resizable()
                .frame(width: 22, height: 22)
            VStack(alignment: .leading, spacing: 0) {
                Text("LimitGlance").font(.headline)
                if let org = store.snapshot?.organizationName ?? store.credentials?.organizationName, !org.isEmpty {
                    Text(org).font(.caption).foregroundStyle(.secondary).lineLimit(1)
                }
            }
            Spacer()
            iconButton("safari", help: L10n.t("action.openUsagePage")) {
                NSWorkspace.shared.open(URL(string: "https://claude.ai/settings/usage")!)
            }
            Button {
                Task { await store.refreshNow() }
            } label: {
                Image(systemName: "arrow.clockwise")
                    .rotationEffect(.degrees(store.isRefreshing ? 360 : 0))
                    .animation(store.isRefreshing ? .linear(duration: 0.9).repeatForever(autoreverses: false) : .default,
                               value: store.isRefreshing)
                    .frame(width: 26, height: 26)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.borderless)
            .help(L10n.t("action.refresh"))
            .disabled(!store.isSignedIn)
            iconButton("gearshape", help: L10n.t("action.settings")) {
                WindowManager.shared.showSettings()
            }
        }
    }

    private var footer: some View {
        HStack {
            UpdatedLabel(store: store)
            Spacer()
            Text(L10n.t("app.disclaimer")).font(.caption2).foregroundStyle(.tertiary).lineLimit(1)
            iconButton("power", help: L10n.t("action.quit")) { NSApp.terminate(nil) }
        }
    }

    private func iconButton(_ symbol: String, help: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: symbol)
                .frame(width: 26, height: 26)
                .contentShape(Rectangle())
        }
        .buttonStyle(.borderless)
        .help(help)
    }
}
