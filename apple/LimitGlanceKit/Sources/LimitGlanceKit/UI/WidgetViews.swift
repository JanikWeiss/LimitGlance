#if os(iOS)
import SwiftUI
import WidgetKit

/// Inhalt des Widgets in allen Größen. Liegt im Paket, damit die App ihn auch für Screenshots zeichnen kann.
public struct WidgetContentView<Refresh: View>: View {
    let family: WidgetFamily
    let date: Date
    let snapshot: UsageSnapshot?
    let signedIn: Bool
    let error: UsageError?
    let refresh: (Bool) -> Refresh

    /// - Parameter refresh: Knopf zum Neuladen (im Widget ein AppIntent-Button). Bekommt "hat Fehler" übergeben.
    public init(family: WidgetFamily, date: Date, snapshot: UsageSnapshot?, signedIn: Bool, error: UsageError?,
                @ViewBuilder refresh: @escaping (Bool) -> Refresh) {
        self.family = family
        self.date = date
        self.snapshot = snapshot
        self.signedIn = signedIn
        self.error = error
        self.refresh = refresh
    }

    public var body: some View {
        if !signedIn {
            signedOut
        } else if let snap = snapshot, snap.status == .limits {
            switch family {
            case .systemMedium:
                MediumView(snapshot: snap, date: date, refresh: AnyView(refresh(error != nil)))
            case .accessoryCircular: CircularView(snapshot: snap, date: date)
            case .accessoryRectangular: RectangularView(snapshot: snap, date: date)
            case .accessoryInline: InlineView(snapshot: snap, date: date)
            default:
                SmallView(snapshot: snap, date: date, refresh: AnyView(refresh(error != nil)))
            }
        } else if let snap = snapshot {
            statusView(snap.status)
        } else {
            VStack(spacing: 6) {
                Image(systemName: "exclamationmark.triangle").foregroundStyle(Palette.warning)
                Text(error?.message ?? L10n.t("updated.never")).font(.caption2).multilineTextAlignment(.center)
            }
        }
    }

    private var signedOut: some View {
        VStack(spacing: 6) {
            Image(systemName: "gauge.with.dots.needle.33percent").font(.title2).foregroundStyle(Palette.session)
            if family != .accessoryInline && family != .accessoryCircular {
                Text(L10n.t("widget.signInFirst")).font(.caption).multilineTextAlignment(.center)
            }
        }
    }

    private func statusView(_ status: PlanStatus) -> some View {
        let title: String = {
            switch status {
            case .noWindowLimits: return L10n.t("status.noWindowLimits.title")
            case .dashboardDisabled: return L10n.t("status.dashboardDisabled.title")
            default: return L10n.t("status.noData.title")
            }
        }()
        return VStack(spacing: 4) {
            Image(systemName: "info.circle").foregroundStyle(.secondary)
            Text(title).font(.caption).multilineTextAlignment(.center)
        }
    }
}

// MARK: - Home-Bildschirm

private struct SmallView: View {
    let snapshot: UsageSnapshot
    let date: Date
    let refresh: AnyView

    var body: some View {
        let s = snapshot.session?.effectivePercent(at: date)
        let w = snapshot.weekly?.effectivePercent(at: date)
        VStack(spacing: 8) {
            ZStack {
                DoubleRing(outer: (s ?? 0) / 100, inner: (w ?? 0) / 100,
                           outerColor: Palette.color(for: s ?? 0, accent: Palette.session),
                           innerColor: Palette.color(for: w ?? 0, accent: Palette.weekly),
                           lineWidth: 10)
                VStack(spacing: -2) {
                    Text(TimeFormat.percent(s ?? w ?? 0))
                        .font(.system(size: 17, weight: .bold, design: .rounded))
                        .monospacedDigit()
                        .minimumScaleFactor(0.7)
                    Text(s != nil ? L10n.t("limit.session.short") : L10n.t("limit.weekly.short"))
                        .font(.system(size: 9, weight: .medium))
                        .foregroundStyle(.secondary)
                }
            }
            HStack(spacing: 4) {
                if let reset = (snapshot.session ?? snapshot.weekly)?.resetsAt, reset > date {
                    Image(systemName: "arrow.counterclockwise").font(.system(size: 9, weight: .semibold))
                    Text(reset, style: .relative)
                        .font(.system(size: 11, weight: .medium))
                        .monospacedDigit()
                        .lineLimit(1)
                        .minimumScaleFactor(0.7)
                } else {
                    Text(L10n.t("reset.notStarted")).font(.system(size: 9)).lineLimit(1).minimumScaleFactor(0.6)
                }
                Spacer(minLength: 0)
                refresh
            }
            .foregroundStyle(.secondary)
        }
    }
}

