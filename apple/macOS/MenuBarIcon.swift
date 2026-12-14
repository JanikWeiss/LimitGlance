import AppKit
import LimitGlanceKit

/// Zeichnet das Menüleisten-Symbol: zwei kleine Balken (oben 5 Stunden, unten Woche) und/oder die Prozentzahl.
/// Die Zeichnung passiert erst beim Anzeigen, daher passen sich Textfarben automatisch an helle/dunkle Menüleisten an.
enum MenuBarIcon {
    private static let height: CGFloat = 18
    private static let barWidth: CGFloat = 20

    static func make(snapshot: UsageSnapshot?, style: AppSettings.MenuBarStyle, signedIn: Bool, hasError: Bool) -> NSImage {
        let now = Date()
        guard signedIn, let snap = snapshot, snap.status == .limits else {
            let img = NSImage(systemSymbolName: "gauge.with.dots.needle.33percent", accessibilityDescription: "LimitGlance")
                ?? NSImage(size: NSSize(width: 18, height: 18))
            img.isTemplate = true
            return img
        }

        let session = snap.session?.effectivePercent(at: now)
        let weekly = snap.weekly?.effectivePercent(at: now)
        let main = session ?? weekly ?? 0
        if style == .twoNumbers { return twoNumbers(session: session, weekly: weekly, hasError: hasError) }

        let text: String
        switch style {
        case .bars, .twoNumbers: text = ""
        case .barsAndPercent: text = TimeFormat.percent(main).replacingOccurrences(of: " ", with: "")
        case .percent:
            text = [session, weekly].compactMap { $0 }.map { "\(Int($0.rounded()))%" }.joined(separator: " · ")
        }
        let font = NSFont.monospacedDigitSystemFont(ofSize: 12, weight: .medium)
        let textWidth = text.isEmpty ? 0 : ceil((text as NSString).size(withAttributes: [.font: font]).width)
        let showBars = style != .percent
        let width = (showBars ? barWidth : 0) + (showBars && !text.isEmpty ? 5 : 0) + textWidth + (hasError ? 6 : 0)

        let image = NSImage(size: NSSize(width: max(width, 4), height: height), flipped: false) { rect in
            var x: CGFloat = 0
            if showBars {
                drawBar(y: 10, value: (session ?? 0) / 100, color: color(session ?? 0, Palette.nsSession))
                drawBar(y: 3, value: (weekly ?? 0) / 100, color: color(weekly ?? 0, Palette.nsWeekly))
                x += barWidth + (text.isEmpty ? 0 : 5)
            }
            if !text.isEmpty {
                let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: NSColor.labelColor]
                let size = (text as NSString).size(withAttributes: attrs)
                (text as NSString).draw(at: NSPoint(x: x, y: (rect.height - size.height) / 2), withAttributes: attrs)
                x += textWidth
            }
            if hasError {
                NSColor.systemOrange.setFill()
                NSBezierPath(ovalIn: NSRect(x: rect.width - 4.5, y: rect.height - 6, width: 4.5, height: 4.5)).fill()
            }
            return true
        }
        image.isTemplate = false
        return image
    }

    /// Links 5 Stunden, rechts Woche: je eine Prozentzahl mit einem dünnen Balken in der Farbe des Limits darunter.
    /// Gleiches Bild wie der Stil "Zwei Prozentzahlen" unter Windows.
    private static func twoNumbers(session: Double?, weekly: Double?, hasError: Bool) -> NSImage {
        let font = NSFont.monospacedDigitSystemFont(ofSize: 11, weight: .semibold)
        let items: [(Double?, NSColor)] = [(session, Palette.nsSession), (weekly, Palette.nsWeekly)]
        let texts = items.map { $0.0.map { "\(Int($0.rounded()))%" } ?? "–" }
        let widths = texts.map { max(ceil(($0 as NSString).size(withAttributes: [.font: font]).width), 22) }
        let gap: CGFloat = 6
        let width = widths.reduce(0, +) + gap + (hasError ? 6 : 0)

        let image = NSImage(size: NSSize(width: width, height: height), flipped: false) { rect in
            var x: CGFloat = 0
            for (i, item) in items.enumerated() {
                let w = widths[i]
                let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: NSColor.labelColor]
                let size = (texts[i] as NSString).size(withAttributes: attrs)
                (texts[i] as NSString).draw(at: NSPoint(x: x + (w - size.width) / 2, y: 4), withAttributes: attrs)
                // Balken darunter: Spur + Füllung in der Farbe des Limits (gelb/rot bei Warnung/kritisch)
                let track = NSRect(x: x, y: 0.5, width: w, height: 2.5)
                NSColor.labelColor.withAlphaComponent(0.25).setFill()
                NSBezierPath(roundedRect: track, xRadius: 1.25, yRadius: 1.25).fill()
                let v = min(max((item.0 ?? 0) / 100, 0), 1)
                if v > 0 {
                    color(item.0 ?? 0, item.1).setFill()
                    NSBezierPath(roundedRect: NSRect(x: x, y: 0.5, width: max(2.5, w * v), height: 2.5), xRadius: 1.25, yRadius: 1.25).fill()
                }
                x += w + gap
            }
            if hasError {
                NSColor.systemOrange.setFill()
                NSBezierPath(ovalIn: NSRect(x: rect.width - 4.5, y: rect.height - 6, width: 4.5, height: 4.5)).fill()
            }
            return true
        }
        image.isTemplate = false
        return image
    }

    private static func drawBar(y: CGFloat, value: Double, color: NSColor) {
        let track = NSRect(x: 0, y: y, width: barWidth, height: 5)
        NSColor.labelColor.withAlphaComponent(0.25).setFill()
        NSBezierPath(roundedRect: track, xRadius: 2.5, yRadius: 2.5).fill()
        let v = min(max(value, 0), 1)
        guard v > 0 else { return }
        let fill = NSRect(x: 0, y: y, width: max(5, barWidth * v), height: 5)
        color.setFill()
        NSBezierPath(roundedRect: fill, xRadius: 2.5, yRadius: 2.5).fill()
    }

    private static func color(_ percent: Double, _ normal: NSColor) -> NSColor {
        switch Severity(percent: percent) {
        case .critical: return Palette.nsCritical
        case .warning: return Palette.nsWarning
        case .normal: return normal
        }
    }
}

extension Palette {
    static func ns(_ hex: String, _ fallback: String) -> NSColor {
        let c = ColorSettings.rgb(hex) ?? ColorSettings.rgb(fallback)!
        return NSColor(srgbRed: c.r, green: c.g, blue: c.b, alpha: 1)
    }
    static var nsSession: NSColor { ns(colors.session, ColorSettings.defaultSession) }
    static var nsWeekly: NSColor { ns(colors.weekly, ColorSettings.defaultWeekly) }
    static var nsWarning: NSColor { ns(colors.warning, ColorSettings.defaultWarning) }
    static var nsCritical: NSColor { ns(colors.critical, ColorSettings.defaultCritical) }
}
