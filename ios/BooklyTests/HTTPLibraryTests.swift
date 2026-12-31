import Foundation
import Testing
@testable import Bookly

struct HTTPLibraryTests {
    private func make(
        _ login: Login = Sample.login(), _ respond: @escaping (URLRequest) throws -> (Int, String)
    ) -> (library: HTTPLibrary, server: StubServer, session: Session) {
        let server = StubServer(respond)
        let session = Session(store: MemoryLoginStore(login), transport: server.transport)
        return (HTTPLibrary(server: Sample.server, session: session, transport: server.transport), server, session)
    }

    @Test func listSendsQueryAndToken() async throws {
        let (library, server, _) = make { _ in (200, Sample.page) }

        let page = try await library.books(BookQuery(search: "C++ & mehr", filter: .lent, sort: .title), skip: 24, take: 12)

        let request = try #require(server.requests.first)
        #expect(page.items.first?.id == 12)
        #expect(request.token == "Bearer old")
        #expect(request.url?.absoluteString ==
            "https://books.example.com/api/library/books?sort=Title&skip=24&take=12&search=C%2B%2B%20%26%20mehr&lentOnly=true")
    }

    @Test func scanTellsNewFromKnownBooks() async throws {
        let (fresh, server, _) = make { _ in (201, Sample.book) }
        #expect(try await fresh.scan(isbn: "9783522202602", status: .wishlist).isNew)
        #expect(server.requests.first?.bodyText.contains(#""status":"Wishlist""#) == true)

        let (known, _, _) = make { _ in (200, Sample.book) }
        #expect(try await known.scan(isbn: "9783522202602", status: .unread).isNew == false)
    }

    @Test func validationErrorsKeepTheirFields() async {
        let (library, _, _) = make { _ in (400, #"{"errors":{"title":["Bitte einen Titel eingeben."]}}"#) }

        let error = await #expect(throws: LibraryError.self) { try await library.add(BookInput()) }
        #expect(error?.message == "Bitte einen Titel eingeben.")
        #expect(error?.fieldErrors["title"] == ["Bitte einen Titel eingeben."])
    }

    @Test func notFoundShowsDetail() async {
        let (library, _, _) = make { _ in (404, #"{"detail":"Nichts gefunden."}"#) }

        let error = await #expect(throws: LibraryError.self) { try await library.scan(isbn: "1", status: .unread) }
        #expect(error == LibraryError(kind: .notFound, message: "Nichts gefunden."))
    }

    @Test func rejectedTokenIsRenewedOnce() async throws {
        let (library, server, session) = make { request in
            if request.url?.path() == "/token" { return (200, #"{"access_token":"new","expires_in":900}"#) }
            return request.token == "Bearer new" ? (200, Sample.book) : (401, "")
        }

        #expect(try await library.book(id: 12).title == "Momo")
        #expect(server.count(path: "/token") == 1)
        #expect(session.login?.credentials?.accessToken == "new")
    }

    @Test func missingPersonIsNotCalledABook() async {
        let (library, _, _) = make { _ in (404, #"{"title":"Not Found","status":404}"#) }

        let error = await #expect(throws: LibraryError.self) { try await library.person(id: 7) }
        #expect(error == LibraryError(kind: .notFound, message: "Diese Person gibt es nicht (mehr)."))
    }

    @Test func suspendedAccountLearnsTheReason() async {
        let (library, _, session) = make { _ in (403, #"{"detail":"Dieses Konto ist gesperrt."}"#) }

        let error = await #expect(throws: LibraryError.self) { try await library.profile() }
        #expect(error?.message == "Dieses Konto ist gesperrt.")
        #expect(session.login != nil)
    }

    @Test func visibilityIsKeptUnlessChanged() async throws {
        let known = Sample.book.replacing(#""lentOn":null"#, with: #""lentOn":null,"isPublished":true"#)
        let (library, server, _) = make { _ in (200, known) }

        let book = try await library.book(id: 12)
        _ = try await library.update(id: 12, BookInput(book))
        #expect(server.requests.last?.bodyText.contains(#""isPublished":true"#) == true)
    }

    @Test(arguments: [401, 302]) func lostLoginLeadsBackToSignIn(status: Int) async {
        let (library, _, session) = make { request in
            request.url?.path() == "/token" ? (200, #"{"access_token":"new"}"#) : (status, "")
        }

        await #expect(throws: LibraryError.signedOut) { try await library.stats() }
        #expect(session.login == nil)
        #expect(session.notice != nil)
    }

    @Test(arguments: [401, 302]) func refusedCoverDoesNotSignOut(status: Int) async {
        let (library, server, session) = make { _ in (status, "") }

        await #expect(throws: LibraryError.self) { try await library.cover(path: "/covers/12?v=3fa9") }
        #expect(session.login != nil)
        #expect(server.requests.count == 1)
    }

    @Test func outageDoesNotSignOut() async {
        let (library, _, session) = make { _ in (502, "") }

        await #expect(throws: LibraryError.offline) { try await library.stats() }
        #expect(session.login != nil)
    }

    @Test(arguments: ["https://evil.example.com/a.jpg", "//evil.example.com/a.jpg", "http://books.example.com/a.jpg"])
    func coversNeverSendTheTokenElsewhere(path: String) async {
        let (library, server, _) = make { _ in (200, "") }

        await #expect(throws: LibraryError.self) { try await library.cover(path: path) }
        #expect(server.requests.isEmpty)
    }

    @Test func coverKeepsItsVersion() async throws {
        let (library, server, _) = make { _ in (200, "bild") }

        _ = try await library.cover(path: "/covers/12?v=3fa9")
        #expect(server.requests.first?.url?.absoluteString == "https://books.example.com/covers/12?v=3fa9")
    }
}
