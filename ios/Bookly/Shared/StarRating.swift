import SwiftUI

/// Bewertung zum Antippen. Ein Tipp auf den aktuellen Wert nimmt sie zurück.
struct StarRating: View {
    let value: Int?
    let onChange: (Int?) -> Void

    /// Dieselben Worte wie auf der Website.
    static func meaning(_ rating: Int?) -> String {
        switch rating {
        case 1: "Gar nicht mein Fall"
        case 2: "Nicht so meins"
        case 3: "Ganz in Ordnung"
        case 4: "Hat mir gut gefallen"
        case 5: "Großartig"
        default: "Wie hat es dir gefallen?"
        }
    }

    var body: some View {
        HStack(spacing: 4) {
            ForEach(1...5, id: \.self) { star in
                Button {
                    onChange(star == value ? nil : star)
                } label: {
                    Image(systemName: star <= (value ?? 0) ? "star.fill" : "star")
                        .font(.title2)
                        .foregroundStyle(Color.star)
                        .frame(minWidth: 44, minHeight: 44)
                }
                .buttonStyle(.plain)
            }
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("Bewertung")
        .accessibilityValue(value.map { "\($0) von 5 Sternen, \(Self.meaning($0))" } ?? "Keine")
        .accessibilityAdjustableAction { direction in
            switch direction {
            case .increment: onChange(min((value ?? 0) + 1, 5))
            case .decrement: onChange((value ?? 0) <= 1 ? nil : value! - 1)
            @unknown default: break
            }
        }
    }
}

struct SmallStars: View {
    let value: Int

    var body: some View {
        HStack(spacing: 2) {
            Image(systemName: "star.fill")
                .foregroundStyle(Color.star)
            // Als kleine Schrift wäre die Sternfarbe zu blass
            Text("\(value)")
                .foregroundStyle(Color.warning)
        }
        .font(.caption2.weight(.semibold))
        .accessibilityElement(children: .ignore)
            .accessibilityLabel("\(value) von 5 Sternen")
    }
}
