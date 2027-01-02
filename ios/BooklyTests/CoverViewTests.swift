import SwiftUI
import Testing
@testable import Bookly

struct CoverViewTests {
    /// Ein quadratisches Cover mit rotem Streifen am linken Rand, der beim Zuschneiden verloren ginge.
    @Test func showsTheWholeCover() async throws {
        let format = UIGraphicsImageRendererFormat()
        format.scale = 1
        let square = UIGraphicsImageRenderer(size: CGSize(width: 300, height: 300), format: format).pngData { context in
            UIColor.blue.setFill()
            context.fill(CGRect(x: 0, y: 0, width: 300, height: 300))
            UIColor.red.setFill()
            context.fill(CGRect(x: 0, y: 0, width: 30, height: 300))
        }
        let covers = CoverStore(load: { _ in square }, folder: .temporaryDirectory.appending(path: UUID().uuidString))
        let book = try JSON.decoder.decode(Book.self, from: Data(Sample.book.utf8))
        _ = await covers.image(try #require(book.coverPath))

        let renderer = ImageRenderer(content: CoverView(book: book).frame(width: 100, height: 150).environment(covers))
        renderer.scale = 1
        let image = try #require(renderer.uiImage)
        Attachment.record(try #require(image.pngData()), named: "8-cover.png")

        let edge = try color(of: image, x: 5, y: 75)
        #expect(edge.red > 200 && edge.blue < 60)
        let middle = try color(of: image, x: 50, y: 75)
        #expect(middle.blue > 200 && middle.red < 60)
    }

    /// Die Fläche hinter dem Cover auf der Buchseite: ein wenig Rot zählt mehr als viel Grau.
    @Test func strongColorsDecideTheTint() throws {
        let image = UIGraphicsImageRenderer(size: CGSize(width: 40, height: 40)).image { context in
            UIColor.gray.setFill()
            context.fill(CGRect(x: 0, y: 0, width: 40, height: 40))
            UIColor.red.setFill()
            context.fill(CGRect(x: 0, y: 0, width: 10, height: 40))
        }
        let tint = try #require(image.averageColor).resolve(in: EnvironmentValues())
        #expect(tint.red > 0.8 && tint.blue < 0.3)
    }

    private func color(of image: UIImage, x: Int, y: Int) throws -> (red: UInt8, blue: UInt8) {
        let pixel = try #require(image.cgImage?.cropping(to: CGRect(x: x, y: y, width: 1, height: 1)))
        var bytes = [UInt8](repeating: 0, count: 4)
        let context = try #require(CGContext(
            data: &bytes, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 4,
            space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.draw(pixel, in: CGRect(x: 0, y: 0, width: 1, height: 1))
        return (bytes[0], bytes[2])
    }
}
