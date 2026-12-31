import SwiftUI

/// Alle Chats und der Weg zu den Freunden.
struct MessagesView: View {
    @Environment(CommunityModel.self) private var community
    @State private var conversations: [Conversation]?
    @State private var error: String?

    var body: some View {
        NavigationStack {
            List {
                if let error {
                    ErrorText(error)
                }
                Section {
                    NavigationLink(value: CommunityRoute.friends) {
                        Label("Freunde", systemImage: "person.2")
                    }
                    .badge(community.profile?.friendRequests ?? 0)
                }
                if let conversations {
                    Section("Chats") {
                        if conversations.isEmpty {
                            Text("Noch keine Nachrichten. Frag jemanden nach einem Buch in der Nähe oder schreib deinen Freunden.")
                                .foregroundStyle(.secondary)
                        }
                        ForEach(conversations) { chat in
                            NavigationLink(value: CommunityRoute.chat(id: chat.personId, name: chat.personName)) { row(chat) }
                        }
                    }
                } else if error == nil {
                    ProgressView()
                        .frame(maxWidth: .infinity)
                }
            }
            .navigationTitle("Nachrichten")
            .communityDestinations()
            .refreshable { await load() }
            // Die Zahlen am Symbol ändern sich, sobald etwas Neues da ist
            .onChange(of: community.profile) { Task { await load() } }
            .onAppear { Task { await load() } }
        }
    }

    private func row(_ chat: Conversation) -> some View {
        HStack(spacing: 12) {
            Avatar(id: chat.personId, name: chat.personName)
            VStack(alignment: .leading) {
                HStack(alignment: .firstTextBaseline) {
                    Text(chat.personName)
                        .font(.headline)
                    Spacer()
                    Text(when(chat.lastMessage.sentAtUtc))
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                Text((chat.lastMessage.fromMe ? "Du: " : "") + chat.lastMessage.text)
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
        }
        .badge(chat.unreadCount)
        .accessibilityElement(children: .combine)
    }

    private func when(_ date: Date) -> String {
        Calendar.current.isDateInToday(date)
            ? date.formatted(.dateTime.hour().minute().locale(.bookly))
            : date.formatted(.dateTime.day().month().year().locale(.bookly))
    }

    private func load() async {
        do {
            conversations = try await community.service.conversations()
            error = nil
        } catch let failure {
            if let message = failure.userMessage { error = message }
        }
    }
}
