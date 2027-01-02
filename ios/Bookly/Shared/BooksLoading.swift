import SwiftUI

/// Leere Rahmen, solange Bücher geladen werden. So springt die Seite nicht, wenn sie da sind.
struct BooksLoading: View {
    let text: String

    init(_ text: String) {
        self.text = text
    }

    var body: some View {
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 104), spacing: 16, alignment: .top)], spacing: 24) {
            ForEach(0..<9, id: \.self) { _ in
                VStack(alignment: .leading, spacing: 8) {
                    Color.neutralSoft
                        .aspectRatio(3 / 4, contentMode: .fit)
                        .clipShape(.rect(cornerRadius: 12))
                    Capsule()
                        .fill(Color.neutralSoft)
                        .frame(height: 10)
                    Capsule()
                        .fill(Color.neutralSoft)
                        .frame(height: 10)
                        .padding(.trailing, 32)
                }
            }
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(text)
    }
}
