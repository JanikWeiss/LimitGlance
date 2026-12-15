import AppKit
import LimitGlanceKit
import SwiftUI

/// Erzeugt Vorschaubilder mit Beispieldaten und beendet die App danach.
/// Start: `LimitGlance.app/Contents/MacOS/LimitGlance --render-screenshots <Ordner>`
/// Es wird nichts abgerufen und nichts gespeichert (Demo-Modus).
@MainActor
enum MacScreenshots {
    static var outputDirectory: URL? {
        let args = ProcessInfo.processInfo.arguments
        guard let i = args.firstIndex(of: "--render-screenshots"), i + 1 < args.count else { return nil }
        return URL(fileURLWithPath: args[i + 1], isDirectory: true)
    }

    static func run(into dir: URL) async {
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let store = UsageStore.shared
        performanceTest(store: store)

        for scheme in Scheme.allCases {
            // 1. Das Fenster unter dem Menüleisten-Symbol, alle Zustände
            for scenario in DemoScenario.allCases {
                store.enterDemo(scenario)
                let popover = await render(
                    PopoverView(store: store).background(Color(nsColor: .windowBackgroundColor)),
                    appearance: scheme.appearance)
                write(popover, dir.appendingPathComponent("mac-popover-\(scenario.rawValue)-\(scheme.rawValue).png"))

                // 2. Ganze Szene (Hintergrund, Menüleiste, Fenster) für die wichtigsten Zustände
                if scenario == .normal || scenario == .critical {
                    let scene = composeScene(popover: popover, scenario: scenario, scheme: scheme)
                    write(scene, dir.appendingPathComponent("mac-scene-\(scenario.rawValue)-\(scheme.rawValue).png"))
                }
            }

            // 3. Einstellungen
            store.enterDemo(.normal)
            let settings = await render(
                MacSettingsView(store: store).background(Color(nsColor: .windowBackgroundColor)),
                appearance: scheme.appearance)
            write(settings, dir.appendingPathComponent("mac-settings-\(scheme.rawValue).png"))

            // 3b. Beispiel mit eigenen Farben (blau/pink)
            Palette.colors = ColorSettings(session: "#3B82F6", weekly: "#EC4899",
                                           warning: ColorSettings.defaultWarning, critical: ColorSettings.defaultCritical)
            let custom = await render(
                PopoverView(store: store).background(Color(nsColor: .windowBackgroundColor)),
                appearance: scheme.appearance)
            write(composeScene(popover: custom, scenario: .normal, scheme: scheme),
                  dir.appendingPathComponent("mac-scene-customColors-\(scheme.rawValue).png"))
            Palette.colors = ColorSettings()

            // 4. Alle drei Symbol-Stile in der Menüleiste
            write(menuBarStyles(scheme: scheme), dir.appendingPathComponent("mac-menubar-styles-\(scheme.rawValue).png"))
        }
    }

    /// Misst wie unter Windows, wie schnell das Fenster unter dem Symbol aufgebaut ist und wie lange das Zeichnen
    /// des Menüleisten-Symbols dauert. Ergebnis steht im Protokoll des Screenshots-Workflows ("Leistung: ...").
    static func performanceTest(store: UsageStore) {
        store.enterDemo(.critical) // der Zustand mit den meisten Karten
        var times: [Double] = []
        for _ in 0..<6 {
            let start = Date()
            let host = NSHostingView(rootView: PopoverView(store: store))
            let size = host.fittingSize
            host.frame = NSRect(origin: .zero, size: size)
            host.layoutSubtreeIfNeeded()
            host.displayIfNeeded()
            times.append(Date().timeIntervalSince(start) * 1000)
        }
        let warm = times.dropFirst()
        let iconStart = Date()
        for style in AppSettings.MenuBarStyle.allCases {
            for _ in 0..<25 {
                _ = MenuBarIcon.make(snapshot: store.snapshot, style: style, signedIn: true, hasError: false)
            }
        }
        let perIcon = Date().timeIntervalSince(iconStart) * 1000 / Double(25 * AppSettings.MenuBarStyle.allCases.count)
        print(String(format: "Leistung: Fenster erstes Aufbauen %.0f ms, danach im Schnitt %.0f ms (max %.0f ms)",
                     times[0], warm.reduce(0, +) / Double(warm.count), warm.max() ?? 0))
        print(String(format: "Leistung: Menüleisten-Symbol zeichnen %.1f ms je Symbol", perIcon))
        fflush(stdout)
    }

