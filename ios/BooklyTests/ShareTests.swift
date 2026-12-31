import Foundation
import Testing
@testable import Bookly

struct ShareTests {
    private static let link = DemoLibrary.sharedLink

    private func model(_ respond: @escaping (URLRequest) throws -> (Int, String)) -> (ShareModel, StubServer) {
        let server = StubServer(respond)
        let session = Session(store: MemoryLoginStore(Sample.login()), transport: server.transport)
        return (ShareModel(service: HTTPLibrary(server: Sample.server, session: session, transport: server.transport)), server)
    }

    @Test func onlyLinksLeaveThePhone() {
        let links = SharedLinks.find(in: [
            "https://amzn.eu/d/0aBcDeF",
            "Schau dir das an: Momo (geheim@example.com) https://amzn.eu/d/0aBcDeF und http://example.com/x",
            "Kein Link",
        ])
        #expect(links.map(\.absoluteString) == ["https://amzn.eu/d/0aBcDeF", "http://example.com/x"])
    }

    @Test func addsTheBook() async throws {
        let (model, server) = model { _ in (201, Sample.book) }

        await model.add([Self.link])

        guard case .added(let book, isNew: true) = model.state else {
            Issue.record("Nicht aufgenommen: \(model.state)")
            return
        }
        #expect(book.title == "Momo")
        let request = try #require(server.requests.first)
        #expect(request.url?.absoluteString == "https://books.example.com/api/library/amazon-link")
        #expect(request.token == "Bearer old")
        #expect(request.bodyText.contains(#""status":"Unread""#))
        #expect(request.bodyText.contains("3596215226"))
    }

    @Test func movesTheBookToTheWishlist() async {
        let model = ShareModel(service: DemoLibrary())
        await model.add([Self.link])
        await model.moveToWishlist()

        guard case .added(let book, isNew: true) = model.state else {
            Issue.record("Nicht aufgenommen: \(model.state)")
            return
        }
        #expect(book.status == .wishlist)
    }

    @Test func serverExplainsWhatIsWrong() async {
        let (model, _) = model { _ in (424, #"{"detail":"Amazon verrät es nicht."}"#) }
        await model.add([Self.link])
        #expect(model.state == .failed("Amazon verrät es nicht."))
    }

    @Test func withoutLinkNothingIsSent() async {
        let (model, server) = model { _ in (201, Sample.book) }
        await model.add([])
        guard case .failed = model.state else {
            Issue.record("Kein Fehler: \(model.state)")
            return
        }
        #expect(server.requests.isEmpty)
    }

    @Test func signedOutUsersLearnWhatToDo() async {
        let unknown = ShareModel(service: nil)
        await unknown.add([Self.link])
        #expect(unknown.state == .failed(ShareModel.signInFirst))

        let (expired, _) = model { request in request.url?.path() == "/token" ? (400, "{}") : (401, "") }
        await expired.add([Self.link])
        #expect(expired.state == .failed(ShareModel.signInFirst))
    }
}
