import Foundation

enum JSON {
    static let decoder: JSONDecoder = {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .custom { decoder in
            let container = try decoder.singleValueContainer()
            let text = try container.decode(String.self)
            // .NET schreibt bis zu sieben Nachkommastellen, die Foundation nicht liest
            let seconds = text.replacing(/\.\d+/, with: "")
            guard let date = try? Date(seconds, strategy: .iso8601) else {
                throw DecodingError.dataCorruptedError(in: container, debugDescription: "Kein Zeitpunkt: \(text)")
            }
            return date
        }
        return decoder
    }()

    static let encoder = JSONEncoder()
}
