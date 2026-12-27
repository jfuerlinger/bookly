import Charts
import SwiftUI

struct StatsView: View {
    /// Öffnet die Bibliothek mit dieser Auswahl.
    let show: (BookQuery) -> Void

    @Environment(LibraryModel.self) private var library
    @State private var stats: LibraryStats?
    @State private var error: String?

    var body: some View {
        NavigationStack {
            List {
                if let error {
                    ErrorText(error)
                }
                if let stats {
                    content(stats)
                } else if error == nil {
                    ProgressView()
                        .frame(maxWidth: .infinity)
                }
            }
            .navigationTitle("Statistik")
            .refreshable { await load() }
        }
        .onAppear { Task { await load() } }
    }

    @ViewBuilder private func content(_ stats: LibraryStats) -> some View {
        Section {
            LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible())], spacing: 12) {
                Tile("Bücher im Regal", number(stats.ownedBooks))
                Tile("Heuer gelesen", number(stats.finishedThisYear))
                Tile("Seiten heuer", number(stats.pagesReadThisYear))
                Tile("Ø Bewertung", stats.averageRating?.formatted(
                    .number.precision(.fractionLength(1)).locale(.bookly)) ?? "–")
            }
            .listRowInsets(EdgeInsets())
            .listRowBackground(Color.clear)
        }
        Section("Gelesen pro Monat") {
            Chart(stats.finishedPerMonth) { month in
                BarMark(x: .value("Monat", date(month), unit: .month), y: .value("Bücher", month.count))
                    .foregroundStyle(.tint)
                    .cornerRadius(4)
            }
            .chartXAxis {
                AxisMarks(values: .stride(by: .month)) { _ in
                    AxisValueLabel(format: .dateTime.month(.narrow).locale(.bookly), centered: true)
                }
            }
            .chartYAxis {
                AxisMarks(values: .automatic(desiredCount: 3)) { value in
                    AxisGridLine()
                    if let count = value.as(Double.self), count == count.rounded() {
                        AxisValueLabel(count.formatted(.number.locale(.bookly)))
                    }
                }
            }
            .frame(height: 180)
            .padding(.vertical, 8)
        }
        Section("Nach Status") {
            row(.status(.unread), stats.unread)
            row(.status(.reading), stats.reading)
            row(.status(.finished), stats.finished)
            row(.status(.wishlist), stats.wishlist)
            row(.lent, stats.lent)
        }
        if !stats.topAuthors.isEmpty {
            Section("Häufigste Autoren") {
                ForEach(stats.topAuthors) { author in
                    row(author.name, author.count, BookQuery(search: author.name))
                }
            }
        }
    }

    private func row(_ filter: BookFilter, _ count: Int) -> some View {
        row(filter.label, count, BookQuery(filter: filter))
    }

    private func row(_ label: String, _ count: Int, _ query: BookQuery) -> some View {
        Button { show(query) } label: {
            LabeledContent(label, value: number(count))
                .contentShape(.rect)
        }
        .foregroundStyle(.primary)
    }

    private func number(_ value: Int) -> String {
        value.formatted(.number.locale(.bookly))
    }

    private func date(_ month: LibraryStats.Month) -> Date {
        Day(year: month.year, month: month.month, day: 1).date
    }

    private func load() async {
        do {
            stats = try await library.service.stats()
            error = nil
        } catch let failure {
            if let message = failure.userMessage { error = message }
        }
    }
}

private struct Tile: View {
    let label: String
    let value: String

    init(_ label: String, _ value: String) {
        self.label = label
        self.value = value
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(label)
                .font(.footnote)
                .foregroundStyle(.secondary)
            Text(value)
                .font(.title.bold())
                .monospacedDigit()
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding()
        .background(Color(uiColor: .secondarySystemGroupedBackground), in: .rect(cornerRadius: 16))
        .accessibilityElement(children: .combine)
    }
}
