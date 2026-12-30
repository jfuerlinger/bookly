import AVFoundation
import SwiftUI

/// Kamerabild, das Strichcodes meldet, solange es sichtbar ist.
struct BarcodeCamera: UIViewRepresentable {
    nonisolated static var isSupported: Bool { BarcodeSession.camera != nil }

    let onBarcode: (String) -> Void
    let onFailure: () -> Void

    func makeUIView(context: Context) -> CameraPreview {
        CameraPreview()
    }

    func updateUIView(_ preview: CameraPreview, context: Context) {
        preview.onBarcode = onBarcode
        preview.onFailure = onFailure
        preview.start()
    }

    static func dismantleUIView(_ preview: CameraPreview, coordinator: ()) {
        preview.stop()
    }
}

/// Zeigt das Bild der Kamera. Das Bild ist die Ebene der Ansicht selbst und hat so immer deren Größe.
final class CameraPreview: UIView {
    var onBarcode: (String) -> Void = { _ in }
    var onFailure: () -> Void = {}

    private var session: BarcodeSession?
    private var isRunning = false
    private var isStopped = false
    private var rotation: AVCaptureDevice.RotationCoordinator?
    private var rotationObservation: NSKeyValueObservation?

    override static var layerClass: AnyClass { AVCaptureVideoPreviewLayer.self }

    var previewLayer: AVCaptureVideoPreviewLayer { layer as! AVCaptureVideoPreviewLayer }

