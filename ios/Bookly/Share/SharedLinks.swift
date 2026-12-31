import Foundation

enum SharedLinks {
    private static let limit = 5

    /// Nur Webadressen verlassen das iPhone, nicht der übrige geteilte Text.
    static func find(in texts: [String]) -> [URL] {
        guard let detector = try? NSDataDetector(types: NSTextCheckingResult.CheckingType.link.rawValue) else { return [] }
        var links: [URL] = []
        for text in texts {
            for match in detector.matches(in: text, range: NSRange(text.startIndex..., in: text)) {
                guard let url = match.url, ["http", "https"].contains(url.scheme?.lowercased()), !links.contains(url) else { continue }
                links.append(url)
            }
        }
        return Array(links.prefix(limit))
    }
}
