import SwiftUI

/// Ein anderer Benutzer mit seinen veröffentlichten Büchern.
struct PersonView: View {
    let id: Int
    let name: String

    @Environment(CommunityModel.self) private var community
    @Environment(\.dismiss) private var dismiss
    @State private var person: Person?
    @State private var books = SharedBooksModel()
    @State private var error: String?
    @State private var isBusy = false
    @State private var isConfirmingBlock = false
    @State private var isReporting = false
    @State private var isReported = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if let error = error ?? books.error {
                    ErrorText(error)
                }
                if let person {
                    PersonLabel(person: person)
                    actions(person)
                    if isReported {
                        Label("Danke, die Meldung ist beim Betreiber. Mit „Sperren“ hörst du nichts mehr von dieser Person.", systemImage: "checkmark.circle")
                            .labelStyle(.inline)
                            .font(.callout)
                            .foregroundStyle(Color.success)
                    }
                    Text("Veröffentlichte Bücher")
                        .font(.title3.bold())
                        .accessibilityAddTraits(.isHeader)
                    if books.books?.isEmpty == true {
                        Text("\(person.name) hat noch keine Bücher veröffentlicht.")
                            .foregroundStyle(.secondary)
                    }
                    SharedBookGrid(model: books, showsOwner: false)
                } else if error == nil {
                    ProgressView()
                        .frame(maxWidth: .infinity)
                }
            }
            .padding()
        }
        .navigationTitle(name)
        .navigationBarTitleDisplayMode(.inline)
        .refreshable { await load() }
        .toolbar {
            if person != nil {
                ToolbarItem(placement: .secondaryAction) {
                    Button("Melden", systemImage: "exclamationmark.bubble") { isReporting = true }
                }
                ToolbarItem(placement: .secondaryAction) {
                    Button("Sperren", systemImage: "nosign", role: .destructive) { isConfirmingBlock = true }
                }
            }
        }
        .confirmationDialog("\(name) sperren?", isPresented: $isConfirmingBlock, titleVisibility: .visible) {
            Button("Sperren", role: .destructive) {
                run {
                    try await community.service.block(id: id)
                    dismiss()
                }
            }
        } message: {
            Text("Ihr könnt einander nicht mehr schreiben und seht keine Bücher des anderen. Eine Freundschaft endet. \(name) erfährt nichts davon, und du kannst die Sperre im Profil wieder aufheben.")
        }
        .sheet(isPresented: $isReporting) {
            ReportFormView(name: name) { reason, text in
                try await community.service.report(id: id, reason: reason, text: text)
                isReported = true
            }
        }
        .task { await load() }
    }

    private func actions(_ person: Person) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            NavigationLink(value: CommunityRoute.chat(id: id, name: person.name)) {
                Label("Nachricht", systemImage: "bubble.left")
                    .frame(maxWidth: .infinity)
            }
            .buttonStyle(.borderedProminent)

            Group {
                switch person.relationship {
                case .none:
                    friendButton("Als Freund hinzufügen", "person.badge.plus", add: true)
                case .requestSent:
                    friendButton("Anfrage zurückziehen", "arrow.uturn.backward", add: false)
                case .requestReceived:
                    friendButton("Anfrage annehmen", "checkmark", add: true)
                    friendButton("Ablehnen", "xmark", add: false)
                case .friend:
                    Label("Ihr seid Freunde", systemImage: "person.2.fill")
                        .foregroundStyle(Color.success)
                    friendButton("Freundschaft beenden", "person.badge.minus", add: false)
                }
            }
            .disabled(isBusy)
        }
        .controlSize(.large)
    }

    private func friendButton(_ title: String, _ image: String, add: Bool) -> some View {
        Button {
            run {
                if add {
                    person = try await community.service.addFriend(id: id)
                } else {
                    try await community.service.removeFriend(id: id)
                    person?.relationship = Relationship.none
                }
            }
        } label: {
            Label(title, systemImage: image)
                .frame(maxWidth: .infinity)
        }
        .buttonStyle(.bordered)
    }

    private func load() async {
        do {
            person = try await community.service.person(id: id)
            error = nil
        } catch let failure {
            if (failure as? LibraryError)?.kind == .notFound { person = nil }
            error = failure.userMessage
            return
        }
        let (service, id) = (community.service, id)
        await books.show { skip in try await service.books(ofPerson: id, skip: skip) }
    }

    private func run(_ action: @escaping () async throws -> Void) {
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                try await action()
                error = nil
            } catch let failure {
                error = failure.userMessage
            }
            await community.refresh()
        }
    }
}

private struct ReportFormView: View {
    let name: String
    let send: (ReportReason, String) async throws -> Void

    @Environment(\.dismiss) private var dismiss
    @State private var reason = ReportReason.harassment
    @State private var text = ""
    @State private var error: String?
    @State private var isBusy = false

    var body: some View {
        NavigationStack {
            Form {
                if let error {
                    ErrorText(error)
                }
                Section {
                    Picker("Grund", selection: $reason) {
                        ForEach(ReportReason.allCases) { Text($0.label).tag($0) }
                    }
                    .pickerStyle(.inline)
                }
                Section {
                    TextField("Was ist passiert? (freiwillig)", text: $text, axis: .vertical)
                        .lineLimit(4...)
                } footer: {
                    Text("Die Meldung geht an den Betreiber von \(AppInfo.name). Mit dabei sind die letzten zehn Nachrichten, die \(name) dir geschickt hat. \(name) erfährt nichts davon.")
                }
            }
            .disabled(isBusy)
            .navigationTitle("\(name) melden")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Abbrechen") { dismiss() }
                }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Abschicken", action: submit)
                        .disabled(isBusy)
                }
            }
        }
        .interactiveDismissDisabled(isBusy)
    }

    private func submit() {
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                try await send(reason, text)
                dismiss()
            } catch let failure {
                error = failure.userMessage
            }
        }
    }
}
