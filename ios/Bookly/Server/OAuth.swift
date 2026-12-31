import CryptoKit
import Foundation

/// Anmeldung nach OAuth 2.0 mit PKCE, wie sie "Managed OAuth" von Cloudflare Access anbietet.
/// Die Adressen kommen vom Server (RFC 9728 und 8414), die App registriert sich selbst (RFC 7591).
struct OAuth {
    static let callbackScheme = "io.github.jfuerlinger.bookly"
    /// Muss genau so in der Access-Anwendung erlaubt sein.
    static let redirectURI = "\(callbackScheme):/oauth/callback"

    struct Credentials: Codable, Equatable {
        var tokenEndpoint: URL
        var revocationEndpoint: URL?
        var clientID: String
        var resource: String
        var accessToken: String
        var refreshToken: String?
        var expiresAt: Date
    }

    /// Der Anmeldedienst hat abgelehnt. Netzfehler kommen dagegen als `LibraryError.offline`.
    nonisolated struct Rejected: Error {
        var code: String?
    }

    let transport: Transport

    /// `browser` zeigt die Anmeldeseite und liefert die Adresse, auf die sie zurückleitet.
    func signIn(to server: URL, browser: (URL) async throws -> URL) async throws -> Credentials {
        let resource = try? await get(ProtectedResource.self, at: Self.wellKnown("oauth-protected-resource", for: server))
        let issuer = resource?.authorizationServers?.first ?? server
        guard let metadata = try? await get(Metadata.self, at: Self.wellKnown("oauth-authorization-server", for: issuer)),
              metadata.isSecure, let registrationEndpoint = metadata.registrationEndpoint
        else {
            throw LibraryError(kind: .rejected, message: "Dieser Server erlaubt keine Anmeldung aus der App.")
        }
        let resourceName = resource?.resource ?? server.absoluteString

        let clientID = try await register(at: registrationEndpoint, resource: resourceName)
        let pkce = PKCE()
        let state = PKCE.randomText()
        let callback = try await browser(Self.authorizationURL(
            endpoint: metadata.authorizationEndpoint, clientID: clientID, challenge: pkce.challenge,
            state: state, resource: resourceName))
        let code = try Self.code(from: callback, state: state)

        let tokens = try await tokens(from: metadata.tokenEndpoint, [
            "grant_type": "authorization_code",
            "code": code,
            "redirect_uri": Self.redirectURI,
            "client_id": clientID,
            "code_verifier": pkce.verifier,
            "resource": resourceName,
        ])
        return Credentials(
            tokenEndpoint: metadata.tokenEndpoint, revocationEndpoint: metadata.revocationEndpoint,
            clientID: clientID, resource: resourceName,
            accessToken: tokens.accessToken, refreshToken: tokens.refreshToken, expiresAt: tokens.expiresAt)
    }

    func refresh(_ credentials: Credentials) async throws -> Credentials {
        guard let refreshToken = credentials.refreshToken else { throw Rejected() }
        let tokens = try await tokens(from: credentials.tokenEndpoint, [
            "grant_type": "refresh_token",
            "refresh_token": refreshToken,
            "client_id": credentials.clientID,
            "resource": credentials.resource,
        ])
        var renewed = credentials
        renewed.accessToken = tokens.accessToken
        renewed.refreshToken = tokens.refreshToken ?? refreshToken
        renewed.expiresAt = tokens.expiresAt
        return renewed
    }

    func revoke(_ credentials: Credentials) async {
        guard let endpoint = credentials.revocationEndpoint else { return }
        _ = try? await transport(Self.form(endpoint, [
            "token": credentials.refreshToken ?? credentials.accessToken,
            "client_id": credentials.clientID,
        ]))
    }

    // MARK: - Bausteine

    static func authorizationURL(
        endpoint: URL, clientID: String, challenge: String, state: String, resource: String
    ) -> URL {
        endpoint.appending(queryItems: [
            URLQueryItem(name: "response_type", value: "code"),
            URLQueryItem(name: "client_id", value: clientID),
            URLQueryItem(name: "redirect_uri", value: redirectURI),
            URLQueryItem(name: "code_challenge", value: challenge),
            URLQueryItem(name: "code_challenge_method", value: "S256"),
            URLQueryItem(name: "state", value: state),
            URLQueryItem(name: "resource", value: resource),
        ])
    }

