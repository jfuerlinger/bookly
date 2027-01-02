import SwiftUI

/// Bücher anderer Benutzer im Umkreis, alle oder passend zu den eigenen Bewertungen.
struct DiscoverView: View {
    private struct Query: Equatable {
        var search = ""
        var radiusKm = 25
        var location: Profile.Location?
        var isForMe = false

        /// Eine Suche gilt immer für alle Bücher.
        var showsRecommendations: Bool { isForMe && search.isEmpty }
    }

    let openProfile: () -> Void

    @Environment(CommunityModel.self) private var community
    @State private var books = SharedBooksModel()
    @State private var query = Query()

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    if community.profile?.location != nil, query.search.isEmpty {
                        Picker("Auswahl", selection: $query.isForMe) {
                            Text("Alle").tag(false)
                            Text("Für dich").tag(true)
                        }
                        .pickerStyle(.segmented)
                    }
                    if let error = books.error {
                        ErrorText(error)
                    }
                    content
                }
                .padding(.horizontal)
                .padding(.bottom)
            }
            .navigationTitle("Entdecken")
            // Ab iOS 27 wäre der Titel mit einem festen Suchfeld sonst klein
            .navigationBarTitleDisplayMode(.large)
            .communityDestinations()
            .searchable(text: $query.search, placement: .visible, prompt: "Titel, Autor oder ISBN")
            .autocorrectionDisabled()
            .refreshable { await load() }
            .toolbar {
                if community.profile?.location != nil {
                    Picker("Umkreis", selection: $query.radiusKm) {
                        ForEach([5, 10, 25, 50, 100, 250], id: \.self) { Text("\($0) km").tag($0) }
                    }
                    .pickerStyle(.menu)
                    .fixedSize()
                }
            }
            .onChange(of: community.profile?.location, initial: true) { _, location in query.location = location }
            .task(id: query) {
                // Beim Tippen nicht jeden Buchstaben suchen
                if books.books != nil { try? await Task.sleep(for: .milliseconds(300)) }
                if !Task.isCancelled { await load() }
            }
        }
    }

    @ViewBuilder private var content: some View {
        if let profile = community.profile, profile.location == nil {
            ContentUnavailableView {
                Label("Wo suchst du?", systemImage: "mappin.and.ellipse")
            } description: {
                Text("Leg im Profil deinen Standort fest, dann zeigt dir \(AppInfo.name) Bücher in deiner Umgebung. Andere sehen nur, wie weit du ungefähr entfernt bist.")
            } actions: {
                Button("Standort festlegen", action: openProfile)
                    .buttonStyle(.borderedProminent)
            }
        } else if let found = books.books {
            if found.isEmpty && query.showsRecommendations {
                ContentUnavailableView {
                    Label("Gerade nichts Passendes", systemImage: "star")
                } description: {
                    Text("Bewerte in der Bibliothek Bücher, die du gelesen hast. Daraus lernt Bookly deinen Geschmack und empfiehlt dir ähnliche Bücher aus der Nähe.")
                }
            } else if found.isEmpty {
                ContentUnavailableView {
                    Label("Hier gibt es noch nichts", systemImage: "safari")
                } description: {
                    Text("Versuch es mit einem größeren Umkreis oder einem anderen Suchwort.")
                }
            } else {
                Text(query.showsRecommendations ? "Passend zu deinen Bewertungen" : "\(books.total == 1 ? "1 Buch" : "\(books.total.formatted(.number.locale(.bookly))) Bücher") rund um \(query.location?.place ?? "deinen Standort")")
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                SharedBookGrid(model: books, showsOwner: true)
            }
        } else if books.error == nil {
            BooksLoading("Bücher werden gesucht …")
        } else {
            Button("Noch einmal versuchen") {
                Task {
                    await community.refresh()
                    await load()
                }
            }
            .buttonStyle(.bordered)
        }
    }

    private func load() async {
        if community.profile == nil { await community.refresh() }
        guard community.profile?.location != nil || community.profile == nil else { return }
        let (service, query) = (community.service, query)
        await books.show { skip in
            try await query.showsRecommendations
                ? service.recommendations(radiusKm: query.radiusKm, skip: skip)
                : service.nearby(query.search, radiusKm: query.radiusKm, skip: skip)
        }
    }
}
