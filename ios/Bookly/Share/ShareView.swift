import SwiftUI

/// Was nach einem Tipp auf die App im Teilen-Menü erscheint.
struct ShareView: View {
    let model: ShareModel
    let close: () -> Void

    var body: some View {
        NavigationStack {
            ScrollView {
                content
                    .frame(maxWidth: .infinity)
                    .padding(24)
            }
            .navigationTitle(AppInfo.name)
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button(isSearching ? "Abbrechen" : "Fertig", action: close)
                }
            }
        }
        // Die Erweiterung hat keinen eigenen Farbkatalog, daher die Werte aus AccentColor
        .tint(Color(light: 0x46587A, dark: 0xB0BFD8))
        .environment(model.covers)
        .environment(\.locale, .bookly)
        .sensoryFeedback(trigger: model.state) { _, state in
            switch state {
            case .searching: nil
            case .added: .success
            case .failed: .error
            }
        }
    }

    private var isSearching: Bool { model.state == .searching }

    @ViewBuilder private var content: some View {
        switch model.state {
        case .searching:
            ProgressView("Das Buch wird gesucht …")
                .padding(.top, 80)
        case .added(let book, let isNew):
            VStack(spacing: 16) {
                CoverView(book: book)
                    .frame(width: 140)
                VStack(spacing: 4) {
                    Text(book.title)
                        .font(.title3.weight(.semibold))
                    if !book.authors.isEmpty {
                        Text(book.authorText)
                            .foregroundStyle(.secondary)
                    }
                }
                .multilineTextAlignment(.center)
                Label(message(for: book, isNew: isNew), systemImage: "checkmark.circle")
                    .labelStyle(.inline)
                    .foregroundStyle(Color.success)
                if isNew, book.status == .unread {
                    Button("Lieber auf die Merkliste") { Task { await model.moveToWishlist() } }
                        .buttonStyle(.bordered)
                        .disabled(model.isMoving)
                }
                if let error = model.moveError {
                    ErrorText(error)
                }
            }
        case .failed(let message):
            ErrorText(message)
                .padding(.top, 40)
        }
    }

    private func message(for book: Book, isNew: Bool) -> String {
        guard isNew else { return "War schon da (\(book.status.label))" }
        return book.status == .wishlist ? "Steht auf deiner Merkliste" : "In deine Bibliothek aufgenommen"
    }
}
