import XCTest

/// Klickt durch die App mit der Beispielbibliothek. Die Bilder jeder Ansicht liegen im Testergebnis.
nonisolated final class BooklyUITests: XCTestCase {
    @MainActor private lazy var app = XCUIApplication()

    override func setUp() async throws {
        continueAfterFailure = false
    }

    @MainActor private func launch(demo: Bool = true) {
        app.launchArguments = demo ? ["-demo"] : []
        app.launch()
    }

    @MainActor func testBrowseSearchAndRead() {
        launch()
        XCTAssertTrue(app.staticTexts["7 Bücher"].waitForExistence(timeout: 20))
        capture("1-bibliothek")

        // Der Filter liegt auf dem iPhone rechts außerhalb des Bildschirms
        let start = app.buttons["Alle"].firstMatch.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        start.withOffset(CGVector(dx: 300, dy: 0)).press(forDuration: 0.1, thenDragTo: start)
        app.buttons["Verliehen"].firstMatch.tap()
        XCTAssertTrue(app.staticTexts["1 Buch"].waitForExistence(timeout: 5))
        app.buttons.containing(NSPredicate(format: "label CONTAINS 'Hotzenplotz'")).firstMatch.tap()

        XCTAssertTrue(app.staticTexts["Verleih"].waitForExistence(timeout: 5))
        capture("2-buch")
        reveal(app.buttons["Ist wieder da"]).tap()
        XCTAssertTrue(app.textFields["Verleihen an"].waitForExistence(timeout: 5))
    }

    @MainActor func testScanByTyping() {
        launch()
        app.tabBars.buttons["Scannen"].tap()

        let field = app.textFields["isbn"]
        XCTAssertTrue(field.waitForExistence(timeout: 10))
        for isbn in ["9791034731367", "9783551557414"] {
            field.tap()
            field.typeText("\(isbn)\n")
        }

        XCTAssertTrue(app.staticTexts["Harry Potter und der Stein der Weisen"].waitForExistence(timeout: 5))
        XCTAssertTrue(reveal(app.buttons["Von Hand eintragen"]).exists)
        capture("3-scannen")

        app.tabBars.buttons["Bibliothek"].tap()
        XCTAssertTrue(app.staticTexts["8 Bücher"].waitForExistence(timeout: 5))
    }

    @MainActor func testWidgetLinkOpensTheScanner() {
        launch()
        XCTAssertTrue(app.staticTexts["7 Bücher"].waitForExistence(timeout: 20))
        app.open(URL(string: "bookly://scan")!)
        XCTAssertTrue(app.textFields["isbn"].waitForExistence(timeout: 10))
    }

    @MainActor func testStatsInDarkMode() {
        XCUIDevice.shared.appearance = .dark
        addTeardownBlock { @MainActor in XCUIDevice.shared.appearance = .light }
        launch()
        XCTAssertTrue(app.staticTexts["7 Bücher"].waitForExistence(timeout: 20))
        capture("4-bibliothek-dunkel")

        app.tabBars.buttons["Statistik"].tap()
        XCTAssertTrue(app.staticTexts["Bücher im Regal"].waitForExistence(timeout: 5))
        capture("5-statistik-dunkel")
    }

    @MainActor func testSignInIsTheFirstScreen() {
        launch(demo: false)
        XCTAssertTrue(app.textFields["server"].waitForExistence(timeout: 20))
        capture("6-anmeldung")
    }

    @discardableResult
    @MainActor private func reveal(_ element: XCUIElement) -> XCUIElement {
        for _ in 0..<5 where !(element.exists && element.isHittable) { app.swipeUp() }
        return element
    }

    @MainActor private func capture(_ name: String) {
        // Einblendungen abwarten
        Thread.sleep(forTimeInterval: 1)
        let attachment = XCTAttachment(screenshot: app.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
