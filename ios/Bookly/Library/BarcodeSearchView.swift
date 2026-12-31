import SwiftUI

/// Liest einen Strichcode, um das Buch in der eigenen Bibliothek zu suchen. Aufgenommen wird dabei nichts.
struct BarcodeSearchView: View {
    let onISBN: (String) -> Void

    @Environment(\.dismiss) private var dismiss
    @State private var isDone = false

    var body: some View {
        NavigationStack {
            VStack(spacing: 16) {
                CameraArea(isVisible: !isDone, typingHint: "Tippe die ISBN in das Suchfeld der Bibliothek.", onBarcode: recognize)
                    .clipShape(.rect(cornerRadius: 12))
                Text("Halte den Strichcode vor die Kamera. \(AppInfo.name) zeigt dir, ob du das Buch schon hast.")
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                Spacer(minLength: 0)
            }
            .padding()
            .navigationTitle("Strichcode suchen")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Abbrechen") { dismiss() }
                }
            }
        }
        .presentationDetents([.medium, .large])
    }

    private func recognize(_ payload: String) {
        // Bis das Fenster zu ist, meldet die Kamera denselben Code noch öfter
        guard !isDone, let isbn = ISBN.fromBarcode(payload) else { return }
        isDone = true
        onISBN(isbn)
        dismiss()
    }
}
