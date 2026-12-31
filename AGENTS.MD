# AGENTS.MD

## Zweck
Diese Datei definiert verbindliche Regeln fuer AI- und Human-Agents, die an dieser .NET Aspire Applikation arbeiten. Ziel ist konsistent hochqualitativer Code mit starkem Fokus auf UI, UX, Security, Performance, Wartbarkeit und operativer Exzellenz.

## Geltungsbereich
Diese Regeln gelten fuer das gesamte Repository, inklusive AppHost, ServiceDefaults, API-Services, Worker, Frontend, IaC und Tests.

## Lokale Runtime-Vorgabe
1. Fuer Container-basierte lokale Workflows ist in diesem Repository **Podman statt Docker** zu verwenden.
2. Bestehende Docker-Befehle und -Annahmen sind auf Podman zu uebertragen.

## Aspire CLI Verifikation (Release 13.2)
1. Zur Verifikation von Umsetzungen ist **immer die aktuellste stabile Aspire CLI** zu verwenden.
2. Vor Verifikationslaeufen ist die CLI-Version aktiv zu pruefen (`aspire --version`) und bei Bedarf direkt zu aktualisieren (z. B. via `aspire update` bzw. ueber den genutzten Installationsweg).
3. Fuer laenger laufende lokale Verifikation und Agent-Workflows ist der **Detached-Ansatz aus 13.2** zu bevorzugen:
- Start mit `aspire start` (bei Bedarf `--isolated`).
- Laufende Instanzen mit `aspire ps` kontrollieren.
- Ressourcenstatus mit `aspire describe` bzw. `aspire describe --follow` beobachten.
- Logs gezielt mit `aspire logs` (optional ressourcenspezifisch) auswerten.
- Mit `aspire stop` sauber beenden.
4. Fuer skriptbare Readiness-Pruefungen ist `aspire wait <resource> --timeout <sekunden>` zu verwenden.
5. Bei lokalen Umgebungsproblemen ist `aspire doctor` verpflichtend auszufuehren, bevor Workarounds dokumentiert oder akzeptiert werden.
6. Secrets fuer lokale Verifikation sind ueber CLI-/Secret-Mechanismen zu verwalten (13.2: `aspire secret`), niemals ueber Hardcoding in Code, Tests oder Konfigurationsdateien im Repo.
7. Die in 13.2 eingefuehrte CLI-Umstellung (`aspire agent` statt `aspire mcp`) ist in allen neuen Anleitungen, Skripten und Reviews zu beruecksichtigen.

## Core Principles
1. Liefere nur produktionsreife Aenderungen, keine Demo-Loesungen.
2. Behalte bestehende Architektur- und Naming-Konventionen bei.
3. Schreibe kleine, reversible, testbare Aenderungen.
4. Bevorzuge Klarheit vor Cleverness.
5. Security und Performance sind Default, keine spaete Optimierung.
6. Jede Aenderung braucht passende Tests und Telemetrie.

## Aspire- und Architektur-Leitlinien
1. Nutze .NET Aspire Patterns fuer Service Discovery, Health Checks, Resilience und Observability.
2. Konfiguriere Services ueber typed options mit Validation beim Startup.
3. Setze Timeouts, Retries, Circuit Breaker und Bulkhead dort, wo externe Abhaengigkeiten genutzt werden.
4. Definiere fuer jeden Service:
- Liveness und Readiness Checks.
- Structured Logging mit Correlation/Trace IDs.
- OpenTelemetry Traces, Metrics und relevante Business Events.
5. Halte Netzwerkgrenzen explizit:
- Keine direkten DB-Zugriffe aus UI.
- Kommunikation nur ueber klar definierte APIs/Messaging.
6. Bevorzuge asynchrone IO-Endpunkte und cancellation tokens durchgaengig.

## UI und UX Standards
1. Accessibility zuerst:
- WCAG 2.2 AA als Ziel.
- Vollstaendige Keyboard-Navigation.
- Sichtbare Focus-States.
- Semantisches HTML und korrekte ARIA-Nutzung.
2. Responsive by default:
- Mobile-first Layouts.
- Breakpoints konsistent und komponentenbasiert.
3. UX fuer reale Nutzung:
- Klare Loading-, Empty-, Error- und Success-States.
- Sinnvolle Validierungsnachrichten nah am Eingabefeld.
- Vermeide blockierende Modals ohne zwingenden Grund.
4. Performance im Frontend:
- Reduziere JS-Bundle-Groesse.
- Lazy-Loading fuer schwere Komponenten.
- Bilder in passenden Formaten und Groessen.
5. Konsistente Design Tokens fuer Farbe, Abstand, Typografie, Radius, Schatten.

