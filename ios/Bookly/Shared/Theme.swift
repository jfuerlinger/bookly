import SwiftUI
import UIKit

/// Dieselben Farben wie im Web (app.css).
extension Color {
    static let star = Color(light: 0xB26A00, dark: 0xFFC24D)
    static let success = Color(light: 0x17692F, dark: 0x7FD99A)
    static let successSoft = Color(light: 0xDCF3E3, dark: 0x173D24)
    static let tertiary = Color(light: 0x933880, dark: 0xFF9FE5)
    static let tertiarySoft = Color(light: 0xFFDCF4, dark: 0x55204A)
    static let warning = Color(light: 0x7A4B00, dark: 0xFFCC80)
    static let warningSoft = Color(light: 0xFFECC9, dark: 0x4A3207)
    static let failure = Color(light: 0xB41340, dark: 0xFF9DB0)
    static let primarySoft = Color(light: 0xE6E5FF, dark: 0x2B2968)
    static let neutralSoft = Color(light: 0xE9EDF0, dark: 0x2C3437)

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

@MainActor extension LinearGradient {
    private static let identities: [(UInt32, UInt32)] = [
        (0x4A40E0, 0x221A99), (0x933880, 0x511244), (0x1D6F6A, 0x0C3B3F), (0x9A5418, 0x552A07), (0x44556B, 0x1F2A3A),
    ]

    /// Dasselbe Buch und dieselbe Person bekommen immer dieselbe Farbe.
    static func identity(_ id: Int) -> LinearGradient {
        let colors = identities[abs(id) % identities.count]
        return LinearGradient(
            colors: [Color(hex: colors.0), Color(hex: colors.1)], startPoint: .topLeading, endPoint: .bottomTrailing)
    }
}

struct Badge: View {
    let text: String
    let foreground: Color
    let background: Color

    init(_ status: ReadingStatus) {
        text = status.label
        (foreground, background) = switch status {
        case .unread: (.secondary, .neutralSoft)
        case .reading: (.accentColor, .primarySoft)
        case .finished: (.success, .successSoft)
        case .wishlist: (.tertiary, .tertiarySoft)
        }
    }

    init(lentTo name: String) {
        text = "bei \(name)"
        (foreground, background) = (.warning, .warningSoft)
    }

    /// Bei Büchern anderer erfährt niemand, wer es gerade hat.
    static let lent = Badge(text: "verliehen", foreground: .warning, background: .warningSoft)

    private init(text: String, foreground: Color, background: Color) {
        self.text = text
        self.foreground = foreground
        self.background = background
    }

    var body: some View {
        Text(text)
            .font(.caption2.weight(.semibold))
            .lineLimit(1)
            .foregroundStyle(foreground)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(background, in: .capsule)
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
