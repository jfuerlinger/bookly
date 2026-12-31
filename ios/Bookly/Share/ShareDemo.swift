#if DEBUG
import SwiftUI

/// Startargument `-share`: die Ansicht der Teilen-Erweiterung mit der Beispielbibliothek.
struct ShareDemo: View {
    @State private var model = ShareModel(service: DemoLibrary())

    var body: some View {
        ShareView(model: model, close: {})
            .task { await model.add([DemoLibrary.sharedLink]) }
    }
}

/// Startargument `-share-sheet`: öffnet das echte Teilen-Menü. Angemeldet ist man bei einem Server, den es nicht gibt.
/// Meldet die Erweiterung ihn als nicht erreichbar, hat sie die Anmeldung der App gefunden.
struct ShareSheetDemo: View {
    var body: some View {
        VStack(spacing: 40) {
            ShareLink("Teilen", item: DemoLibrary.sharedLink)
            Button("Anmelden") { KeychainLoginStore().save(Login(server: URL(string: "http://localhost:9")!)) }
            Button("Abmelden") { KeychainLoginStore().save(nil) }
        }
    }
}
#endif
