import SwiftUI

/// Das Cover im Format 2:3. Ohne Bild erscheint der Titel als Buchdeckel.
struct CoverView: View {
    private let id: Int
    private let title: String
    private let path: String?

    init(book: Book) {
        (id, title, path) = (book.id, book.title, book.coverPath)
    }

    init(book: SharedBook) {
        (id, title, path) = (book.id, book.title, book.coverPath)
    }

    @Environment(CoverStore.self) private var covers
    @State private var image: UIImage?

    var body: some View {
        Color.clear
            .aspectRatio(2 / 3, contentMode: .fit)
            .overlay {
                if let image = image ?? path.flatMap(covers.cached) {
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
            .task(id: path) {
                guard let path else {
                    image = nil
                    return
                }
                image = await covers.image(path)
            }
    }

    private var placeholder: some View {
        LinearGradient.identity(id)
            .overlay {
                Text(title)
                    .font(.system(.footnote, design: .serif).weight(.semibold))
                    .foregroundStyle(.white)
                    .multilineTextAlignment(.center)
                    .minimumScaleFactor(0.5)
                    .padding(8)
            }
    }
}
