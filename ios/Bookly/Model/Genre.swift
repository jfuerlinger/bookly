import Foundation

/// Die Genres kommen als Namen vom Server. Neue, die diese Version nicht kennt, werden nur nicht angezeigt.
nonisolated enum Genre {
    private static let labels = [
        "Novel": "Romane & Erzählungen",
        "Classic": "Klassiker",
        "Crime": "Krimi & Thriller",
        "Fantasy": "Fantasy",
        "ScienceFiction": "Science-Fiction",
        "Historical": "Historische Romane",
        "Romance": "Liebesromane",
        "Humor": "Humor",
        "Comic": "Comics & Manga",
        "Poetry": "Lyrik & Theater",
        "Children": "Kinderbücher",
        "YoungAdult": "Jugendbücher",
        "Biography": "Biografien",
        "History": "Geschichte",
        "Society": "Politik & Wirtschaft",
        "Philosophy": "Philosophie & Religion",
        "Psychology": "Psychologie",
        "Science": "Natur & Technik",
        "Computing": "Computer & Internet",
        "Art": "Kunst & Musik",
        "Guide": "Ratgeber",
        "Cooking": "Kochen & Backen",
        "Travel": "Reisen",
        "Learning": "Schule & Lernen",
    ]

    static func text(_ genres: [String]?) -> String? {
        let known = (genres ?? []).compactMap { labels[$0] }
        return known.isEmpty ? nil : known.joined(separator: ", ")
    }
}
