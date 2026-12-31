import SwiftUI

/// Das eigene Konto: Name, Standort, Sichtbarkeit, Sperrliste.
struct ProfileView: View {
    /// nil in der Beispielbibliothek.
    let signOut: (() -> Void)?

    @Environment(CommunityModel.self) private var community
    @Environment(LibraryModel.self) private var library
    @Environment(\.dismiss) private var dismiss
    @Environment(\.server) private var server

    @State private var name = ""
    @State private var isNameLoaded = false
    @State private var placeSearch = ""
    @State private var places: [Place]?
    @State private var blocks: [BlockedPerson] = []
    @State private var published: String?
    @State private var errors: [Area: String] = [:]
    @State private var isBusy = false
    @State private var isLocating = false
    @State private var isConfirmingDelete = false

    private enum Area { case general, name, location, books, account }

    var body: some View {
        NavigationStack {
            Form {
                error(.general)
                if let profile = community.profile {
                    if profile.isOperator {
                        NavigationLink { ReportsView() } label: {
                            Label("Meldungen", systemImage: "exclamationmark.bubble")
                        }
                        .badge(profile.openReports)
                    }
                    nameSection(profile)
                    locationSection(profile)
                    booksSection
                    blockSection
                    accountSection
                    if let server {
                        Section { LegalLinks(server: server) }
                    }
                } else if errors[.general] == nil {
                    ProgressView()
                        .frame(maxWidth: .infinity)
                }
            }
            .disabled(isBusy)
            .navigationTitle("Profil")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("Fertig") { dismiss() }
                }
            }
            .task { await load() }
        }
    }

    private func nameSection(_ profile: Profile) -> some View {
        Section {
            TextField("Name", text: $name)
                .textContentType(.nickname)
                .autocorrectionDisabled()
                .accessibilityIdentifier("name")
            if name != profile.name ?? "" {
                Button("Namen speichern") {
                    run(.name) {
                        let saved = try await community.service.rename(name)
                        community.use(saved)
                        name = saved.name ?? ""
                    }
                }
            }
            error(.name)
        } header: {
            Text("Dein Name")
        } footer: {
            Text(profile.name == nil
                ? "Ohne Namen bist du für andere unsichtbar. Wähle einen, wenn du Bücher anbieten, Freunde finden oder schreiben möchtest."
                : "So finden und sehen dich andere. Deine E-Mail-Adresse zeigt \(AppInfo.name) niemandem.")
        }
    }

    private func locationSection(_ profile: Profile) -> some View {
        Section {
            if let location = profile.location {
                Label(location.text, systemImage: "mappin.and.ellipse")
            } else {
                Text("Noch kein Standort festgelegt.")
                    .foregroundStyle(.secondary)
            }
            Button(isLocating ? "Wird ermittelt …" : "Aktuellen Standort verwenden", systemImage: "location") {
                isLocating = true
                run(.location) {
                    defer { isLocating = false }
                    community.use(try await community.service.setLocation(try await CurrentLocation.find()))
                }
            }
            HStack {
                TextField("Oder Ort suchen", text: $placeSearch)
                    .autocorrectionDisabled()
                    .submitLabel(.search)
                    .onSubmit(findPlaces)
                    .accessibilityIdentifier("place")
                Button("Ort suchen", systemImage: "magnifyingglass", action: findPlaces)
                    .labelStyle(.iconOnly)
                    .buttonStyle(.borderless)
                    .disabled(placeSearch.trimmingCharacters(in: .whitespaces).isEmpty)
            }
            if let places {
                if places.isEmpty {
                    Text("Keinen Ort gefunden.")
                        .foregroundStyle(.secondary)
                }
                ForEach(places, id: \.self) { place in
                    Button { choose(place) } label: {
                        LabeledContent(place.name, value: place.area)
                    }
                }
            }
            if profile.location != nil {
                Button("Standort löschen", systemImage: "trash", role: .destructive) {
                    run(.location) {
                        try await community.service.clearLocation()
                        await community.refresh()
                    }
                }
            }
            error(.location)
        } header: {
            Text("Dein Standort")
        } footer: {
            Text("Damit findest du Bücher in der Nähe. \(AppInfo.name) speichert ihn nur auf rund einen Kilometer genau, andere sehen nur die ungefähre Entfernung. Ortsdaten: [Open-Meteo](https://open-meteo.com/), [GeoNames](https://www.geonames.org/) (CC BY 4.0)")
        }
    }

    private var booksSection: some View {
        Section {
            Button("Alle veröffentlichen", systemImage: "globe") { publishAll(true) }
            Button("Alle auf privat setzen", systemImage: "lock") { publishAll(false) }
            if let published {
                Text(published)
                    .foregroundStyle(Color.success)
            }
            error(.books)
        } header: {
            Text("Deine Bücher")
        } footer: {
            Text("Neue Bücher sind privat. Einzelne veröffentlichst du auf ihrer Seite. Notizen, Bewertungen und an wen du verleihst, bleiben immer privat.")
        }
    }

    private var blockSection: some View {
        Section {
            if blocks.isEmpty {
                Text("Du hast niemanden gesperrt.")
                    .foregroundStyle(.secondary)
            }
            ForEach(blocks) { blocked in
                HStack(spacing: 12) {
                    Avatar(id: blocked.id, name: blocked.name)
                    VStack(alignment: .leading) {
                        Text(blocked.name)
                        Text("seit \(Day(blocked.blockedAtUtc).longText)")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Aufheben") {
                        run(.general) {
                            try await community.service.unblock(id: blocked.id)
                            blocks = try await community.service.blocks()
                        }
                    }
                    .buttonStyle(.borderless)
                    .accessibilityLabel("Sperre von \(blocked.name) aufheben")
                }
            }
        } header: {
            Text("Sperrliste")
        } footer: {
            Text("Gesperrte Benutzer können dir nicht schreiben und sehen dich und deine Bücher nicht. Sperren kannst du auf der Seite der jeweiligen Person.")
        }
    }

    private var accountSection: some View {
        Section {
            Button("Konto löschen", role: .destructive) { isConfirmingDelete = true }
                .confirmationDialog("Wirklich alles löschen?", isPresented: $isConfirmingDelete, titleVisibility: .visible) {
                    Button("Endgültig löschen", role: .destructive) {
                        run(.account) {
                            try await community.service.deleteAccount()
                            dismiss()
                            signOut?()
                        }
                    }
                } message: {
                    Text("Das lässt sich nicht rückgängig machen.")
                }
            error(.account)
        } footer: {
            Text("Löscht deine Bücher, dein Profil, alle Freundschaften und Nachrichten. Sichern kannst du deine Bücher vorher auf der Website unter Statistik.")
        }
    }

    @ViewBuilder private func error(_ area: Area) -> some View {
        if let message = errors[area] {
            ErrorText(message)
        }
    }

    // MARK: - Aktionen

    private func load() async {
        do {
            let profile = try await community.service.profile()
            community.use(profile)
            if !isNameLoaded { (name, isNameLoaded) = (profile.name ?? "", true) }
            blocks = try await community.service.blocks()
        } catch let failure {
            errors[.general] = failure.userMessage
        }
    }

    private func findPlaces() {
        run(.location) { places = try await community.service.places(placeSearch) }
    }

    private func choose(_ place: Place) {
        run(.location) {
            community.use(try await community.service.setLocation(
                Profile.Location(place: place.name, latitude: place.latitude, longitude: place.longitude)))
            (places, placeSearch) = (nil, "")
        }
    }

    private func publishAll(_ isPublished: Bool) {
        published = nil
        run(.books) {
            let changed = try await community.service.publishAll(isPublished)
            library.setNeedsReload()
            let books = changed == 1 ? "1 Buch" : "\(changed.formatted(.number.locale(.bookly))) Bücher"
            published = switch (changed, isPublished) {
            case (0, true): "Alle Bücher waren schon veröffentlicht."
            case (0, false): "Alle Bücher waren schon privat."
            case (_, true): "\(books) veröffentlicht."
            case (_, false): "\(books) auf privat gesetzt."
            }
        }
    }

    private func run(_ area: Area, _ action: @escaping () async throws -> Void) {
        isBusy = true
        errors[area] = nil
        Task {
            defer { isBusy = false }
            do {
                try await action()
            } catch let failure {
                errors[area] = failure.userMessage
            }
        }
    }
}
