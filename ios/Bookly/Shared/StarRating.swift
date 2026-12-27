import SwiftUI

/// Bewertung zum Antippen. Ein Tipp auf den aktuellen Wert nimmt sie zurück.
struct StarRating: View {
    let value: Int?
    let onChange: (Int?) -> Void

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
        .accessibilityValue(value.map { "\($0) von 5 Sternen" } ?? "Keine")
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
        Label("\(value)", systemImage: "star.fill")
            .labelStyle(.titleAndIcon)
            .font(.caption2.weight(.semibold))
            .foregroundStyle(Color.star)
            .accessibilityLabel("\(value) von 5 Sternen")
    }
}
