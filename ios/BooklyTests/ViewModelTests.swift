import Foundation
import Testing
@testable import Bookly

struct ViewModelTests {
    private let library = LibraryModel(service: DemoLibrary())

    @Test func loadsAndFilters() async {
        await library.loadIfNeeded()
        #expect(library.total == 9)
        #expect(!library.hasMore)

        library.query.filter = .lent
        await library.loadIfNeeded()
        #expect(library.books?.map(\.title) == ["Krambambuli"])
    }

    @Test func searchByBarcodeIgnoresTheFilter() async throws {
        let isbn = "9783596215225"
        _ = try await library.service.scan(isbn: isbn, status: .unread)
        library.query.filter = .lent
        library.query.sort = .title

        library.search(isbn: isbn)
        await library.loadIfNeeded()

        #expect(library.books?.map(\.title) == ["Schachnovelle"])
        #expect(library.query.sort == .title)
    }

    @Test func everyDemoBookHasACover() async throws {
        let demo = DemoLibrary()
        _ = try await demo.scan(isbn: "9783596215225", status: .unread)
        for book in try await demo.books(BookQuery(), skip: 0, take: 100).items {
            let path = try #require(book.coverPath)
            let cover = try await demo.cover(path: path)
            #expect(!cover.isEmpty)
        }
    }

    @Test func loadsFurtherPages() async throws {
        let service = DemoLibrary()
        for number in 1...30 {
            var input = BookInput()
            input.title = "Band \(number)"
            _ = try await service.add(input)
        }
        let library = LibraryModel(service: service)

        await library.reload()
        #expect(library.books?.count == LibraryModel.pageSize)
        await library.loadMore()
        #expect(library.books?.count == 39)
        #expect(!library.hasMore)
    }

    @Test func booksAddedElsewhereAppearOnReturn() async throws {
        await library.refreshIfChanged()
        #expect(library.books == nil)

        await library.reload()
        _ = try await library.service.addFromAmazon(link: DemoLibrary.sharedLink.absoluteString, status: .unread)
        await library.refreshIfChanged()
        #expect(library.total == 10)
        #expect(library.books?.first?.title == "Schachnovelle")
    }

    @Test func editsAppearInTheList() async throws {
        await library.reload()
        var book = try #require(library.books?.first)
        book.title = "Neu"
        library.update(book)
        #expect(library.books?.first?.title == "Neu")

        library.remove(id: book.id)
        #expect(library.total == 8)
    }

    @Test func scanAddsBookOnce() async {
        let scans = ScanModel()
        let isbn = "9783596215225"

        #expect(scans.recognize(isbn) == isbn)
        await scans.add(isbn, to: library)
        guard case .found(_, let isNew) = scans.entries.first?.state else {
            Issue.record("Nicht gefunden")
            return
        }
        #expect(isNew)

        // Die Kamera sieht denselben Strichcode noch einmal
        #expect(scans.recognize(isbn) == nil)
        #expect(scans.recognized == 1)
    }

    @Test func unknownBookCanBeRetriedAndAddedByHand() async {
        let scans = ScanModel()
        let isbn = "9791034731367"

        await scans.add(isbn, to: library)
        guard case .failed(_, let canAddManually) = scans.entries.first?.state else {
            Issue.record("Kein Fehler")
            return
        }
        #expect(canAddManually)
        #expect(scans.failures == 1)
        #expect(scans.recognize(isbn) == isbn)

        await scans.add(isbn, to: library)
        #expect(scans.entries.count == 1)

        scans.remove(scans.entries[0])
        #expect(scans.entries.isEmpty)
    }

    @Test func coversAreLoadedOnce() async throws {
        let png = try #require(Data(base64Encoded:
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="))
        let folder = URL.temporaryDirectory.appending(path: UUID().uuidString)
        var loads = 0
        func store() -> CoverStore {
            CoverStore(load: { _ in
                loads += 1
                return png
            }, folder: folder)
        }

        let first = store()
        #expect(await first.image("/covers/1?v=a") != nil)
        #expect(await first.image("/covers/1?v=a") != nil)
        // Nach einem Neustart der App kommt das Bild vom Gerät
        #expect(await store().image("/covers/1?v=a") != nil)
        #expect(loads == 1)

        _ = await first.image("/covers/1?v=b")
        #expect(loads == 2)
        first.clear()
        #expect(first.cached("/covers/1?v=a") == nil)
    }
}
