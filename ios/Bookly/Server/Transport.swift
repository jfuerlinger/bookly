import Foundation

/// Schickt eine Anfrage ab. Als Funktion, damit Tests ohne Netz auskommen.
typealias Transport = (URLRequest) async throws -> (Data, HTTPURLResponse)

enum Network {
    static let transport: Transport = { request in
        do {
            let (data, response) = try await session.data(for: request)
            guard let response = response as? HTTPURLResponse else { throw LibraryError.offline }
            return (data, response)
        } catch let error as URLError where error.code == .cancelled {
            throw CancellationError()
        } catch is URLError {
            throw LibraryError.offline
        }
    }

    private static let session: URLSession = {
        let configuration = URLSessionConfiguration.ephemeral
        // Es zählt nur das Token. Ein Cookie des Anmeldedienstes würde nach dem Abmelden weiterleben.
        configuration.httpShouldSetCookies = false
        configuration.httpCookieAcceptPolicy = .never
        configuration.urlCache = nil
        // Eine ISBN-Suche fragt mehrere langsame Kataloge.
        configuration.timeoutIntervalForRequest = 65
        return URLSession(configuration: configuration, delegate: RedirectBlocker(), delegateQueue: nil)
    }()
}

/// Folgt keiner Weiterleitung, damit das Token nie zu einem anderen Server gelangt.
private nonisolated final class RedirectBlocker: NSObject, URLSessionTaskDelegate {
    func urlSession(
        _ session: URLSession, task: URLSessionTask,
        willPerformHTTPRedirection response: HTTPURLResponse, newRequest request: URLRequest,
        completionHandler: @escaping @Sendable (URLRequest?) -> Void
    ) {
        completionHandler(nil)
    }
}
