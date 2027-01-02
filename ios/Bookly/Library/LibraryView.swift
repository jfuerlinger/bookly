import SwiftUI

struct LibraryView: View {
    let scan: () -> Void
    let openProfile: () -> Void
    let signOut: (() -> Void)?

    @Environment(LibraryModel.self) private var library
    @Environment(\.helpURL) private var helpURL
    @State private var isAdding = false
    @State private var isShowingHelp = false
    @State private var isScanning = false
    /// Zählt hoch, damit das iPhone beim Erkennen vibriert.
    @State private var recognized = 0
    @State private var path: [Book] = []

    var body: some View {
        @Bindable var library = library

        NavigationStack(path: $path) {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    filters
                    if let error = library.error {
                        ErrorText(error)
                            .padding(.horizontal)
                    }
                    content
                }
                .padding(.bottom)
            }
            .navigationTitle("Bibliothek")
            // Ab iOS 27 wäre der Titel mit einem festen Suchfeld sonst klein
            .navigationBarTitleDisplayMode(.large)
            .navigationDestination(for: Book.self) { BookDetailView(book: $0) }
            .searchable(text: $library.query.search, placement: .visible, prompt: "Titel, Autor, Verlag oder ISBN")
            .autocorrectionDisabled()
            .refreshable { await library.reload() }
            .toolbar { toolbar(sort: $library.query.sort) }
            .task(id: library.query) {
                // Beim Tippen nicht jeden Buchstaben suchen
                if library.books != nil { try? await Task.sleep(for: .milliseconds(250)) }
                if !Task.isCancelled { await library.loadIfNeeded() }
            }
            .onAppear {
                // Nach dem Scannen
                Task { await library.loadIfNeeded() }
            }
            .help(isPresented: $isShowingHelp)
            .sheet(isPresented: $isScanning) {
                BarcodeSearchView { isbn in
                    recognized += 1
                    library.search(isbn: isbn)
                }
            }
            .sensoryFeedback(.success, trigger: recognized)
            .sheet(isPresented: $isAdding) {
                BookFormView(title: "Neues Buch", input: BookInput(), showsISBN: true) { input in
                    let book = try await library.service.add(input)
                    library.setNeedsReload()
                    path.append(book)
                }
            }
        }
    }

    private var filters: some View {
        ScrollView(.horizontal) {
            HStack(spacing: 8) {
                ForEach(BookFilter.allCases) { filter in
                    let isSelected = library.query.filter == filter
                    Button(filter.label) { library.query.filter = filter }
                        .font(.subheadline.weight(.medium))
                        .padding(.horizontal, 14)
                        .frame(minHeight: 44)
                        .foregroundStyle(isSelected ? Color.accentColor : .secondary)
                        .background(isSelected ? Color.primarySoft : .clear, in: .capsule)
                        .buttonStyle(.plain)
                        .accessibilityAddTraits(isSelected ? .isSelected : [])
                }
            }
            .padding(.horizontal)
        }
        .scrollIndicators(.hidden)
    }

    @ViewBuilder private var content: some View {
        if let books = library.books {
            if books.isEmpty {
                empty
            } else {
                Text(library.total == 1 ? "1 Buch" : "\(library.total.formatted(.number.locale(.bookly))) Bücher")
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .padding(.horizontal)
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 104), spacing: 16, alignment: .top)], spacing: 24) {
                    ForEach(books) { book in
                        NavigationLink(value: book) { BookCard(book: book) }
                            .buttonStyle(.plain)
                    }
                }
                .padding(.horizontal)
                if library.hasMore {
                    more
                }
            }
        } else if library.error == nil {
            BooksLoading("Bibliothek wird geladen …")
                .padding(.horizontal)
        } else {
            Button("Noch einmal versuchen") { Task { await library.reload() } }
                .buttonStyle(.bordered)
                .padding(.horizontal)
        }
    }

    /// Lädt beim Hinunterrollen von selbst weiter, nach einem Fehler erst auf Wunsch.
    @ViewBuilder private var more: some View {
        if library.error == nil {
            ProgressView()
                .frame(maxWidth: .infinity)
                .id(library.books?.count)
                .onAppear { Task { await library.loadMore() } }
        } else {
            Button("Mehr anzeigen") { Task { await library.loadMore() } }
                .buttonStyle(.bordered)
                .frame(maxWidth: .infinity)
        }
    }

    @ViewBuilder private var empty: some View {
        if library.query.isDefault {
            ContentUnavailableView {
                Label("Noch keine Bücher", systemImage: "book")
            } description: {
                Text("Scanne den Strichcode auf der Rückseite, den Rest holt \(AppInfo.name) selbst.")
            } actions: {
                Button("Erstes Buch scannen", action: scan)
                    .buttonStyle(.borderedProminent)
            }
        } else {
            ContentUnavailableView {
                Label("Nichts gefunden", systemImage: "magnifyingglass")
            } description: {
                Text("Mit dieser Suche oder diesem Filter gibt es kein Buch.")
            } actions: {
                Button("Zurücksetzen") { library.query = BookQuery(sort: library.query.sort) }
                    .buttonStyle(.bordered)
            }
        }
    }

    @ToolbarContentBuilder private func toolbar(sort: Binding<BookSort>) -> some ToolbarContent {
        ToolbarItem(placement: .topBarLeading) {
            Button("Profil", systemImage: "person.crop.circle", action: openProfile)
        }
        ToolbarItem(placement: .primaryAction) {
            Button("Strichcode suchen", systemImage: "barcode.viewfinder") { isScanning = true }
        }
        ToolbarItem(placement: .primaryAction) {
            Button("Von Hand eintragen", systemImage: "plus") { isAdding = true }
        }
        ToolbarItem(placement: .secondaryAction) {
            Picker("Sortierung", selection: sort) {
                ForEach(BookSort.allCases) { Text($0.label).tag($0) }
            }
            .pickerStyle(.menu)
        }
        if helpURL != nil {
            ToolbarItem(placement: .secondaryAction) {
                Button("Handbuch", systemImage: "questionmark.circle") { isShowingHelp = true }
            }
        }
        if let signOut {
            ToolbarItem(placement: .secondaryAction) {
                Button("Abmelden", systemImage: "rectangle.portrait.and.arrow.right", role: .destructive, action: signOut)
            }
        }
    }
}

private struct BookCard: View {
    let book: Book

    var body: some View {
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
            HStack(spacing: 6) {
                Badge(book.status)
                if let rating = book.rating {
                    SmallStars(value: rating)
                }
            }
            if let name = book.lentTo {
                Badge(lentTo: name)
            }
        }
        .contentShape(.rect)
        .accessibilityElement(children: .combine)
        .accessibilityAddTraits(.isButton)
    }
}
