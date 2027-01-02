import SwiftUI
import UIKit

@main
struct BooklyApp: App {
    @State private var session = Session()

    init() {
        // SwiftUI kennt keine eigene Schrift für die großen Titel
        let style = UIFont.preferredFont(forTextStyle: .largeTitle).fontDescriptor
        if let serif = style.withDesign(.serif)?.withSymbolicTraits(.traitBold) {
            UINavigationBar.appearance().largeTitleTextAttributes = [.font: UIFont(descriptor: serif, size: 0)]
        }
    }

    var body: some Scene {
        WindowGroup {
            Group {
                #if DEBUG
                if CommandLine.arguments.contains("-share") {
                    ShareDemo()
                } else if CommandLine.arguments.contains("-share-sheet") {
                    ShareSheetDemo()
                } else if CommandLine.arguments.contains("-demo") {
                    MainView(service: DemoLibrary(), signOut: nil)
                        .preferredColorScheme(CommandLine.arguments.contains("-dark") ? .dark : nil)
                } else {
                    content
                }
                #else
                content
                #endif
            }
            .environment(\.locale, .bookly)
            .onOpenURL { ScanRequest.shared.open($0) }
        }
    }

    @ViewBuilder private var content: some View {
        if let server = session.login?.server {
            MainView(
                service: HTTPLibrary(server: server, session: session, transport: Network.transport),
                signOut: { session.signOut() })
                .id(server)
                .environment(\.helpURL, server.appending(path: "hilfe"))
                .environment(\.server, server)
        } else {
            SignInView(session: session)
        }
    }
}
