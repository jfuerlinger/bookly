import Foundation
import Observation

/// Die angezeigte Liste samt Suche und Filter. Änderungen aus anderen Ansichten landen ebenfalls hier.
@Observable
final class LibraryModel {
    static let pageSize = 24

    let service: any LibraryService

    var query = BookQuery()
    private(set) var books: [Book]?
    private(set) var total = 0
    private(set) var error: String?
    private(set) var isLoadingMore = false

    @ObservationIgnored private var loadedQuery: BookQuery?
    /// Verwirft Antworten, die von einer neueren Suche überholt wurden.
    @ObservationIgnored private var generation = 0

    init(service: any LibraryService) {
        self.service = service
    }

    var hasMore: Bool { (books?.count ?? 0) < total }

    /// Lädt nur, wenn sich etwas geändert hat. So bleibt die Stelle in der Liste nach "Zurück" erhalten.
    func loadIfNeeded() async {
        if loadedQuery != query { await reload() }
    }

    /// Sucht in allen Büchern: Ein Filter würde ein vorhandenes Buch verstecken.
    func search(isbn: String) {
        query = BookQuery(search: isbn, sort: query.sort)
    }

    func reload() async {
        generation += 1
        let current = generation
        let query = query
        do {
            let page = try await service.books(query, skip: 0, take: Self.pageSize)
            guard current == generation else { return }
            books = page.items
            total = page.totalCount
            error = nil
            loadedQuery = query
        } catch {
            guard current == generation, let message = error.userMessage else { return }
            self.error = message
        }
    }

    /// Ersetzt die Liste nur, wenn anderswo Bücher dazugekommen oder verschwunden sind. Sonst bleibt die Stelle erhalten.
    func refreshIfChanged() async {
        guard books != nil, loadedQuery == query else { return }
        let current = generation
        guard let page = try? await service.books(query, skip: 0, take: Self.pageSize),
              current == generation, page.totalCount != total
        else { return }
        // Überholt ein gerade laufendes Nachladen
        generation += 1
        books = page.items
        total = page.totalCount
        error = nil
    }

    func loadMore() async {
        guard hasMore, !isLoadingMore, let shown = books else { return }
        isLoadingMore = true
        defer { isLoadingMore = false }

        let current = generation
        do {
            let page = try await service.books(query, skip: shown.count, take: Self.pageSize)
            guard current == generation else { return }
            // Kommt inzwischen ein Buch dazu, verschiebt sich die Seite um eins
            let known = Set((books ?? []).map(\.id))
            books = (books ?? []) + page.items.filter { !known.contains($0.id) }
            total = page.items.isEmpty ? books!.count : page.totalCount
            error = nil
        } catch {
            guard current == generation, let message = error.userMessage else { return }
            self.error = message
        }
    }

    func update(_ book: Book) {
        guard let index = books?.firstIndex(where: { $0.id == book.id }) else { return }
        books?[index] = book
    }

    func remove(id: Int) {
        guard let index = books?.firstIndex(where: { $0.id == id }) else { return }
        books?.remove(at: index)
        total -= 1
    }

    /// Ein neues Buch gehört an eine Stelle, die nur der Server kennt.
    func setNeedsReload() {
        loadedQuery = nil
    }
}
