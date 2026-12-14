import LimitGlanceKit
import ServiceManagement
import SwiftUI

struct MacSettingsView: View {
    @ObservedObject var store: UsageStore
    @State private var launchAtLogin = SMAppService.mainApp.status == .enabled
    @State private var organizations: [Organization] = []
    @State private var selectedOrg: String = ""

    private let intervals = [5, 10, 15, 30]

    var body: some View {
        Form {
            Section(L10n.t("settings.general")) {
                Toggle(L10n.t("settings.autostart"), isOn: $launchAtLogin)
                    .onChange(of: launchAtLogin) { newValue in
                        do {
                            if newValue { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
                        } catch {
                            launchAtLogin = SMAppService.mainApp.status == .enabled
                        }
                    }
                Picker(L10n.t("settings.interval"), selection: $store.settings.intervalMinutes) {
                    ForEach(intervals, id: \.self) { Text(L10n.t("settings.interval.minutes", $0)).tag($0) }
                }
                Picker(L10n.t("settings.trayStyle"), selection: $store.settings.menuBarStyle) {
                    Text(L10n.t("menubar.style.twoNumbers")).tag(AppSettings.MenuBarStyle.twoNumbers)
                    Text(L10n.t("menubar.style.barsAndPercent")).tag(AppSettings.MenuBarStyle.barsAndPercent)
                    Text(L10n.t("menubar.style.bars")).tag(AppSettings.MenuBarStyle.bars)
                    Text(L10n.t("menubar.style.percent")).tag(AppSettings.MenuBarStyle.percent)
                }
            }
            ColorSettingsSection(store: store)
            Section(L10n.t("settings.notifications")) {
                Toggle(L10n.t("settings.notify.session"), isOn: $store.settings.notifySession)
                Toggle(L10n.t("settings.notify.weekly"), isOn: $store.settings.notifyWeekly)
                Toggle(L10n.t("settings.notify.reset"), isOn: $store.settings.notifyReset)
            }
            Section(L10n.t("settings.account")) {
                if organizations.count > 1 {
                    Picker(L10n.t("settings.organization"), selection: $selectedOrg) {
                        ForEach(organizations) { Text($0.name).tag($0.uuid) }
                    }
                    .onChange(of: selectedOrg) { uuid in
                        guard uuid != store.credentials?.organizationId,
                              let org = organizations.first(where: { $0.uuid == uuid }) else { return }
                        Task { await store.switchOrganization(org) }
                    }
                } else if let name = store.credentials?.organizationName {
                    LabeledContent(L10n.t("settings.organization"), value: name)
                }
                if store.isSignedIn {
                    Button(L10n.t("action.signOut"), role: .destructive) {
                        store.signOut()
                        WebLoginModel.clearWebsiteData()
                    }
                } else {
                    Button(L10n.t("action.signIn")) { WindowManager.shared.showLogin() }
                }
            }
            Section(L10n.t("settings.about")) {
                LabeledContent("Version", value: Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "–")
                Text(L10n.t("app.disclaimer")).font(.caption).foregroundStyle(.secondary)
                Link("github.com/JanikWeiss/LimitGlance", destination: URL(string: "https://github.com/JanikWeiss/LimitGlance")!)
            }
        }
        .formStyle(.grouped)
        .frame(width: 460)
        .fixedSize(horizontal: false, vertical: true)
        .task {
            organizations = await store.organizations()
            selectedOrg = store.credentials?.organizationId ?? ""
        }
    }
}
