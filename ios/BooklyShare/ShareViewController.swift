import SwiftUI
import UIKit
import UniformTypeIdentifiers

/// Eingang aus dem Teilen-Menü anderer Apps, siehe Config/Share-Info.plist.
final class ShareViewController: UIViewController {
    override func viewDidLoad() {
        super.viewDidLoad()

        let session = Session()
        let service = session.login.map {
            HTTPLibrary(server: $0.server, session: session, transport: Network.transport)
        }
        let model = ShareModel(service: service)
        let content = UIHostingController(rootView: ShareView(model: model) { [weak self] in
            self?.extensionContext?.completeRequest(returningItems: nil, completionHandler: nil)
        })
        addChild(content)
        content.view.frame = view.bounds
        content.view.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        view.addSubview(content.view)
        content.didMove(toParent: self)

        Task { await model.add(SharedLinks.find(in: await sharedTexts())) }
    }

    /// Amazon teilt je nach Version eine Adresse, einen Text mit der Adresse darin oder beides.
    private func sharedTexts() async -> [String] {
        let items = (extensionContext?.inputItems ?? []).compactMap { $0 as? NSExtensionItem }
        var texts: [String] = []
        for provider in items.flatMap({ $0.attachments ?? [] }) {
            if provider.hasItemConformingToTypeIdentifier(UTType.url.identifier) {
                if let url = await Self.load(URL.self, from: provider) { texts.append(url.absoluteString) }
            } else if provider.canLoadObject(ofClass: String.self) {
                if let text = await Self.load(String.self, from: provider) { texts.append(text) }
            }
        }
        return texts + items.compactMap { $0.attributedContentText?.string }
    }

    private static func load<T: _ObjectiveCBridgeable & Sendable>(_ type: T.Type, from provider: NSItemProvider) async -> T?
    where T._ObjectiveCType: NSItemProviderReading {
        await withCheckedContinuation { continuation in
            _ = provider.loadObject(ofClass: type) { @Sendable value, _ in continuation.resume(returning: value) }
        }
    }
}