    override init(frame: CGRect) {
        super.init(frame: frame)
        backgroundColor = .black
        clipsToBounds = true
        previewLayer.videoGravity = .resizeAspectFill
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { fatalError() }

    func start() {
        guard session == nil else { return }
        let session = BarcodeSession { [weak self] event in self?.handle(event) }
        self.session = session
        previewLayer.session = session.capture
        session.start()
    }

    func stop() {
        session?.stop()
        rotationObservation = nil
        isRunning = false
        isStopped = true
    }

    override func layoutSubviews() {
        super.layoutSubviews()
        updateVisibleArea()
    }

    private func handle(_ event: BarcodeSession.Event) {
        // Nach dem Ende kann noch etwas nachkommen, zum Beispiel ein zweiter Fehler aus derselben Ursache
        guard !isStopped else { return }
        switch event {
        case .running:
            isRunning = true
            followRotation()
            updateVisibleArea()
        case .barcode(let payload):
            onBarcode(payload)
        case .failed:
            stop()
            onFailure()
        }
    }

    private func followRotation() {
        guard let device = session?.device else { return }
        let rotation = AVCaptureDevice.RotationCoordinator(device: device, previewLayer: previewLayer)
        self.rotation = rotation
        rotate(to: rotation.videoRotationAngleForHorizonLevelPreview)
        rotationObservation = rotation.observe(\.videoRotationAngleForHorizonLevelPreview) { [weak self] _, _ in
            Task { @MainActor in
                guard let self, let rotation = self.rotation else { return }
                self.rotate(to: rotation.videoRotationAngleForHorizonLevelPreview)
            }
        }
    }

    private func rotate(to angle: CGFloat) {
        guard let connection = previewLayer.connection, connection.isVideoRotationAngleSupported(angle) else { return }
        connection.videoRotationAngle = angle
        updateVisibleArea()
    }

    /// Nur was im Bild zu sehen ist, soll auch erkannt werden.
    private func updateVisibleArea() {
        guard isRunning, !bounds.isEmpty else { return }
        session?.limit(to: previewLayer.metadataOutputRectConverted(fromLayerRect: bounds))
    }
}

/// Die Aufnahme. Aufbau, Start und Stopp dauern und laufen deshalb auf einer eigenen Warteschlange.
nonisolated final class BarcodeSession: NSObject, AVCaptureMetadataOutputObjectsDelegate, @unchecked Sendable {
    enum Event: Sendable {
        case running
        case barcode(String)
        case failed
    }

    /// Kameras mit mehreren Objektiven zuerst: Sie wechseln bei kurzem Abstand selbst auf das Nahobjektiv.
    static var camera: AVCaptureDevice? {
        AVCaptureDevice.DiscoverySession(
            deviceTypes: [.builtInTripleCamera, .builtInDualWideCamera, .builtInWideAngleCamera],
            mediaType: .video, position: .back
        ).devices.first ?? AVCaptureDevice.default(for: .video)
    }

    let capture = AVCaptureSession()
    let device = BarcodeSession.camera

    private let output = AVCaptureMetadataOutput()
    private let queue = DispatchQueue(label: "BarcodeSession")
    private let report: @MainActor @Sendable (Event) -> Void

    init(report: @escaping @MainActor @Sendable (Event) -> Void) {
        self.report = report
        super.init()
        let center = NotificationCenter.default
        center.addObserver(
            self, selector: #selector(failed), name: AVCaptureSession.runtimeErrorNotification, object: capture)
        center.addObserver(
            self, selector: #selector(interrupted), name: AVCaptureSession.wasInterruptedNotification, object: capture)
    }

    func start() {
        queue.async { [self] in
            guard configure() else { return send(.failed) }
            capture.startRunning()
            send(capture.isRunning ? .running : .failed)
        }
    }

    func stop() {
        queue.async { [self] in capture.stopRunning() }
    }

    func limit(to area: CGRect) {
        let area = area.intersection(CGRect(x: 0, y: 0, width: 1, height: 1))
        guard !area.isEmpty else { return }
        queue.async { [self] in output.rectOfInterest = area }
    }

    func metadataOutput(
        _ output: AVCaptureMetadataOutput, didOutput metadataObjects: [AVMetadataObject], from connection: AVCaptureConnection
    ) {
        for case let code as AVMetadataMachineReadableCodeObject in metadataObjects {
            if let payload = code.stringValue { send(.barcode(payload)) }
        }
    }

    private func configure() -> Bool {
        capture.beginConfiguration()
        defer { capture.commitConfiguration() }

        guard let device, let input = try? AVCaptureDeviceInput(device: device),
              capture.canAddInput(input), capture.canAddOutput(output)
        else { return false }
        if capture.canSetSessionPreset(.hd1920x1080) { capture.sessionPreset = .hd1920x1080 }
        capture.addInput(input)
        capture.addOutput(output)

        guard output.availableMetadataObjectTypes.contains(.ean13) else { return false }
        output.setMetadataObjectsDelegate(self, queue: queue)
        output.metadataObjectTypes = [.ean13]
        focus(device)
        return true
    }

    /// Stellt auf kurzen Abstand ein. Etwas Zoom macht kleine Codes lesbar, ohne dass man zu nah heranmuss.
    private func focus(_ device: AVCaptureDevice) {
        guard (try? device.lockForConfiguration()) != nil else { return }
        defer { device.unlockForConfiguration() }
        if device.isFocusModeSupported(.continuousAutoFocus) { device.focusMode = .continuousAutoFocus }
        if device.isAutoFocusRangeRestrictionSupported { device.autoFocusRangeRestriction = .near }
        // Bei mehreren Objektiven entspricht 1 dem Ultraweitwinkel
        let normal = device.virtualDeviceSwitchOverVideoZoomFactors.first?.doubleValue ?? 1
        device.videoZoomFactor = min(normal * 1.5, device.maxAvailableVideoZoomFactor)
    }

    private func send(_ event: Event) {
        Task { @MainActor [report] in report(event) }
    }

    @objc private func failed(_ notification: Notification) {
        send(.failed)
    }

    @objc private func interrupted(_ notification: Notification) {
        let value = notification.userInfo?[AVCaptureSessionInterruptionReasonKey] as? Int
        switch value.flatMap(AVCaptureSession.InterruptionReason.init) {
        case .videoDeviceInUseByAnotherClient, .videoDeviceNotAvailableWithMultipleForegroundApps: send(.failed)
        // Danach läuft die Kamera von selbst weiter
        default: break
        }
    }
}
