import Foundation

/// Ein Kalendertag ohne Uhrzeit, wie `DateOnly` am Server ("2026-12-27").
nonisolated struct Day: Hashable, Sendable {
    let year: Int
    let month: Int
    let day: Int

    init(year: Int, month: Int, day: Int) {
        self.year = year
        self.month = month
        self.day = day
    }

    init(_ date: Date) {
        let parts = Self.calendar.dateComponents([.year, .month, .day], from: date)
        self.init(year: parts.year!, month: parts.month!, day: parts.day!)
    }

    init?(_ text: String) {
        let parts = text.split(separator: "-").map { Int($0) }
        guard parts.count == 3, let year = parts[0], let month = parts[1], let day = parts[2],
              (1...12).contains(month), (1...31).contains(day)
        else { return nil }
        self.init(year: year, month: month, day: day)
    }

    /// Mittag Ortszeit, damit keine Zeitumstellung den Tag verschiebt.
    var date: Date {
        Self.calendar.date(from: DateComponents(year: year, month: month, day: day, hour: 12)) ?? .distantPast
    }

    var text: String { String(format: "%04d-%02d-%02d", year, month, day) }

    var longText: String { date.formatted(.dateTime.day().month(.wide).year().locale(.bookly)) }

    /// Kataloge kennen oft nur das Jahr und liefern dann den 1. Jänner.
    var publishedText: String { month == 1 && day == 1 ? String(year) : longText }

    private static var calendar: Calendar {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = .current
        return calendar
    }
}

nonisolated extension Day: Codable {
    init(from decoder: Decoder) throws {
        let container = try decoder.singleValueContainer()
        let text = try container.decode(String.self)
        guard let day = Day(text) else {
            throw DecodingError.dataCorruptedError(in: container, debugDescription: "Kein Datum: \(text)")
        }
        self = day
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        try container.encode(text)
    }
}

nonisolated extension Locale {
    /// Texte der App sind deutsch, also auch Datum und Zahlen ("Jänner").
    static let bookly = Locale(identifier: "de_AT")
}
