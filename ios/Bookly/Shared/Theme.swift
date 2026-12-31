import SwiftUI
import UIKit

/// Dieselben Farben wie im Web (app.css).
extension Color {
    static let star = Color(light: 0xA0742C, dark: 0xD9B676)
    static let success = Color(light: 0x3D6A50, dark: 0xA3C9B0)
    static let warning = Color(light: 0x7D5A26, dark: 0xDCC294)
    static let failure = Color(light: 0xA33A4A, dark: 0xE6A9B1)
    static let primarySoft = Color(light: 0xE3E8F0, dark: 0x2A3444)
    static let neutralSoft = Color(light: 0xECEEF1, dark: 0x20252B)

    private static let identities: [UInt32] = [0x4F5F7D, 0x75566C, 0x466A68, 0x7D6148, 0x565F6B]

    /// Dasselbe Buch und dieselbe Person bekommen immer dieselbe Farbe.
    static func identity(_ id: Int) -> Color {
        Color(hex: identities[abs(id) % identities.count])
    }

    init(light: UInt32, dark: UInt32) {
        let light = UIColor(hex: light)
        let dark = UIColor(hex: dark)
        self.init(uiColor: UIColor { @Sendable traits in traits.userInterfaceStyle == .dark ? dark : light })
    }

    init(hex: UInt32) {
        self.init(uiColor: UIColor(hex: hex))
    }
}

private extension UIColor {
    convenience init(hex: UInt32) {
        self.init(
            red: CGFloat(hex >> 16 & 0xFF) / 255, green: CGFloat(hex >> 8 & 0xFF) / 255,
            blue: CGFloat(hex & 0xFF) / 255, alpha: 1)
    }
}

extension SearchFieldPlacement {
    /// Ab iOS 27 bleibt das Suchfeld am iPhone sonst verborgen, bis man die Liste nach unten zieht. Das iPad zeigt eine Lupe.
    @MainActor static var visible: SearchFieldPlacement {
        UIDevice.current.userInterfaceIdiom == .phone ? .navigationBarDrawer(displayMode: .always) : .automatic
    }
}

/// Schlichter Text statt farbiger Schilder, damit eine Seite voller Bücher ruhig bleibt.
struct Badge: View {
    let text: String
    let color: Color

    init(_ status: ReadingStatus) {
        text = status.label
        color = status == .reading ? .accentColor : .secondary
    }

    init(lentTo name: String) {
        text = "bei \(name)"
        color = .warning
    }

    /// Bei Büchern anderer erfährt niemand, wer es gerade hat.
    static let lent = Badge(text: "verliehen", color: .warning)

    private init(text: String, color: Color) {
        self.text = text
        self.color = color
    }

    var body: some View {
        Text(text)
            .font(.caption)
            .lineLimit(1)
            .foregroundStyle(color)
    }
}

/// Symbol direkt neben dem Text. In Listen rückt das System den Text sonst weit ein.
struct InlineLabelStyle: LabelStyle {
    func makeBody(configuration: Configuration) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 6) {
            configuration.icon
            configuration.title
        }
    }
}

extension LabelStyle where Self == InlineLabelStyle {
    static var inline: InlineLabelStyle { InlineLabelStyle() }
}

struct ErrorText: View {
    let text: String

    init(_ text: String) {
        self.text = text
    }

    var body: some View {
        Label(text, systemImage: "exclamationmark.circle")
            .labelStyle(.inline)
            .font(.callout)
            .foregroundStyle(Color.failure)
    }
}
