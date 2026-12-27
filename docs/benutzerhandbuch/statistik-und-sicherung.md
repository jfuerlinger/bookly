# Statistik und Sicherung

[Zurück zur Übersicht](README.md)

## Statistik

![Statistikseite mit Kennzahlen, gelesenen Büchern pro Monat, Status und häufigsten Autoren](bilder/statistik.png)

| Anzeige | Was gezählt wird |
|---|---|
| **Bücher im Regal** | Alle Bücher außer der Merkliste |
| **Heuer gelesen**, **Seiten heuer** | Bücher mit Status „Gelesen“ und einem Enddatum in diesem Jahr |
| **Ø Bewertung** | Durchschnitt aller Bücher mit Sternen |
| **Gelesen pro Monat** | Die letzten zwölf Monate, nach Enddatum |
| **Nach Status**, **Häufigste Autoren** | Ein Klick auf den Namen zeigt die passenden Bücher |

Fehlt ein gelesenes Buch in der Jahreszahl, prüfe unter **Bearbeiten** das Feld **Beendet am**. Fehlende Seiten kannst du dort ebenfalls nachtragen.

## Sichern

![Bereich „Sichern und übertragen“ mit den Schaltflächen „Exportieren“ und „Importieren“](bilder/sichern.png)

**Exportieren** lädt die ganze Bibliothek als eine Datei herunter, samt Notizen, Bewertungen und Verleih. Die Datei heißt zum Beispiel `bookly-2026-12-27.json`. Coverbilder sind nur als Link enthalten.

## Einspielen

1. Wähle **Importieren** und dann die Exportdatei (höchstens 20 MB).
2. Bookly zeigt, wie viele Bücher neu, schon vorhanden oder ungültig waren.

Der Import ergänzt nur fehlende Bücher. Vorhandene bleiben, wie sie sind, auch wenn in der Datei etwas anderes steht. Bücher ohne ISBN erkennt Bookly an Titel und Autor. Importierte Bücher sind immer privat, auch wenn sie vorher veröffentlicht waren.
