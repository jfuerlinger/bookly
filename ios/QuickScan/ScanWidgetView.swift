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
                    Text(AppInfo.name)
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
                Text(AppInfo.name)
                    .font(.caption)
                    .opacity(0.8)
            }
            .foregroundStyle(.white)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        }
    }

    static let background = Color(red: 0x4A / 255, green: 0x5D / 255, blue: 0x80 / 255)
}
