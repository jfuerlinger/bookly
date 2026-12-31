import AppIntents
import SwiftUI
import WidgetKit

@main
struct BooklyWidgets: WidgetBundle {
    var body: some Widget {
        ScanWidget()
        ScanControl()
    }
}

/// Homescreen und Sperrbildschirm: ein Tipp öffnet den Scanner.
struct ScanWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "scan", provider: Provider()) { _ in
            Content()
        }
        .configurationDisplayName("Buch scannen")
        .description("Öffnet die App direkt mit der Kamera.")
        .supportedFamilies([.systemSmall, .accessoryCircular, .accessoryRectangular, .accessoryInline])
    }

    private struct Content: View {
        @Environment(\.widgetFamily) private var family

        var body: some View {
            ScanWidgetView(family: family)
                .containerBackground(ScanWidgetView.background, for: .widget)
                .widgetURL(ScanRequest.url)
        }
    }

    private nonisolated struct Entry: TimelineEntry {
        let date: Date
    }

    /// Der Inhalt ändert sich nie.
    private nonisolated struct Provider: TimelineProvider {
        func placeholder(in context: Context) -> Entry {
            Entry(date: .now)
        }

        func getSnapshot(in context: Context, completion: @escaping (Entry) -> Void) {
            completion(Entry(date: .now))
        }

        func getTimeline(in context: Context, completion: @escaping (Timeline<Entry>) -> Void) {
            completion(Timeline(entries: [Entry(date: .now)], policy: .never))
        }
    }
}

/// Kontrollzentrum, Sperrbildschirm-Tasten und Aktionstaste.
struct ScanControl: ControlWidget {
    var body: some ControlWidgetConfiguration {
        StaticControlConfiguration(kind: "scan-control") {
            ControlWidgetButton(action: OpenScannerIntent()) {
                Label("Buch scannen", systemImage: "barcode.viewfinder")
            }
        }
        .displayName("Buch scannen")
        .description("Öffnet die App direkt mit der Kamera.")
    }
}
