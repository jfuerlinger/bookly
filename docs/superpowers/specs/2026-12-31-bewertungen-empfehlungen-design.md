# Bewertungen und Empfehlungen

Stand: 31. Dezember 2026

## Ziel

Aus den eigenen Bewertungen entsteht ein Geschmacksprofil. Damit empfiehlt Bookly veröffentlichte Bücher aus der Umgebung, die ähnlich sind.

Nicht Ziel: Bewertungen anderer anzeigen oder auswerten, Empfehlungen zum Kaufen, Benutzer nach Geschmack vergleichen.

## Vorgehen

| Weg | Bewertung |
|---|---|
| Benutzer mit ähnlichen Bewertungen vergleichen | Verworfen: braucht viele Benutzer mit gemeinsamen Büchern und wertet private Bewertungen anderer aus |
| Ähnlichkeit über ein Sprachmodell | Verworfen: Kosten, Schlüssel und Daten an einen weiteren Anbieter |
| **Genres und Autoren der eigenen gut bewerteten Bücher** | Gewählt: funktioniert ab dem ersten bewerteten Buch, ist erklärbar und bleibt privat |

## Entscheidungen

- **Sterne:** Es bleibt bei 1 bis 5, neu ist ihre Bedeutung in Worten. 3 ist neutral, darunter zählt ein Genre oder Autor negativ.
- **Genres:** Feste Liste `Genre`, höchstens fünf je Buch. `GenreMapper` übersetzt die Angaben von DNB, Open Library und Google Books. `GenreWorker` ergänzt vorhandene Bücher. Selbst gewählte Genres ändert er nicht. Amazon wird dafür nicht gefragt.
- **Profil:** `TasteProfile` rechnet bei jedem Aufruf neu, gespeichert wird nichts. Wenige Bewertungen zählen weniger, damit ein einzelnes Buch nicht alles bestimmt.
- **Reihenfolge:** Treffer der Merkliste zuerst, dann nach Punkten (Autor plus Durchschnitt der Genres), bei Gleichstand nach Entfernung. Eigene Bücher fallen weg, vom selben Buch bleibt das nächste.
- **Begründung:** Jede Empfehlung nennt ihren Grund. Der Text kommt vom Server, damit Website, App, CLI und MCP-Server dasselbe sagen.
- **Sichtbarkeit:** Kandidaten kommen nur über `Community`, also ohne private, gesperrte und fremde Merklisten-Bücher.
