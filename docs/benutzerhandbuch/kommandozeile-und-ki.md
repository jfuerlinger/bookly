# Kommandozeile und KI-Assistenten

[Zurück zur Übersicht](README.md)

Alles, was Bookly kann, geht auch im Terminal mit dem Programm `bookly` und über KI-Assistenten wie Claude. Statt `https://bookly.example.com` gehört überall die Adresse eures eigenen Bookly hin.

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

Die Anmeldung bleibt am Gerät gespeichert, bis sie abläuft oder du `bookly logout` aufrufst.

## Bücher im Terminal verwalten

![Terminal mit der Suche nach „zweig“ und den Kennzahlen der Bibliothek](bilder/kommandozeile.png)

| Aufgabe | Befehl |
|---|---|
| Buch per ISBN aufnehmen | `bookly book add-by-isbn 978-3-15-009900-1` |
| Buch von Hand anlegen | `bookly book add-manual "Rezepte von Oma" --author "Maria Muster"` |
| Suchen und filtern | `bookly book list --search kafka --status Unread` |
| Verliehene Bücher zeigen | `bookly book list --lent` |
| Ein Buch ansehen | `bookly book get 12` |
| Gelesen und bewertet | `bookly book update 12 --status Finished --rating 5` |
| Verleihen | `bookly book update 12 --lent-to Anna --lent-on 2026-12-24` |
| Zurückbekommen | `bookly book update 12 --lent-to=` |
| Coverbild speichern | `bookly book cover 12 --file cover.jpg` |
| Buch löschen | `bookly book delete 12` |
| Autoren anzeigen | `bookly author list` |
| Autor umbenennen | `bookly author update 7 --name "Michael Ende"` |
| Kennzahlen | `bookly library stats` |
| Sichern | `bookly library export --file sicherung.json` |
| Einspielen | `bookly library import sicherung.json` |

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

Danach kannst du zum Beispiel fragen: „Welche Bücher habe ich Anna geborgt?“ oder „Trag die Schachnovelle als gelesen ein.“ Claude kann dabei dasselbe wie die Kommandozeile, also auch Bücher ändern und löschen.

**In claude.ai, auch am Handy:** Füge in den Einstellungen unter den Connectors einen eigenen Connector mit der Adresse `https://bookly.example.com/mcp` hinzu und melde dich an.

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
