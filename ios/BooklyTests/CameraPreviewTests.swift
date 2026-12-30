import Testing
import UIKit
@testable import Bookly

struct CameraPreviewTests {
    /// Eine Ebene ohne Größe oder ohne Aufnahme bliebe schwarz.
    @Test func thePictureFillsTheView() {
        let preview = CameraPreview(frame: CGRect(x: 0, y: 0, width: 370, height: 260))
        preview.start()
        #expect(preview.previewLayer.bounds.size == CGSize(width: 370, height: 260))
        #expect(preview.previewLayer.session != nil)
        preview.stop()
    }

    @Test(.enabled(if: !BarcodeCamera.isSupported), .timeLimit(.minutes(1)))
    func reportsAMissingCamera() async {
        let preview = CameraPreview()
        await withCheckedContinuation { continuation in
            preview.onFailure = { continuation.resume() }
            preview.start()
        }
    }
}
