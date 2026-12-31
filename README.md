# Bookly

Die Bibliothek für zu Hause: Bücher per Handykamera erfassen, den Überblick über Gelesenes behalten und wissen, wer sich was ausgeborgt hat.

## Funktionen

- Strichcode mit der Kamera scannen, auch mehrere Bücher hintereinander (Vibration, Signalton oder Einblendung bei jeder erkannten ISBN), oder die ISBN eintippen
- Buchdaten automatisch aus der Deutschen Nationalbibliothek, Open Library und Google Books, Amazon ergänzt Lücken
- Cover werden gesucht, gespeichert und aus dem eigenen Bestand angezeigt
- Bücher ohne ISBN von Hand anlegen
- Lesestatus, Bewertung, Notizen und Merkliste
- Verleih: wer hat welches Buch seit wann
- Eigene Bibliothek für jeden angemeldeten Benutzer
- Bücher einzeln oder alle veröffentlichen, sonst bleiben sie privat
- Veröffentlichte Bücher anderer Benutzer im Umkreis des eigenen Standorts finden
- Bücher bewerten und daraus Empfehlungen aus der Umgebung bekommen, mit Begründung
- Freunde, Chat und persönliche Sperrliste
- Suche, Filter, Sortierung und Statistik
- Export und Import der gesamten Bibliothek als JSON
- Für Handy und PC, hell und dunkel, als App am Startbildschirm installierbar
- Native [App für iPhone und iPad](ios/README.md), Schritte und Texte für den [App Store](docs/app-store.md)
- Kommandozeile (`bookly`) und MCP-Server für KI-Assistenten mit allen Funktionen der API

Wie alles funktioniert, steht mit Bildern im [Benutzerhandbuch](docs/benutzerhandbuch/README.md). In der Anwendung liegt es unter **Hilfe** (`/hilfe`).

## Aufbau

| Projekt | Aufgabe |
|---|---|
| `Bookly.Ui` | Oberfläche (Blazor Server), prüft den Login |
| `Bookly.Api` | HTTP-API, nur im internen Netz |
| `Bookly.Cli` | Kommandozeile `bookly`, spricht mit der HTTP-API |
| `Bookly.Mcp` | MCP-Server, eingebaut in CLI (`bookly mcp`) und UI (`/mcp`) |
| `Bookly.Client` | API-Client und Verb-Katalog, aus dem CLI und MCP-Server entstehen |
| `Bookly.Core` | Fachlogik (Use Cases), Datenbank, Kataloge |
| `Bookly.Contracts` | Gemeinsame Datentypen von API, UI und CLI |
| `ios/` | App für iPhone und iPad (SwiftUI) |
| `Bookly.AppHost` | Startet lokal alles zusammen (Aspire) |

Technik: .NET 11, Aspire 17, EF Core 11, PostgreSQL. Entscheidungen stehen im [Design](docs/superpowers/specs/2026-12-27-bookly-neuaufbau-design.md).

## Lokal starten

Voraussetzungen: .NET SDK 11, Podman und die Aspire CLI.

```bash
dotnet tool install --global aspire.cli
aspire start
```

Die Oberfläche läuft auf http://localhost:5044, die API-Dokumentation auf http://localhost:5199/docs.

## Kommandozeile

