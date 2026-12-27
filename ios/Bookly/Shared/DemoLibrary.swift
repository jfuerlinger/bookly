#if DEBUG
import Foundation

/// Beispielbibliothek im Speicher, für Oberflächentests und zum Ausprobieren ohne Server (Startargument `-demo`).
final class DemoLibrary: LibraryService {
    private var books: [Book]
    /// Diese ISBN "findet" der Demo-Katalog, alle anderen nicht.
    private let catalog = ["9783551557414": ("Harry Potter und der Stein der Weisen", ["J. K. Rowling"])]

    init() {
        func book(
            _ id: Int, _ title: String, _ author: String, _ status: ReadingStatus, rating: Int? = nil, lentTo: String? = nil
        ) -> Book {
            Book(
                id: id, title: title, authors: [author], publisher: "Beispielverlag",
                publishedOn: Day(year: 1990 + id, month: 1, day: 1), language: "de", pageCount: 120 + id * 37,
                description: "Eine Beschreibung aus dem Katalog.", status: status, rating: rating,
                finishedOn: status == .finished ? Day(year: 2026, month: id, day: 14) : nil,
                lentTo: lentTo, lentOn: lentTo == nil ? nil : Day(year: 2026, month: 11, day: 3),
                createdAtUtc: Date(timeIntervalSince1970: 1_790_000_000 + Double(id) * 86_400))
        }
        books = [
            book(1, "Die unendliche Geschichte", "Michael Ende", .finished, rating: 5),
            book(2, "Momo", "Michael Ende", .reading),
            book(3, "Der Räuber Hotzenplotz", "Otfried Preußler", .finished, rating: 4, lentTo: "Oma"),
            book(4, "Das kleine Ich-bin-ich", "Mira Lobe", .finished, rating: 5),
            book(5, "Die Omama im Apfelbaum", "Mira Lobe", .unread),
            book(6, "Emil und die Detektive", "Erich Kästner", .wishlist),
            book(7, "Tintenherz", "Cornelia Funke", .unread),
        ]
    }

    func books(_ query: BookQuery, skip: Int, take: Int) async throws -> BookPage {
        let matches = books.filter { book in
            let isInFilter = switch query.filter {
            case .all: true
            case .status(let status): book.status == status
            case .lent: book.lentTo != nil
            }
            return isInFilter && (query.search.isEmpty
                || "\(book.title) \(book.authorText)".localizedStandardContains(query.search))
        }
        let sorted = matches.sorted {
            switch query.sort {
            case .newest: $0.id > $1.id
            case .title: $0.title < $1.title
            case .author: $0.authorText < $1.authorText
            case .rating: ($0.rating ?? 0) > ($1.rating ?? 0)
            }
        }
        return BookPage(items: Array(sorted.dropFirst(skip).prefix(take)), totalCount: sorted.count)
    }

    func book(id: Int) async throws -> Book {
        guard let book = books.first(where: { $0.id == id }) else {
            throw LibraryError(kind: .notFound, message: "Dieses Buch gibt es nicht (mehr).")
        }
        return book
    }

    func scan(isbn: String, status: ReadingStatus) async throws -> ScanResult {
        if let known = books.first(where: { $0.normalizedIsbn == isbn }) {
            return ScanResult(book: known, isNew: false)
        }
        guard let (title, authors) = catalog[isbn] else {
            throw LibraryError(kind: .notFound, message: "Zu dieser ISBN gibt es keine Daten.")
        }
        var input = BookInput(isbn: isbn)
        input.title = title
        input.authors = authors
        input.status = status
        return ScanResult(book: try await add(input), isNew: true)
    }

    func add(_ input: BookInput) async throws -> Book {
        let id = (books.map(\.id).max() ?? 0) + 1
        let book = apply(input, to: Book(id: id, normalizedIsbn: input.isbn, title: input.title, createdAtUtc: .now))
        books.append(book)
        return book
    }

    func update(id: Int, _ input: BookInput) async throws -> Book {
        let book = apply(input, to: try await book(id: id))
        books[books.firstIndex { $0.id == id }!] = book
        return book
    }

    func delete(id: Int) async throws {
        books.removeAll { $0.id == id }
    }

    func stats() async throws -> LibraryStats {
        func count(_ status: ReadingStatus) -> Int { books.count { $0.status == status } }
        let finished = books.filter { $0.status == .finished }
        return LibraryStats(
            ownedBooks: books.count - count(.wishlist), unread: count(.unread), reading: count(.reading),
            finished: count(.finished), wishlist: count(.wishlist), lent: books.count { $0.lentTo != nil },
            finishedThisYear: finished.count, pagesReadThisYear: finished.compactMap(\.pageCount).reduce(0, +),
            averageRating: 4.7,
            finishedPerMonth: (1...12).map { month in
                .init(year: 2026, month: month, count: finished.count { $0.finishedOn?.month == month })
            },
            topAuthors: [.init(name: "Michael Ende", count: 2), .init(name: "Mira Lobe", count: 2)])
    }

    func cover(path: String) async throws -> Data {
        throw LibraryError(kind: .notFound, message: "Kein Cover.")
    }

    private func apply(_ input: BookInput, to original: Book) -> Book {
        var book = original
        book.title = input.title
        book.subtitle = input.subtitle
        book.authors = input.authors
        book.publisher = input.publisher
        book.publishedOn = input.publishedOn
        book.language = input.language
        book.pageCount = input.pageCount
        book.description = input.description
        book.status = input.status
        book.rating = input.rating
        book.notes = input.notes
        book.startedOn = input.startedOn
        book.finishedOn = input.finishedOn
        book.lentTo = input.lentTo
        book.lentOn = input.lentTo == nil ? nil : input.lentOn ?? Day(.now)
        return book
    }
}
#endif
