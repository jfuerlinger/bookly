import SwiftUI

/// Formular zum Anlegen und Bearbeiten.
struct BookFormView: View {
    let title: String
    let showsISBN: Bool
    let save: (BookInput) async throws -> Void

    @Environment(\.dismiss) private var dismiss
    @State private var input: BookInput
    @State private var authors: String
    @State private var error: LibraryError?
    @State private var isBusy = false

    init(title: String, input: BookInput, showsISBN: Bool, save: @escaping (BookInput) async throws -> Void) {
        self.title = title
        self.showsISBN = showsISBN
        self.save = save
        _input = State(initialValue: input)
        _authors = State(initialValue: input.authors.joined(separator: "; "))
    }

    var body: some View {
        NavigationStack {
            Form {
                if let error {
                    ErrorText(error.message)
                }
                Section {
                    field("Titel", text: $input.title, error: "title")
                    field("Untertitel", text: $input.subtitle.orEmpty, error: "subtitle")
                    field("Autoren", text: $authors, error: "authors")
                        .textContentType(.name)
                } footer: {
                    Text("Mehrere Autoren mit Strichpunkt trennen.")
                }
                Section {
                    if showsISBN {
                        field("ISBN (falls vorhanden)", text: $input.isbn.orEmpty, error: "isbn")
                            .keyboardType(.numbersAndPunctuation)
                    }
                    Picker("Status", selection: $input.status) {
                        ForEach(ReadingStatus.allCases) { Text($0.label).tag($0) }
                    }
                    VStack(alignment: .leading) {
                        TextField("Seiten", value: $input.pageCount, format: .number.grouping(.never))
                            .keyboardType(.numberPad)
                        fieldError("pageCount")
                    }
                }
                Section {
                    field("Verlag", text: $input.publisher.orEmpty, error: "publisher")
                    OptionalDayPicker(label: "Erschienen am", day: $input.publishedOn)
                    field("Sprache, z. B. de", text: $input.language.orEmpty, error: "language")
                        .textInputAutocapitalization(.never)
                }
                Section {
                    OptionalDayPicker(label: "Begonnen am", day: $input.startedOn)
                    OptionalDayPicker(label: "Beendet am", day: $input.finishedOn)
                    fieldError("finishedOn")
                }
                Section("Beschreibung") {
                    TextField("Beschreibung", text: $input.description.orEmpty, axis: .vertical)
                        .lineLimit(4...)
                    fieldError("description")
                }
            }
            .disabled(isBusy)
            .navigationTitle(title)
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Abbrechen") { dismiss() }
                }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Speichern", action: submit)
                        .disabled(isBusy || input.title.trimmingCharacters(in: .whitespaces).isEmpty)
                }
            }
        }
        .interactiveDismissDisabled(isBusy)
    }

    private func field(_ label: String, text: Binding<String>, error name: String) -> some View {
        VStack(alignment: .leading) {
            TextField(label, text: text)
            fieldError(name)
        }
    }

    @ViewBuilder private func fieldError(_ name: String) -> some View {
        if let message = error?.fieldErrors[name]?.first {
            Text(message)
                .font(.caption)
                .foregroundStyle(Color.failure)
        }
    }

    private func submit() {
        input.authors = authors.split(separator: ";")
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .filter { !$0.isEmpty }
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                try await save(input)
                dismiss()
            } catch let failure {
                error = failure as? LibraryError
                    ?? failure.userMessage.map { LibraryError(kind: .rejected, message: $0) }
            }
        }
    }
}

private struct OptionalDayPicker: View {
    let label: String
    @Binding var day: Day?

    var body: some View {
        Toggle(label, isOn: Binding(get: { day != nil }, set: { day = $0 ? Day(.now) : nil }))
        if let current = day {
            DatePicker(
                label, selection: Binding(get: { current.date }, set: { day = Day($0) }), displayedComponents: .date)
                .labelsHidden()
        }
    }
}

private extension Binding where Value == String? {
    /// Leerer Text heißt "keine Angabe".
    var orEmpty: Binding<String> {
        Binding<String>(get: { wrappedValue ?? "" }, set: { wrappedValue = $0.isEmpty ? nil : $0 })
    }
}
