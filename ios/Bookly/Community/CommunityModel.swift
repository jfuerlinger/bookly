import Foundation
import Observation

/// Das eigene Profil samt der Zahlen für ungelesene Nachrichten und offene Anfragen.
@Observable
final class CommunityModel {
    let service: any CommunityService
    private(set) var profile: Profile?

    init(service: any CommunityService) {
        self.service = service
    }

    /// Was auf eine Antwort wartet.
    var waiting: Int { (profile?.unreadMessages ?? 0) + (profile?.friendRequests ?? 0) }

    /// Im Hintergrund, daher bleibt bei einem Fehler einfach der letzte Stand.
    func refresh() async {
        if let profile = try? await service.profile() { use(profile) }
    }

    func use(_ profile: Profile) {
        // Gleiche Werte würden sonst alle Ansichten neu zeichnen
        if profile != self.profile { self.profile = profile }
    }
}

/// Eine wachsende Liste mit Büchern anderer Benutzer.
@Observable
final class SharedBooksModel {
    typealias Load = (_ skip: Int) async throws -> Page<SharedBook>

    private(set) var books: [SharedBook]?
    private(set) var total = 0
    private(set) var error: String?

    @ObservationIgnored private var load: Load?
    @ObservationIgnored private var isLoadingMore = false
    /// Verwirft Antworten, die von einer neueren Suche überholt wurden.
    @ObservationIgnored private var generation = 0

    var hasMore: Bool { (books?.count ?? 0) < total }

    func show(_ load: @escaping Load) async {
        self.load = load
        generation += 1
        let current = generation
        do {
            let page = try await load(0)
            guard current == generation else { return }
            (books, total, error) = (page.items, page.totalCount, nil)
        } catch {
            guard current == generation, let message = error.userMessage else { return }
            self.error = message
        }
    }

    func loadMore() async {
        guard hasMore, !isLoadingMore, let load, let shown = books else { return }
        isLoadingMore = true
        defer { isLoadingMore = false }

        let current = generation
        do {
            let page = try await load(shown.count)
            guard current == generation else { return }
            let known = Set(shown.map(\.id))
            let all = shown + page.items.filter { !known.contains($0.id) }
            (books, total, error) = (all, page.items.isEmpty ? all.count : page.totalCount, nil)
        } catch {
            guard current == generation, let message = error.userMessage else { return }
            self.error = message
        }
    }
}

/// Ein Chat, aufsteigend nach Zeit. Neue Nachrichten holt die Ansicht alle paar Sekunden ab.
@Observable
final class ChatModel {
    static let pageSize = 50

    let personId: Int
    private(set) var messages: [Message] = []
    private(set) var error: String?
    private(set) var isLoaded = false
    /// Die Person gibt es nicht mehr, oder sie ist inzwischen gesperrt.
    private(set) var isGone = false
    private(set) var isSending = false

    @ObservationIgnored private let community: CommunityModel
    private var total = 0

    init(personId: Int, community: CommunityModel) {
        self.personId = personId
        self.community = community
    }

    var hasOlder: Bool { messages.count < total }

    func refresh() async {
        await load(skip: 0)
        guard !isGone, messages.contains(where: { !$0.fromMe && $0.readAtUtc == nil }) else { return }
        try? await community.service.markAsRead(with: personId)
        await community.refresh()
    }

    func loadOlder() async {
        await load(skip: messages.count)
    }

    /// - Returns: ob die Nachricht angekommen ist, sonst bleibt der Text im Eingabefeld.
    func send(_ text: String) async -> Bool {
        let text = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty, !isSending else { return false }
        isSending = true
        defer { isSending = false }
        do {
            let message = try await community.service.send(text, to: personId)
            if merge([message]) { total += 1 }
            error = nil
            return true
        } catch {
            self.error = error.userMessage
            return false
        }
    }

    private func load(skip: Int) async {
        do {
            let page = try await community.service.messages(with: personId, skip: skip, take: Self.pageSize)
            merge(page.items)
            total = page.totalCount
            error = nil
            isLoaded = true
        } catch {
            if (error as? LibraryError)?.kind == .notFound { isGone = true }
            if let message = error.userMessage { self.error = message }
        }
    }

    /// - Returns: ob etwas Neues dabei war.
    @discardableResult
    private func merge(_ new: [Message]) -> Bool {
        var all = Dictionary(uniqueKeysWithValues: messages.map { ($0.id, $0) })
        let known = all.count
        for message in new { all[message.id] = message }
        let sorted = all.values.sorted { $0.id < $1.id }
        if sorted != messages { messages = sorted }
        return all.count > known
    }
}
