import AppIntents
import Observation

/// Merkt sich, dass der Scanner aufgehen soll. Das kann vor der Oberfläche oder vor der Anmeldung passieren.
@Observable
final class ScanRequest {
    static let shared = ScanRequest()

    /// Adresse, mit der die Widgets die App öffnen.
    static let url = URL(string: "bookly://scan")!

    private(set) var isPending = false

    func open() {
        isPending = true
    }

    func open(_ url: URL) {
        if url.scheme == Self.url.scheme, url.host() == Self.url.host() { open() }
    }

    func done() {
        isPending = false
    }
}

/// Aktion des Elements im Kontrollzentrum. Das System führt sie in der App aus, daher gehört sie zu beiden Targets.
nonisolated struct OpenScannerIntent: AppIntent {
    static let title: LocalizedStringResource = "Buch scannen"
    static let description = IntentDescription("Öffnet die App direkt mit der Kamera.")
    static let openAppWhenRun = true

    @MainActor func perform() async throws -> some IntentResult {
        ScanRequest.shared.open()
        return .result()
    }
}
