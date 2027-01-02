import SwiftUI

/// Das Bücherregal vom App-Symbol und von der Anmeldeseite im Web, gezeichnet in 1024 × 664 Punkten.
struct Bookshelf: View {
    private enum Band { case none, lines, frame, block }

    private struct Spine {
        let x: Double
        let width: Double
        let height: Double
        let color: Color
        var band = Band.none
        var ink = Color(hex: 0xF3EFE6)
        var lean = 0.0
    }

    private static let size = CGSize(width: 1024, height: 664)
    private static let shelfTop = 620.0
    private static let spines = [
        Spine(x: 86, width: 118, height: 500, color: Color(hex: 0xCDBFA5), band: .lines, ink: Color(hex: 0x2B3038)),
        Spine(x: 210, width: 126, height: 590, color: Color(light: 0x7A3F43, dark: 0x8F4A4F), band: .frame),
        Spine(x: 342, width: 118, height: 540, color: Color(hex: 0x7F8D80), band: .block),
        Spine(x: 594, width: 128, height: 570, color: Color(light: 0x4A5D80, dark: 0x6F88B5), lean: -13),
        Spine(x: 728, width: 130, height: 600, color: Color(light: 0x2F3A4C, dark: 0x46587A), band: .lines),
        Spine(x: 864, width: 100, height: 480, color: Color(hex: 0xA8803F), band: .block),
    ]

    var body: some View {
        Canvas { context, size in
            context.scaleBy(x: size.width / Self.size.width, y: size.height / Self.size.height)
            for spine in Self.spines {
                var place = context
                place.translateBy(x: spine.x, y: Self.shelfTop)
                place.rotate(by: .degrees(spine.lean))
                Self.draw(spine, in: place)
            }
            context.fill(
                Path(roundedRect: CGRect(x: 0, y: Self.shelfTop, width: Self.size.width, height: 44), cornerRadius: 8),
                with: .color(Color(light: 0xB9C1CB, dark: 0x4B5561)))
        }
        .aspectRatio(Self.size, contentMode: .fit)
        .accessibilityHidden(true)
    }

    /// Der Nullpunkt liegt links unten am Buchrücken.
    private static func draw(_ spine: Spine, in context: GraphicsContext) {
        let (width, height) = (spine.width, spine.height)
        context.fill(
            Path(roundedRect: CGRect(x: 0, y: -height, width: width, height: height), cornerRadius: 10),
            with: .color(spine.color))
        switch spine.band {
        case .none:
            break
        case .lines:
            for y in [52 - height, 74 - height, -82, -60] {
                context.fill(Path(CGRect(x: 0, y: y, width: width, height: 8)), with: .color(spine.ink.opacity(0.6)))
            }
        case .block:
            context.fill(Path(CGRect(x: 0, y: -122, width: width, height: 62)), with: .color(spine.ink.opacity(0.35)))
        case .frame:
            context.stroke(
                Path(roundedRect: CGRect(x: 22, y: 40 - height, width: width - 44, height: height - 80), cornerRadius: 8),
                with: .color(spine.ink.opacity(0.6)), lineWidth: 8)
        }
    }
}