Fertige Programme für Windows (x64), macOS (Apple Silicon) und Linux (x64) liegen im [Release „cli“](https://github.com/jfuerlinger/bookly/releases/tag/cli). Es ist eine einzelne Datei, .NET muss nicht installiert sein.

```powershell
bookly login https://bookly.example.com
bookly book add-by-isbn 978-3-15-009900-1 --status Reading
bookly book add-from-amazon https://www.amazon.de/dp/3150099005
bookly book list --search kafka --output json
bookly library export --file backup.json
```

`bookly help` zeigt alle Befehle, `--help` hinter einem Befehl seine Optionen. Gegen eine lokal gestartete API läuft die CLI mit `BOOKLY_SERVER=http://localhost:5199`. Für den direkten Zugriff auf eine geschützte API im internen Netz gibt es `BOOKLY_API_KEY` (Wert von `InternalApi__Key`) zusammen mit `BOOKLY_USER` (E-Mail-Adresse des Benutzers).

`bookly login` öffnet den Browser und meldet sich per OAuth an. Mit der [Google-Anmeldung](#anmeldung) ist dafür nichts einzurichten, hinter Cloudflare Access braucht die Anwendung „Managed OAuth“ mit „Allow loopback clients“. Die Anmeldung liegt danach im Benutzerprofil, lesbar nur für den eigenen Benutzer.

## MCP-Server

Jedes Verb der CLI ist auch ein Werkzeug für KI-Assistenten, z. B. `book_list` oder `book_add_by_isbn`.

- **Lokal:** `bookly mcp` als stdio-Server eintragen, die Anmeldung der CLI gilt mit. Für Claude Code: `claude mcp add bookly -- bookly mcp`
- **Über das Netz:** `https://<adresse>/mcp`, hinter derselben Anmeldung wie die Oberfläche. Hinter Cloudflare Access muss für Connectors in claude.ai `https://claude.ai/api/mcp/auth_callback` unter „Allowed redirect URIs“ stehen.

## Tests

```bash
dotnet test --project tests/Bookly.Core.Tests
dotnet test --project tests/Bookly.Api.Tests
dotnet test --project tests/Bookly.Api.Integration.Tests
dotnet test --project tests/Bookly.Cli.Tests
dotnet test --project tests/Bookly.Ui.Tests
```

Die Browser-Tests laufen in der CI mit und brauchen lokal eine laufende Anwendung, siehe [Anleitung](docs/e2e-tests.md).

## Betrieb

Jeder Push auf `main` baut nach erfolgreichen Tests die Images `ghcr.io/jfuerlinger/bookly-api` und `ghcr.io/jfuerlinger/bookly-ui` und erneuert die Programme im Release „cli“. Beide hören auf Port 8080 und melden ihren Zustand unter `/health`. Die API bringt das Datenbankschema beim Start selbst auf den aktuellen Stand.

| Variable | Container | Bedeutung |
|---|---|---|
| `ConnectionStrings__booklydb` | api | PostgreSQL-Verbindung |
| `InternalApi__Key` | api, ui | Gemeinsames Geheimnis, mindestens 32 Zeichen |
| `Users__FirstOwner` | api | Betreiber, Pflicht beim Umstieg von einer Version ohne Benutzer: E-Mail-Adresse, der die vorhandenen Bücher gehören. Fehlt sie, startet die API nicht. Dieser Benutzer bearbeitet auch Meldungen und Kontosperren |
| `ApiBaseUrl` | ui | Adresse der API, z. B. `http://bookly-api:8080` |
| `Login__PublicUrl` | ui | Adresse im Browser, z. B. `https://bookly.example.com`, siehe [Anmeldung](#anmeldung) |
| `Login__GoogleClientId`, `Login__GoogleClientSecret` | ui | OAuth-Client aus der Google Cloud Console |
| `Login__AppleClientId`, `Login__AppleTeamId`, `Login__AppleKeyId`, `Login__ApplePrivateKey` | ui | Optional, zusätzlich „Mit Apple anmelden“, siehe [Anmeldung](#anmeldung). Entweder alle vier oder keine |
| `Login__Demo` | ui | `false` schaltet die Demo ohne Anmeldung ab, siehe [Demo](#demo) |
| `CloudflareAccess__TeamDomain` | ui | Statt der Google-Anmeldung, z. B. `https://example.cloudflareaccess.com` |
| `CloudflareAccess__Audience` | ui | AUD-Tag der Access-Anwendung |
| `DataProtection__KeyPath` | ui | Ordner für Sitzungsschlüssel und Anmeldungen von Programmen, im Image `/keys` |
| `Legal__Name`, `Legal__Place`, `Legal__Email` | ui | Angaben für Impressum und Datenschutzerklärung. Damit gibt es auch Nutzungsbedingungen und Kontaktseite. Fehlt eine Angabe, gibt es keine der vier Seiten |
| `Legal__BackupWeeks` | ui | Nach wie vielen Wochen auch die letzte Sicherung gelöschte Daten nicht mehr enthält, sonst 4 |
| `TZ` | api, ui | Zeitzone, z. B. `Europe/Vienna` |
| `GoogleBooks__ApiKey` | api | Optional, ohne Schlüssel ist das Tageskontingent von Google oft erschöpft |
| `Amazon__Enabled` | api | `false` schaltet Amazon als Zusatzquelle ab, siehe unten |

Das Volume `/keys` der UI hält Sitzungsschlüssel und Anmeldungen und soll Updates überleben. Geht es verloren, müssen sich alle neu anmelden, Bücher gehen dabei keine verloren.

### Anmeldung

Die UI stellt fest, wer angemeldet ist, und gibt es an die API weiter. Jede E-Mail-Adresse bekommt ihre eigene Bibliothek. Es gibt zwei Wege, ohne einen davon startet die UI außerhalb der Entwicklung nicht. So steht die Bibliothek nie versehentlich offen im Netz.

**Google-Anmeldung:** Jeder mit einem Google-Konto kann ein Konto anlegen.

1. In der [Google Cloud Console](https://console.cloud.google.com/auth/clients) einen OAuth-Client vom Typ „Webanwendung“ anlegen, mit der Weiterleitungs-URI `https://<adresse>/signin-google`.
2. Unter „Zielgruppe“ den Typ „Extern“ wählen und die App veröffentlichen. Bookly fragt nur nach der E-Mail-Adresse, dafür verlangt Google keine Prüfung.
3. `Login__PublicUrl`, `Login__GoogleClientId` und `Login__GoogleClientSecret` setzen.

**Apple-Anmeldung (zusätzlich):** Der App Store verlangt sie neben der Google-Anmeldung. Sie braucht das Apple Developer Program.

1. Unter [Identifiers](https://developer.apple.com/account/resources/identifiers/list) bei der App-ID der iOS-App „Sign in with Apple“ einschalten.
2. Dort eine „Services ID“ anlegen, zum Beispiel `io.github.jfuerlinger.bookly.login`. Bei „Sign in with Apple“ die App-ID wählen, als Domain die Adresse von Bookly und als Return URL `https://<adresse>/signin-apple` eintragen.
3. Unter [Keys](https://developer.apple.com/account/resources/authkeys/list) einen Schlüssel mit „Sign in with Apple“ anlegen und die Datei `.p8` herunterladen. Das geht nur einmal.
4. Die Services ID als `Login__AppleClientId`, Team-ID und Schlüssel-ID als `Login__AppleTeamId` und `Login__AppleKeyId` setzen. `Login__ApplePrivateKey` ist der Inhalt der Datei `.p8`, in einer Zeile ohne die Zeilen mit `-----`.

Wer seine E-Mail-Adresse bei Apple verbirgt, bekommt eine eigene Bibliothek unter der Weiterleitungsadresse. Mit derselben Adresse wie bei Google ist es dieselbe Bibliothek. Löscht jemand sein Konto, beendet Bookly auch die Verbindung bei Apple. Den Schlüssel dafür hält es verschlüsselt im Volume `/keys`.

Für iOS-App, CLI und MCP-Server ist die UI dabei selbst der OAuth-Server. Programme registrieren sich von allein, und jeder Benutzer bestätigt im Browser, dass sie auf seine Bibliothek zugreifen dürfen. Die UI darf nur über den Reverse Proxy erreichbar sein. Grenzen je IP-Adresse richten sich nach dem Header `CF-Connecting-IP` von Cloudflare.

**Cloudflare Access:** Nur wer in der Richtlinie der Access-Anwendung steht, kommt überhaupt bis zu Bookly. Ist `CloudflareAccess__*` gesetzt, gilt es vor der Google-Anmeldung.

### Demo

Mit der Google-Anmeldung bietet die Startseite auch **Ohne Anmeldung ausprobieren** an, direkt erreichbar unter `/demo`. Jeder Besucher bekommt eine eigene Beispielbibliothek in einer SQLite-Datenbank im Arbeitsspeicher der API. Die PostgreSQL-Datenbank der Benutzer ist an diesen Anfragen nicht beteiligt. Auch Programme (App, CLI, MCP) lassen sich so ausprobieren: Wer bei ihrer Anmeldung die Demo wählt, gibt ihnen Zugriff auf seine Beispielbibliothek.

Es gibt höchstens 30 Demos zugleich mit je höchstens 6 MB, nach einer Stunde ohne Aufruf verschwinden sie. ISBN- und Ortssuche teilen sich alle Demos zusammen 40 Aufrufe pro Minute. `Login__Demo=false` schaltet die Demo ab. Hinter Cloudflare Access gibt es sie nicht.

### Amazon als Zusatzquelle

Hat kein Katalog ein Cover, lädt die API es über die ISBN von Amazons Bildserver. Fehlen Cover, Beschreibung, Autor oder Seitenzahl, versucht sie außerdem die Produktseite auf amazon.de zu lesen. Amazons Nutzungsbedingungen erlauben automatische Abrufe nicht, und Amazon blockiert die Produktseiten oft. Daher gilt:

- Eine Produktseite je ISBN, höchstens einer alle 3 Sekunden. Treffer bleiben 7 Tage im Speicher, Fehlschläge einen Tag.
- Bei einer Sperre oder Captcha-Seite pausiert die Quelle 12 Stunden, sie wird nicht umgangen. Die anderen Kataloge arbeiten normal weiter.
- `Amazon__Enabled=false` schaltet sie ganz ab. In der Entwicklungsumgebung ist sie aus.

### Bestehende Bücher übernehmen

Lokal unter „Statistik“ exportieren und die Datei in der neuen Installation an derselben Stelle importieren. Vorhandene Bücher bleiben unverändert.
