import SwiftUI

struct BookDetailView: View {
    @Environment(LibraryModel.self) private var library
    @Environment(\.dismiss) private var dismiss

    @State private var book: Book
    @State private var notes: String
    @State private var lendTo = ""
    @State private var error: String?
    @State private var isBusy = false
    @State private var isEditing = false
    @State private var isConfirmingDelete = false

    init(book: Book) {
        _book = State(initialValue: book)
        _notes = State(initialValue: book.notes ?? "")
    }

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
            reading
            lending
            visibility
            notesSection
            if let description = book.description {
                Section("Über das Buch") { Text(description) }
            }
            facts
            Section {
                Button("Buch löschen", role: .destructive) { isConfirmingDelete = true }
                    .confirmationDialog("Dieses Buch löschen?", isPresented: $isConfirmingDelete, titleVisibility: .visible) {
                        Button("Löschen", role: .destructive, action: delete)
                    } message: {
                        Text("Notizen und Bewertung gehen dabei verloren.")
                    }
            }
        }
        .disabled(isBusy)
        .navigationTitle(book.title)
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            Button("Bearbeiten") { isEditing = true }
                .disabled(isBusy)
        }
        .sheet(isPresented: $isEditing) {
            BookFormView(title: "Bearbeiten", input: BookInput(book), showsISBN: false) { input in
                show(try await library.service.update(id: book.id, input))
            }
        }
        .task { await refresh() }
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
            StarRating(value: book.rating) { rating in save { $0.rating = rating } }
            Text(StarRating.meaning(book.rating))
                .font(.subheadline)
                .foregroundStyle(.secondary)
                .accessibilityHidden(true)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 8)
    }

    private var reading: some View {
        Section {
            Picker("Lesestatus", selection: Binding(get: { book.status }, set: { status in save { $0.status = status } })) {
                ForEach(ReadingStatus.allCases) { Text($0.label).tag($0) }
            }
            .accessibilityIdentifier("status")
            if let period = book.readingPeriod {
                Text(period)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private var lending: some View {
        Section("Verleih") {
            if let name = book.lentTo {
                Text("Verliehen an **\(name)**\(book.lentOn.map { " seit \($0.longText)" } ?? "")")
                Button("Ist wieder da", systemImage: "arrow.uturn.backward") {
                    save {
                        $0.lentTo = nil
                        $0.lentOn = nil
                    }
                }
            } else {
                TextField("Verleihen an", text: $lendTo)
                    .textContentType(.name)
                    .submitLabel(.done)
                    .onSubmit(lend)
                Button("Verleihen", systemImage: "person.2", action: lend)
                    .disabled(lendTo.trimmingCharacters(in: .whitespaces).isEmpty)
            }
        }
    }

    private var visibility: some View {
        Section {
            Toggle("Veröffentlicht", isOn: Binding(
                get: { book.isPublished ?? false }, set: { isPublished in save { $0.isPublished = isPublished } }))
        } header: {
            Text("Sichtbarkeit")
        } footer: {
            if book.isPublished != true {
                Text("Nur du siehst dieses Buch.")
            } else if book.status == .wishlist {
                Text("Das Buch ist noch auf der Merkliste. Andere sehen es erst, wenn du es hast.")
            } else {
                Text("Andere sehen das Buch, aber nie Notizen, Bewertung oder an wen es verliehen ist.")
            }
        }
    }

    private var notesSection: some View {
        Section("Notizen") {
            TextField("Was soll in Erinnerung bleiben?", text: $notes, axis: .vertical)
                .lineLimit(3...)
            if notes != book.notes ?? "" {
                Button("Notizen speichern") {
                    // Der Server schneidet Leerraum am Rand ebenfalls ab
                    notes = notes.trimmingCharacters(in: .whitespacesAndNewlines)
                    save { $0.notes = notes }
                }
            }
        }
    }

    private var facts: some View {
        Section("Details") {
            let facts: [(name: String, value: String?)] = [
                ("Genres", Genre.text(book.genres)),
                ("ISBN", book.normalizedIsbn),
                ("Seiten", book.pageCount?.formatted(.number.locale(.bookly))),
                ("Verlag", book.publisher),
                ("Erschienen", book.publishedText),
                ("Sprache", book.language),
                ("Aufgenommen", Day(book.createdAtUtc).longText),
                ("Quelle", book.sourceText),
            ]
            ForEach(facts.filter { $0.value != nil }, id: \.name) { fact in
                LabeledContent(fact.name, value: fact.value ?? "")
                    .textSelection(.enabled)
            }
        }
    }

    // MARK: - Aktionen

    /// Beim Speichern werden alle Felder ersetzt, daher zuerst den neuesten Stand holen.
    private func refresh() async {
        do {
            show(try await library.service.book(id: book.id))
        } catch let failure as LibraryError where failure.kind == .notFound {
            library.remove(id: book.id)
            dismiss()
        } catch let failure {
            error = failure.userMessage
        }
    }

    private func save(_ change: (inout BookInput) -> Void) {
        guard !isBusy else { return }
        var input = BookInput(book)
        change(&input)
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                show(try await library.service.update(id: book.id, input))
                error = nil
            } catch let failure {
                error = failure.userMessage
            }
        }
    }

    private func lend() {
        let name = lendTo.trimmingCharacters(in: .whitespaces)
        guard !name.isEmpty else { return }
        lendTo = ""
        save {
            $0.lentTo = name
            $0.lentOn = nil
        }
    }

    private func delete() {
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                try await library.service.delete(id: book.id)
            } catch let failure as LibraryError where failure.kind == .notFound {
                // Schon anderswo gelöscht
            } catch let failure {
                error = failure.userMessage
                return
            }
            library.remove(id: book.id)
            dismiss()
        }
    }

    private func show(_ newBook: Book) {
        // Angefangene Notizen nicht überschreiben
        if notes == book.notes ?? "" { notes = newBook.notes ?? "" }
        book = newBook
        library.update(newBook)
    }
}
