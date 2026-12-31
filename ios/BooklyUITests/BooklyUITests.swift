import XCTest

/// Klickt durch die App mit der Beispielbibliothek. Die Bilder jeder Ansicht liegen im Testergebnis.
nonisolated final class BooklyUITests: XCTestCase {
    @MainActor private lazy var app = XCUIApplication()

    override func setUp() async throws {
        continueAfterFailure = false
    }

    @MainActor private func launch(_ arguments: String...) {
        app.launchArguments = arguments
        app.launch()
    }

    @MainActor func testBrowseSearchAndRead() {
        launch("-demo")
        XCTAssertTrue(app.staticTexts["9 Bücher"].waitForExistence(timeout: 20))
        XCTAssertTrue(app.searchFields["Titel, Autor, Verlag oder ISBN"].isHittable)
        capture("1-bibliothek")

        // Der Filter liegt auf dem iPhone rechts außerhalb des Bildschirms
        let start = app.buttons["Alle"].firstMatch.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        start.withOffset(CGVector(dx: 300, dy: 0)).press(forDuration: 0.1, thenDragTo: start)
        app.buttons["Verliehen"].firstMatch.tap()
        XCTAssertTrue(app.staticTexts["1 Buch"].waitForExistence(timeout: 5))
        app.buttons.containing(NSPredicate(format: "label CONTAINS 'Krambambuli'")).firstMatch.tap()

        XCTAssertTrue(app.staticTexts["Verleih"].waitForExistence(timeout: 5))
        capture("2-buch")
        reveal(app.buttons["Ist wieder da"]).tap()
        XCTAssertTrue(app.textFields["Verleihen an"].waitForExistence(timeout: 5))
    }

    @MainActor func testScanByTyping() {
        launch("-demo")
        app.tabBars.buttons["Scannen"].tap()

        let field = app.textFields["isbn"]
        XCTAssertTrue(field.waitForExistence(timeout: 10))
        for isbn in ["9791034731367", "9783596215225"] {
            field.tap()
            field.typeText("\(isbn)\n")
        }

        XCTAssertTrue(app.staticTexts["Schachnovelle"].waitForExistence(timeout: 5))
        XCTAssertTrue(reveal(app.buttons["Von Hand eintragen"]).exists)
        capture("3-scannen")

        // Die ISBN eines gefundenen Buchs kopieren, ohne dass sich das Buch öffnet
        let copy = app.buttons["ISBN 9783596215225 kopieren"].firstMatch
        XCTAssertTrue(copy.exists)
        copy.tap()
        let copied = NSPredicate(format: "label == 'ISBN 9783596215225 kopieren' AND value == 'Kopiert'")
        XCTAssertTrue(app.buttons.matching(copied).firstMatch.waitForExistence(timeout: 5))
        XCTAssertTrue(app.navigationBars["Scannen"].exists)

        app.tabBars.buttons["Bibliothek"].tap()
        XCTAssertTrue(app.staticTexts["10 Bücher"].waitForExistence(timeout: 5))
    }

    @MainActor func testBarcodeSearchOpensAndCloses() {
        launch("-demo")
        XCTAssertTrue(app.staticTexts["9 Bücher"].waitForExistence(timeout: 20))
        app.buttons["Strichcode suchen"].firstMatch.tap()
        XCTAssertTrue(app.navigationBars["Strichcode suchen"].waitForExistence(timeout: 5))
        capture("15-strichcode-suchen")
        app.buttons["Abbrechen"].firstMatch.tap()
        XCTAssertTrue(app.navigationBars["Strichcode suchen"].waitForNonExistence(timeout: 5))
    }

    @MainActor func testWidgetLinkOpensTheScanner() {
        launch("-demo")
        XCTAssertTrue(app.staticTexts["9 Bücher"].waitForExistence(timeout: 20))
        app.open(URL(string: "bookly://scan")!)
        XCTAssertTrue(app.textFields["isbn"].waitForExistence(timeout: 10))
    }

    @MainActor func testStatsInDarkMode() {
        launch("-demo", "-dark")
        XCTAssertTrue(app.staticTexts["9 Bücher"].waitForExistence(timeout: 20))
        capture("4-bibliothek-dunkel")

        app.tabBars.buttons["Statistik"].tap()
        XCTAssertTrue(app.staticTexts["Bücher im Regal"].waitForExistence(timeout: 5))
        capture("5-statistik-dunkel")
    }

    @MainActor func testAskForABookNearby() {
        launch("-demo")
        app.tabBars.buttons["Entdecken"].tap()
        XCTAssertTrue(app.staticTexts["5 Bücher rund um Linz"].waitForExistence(timeout: 20))
        capture("9-entdecken")

        app.buttons.containing(NSPredicate(format: "label CONTAINS 'Schachnovelle'")).firstMatch.tap()
        XCTAssertTrue(app.staticTexts["Im Regal von"].waitForExistence(timeout: 5))
        capture("10-angebot")
        reveal(app.buttons["Nachfragen"]).tap()

        let field = app.descendants(matching: .any)["message"].firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        XCTAssertEqual(field.value as? String, "Hallo Anna, würdest du mir „Schachnovelle“ borgen?")
        app.buttons["Senden"].tap()
        let sent = NSPredicate(format: "label CONTAINS 'Du: Hallo Anna'")
        XCTAssertTrue(app.descendants(matching: .any).matching(sent).element(boundBy: 1).waitForExistence(timeout: 5))
    }

    @MainActor func testRecommendations() {
        launch("-demo")
        app.tabBars.buttons["Entdecken"].tap()
        let forMe = app.buttons["Für dich"].firstMatch
        XCTAssertTrue(forMe.waitForExistence(timeout: 20))
        forMe.tap()
        XCTAssertTrue(app.staticTexts["Passend zu deinen Bewertungen"].waitForExistence(timeout: 5))
        let wish = app.buttons.containing(NSPredicate(format: "label CONTAINS 'Steht auf deiner Merkliste'")).firstMatch
        XCTAssertTrue(wish.waitForExistence(timeout: 5))
        capture("16-fuer-dich")
    }

    @MainActor func testMessagesAndFriends() {
        launch("-demo")
        app.tabBars.buttons["Nachrichten"].tap()
        let chat = app.buttons.containing(NSPredicate(format: "label CONTAINS 'Bis Samstag'")).firstMatch
        XCTAssertTrue(chat.waitForExistence(timeout: 20))
        capture("11-nachrichten")
        chat.tap()
        XCTAssertTrue(app.navigationBars["Anna"].waitForExistence(timeout: 5))
        capture("12-chat")

        app.navigationBars.buttons["Nachrichten"].tap()
        app.buttons.containing(NSPredicate(format: "label CONTAINS 'Freunde'")).firstMatch.tap()
        let accept = app.buttons["Anfrage von Karl annehmen"]
        XCTAssertTrue(accept.waitForExistence(timeout: 5))
        capture("13-freunde")
        accept.tap()
        XCTAssertTrue(accept.waitForNonExistence(timeout: 5))
    }

    @MainActor func testProfile() {
        launch("-demo")
        let profile = app.buttons["Profil"]
        XCTAssertTrue(profile.waitForExistence(timeout: 20))
        profile.tap()
        XCTAssertTrue(app.textFields["name"].waitForExistence(timeout: 5))
        capture("14-profil")

        reveal(app.buttons["Alle veröffentlichen"]).tap()
        XCTAssertTrue(app.staticTexts["9 Bücher veröffentlicht."].waitForExistence(timeout: 5))
    }

    @MainActor func testSharedBook() {
        launch("-share")
        XCTAssertTrue(app.staticTexts["In deine Bibliothek aufgenommen"].waitForExistence(timeout: 20))
        capture("17-teilen")
        app.buttons["Lieber auf die Merkliste"].tap()
        XCTAssertTrue(app.staticTexts["Steht auf deiner Merkliste"].waitForExistence(timeout: 5))
    }

    /// Das echte Teilen-Menü: Die Erweiterung ist da, startet und findet die Anmeldung der App.
    @MainActor func testShareSheetOpensTheExtension() {
        launch("-share-sheet")
        XCTAssertTrue(app.buttons["Anmelden"].waitForExistence(timeout: 20))
        app.buttons["Anmelden"].tap()
        defer { app.buttons["Abmelden"].tap() }

        app.buttons["Teilen"].tap()
        let target = app.cells["Büchernachbar"].firstMatch
        XCTAssertTrue(target.waitForExistence(timeout: 20), app.debugDescription)
        capture("18-teilen-menue")
        target.tap()

        let answer = app.staticTexts.containing(NSPredicate(format: "label CONTAINS 'nicht erreichbar'")).firstMatch
        XCTAssertTrue(answer.waitForExistence(timeout: 30), app.debugDescription)
        app.buttons["Fertig"].tap()
        XCTAssertTrue(answer.waitForNonExistence(timeout: 10))
    }

    @MainActor func testSignInIsTheFirstScreen() {
        launch()
        XCTAssertTrue(app.textFields["server"].waitForExistence(timeout: 20))
        capture("6-anmeldung")
    }

    /// Bilder für den App Store, siehe .github/workflows/ios-store.yml. Läuft auch am iPad.
    @MainActor func testStoreScreenshots() {
        launch("-demo")
        XCTAssertTrue(app.staticTexts["9 Bücher"].waitForExistence(timeout: 30))
        capture("store-1-bibliothek")

        app.buttons.containing(NSPredicate(format: "label CONTAINS 'Krambambuli'")).firstMatch.tap()
        XCTAssertTrue(app.staticTexts["Verleih"].waitForExistence(timeout: 10))
        capture("store-2-buch")

        openTab("Entdecken")
        XCTAssertTrue(app.staticTexts["5 Bücher rund um Linz"].waitForExistence(timeout: 20))
        capture("store-3-entdecken")

        openTab("Nachrichten")
        let chat = app.buttons.containing(NSPredicate(format: "label CONTAINS 'Bis Samstag'")).firstMatch
        XCTAssertTrue(chat.waitForExistence(timeout: 20))
        chat.tap()
        XCTAssertTrue(app.navigationBars["Anna"].waitForExistence(timeout: 10))
        capture("store-4-chat")

        openTab("Statistik")
        XCTAssertTrue(app.staticTexts["Bücher im Regal"].waitForExistence(timeout: 10))
        capture("store-5-statistik")
    }

    /// Am iPad liegen die Reiter oben und gehören nicht immer zu einer Tab-Leiste.
    @MainActor private func openTab(_ name: String) {
        let tab = app.tabBars.buttons[name].firstMatch
        (tab.waitForExistence(timeout: 5) ? tab : app.buttons[name].firstMatch).tap()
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
