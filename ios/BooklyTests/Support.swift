import Foundation
@testable import Bookly

/// Beantwortet Anfragen der Reihe nach und merkt sie sich.
final class StubServer {
    private(set) var requests: [URLRequest] = []
    private let respond: (URLRequest) throws -> (Int, String)

    init(_ respond: @escaping (URLRequest) throws -> (Int, String)) {
        self.respond = respond
    }

    var transport: Transport {
        { request in
            self.requests.append(request)
            await Task.yield()
            let (status, body) = try self.respond(request)
            return (Data(body.utf8), HTTPURLResponse(url: request.url!, statusCode: status, httpVersion: nil, headerFields: nil)!)
        }
    }

    func count(path: String) -> Int { requests.count { $0.url?.path() == path } }
}

final class MemoryLoginStore: LoginStore {
    var login: Login?

    init(_ login: Login? = nil) {
        self.login = login
    }

    func load() -> Login? { login }
    func save(_ login: Login?) { self.login = login }
}

extension URLRequest {
    var token: String? { value(forHTTPHeaderField: "Authorization") }
    var bodyText: String { httpBody.map { String(decoding: $0, as: UTF8.self) } ?? "" }

    var form: [String: String] {
        var components = URLComponents()
        components.percentEncodedQuery = bodyText
        return Dictionary(uniqueKeysWithValues: (components.queryItems ?? []).map { ($0.name, $0.value ?? "") })
    }
}

enum Sample {
    static let server = URL(string: "https://books.example.com")!

    static func login(token: String = "old", expiresIn: TimeInterval = 900) -> Login {
        Login(server: server, credentials: OAuth.Credentials(
            tokenEndpoint: URL(string: "https://login.example.com/token")!, revocationEndpoint: nil,
            clientID: "client", resource: "https://books.example.com/",
            accessToken: token, refreshToken: "refresh", expiresAt: .now.addingTimeInterval(expiresIn)))
    }

    /// So antwortet die API von Bookly.
    static let book = """
        {"id":12,"isbn10":null,"isbn13":"9783522202602","normalizedIsbn":"9783522202602","title":"Momo","subtitle":null,\
        "authors":["Michael Ende"],"publisher":"Thienemann","publishedOn":"2013-01-01","language":"de","pageCount":304,\
        "description":null,"coverSmallUrl":null,"coverMediumUrl":"https://covers.openlibrary.org/b/id/1-M.jpg",\
        "coverLargeUrl":null,"coverPath":"/covers/12?v=3fa9c01b77de","metadataSource":"DNB","status":"Reading","rating":5,\
        "notes":null,"startedOn":"2026-12-24","finishedOn":null,"lentTo":null,"lentOn":null,\
        "createdAtUtc":"2026-12-27T10:15:30.1234567Z","updatedAtUtc":"2026-12-27T10:15:30Z"}
        """

    static let page = #"{"items":[\#(book)],"totalCount":1}"#

    static let stats = """
        {"ownedBooks":1,"unread":0,"reading":1,"finished":0,"wishlist":0,"lent":0,"finishedThisYear":0,\
        "pagesReadThisYear":0,"averageRating":null,"finishedPerMonth":[{"year":2026,"month":12,"count":0}],"topAuthors":[]}
        """
}
