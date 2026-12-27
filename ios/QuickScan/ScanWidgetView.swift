import SwiftUI
import WidgetKit

/// Inhalt des Widgets in allen Größen. Liegt im gemeinsamen Ordner, damit Tests ihn zeichnen können.
struct ScanWidgetView: View {
    let family: WidgetFamily

    var body: some View {
        switch family {
        case .accessoryCircular:
            ZStack {
                AccessoryWidgetBackground()
                Image(systemName: "barcode.viewfinder")
                    .font(.title)
            }
            .accessibilityElement(children: .ignore)
            .accessibilityLabel("Buch scannen")
        case .accessoryRectangular:
            HStack {
                Image(systemName: "barcode.viewfinder")
                    .font(.title2)
                    .accessibilityHidden(true)
                VStack(alignment: .leading) {
                    Text("Bookly")
                        .font(.headline)
                    Text("Buch scannen")
                }
                Spacer(minLength: 0)
            }
        case .accessoryInline:
            Label("Buch scannen", systemImage: "barcode.viewfinder")
        default:
            VStack(alignment: .leading) {
                Image(systemName: "barcode.viewfinder")
                    .font(.system(size: 52, weight: .medium))
                    .accessibilityHidden(true)
                Spacer()
                Text("Buch scannen")
                    .font(.headline)
                Text("Bookly")
                    .font(.caption)
                    .opacity(0.8)
            }
            .foregroundStyle(.white)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        }
    }

    static let background = LinearGradient(
        colors: [
            Color(red: 0x4A / 255, green: 0x40 / 255, blue: 0xE0 / 255),
            Color(red: 0x22 / 255, green: 0x1A / 255, blue: 0x99 / 255),
        ],
        startPoint: .topLeading, endPoint: .bottomTrailing)
}
