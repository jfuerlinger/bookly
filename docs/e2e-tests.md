# E2E Tests ausfuehren

Diese Anleitung beschreibt, wie die Playwright-E2E-Tests lokal gestartet werden.

## Voraussetzungen

- .NET SDK 11 (siehe `global.json`)
- Aspire CLI, Version wie in `Directory.Packages.props` (`dotnet tool install --global aspire.cli`)
- Podman (Docker wird in diesem Repository nicht verwendet)
- Auf macOS: laufende Podman-VM

Beispiel:

```bash
podman machine init   # nur beim ersten Mal
podman machine start
podman info
```

## 1) Abhaengigkeiten bauen

Im Repository-Root:

```bash
dotnet restore
dotnet build
```

## 2) Playwright-Browser installieren

Nach dem Build das Playwright-Installskript ausfuehren:

```bash
bash tests/Bookly.Ui.E2E/bin/Debug/net11.0/playwright.sh install chromium webkit
```

Hinweis: Falls der Pfad abweicht (z. B. anderes Build-Profil), zuerst `dotnet build tests/Bookly.Ui.E2E` ausfuehren und danach den korrekten `playwright.sh`-Pfad verwenden.

## 3) Anwendungs-Stack starten

In einem separaten Terminal den Aspire-Stack starten:

```bash
dotnet run --project src/Bookly.AppHost
```

Damit werden unter anderem API, UI und die benoetigte Postgres-Instanz gestartet.

## 4) E2E-Tests ausfuehren

In einem zweiten Terminal die Ziel-URLs fuer UI und API setzen und dann die Tests starten:

```bash
export BOOKLY_UI_URL="http://localhost:5044"
export BOOKLY_API_URL="http://localhost:5199"
dotnet test --project tests/Bookly.Ui.E2E
```

Alternative: Wenn API/UI auf anderen Ports laufen, nur die beiden Umgebungsvariablen entsprechend anpassen.

## 5) Nur einzelne Tests laufen lassen

```bash
dotnet test --project tests/Bookly.Ui.E2E --filter "FullyQualifiedName~LibraryFlowTests"
dotnet test --project tests/Bookly.Ui.E2E --filter "FullyQualifiedName~ScalarDocsTests"
```

## 6) Bilder des Benutzerhandbuchs erneuern

Die Bilder in `docs/benutzerhandbuch/bilder` erzeugt `HandbookScreenshots` mit erfundenen Beispieldaten. Der Lauf braucht eine **leere** Bibliothek und Internetzugang fuer die Kataloge. Er bricht ab, sobald schon Buecher vorhanden sind, damit keine privaten Daten in die Bilder geraten, und loescht seine Beispielbuecher am Ende wieder.

```bash
dotnet test --project tests/Bookly.Ui.E2E --filter "FullyQualifiedName~HandbookScreenshots"
```

Bei normalen Testlaeufen und in der CI wird diese Klasse uebersprungen. Nur Bilder committen, deren Inhalt sich geaendert hat. Fuer neue Funktionen einen Test in `HandbookScreenshots` ergaenzen. Ein neues Beispielbuch braucht ein selbst gestaltetes Cover in `tests/Bookly.Ui.E2E/SampleCovers`, benannt nach dem Titel (`Der Prozess` wird `der-prozess.svg`).

Die Bilder `anmelden` und `zugriff-erlauben` brauchen eine zweite UI mit eingeschalteter Google-Anmeldung. Die Werte duerfen erfunden sein, statt Google antwortet der Testlauf selbst (`GoogleStandIn`):

```powershell
$env:Login__PublicUrl = "http://localhost:5045"
$env:Login__GoogleClientId = "beispiel"
$env:Login__GoogleClientSecret = "beispiel"
$env:Login__GoogleAuthority = "http://localhost:5046"
$env:Login__AppleClientId = "beispiel"
$env:Login__AppleTeamId = "beispiel"
$env:Login__AppleKeyId = "beispiel"
$env:Login__ApplePrivateKey = (openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 | Select-String -NotMatch "-----") -join ""
$env:Legal__Name = "Anna Beispiel"
$env:Legal__Place = "Linz"
$env:Legal__Email = "anna@example.com"
dotnet run --project src/Bookly.Ui --no-launch-profile -- --environment Development --urls http://localhost:5045
```

Der Testlauf bekommt dazu `BOOKLY_LOGIN_UI_URL=http://localhost:5045`. Vor jedem weiteren Lauf diese UI neu starten, weil sie sich den Schluessel des vorigen merkt.

### Bilder der iOS-App

Die Bilder `ios-*.png` stammen aus den Tests der App mit der eingebauten Beispielbibliothek. Der Workflow `iOS` legt sie als Artefakt `ios-screenshots` ab, siehe [ios/README.md](../ios/README.md#entwickeln). Die Cover unter `ios/Bookly/DemoCovers` sind dieselben wie in `SampleCovers`, als JPEG mit 400x600 Pixeln.

## 7) Demo und Live-Seite pruefen

`DemoTests` prueft die Demo ohne Anmeldung. Der Test braucht die zweite UI aus Abschnitt 6 und `BOOKLY_LOGIN_UI_URL`, ohne sie wird er uebersprungen. Die CI startet sie selbst.

Mit der Demo laesst sich auch eine Auslieferung pruefen, ohne Google-Konto und ohne Daten von Benutzern zu beruehren:

1. `https://<adresse>/demo` in einem Browser ohne Anmeldung oeffnen. Jeder Aufruf beginnt mit frischen Beispieldaten.
2. Unter `/hilfe` steht ganz unten der Commit, aus dem die Website gebaut ist.
3. Danach jede Seite wie ein angemeldeter Benutzer verwenden. Aenderungen sieht nur dieser Browser.

```bash
BOOKLY_LOGIN_UI_URL="https://<adresse>" dotnet test --project tests/Bookly.Ui.E2E --filter "FullyQualifiedName~DemoTests"
```

Nicht enthalten sind die Anmeldung mit Google, die Seiten des Betreibers und die Hintergrunddienste fuer Cover und Genres.

## Troubleshooting

- Browser fehlt: Playwright-Installskript erneut ausfuehren.
- Verbindungsfehler zu API/UI: pruefen, ob AppHost laeuft und die gesetzten URLs korrekt sind.
- Container-Probleme: `podman machine status` und `podman info` pruefen.
