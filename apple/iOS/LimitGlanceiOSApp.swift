import BackgroundTasks
import LimitGlanceKit
import SwiftUI
import WidgetKit

@main
struct LimitGlanceiOSApp: App {
    @StateObject private var store = UsageStore.shared
    @Environment(\.scenePhase) private var scenePhase

    init() {
        BackgroundRefresh.register()
        if let scenario = DemoMode.scenario {
            UsageStore.shared.enterDemo(scenario)
            if DemoMode.useDemoColors {
                Palette.colors = ColorSettings(session: "#3B82F6", weekly: "#EC4899",
                                               warning: ColorSettings.defaultWarning, critical: ColorSettings.defaultCritical)
            }
        }
    }

    var body: some Scene {
        WindowGroup {
            RootView(store: store)
                .task {
                    if let scenario = DemoMode.scenario, DemoMode.shouldRenderWidgets {
                        DemoMode.renderWidgets(scenario)
                    }
                }
        }
        .onChange(of: scenePhase) { _, phase in
            switch phase {
            case .active:
                guard !store.isDemo else { return }
                store.reloadFromDisk()
                store.start()
            case .background:
                store.stop()
                BackgroundRefresh.schedule()
                WidgetCenter.shared.reloadAllTimelines()
            default:
                break
            }
        }
    }
}

/// Lässt iOS die App gelegentlich im Hintergrund aufwecken, um den Stand für das Widget zu erneuern.
/// iOS entscheidet selbst, wann (meist alle 15–60 Minuten, abhängig von der Nutzung).
enum BackgroundRefresh {
    static var identifier: String { (Bundle.main.bundleIdentifier ?? "LimitGlance") + ".refresh" }

    static func register() {
        BGTaskScheduler.shared.register(forTaskWithIdentifier: identifier, using: nil) { task in
            schedule()
            let work = Task {
                _ = await BackgroundFetcher.fetch(maxAge: 0)
                WidgetCenter.shared.reloadAllTimelines()
                task.setTaskCompleted(success: true)
            }
            task.expirationHandler = { work.cancel() }
        }
    }

    static func schedule() {
        let request = BGAppRefreshTaskRequest(identifier: identifier)
        request.earliestBeginDate = Date(timeIntervalSinceNow: 15 * 60)
        try? BGTaskScheduler.shared.submit(request)
    }
}
