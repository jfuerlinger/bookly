import Foundation
import Observation

/// Nimmt ein Buch auf, das jemand in einer anderen App geteilt hat.
@Observable
final class ShareModel {
    enum State: Equatable {
        case searching
        case added(Book, isNew: Bool)
        case failed(String)
    }

    private(set) var state = State.searching
    private(set) var isMoving = false
    private(set) var moveError: String?

    let covers: CoverStore
    @ObservationIgnored private let service: (any LibraryService)?

    static let signInFirst = "Öffne zuerst \(AppInfo.name) und melde dich an. Teile das Buch danach noch einmal."

    /// - Parameter service: nil, solange niemand angemeldet ist.
    init(service: (any LibraryService)?) {
        self.service = service
        covers = CoverStore(load: { path in
            guard let service else { throw LibraryError.signedOut }
            return try await service.cover(path: path)
        })
    }

    func add(_ links: [URL]) async {
        guard let service else {
            state = .failed(Self.signInFirst)
            return
        }
        guard !links.isEmpty else {
            state = .failed("Hier ist kein Link dabei. Teile das Buch direkt aus der Amazon-App oder von der Amazon-Seite.")
            return
        }
        do {
            let result = try await service.addFromAmazon(link: links.map(\.absoluteString).joined(separator: " "), status: .unread)
            state = .added(result.book, isNew: result.isNew)
        } catch {
            let isSignedOut = (error as? LibraryError)?.kind == .signedOut
            state = .failed(isSignedOut ? Self.signInFirst : error.userMessage ?? "Abgebrochen.")
        }
    }

    /// Das Buch ist noch nicht gekauft.
    func moveToWishlist() async {
        guard let service, case .added(let book, let isNew) = state, !isMoving else { return }
        isMoving = true
        defer { isMoving = false }

        var input = BookInput(book)
        input.status = .wishlist
        do {
            state = .added(try await service.update(id: book.id, input), isNew: isNew)
            moveError = nil
        } catch {
            moveError = error.userMessage
        }
    }
}
