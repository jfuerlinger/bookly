import SafariServices
import SwiftUI

/// Das Benutzerhandbuch der Web-App, ohne Bookly zu verlassen.
/// Safari teilt seine Anmeldung nicht mit der App, daher ist beim ersten Öffnen noch einmal eine Anmeldung nötig.
private struct HelpView: UIViewControllerRepresentable {
    let url: URL

    func makeUIViewController(context: Context) -> SFSafariViewController {
        SFSafariViewController(url: url)
    }

    func updateUIViewController(_ controller: SFSafariViewController, context: Context) {}
}

extension EnvironmentValues {
    /// Adresse des Handbuchs, nil in der Beispielbibliothek.
    @Entry var helpURL: URL?
}

private struct HelpSheet: ViewModifier {
    @Binding var isPresented: Bool
    let chapter: String?

    @Environment(\.helpURL) private var url

    func body(content: Content) -> some View {
        content.sheet(isPresented: $isPresented) {
            if let url {
                HelpView(url: chapter.map { url.appending(path: $0) } ?? url)
                    .ignoresSafeArea()
            }
        }
    }
}

extension View {
    func help(isPresented: Binding<Bool>, chapter: String? = nil) -> some View {
        modifier(HelpSheet(isPresented: isPresented, chapter: chapter))
    }
}
