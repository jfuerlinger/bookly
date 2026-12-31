# Kommandozeile und KI-Assistenten

[Zurück zur Übersicht](README.md)

Alles, was Bookly kann, geht auch im Terminal mit dem Programm `bookly` und über KI-Assistenten wie Claude. Statt `https://bookly.example.com` gehört überall die Adresse deines Bookly hin.

## Programm einrichten

1. Lade die Datei für dein Gerät aus dem [Release „cli“](https://github.com/jfuerlinger/bookly/releases/tag/cli) herunter:

   | Gerät | Datei |
   |---|---|
   | Windows | `bookly-win-x64.exe` |
   | Mac mit Apple-Chip | `bookly-osx-arm64` |
   | Linux | `bookly-linux-x64` |

2. Benenne sie in `bookly` um (Windows: `bookly.exe`) und lege sie in einen Ordner, der im `PATH` steht. Am Mac und unter Linux mach sie mit `chmod +x bookly` ausführbar. Blockiert der Mac den Start, hilft `xattr -d com.apple.quarantine bookly`.
3. Melde dich an. Dafür geht der Browser auf, mit derselben Anmeldung wie bei der Website:

   ```powershell
   bookly login https://bookly.example.com
   ```

4. Bookly fragt, ob das Programm auf dein Regal zugreifen darf, und zeigt, wohin der Zugriff geht. Hast du die Anmeldung gerade selbst gestartet, wähle **Erlauben**. So sieht die [Frage](ios-app.md#anmelden) aus.

Die Anmeldung bleibt am Gerät gespeichert, bis sie abläuft oder du `bookly logout` aufrufst.

## Bücher im Terminal verwalten

![Terminal mit der Suche nach „zweig“ und den Kennzahlen der Bibliothek](bilder/kommandozeile.png)

| Aufgabe | Befehl |
|---|---|
| Buch per ISBN aufnehmen | `bookly book add-by-isbn 978-3-15-009900-1` |
| Buch über einen Link zu Amazon aufnehmen | `bookly book add-from-amazon https://www.amazon.de/dp/3150099005` |
| Buch von Hand anlegen | `bookly book add-manual "Rezepte von Oma" --author "Maria Muster"` |
| Suchen und filtern | `bookly book list --search kafka --status Unread` |
| Nach ISBN suchen | `bookly book list --search 978-3-16-148410-0` |
| Verliehene Bücher zeigen | `bookly book list --lent` |
| Ein Buch ansehen | `bookly book get 12` |
| Gelesen und bewertet | `bookly book update 12 --status Finished --rating 5` |
| Nur die Sterne ändern | `bookly book rate 12 4`, mit `""` statt der Zahl sind sie wieder weg |
| Gelesene ohne Sterne zeigen | `bookly book list --unrated` |
| Genres festlegen | `bookly book update 12 --genre Fantasy --genre Children` |
| Eigenen Geschmack ansehen | `bookly library taste` |
| Verleihen | `bookly book update 12 --lent-to Anna --lent-on 2026-12-24` |
| Zurückbekommen | `bookly book update 12 --lent-to=` |
| Coverbild speichern | `bookly book cover 12 --file cover.jpg` |
| Buch löschen | `bookly book delete 12` |
| Autoren anzeigen | `bookly author list` |
| Autor umbenennen | `bookly author update 7 --name "Michael Ende"` |
| Kennzahlen | `bookly library stats` |
| Sichern | `bookly library export --file sicherung.json` |
| Einspielen | `bookly library import sicherung.json` |

Auch andere Benutzer erreichst du im Terminal:

| Aufgabe | Befehl |
|---|---|
| Buch veröffentlichen | `bookly book update 12 --published` |
| Buch auf privat setzen | `bookly book update 12 --published=false` |
| Alle Bücher veröffentlichen | `bookly library set-visibility --published` |
| Eigenes Profil ansehen | `bookly profile get` |
| Namen wählen | `bookly profile update --name Maria` |
| Ort suchen | `bookly place find Marchtrenk` |
| Standort festlegen | `bookly profile set-location --latitude 48.19 --longitude 14.11 --place Marchtrenk` |
| Willkommenstour der Website noch einmal zeigen | `bookly profile set-welcome-tour --show` |
| Bücher in der Nähe suchen | `bookly shared nearby --search kafka --radius-km 25` |
| Empfehlungen nach dem eigenen Geschmack | `bookly shared recommend --radius-km 25` |
| Benutzer suchen | `bookly person find Anna` |
| Bücher eines Benutzers | `bookly person books 5` |
| Freundschaft anfragen oder annehmen | `bookly friend add 5` |
| Nachricht schicken | `bookly chat send 5 "Hallo Anna!"` |
| Nachrichten lesen | `bookly chat read 5` |
| Sperren und wieder aufheben | `bookly block add 5` und `bookly block remove 5` |
| Dem Betreiber melden | `bookly person report 5 --reason Spam --text "Schickt nur Werbung"` |
| Eigenes Konto löschen | `bookly account delete` |

Gründe für eine Meldung sind `Harassment` (Belästigung), `Spam` (Werbung oder Betrug), `Content` (unzulässige Inhalte) und `Other` (etwas anderes). Wer Bookly betreibt, bearbeitet Meldungen mit `bookly report list`, `bookly report close 3`, `bookly suspension list`, `bookly suspension add 5` und `bookly suspension remove 5`.

Die Nummer eines Buchs steht in `bookly book list` ganz links. `update` ändert nur, was du angibst. Mit einem leeren Wert wie bei `--lent-to=` löschst du eine Angabe.

Löschst du einen Autor, bleiben seine Bücher erhalten, nur sein Name verschwindet daraus.

Der Status heißt hier `Unread` (Ungelesen), `Reading` (Lese ich), `Finished` (Gelesen) und `Wishlist` (Merkliste).

Alle Befehle zeigt `bookly help`, die Möglichkeiten eines einzelnen Befehls `--help`:

![Hilfe zum Befehl „book list“ mit allen Optionen](bilder/kommandozeile-hilfe.png)

Für Excel oder eigene Skripte gibt es `--output csv` und `--output json`. In PowerShell teilst du lange Befehle mit einem Backtick auf:

```powershell
bookly book list `
  --status Finished `
  --take 100 `
  --output csv `
  --file gelesen.csv
```

## Claude mit Bookly verbinden

Danach kannst du zum Beispiel fragen: „Welche Bücher habe ich Anna geborgt?“ „Trag die Schachnovelle als gelesen ein.“ oder „Was könnte mir aus der Nachbarschaft gefallen?“ Claude kann dabei dasselbe wie die Kommandozeile, also auch Bücher ändern und löschen, Bücher veröffentlichen und Nachrichten schicken. Lass dir Nachrichten vor dem Senden zeigen.

**In claude.ai, auch am Handy:** Füge in den Einstellungen unter den Connectors einen eigenen Connector mit der Adresse `https://bookly.example.com/mcp` hinzu und melde dich an. Bookly fragt dabei, ob Claude auf deine Bibliothek zugreifen darf. Stimm nur zu, wenn dort **claude.ai** oder **claude.com** steht und du die Verbindung selbst gestartet hast.

**In Claude Code am PC:** Richte zuerst das Programm `bookly` samt Anmeldung ein, dann:

```powershell
claude mcp add bookly -- bookly mcp
```

Andere Programme, die MCP unterstützen, starten den Server mit dem Befehl `bookly mcp`.

## Wenn es nicht klappt

| Meldung | Lösung |
|---|---|
| „Kein Server bekannt“ | Melde dich mit `bookly login` und der Adresse an. |
| „Die Anmeldung ist abgelaufen“ | Rufe `bookly login` noch einmal auf, die Adresse ist gemerkt. |
| „Der Anmeldedienst hat die CLI nicht zugelassen“ | Am Server ist die Anmeldung für Programme nicht eingeschaltet, siehe [README](https://github.com/jfuerlinger/bookly#kommandozeile). |
| „Bookly ist unter … nicht erreichbar“ | Prüfe Internetverbindung und Adresse. |