## Security Baseline (Nicht verhandelbar)
1. Keine Secrets im Code, in Tests oder in Logs.
2. Secrets nur aus sicheren Quellen (z. B. Key Vault, lokale Secret Stores fuer Dev).
3. Strikte Input-Validierung an allen API-Grenzen.
4. Output-Encoding und Schutz gegen XSS, Injection, CSRF (wo relevant).
5. AuthN/AuthZ muss explizit sein:
- Default-Deny fuer sensible Endpunkte.
- Rollen/Policies statt ad-hoc Checks.
6. Nutze HTTPS/TLS erzwingend, sichere Header und CORS minimal noetig.
7. Error Responses duerfen keine internen Details preisgeben.
8. Dependency-Updates regelmaessig, bekannte CVEs zeitnah beheben.

## Performance Baseline
1. Definiere Performance-Ziele pro kritischem Endpoint (z. B. p95 Latenz, Throughput).
2. Vermeide N+1 Queries, unnoetige Objektallokationen und sync-over-async.
3. Nutze Caching bewusst:
- Klare TTLs.
- Invalidation-Strategie dokumentiert.
4. Pagination/Filtering/Projection fuer Listenendpunkte ist Pflicht.
5. Nutze Streaming fuer grosse Payloads, wenn sinnvoll.
6. Miss vor und nach Optimierungen (Profiling statt Vermutung).

## API- und Domain-Standards
1. API Contracts sind stabil und versionierbar.
2. DTOs trennen von Domain-Modellen.
3. Fehlerformat konsistent (z. B. RFC 7807 ProblemDetails).
4. Idempotenz fuer geeignete Schreiboperationen.
5. Domain-Regeln gehoeren in Domain/Application Layer, nicht in Controller/UI.

## Use-Case-Architektur (Nicht verhandelbar)
1. Jegliche Geschaeftslogik (Validierung, Deduplizierung, Metadaten-Aufloesung, Entity-Erstellung, Persistenz-Orchestrierung) gehoert in Use Cases in `Bookly.Core/UseCases`. Vertraege zwischen API und UI liegen in `Bookly.Contracts`.
2. API-Endpoints sind reine HTTP-Adapter: Request-Parsing, Use-Case-Aufruf, Response-Mapping. Keine Geschaeftslogik.
3. CLI-Commands sind reine CLI-Adapter: Argument-Parsing, Use-Case-Aufruf, Output-Formatierung. Keine Geschaeftslogik.
4. Externe Service-Integrationen (Metadata-Provider, etc.) werden als Interfaces in `Bookly.Core/Services` definiert und dort implementiert.
5. Neue Endpoints/Commands ohne zugehoeriges Use Case in Core sind unvollstaendig.

## Benutzer und Sichtbarkeit (Nicht verhandelbar)
1. Buecher und Autoren gehoeren genau einem Benutzer. Jede Abfrage im Auftrag eines Benutzers filtert ueber `CurrentUser`; Ausnahmen sind nur Hintergrunddienste.
2. Regeln, wer was sehen darf, stehen in Use Cases, nie nur in UI, App oder CLI. Fremdes antwortet mit „nicht gefunden“.
3. Die Identitaet kommt ausschliesslich aus dem geprueften Token (`Visitor`), nie aus Angaben des Clients.
4. Was andere sehen, entscheidet nur `Community` (Core/Services). Jede Funktion ueber andere Benutzer beginnt bei `Community.People` oder `Community.Books`, damit Sperren und private Buecher nirgends umgangen werden. Fuer Fremde gibt es eigene DTOs (`SharedBookDto`, `PersonDto`), nie `BookDto`.
5. Koordinaten verlassen die API nur im eigenen Profil; andere erhalten ganze Kilometer.
6. Aendernde Endpoints ohne JSON-Body sind PUT oder DELETE, nie POST (Schutz vor Anfragen fremder Websites).
7. Betreiber ist nur, wessen gepruefte Adresse `Users:FirstOwner` entspricht (`CurrentUser.IsOperator`). Alle anderen erhalten bei Meldungen und Kontosperren „nicht gefunden“.
8. Aufrufe an fremde Dienste und Aufrufe ueber die ganze Bibliothek bekommen eine Grenze (`UserLimiter`).
9. Neue personenbezogene Daten gehoeren in die Datenschutzerklaerung (`src/Bookly.Ui/Legal`) und verschwinden mit dem Konto.
10. Neue Endpoints brauchen einen Test mit einem zweiten Benutzer (`CreateClientFor`).
11. Die Anmeldung steht in `src/Bookly.Ui/Security`. OAuth-Protokoll nie selbst bauen, dafuer gibt es OpenIddict. Seiten ohne Anmeldung nur mit ausdruecklichem `AllowAnonymous` und Test.