    static func code(from callback: URL, state: String) throws -> String {
        let items = URLComponents(url: callback, resolvingAgainstBaseURL: false)?.queryItems ?? []
        func value(_ name: String) -> String? { items.first { $0.name == name }?.value }

        guard value("state") == state else { throw Rejected(code: "state_mismatch") }
        guard let code = value("code"), value("error") == nil else { throw Rejected(code: value("error")) }
        return code
    }

    static func wellKnown(_ name: String, for issuer: URL) -> URL {
        var components = URLComponents(url: issuer, resolvingAgainstBaseURL: true)!
        let path = components.path == "/" ? "" : components.path
        components.path = "/.well-known/\(name)\(path)"
        return components.url!
    }

    static func form(_ url: URL, _ fields: [String: String]) -> URLRequest {
        let unreserved = CharacterSet(charactersIn: "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~")
        func encoded(_ text: String) -> String { text.addingPercentEncoding(withAllowedCharacters: unreserved)! }

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
        request.httpBody = Data(
            fields.sorted { $0.key < $1.key }.map { "\(encoded($0.key))=\(encoded($0.value))" }.joined(separator: "&").utf8)
        return request
    }

    private func register(at endpoint: URL, resource: String) async throws -> String {
        struct Registration: Encodable {
            var clientName = "\(AppInfo.name) für iOS"
            var redirectUris = [OAuth.redirectURI]
            var grantTypes = ["authorization_code", "refresh_token"]
            var responseTypes = ["code"]
            var tokenEndpointAuthMethod = "none"
            var resource: String
        }
        struct Registered: Decodable {
            var clientId: String
        }
        let encoder = JSONEncoder()
        encoder.keyEncodingStrategy = .convertToSnakeCase

        var request = URLRequest(url: endpoint)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.httpBody = try encoder.encode(Registration(resource: resource))
        return try await answer(Registered.self, to: request).clientId
    }

    private func tokens(from endpoint: URL, _ fields: [String: String]) async throws -> Tokens {
        try await answer(Tokens.self, to: Self.form(endpoint, fields))
    }

    private func get<T: Decodable>(_ type: T.Type, at url: URL) async throws -> T {
        try await answer(type, to: URLRequest(url: url))
    }

    private func answer<T: Decodable>(_ type: T.Type, to request: URLRequest) async throws -> T {
        let decoder = JSONDecoder()
        decoder.keyDecodingStrategy = .convertFromSnakeCase

        let (data, response) = try await transport(request)
        // Eine Störung beim Anmeldedienst darf niemanden abmelden
        if response.statusCode >= 500 || response.statusCode == 429 { throw LibraryError.offline }
        guard (200..<300).contains(response.statusCode) else {
            throw Rejected(code: (try? decoder.decode(Failure.self, from: data))?.error)
        }
        do {
            return try decoder.decode(type, from: data)
        } catch {
            throw Rejected(code: "invalid_response")
        }
    }

    private struct Failure: Decodable {
        var error: String?
    }

    private struct ProtectedResource: Decodable {
        var resource: String?
        var authorizationServers: [URL]?
    }

    private struct Metadata: Decodable {
        var authorizationEndpoint: URL
        var tokenEndpoint: URL
        var registrationEndpoint: URL?
        var revocationEndpoint: URL?

        var isSecure: Bool {
            [authorizationEndpoint, tokenEndpoint, registrationEndpoint, revocationEndpoint]
                .allSatisfy { $0 == nil || $0?.scheme == "https" }
        }
    }

    private struct Tokens: Decodable {
        var accessToken: String
        var refreshToken: String?
        var expiresIn: Double?

        var expiresAt: Date { .now.addingTimeInterval(expiresIn ?? 300) }
    }
}

struct PKCE {
    let verifier: String
    let challenge: String

    init() {
        // Cloudflare lehnt Werte ab, die mit einem Sonderzeichen beginnen
        var verifier: String
        var challenge: String
        repeat {
            verifier = Self.randomText()
            challenge = Self.challenge(for: verifier)
        } while challenge.hasPrefix("-") || challenge.hasPrefix("_")
        self.verifier = verifier
        self.challenge = challenge
    }

    static func challenge(for verifier: String) -> String {
        Data(SHA256.hash(data: Data(verifier.utf8))).base64URL
    }

    /// 256 Bit aus dem Zufallsgenerator des Systems.
    static func randomText() -> String {
        Data((0..<32).map { _ in UInt8.random(in: .min ... .max) }).base64URL
    }
}

private extension Data {
    var base64URL: String {
        base64EncodedString().replacing("+", with: "-").replacing("/", with: "_").replacing("=", with: "")
    }
}
