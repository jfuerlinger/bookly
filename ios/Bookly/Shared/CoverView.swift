import SwiftUI

/// Das Cover im Format 2:3. Ohne Bild erscheint der Titel als Buchdeckel.
struct CoverView: View {
    private let id: Int
    private let title: String
    private let path: String?
    /// In der Bibliothek steht jedes Cover in einem gleich großen Rahmen, egal welches Format es hat.
    private let isFramed: Bool

    init(book: Book, isFramed: Bool = false) {
        (id, title, path, self.isFramed) = (book.id, book.title, book.coverPath, isFramed)
    }

    init(book: SharedBook, isFramed: Bool = false) {
        (id, title, path, self.isFramed) = (book.id, book.title, book.coverPath, isFramed)
    }

    @Environment(CoverStore.self) private var covers
    @State private var image: UIImage?

    var body: some View {
        if isFramed {
            Color.neutralSoft
                .aspectRatio(3 / 4, contentMode: .fit)
                .overlay { picture.padding(8) }
                .clipShape(.rect(cornerRadius: 12))
        } else {
            Color.clear
                .aspectRatio(2 / 3, contentMode: .fit)
                .overlay { picture }
        }
    }

    private var picture: some View {
        ZStack {
            if let image = image ?? path.flatMap(covers.cached) {
                // Immer ganz, nie abgeschnitten.
                Image(uiImage: image)
                    .resizable()
                    .scaledToFit()
                    .clipShape(.rect(cornerRadius: 4))
            } else {
                placeholder
                    .aspectRatio(2 / 3, contentMode: .fit)
            }
        }
        .shadow(color: .black.opacity(0.15), radius: 2, y: 1)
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
        Color.identity(id)
            .clipShape(.rect(cornerRadius: 4))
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
