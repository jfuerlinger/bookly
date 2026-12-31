import SwiftUI

/// Das Buch eines anderen Benutzers.
struct SharedBookView: View {
    @Environment(CommunityModel.self) private var community
    @State var book: SharedBook
    @State private var error: String?

    var body: some View {
        Form {
            Section {
                header
                    .listRowBackground(Color.clear)
                    .listRowInsets(EdgeInsets())
            }
            if let error {
                ErrorText(error)
            }
            Section("Im Regal von") {
                NavigationLink(value: CommunityRoute.person(id: book.ownerId, name: book.ownerName)) {
                    HStack(spacing: 12) {
                        Avatar(id: book.ownerId, name: book.ownerName)
                        VStack(alignment: .leading) {
                            Text(book.ownerName)
                                .font(.headline)
                            if let km = book.distanceKm {
                                Text(Distance.text(km))
                                    .font(.subheadline)
                                    .foregroundStyle(.secondary)
                            }
                        }
                    }
                }
                if book.isLent {
                    Text("Das Buch ist gerade verliehen.")
                }
                NavigationLink(value: CommunityRoute.chat(
                    id: book.ownerId, name: book.ownerName,
                    draft: "Hallo \(book.ownerName), würdest du mir „\(book.title)“ borgen?")
                ) {
                    Label("Nachfragen", systemImage: "bubble.left")
                }
            }
            if let description = book.description {
                Section("Über das Buch") { Text(description) }
            }
            facts
        }
        .navigationTitle(book.title)
        .navigationBarTitleDisplayMode(.inline)
        .task {
            do {
                book = try await community.service.sharedBook(id: book.id)
            } catch let failure {
                error = failure.userMessage
            }
        }
    }

    private var header: some View {
        VStack(spacing: 12) {
            CoverView(book: book)
                .frame(maxWidth: 180)
            VStack(spacing: 4) {
                Text(book.title)
                    .font(.title2.bold())
                    .accessibilityAddTraits(.isHeader)
                if let subtitle = book.subtitle {
                    Text(subtitle)
                        .foregroundStyle(.secondary)
                }
                if !book.authors.isEmpty {
                    Text("von \(book.authorText)")
                        .font(.subheadline)
                }
            }
            .multilineTextAlignment(.center)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 8)
    }

    private var facts: some View {
        Section("Details") {
            let facts: [(name: String, value: String?)] = [
                ("Genres", Genre.text(book.genres)),
                ("ISBN", book.isbn),
                ("Seiten", book.pageCount?.formatted(.number.locale(.bookly))),
                ("Verlag", book.publisher),
                ("Erschienen", book.publishedOn?.publishedText),
                ("Sprache", book.language),
            ]
            ForEach(facts.filter { $0.value != nil }, id: \.name) { fact in
                LabeledContent(fact.name, value: fact.value ?? "")
                    .textSelection(.enabled)
            }
        }
    }
}
