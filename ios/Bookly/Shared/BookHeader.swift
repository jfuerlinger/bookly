import SwiftUI
import UIKit

extension Font {
    /// Buchtitel und große Überschriften in der Serifenschrift des Systems, im Web ist es Literata. Alles andere bleibt in der Systemschrift.
    static func serif(_ style: TextStyle) -> Font {
        .system(style, design: .serif).weight(.semibold)
    }
}

/// Cover, Titel und Autoren am Anfang einer Buchseite.
struct BookHeader: View {
    private let cover: CoverView
    private let id: Int
    private let path: String?
    private let title: String
    private let subtitle: String?
    private let authors: String

    init(book: Book) {
        cover = CoverView(book: book)
        (id, path, title, subtitle, authors) = (book.id, book.coverPath, book.title, book.subtitle, book.authorText)
    }

    init(book: SharedBook) {
        cover = CoverView(book: book)
        (id, path, title, subtitle, authors) = (book.id, book.coverPath, book.title, book.subtitle, book.authorText)
    }

    @Environment(CoverStore.self) private var covers
    @Environment(\.colorScheme) private var colorScheme
    @State private var tint: Color?

    var body: some View {
        VStack(spacing: 20) {
            cover
                .frame(maxWidth: 168)
                .padding(.vertical, 24)
                .frame(maxWidth: .infinity)
                .background(stage, in: .rect(cornerRadius: 20))
            VStack(spacing: 6) {
                Text(title)
                    .font(.serif(.title2))
                    .accessibilityAddTraits(.isHeader)
                if let subtitle {
                    Text(subtitle)
                        .foregroundStyle(.secondary)
                }
                if !authors.isEmpty {
                    Text("von \(authors)")
                        .font(.subheadline)
                }
            }
            .multilineTextAlignment(.center)
        }
        .task(id: path) {
            guard let path else {
                tint = .identity(id)
                return
            }
            let color = await covers.image(path)?.averageColor ?? .identity(id)
            withAnimation(.easeOut(duration: 0.25)) { tint = color }
        }
    }

    /// Ein Hauch der Farbe des Covers, gleich stark wie im Web (app.css).
    private var stage: Color {
        tint?.opacity(colorScheme == .dark ? 0.3 : 0.24) ?? .neutralSoft
    }
}

extension UIImage {
    /// Kräftige Farben zählen mehr, sonst wird aus fast jedem Cover dasselbe Graubraun.
    var averageColor: Color? {
        let size = 24
        var pixels = [UInt8](repeating: 0, count: size * size * 4)
        guard let cgImage, let space = CGColorSpace(name: CGColorSpace.sRGB) else { return nil }
        let isDrawn = pixels.withUnsafeMutableBytes { buffer in
            guard let context = CGContext(
                data: buffer.baseAddress, width: size, height: size, bitsPerComponent: 8, bytesPerRow: size * 4,
                space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
            else { return false }
            context.draw(cgImage, in: CGRect(x: 0, y: 0, width: size, height: size))
            return true
        }
        guard isDrawn else { return nil }

        var sum = (red: 0.0, green: 0.0, blue: 0.0)
        var total = 0.0
        for start in stride(from: 0, to: pixels.count, by: 4) {
            let red = Double(pixels[start])
            let green = Double(pixels[start + 1])
            let blue = Double(pixels[start + 2])
            let weight = (max(red, green, blue) - min(red, green, blue) + 8) * Double(pixels[start + 3])
            sum.red += red * weight
            sum.green += green * weight
            sum.blue += blue * weight
            total += weight
        }
        guard total > 0 else { return nil }
        return Color(red: sum.red / total / 255, green: sum.green / total / 255, blue: sum.blue / total / 255)
    }
}
