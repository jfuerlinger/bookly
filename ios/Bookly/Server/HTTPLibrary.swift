import Foundation

/// Die Bibliothek am Server, erreichbar über `/api/library`.
final class HTTPLibrary: LibraryService {
    private let server: URL
    private let session: Session
    private let transport: Transport

    init(server: URL, session: Session, transport: @escaping Transport) {
        self.server = server
        self.session = session
        self.transport = transport
    }

    func books(_ query: BookQuery, skip: Int, take: Int) async throws -> BookPage {
        var items = [
            URLQueryItem(name: "sort", value: query.sort.rawValue),
            URLQueryItem(name: "skip", value: String(skip)),
            URLQueryItem(name: "take", value: String(take)),
        ]
        let search = query.search.trimmingCharacters(in: .whitespaces)
        if !search.isEmpty {
            items.append(URLQueryItem(name: "search", value: search))
        }
        switch query.filter {
        case .all: break
        case .status(let status): items.append(URLQueryItem(name: "status", value: status.rawValue))
        case .lent: items.append(URLQueryItem(name: "lentOnly", value: "true"))
        }
        return try await decode(send("GET", "books", query: items).data)
    }

    func book(id: Int) async throws -> Book {
        try await decode(send("GET", "books/\(id)").data)
    }

    func scan(isbn: String, status: ReadingStatus) async throws -> ScanResult {
        struct Request: Encodable {
            var isbn: String
            var status: ReadingStatus
        }
        let answer = try await send("POST", "isbn-scan", body: Request(isbn: isbn, status: status))
        return ScanResult(book: try decode(answer.data), isNew: answer.status == 201)
    }

    func addFromAmazon(link: String, status: ReadingStatus) async throws -> ScanResult {
        struct Request: Encodable {
            var link: String
            var status: ReadingStatus
        }
        let answer = try await send("POST", "amazon-link", body: Request(link: link, status: status))
        return ScanResult(book: try decode(answer.data), isNew: answer.status == 201)
    }

    func add(_ input: BookInput) async throws -> Book {
        try await decode(send("POST", "books", body: input).data)
    }

    func update(id: Int, _ input: BookInput) async throws -> Book {
        try await decode(send("PUT", "books/\(id)", body: input).data)
    }

    func delete(id: Int) async throws {
        _ = try await send("DELETE", "books/\(id)")
    }

    func stats() async throws -> LibraryStats {
        try await decode(send("GET", "stats").data)
    }

    func cover(path: String) async throws -> Data {
        // Das Token darf nur zum eigenen Server, egal was in den Daten steht
        guard let url = URL(string: path, relativeTo: server)?.absoluteURL, url.hasSameOrigin(as: server) else {
            throw LibraryError(kind: .notFound, message: "Ungültige Coveradresse.")
        }
        // Ein Bild, das der Server verweigert, darf niemanden abmelden
        let token = try await session.accessToken()
        let (data, response) = try await transport(URLRequest(url: url).authorized(with: token))
        guard response.statusCode == 200 else { throw Self.error(data, response, missing: "Nicht gefunden.") }
        return data
    }

    // MARK: - Anfragen

    /// - Parameter missing: Meldung, wenn es das Gesuchte nicht (mehr) gibt.
    func send(
        _ method: String, _ path: String, query: [URLQueryItem] = [], body: (any Encodable)? = nil,
        missing: String = "Dieses Buch gibt es nicht (mehr)."
    ) async throws -> (data: Data, status: Int) {
        var components = URLComponents(url: server.appending(path: "api/library/\(path)"), resolvingAgainstBaseURL: false)!
        if !query.isEmpty {
            components.queryItems = query
            // Ein "+" bleibt sonst stehen und kommt am Server als Leerzeichen an
            components.percentEncodedQuery = components.percentEncodedQuery?.replacing("+", with: "%2B")
        }

        var request = URLRequest(url: components.url!)
        request.httpMethod = method
        if let body {
            request.httpBody = try JSON.encoder.encode(body)
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }
        return try await send(request, missing: missing)
    }

    private func send(_ request: URLRequest, missing: String = "Nicht gefunden.") async throws -> (data: Data, status: Int) {
        let token = try await session.accessToken()
        var (data, response) = try await transport(request.authorized(with: token))

        // Der Anmeldedienst kann ein Token vor seinem Ablauf zurückziehen
        if response.needsLogin, let token {
            let renewed = try await session.accessToken(replacing: token)
            (data, response) = try await transport(request.authorized(with: renewed))
        }
        if response.needsLogin {
            session.expire()
            throw LibraryError.signedOut
        }
        guard (200..<300).contains(response.statusCode) else { throw Self.error(data, response, missing: missing) }
        return (data, response.statusCode)
    }

    func decode<T: Decodable>(_ data: Data) throws -> T {
        do {
            return try JSON.decoder.decode(T.self, from: data)
        } catch {
            throw LibraryError(
                kind: .rejected, message: "Die Antwort des Servers ist unlesbar. Vielleicht braucht die App ein Update.")
        }
    }

    private static func error(_ data: Data, _ response: HTTPURLResponse, missing: String) -> LibraryError {
        struct Problem: Decodable {
            var detail: String?
            var errors: [String: [String]]?
        }
        let problem = try? JSON.decoder.decode(Problem.self, from: data)
        let fields = problem?.errors ?? [:]
        let firstFieldError = fields.sorted { $0.key < $1.key }.first?.value.first

        return switch response.statusCode {
        case 404:
            LibraryError(kind: .notFound, message: problem?.detail ?? missing)
        case 502...504:
            .offline
        case 403:
            LibraryError(kind: .rejected, message: problem?.detail ?? "Dieses Konto hat keinen Zugang zur Bibliothek.")
        default:
            LibraryError(
                kind: .rejected,
                message: firstFieldError ?? problem?.detail ?? "Das hat leider nicht geklappt. Bitte noch einmal versuchen.",
                fieldErrors: fields)
        }
    }
}

extension URLRequest {
    func authorized(with token: String?) -> URLRequest {
        guard let token else { return self }
        var request = self
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        return request
    }
}

extension HTTPURLResponse {
    /// Ohne gültiges Token antwortet der Anmeldedienst mit 401 oder leitet zur Anmeldeseite um.
    var needsLogin: Bool { statusCode == 401 || (300..<400).contains(statusCode) }
}

extension URL {
    func hasSameOrigin(as other: URL) -> Bool {
        scheme?.lowercased() == other.scheme?.lowercased()
            && host()?.lowercased() == other.host()?.lowercased()
            && port == other.port
    }
}