    enum Scheme: String, CaseIterable {
        case light, dark
        var appearance: NSAppearance { NSAppearance(named: self == .dark ? .darkAqua : .aqua)! }
    }

    // MARK: - SwiftUI-Ansicht in ein Bild zeichnen (2x, wie auf einem Retina-Bildschirm)

    private static func render<V: View>(_ view: V, appearance: NSAppearance) async -> NSImage {
        let host = NSHostingView(rootView: view)
        host.appearance = appearance
        let window = NSWindow(contentRect: NSRect(x: -20000, y: -20000, width: 400, height: 400),
                              styleMask: [.borderless], backing: .buffered, defer: false)
        window.appearance = appearance
        window.isReleasedWhenClosed = false
        window.contentView = host
        let size = host.fittingSize
        window.setContentSize(size)
        host.frame = NSRect(origin: .zero, size: size)
        window.orderFrontRegardless()
        // SwiftUI braucht ein paar Durchläufe für Layout und .task/.onAppear
        for _ in 0..<5 {
            host.layoutSubtreeIfNeeded()
            try? await Task.sleep(nanoseconds: 150_000_000)
        }
        let finalSize = host.fittingSize
        if finalSize != size {
            window.setContentSize(finalSize)
            host.frame = NSRect(origin: .zero, size: finalSize)
            host.layoutSubtreeIfNeeded()
            try? await Task.sleep(nanoseconds: 150_000_000)
        }
        let bounds = host.bounds
        let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(bounds.width * 2), pixelsHigh: Int(bounds.height * 2),
                                   bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                   colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        rep.size = bounds.size
        host.cacheDisplay(in: bounds, to: rep)
        window.orderOut(nil)
        window.close()
        let image = NSImage(size: bounds.size)
        image.addRepresentation(rep)
        return image
    }

    // MARK: - Szene mit Hintergrundbild und Menüleiste

