import SwiftUI

/// Das Cover im Format 2:3. Ohne Bild erscheint der Titel als Buchdeckel.
struct CoverView: View {
    let book: Book
    /// In der Bibliothek steht jedes Cover in einem gleich großen Rahmen, egal welches Format es hat.
    var isFramed = false

    @Environment(CoverStore.self) private var covers
    @State private var image: UIImage?

    private static let colors: [UInt32] = [0x4F5F7D, 0x75566C, 0x466A68, 0x7D6148, 0x565F6B]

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
            if let image = image ?? book.coverPath.flatMap(covers.cached) {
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
        .task(id: book.coverPath) {
            guard let path = book.coverPath else {
                image = nil
                return
            }
            image = await covers.image(path)
        }
    }

    private var placeholder: some View {
        Color(hex: Self.colors[abs(book.id) % Self.colors.count])
            .clipShape(.rect(cornerRadius: 4))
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
