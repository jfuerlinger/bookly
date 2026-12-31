#if DEBUG
import Foundation

/// Erfundene Benutzer für die Beispielbibliothek.
final class DemoCommunity {
    var profile = Profile(
        id: 1, name: "Lena", location: .init(place: "Linz", latitude: 48.31, longitude: 14.29),
        isOperator: true, openReports: 1)
    var people = [
        Person(id: 2, name: "Anna", relationship: .friend, distanceKm: 3, publishedBooks: 2),
        Person(id: 3, name: "Karl", relationship: .requestReceived, distanceKm: 12, publishedBooks: 1),
        Person(id: 4, name: "Marie", relationship: .none, distanceKm: 18, publishedBooks: 2),
    ]
    var books = [
        DemoCommunity.book(101, "Schachnovelle", "Stefan Zweig", "schachnovelle", owner: (2, "Anna"), km: 3),
        DemoCommunity.book(102, "Traumnovelle", "Arthur Schnitzler", "traumnovelle", owner: (2, "Anna"), km: 3, isLent: true),
        DemoCommunity.book(103, "Der Prozess", "Franz Kafka", "der-prozess", owner: (3, "Karl"), km: 12),
        DemoCommunity.book(104, "Bergkristall", "Adalbert Stifter", "bergkristall", owner: (4, "Marie"), km: 18),
        DemoCommunity.book(105, "Radetzkymarsch", "Joseph Roth", "radetzkymarsch", owner: (4, "Marie"), km: 18),
    ]
    var chats: [Int: [Message]] = [
        2: [
            DemoCommunity.message(1, true, "Hallo Anna, würdest du mir „Schachnovelle“ borgen?", minutesAgo: 42),
            DemoCommunity.message(2, false, "Gern! Magst du sie am Samstag abholen?", minutesAgo: 35),
            DemoCommunity.message(3, true, "Passt gut, danke!", minutesAgo: 34),
            DemoCommunity.message(4, false, "Bis Samstag. Ich leg dir auch die „Traumnovelle“ dazu, sobald sie wieder da ist.", minutesAgo: 5, isRead: false),
        ],
    ]
    var blocked: [Person] = []
    var reports = [
        Report(
            id: 1, personId: 9, personName: "Max", isSuspended: false, reportedBy: "Anna", reason: .spam,
            text: "Schickt mir nur Werbung.", messages: "Super Angebot, nur heute!",
            createdAtUtc: .now.addingTimeInterval(-86_400)),
    ]
    var suspended: [SuspendedPerson] = []

    private static func book(
        _ id: Int, _ title: String, _ author: String, _ cover: String, owner: (id: Int, name: String), km: Int,
        isLent: Bool = false
    ) -> SharedBook {
        SharedBook(
            id: id, title: title, authors: [author], publisher: "Beispielverlag", language: "de", pageCount: 128,
            description: "Eine Beschreibung aus dem Katalog.", coverPath: cover, isLent: isLent,
            ownerId: owner.id, ownerName: owner.name, distanceKm: km)
    }

    private static func message(
        _ id: Int, _ fromMe: Bool, _ text: String, minutesAgo: Double, isRead: Bool = true
    ) -> Message {
        let sent = Date.now.addingTimeInterval(-60 * minutesAgo)
        return Message(id: id, fromMe: fromMe, text: text, sentAtUtc: sent, readAtUtc: isRead ? sent : nil)
    }
}

extension DemoLibrary: CommunityService {
    func profile() async throws -> Profile {
        var profile = community.profile
        profile.unreadMessages = community.chats.values.joined().count { !$0.fromMe && $0.readAtUtc == nil }
        profile.friendRequests = community.people.count { $0.relationship == .requestReceived }
        profile.openReports = community.reports.count
        return profile
    }

    func rename(_ name: String) async throws -> Profile {
        community.profile.name = name.isEmpty ? nil : name
        return try await profile()
    }

    func setLocation(_ location: Profile.Location) async throws -> Profile {
        community.profile.location = location
        return try await profile()
    }

    func clearLocation() async throws { community.profile.location = nil }

    func places(_ search: String) async throws -> [Place] {
        [Place(name: "Marchtrenk", region: "Oberösterreich", country: "Österreich", latitude: 48.19, longitude: 14.11)]
            .filter { $0.name.localizedStandardContains(search) }
    }

    func publishAll(_ isPublished: Bool) async throws -> Int { setPublished(isPublished) }

    func deleteAccount() async throws {}

    func nearby(_ search: String, radiusKm: Int, skip: Int) async throws -> Page<SharedBook> {
        page(community.books.filter { book in
            isVisible(book.ownerId) && (book.distanceKm ?? 0) <= radiusKm
                && (search.isEmpty || "\(book.title) \(book.authorText)".localizedStandardContains(search))
        }, skip)
    }

