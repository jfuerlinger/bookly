# Bookly: Neuaufbau

Stand: 27. Dezember 2026

## Ziel

Bookly auf aktuellen Stand bringen, um nützliche Funktionen erweitern und für die Familie unter einer eigenen Adresse erreichbar machen.

Nicht Ziel: mehrere getrennte Bibliotheken, eigene Benutzerverwaltung. (Eine native iOS-App kam später dazu, siehe [Design](2026-12-27-ios-app-design.md).)

## Vorgehen

| Weg | Bewertung |
|---|---|
| Neu schreiben mit anderem Stack | Verworfen: der Schnitt in Use Cases war gut, die Tests wären verloren |
| Nur Versionen heben | Verworfen: Oberfläche und Funktionsumfang waren ein Prototyp |
| **Kern behalten, Rest erneuern** | Gewählt: Use Cases, Datenmodell und Kataloganbindung bleiben, Oberfläche, API und Betrieb sind neu |

## Entscheidungen

- **.NET 11 statt 10 LTS:** Beide werden bis November 2028 gepflegt, 11 ist aktueller.
- **Blazor Server bleibt:** Eine Familie braucht keine Offline-Fähigkeit. Es entfällt ein eigenes Frontend samt Build. Vorab-Rendern ist aus, damit Daten nicht doppelt geladen werden.
- **Login über Cloudflare Access:** Bookly prüft das signierte Token selbst. Wer den Container am Tunnel vorbei erreicht, wird abgewiesen.
- **API nur intern, mit gemeinsamem Schlüssel:** Andere Container am selben Host können nichts lesen oder ändern. Apps erreichen sie über `/api/library/*` der UI, mit derselben Anmeldung wie die Seiten.
- **ISBN ist optional:** Früher bekamen Bücher ohne ISBN eine erfundene Nummer. Die Migration entfernt diese.
- **Reihenfolge der Kataloge:** Deutsche Nationalbibliothek, Open Library, Google Books (bei fremdsprachigen Verlagen, also nicht 978-3, Open Library vor der Nationalbibliothek), zuletzt Amazon (abschaltbar). Der erste Treffer gewinnt, die anderen füllen nur Lücken wie Cover und Beschreibung. Cover der Nationalbibliothek werden wegen der Lizenz nicht verwendet.
- **Cover liegen in der eigenen Datenbank:** Direkt vom Katalog geladen dauerte jedes Bild wegen mehrerer Weiterleitungen spürbar lange. Bookly lädt es einmal herunter (nur von bekannten Bildservern) und liefert es mit unbegrenzter Cache-Dauer aus. Fehlt im Katalog ein Cover, werden die Quellen hinter `ICoverFinder` gefragt, derzeit Amazons Bildserver (abschaltbar) und Google Books ohne Schlüssel. Ein Hintergrunddienst holt fehlende Cover nach: nach einem Fehler in einer Stunde, ohne Treffer in sieben Tagen erneut.
- **Scanner:** zxing-wasm, selbst ausgeliefert und erst beim Start der Kamera geladen. Funktioniert damit auch am iPhone, das keinen eingebauten Strichcodeleser im Browser hat.
- **Keine fremden Server im Browser:** Schriften, Icons und Scanner liegen im Projekt, die Content Security Policy erlaubt nichts von außen.
- **Migration beim Start:** Es läuft genau eine Instanz, EF Core sperrt zusätzlich die Datenbank.
- **Lokale Datenbank bleibt auf PostgreSQL 17:** Das vorhandene Entwicklungs-Volume würde mit 18 nicht starten. Tests und Betrieb verwenden 18.

## Rückweg

Images sind zusätzlich mit der Commit-Nummer getaggt. Die Migration hat einen Rückweg, dabei gehen Lesestatus, Bewertungen, Notizen und Verleih verloren. Vorher exportieren.
