import Foundation

/// Alles, was die App von der Bibliothek braucht. Hinter der Schnittstelle steht der Server oder die Beispielbibliothek.
protocol LibraryService {
    func books(_ query: BookQuery, skip: Int, take: Int) async throws -> BookPage
    func book(id: Int) async throws -> Book
    func scan(isbn: String, status: ReadingStatus) async throws -> ScanResult
    /// - Parameter link: geteilter Link zu Amazon, auch ein kurzer; mehrere sind durch Leerzeichen getrennt.
    func addFromAmazon(link: String, status: ReadingStatus) async throws -> ScanResult
    func add(_ input: BookInput) async throws -> Book
    func update(id: Int, _ input: BookInput) async throws -> Book
    func delete(id: Int) async throws
    func stats() async throws -> LibraryStats
    func cover(path: String) async throws -> Data
}

struct ScanResult {
    var book: Book
    /// false, wenn das Buch schon in der Bibliothek war.
    var isNew: Bool
}

nonisolated struct LibraryError: LocalizedError, Equatable {
    enum Kind { case signedOut, offline, notFound, rejected }

    var kind: Kind
    var message: String
    var fieldErrors: [String: [String]] = [:]

    var errorDescription: String? { message }

    static let signedOut = LibraryError(kind: .signedOut, message: "Bitte melde dich neu an.")
    static let offline = LibraryError(
        kind: .offline, message: "Die Bibliothek ist gerade nicht erreichbar. Bitte gleich noch einmal versuchen.")
}

extension Error {
    /// Abgebrochene Anfragen sind kein Fehler, den jemand sehen soll.
    var userMessage: String? {
        if self is CancellationError { return nil }
        return (self as? LibraryError)?.message ?? "Das hat leider nicht geklappt. Bitte noch einmal versuchen."
    }
}
