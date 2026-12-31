import Foundation
import Testing
@testable import Bookly

struct SessionTests {
    /// Ein Server hinter Cloudflare Access mit Managed OAuth.
    private static func access(_ request: URLRequest) -> (Int, String) {
        switch request.url?.path() {
        case "/.well-known/oauth-protected-resource":
            (200, #"{"resource":"https://books.example.com/","authorization_servers":["https://books.example.com"]}"#)
        case "/.well-known/oauth-authorization-server":
            (200, """
                {"issuer":"https://books.example.com","authorization_endpoint":"https://login.example.com/authorize?team=1",\
                "token_endpoint":"https://login.example.com/token","registration_endpoint":"https://login.example.com/register"}
                """)
        case "/register":
            (201, #"{"client_id":"abc"}"#)
        case "/token":
            (200, #"{"access_token":"t1","refresh_token":"r1","token_type":"bearer","expires_in":900}"#)
        default:
            request.token == "Bearer t1" ? (200, Sample.stats) : (401, "")
        }
    }

    private static func query(_ url: URL) -> [String: String] {
        let items = URLComponents(url: url, resolvingAgainstBaseURL: false)?.queryItems ?? []
        return Dictionary(uniqueKeysWithValues: items.map { ($0.name, $0.value ?? "") })
    }

    @Test func signsInWithPKCE() async throws {
        let server = StubServer(Self.access)
        let store = MemoryLoginStore()
        let session = Session(store: store, transport: server.transport)
        var shown: [String: String] = [:]

        try await session.signIn(address: " Books.example.com/ ") { url in
            shown = Self.query(url)
            return URL(string: "\(OAuth.redirectURI)?code=c1&state=\(shown["state"]!)")!
        }

        #expect(shown["team"] == "1")
        #expect(shown["client_id"] == "abc")
        #expect(shown["redirect_uri"] == "io.github.jfuerlinger.bookly:/oauth/callback")
        #expect(shown["code_challenge_method"] == "S256")
        #expect(shown["resource"] == "https://books.example.com/")

        let exchange = try #require(server.requests.first { $0.url?.path() == "/token" }).form
        #expect(exchange["code"] == "c1")
        #expect(PKCE.challenge(for: exchange["code_verifier"]!) == shown["code_challenge"])

        #expect(session.login?.server == Sample.server)
        #expect(store.login?.credentials?.refreshToken == "r1")
    }

    @Test func foreignCallbackIsRejected() async {
        let server = StubServer(Self.access)
        let session = Session(store: MemoryLoginStore(), transport: server.transport)

        await #expect(throws: LibraryError.self) {
            try await session.signIn(address: "books.example.com") { _ in
                URL(string: "\(OAuth.redirectURI)?code=c1&state=fremd")!
            }
        }
        #expect(session.login == nil)
        #expect(server.count(path: "/token") == 0)
    }

    @Test func developmentServerNeedsNoLogin() async throws {
        let session = Session(store: MemoryLoginStore(), transport: StubServer { _ in (200, Sample.stats) }.transport)

        try await session.signIn(address: "http://localhost:5044") { _ in
            Issue.record("Keine Anmeldung nötig")
            throw CancellationError()
        }

        #expect(session.login == Login(server: URL(string: "http://localhost:5044")!))
        #expect(try await session.accessToken() == nil)
    }

    @Test func otherWebsiteIsRecognized() async {
        let session = Session(store: MemoryLoginStore(), transport: StubServer { _ in (200, "<html>") }.transport)

        let error = await #expect(throws: LibraryError.self) {
            try await session.signIn(address: "example.com") { $0 }
        }
        #expect(error?.message == "Unter dieser Adresse antwortet kein Bookly.")
    }

    @Test func simultaneousRequestsRenewOnce() async throws {
        let server = StubServer { _ in (200, #"{"access_token":"new","refresh_token":"r2","expires_in":900}"#) }
        let store = MemoryLoginStore(Sample.login(expiresIn: 5))
        let session = Session(store: store, transport: server.transport)

        async let first = session.accessToken()
        async let second = session.accessToken()
        let tokens = try await [first, second]

        #expect(tokens == ["new", "new"])
        #expect(server.requests.count == 1)
        #expect(server.requests.first?.form["refresh_token"] == "refresh")
        #expect(store.login?.credentials?.refreshToken == "r2")
    }

    @Test func expiredGrantSignsOut() async {
        let server = StubServer { _ in (400, #"{"error":"invalid_grant"}"#) }
        let session = Session(store: MemoryLoginStore(Sample.login(expiresIn: 0)), transport: server.transport)

        await #expect(throws: LibraryError.signedOut) { try await session.accessToken() }
        #expect(session.login == nil)
    }

    /// Die Teilen-Erweiterung läuft neben der App und hat das Token gerade erneuert.
    @Test func loginRenewedElsewhereIsAdopted() async throws {
        let server = StubServer { _ in (400, #"{"error":"invalid_grant"}"#) }
        let store = MemoryLoginStore(Sample.login(expiresIn: 0))
        let session = Session(store: store, transport: server.transport)

        store.login = Sample.login(token: "elsewhere")

        #expect(try await session.accessToken() == "elsewhere")
        #expect(server.requests.isEmpty)
    }

    @Test func loginRenewedElsewhereMeanwhileSurvivesTheRejection() async throws {
        let store = MemoryLoginStore(Sample.login(expiresIn: 0))
        let server = StubServer { _ in
            store.login = Sample.login(token: "elsewhere")
            return (400, #"{"error":"invalid_grant"}"#)
        }
        let session = Session(store: store, transport: server.transport)

        #expect(try await session.accessToken() == "elsewhere")
        #expect(session.login == store.login)
    }

    @Test func outageDuringRenewalKeepsLogin() async {
        let server = StubServer { _ in (503, "") }
        let session = Session(store: MemoryLoginStore(Sample.login(expiresIn: 0)), transport: server.transport)

        await #expect(throws: LibraryError.offline) { try await session.accessToken() }
        #expect(session.login != nil)
    }

    @Test(arguments: [
        ("books.example.com", "https://books.example.com"),
        ("https://Books.Example.com/book/3?x=1", "https://books.example.com"),
        ("http://192.168.1.5:5044", "http://192.168.1.5:5044"),
        ("ftp://example.com", nil),
        ("https://user@example.com", nil),
        ("", nil),
    ] as [(String, String?)])
    func normalizesAddress(input: String, expected: String?) {
        #expect(Session.server(from: input)?.absoluteString == expected)
    }

    /// Beispiel aus RFC 7636, Anhang B.
    @Test func challengeFollowsTheStandard() {
        #expect(PKCE.challenge(for: "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")
            == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM")
    }
}
