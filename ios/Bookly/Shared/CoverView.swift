import SwiftUI

/// Das Cover im Format 2:3. Ohne Bild erscheint der Titel als Buchdeckel.
struct CoverView: View {
    let book: Book

    @Environment(CoverStore.self) private var covers
    @State private var image: UIImage?

    private static let gradients: [(UInt32, UInt32)] = [
        (0x4A40E0, 0x221A99), (0x933880, 0x511244), (0x1D6F6A, 0x0C3B3F), (0x9A5418, 0x552A07), (0x44556B, 0x1F2A3A),
    ]

    var body: some View {
        Color.clear
            .aspectRatio(2 / 3, contentMode: .fit)
            .overlay {
                if let image = image ?? book.coverPath.flatMap(covers.cached) {
                    // Ganz zeigen. Den Rand füllt eine unscharfe Kopie, wenn das Cover nicht im Format 2:3 ist.
                    Image(uiImage: image)
                        .resizable()
                        .scaledToFit()
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                        .background {
                            Image(uiImage: image)
                                .resizable()
                                .scaledToFill()
                                .blur(radius: 16, opaque: true)
                                .brightness(-0.1)
                        }
                } else {
                    placeholder
                }
            }
            .clipShape(.rect(cornerRadius: 8))
            .shadow(color: .black.opacity(0.15), radius: 6, y: 3)
            .accessibilityHidden(true)
            .task(id: book.coverPath) {
                guard let path = book.coverPath else {
                    image = nil
                    return
                }
                image = await covers.image(path)
            }
    }

    private var placeholder: some View {
        let colors = Self.gradients[abs(book.id) % Self.gradients.count]
        return LinearGradient(
            colors: [Color(hex: colors.0), Color(hex: colors.1)], startPoint: .topLeading, endPoint: .bottomTrailing)
            .overlay {
                Text(book.title)
                    .font(.system(.footnote, design: .serif).weight(.semibold))
                    .foregroundStyle(.white)
                    .multilineTextAlignment(.center)
                    .minimumScaleFactor(0.5)
                    .padding(8)
            }
    }
}
