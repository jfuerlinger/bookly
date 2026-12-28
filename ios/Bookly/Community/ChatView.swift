import SwiftUI

struct ChatView: View {
    let id: Int
    let name: String
    let draft: String

    @Environment(CommunityModel.self) private var community
    @State private var chat: ChatModel?
    @State private var text = ""

    var body: some View {
        ScrollView {
            LazyVStack(spacing: 6) {
                if let chat {
                    if chat.hasOlder {
                        Button("Ältere anzeigen") { Task { await chat.loadOlder() } }
                            .buttonStyle(.bordered)
                    }
                    if chat.isLoaded, chat.messages.isEmpty {
                        Text("Schreib die erste Nachricht.")
                            .foregroundStyle(.secondary)
                    }
                    ForEach(Array(chat.messages.enumerated()), id: \.element.id) { index, message in
                        if index == 0 || Day(chat.messages[index - 1].sentAtUtc) != Day(message.sentAtUtc) {
                            Text(message.sentAtUtc.formatted(.dateTime.weekday(.wide).day().month(.wide).year().locale(.bookly)))
                                .font(.caption)
                                .foregroundStyle(.secondary)
                                .padding(.top, 12)
                        }
                        bubble(message)
                    }
                }
            }
            .padding()
        }
        .defaultScrollAnchor(.bottom)
        .scrollDismissesKeyboard(.interactively)
        .safeAreaInset(edge: .bottom) { input }
        .navigationTitle(name)
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            NavigationLink(value: CommunityRoute.person(id: id, name: name)) {
                Label("Profil von \(name)", systemImage: "person.crop.circle")
            }
        }
        .task {
            let chat = chat ?? ChatModel(personId: id, community: community)
            if self.chat == nil {
                self.chat = chat
                text = draft
            }
            while !Task.isCancelled, !chat.isGone {
                await chat.refresh()
                try? await Task.sleep(for: .seconds(4))
            }
        }
    }

    private func bubble(_ message: Message) -> some View {
        VStack(alignment: .trailing, spacing: 2) {
            // Keine Formatierung und keine Links aus fremdem Text
            Text(verbatim: message.text)
                .frame(minWidth: 40, alignment: .leading)
            Text(message.sentAtUtc.formatted(.dateTime.hour().minute().locale(.bookly))
                + (message.fromMe && message.readAtUtc != nil ? " · gelesen" : ""))
                .font(.caption2)
                .opacity(0.8)
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
        .foregroundStyle(message.fromMe ? AnyShapeStyle(.white) : AnyShapeStyle(.primary))
        .background(message.fromMe ? Color(hex: 0x4A40E0) : .neutralSoft, in: .rect(cornerRadius: 16))
        .frame(maxWidth: .infinity, alignment: message.fromMe ? .trailing : .leading)
        .padding(message.fromMe ? .leading : .trailing, 48)
        .accessibilityElement(children: .combine)
        .accessibilityLabel("\(message.fromMe ? "Du" : name): \(message.text)")
    }

    private var input: some View {
        VStack(alignment: .leading, spacing: 8) {
            if let error = chat?.error {
                ErrorText(error)
            }
            HStack(alignment: .bottom) {
                TextField("Nachricht", text: $text, axis: .vertical)
                    .lineLimit(1...5)
                    .padding(.horizontal, 14)
                    .padding(.vertical, 10)
                    .background(Color.neutralSoft, in: .rect(cornerRadius: 20))
                    .accessibilityIdentifier("message")
                Button("Senden", systemImage: "arrow.up.circle.fill", action: send)
                    .labelStyle(.iconOnly)
                    .font(.largeTitle)
                    .disabled(chat == nil || chat?.isSending == true || chat?.isGone == true
                        || text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
            }
        }
        .padding(.horizontal)
        .padding(.vertical, 8)
        .background(.bar)
    }

    private func send() {
        guard let chat else { return }
        let sent = text
        Task {
            // Inzwischen Weitergetipptes nicht verwerfen
            if await chat.send(sent), text == sent { text = "" }
        }
    }
}