    private static func composeScene(popover: NSImage, scenario: DemoScenario, scheme: Scheme) -> NSImage {
        let canvas = NSSize(width: 760, height: max(560, popover.size.height + 90))
        let menuBarHeight: CGFloat = 26
        return drawImage(size: canvas, appearance: scheme.appearance) { rect in
            // Hintergrund
            let colors: [NSColor] = scheme == .dark
                ? [NSColor(srgbRed: 0.10, green: 0.12, blue: 0.24, alpha: 1), NSColor(srgbRed: 0.28, green: 0.14, blue: 0.32, alpha: 1)]
                : [NSColor(srgbRed: 0.55, green: 0.75, blue: 0.98, alpha: 1), NSColor(srgbRed: 0.98, green: 0.78, blue: 0.70, alpha: 1)]
            NSGradient(colors: colors)?.draw(in: rect, angle: -60)

            // Menüleiste
            let bar = NSRect(x: 0, y: rect.height - menuBarHeight, width: rect.width, height: menuBarHeight)
            (scheme == .dark ? NSColor(white: 0.08, alpha: 0.55) : NSColor(white: 1, alpha: 0.55)).setFill()
            bar.fill()

            var x = rect.width - 12
            let textAttrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 13, weight: .medium), .foregroundColor: NSColor.labelColor,
            ]
            let clock = "Fr. 12. Dez.  9:41" as NSString
            let clockSize = clock.size(withAttributes: textAttrs)
            x -= clockSize.width
            clock.draw(at: NSPoint(x: x, y: bar.midY - clockSize.height / 2), withAttributes: textAttrs)
            for symbol in ["switch.2", "magnifyingglass", "wifi", "battery.75percent"] {
                guard let img = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)?
                    .withSymbolConfiguration(.init(pointSize: 14, weight: .regular)) else { continue }
                x -= img.size.width + 16
                tinted(img, .labelColor).draw(in: NSRect(x: x, y: bar.midY - img.size.height / 2, width: img.size.width, height: img.size.height))
            }

            // Unser Symbol, hervorgehoben wie bei geöffnetem Menü
            let snap = scenario.snapshot(now: Date())
            // Standard-Stil der App (zwei Zahlen), damit das Bild zeigt, was man nach der Installation sieht.
            let icon = MenuBarIcon.make(snapshot: snap, style: AppSettings().menuBarStyle, signedIn: true, hasError: false)
            x -= icon.size.width + 22
            let highlight = NSRect(x: x - 6, y: bar.minY + 3, width: icon.size.width + 12, height: menuBarHeight - 6)
            NSColor.labelColor.withAlphaComponent(0.15).setFill()
            NSBezierPath(roundedRect: highlight, xRadius: 5, yRadius: 5).fill()
            icon.draw(in: NSRect(x: x, y: bar.midY - icon.size.height / 2, width: icon.size.width, height: icon.size.height))

            // Fenster unter dem Symbol, mit Schatten und runden Ecken
            let popX = min(max(12, highlight.midX - popover.size.width / 2), rect.width - popover.size.width - 12)
            let popRect = NSRect(x: popX, y: bar.minY - 6 - popover.size.height,
                                 width: popover.size.width, height: popover.size.height)
            let path = NSBezierPath(roundedRect: popRect, xRadius: 12, yRadius: 12)
            NSGraphicsContext.saveGraphicsState()
            let shadow = NSShadow()
            shadow.shadowColor = NSColor.black.withAlphaComponent(0.35)
            shadow.shadowBlurRadius = 24
            shadow.shadowOffset = NSSize(width: 0, height: -8)
            shadow.set()
            NSColor.windowBackgroundColor.setFill()
            path.fill()
            NSGraphicsContext.restoreGraphicsState()
            NSGraphicsContext.saveGraphicsState()
            path.addClip()
            popover.draw(in: popRect)
            NSGraphicsContext.restoreGraphicsState()
            NSColor.separatorColor.setStroke()
            path.lineWidth = 0.5
            path.stroke()
        }
    }

    private static func menuBarStyles(scheme: Scheme) -> NSImage {
        let rows: [(AppSettings.MenuBarStyle, DemoScenario)] = [
            (.twoNumbers, .normal), (.barsAndPercent, .normal), (.bars, .normal), (.percent, .normal),
            (.twoNumbers, .critical), (.barsAndPercent, .critical), (.bars, .critical), (.percent, .critical),
        ]
        let rowHeight: CGFloat = 30
        let size = NSSize(width: 360, height: rowHeight * CGFloat(rows.count) + 16)
        return drawImage(size: size, appearance: scheme.appearance) { rect in
            (scheme == .dark ? NSColor(white: 0.16, alpha: 1) : NSColor(white: 0.94, alpha: 1)).setFill()
            rect.fill()
            let labelAttrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 12), .foregroundColor: NSColor.secondaryLabelColor,
            ]
            for (i, row) in rows.enumerated() {
                let y = rect.height - 8 - rowHeight * CGFloat(i + 1)
                let name: String
                switch row.0 {
                case .twoNumbers: name = L10n.t("menubar.style.twoNumbers")
                case .barsAndPercent: name = L10n.t("menubar.style.barsAndPercent")
                case .bars: name = L10n.t("menubar.style.bars")
                case .percent: name = L10n.t("menubar.style.percent")
                }
                let label = "\(name) (\(row.1 == .normal ? "normal" : "kritisch"))" as NSString
                let ls = label.size(withAttributes: labelAttrs)
                label.draw(at: NSPoint(x: 12, y: y + (rowHeight - ls.height) / 2), withAttributes: labelAttrs)
                let icon = MenuBarIcon.make(snapshot: row.1.snapshot(now: Date()), style: row.0, signedIn: true, hasError: false)
                icon.draw(in: NSRect(x: rect.width - 16 - icon.size.width, y: y + (rowHeight - icon.size.height) / 2,
                                     width: icon.size.width, height: icon.size.height))
            }
        }
    }

    // MARK: - Hilfen

    private static func drawImage(size: NSSize, appearance: NSAppearance, _ draw: @escaping (NSRect) -> Void) -> NSImage {
        let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(size.width * 2), pixelsHigh: Int(size.height * 2),
                                   bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                   colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        rep.size = size
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        appearance.performAsCurrentDrawingAppearance {
            draw(NSRect(origin: .zero, size: size))
        }
        NSGraphicsContext.restoreGraphicsState()
        let image = NSImage(size: size)
        image.addRepresentation(rep)
        return image
    }

    private static func tinted(_ image: NSImage, _ color: NSColor) -> NSImage {
        let out = NSImage(size: image.size, flipped: false) { rect in
            image.draw(in: rect)
            color.set()
            rect.fill(using: .sourceAtop)
            return true
        }
        return out
    }

    private static func write(_ image: NSImage, _ url: URL) {
        guard let rep = image.representations.compactMap({ $0 as? NSBitmapImageRep }).first
            ?? image.tiffRepresentation.flatMap(NSBitmapImageRep.init(data:)),
              let data = rep.representation(using: .png, properties: [:]) else {
            print("Konnte \(url.lastPathComponent) nicht schreiben")
            return
        }
        try? data.write(to: url)
        print("geschrieben: \(url.path)")
    }
}
