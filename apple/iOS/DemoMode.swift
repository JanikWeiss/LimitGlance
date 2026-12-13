import LimitGlanceKit
import SwiftUI
import WidgetKit

/// Demo-Modus für Screenshots. Start mit den Argumenten:
///   -demo <normal|critical|usageBased|dashboardDisabled|signedOut|staleError>
///   -renderWidgets   (zeichnet zusätzlich alle Widget-Größen als PNG nach Documents/screenshots)
/// Im Demo-Modus wird nichts abgerufen und nichts gespeichert.
enum DemoMode {
    static var scenario: DemoScenario? {
        let args = ProcessInfo.processInfo.arguments
        guard let i = args.firstIndex(of: "-demo"), i + 1 < args.count else { return nil }
        return DemoScenario(rawValue: args[i + 1])
    }

    /// -demoSettings: öffnet direkt die Einstellungen (für einen Screenshot davon)
    static var shouldShowSettings: Bool {
        ProcessInfo.processInfo.arguments.contains("-demoSettings")
    }

    /// -demoColors: Beispiel mit eigenen Farben (blau/pink)
    static var useDemoColors: Bool {
        ProcessInfo.processInfo.arguments.contains("-demoColors")
    }

    static var shouldRenderWidgets: Bool {
        ProcessInfo.processInfo.arguments.contains("-renderWidgets")
    }

    @MainActor
    static func renderWidgets(_ scenario: DemoScenario) {
        let dir = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("screenshots", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let now = Date()
        let snap = scenario.snapshot(now: now)

        let home: [(WidgetFamily, CGSize, String)] = [
            (.systemSmall, CGSize(width: 170, height: 170), "small"),
            (.systemMedium, CGSize(width: 364, height: 170), "medium"),
        ]
        for scheme in [ColorScheme.light, .dark] {
            for (family, size, name) in home {
                let view = WidgetContentView(family: family, date: now, snapshot: snap, signedIn: scenario.signedIn,
                                             error: scenario.error) { RefreshGlyph(hasError: $0) }
                    .padding(16)
                    .frame(width: size.width, height: size.height)
                    .background(scheme == .dark ? Color(white: 0.11) : .white)
                    .clipShape(RoundedRectangle(cornerRadius: 22, style: .continuous))
                    .padding(24)
                    .background(wallpaper(scheme))
                    .environment(\.colorScheme, scheme)
                save(view, to: dir.appendingPathComponent("iphone-widget-\(name)-\(scenario.rawValue)-\(scheme == .dark ? "dark" : "light").png"))
            }
        }

        // Sperrbildschirm (einfarbig, wie iOS ihn darstellt)
        let lock: [(WidgetFamily, CGSize, String)] = [
            (.accessoryCircular, CGSize(width: 72, height: 72), "lock-circular"),
            (.accessoryRectangular, CGSize(width: 170, height: 72), "lock-rectangular"),
            (.accessoryInline, CGSize(width: 260, height: 24), "lock-inline"),
        ]
        for (family, size, name) in lock {
            let view = WidgetContentView(family: family, date: now, snapshot: snap, signedIn: scenario.signedIn,
                                         error: scenario.error) { RefreshGlyph(hasError: $0) }
                .foregroundStyle(.white)
                .tint(.white)
                .frame(width: size.width, height: size.height)
                .padding(24)
                .background(wallpaper(.dark))
                .environment(\.colorScheme, .dark)
            save(view, to: dir.appendingPathComponent("iphone-\(name)-\(scenario.rawValue).png"))
        }
    }

    private static func wallpaper(_ scheme: ColorScheme) -> LinearGradient {
        scheme == .dark
            ? LinearGradient(colors: [Color(red: 0.10, green: 0.12, blue: 0.25), Color(red: 0.22, green: 0.12, blue: 0.30)],
                             startPoint: .topLeading, endPoint: .bottomTrailing)
            : LinearGradient(colors: [Color(red: 0.62, green: 0.78, blue: 0.95), Color(red: 0.86, green: 0.76, blue: 0.93)],
                             startPoint: .topLeading, endPoint: .bottomTrailing)
    }

    @MainActor
    private static func save<V: View>(_ view: V, to url: URL) {
        let renderer = ImageRenderer(content: view)
        renderer.scale = 3
        guard let image = renderer.uiImage, let data = image.pngData() else { return }
        try? data.write(to: url)
    }
}
