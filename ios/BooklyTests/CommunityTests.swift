import Foundation
import Testing
@testable import Bookly

/// Die Antworten entsprechen denen der API von Bookly.
struct CommunityTests {
    private func make(_ respond: @escaping (URLRequest) throws -> (Int, String)) -> (library: HTTPLibrary, server: StubServer) {
        let server = StubServer(respond)
        let session = Session(store: MemoryLoginStore(Sample.login()), transport: server.transport)
        return (HTTPLibrary(server: Sample.server, session: session, transport: server.transport), server)
    }

    private static let message = #"{"id":5,"fromMe":false,"text":"Hallo","sentAtUtc":"2026-12-27T10:15:30.1234567Z","readAtUtc":null}"#
    private static let sharedBook = """
        {"id":3,"title":"Momo","subtitle":null,"authors":["Michael Ende"],"isbn":"9783522202602","publisher":null,\
        "publishedOn":"2013-01-01","language":"de","pageCount":304,"description":null,"coverPath":"/covers/3?v=1",\
        "isLent":true,"ownerId":7,"ownerName":"Anna","distanceKm":3}
        """

    @Test func profileIsRead() async throws {
        let (library, _) = make { _ in (200, """
            {"id":1,"name":"Lena","location":{"place":"Linz","latitude":48.31,"longitude":14.29},"unreadMessages":2,\
            "friendRequests":1,"isOperator":false,"openReports":0}
            """) }

        let model = CommunityModel(service: library)
        await model.refresh()
        #expect(model.profile?.location?.text == "Linz")
        #expect(model.waiting == 3)
    }

    @Test func nearbySendsRadiusAndSearch() async throws {
        let (library, server) = make { _ in (200, #"{"items":[\#(Self.sharedBook)],"totalCount":1}"#) }

        let page = try await library.nearby(" Ende ", radiusKm: 50, skip: 24)
        #expect(page.items.first?.ownerName == "Anna")
        #expect(page.items.first?.publishedOn?.publishedText == "2013")
        #expect(server.requests.first?.url?.absoluteString ==
            "https://books.example.com/api/library/nearby?radiusKm=50&search=Ende&skip=24")
    }

    @Test func recommendationsCarryTheirReason() async throws {
        let (library, server) = make { _ in
            (200, #"{"items":[{"book":\#(Self.sharedBook),"reason":"Fantasy, wie „Krabat“"}],"totalCount":1}"#)
        }

        let page = try await library.recommendations(radiusKm: 10, skip: 0)
        #expect(page.items.first?.title == "Momo")
        #expect(page.items.first?.reason == "Fantasy, wie „Krabat“")
        #expect(server.requests.first?.url?.absoluteString ==
            "https://books.example.com/api/library/recommendations?radiusKm=10&skip=0")
    }

    @Test func unknownGenresAreLeftOut() {
        #expect(Genre.text(["Children", "SomethingNew", "Fantasy"]) == "Kinderbücher, Fantasy")
        #expect(Genre.text(["SomethingNew"]) == nil)
        #expect(Genre.text(nil) == nil)
    }

    @Test func peopleAndChatsAreRead() async throws {
        let (library, server) = make { request in
            switch request.url?.path() {
            case "/api/library/friends":
                (200, #"[{"id":7,"name":"Anna","relationship":"RequestReceived","distanceKm":null,"publishedBooks":2}]"#)
            case "/api/library/chats":
                (200, #"[{"personId":7,"personName":"Anna","lastMessage":\#(Self.message),"unreadCount":1}]"#)
            case "/api/library/reports":
                (200, #"[{"id":1,"personId":7,"personName":"Max","isSuspended":false,"reportedBy":null,"reason":"Spam","text":null,"messages":null,"createdAtUtc":"2026-12-27T10:15:30Z"}]"#)
            default:
                (200, #"{"id":1}"#)
            }
        }

        #expect(try await library.friends().first?.relationship == .requestReceived)
        #expect(try await library.conversations().first?.lastMessage.text == "Hallo")
        #expect(try await library.reports().first?.reason == .spam)
        try await library.report(id: 7, reason: .harassment, text: "")
        #expect(server.requests.last?.httpMethod == "POST")
        #expect(server.requests.last?.bodyText.contains(#""reason":"Harassment""#) == true)
    }

    @Test func chatMarksNewMessagesAsRead() async {
        let community = CommunityModel(service: DemoLibrary())
        await community.refresh()
        #expect(community.waiting == 2)

        let chat = ChatModel(personId: 2, community: community)
        await chat.refresh()
        #expect(chat.messages.map(\.id) == [1, 2, 3, 4])
        #expect(!chat.hasOlder)
        #expect(community.profile?.unreadMessages == 0)

        #expect(await chat.send("  Bis dann!  "))
        #expect(chat.messages.last?.text == "Bis dann!")
        #expect(await chat.send("   ") == false)
        await chat.refresh()
        #expect(chat.messages.count == 5)
    }

    @Test func chatEndsWhenThePersonIsGone() async throws {
        let service = DemoLibrary()
        let chat = ChatModel(personId: 2, community: CommunityModel(service: service))
        await chat.refresh()
        try await service.block(id: 2)

        await chat.refresh()
        #expect(chat.isGone)
        #expect(chat.error != nil)
        #expect(try await service.nearby("", radiusKm: 250, skip: 0).items.allSatisfy { $0.ownerId != 2 })
    }

    @Test func sharedBooksLoadFurtherPages() async {
        let book = { (id: Int) in
            SharedBook(id: id, title: "Band \(id)", authors: [], isLent: false, ownerId: 7, ownerName: "Anna")
        }
        let model = SharedBooksModel()
        await model.show { skip in Page(items: (skip..<min(skip + 2, 3)).map(book), totalCount: 3) }
        #expect(model.hasMore)
        await model.loadMore()
        #expect(model.books?.map(\.id) == [0, 1, 2])
        #expect(!model.hasMore)
    }
}
