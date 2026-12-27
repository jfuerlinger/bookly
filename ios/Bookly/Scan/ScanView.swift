import AVFoundation
import SwiftUI
import VisionKit

struct ScanView: View {
    private enum Camera { case off, on, denied, unsupported, failed }

    @Binding var path: [Book]

    @Environment(LibraryModel.self) private var library
    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.openURL) private var openURL
    @Environment(\.helpURL) private var helpURL

    @State private var scans = ScanModel()
    @State private var camera = Camera.off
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
                    cameraArea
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
        .task(id: isVisible && scenePhase == .active) {
            await updateCamera(isActive: isVisible && scenePhase == .active)
        }
        .task(id: flash) {
            guard flash != nil else { return }
            try? await Task.sleep(for: .seconds(1.2))
            if !Task.isCancelled { flash = nil }
        }
    }

    @ViewBuilder private var cameraArea: some View {
        switch camera {
        case .off:
            Color.black
                .frame(height: 260)
        case .on:
            BarcodeCamera(onBarcode: recognize) { camera = .failed }
                .frame(height: 260)
                .overlay {
                    // Sichtbares Zeichen zusätzlich zur Vibration
                    if let flash {
                        ZStack {
                            Rectangle()
                                .strokeBorder(Color.green, lineWidth: 6)
                            Label("ISBN \(flash)", systemImage: "checkmark.circle.fill")
                                .font(.headline)
                                .padding(12)
                                .background(.regularMaterial, in: .capsule)
                        }
                        .transition(.opacity)
                    }
                }
                .animation(.easeOut(duration: 0.15), value: flash)
                .accessibilityLabel("Kamerabild. Halte den Strichcode des Buchs davor.")
        case .denied:
            hint("Kein Zugriff auf die Kamera", "Erlaube Bookly in den Einstellungen, die Kamera zu verwenden.") {
                Button("Einstellungen öffnen") { openURL(URL(string: UIApplication.openSettingsURLString)!) }
                    .buttonStyle(.bordered)
            }
        case .unsupported:
            hint("Kein Scanner auf diesem Gerät", "Tippe die ISBN unten ein.") {}
        case .failed:
            hint("Die Kamera ist gerade nicht verfügbar", "Vielleicht verwendet sie eine andere App.") {
                Button("Noch einmal versuchen") { camera = .on }
                    .buttonStyle(.bordered)
            }
        }
    }

    private func hint(_ title: String, _ text: String, @ViewBuilder action: () -> some View) -> some View {
        ContentUnavailableView {
            Label(title, systemImage: "camera")
        } description: {
            Text(text)
        } actions: {
            action()
        }
        .frame(minHeight: 260)
    }

    private func updateCamera(isActive: Bool) async {
        guard isActive else {
            if camera == .on { camera = .off }
            return
        }
        guard DataScannerViewController.isSupported else {
            camera = .unsupported
            return
        }
        let isAllowed = await AVCaptureDevice.requestAccess(for: .video)
        guard !Task.isCancelled else { return }
        camera = if !isAllowed { .denied } else if DataScannerViewController.isAvailable { .on } else { .failed }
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
                        Label(isNew ? "Aufgenommen" : "War schon da (\(book.status.label))", systemImage: "checkmark.circle")
                            .labelStyle(.inline)
                            .font(.caption)
                            .foregroundStyle(Color.success)
                    }
                }
            }
        case .failed(let message, let canAddManually):
            VStack(alignment: .leading, spacing: 6) {
                Text(entry.isbn)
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
