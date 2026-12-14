import SwiftUI

/// Karte für ein großes Limit (5 Stunden oder Woche).
public struct LimitCard: View {
    var limit: UsageLimit
    var now: Date

    public init(limit: UsageLimit, now: Date) {
        self.limit = limit
        self.now = now
    }

    public var body: some View {
        let pct = limit.effectivePercent(at: now)
        let color = Palette.color(for: pct, accent: Palette.accent(for: limit.kind))
        VStack(alignment: .leading, spacing: 8) {
            HStack(alignment: .firstTextBaseline) {
                Text(Palette.title(for: limit))
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                Spacer()
                Text(TimeFormat.percent(pct))
                    .font(.system(size: 26, weight: .semibold, design: .rounded))
                    .monospacedDigit()
                    .contentTransitionNumeric()
            }
            MeterBar(value: pct / 100, pace: limit.elapsedFraction(at: now), color: color)
            Text(TimeFormat.resetLine(limit, now: now))
                .font(.caption)
                .foregroundStyle(.secondary)
                .lineLimit(1)
                .minimumScaleFactor(0.85)
            // Prognose: reicht es bis zum Reset?
            if let pace = TimeFormat.paceLine(limit, now: now) {
                let runsOut = limit.projection(at: now)?.runsOut == true
                Label(pace, systemImage: runsOut ? "exclamationmark.triangle.fill" : "checkmark.circle")
                    .font(.caption.weight(runsOut ? .semibold : .regular))
                    .foregroundStyle(runsOut ? AnyShapeStyle(Palette.warning) : AnyShapeStyle(.secondary))
                    .lineLimit(1)
                    .minimumScaleFactor(0.85)
                    .padding(.top, -4)
            }
        }
        .accessibilityElement(children: .combine)
        .padding(14)
        .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Color.primary.opacity(0.07)))
    }
}

/// Kleine Zeile für modellbezogene Wochenlimits.
public struct ModelRow: View {
    var limit: UsageLimit
    var now: Date

    public init(limit: UsageLimit, now: Date) {
        self.limit = limit
        self.now = now
    }

    public var body: some View {
        let pct = limit.effectivePercent(at: now)
        HStack(spacing: 10) {
            Text(limit.name ?? "")
                .font(.caption)
                .frame(width: 70, alignment: .leading)
                .lineLimit(1)
            MeterBar(value: pct / 100, pace: limit.elapsedFraction(at: now),
                     color: Palette.color(for: pct, accent: Palette.model), height: 6)
            Text(TimeFormat.percent(pct))
                .font(.caption)
                .monospacedDigit()
                .frame(width: 40, alignment: .trailing)
        }
        .help(TimeFormat.resetLine(limit, now: now))
    }
}

/// Gutgeschriebene Resets (nur in der Übersicht, nicht im Widget).
/// Einlösen geht nur auf claude.ai, deshalb öffnet der Knopf die Nutzungsseite.
public struct ResetsCard: View {
    var resets: [ResetCredit]
    var now: Date

    public init(resets: [ResetCredit], now: Date) {
        self.resets = resets
        self.now = now
    }

    public var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text(L10n.t("resets.title")).font(.caption).foregroundStyle(.secondary)
                Spacer()
                Link(destination: URL(string: "https://claude.ai/settings/usage")!) {
                    HStack(spacing: 3) {
                        Text(L10n.t("resets.redeem"))
                        Image(systemName: "arrow.up.right").font(.caption2.weight(.semibold))
                    }
                    .font(.caption.weight(.medium))
                    .foregroundStyle(Palette.session)
                }
                .help(L10n.t("resets.redeem.help"))
            }
            ForEach(Array(resets.enumerated()), id: \.offset) { _, r in
                HStack(alignment: .center, spacing: 10) {
                    Image(systemName: "arrow.counterclockwise")
                        .font(.system(size: 12, weight: .bold))
                        .foregroundStyle(.white)
                        .frame(width: 24, height: 24)
                        .background(color(r).opacity(r.usableNow ? 1 : 0.55), in: Circle())
                    VStack(alignment: .leading, spacing: 1) {
                        Text(TimeFormat.resetTitle(r)).font(.subheadline.weight(.medium)).lineLimit(1)
                        Text(TimeFormat.resetDetail(r, now: now))
                            .font(.caption)
                            .foregroundStyle(.secondary)
                            .lineLimit(1)
                            .minimumScaleFactor(0.85)
                    }
                    Spacer(minLength: 4)
                    Text("×\(r.count)")
                        .font(.system(.subheadline, design: .rounded).weight(.semibold))
                        .monospacedDigit()
                        .padding(.horizontal, 8)
                        .padding(.vertical, 2)
                        .background(color(r).opacity(0.15), in: Capsule())
                }
                .accessibilityElement(children: .combine)
            }
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    private func color(_ r: ResetCredit) -> Color {
        switch r.kind {
        case .session, .full: return Palette.session
        case .weekly: return Palette.weekly
        case .model, .other: return Palette.model
        }
    }
}

/// Der komplette Inhalt: Limits, Modelle, Zusatznutzung, Hinweise, Fehler.
/// Wird im Menüleisten-Popover (Mac) und auf dem Hauptbildschirm (iPhone) verwendet.
public struct DashboardView: View {
    @ObservedObject var store: UsageStore
    var onSignIn: () -> Void

