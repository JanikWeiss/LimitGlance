import AppIntents
import LimitGlanceKit
import SwiftUI
import WidgetKit

@main
struct LimitGlanceWidgetBundle: WidgetBundle {
    var body: some Widget {
        UsageWidget()
    }
}

struct UsageWidget: Widget {
    let kind = "LimitGlanceUsage"

    var body: some WidgetConfiguration {
        StaticConfiguration(kind: kind, provider: UsageProvider()) { entry in
            UsageWidgetView(entry: entry)
                .containerBackground(for: .widget) { Color(uiColor: .systemBackground) }
        }
        .configurationDisplayName("LimitGlance")
        .description(L10n.t("widget.description"))
        .supportedFamilies([.systemSmall, .systemMedium, .accessoryCircular, .accessoryRectangular, .accessoryInline])
    }
}

struct UsageEntry: TimelineEntry {
    let date: Date
    let snapshot: UsageSnapshot?
    let signedIn: Bool
    let error: UsageError?
}

/// Liefert die Einträge für das Widget. Bei jedem Aufruf wird (höchstens einmal pro Minute) frisch abgerufen.
/// Zu jedem Reset-Zeitpunkt gibt es einen eigenen Eintrag, damit der Balken pünktlich auf 0 springt.
struct UsageProvider: TimelineProvider {
    func placeholder(in context: Context) -> UsageEntry {
        UsageEntry(date: Date(), snapshot: .sample(), signedIn: true, error: nil)
    }

    func getSnapshot(in context: Context, completion: @escaping (UsageEntry) -> Void) {
        Palette.loadFromSettings()
        if context.isPreview {
            completion(placeholder(in: context))
            return
        }
        let cached = SharedStore.loadSnapshot()
        completion(UsageEntry(date: Date(), snapshot: cached ?? .sample(), signedIn: SharedStore.loadCredentials() != nil, error: nil))
    }

    func getTimeline(in context: Context, completion: @escaping (Timeline<UsageEntry>) -> Void) {
        Palette.loadFromSettings()
        Task {
            let result = await BackgroundFetcher.fetch(maxAge: 5 * 60)
            let now = Date()
            var entries = [UsageEntry(date: now, snapshot: result.snapshot, signedIn: result.signedIn, error: result.error)]
            if let snap = result.snapshot {
                let resets = Set(snap.allLimits.compactMap(\.resetsAt).filter { $0 > now && $0 < now.addingTimeInterval(6 * 3600) })
                for r in resets.sorted() {
                    entries.append(UsageEntry(date: r.addingTimeInterval(1), snapshot: snap, signedIn: result.signedIn, error: result.error))
                }
            }
            // Nach Fehlern etwas länger warten, sonst ca. alle 15 Minuten (iOS entscheidet letztlich selbst).
            // Ohne Netz nicht länger warten: Das lag nicht an claude.ai.
            let calm = result.error == nil || result.error == .offline
            let next = now.addingTimeInterval(calm ? 15 * 60 : 30 * 60)
            completion(Timeline(entries: entries, policy: .after(next)))
        }
    }
}

/// Knopf im Widget: sofort neu laden (iOS 17+).
struct RefreshUsageIntent: AppIntent {
    static var title: LocalizedStringResource = "Aktualisieren"
    static var description = IntentDescription("Lädt die Claude-Nutzung neu.")

    func perform() async throws -> some IntentResult {
        _ = await BackgroundFetcher.fetch(maxAge: 10)
        return .result()
    }
}
