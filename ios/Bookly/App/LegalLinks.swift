import SwiftUI

/// Seiten des Betreibers, die ohne Anmeldung lesbar sind. Der App Store verlangt sie in der App.
struct LegalLinks: View {
    let server: URL

    var body: some View {
        Link("Datenschutz", destination: server.appending(path: "datenschutz"))
        Link("Nutzungsbedingungen", destination: server.appending(path: "nutzungsbedingungen"))
        Link("Hilfe und Kontakt", destination: server.appending(path: "kontakt"))
    }
}

extension EnvironmentValues {
    /// Der Server, an dem die App angemeldet ist, nil in der Beispielbibliothek.
    @Entry var server: URL?
}
