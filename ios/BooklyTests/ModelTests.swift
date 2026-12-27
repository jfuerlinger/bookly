import Foundation
import Testing
@testable import Bookly

struct ModelTests {
    @Test func decodesBookOfTheAPI() throws {
        let book = try JSON.decoder.decode(Book.self, from: Data(Sample.book.utf8))

        #expect(book.title == "Momo")
        #expect(book.status == .reading)
        #expect(book.startedOn == Day(year: 2026, month: 12, day: 24))
        #expect(book.publishedText == "2013")
        #expect(book.coverPath == "/covers/12?v=3fa9c01b77de")
        #expect(book.createdAtUtc == (try Date("2026-12-27T10:15:30Z", strategy: .iso8601)))
    }

    /// Der Server ersetzt alle Felder. Fehlt hier eines, geht es beim nächsten Speichern verloren.
    @Test func inputKeepsEveryEditableField() throws {
        var book = try JSON.decoder.decode(Book.self, from: Data(Sample.book.utf8))
        book.subtitle = "Untertitel"
        book.description = "Text"
        book.notes = "Notiz"
        book.finishedOn = Day(year: 2026, month: 12, day: 27)
        book.lentTo = "Oma"
        book.lentOn = Day(year: 2026, month: 12, day: 26)

        let json = try JSONSerialization.jsonObject(with: JSON.encoder.encode(BookInput(book))) as? [String: Any]

        #expect(Set((json ?? [:]).keys) == [
            "title", "subtitle", "authors", "publisher", "publishedOn", "language", "pageCount", "description",
            "status", "rating", "notes", "startedOn", "finishedOn", "lentTo", "lentOn",
        ])
        #expect(json?["publishedOn"] as? String == "2013-01-01")
        #expect(json?["status"] as? String == "Reading")
    }

    @Test func dayIsIndependentOfTime() {
        let day = Day(year: 2026, month: 3, day: 29)
        #expect(Day(day.date) == day)
        #expect(day.text == "2026-03-29")
        #expect(Day("2026-13-01") == nil)
        #expect(Day(year: 2027, month: 1, day: 6).longText == "6. Jänner 2027")
    }

    @Test(arguments: [
        ("9783551557414", true),
        ("9791034731367", true),
        ("9783551557415", false), // Prüfziffer
        ("4006381333931", false), // Strichcode eines Stifts
        ("978355155741", false),
        ("978355155741X", false),
    ])
    func acceptsOnlyBookBarcodes(payload: String, isBook: Bool) {
        #expect((ISBN.fromBarcode(payload) != nil) == isBook)
    }
}
