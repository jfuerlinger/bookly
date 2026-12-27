---
name: bookly-cli-execution
description: Fuehrt die Bookly CLI aus und prueft sie. USE FOR - "bookly cli ausfuehren", "cli command testen", "bookly command run", "cli smoke test", Buecher oder Autoren ueber die Kommandozeile anlegen, suchen, aendern, loeschen. NOT FOR - API- oder UI-Aenderungen.
---

# Bookly CLI ausfuehren

Projekt: `src/Bookly.Cli`. Commands sind duenne Adapter ueber den Use Cases in `src/Bookly.Core/UseCases`.

## Voraussetzungen

- .NET SDK laut `global.json`
- Erreichbare PostgreSQL-Datenbank mit aktuellem Schema. Die API migriert beim Start, die CLI nicht.
- Verbindung ueber `BOOKLY_ConnectionStrings__DefaultConnection` oder `BOOKLY_Bookly__Database__ConnectionString`. Ohne Angabe gilt `localhost`, Datenbank `bookly_dev`. Zugangsdaten nie in Dateien im Repo schreiben.

## Ausfuehren

```bash
dotnet build src/Bookly.Cli
dotnet run --no-build --project src/Bookly.Cli -- book list --search ende --status Finished --output json
```

| Command | Optionen |
|---|---|
| `book add-by-isbn <isbn>` | `--title`, `--author` (mehrfach), `--status`, `--output` |
| `book add-manual <titel>` | `--author` (Pflicht, mehrfach), `--subtitle`, `--isbn`, `--status`, `--output` |
| `book list` | `--search`, `--status`, `--lent`, `--skip`, `--take` (max. 100), `--output` |
| `book get <id>` | `--output` |
| `book update <id>` | `--title`, `--subtitle`, `--status`, `--rating` (1 bis 5), `--output` |
| `book delete <id>` | `--force` (ohne Rueckfrage) |
| `author add <name>`, `author list`, `author get <id>`, `author update <id> --name <name>`, `author delete <id>` | `--output json` oder `table`, `--force` beim Loeschen |

- Status: `Unread`, `Reading`, `Finished`, `Wishlist` (Gross-/Kleinschreibung egal)
- Ausgabe fuer Buecher: `table` (Standard), `json`, `csv`
- Exit-Codes: `0` Erfolg, `1` Eingabefehler oder nicht gefunden, `2` Systemfehler (z. B. Datenbank)
- Fehler stehen auf stderr, Ergebnisse auf stdout

## Verifizieren

```bash
dotnet test --project tests/Bookly.Cli.Tests
```

Die Postgres-Tests brauchen eine Container-Runtime (lokal Podman).

## Fehlerbehebung

- Exit-Code 2 mit Verbindungsfehler: laeuft PostgreSQL, stimmt die Umgebungsvariable?
- `column "Status" does not exist`: Schema veraltet, die API einmal gegen diese Datenbank starten.
- `book add-by-isbn` findet nichts: Kataloge (DNB, Open Library, Google Books) kennen die ISBN nicht oder sind nicht erreichbar, dann `book add-manual --isbn`.
