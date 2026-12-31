import Foundation
import Observation

/// Wer ist wo angemeldet? Hält das Token frisch.
@Observable
final class Session {
    private(set) var login: Login?
    /// Warum die App wieder bei der Anmeldung steht.
    private(set) var notice: String?

    @ObservationIgnored private let store: any LoginStore
    @ObservationIgnored private let transport: Transport
    @ObservationIgnored private var renewal: Task<String, any Error>?

    init(store: any LoginStore = KeychainLoginStore(), transport: @escaping Transport = Network.transport) {
        self.store = store
        self.transport = transport
        login = store.load()
    }

    func signIn(address: String, browser: (URL) async throws -> URL) async throws {
        notice = nil
        guard let server = Self.server(from: address) else {
            throw LibraryError(kind: .rejected, message: "Das ist keine gültige Adresse.")
        }

        // Ein Entwicklungsserver ohne Anmeldung antwortet gleich mit Daten
        if try await isLibrary(server, token: nil) {
            use(Login(server: server))
            return
        }

        do {
            let credentials = try await OAuth(transport: transport).signIn(to: server, browser: browser)
            guard try await isLibrary(server, token: credentials.accessToken) else {
                throw LibraryError(kind: .rejected, message: "Dieses Konto hat keinen Zugang zur Bibliothek.")
            }
            use(Login(server: server, credentials: credentials))
        } catch is OAuth.Rejected {
            throw LibraryError(kind: .rejected, message: "Die Anmeldung wurde abgelehnt. Bitte noch einmal versuchen.")
        }
    }

    func signOut() {
        let credentials = login?.credentials
        use(nil)
        if let credentials {
            Task { await OAuth(transport: transport).revoke(credentials) }
        }
    }

    /// Die Anmeldung gilt nicht mehr.
    func expire() {
        guard login != nil else { return }
        use(nil)
        notice = "Deine Anmeldung ist abgelaufen. Bitte melde dich neu an."
    }

    /// Liefert ein gültiges Token, nil bei einem Server ohne Anmeldung.
    /// - Parameter rejected: ein Token, das der Server trotz Gültigkeit abgelehnt hat.
    func accessToken(replacing rejected: String? = nil) async throws -> String? {
        guard let login else { throw LibraryError.signedOut }
        guard let credentials = login.credentials else { return nil }

        if credentials.accessToken != rejected, credentials.expiresAt.timeIntervalSinceNow > 30 {
            return credentials.accessToken
        }

        // Mehrere Anfragen gleichzeitig dürfen das Refresh-Token nur einmal verwenden
        if let renewal { return try await renewal.value }
        let task = Task { try await renew(credentials) }
        renewal = task
        defer { renewal = nil }
        return try await task.value
    }

    /// Die App und die Teilen-Erweiterung verwenden dieselbe Anmeldung. Hat die andere sie inzwischen erneuert,
    /// ist das eigene Refresh-Token verbraucht und nur noch das gespeicherte gilt.
    private func adoptStored(insteadOf credentials: OAuth.Credentials) -> OAuth.Credentials? {
        guard let stored = store.load(), stored.server == login?.server,
              let newer = stored.credentials, newer != credentials
        else { return nil }
        login = stored
        return newer
    }

    private func renew(_ outdated: OAuth.Credentials) async throws -> String {
        var credentials = outdated
        if let newer = adoptStored(insteadOf: outdated) {
            if newer.expiresAt.timeIntervalSinceNow > 30 { return newer.accessToken }
            credentials = newer
        }
        do {
            let renewed = try await OAuth(transport: transport).refresh(credentials)
            // Inzwischen abgemeldet?
            guard var current = login, current.credentials == credentials else { throw LibraryError.signedOut }
            current.credentials = renewed
            use(current)
            return renewed.accessToken
        } catch is OAuth.Rejected {
            if let newer = adoptStored(insteadOf: credentials) { return newer.accessToken }
            expire()
            throw LibraryError.signedOut
        }
    }

    private func use(_ login: Login?) {
        self.login = login
        store.save(login)
    }

    /// false, wenn erst eine Anmeldung nötig ist.
    private func isLibrary(_ server: URL, token: String?) async throws -> Bool {
        let request = URLRequest(url: server.appending(path: "api/library/stats")).authorized(with: token)
        let (data, response) = try await transport(request)
        if response.needsLogin || response.statusCode == 403 { return false }
        if (502...504).contains(response.statusCode) { throw LibraryError.offline }
        guard response.statusCode == 200, (try? JSON.decoder.decode(LibraryStats.self, from: data)) != nil else {
            throw LibraryError(kind: .rejected, message: "Unter dieser Adresse antwortet kein Bookly.")
        }
        return true
    }

    /// Ergänzt "https://" und lässt Pfad und Ähnliches weg. Unverschlüsselt geht nur, wer "http://" selbst eintippt;
    /// außerhalb des lokalen Netzes verhindert das iOS.
    static func server(from address: String) -> URL? {
        let text = address.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let components = URLComponents(string: text.contains("://") ? text : "https://\(text)"),
              let scheme = components.scheme?.lowercased(), ["http", "https"].contains(scheme),
              let host = components.host, !host.isEmpty, components.user == nil
        else { return nil }

        var server = URLComponents()
        server.scheme = scheme
        server.host = host.lowercased()
        server.port = components.port
        return server.url
    }
}
