import Foundation

/// Alles rund um andere Benutzer und das eigene Konto.
protocol CommunityService {
    func profile() async throws -> Profile
    func rename(_ name: String) async throws -> Profile
    func setLocation(_ location: Profile.Location) async throws -> Profile
    func clearLocation() async throws
    func places(_ search: String) async throws -> [Place]
    /// - Returns: wie viele Bücher sich geändert haben.
    func publishAll(_ isPublished: Bool) async throws -> Int
    func deleteAccount() async throws

    func nearby(_ search: String, radiusKm: Int, skip: Int) async throws -> Page<SharedBook>
    /// Bücher in der Nähe, die zu den eigenen Bewertungen passen, mit Begründung.
    func recommendations(radiusKm: Int, skip: Int) async throws -> Page<SharedBook>
    func sharedBook(id: Int) async throws -> SharedBook
    func books(ofPerson id: Int, skip: Int) async throws -> Page<SharedBook>

    func people(_ search: String) async throws -> Page<Person>
    func person(id: Int) async throws -> Person
    func friends() async throws -> [Person]
    /// Fragt an oder nimmt eine Anfrage an.
    func addFriend(id: Int) async throws -> Person
    /// Beendet die Freundschaft, lehnt eine Anfrage ab oder zieht sie zurück.
    func removeFriend(id: Int) async throws
    func blocks() async throws -> [BlockedPerson]
    func block(id: Int) async throws
    func unblock(id: Int) async throws
    func report(id: Int, reason: ReportReason, text: String) async throws

    func conversations() async throws -> [Conversation]
    /// Neueste zuerst.
    func messages(with id: Int, skip: Int, take: Int) async throws -> Page<Message>
    func send(_ text: String, to id: Int) async throws -> Message
    func markAsRead(with id: Int) async throws

    func reports() async throws -> [Report]
    func closeReport(id: Int) async throws
    func suspended() async throws -> [SuspendedPerson]
    func suspend(id: Int) async throws
    func reinstate(id: Int) async throws
}

extension HTTPLibrary: CommunityService {
    private static let noPerson = "Diese Person gibt es nicht (mehr)."
    private static let operatorOnly = "Meldungen sieht nur der Betreiber."

    func profile() async throws -> Profile {
        try await decode(send("GET", "profile").data)
    }

    func rename(_ name: String) async throws -> Profile {
        try await decode(send("PUT", "profile", body: ["name": name]).data)
    }

    func setLocation(_ location: Profile.Location) async throws -> Profile {
        try await decode(send("PUT", "profile/location", body: location).data)
    }

    func clearLocation() async throws {
        _ = try await send("DELETE", "profile/location")
    }

    func places(_ search: String) async throws -> [Place] {
        try await decode(send("GET", "places", query: [URLQueryItem(name: "search", value: search)]).data)
    }

    func publishAll(_ isPublished: Bool) async throws -> Int {
        struct Result: Decodable { var changed: Int }
        let result: Result = try await decode(send("PUT", "books/visibility", body: ["isPublished": isPublished]).data)
        return result.changed
    }

    func deleteAccount() async throws {
        _ = try await send("DELETE", "account")
    }

    func nearby(_ search: String, radiusKm: Int, skip: Int) async throws -> Page<SharedBook> {
        let query = [URLQueryItem(name: "radiusKm", value: String(radiusKm))] + Self.query(search, skip: skip)
        return try await decode(send("GET", "nearby", query: query).data)
    }

    func recommendations(radiusKm: Int, skip: Int) async throws -> Page<SharedBook> {
        let query = [URLQueryItem(name: "radiusKm", value: String(radiusKm))] + Self.query("", skip: skip)
        let page: Page<Recommendation> = try await decode(
            send("GET", "recommendations", query: query, missing: "Dieser Server kennt noch keine Empfehlungen.").data)
        let books = page.items.map { item in
            var book = item.book
            book.reason = item.reason
            return book
        }
        return Page(items: books, totalCount: page.totalCount)
    }

    func sharedBook(id: Int) async throws -> SharedBook {
        try await decode(send("GET", "shared/\(id)", missing: "Dieses Buch wird nicht mehr angeboten.").data)
    }

    func books(ofPerson id: Int, skip: Int) async throws -> Page<SharedBook> {
        try await decode(send("GET", "people/\(id)/books", query: Self.query("", skip: skip), missing: Self.noPerson).data)
    }

    func people(_ search: String) async throws -> Page<Person> {
        try await decode(send("GET", "people", query: Self.query(search, skip: 0)).data)
    }

    func person(id: Int) async throws -> Person {
        try await decode(send("GET", "people/\(id)", missing: Self.noPerson).data)
    }

    func friends() async throws -> [Person] {
        try await decode(send("GET", "friends").data)
    }

    func addFriend(id: Int) async throws -> Person {
        try await decode(send("PUT", "friends/\(id)", missing: Self.noPerson).data)
    }

    func removeFriend(id: Int) async throws {
        _ = try await send("DELETE", "friends/\(id)", missing: Self.noPerson)
    }

    func blocks() async throws -> [BlockedPerson] {
        try await decode(send("GET", "blocks").data)
    }

    func block(id: Int) async throws {
        _ = try await send("PUT", "blocks/\(id)", missing: Self.noPerson)
    }

    func unblock(id: Int) async throws {
        _ = try await send("DELETE", "blocks/\(id)", missing: Self.noPerson)
    }

    func report(id: Int, reason: ReportReason, text: String) async throws {
        _ = try await send(
            "POST", "people/\(id)/report", body: ["reason": reason.rawValue, "text": text], missing: Self.noPerson)
    }

    func conversations() async throws -> [Conversation] {
        try await decode(send("GET", "chats").data)
    }

    func messages(with id: Int, skip: Int, take: Int) async throws -> Page<Message> {
        let query = [URLQueryItem(name: "skip", value: String(skip)), URLQueryItem(name: "take", value: String(take))]
        return try await decode(send("GET", "chats/\(id)", query: query, missing: Self.noPerson).data)
    }

    func send(_ text: String, to id: Int) async throws -> Message {
        try await decode(send("POST", "chats/\(id)", body: ["text": text], missing: Self.noPerson).data)
    }

    func markAsRead(with id: Int) async throws {
        _ = try await send("PUT", "chats/\(id)/read", missing: Self.noPerson)
    }

    func reports() async throws -> [Report] {
        try await decode(send("GET", "reports", missing: Self.operatorOnly).data)
    }

    func closeReport(id: Int) async throws {
        _ = try await send("DELETE", "reports/\(id)", missing: "Diese Meldung ist schon erledigt.")
    }

    func suspended() async throws -> [SuspendedPerson] {
        try await decode(send("GET", "suspensions", missing: Self.operatorOnly).data)
    }

    func suspend(id: Int) async throws {
        _ = try await send("PUT", "suspensions/\(id)", missing: Self.noPerson)
    }

    func reinstate(id: Int) async throws {
        _ = try await send("DELETE", "suspensions/\(id)", missing: Self.noPerson)
    }

    private static func query(_ search: String, skip: Int) -> [URLQueryItem] {
        let search = search.trimmingCharacters(in: .whitespaces)
        return (search.isEmpty ? [] : [URLQueryItem(name: "search", value: search)])
            + [URLQueryItem(name: "skip", value: String(skip))]
    }
}
