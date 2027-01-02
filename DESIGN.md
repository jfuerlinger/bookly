# Gestaltung

Bookly soll ruhig wirken. Die Farbe kommt von den Covern, alles andere tritt zurück. Diese Regeln gelten für die Website (`src/Bookly.Ui/wwwroot/app.css`) und die iPhone-App (`ios/Bookly/Shared/Theme.swift`).

## Farbe

- Ein Akzent: gedämpftes Blaugrau (`--primary`, `AccentColor`). Er zeigt nur Auswahl, Links und die wichtigste Aktion.
- Grün, Ocker und Rot stehen für Erfolg, Hinweis und Fehler, nie als Schmuck. Der Stern hat seine eigene Farbe (`--star`), kleine Ziffern daneben stehen in `--warning`, weil die Sternfarbe dafür zu blass ist.
- Keine Verläufe, keine bunten Schilder. Ein Status ist schlichter Text.
- Jede Farbe gibt es hell und dunkel. Text erreicht mindestens 4,5:1, Ränder von Eingabefeldern 3:1.
- Wer eine Farbe ändert, ändert sie in `app.css`, `Theme.swift`, `PlainPage.cs` und den Symbolen.

## Schrift

| Wofür | Website | iPhone |
|---|---|---|
| Überschriften der Seite und Buchtitel | Literata (`--font-title`) | New York (`Font.serif`) |
| Alles, was man liest oder bedient | Manrope (`--font-body`) | San Francisco |

Auf dem iPhone werden nur Textstile verwendet, keine festen Größen, damit die eingestellte Schriftgröße gilt.

## Cover

- In Listen steht jedes Buch im gleich großen Rahmen (3:4). Das Cover ist immer ganz zu sehen, nie abgeschnitten.
- Auf der Buchseite liegt das Cover auf einer Fläche mit einem Hauch seiner eigenen Farbe: `cover-tint.js` und `BookHeader.swift` rechnen gleich, hell 24 %, dunkel 30 %.
- Solange Bücher laden, stehen leere Rahmen da und kein Kreisel (`BooksLoading`).

## Aufbau

- Eine Karte pro Seite statt vieler. Was zusammengehört, steht in einer `.panel` mit dünnen Trennlinien.
- Kennzahlen stehen als eine Gruppe nebeneinander, nicht in einzelnen Kacheln. Diagramme tragen ihre Zahlen selbst und brauchen keine Achse.
- Seitentitel links, was die ganze Seite betrifft (Anzahl, Sortierung, Umkreis, Abmelden) rechts daneben, am Handy darunter.
- Alles zum Antippen ist mindestens 44 × 44 Punkte groß.
- Symbole kommen aus `Icon.razor` oder SF Symbols, nie als Schriftzeichen.

## Erkennungszeichen

Das Bücherregal mit dem schrägen Buch steht auf der Anmeldeseite (`LoginShelf.cs`), im App-Symbol (`ios/AppIcon/render.cjs`) und auf dem ersten Bildschirm der App (`Bookshelf.swift`).
