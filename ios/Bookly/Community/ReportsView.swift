import SwiftUI

/// Meldungen und Kontosperren, nur für den Betreiber.
struct ReportsView: View {
    @Environment(CommunityModel.self) private var community
    @State private var reports: [Report]?
    @State private var suspended: [SuspendedPerson] = []
    @State private var error: String?
    @State private var isBusy = false

    var body: some View {
        List {
            if let error {
                ErrorText(error)
            }
            if let reports {
                if reports.isEmpty {
                    Text("Keine offenen Meldungen.")
                        .foregroundStyle(.secondary)
                }
                ForEach(reports) { section($0) }
                suspensions
            } else if error == nil {
                ProgressView()
                    .frame(maxWidth: .infinity)
            }
        }
        .disabled(isBusy)
        .navigationTitle("Meldungen")
        .refreshable { await load() }
        .task { await load() }
    }

    private func section(_ report: Report) -> some View {
        Section(report.personName) {
            VStack(alignment: .leading, spacing: 4) {
                Text(report.reason.label)
                    .font(.headline)
                Text("Gemeldet von \(report.reportedBy ?? "einem gelöschten Konto") am \(Day(report.createdAtUtc).longText)")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                if let text = report.text {
                    Text(verbatim: text)
                }
            }
            if let messages = report.messages {
                VStack(alignment: .leading, spacing: 4) {
                    Text("Letzte Nachrichten von \(report.personName)")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                    Text(verbatim: messages)
                }
            }
            if report.isSuspended {
                Label("Konto gesperrt", systemImage: "nosign")
            } else {
                Button("Konto sperren", systemImage: "nosign", role: .destructive) {
                    run { try await community.service.suspend(id: report.personId) }
                }
            }
            Button("Erledigt", systemImage: "checkmark") {
                run { try await community.service.closeReport(id: report.id) }
            }
        }
    }

    private var suspensions: some View {
        Section {
            if suspended.isEmpty {
                Text("Kein Konto ist gesperrt.")
                    .foregroundStyle(.secondary)
            }
            ForEach(suspended) { person in
                HStack {
                    LabeledContent(person.name, value: "seit \(Day(person.suspendedAtUtc).longText)")
                    Button("Aufheben") { run { try await community.service.reinstate(id: person.id) } }
                        .buttonStyle(.borderless)
                        .accessibilityLabel("Kontosperre von \(person.name) aufheben")
                }
            }
        } header: {
            Text("Gesperrte Konten")
        } footer: {
            Text("Ein gesperrtes Konto kann nichts mehr tun und ist für alle unsichtbar. Seine Daten bleiben erhalten.")
        }
    }

    private func load() async {
        do {
            reports = try await community.service.reports()
            suspended = try await community.service.suspended()
            error = nil
        } catch let failure {
            if let message = failure.userMessage { error = message }
        }
    }

    private func run(_ action: @escaping () async throws -> Void) {
        isBusy = true
        Task {
            defer { isBusy = false }
            do {
                try await action()
                await load()
            } catch let failure {
                error = failure.userMessage
            }
            await community.refresh()
        }
    }
}
