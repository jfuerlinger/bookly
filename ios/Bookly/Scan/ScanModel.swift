import Foundation
import Observation

/// Die Liste der gerade gescannten Bücher.
@Observable
final class ScanModel {
    struct Entry: Identifiable {
        enum State {
            case searching
            case found(Book, isNew: Bool)
            case failed(String, canAddManually: Bool)
        }

        let id = UUID()
        let isbn: String
        var state = State.searching
    }

    var target = ReadingStatus.unread
    private(set) var entries: [Entry] = []
    /// Zählen hoch, damit die Ansicht vibrieren kann.
    private(set) var recognized = 0
    private(set) var failures = 0

    /// Verarbeitet einen Strichcode aus der Kamera.
    /// - Returns: die ISBN, wenn es eine neue ist; Preiscodes und schon gescannte Bücher bleiben ohne Wirkung.
    func recognize(_ payload: String?) -> String? {
        guard let isbn = ISBN.fromBarcode(payload), !isKnown(isbn) else { return nil }
        recognized += 1
        return isbn
    }

    func add(_ isbn: String, to library: LibraryModel) async {
        // Ein neuer Versuch ersetzt den gescheiterten
        entries.removeAll { $0.isbn == isbn }
        let entry = Entry(isbn: isbn)
        entries.insert(entry, at: 0)

        do {
            let result = try await library.service.scan(isbn: isbn, status: target)
            finish(entry, .found(result.book, isNew: result.isNew))
            if result.isNew { library.setNeedsReload() }
        } catch {
            failures += 1
            let isUnknownBook = (error as? LibraryError)?.kind == .notFound
            finish(entry, .failed(error.userMessage ?? "Abgebrochen.", canAddManually: isUnknownBook))
        }
    }

    func remove(_ entry: Entry) {
        entries.removeAll { $0.id == entry.id }
    }

    /// Nach dem Eintragen von Hand.
    func resolve(isbn: String, with book: Book) {
        guard let entry = entries.first(where: { $0.isbn == isbn }) else { return }
        finish(entry, .found(book, isNew: true))
    }

    private func finish(_ entry: Entry, _ state: Entry.State) {
        guard let index = entries.firstIndex(where: { $0.id == entry.id }) else { return }
        entries[index].state = state
    }

    private func isKnown(_ isbn: String) -> Bool {
        entries.contains { entry in
            guard entry.isbn == isbn else { return false }
            if case .failed = entry.state { return false }
            return true
        }
    }
}
