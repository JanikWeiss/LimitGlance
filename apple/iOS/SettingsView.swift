import LimitGlanceKit
import SwiftUI

struct SettingsView: View {
    @ObservedObject var store: UsageStore
    @Binding var showLogin: Bool
    @Environment(\.dismiss) private var dismiss
    @State private var organizations: [Organization] = []
    @State private var selectedOrg = ""

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    Text(L10n.t("settings.widgetHint")).font(.callout)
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
                        .onChange(of: selectedOrg) { _, uuid in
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
                            dismiss()
                        }
                    } else {
                        Button(L10n.t("action.signIn")) {
                            dismiss()
                            showLogin = true
                        }
                    }
                }
                Section(L10n.t("settings.about")) {
                    LabeledContent("Version", value: Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "–")
                    Text(L10n.t("app.disclaimer")).font(.caption).foregroundStyle(.secondary)
                    Link("github.com/JanikWeiss/LimitGlance", destination: URL(string: "https://github.com/JanikWeiss/LimitGlance")!)
                }
            }
            .navigationTitle(L10n.t("settings.title"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("OK") { dismiss() }
                }
            }
            .task {
                organizations = await store.organizations()
                selectedOrg = store.credentials?.organizationId ?? ""
            }
        }
    }
}
