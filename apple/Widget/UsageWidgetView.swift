import AppIntents
import LimitGlanceKit
import SwiftUI
import WidgetKit

struct UsageWidgetView: View {
    @Environment(\.widgetFamily) private var family
    let entry: UsageEntry

    var body: some View {
        WidgetContentView(family: family, date: entry.date, snapshot: entry.snapshot,
                          signedIn: entry.signedIn, error: entry.error) { hasError in
            Button(intent: RefreshUsageIntent()) {
                RefreshGlyph(hasError: hasError, size: family == .systemMedium ? 11 : 10)
            }
            .buttonStyle(.plain)
        }
    }
}
