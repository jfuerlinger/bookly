import SwiftUI

struct MainView: View {
    enum Page { case library, scan, stats }

    let signOut: (() -> Void)?

    @State private var library: LibraryModel
    @State private var covers: CoverStore
    @State private var page = Page.library
    @State private var scanPath: [Book] = []

    init(service: any LibraryService, signOut: (() -> Void)?) {
        self.signOut = signOut
        _library = State(initialValue: LibraryModel(service: service))
        _covers = State(initialValue: CoverStore(load: service.cover))
    }

    var body: some View {
        TabView(selection: $page) {
            Tab("Bibliothek", systemImage: "books.vertical", value: .library) {
                LibraryView(scan: { page = .scan }, signOut: signOut.map { signOut in
                    {
                        covers.clear()
                        signOut()
                    }
                })
            }
            Tab("Scannen", systemImage: "barcode.viewfinder", value: .scan) {
                ScanView(path: $scanPath)
            }
            Tab("Statistik", systemImage: "chart.bar", value: .stats) {
                StatsView { query in
                    library.query = query
                    page = .library
                }
            }
        }
        // Vom Widget; initial, weil der Tipp die App oft erst startet
        .onChange(of: ScanRequest.shared.isPending, initial: true) { _, isPending in
            guard isPending else { return }
            scanPath = []
            page = .scan
            ScanRequest.shared.done()
        }
        .environment(library)
        .environment(covers)
    }
}