    public init(store: UsageStore, onSignIn: @escaping () -> Void) {
        self.store = store
        self.onSignIn = onSignIn
    }

    public var body: some View {
        TimelineView(.periodic(from: .now, by: 1)) { context in
            content(now: context.date)
        }
    }

    @ViewBuilder
    private func content(now: Date) -> some View {
        VStack(spacing: 10) {
            if !store.isSignedIn {
                signedOutCard
            } else {
                if let snap = store.snapshot {
                    if let s = snap.session { LimitCard(limit: s, now: now).transition(.opacity) }
                    if let w = snap.weekly { LimitCard(limit: w, now: now).transition(.opacity) }
                    if !snap.models.isEmpty {
                        VStack(alignment: .leading, spacing: 8) {
                            Text(L10n.t("limit.models.header")).font(.caption).foregroundStyle(.secondary)
                            ForEach(snap.models) { ModelRow(limit: $0, now: now) }
                        }
                        .padding(14)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                    }
                    if let extra = snap.extra, extra.enabled { extraCard(extra) }
                    if !snap.resets.isEmpty { ResetsCard(resets: snap.resets, now: now) }
                    if snap.status != .limits { statusCard(snap.status) }
                } else if store.lastError == nil {
                    ProgressView().padding(30)
                }
                if let err = store.lastError { errorBanner(err) }
            }
        }
        .animation(.easeInOut(duration: 0.25), value: store.snapshot)
    }

    private var signedOutCard: some View {
        VStack(spacing: 14) {
            Image(systemName: "gauge.with.dots.needle.67percent")
                .font(.system(size: 40, weight: .light))
                .foregroundStyle(Palette.session)
            Text(L10n.t("app.tagline"))
                .font(.headline)
                .multilineTextAlignment(.center)
            Button(action: onSignIn) {
                Text(L10n.t("action.signIn")).frame(maxWidth: 240)
            }
            .buttonStyle(.borderedProminent)
            .tint(Palette.session)
            .controlSize(.large)
        }
        .padding(24)
        .frame(maxWidth: .infinity)
    }

    private func extraCard(_ extra: ExtraUsage) -> some View {
        let used = TimeFormat.money(extra.usedMinor ?? 0, currency: extra.currency)
        let text = extra.limitMinor.map { L10n.t("extra.ofLimit", used, TimeFormat.money($0, currency: extra.currency)) }
            ?? L10n.t("extra.noLimit", used)
        return VStack(alignment: .leading, spacing: 8) {
            HStack {
                Text(L10n.t("extra.title")).font(.caption).foregroundStyle(.secondary)
                Spacer()
                Text(text).font(.caption).monospacedDigit()
            }
            if let p = extra.percent {
                MeterBar(value: p / 100, color: Palette.extra, height: 6)
            }
        }
        .padding(14)
        .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    private func statusCard(_ status: PlanStatus) -> some View {
        let (title, body): (String, String) = {
            switch status {
            case .noWindowLimits: return (L10n.t("status.noWindowLimits.title"), L10n.t("status.noWindowLimits.body"))
            case .dashboardDisabled: return (L10n.t("status.dashboardDisabled.title"), L10n.t("status.dashboardDisabled.body"))
            default: return (L10n.t("status.noData.title"), L10n.t("status.noData.body"))
            }
        }()
        return VStack(alignment: .leading, spacing: 4) {
            Text(title).font(.subheadline.weight(.semibold))
            Text(body).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Palette.cardBackground, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    private func errorBanner(_ error: UsageError) -> some View {
        let stale = store.snapshot != nil && !error.requiresSignIn
        return HStack(alignment: .top, spacing: 8) {
            Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(Palette.warning)
            VStack(alignment: .leading, spacing: 6) {
                Text(stale ? "\(error.message) \(L10n.t("error.staleData"))." : error.message)
                    .font(.caption)
                    .fixedSize(horizontal: false, vertical: true)
                if error.requiresSignIn {
                    Button(L10n.t("action.signIn"), action: onSignIn).controlSize(.small)
                }
            }
            Spacer(minLength: 0)
        }
        .padding(10)
        .background(Palette.warning.opacity(0.12), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    }
}

/// Fußzeile mit "Aktualisiert vor …".
public struct UpdatedLabel: View {
    @ObservedObject var store: UsageStore

    public init(store: UsageStore) { self.store = store }

    public var body: some View {
        TimelineView(.periodic(from: .now, by: 15)) { ctx in
            Text(store.isRefreshing ? L10n.t("updated.refreshing")
                 : store.snapshot.map { TimeFormat.updatedAgo($0.fetchedAt, now: ctx.date) } ?? L10n.t("updated.never"))
                .font(.caption2)
                .foregroundStyle(.secondary)
        }
    }
}

extension View {
    /// Zahlen weich überblenden (ab macOS 14 / iOS 17).
    @ViewBuilder func contentTransitionNumeric() -> some View {
        if #available(macOS 14.0, iOS 17.0, *) {
            self.contentTransition(.numericText())
        } else {
            self
        }
    }
}