12. Die Demo (`/demo`) arbeitet mit einer eigenen Datenbank im Arbeitsspeicher (`src/Bookly.Api/Demo`), nie mit den Daten der Benutzer. Demo-Besucher haben keinen E-Mail-Claim, damit sie nie als Benutzer gelten, auch nicht ueber Programme. Neue Bereiche bekommen Beispieldaten in `DemoSamples`; Abfragen muessen auch auf SQLite laufen (`DemoTests`).

## Daten und Persistenz
1. Migrationen sind deterministisch und rollback-faehig.
2. Indizes entlang realer Query-Patterns pflegen.
3. Transaktionsgrenzen bewusst setzen.
4. PII klassifizieren und nur minimal noetig speichern.
5. Retention- und Loeschkonzepte beruecksichtigen.

## Testing Policy
1. Test-Pyramide einhalten:
- Unit Tests fuer Logik und Edge Cases.
- Integrations-Tests fuer DB, Messaging, externe APIs (mit Testcontainern/Mocks wo sinnvoll).
- End-to-End fuer kritische User-Flows.
2. Neue Features und Bugfixes ohne Tests sind unvollstaendig.
3. Flaky Tests sind sofort zu stabilisieren oder temporaer zu quarantainen mit Ticket.
4. Sicherheitskritische und performancekritische Pfade explizit testen.
5. E2E-Tests duerfen automatisch ausgefuehrt werden; die CI fuehrt sie bei jedem Pull Request und auf `main` aus.
6. Alle anderen Suiten laufen mit `dotnet test --project tests/<Projekt>` (Microsoft.Testing.Platform); die Integrationstests brauchen eine Container-Runtime.
7. Anleitung zur Durchfuehrung der E2E-Tests (inkl. was zu starten ist): [docs/e2e-tests.md](docs/e2e-tests.md).
8. Nach einer Auslieferung mit sichtbaren Aenderungen die Live-Seite ueber die Demo pruefen, siehe [docs/e2e-tests.md](docs/e2e-tests.md#7-demo-und-live-seite-pruefen).

## CLI und MCP-Server (Nicht verhandelbar)
1. Jede Erweiterung oder Anpassung der Anwendung erweitert im selben Change-Set auch die CLI (`Bookly.Cli`) und den MCP-Server (`Bookly.Mcp`). Jeder API-Endpoint hat ein Verb, jedes Feld einen Parameter.
2. Der MCP-Server hat immer denselben Funktionsumfang wie die CLI. Beide entstehen aus `VerbCatalog` in `Bookly.Client`: Neue Funktionen dort eintragen, nie nur in einem der beiden. Ausgenommen sind nur Befehle, die das Geraet betreffen (`login`, `logout`, `mcp`).
3. API-Endpoints brauchen einen Namen (`WithName`). `ParityTests` schlaegt fehl, solange ein Endpoint oder Feld in der CLI fehlt; den Test nicht aufweichen.
4. Neue Ergebnistypen bekommen eine lesbare Darstellung in `ResultWriter`.
5. CLI und MCP-Server sprechen nur mit der HTTP-API, nie mit der Datenbank.
6. Bei jeder Aenderung an der CLI ist der Skill `.claude/skills/bookly-cli-execution` (Kopie in `.github/skills`) mit zu aktualisieren. Er darf keine veralteten Befehle enthalten.
7. Pull Requests, die eine dieser Regeln verletzen, gelten als unvollstaendig.

## Benutzerdokumentation (Nicht verhandelbar)
1. Jede Erweiterung oder Anpassung, die Benutzer bemerken (Oberflaeche, CLI, MCP-Server, Apps, Meldungen, Datenquellen), aktualisiert im selben Change-Set das [Benutzerhandbuch](docs/benutzerhandbuch/README.md): Erklaerungen **und** Screenshots.
2. Die Web-App zeigt alle Dateien aus `docs/benutzerhandbuch` unter `/hilfe` an, eine zweite Fassung gibt es nicht. Links auf andere Kapitel als `datei.md#abschnitt`, Bilder unter `bilder/`; `HandbookTests` prueft beides.
3. Neue Bereiche bekommen ein eigenes Kapitel, verlinkt in der Kapitel-Tabelle der README des Handbuchs.
4. Screenshots entstehen ausschliesslich ueber `HandbookScreenshots` (iOS-App: ueber die Tests in `ios/`) ([Anleitung](docs/e2e-tests.md#6-bilder-des-benutzerhandbuchs-erneuern)) mit erfundenen Beispieldaten. Keine privaten Daten, Secrets, internen Adressen oder fremden Coverbilder: Jedes Beispielbuch hat ein selbst gestaltetes Cover in `tests/Bookly.Ui.E2E/SampleCovers`. Ausnahme sind die gemeinfreien Cover der Willkommenstour in `src/Bookly.Ui/wwwroot/tour`, Herkunft und Rechte stehen dort in der README.
5. Pull Requests mit sichtbaren Aenderungen ohne angepasstes Handbuch gelten als unvollstaendig.

## Observability und Betrieb
1. Jeder Service emittiert:
- Strukturierte Logs mit Severity und Kontext.
- Traces ueber Servicegrenzen.
- Kernmetriken (Requests, Fehler, Latenz, Saettigung/Queue).
2. Dashboards und Alerts fuer kritische SLOs pflegen.
3. Deployment muss health-basiert validiert werden (Smoke Checks).
4. Feature Flags fuer riskante Rollouts nutzen.

## Coding Standards (C#/.NET)
1. Nullable Reference Types aktiv und korrekt nutzen.
2. Nutze guard clauses und fruehe exits fuer lesbaren Kontrollfluss.
3. Exceptions nur fuer exceptional cases, nicht fuer normale Control Flows.
4. Oeffentliche APIs, Methoden und Klassen klar benennen.
5. Kommentare nur fuer "warum", nicht fuer offensichtliches "was".
6. Vermeide statische globale Zustaende; bevorzuge DI.
7. Halte Methoden kurz und single-responsibility orientiert.

## NuGet Paketverwaltung (Nicht verhandelbar)
1. Alle NuGet-Pakete werden **ausschliesslich zentral** in `Directory.Packages.props` verwaltet.
2. `<PackageReference>`-Elemente in `.csproj`-Dateien enthalten **keine** `Version`-Attribute.
3. Neue Pakete werden zuerst in `Directory.Packages.props` als `<PackageVersion>` eingetragen, danach als `<PackageReference>` ohne Version referenziert.
4. Wildcard-Versionen (z. B. `11.*`) sind verboten – nur exakt gepinnte Versionen.
5. Doppelte Paketeintraege in `Directory.Packages.props` sind verboten; Versionskonflikte zwischen Projekten sind sofort aufzuloesen.
6. `PrivateAssets`, `IncludeAssets` und `ExcludeAssets`-Attribute verbleiben weiterhin in der jeweiligen `.csproj`, nicht in `Directory.Packages.props`.
7. `TargetFramework`, Nullable und Analyzer-Regeln stehen zentral in `Directory.Build.props`, nicht in den `.csproj`-Dateien.

## Arbeitsmodus fuer Agents
1. Vor jeder Aenderung:
- Relevante Dateien, Architekturgrenzen und Risiken identifizieren.
- Annahmen explizit machen.
2. Bei Implementierung:
- Kleine Commits/Schritte.
- Keine ungefragten grossen Refactorings.
- Bestehenden Stil einhalten.
3. Nach Implementierung:
- Build, Tests, Lint/Analyzer und relevante Checks laufen lassen.
- Security- und Performance-Auswirkungen kurz dokumentieren.
4. Bei Unsicherheit:
- Sicherste Option waehlen.
- Trade-offs transparent festhalten.

## Pull Request / Change Checklist
1. Problem und Ziel klar beschrieben.
2. Architekturentscheidung nachvollziehbar.
3. Tests hinzugefuegt/aktualisiert und lokal erfolgreich.
4. Keine Secrets, keine sensiblen Daten in Logs.
5. Observability fuer neue Pfade vorhanden.
6. Performance-Risiken bewertet und bei Bedarf gemessen.
7. UX/A11y fuer UI-Aenderungen geprueft.
8. Benutzerhandbuch samt Screenshots angepasst.
9. Rollback- oder Mitigationsstrategie vorhanden.

## Definition of Done
Eine Aenderung ist erst fertig, wenn:
1. Code, Tests und Doku aktualisiert sind.
2. Security-, Performance- und UX-Implikationen geprueft sind.
3. Telemetrie fuer Betrieb und Debugging vorhanden ist.
4. Reviewer die Aenderung ohne implizites Wissen verstehen koennen.

## Prioritaet bei Konflikten
Bei Zielkonflikten gilt folgende Reihenfolge:
1. Security und Datenintegritaet.
2. Korrektheit und Zuverlaessigkeit.
3. UX und Accessibility.
4. Performance und Kosten.
5. Entwicklungsaufwand.
