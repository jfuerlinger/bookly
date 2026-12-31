import SwiftUI

struct ScanView: View {
    @Binding var path: [Book]

    @Environment(LibraryModel.self) private var library
    @Environment(\.helpURL) private var helpURL

    @State private var scans = ScanModel()
    @State private var isVisible = false
    @State private var isShowingHelp = false
    @State private var typedISBN = ""
    @State private var flash: String?
    @State private var manualISBN: ManualEntry?

    private struct ManualEntry: Identifiable {
        let id: String
    }

    var body: some View {
        NavigationStack(path: $path) {
            List {
                Section {
                    CameraArea(isVisible: isVisible, typingHint: "Tippe die ISBN unten ein.", flash: flash, onBarcode: recognize)
                        .listRowInsets(EdgeInsets())
                }
                Section {
                    Picker("Aufnehmen in", selection: $scans.target) {
                        Text("Bibliothek").tag(ReadingStatus.unread)
                        Text("Merkliste").tag(ReadingStatus.wishlist)
                    }
                    HStack {
                        TextField("oder ISBN eintippen", text: $typedISBN)
                            .keyboardType(.numbersAndPunctuation)
                            .autocorrectionDisabled()
                            .submitLabel(.done)
                            .onSubmit(addTyped)
                            .accessibilityIdentifier("isbn")
                        Button("Hinzufügen", action: addTyped)
                            .buttonStyle(.borderless)
                            .disabled(typedISBN.trimmingCharacters(in: .whitespaces).isEmpty)
                    }
                }
                if !scans.entries.isEmpty {
                    Section("Gerade gescannt") {
                        ForEach(scans.entries) { entry in
                            ScanRow(entry: entry) { manualISBN = ManualEntry(id: entry.isbn) }
                                .swipeActions {
                                    if case .failed = entry.state {
                                        Button("Entfernen", role: .destructive) { scans.remove(entry) }
                                    }
                                }
                        }
                    }
                }
            }
            .navigationTitle("Scannen")
            // An der Liste, nicht am Stapel: Auch hinter einem geöffneten Buch soll die Kamera aus sein
            .onAppear { isVisible = true }
            .onDisappear { isVisible = false }
            .navigationDestination(for: Book.self) { BookDetailView(book: $0) }
            .toolbar {
                if helpURL != nil {
                    Button("Hilfe zum Scannen", systemImage: "questionmark.circle") { isShowingHelp = true }
                }
            }
            .help(isPresented: $isShowingHelp, chapter: "scannen")
            .sheet(item: $manualISBN) { entry in
                BookFormView(title: "Neues Buch", input: BookInput(isbn: entry.id), showsISBN: true) { input in
                    let book = try await library.service.add(input)
                    scans.resolve(isbn: entry.id, with: book)
                    library.setNeedsReload()
                }
            }
        }
        .sensoryFeedback(.success, trigger: scans.recognized)
        .sensoryFeedback(.error, trigger: scans.failures)
        .task(id: flash) {
            guard flash != nil else { return }
            try? await Task.sleep(for: .seconds(1.2))
            if !Task.isCancelled { flash = nil }
        }
    }

    private func recognize(_ payload: String) {
        guard let isbn = scans.recognize(payload) else { return }
        flash = isbn
        AccessibilityNotification.Announcement("ISBN erkannt").post()
        // Nicht warten, damit gleich das nächste Buch an die Reihe kommt
        Task { await scans.add(isbn, to: library) }
    }

    private func addTyped() {
        let isbn = typedISBN.trimmingCharacters(in: .whitespaces)
        guard !isbn.isEmpty else { return }
        typedISBN = ""
        Task { await scans.add(isbn, to: library) }
    }
}

private struct ScanRow: View {
    let entry: ScanModel.Entry
    let addManually: () -> Void

    var body: some View {
        switch entry.state {
        case .searching:
            HStack(spacing: 12) {
                ProgressView()
                Text("\(entry.isbn) wird gesucht …")
            }
        case .found(let book, let isNew):
            NavigationLink(value: book) {
                HStack(spacing: 12) {
                    CoverView(book: book)
                        .frame(width: 44)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(book.title)
                            .font(.headline)
                            .lineLimit(2)
                        if !book.authors.isEmpty {
                            Text(book.authorText)
                                .font(.subheadline)
                                .foregroundStyle(.secondary)
                                .lineLimit(1)
                        }
                        CopyISBNButton(isbn: entry.isbn)
                            .font(.subheadline)
                        Label(isNew ? "Aufgenommen" : "War schon da (\(book.status.label))", systemImage: "checkmark.circle")
                            .labelStyle(.inline)
                            .font(.caption)
                            .foregroundStyle(Color.success)
                    }
                }
            }
        case .failed(let message, let canAddManually):
            VStack(alignment: .leading, spacing: 6) {
                CopyISBNButton(isbn: entry.isbn)
                    .font(.headline)
                ErrorText(message)
                if canAddManually {
                    Button("Von Hand eintragen", action: addManually)
                        .buttonStyle(.borderless)
                }
            }
        }
    }
}

/// Legt die ISBN beim Antippen in die Zwischenablage.
private struct CopyISBNButton: View {
    let isbn: String

    @State private var copies = 0
    @State private var isCopied = false

    var body: some View {
        Button(action: copy) {
            HStack(spacing: 6) {
                Text(isbn)
                    .monospacedDigit()
                Image(systemName: isCopied ? "checkmark" : "doc.on.doc")
                    .imageScale(.small)
                if isCopied {
                    Text("Kopiert")
                        .foregroundStyle(.secondary)
                }
            }
            .padding(.vertical, 6)
            .contentShape(.rect)
        }
        // Eigener Knopf in der Zeile, sonst würde der Tipp das Buch öffnen
        .buttonStyle(.borderless)
        .accessibilityLabel("ISBN \(isbn) kopieren")
        .accessibilityValue(isCopied ? "Kopiert" : "")
        .sensoryFeedback(.success, trigger: copies)
        .task(id: copies) {
            guard isCopied else { return }
            try? await Task.sleep(for: Self.confirmationTime)
            if !Task.isCancelled { isCopied = false }
        }
    }

    private static var confirmationTime: Duration {
        #if DEBUG
        // Der Simulator der UI-Tests braucht nach einem Tipp oft mehrere Sekunden bis zur Prüfung
        if CommandLine.arguments.contains("-demo") { return .seconds(30) }
        #endif
        return .seconds(2)
    }

    private func copy() {
        UIPasteboard.general.string = isbn
        isCopied = true
        copies += 1
        AccessibilityNotification.Announcement("ISBN kopiert").post()
    }
}
