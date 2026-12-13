import SwiftUI
#if os(macOS)
import AppKit
#else
import UIKit
#endif

/// Abschnitt "Farben" für die Einstellungen auf Mac und iPhone.
/// Jede Farbe lässt sich frei wählen (Systemfarbwähler) oder per Tipp auf einen Vorschlag.
public struct ColorSettingsSection: View {
    @ObservedObject var store: UsageStore

    public init(store: UsageStore) { self.store = store }

    public var body: some View {
        Section {
            row(L10n.t("colors.session"), \.session, ColorSettings.defaultSession)
            row(L10n.t("colors.weekly"), \.weekly, ColorSettings.defaultWeekly)
            row(L10n.t("colors.warning"), \.warning, ColorSettings.defaultWarning)
            row(L10n.t("colors.critical"), \.critical, ColorSettings.defaultCritical)
            Button(L10n.t("colors.reset")) { store.settings.colors = nil }
                .disabled(store.settings.colors == nil || store.settings.colors?.isDefault == true)
        } header: {
            Text(L10n.t("settings.colors"))
        } footer: {
            Text(L10n.t("colors.footer")).font(.caption).foregroundStyle(.secondary)
        }
    }

    private func row(_ title: String, _ key: WritableKeyPath<ColorSettings, String>, _ fallback: String) -> some View {
        let binding = Binding<Color>(
            get: { Palette.color(hex: (store.settings.colors ?? ColorSettings())[keyPath: key], fallback: fallback) },
            set: { newValue in
                guard let hex = Self.hex(of: newValue) else { return }
                var c = store.settings.colors ?? ColorSettings()
                c[keyPath: key] = hex
                store.settings.colors = c
            })
        return VStack(alignment: .leading, spacing: 6) {
            ColorPicker(title, selection: binding, supportsOpacity: false)
            HStack(spacing: 6) {
                ForEach(ColorSettings.presets, id: \.self) { hex in
                    let selected = (store.settings.colors ?? ColorSettings())[keyPath: key].uppercased() == hex
                    Circle()
                        .fill(Palette.color(hex: hex, fallback: fallback))
                        .frame(width: 18, height: 18)
                        .overlay(Circle().strokeBorder(Color.primary.opacity(selected ? 0.9 : 0), lineWidth: 2).padding(-3))
                        .contentShape(Circle())
                        .onTapGesture {
                            var c = store.settings.colors ?? ColorSettings()
                            c[keyPath: key] = hex
                            store.settings.colors = c
                        }
                        .accessibilityLabel(Text(hex))
                        .accessibilityAddTraits(.isButton)
                }
            }
            .padding(.leading, 2)
        }
        .padding(.vertical, 2)
    }

    /// SwiftUI-Farbe → "#RRGGBB" (sRGB).
    static func hex(of color: Color) -> String? {
        #if os(macOS)
        guard let c = NSColor(color).usingColorSpace(.sRGB) else { return nil }
        return ColorSettings.hex(r: Double(c.redComponent), g: Double(c.greenComponent), b: Double(c.blueComponent))
        #else
        var r: CGFloat = 0, g: CGFloat = 0, b: CGFloat = 0, a: CGFloat = 0
        guard UIColor(color).getRed(&r, green: &g, blue: &b, alpha: &a) else { return nil }
        return ColorSettings.hex(r: Double(r), g: Double(g), b: Double(b))
        #endif
    }
}
