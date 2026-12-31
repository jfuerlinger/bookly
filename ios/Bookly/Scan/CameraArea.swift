import AVFoundation
import SwiftUI

/// Kamerabild samt Erlaubnis und Hinweisen, wenn es keines gibt.
struct CameraArea: View {
    private enum Camera { case off, on, denied, unsupported, failed }

    let isVisible: Bool
    /// Was man ohne Kamera tun kann.
    let typingHint: String
    /// Die gerade erkannte ISBN.
    var flash: String?
    let onBarcode: (String) -> Void

    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.openURL) private var openURL
    @State private var camera = Camera.off

    var body: some View {
        content
            .task(id: isVisible && scenePhase == .active) {
                await updateCamera(isActive: isVisible && scenePhase == .active)
            }
    }

    @ViewBuilder private var content: some View {
        switch camera {
        case .off:
            Color.black
                .frame(height: 260)
        case .on:
            BarcodeCamera(onBarcode: onBarcode) { camera = .failed }
                .frame(height: 260)
                .overlay {
                    // Sichtbares Zeichen zusätzlich zur Vibration
                    if let flash {
                        ZStack {
                            Rectangle()
                                .strokeBorder(Color.green, lineWidth: 6)
                            Label("ISBN \(flash)", systemImage: "checkmark.circle.fill")
                                .font(.headline)
                                .padding(12)
                                .background(.regularMaterial, in: .capsule)
                        }
                        .transition(.opacity)
                    }
                }
                .animation(.easeOut(duration: 0.15), value: flash)
                .accessibilityLabel("Kamerabild. Halte den Strichcode des Buchs davor.")
        case .denied:
            hint("Kein Zugriff auf die Kamera", "Erlaube \(AppInfo.name) in den Einstellungen, die Kamera zu verwenden.") {
                Button("Einstellungen öffnen") { openURL(URL(string: UIApplication.openSettingsURLString)!) }
                    .buttonStyle(.bordered)
            }
        case .unsupported:
            hint("Kein Scanner auf diesem Gerät", typingHint) {}
        case .failed:
            hint("Die Kamera ist gerade nicht verfügbar", "Vielleicht verwendet sie eine andere App.") {
                Button("Noch einmal versuchen") { camera = .on }
                    .buttonStyle(.bordered)
            }
        }
    }

    private func hint(_ title: String, _ text: String, @ViewBuilder action: () -> some View) -> some View {
        ContentUnavailableView {
            Label(title, systemImage: "camera")
        } description: {
            Text(text)
        } actions: {
            action()
        }
        .frame(minHeight: 260)
    }

    private func updateCamera(isActive: Bool) async {
        guard isActive else {
            if camera == .on { camera = .off }
            return
        }
        guard BarcodeCamera.isSupported else {
            camera = .unsupported
            return
        }
        let isAllowed = await AVCaptureDevice.requestAccess(for: .video)
        guard !Task.isCancelled else { return }
        camera = isAllowed ? .on : .denied
    }
}
