import Foundation

enum ReadingStatus: String, Codable, CaseIterable, Identifiable {
    case unread = "Unread"
    case reading = "Reading"
    case finished = "Finished"
    case wishlist = "Wishlist"

    var id: Self { self }

    var label: String {
        switch self {
        case .unread: "Ungelesen"
        case .reading: "Lese ich"
        case .finished: "Gelesen"
        case .wishlist: "Merkliste"
        }
    }
}

/// Entspricht `BookDto` am Server.
struct Book: Codable, Identifiable, Hashable {
    let id: Int
    var normalizedIsbn: String?
    var title: String
    var subtitle: String?
    var authors: [String] = []
    var publisher: String?
    var publishedOn: Day?
    var language: String?
    var pageCount: Int?
    var description: String?
    /// nil bei einem Server, der noch keine Genres kennt.
    var genres: [String]?
    /// Adresse des Covers am eigenen Server; nil, solange es keines gibt.
    var coverPath: String?
    var metadataSource: String = "manual"
    var status: ReadingStatus = .unread
    var rating: Int?
    var notes: String?
    var startedOn: Day?
    var finishedOn: Day?
    var lentTo: String?
    var lentOn: Day?
    /// nil bei einem Server, der das Veröffentlichen noch nicht kennt.
    var isPublished: Bool?
    var createdAtUtc: Date

    var authorText: String { authors.joined(separator: ", ") }

    var readingPeriod: String? {
        switch (startedOn, finishedOn) {
        case let (start?, end?): "Gelesen von \(start.longText) bis \(end.longText)"
        case let (nil, end?): "Fertig gelesen am \(end.longText)"
        case let (start?, nil): "Begonnen am \(start.longText)"
        case (nil, nil): nil
        }
    }

    var publishedText: String? { publishedOn?.publishedText }

    var sourceText: String {
        switch metadataSource {
        case "manual": "Von Hand"
        case "DNB": "Deutsche Nationalbibliothek"
        case "OpenLibrary": "Open Library"
        case "GoogleBooks": "Google Books"
        default: metadataSource
        }
    }
}

struct BookPage: Codable {
    var items: [Book]
    var totalCount: Int
}

/// Alle bearbeitbaren Felder. Der Server ersetzt beim Speichern immer alle, fehlende werden geleert.
/// Nur die Genres fehlen hier: Ohne sie lässt sie der Server, wie sie sind.
struct BookInput: Encodable, Equatable {
    /// Nur beim Anlegen von Bedeutung, sonst ignoriert der Server das Feld.
    var isbn: String?
    var title = ""
    var subtitle: String?
    var authors: [String] = []
    var publisher: String?
    var publishedOn: Day?
    var language: String?
    var pageCount: Int?
    var description: String?
    var status: ReadingStatus = .unread
    var rating: Int?
    var notes: String?
    var startedOn: Day?
    var finishedOn: Day?
    var lentTo: String?
    var lentOn: Day?
    var isPublished: Bool?

    init(isbn: String? = nil) {
        self.isbn = isbn
    }

    init(_ book: Book) {
        title = book.title
        subtitle = book.subtitle
        authors = book.authors
        publisher = book.publisher
        publishedOn = book.publishedOn
        language = book.language
        pageCount = book.pageCount
        description = book.description
        status = book.status
        rating = book.rating
        notes = book.notes
        startedOn = book.startedOn
        finishedOn = book.finishedOn
        lentTo = book.lentTo
        lentOn = book.lentOn
        isPublished = book.isPublished
    }
}

enum BookSort: String, CaseIterable, Identifiable {
    case newest = "Newest"
    case title = "Title"
    case author = "Author"
    case rating = "Rating"

    var id: Self { self }

    var label: String {
        switch self {
        case .newest: "Zuletzt hinzugefügt"
        case .title: "Titel"
        case .author: "Autor"
        case .rating: "Bewertung"
        }
    }
}

enum BookFilter: Hashable, Identifiable {
    case all
    case status(ReadingStatus)
    case lent

    static let allCases: [BookFilter] = [.all] + ReadingStatus.allCases.map(BookFilter.status) + [.lent]

    var id: Self { self }

    var label: String {
        switch self {
        case .all: "Alle"
        case .status(let status): status.label
        case .lent: "Verliehen"
        }
    }
}

struct BookQuery: Equatable {
    var search = ""
    var filter: BookFilter = .all
    var sort: BookSort = .newest

    var isDefault: Bool { search.isEmpty && filter == .all }
}

struct LibraryStats: Codable {
    struct Month: Codable, Identifiable {
        var year: Int
        var month: Int
        var count: Int

        var id: Int { year * 100 + month }
    }

    struct Author: Codable, Identifiable {
        var name: String
        var count: Int

        var id: String { name }
    }

    var ownedBooks: Int
    var unread: Int
    var reading: Int
    var finished: Int
    var wishlist: Int
    var lent: Int
    var finishedThisYear: Int
    var pagesReadThisYear: Int
    var averageRating: Double?
    var finishedPerMonth: [Month]
    var topAuthors: [Author]
}
