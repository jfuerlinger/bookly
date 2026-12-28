import SwiftUI

struct FriendsView: View {
    @Environment(CommunityModel.self) private var community
    @State private var people: [Person]?
    @State private var search = ""
    @State private var found: Page<Person>?
    @State private var error: String?
    @State private var isBusy = false

    var body: some View {
        List {
            if let error {
                ErrorText(error)
            }
            if let found {
                results(found)
            }
            if let people {
                requests(people.filter { $0.relationship == .requestReceived })
                section("Deine Freunde", people.filter { $0.relationship == .friend })
                section("Warten auf Antwort", people.filter { $0.relationship == .requestSent })
                if people.isEmpty, found == nil {
                    ContentUnavailableView {
                        Label("Noch keine Freunde", systemImage: "person.2")
                    } description: {
                        Text("Such oben nach dem Namen, den die andere Person in ihrem Profil gewählt hat.")
                    }
                }
            } else if error == nil {
                ProgressView()
                    .frame(maxWidth: .infinity)
            }
        }
        .navigationTitle("Freunde")
        .navigationBarTitleDisplayMode(.inline)
        .searchable(text: $search, placement: .navigationBarDrawer(displayMode: .always), prompt: "Nach Namen suchen")
        .autocorrectionDisabled()
        .onSubmit(of: .search) { Task { await find() } }
        .onChange(of: search) { if search.isEmpty { found = nil } }
        .refreshable { await load() }
        .onAppear { Task { await load() } }
    }

    private func results(_ page: Page<Person>) -> some View {
        Section {
            if page.items.isEmpty {
                Text("Niemand mit diesem Namen gefunden.")
                    .foregroundStyle(.secondary)
            }
            ForEach(page.items) { link($0) }
        } header: {
            Text("Suchergebnis")
        } footer: {
            if page.totalCount > page.items.count {
                Text("Es gibt noch mehr Treffer. Gib mehr vom Namen ein.")
            }
        }
    }

    @ViewBuilder private func requests(_ people: [Person]) -> some View {
        if !people.isEmpty {
            Section("Möchten mit dir befreundet sein") {
                ForEach(people) { person in
                    link(person)
                    HStack {
                        Button("Annehmen", systemImage: "checkmark") { answer(person, accept: true) }
                            .accessibilityLabel("Anfrage von \(person.name) annehmen")
                        Spacer()
                        Button("Ablehnen", systemImage: "xmark", role: .destructive) { answer(person, accept: false) }
                            .accessibilityLabel("Anfrage von \(person.name) ablehnen")
                    }
                    // Sonst löst ein Tipp in die Zeile beide Knöpfe aus
                    .buttonStyle(.borderless)
                    .disabled(isBusy)
                }
            }
        }
    }

    @ViewBuilder private func section(_ title: String, _ people: [Person]) -> some View {
        if !people.isEmpty {
            Section(title) {
                ForEach(people) { link($0) }
            }
        }
    }

    private func link(_ person: Person) -> some View {
        NavigationLink(value: CommunityRoute.person(id: person.id, name: person.name)) {
            PersonLabel(person: person)
        }
    }

    private func answer(_ person: Person, accept: Bool) {
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                if accept {
                    _ = try await community.service.addFriend(id: person.id)
                } else {
                    try await community.service.removeFriend(id: person.id)
                }
                await load()
            } catch let failure {
                error = failure.userMessage
            }
            await community.refresh()
        }
    }

    private func find() async {
        do {
            found = try await community.service.people(search)
            error = nil
        } catch let failure {
            error = failure.userMessage
        }
    }

    private func load() async {
        do {
            people = try await community.service.friends()
            error = nil
        } catch let failure {
            if let message = failure.userMessage { error = message }
        }
    }
}
