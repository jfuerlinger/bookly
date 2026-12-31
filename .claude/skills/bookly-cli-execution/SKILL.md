---
name: bookly-cli-execution
description: 'Fuehrt die Bookly CLI und ihren MCP-Server aus und prueft sie. USE FOR - "bookly cli ausfuehren", "cli command testen", "bookly command run", "cli smoke test", "bookly mcp", Buecher oder Autoren ueber die Kommandozeile anlegen, suchen, aendern, loeschen, Bibliothek exportieren oder importieren. NOT FOR - API- oder UI-Aenderungen.'
---

# Bookly CLI ausfuehren

Projekt: `src/Bookly.Cli`, Programmname `bookly`. Die CLI spricht nur mit der HTTP-API. Verben, Parameter und Hilfe entstehen aus `src/Bookly.Client/Verbs/VerbCatalog.cs`, dieselbe Quelle nutzt der MCP-Server (`src/Bookly.Mcp`).

## Voraussetzungen

- .NET SDK laut `global.json`
- Eine laufende API, z. B. lokal ueber `aspire start` auf `http://localhost:5199`
- Adresse ueber `BOOKLY_SERVER` oder `bookly login <adresse>`; `BOOKLY_API_KEY` und `BOOKLY_USER` (E-Mail-Adresse des Benutzers) nur fuer direkten Zugriff auf eine geschuetzte API. Schluessel nie in Dateien im Repo schreiben.
- `BOOKLY_CONFIG_DIR` verlegt die gespeicherte Anmeldung, praktisch fuer Tests.

## Ausfuehren

```bash
dotnet build src/Bookly.Cli
export BOOKLY_SERVER=http://localhost:5199
dotnet run --no-build --project src/Bookly.Cli -- book list --search ende --status Finished --output json
dotnet run --no-build --project src/Bookly.Cli -- book list --search 978-3-16-148410-0
```

| Command | Zweck |
|---|---|
| `book add-by-isbn <isbn>` | Anlegen mit Daten aus den Katalogen; `--status`, `--title`, `--author` |
| `book add-from-amazon <link>` | Anlegen ueber einen Link zu Amazon, auch einen kurzen (`https://amzn.eu/d/...`); `--status` |
| `book add-manual <title>` | Von Hand anlegen, alle Felder als Optionen |
| `book list` | `--search`, `--status`, `--lent`, `--published`, `--unrated`, `--sort`, `--skip`, `--take` |
| `book get <id>`, `book delete <id>` | Anzeigen, loeschen |
| `book cover <id> --file <datei>` | Coverbild speichern |
| `book update <id>` | Nur genannte Felder aendern, `--lent-to ""` leert ein Feld |
| `book rate <id> <1-5>` | Sterne vergeben, `""` nimmt sie zurueck |
| `library taste`, `shared recommend` | Geschmack laut eigenen Bewertungen, passende Buecher in der Naehe |
| `author add <name>`, `author list`, `author get <id>`, `author update <id> --name <name>`, `author delete <id>` | Autoren |
| `library set-visibility --published` | Alle Buecher veroeffentlichen, `--published=false` macht alle privat; einzeln ueber `book update` |
| `profile get`, `profile update --name`, `profile set-location`, `profile clear-location`, `profile set-welcome-tour --show[=false]`, `place find <ort>` | Eigenes Profil, Standort und Willkommenstour der Website |
| `shared nearby`, `shared get <id>`, `person find <name>`, `person get <id>`, `person books <id>` | Andere Benutzer und ihre veroeffentlichten Buecher |
| `friend list`, `friend add <id>`, `friend remove <id>`, `block list`, `block add <id>`, `block remove <id>` | Freunde und Sperrliste |
| `person report <id> --reason <grund>`, `account delete` | Dem Betreiber melden, eigenes Konto endgueltig loeschen (nur auf ausdruecklichen Wunsch) |
| `report list`, `report close <id>`, `suspension list`, `suspension add <id>`, `suspension remove <id>` | Meldungen und Kontosperren, nur fuer den Betreiber |
| `chat list`, `chat read <id>`, `chat send <id> <text>`, `chat mark-read <id>` | Nachrichten; vor dem Senden nachfragen |
| `library stats`, `library export`, `library import <datei>` | Kennzahlen, Sicherung (`-` liest von der Standardeingabe) |
| `login <adresse>`, `logout`, `mcp` | Anmeldung per Browser, MCP-Server ueber stdio |

Die vollstaendigen Optionen zeigt `bookly <bereich> <befehl> --help`; sie hier nicht doppelt pflegen.

- Fuer alle Verben: `--output table|json|csv`, `--file <datei>`; beim Loeschen `--force` ohne Rueckfrage
- `--output json` liefert die Antwort der API: Listen als `items` mit `totalCount`, `add-by-isbn` und `add-from-amazon` als `alreadyExisted` und `book`
- Exit-Codes: `0` Erfolg, `1` Eingabefehler, nicht gefunden oder abgebrochen, `2` Server nicht erreichbar oder fehlerhaft, `3` nicht angemeldet
- Fehler und Rueckfragen stehen auf stderr, Ergebnisse auf stdout

## Verifizieren

```bash
dotnet test --project tests/Bookly.Cli.Tests
```

Die Tests starten die echte API mit PostgreSQL und brauchen eine Container-Runtime (lokal Podman). `ParityTests` schlaegt fehl, wenn die API etwas kann, das im Verb-Katalog fehlt.

## Fehlerbehebung

- Exit-Code 3 trotz lokaler API: Die API laeuft mit `InternalApi:Key`, dann `BOOKLY_API_KEY` und `BOOKLY_USER` setzen.
- `Der Anmeldedienst hat die CLI nicht zugelassen`: In Cloudflare Access fehlt „Allow loopback clients“ bei Managed OAuth.
- `book add-from-amazon` meldet, dass Amazon nicht verraet, welches Buch es ist: Amazon sperrt die Abfrage oder `Amazon__Enabled` ist aus (lokal der Standard). Volle Links zu gedruckten Buechern (`/dp/<ISBN-10>`) gehen immer.
- `book add-by-isbn` findet nichts: Die Kataloge kennen die ISBN nicht oder sind nicht erreichbar, dann `book add-manual --isbn`.
