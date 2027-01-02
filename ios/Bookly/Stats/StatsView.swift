import Charts
import SwiftUI

struct StatsView: View {
    /// Öffnet die Bibliothek mit dieser Auswahl.
    let show: (BookQuery) -> Void

    @Environment(LibraryModel.self) private var library
    @Environment(\.dynamicTypeSize) private var typeSize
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
            LazyVGrid(columns: figureColumns, alignment: .leading, spacing: 20) {
                Figure("Bücher im Regal", number(stats.ownedBooks))
                Figure("Heuer gelesen", number(stats.finishedThisYear))
                Figure("Seiten heuer", number(stats.pagesReadThisYear))
                Figure("Ø Bewertung", stats.averageRating?.formatted(
                    .number.precision(.fractionLength(1)).locale(.bookly)) ?? "–")
            }
            .padding(.vertical, 8)
        }
        Section("Gelesen pro Monat") {
            Chart(stats.finishedPerMonth) { month in
                BarMark(x: .value("Monat", date(month), unit: .month), y: .value("Bücher", month.count))
                    .foregroundStyle(.tint)
                    .cornerRadius(4)
                    .annotation(position: .top, spacing: 4) {
                        if month.count > 0 {
                            Text(number(month.count))
                                .font(.caption2)
                                .monospacedDigit()
                                .foregroundStyle(.secondary)
                        }
                    }
            }
            .chartXAxis {
                AxisMarks(values: .stride(by: .month)) { _ in
                    AxisValueLabel(format: .dateTime.month(.narrow).locale(.bookly), centered: true)
                }
            }
            // Die Zahl steht über jedem Balken
            .chartYAxis(.hidden)
            .chartYScale(range: .plotDimension(endPadding: 20))
            .frame(height: 160)
            .padding(.vertical, 8)
        }
        let largest = max(stats.unread, stats.reading, stats.finished, stats.wishlist, stats.lent)
        Section("Nach Status") {
            row(.status(.unread), stats.unread, of: largest)
            row(.status(.reading), stats.reading, of: largest)
            row(.status(.finished), stats.finished, of: largest)
            row(.status(.wishlist), stats.wishlist, of: largest)
            row(.lent, stats.lent, of: largest)
        }
        if !stats.topAuthors.isEmpty {
            Section("Häufigste Autoren") {
                ForEach(stats.topAuthors) { author in
                    row(author.name, author.count, of: nil, BookQuery(search: author.name))
                }
            }
        }
    }

    private func row(_ filter: BookFilter, _ count: Int, of largest: Int) -> some View {
        row(filter.label, count, of: largest, BookQuery(filter: filter))
    }

    /// Mit `largest` zeigt ein dünner Balken das Verhältnis zur größten Zahl.
    private func row(_ label: String, _ count: Int, of largest: Int?, _ query: BookQuery) -> some View {
        Button { show(query) } label: {
            VStack(spacing: 8) {
                LabeledContent(label, value: number(count))
                    .monospacedDigit()
                if let largest {
                    ShareBar(share: largest == 0 ? 0 : Double(count) / Double(largest))
                }
            }
            .contentShape(.rect)
        }
        .foregroundStyle(.primary)
    }

    /// Bei sehr großer Schrift untereinander.
    private var figureColumns: [GridItem] {
        Array(repeating: GridItem(.flexible(), spacing: 16), count: typeSize.isAccessibilitySize ? 1 : 2)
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

private struct ShareBar: View {
    let share: Double

    var body: some View {
        Capsule()
            .fill(Color.neutralSoft)
            .overlay(alignment: .leading) {
                GeometryReader { area in
                    Capsule()
                        .fill(.tint)
                        .frame(width: area.size.width * share)
                }
            }
            .frame(height: 4)
            .accessibilityHidden(true)
    }
}

private struct Figure: View {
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
                .font(.title.weight(.semibold))
                .monospacedDigit()
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }
}
