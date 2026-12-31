import SwiftUI

struct MainView: View {
    enum Page { case library, discover, scan, messages, stats }

    let signOut: (() -> Void)?

    @State private var library: LibraryModel
    @State private var community: CommunityModel
    @State private var covers: CoverStore
    @State private var page = Page.library
    @State private var scanPath: [Book] = []
    @State private var isShowingProfile = false
    @Environment(\.scenePhase) private var scenePhase

    init(service: any LibraryService & CommunityService, signOut: (() -> Void)?) {
        let covers = CoverStore(load: service.cover)
        self.signOut = signOut.map { signOut in
            {
                covers.clear()
                signOut()
            }
        }
        _library = State(initialValue: LibraryModel(service: service))
        _community = State(initialValue: CommunityModel(service: service))
        _covers = State(initialValue: covers)
    }

    var body: some View {
        TabView(selection: $page) {
            Tab("Bibliothek", systemImage: "books.vertical", value: .library) {
                LibraryView(scan: { page = .scan }, openProfile: { isShowingProfile = true }, signOut: signOut)
            }
            Tab("Entdecken", systemImage: "safari", value: .discover) {
                DiscoverView { isShowingProfile = true }
            }
            Tab("Scannen", systemImage: "barcode.viewfinder", value: .scan) {
                ScanView(path: $scanPath)
            }
            Tab("Nachrichten", systemImage: "bubble.left.and.bubble.right", value: .messages) {
                MessagesView()
            }
            .badge(community.waiting)
            Tab("Statistik", systemImage: "chart.bar", value: .stats) {
                StatsView { query in
                    library.query = query
                    page = .library
                }
            }
        }
        .sheet(isPresented: $isShowingProfile) {
            ProfileView(signOut: signOut)
        }
        // Neue Nachrichten, solange die App offen ist
        .task(id: scenePhase) {
            // Aus dem Teilen-Menü einer anderen App kann inzwischen ein Buch dazugekommen sein
            if scenePhase == .active { await library.refreshIfChanged() }
            while scenePhase == .active, !Task.isCancelled {
                await community.refresh()
                try? await Task.sleep(for: .seconds(20))
            }
        }
        // Vom Widget; initial, weil der Tipp die App oft erst startet
        .onChange(of: ScanRequest.shared.isPending, initial: true) { _, isPending in
            guard isPending else { return }
            isShowingProfile = false
            scanPath = []
            page = .scan
            ScanRequest.shared.done()
        }
        .environment(library)
        .environment(community)
        .environment(covers)
    }
}
