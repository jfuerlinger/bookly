import Foundation

/// Das eigene Konto.
nonisolated struct Profile: Codable, Hashable, Sendable {
    let id: Int
    /// So sehen einen die anderen. Ohne Namen ist man für sie nicht zu finden.
    var name: String?
    var location: Location?
    var unreadMessages = 0
    var friendRequests = 0
    var isOperator = false
    var openReports = 0

    struct Location: Codable, Hashable, Sendable {
        var place: String?
        var latitude: Double
        var longitude: Double

        var text: String {
            let format = FloatingPointFormatStyle<Double>.number.precision(.fractionLength(2)).locale(.bookly)
            return place ?? "Breite \(latitude.formatted(format))°, Länge \(longitude.formatted(format))°"
        }
    }
}

/// Treffer der Ortssuche.
nonisolated struct Place: Codable, Hashable, Sendable {
    var name: String
    var region: String?
    var country: String?
    var latitude: Double
    var longitude: Double

    var area: String { [region, country].compactMap(\.self).joined(separator: ", ") }
}

nonisolated enum Relationship: String, Codable, Sendable {
    case none = "None"
    /// Die eigene Anfrage ist noch offen.
    case requestSent = "RequestSent"
    /// Die andere Person wartet auf eine Antwort.
    case requestReceived = "RequestReceived"
    case friend = "Friend"
}

/// Ein anderer Benutzer.
nonisolated struct Person: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var name: String
    var relationship: Relationship
    /// nil, wenn einer der beiden keinen Standort hat.
    var distanceKm: Int?
    var publishedBooks: Int
}

nonisolated struct BlockedPerson: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var name: String
    var blockedAtUtc: Date
}

/// Ein Buch eines anderen Benutzers, ohne alles Persönliche.
nonisolated struct SharedBook: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var title: String
    var subtitle: String?
    var authors: [String]
    var isbn: String?
    var publisher: String?
    var publishedOn: Day?
    var language: String?
    var pageCount: Int?
    var description: String?
    var genres: [String]?
    var coverPath: String?
    var isLent: Bool
    var ownerId: Int
    var ownerName: String
    var distanceKm: Int?
    /// Nur bei Empfehlungen: warum das Buch passen könnte.
    var reason: String?

    var authorText: String { authors.joined(separator: ", ") }
}

nonisolated struct Recommendation: Codable, Sendable {
    var book: SharedBook
    var reason: String
}

nonisolated struct Page<Item: Codable & Sendable>: Codable, Sendable {
    var items: [Item]
    var totalCount: Int
}

nonisolated struct Message: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var fromMe: Bool
    var text: String
    var sentAtUtc: Date
    var readAtUtc: Date?
}

nonisolated struct Conversation: Codable, Identifiable, Hashable, Sendable {
    var personId: Int
    var personName: String
    var lastMessage: Message
    var unreadCount: Int

    var id: Int { personId }
}

nonisolated enum ReportReason: String, Codable, CaseIterable, Identifiable, Sendable {
    case harassment = "Harassment"
    case spam = "Spam"
    case content = "Content"
    case other = "Other"

    var id: Self { self }

    var label: String {
        switch self {
        case .harassment: "Beleidigung, Drohung oder Belästigung"
        case .spam: "Werbung oder Betrug"
        case .content: "Unzulässiger Name oder Inhalt"
        case .other: "Etwas anderes"
        }
    }
}

/// Eine Meldung, sichtbar nur für den Betreiber.
nonisolated struct Report: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var personId: Int
    var personName: String
    var isSuspended: Bool
    var reportedBy: String?
    var reason: ReportReason
    var text: String?
    var messages: String?
    var createdAtUtc: Date
}

nonisolated struct SuspendedPerson: Codable, Identifiable, Hashable, Sendable {
    let id: Int
    var name: String
    var suspendedAtUtc: Date
}

nonisolated enum Distance {
    static func text(_ km: Int) -> String {
        km <= 1 ? "in deiner Nähe" : "\(km.formatted(.number.locale(.bookly))) km entfernt"
    }

    /// Für schmale Karten.
    static func short(_ km: Int) -> String {
        "\(max(km, 1).formatted(.number.locale(.bookly))) km"
    }
}