    func recommendations(radiusKm: Int, skip: Int) async throws -> Page<SharedBook> {
        let reasons = [105: "Steht auf deiner Merkliste", 101: "Klassiker, wie „Die Verwandlung“"]
        return page([105, 101].compactMap { id in
            var book = community.books.first { $0.id == id && isVisible($0.ownerId) && ($0.distanceKm ?? 0) <= radiusKm }
            book?.reason = reasons[id]
            return book
        }, skip)
    }

    func sharedBook(id: Int) async throws -> SharedBook {
        try found(community.books.first { $0.id == id && isVisible($0.ownerId) })
    }

    func books(ofPerson id: Int, skip: Int) async throws -> Page<SharedBook> {
        page(community.books.filter { $0.ownerId == id && isVisible(id) }, skip)
    }

    func people(_ search: String) async throws -> Page<Person> {
        page(community.people.filter { $0.name.localizedStandardContains(search) }, 0)
    }

    func person(id: Int) async throws -> Person { try found(community.people.first { $0.id == id }) }

    func friends() async throws -> [Person] { community.people.filter { $0.relationship != .none } }

    func addFriend(id: Int) async throws -> Person {
        let person = try await person(id: id)
        return try relate(id, person.relationship == .requestReceived ? .friend : .requestSent)
    }

    func removeFriend(id: Int) async throws { _ = try relate(id, .none) }

    func blocks() async throws -> [BlockedPerson] {
        community.blocked.map { BlockedPerson(id: $0.id, name: $0.name, blockedAtUtc: .now) }
    }

    func block(id: Int) async throws {
        var person = try await person(id: id)
        person.relationship = .none
        community.people.removeAll { $0.id == id }
        community.blocked.append(person)
    }

    func unblock(id: Int) async throws {
        community.people += community.blocked.filter { $0.id == id }
        community.blocked.removeAll { $0.id == id }
    }

    func report(id: Int, reason: ReportReason, text: String) async throws { _ = try await person(id: id) }

    func conversations() async throws -> [Conversation] {
        community.people.compactMap { person in
            guard let messages = community.chats[person.id], let last = messages.last else { return nil }
            return Conversation(
                personId: person.id, personName: person.name, lastMessage: last,
                unreadCount: messages.count { !$0.fromMe && $0.readAtUtc == nil })
        }
    }

    func messages(with id: Int, skip: Int, take: Int) async throws -> Page<Message> {
        _ = try await person(id: id)
        let messages = community.chats[id] ?? []
        return Page(items: Array(messages.reversed().dropFirst(skip).prefix(take)), totalCount: messages.count)
    }

    func send(_ text: String, to id: Int) async throws -> Message {
        _ = try await person(id: id)
        let next = (community.chats.values.joined().map(\.id).max() ?? 0) + 1
        let message = Message(id: next, fromMe: true, text: text, sentAtUtc: .now)
        community.chats[id, default: []].append(message)
        return message
    }

    func markAsRead(with id: Int) async throws {
        community.chats[id] = community.chats[id]?.map { message in
            var message = message
            if !message.fromMe, message.readAtUtc == nil { message.readAtUtc = .now }
            return message
        }
    }

    func reports() async throws -> [Report] { community.reports }

    func closeReport(id: Int) async throws { community.reports.removeAll { $0.id == id } }

    func suspended() async throws -> [SuspendedPerson] { community.suspended }

    func suspend(id: Int) async throws {
        for index in community.reports.indices where community.reports[index].personId == id {
            community.reports[index].isSuspended = true
            community.suspended.append(
                SuspendedPerson(id: id, name: community.reports[index].personName, suspendedAtUtc: .now))
        }
    }

    func reinstate(id: Int) async throws {
        community.suspended.removeAll { $0.id == id }
        for index in community.reports.indices where community.reports[index].personId == id {
            community.reports[index].isSuspended = false
        }
    }

    private func isVisible(_ id: Int) -> Bool { community.people.contains { $0.id == id } }

    private func relate(_ id: Int, _ relationship: Relationship) throws -> Person {
        guard let index = community.people.firstIndex(where: { $0.id == id }) else { throw missing }
        community.people[index].relationship = relationship
        return community.people[index]
    }

    private func found<T>(_ value: T?) throws -> T {
        guard let value else { throw missing }
        return value
    }

    private var missing: LibraryError { LibraryError(kind: .notFound, message: "Diese Person gibt es nicht (mehr).") }

    private func page<T: Codable & Sendable>(_ items: [T], _ skip: Int) -> Page<T> {
        Page(items: Array(items.dropFirst(skip)), totalCount: items.count)
    }
}
#endif