private struct MediumView: View {
    let snapshot: UsageSnapshot
    let date: Date
    let refresh: AnyView

    var body: some View {
        let s = snapshot.session?.effectivePercent(at: date)
        let w = snapshot.weekly?.effectivePercent(at: date)
        HStack(spacing: 16) {
            DoubleRing(outer: (s ?? 0) / 100, inner: (w ?? 0) / 100,
                       outerColor: Palette.color(for: s ?? 0, accent: Palette.session),
                       innerColor: Palette.color(for: w ?? 0, accent: Palette.weekly),
                       lineWidth: 11)
                .frame(width: 104, height: 104)
            VStack(alignment: .leading, spacing: 10) {
                if let l = snapshot.session { row(l) }
                if let l = snapshot.weekly { row(l) }
                HStack {
                    Text(snapshot.organizationName ?? "")
                        .font(.system(size: 10))
                        .foregroundStyle(.tertiary)
                        .lineLimit(1)
                    Spacer()
                    refresh
                }
            }
        }
    }

    private func row(_ limit: UsageLimit) -> some View {
        let pct = limit.effectivePercent(at: date)
        let color = Palette.color(for: pct, accent: Palette.accent(for: limit.kind))
        return VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .firstTextBaseline) {
                Text(Palette.shortTitle(for: limit)).font(.caption).foregroundStyle(.secondary)
                Spacer()
                Text(TimeFormat.percent(pct)).font(.system(size: 15, weight: .semibold, design: .rounded)).monospacedDigit()
            }
            MeterBar(value: pct / 100, pace: limit.elapsedFraction(at: date), color: color, height: 6)
            if let reset = limit.resetsAt, reset > date {
                (Text(Image(systemName: "arrow.counterclockwise")) + Text(" ") + Text(reset, style: .relative))
                    .font(.system(size: 10))
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
        }
    }
}

// MARK: - Sperrbildschirm

private struct CircularView: View {
    let snapshot: UsageSnapshot
    let date: Date

    var body: some View {
        let limit = snapshot.session ?? snapshot.weekly
        let pct = limit?.effectivePercent(at: date) ?? 0
        Gauge(value: pct, in: 0...100) {
            Text(limit.map { Palette.shortTitle(for: $0) } ?? "")
        } currentValueLabel: {
            Text("\(Int(pct.rounded()))")
        }
        .gaugeStyle(.accessoryCircularCapacity)
        .widgetAccentable()
    }
}

private struct RectangularView: View {
    let snapshot: UsageSnapshot
    let date: Date

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            ForEach([snapshot.session, snapshot.weekly].compactMap { $0 }) { limit in
                let pct = limit.effectivePercent(at: date)
                HStack(spacing: 6) {
                    Text(Palette.shortTitle(for: limit)).font(.system(size: 12, weight: .semibold)).frame(width: 46, alignment: .leading)
                    Gauge(value: pct, in: 0...100) { EmptyView() }
                        .gaugeStyle(.accessoryLinearCapacity)
                    Text("\(Int(pct.rounded()))%").font(.system(size: 12, weight: .semibold)).monospacedDigit()
                }
            }
            if let reset = snapshot.session?.resetsAt, reset > date {
                (Text(Image(systemName: "arrow.counterclockwise")) + Text(" ") + Text(reset, style: .relative))
                    .font(.system(size: 11))
                    .lineLimit(1)
            }
        }
        .widgetAccentable()
    }
}

private struct InlineView: View {
    let snapshot: UsageSnapshot
    let date: Date

    var body: some View {
        let parts = [snapshot.session, snapshot.weekly].compactMap { $0 }
            .map { "\(Palette.shortTitle(for: $0)) \(Int($0.effectivePercent(at: date).rounded()))%" }
        Text(parts.joined(separator: " · "))
    }
}


/// Standard-Symbol für den Neuladen-Knopf.
public struct RefreshGlyph: View {
    let hasError: Bool
    let size: CGFloat
    public init(hasError: Bool, size: CGFloat = 10) {
        self.hasError = hasError
        self.size = size
    }
    public var body: some View {
        Image(systemName: hasError ? "exclamationmark.arrow.circlepath" : "arrow.clockwise")
            .font(.system(size: size, weight: .semibold))
            .foregroundStyle(hasError ? Palette.warning : .secondary)
    }
}
#endif
