import SwiftUI
import Testing
import WidgetKit
@testable import Bookly

struct ScanWidgetTests {
    @Test(arguments: [("bookly://scan", true), ("bookly://delete", false), ("https://scan", false)])
    func onlyTheScanLinkOpensTheScanner(link: String, opens: Bool) {
        let request = ScanRequest()
        request.open(URL(string: link)!)
        #expect(request.isPending == opens)

        request.done()
        #expect(!request.isPending)
    }

    @Test func drawsTheHomeScreenWidget() throws {
        let renderer = ImageRenderer(content: ScanWidgetView(family: .systemSmall)
            .padding()
            .frame(width: 170, height: 170)
            .background(ScanWidgetView.background)
            .clipShape(.rect(cornerRadius: 24)))
        renderer.scale = 3

        let png = try #require(renderer.uiImage?.pngData())
        Attachment.record(png, named: "7-widget.png")
    }
}
