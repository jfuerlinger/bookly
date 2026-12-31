import AuthenticationServices
import SwiftUI

struct SignInView: View {
    let session: Session

    @AppStorage("server") private var address = AppInfo.server ?? ""
    /// Nur wer Bookly selbst betreibt, braucht das Feld.
    @State private var isChoosingServer = AppInfo.server == nil
    @State private var error: String?
    @State private var busy = false
    @Environment(\.webAuthenticationSession) private var browser

    var body: some View {
        ScrollView {
            VStack(spacing: 24) {
                Image(systemName: "books.vertical.fill")
                    .font(.system(size: 64))
                    .foregroundStyle(.tint)
                    .accessibilityHidden(true)
                VStack(spacing: 8) {
                    Text("Willkommen bei \(AppInfo.name)")
                        .font(.largeTitle.bold())
                    Text(isChoosingServer
                        ? "Gib die Adresse deiner Bibliothek ein. Danach meldest du dich wie im Browser an."
                        : "Scanne deine Bücher, behalte den Überblick und teile sie mit anderen in deiner Nähe.")
                        .foregroundStyle(.secondary)
                }
                .multilineTextAlignment(.center)

                if let notice = session.notice, error == nil {
                    Label(notice, systemImage: "info.circle")
                        .font(.callout)
                }

                VStack(alignment: .leading, spacing: 12) {
                    if isChoosingServer {
                        TextField("books.example.com", text: $address)
                            .textFieldStyle(.plain)
                            .padding(.horizontal, 16)
                            .frame(minHeight: 50)
                            .background(Color.neutralSoft, in: .rect(cornerRadius: 12))
                            .textContentType(.URL)
                            .keyboardType(.URL)
                            .textInputAutocapitalization(.never)
                            .autocorrectionDisabled()
                            .submitLabel(.go)
                            .onSubmit(signIn)
                            .accessibilityLabel("Adresse der Bibliothek")
                            .accessibilityIdentifier("server")
                    }
                    if let error {
                        ErrorText(error)
                    }
                    Button(action: signIn) {
                        HStack {
                            if busy { ProgressView() }
                            Text(busy ? "Wird verbunden …" : "Anmelden")
                        }
                        .frame(maxWidth: .infinity)
                    }
                    .buttonStyle(.borderedProminent)
                    .controlSize(.large)
                    .disabled(busy || address.trimmingCharacters(in: .whitespaces).isEmpty)
                    if !isChoosingServer {
                        Button("Eigenen Server verwenden") { isChoosingServer = true }
                            .font(.callout)
                            .frame(maxWidth: .infinity, minHeight: 44)
                            .disabled(busy)
                    }
                }
                if !isChoosingServer, let server = Session.server(from: address) {
                    ViewThatFits {
                        HStack(spacing: 20) { LegalLinks(server: server) }
                        VStack(spacing: 12) { LegalLinks(server: server) }
                    }
                    .font(.footnote)
                }
            }
            .padding(24)
            .frame(maxWidth: 480)
            .frame(maxWidth: .infinity)
        }
        .onAppear {
            // Wer schon einen anderen Server verwendet hat, soll sehen, wohin es geht
            if address != AppInfo.server { isChoosingServer = true }
        }
        .defaultScrollAnchor(.center)
        .scrollBounceBehavior(.basedOnSize)
    }

    private func signIn() {
        guard !busy else { return }
        busy = true
        error = nil
        Task {
            defer { busy = false }
            do {
                try await session.signIn(address: address) { url in
                    try await browser.authenticate(
                        using: url, callback: .customScheme(OAuth.callbackScheme), additionalHeaderFields: [:])
                }
            } catch let failure as ASWebAuthenticationSessionError where failure.code == .canceledLogin {
                // Selbst abgebrochen
            } catch let failure {
                error = failure.userMessage
            }
        }
    }
}
