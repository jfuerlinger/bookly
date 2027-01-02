import SwiftUI

/// Wohin es in „Entdecken“ und „Nachrichten“ weitergeht.
nonisolated enum CommunityRoute: Hashable, Sendable {
    case book(SharedBook)
    case person(id: Int, name: String)
    case chat(id: Int, name: String, draft: String = "")
    case friends
}

extension View {
    func communityDestinations() -> some View {
        navigationDestination(for: CommunityRoute.self) { route in
            switch route {
            case .book(let book): SharedBookView(book: book)
            case .person(let id, let name): PersonView(id: id, name: name)
            case .chat(let id, let name, let draft): ChatView(id: id, name: name, draft: draft)
            case .friends: FriendsView()
            }
        }
    }
}

/// Kreis mit dem Anfangsbuchstaben.
struct Avatar: View {
    let id: Int
    let name: String

    var body: some View {
        Color.identity(id)
            .frame(width: 40, height: 40)
            .overlay {
                Text(name.prefix(1).uppercased())
                    .font(.headline)
                    .foregroundStyle(.white)
            }
            .clipShape(.circle)
            .accessibilityHidden(true)
    }
}

struct PersonLabel: View {
    let person: Person

    var body: some View {
        HStack(spacing: 12) {
            Avatar(id: person.id, name: person.name)
            VStack(alignment: .leading) {
                Text(person.name)
                    .font(.headline)
                Text(details)
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private var details: String {
        let books = person.publishedBooks == 1 ? "1 Buch" : "\(person.publishedBooks.formatted(.number.locale(.bookly))) Bücher"
        return ([books] + [person.distanceKm.map(Distance.text)].compactMap(\.self)).joined(separator: " · ")
    }
}

/// Bücher anderer als Kacheln, lädt beim Hinunterrollen weiter.
struct SharedBookGrid: View {
    let model: SharedBooksModel
    let showsOwner: Bool

    var body: some View {
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 104), spacing: 16, alignment: .top)], spacing: 24) {
            ForEach(model.books ?? []) { book in
                NavigationLink(value: CommunityRoute.book(book)) { card(book) }
                    .buttonStyle(.plain)
            }
        }
        if model.hasMore {
            if model.error == nil {
                ProgressView()
                    .frame(maxWidth: .infinity)
                    .id(model.books?.count)
                    .onAppear { Task { await model.loadMore() } }
            } else {
                Button("Mehr anzeigen") { Task { await model.loadMore() } }
                    .buttonStyle(.bordered)
                    .frame(maxWidth: .infinity)
            }
        }
    }

    private func card(_ book: SharedBook) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            CoverView(book: book, isFramed: true)
            Text(book.title)
                .font(.serif(.footnote))
                .lineLimit(2)
            if !book.authors.isEmpty {
                Text(book.authorText)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
            if let reason = book.reason {
                Text(reason)
                    .font(.caption)
                    .foregroundStyle(.tint)
                    .lineLimit(3)
            }
            if showsOwner {
                // Die Entfernung zuerst, damit sie bei langen Namen nicht abgeschnitten wird
                Text(book.distanceKm.map { "\(Distance.short($0)) · \(book.ownerName)" } ?? book.ownerName)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
            if book.isLent {
                Badge.lent
            }
        }
        .contentShape(.rect)
        .accessibilityElement(children: .combine)
        .accessibilityAddTraits(.isButton)
    }
}
