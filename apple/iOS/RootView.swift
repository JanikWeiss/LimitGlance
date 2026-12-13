import LimitGlanceKit
import SwiftUI

struct RootView: View {
    @ObservedObject var store: UsageStore
    @State private var showLogin = false
    @State private var showSettings = false

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(spacing: 16) {
                    if let org = store.snapshot?.organizationName, !org.isEmpty {
                        Text(org)
                            .font(.subheadline)
                            .foregroundStyle(.secondary)
                            .lineLimit(1)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(.horizontal, 4)
                    }
                    if store.isSignedIn, let snap = store.snapshot, snap.status == .limits {
                        HeroRings(snapshot: snap)
                            .padding(.top, 8)
                    }
                    DashboardView(store: store, onSignIn: { showLogin = true })
                    if store.isSignedIn {
                        UpdatedLabel(store: store)
                    }
                    Text(L10n.t("app.disclaimer"))
                        .font(.caption2)
                        .foregroundStyle(.tertiary)
                        .padding(.top, 8)
                }
                .padding(.horizontal)
                .padding(.bottom, 24)
            }
            .background(Color(uiColor: .systemGroupedBackground))
            .navigationTitle("LimitGlance")
            .toolbar {
                ToolbarItemGroup(placement: .topBarTrailing) {
                    Link(destination: URL(string: "https://claude.ai/settings/usage")!) {
                        Image(systemName: "safari")
                    }
                    Button { showSettings = true } label: { Image(systemName: "gearshape") }
                }
            }
            .refreshable { await store.refreshNow() }
        }
        .tint(Palette.session)
        .sheet(isPresented: $showLogin) {
            NavigationStack {
                LoginView(store: store) { showLogin = false }
                    .toolbar {
                        ToolbarItem(placement: .cancellationAction) {
                            Button { showLogin = false } label: { Image(systemName: "xmark") }
                        }
                    }
                    .navigationBarTitleDisplayMode(.inline)
            }
        }
        .sheet(isPresented: $showSettings) {
            SettingsView(store: store, showLogin: $showLogin)
        }
        .onAppear {
            if !store.isSignedIn && !store.isDemo { showLogin = true }
            if store.isDemo && DemoMode.shouldShowSettings { showSettings = true }
        }
    }
}

/// Große Doppelring-Anzeige oben: außen 5 Stunden, innen Woche.
struct HeroRings: View {
    var snapshot: UsageSnapshot

    var body: some View {
        TimelineView(.periodic(from: .now, by: 30)) { ctx in
            let now = ctx.date
            let s = snapshot.session?.effectivePercent(at: now)
            let w = snapshot.weekly?.effectivePercent(at: now)
            HStack(spacing: 24) {
                DoubleRing(outer: (s ?? 0) / 100, inner: (w ?? 0) / 100,
                           outerColor: Palette.color(for: s ?? 0, accent: Palette.session),
                           innerColor: Palette.color(for: w ?? 0, accent: Palette.weekly),
                           lineWidth: 14)
                    .frame(width: 140, height: 140)
                VStack(alignment: .leading, spacing: 14) {
                    legend(L10n.t("limit.session.short"), s, Palette.session)
                    legend(L10n.t("limit.weekly.short"), w, Palette.weekly)
                }
                Spacer(minLength: 0)
            }
            .padding(20)
            .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 20, style: .continuous))
        }
    }

    private func legend(_ title: String, _ value: Double?, _ color: Color) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack(spacing: 6) {
                Circle().fill(color).frame(width: 8, height: 8)
                Text(title).font(.subheadline).foregroundStyle(.secondary)
            }
            Text(value.map(TimeFormat.percent) ?? "–")
                .font(.system(size: 30, weight: .semibold, design: .rounded))
                .monospacedDigit()
                .contentTransition(.numericText())
        }
    }
}
