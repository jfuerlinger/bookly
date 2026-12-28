# Bookly für mehrere Benutzer

Stand: 27. Dezember 2026

## Ziel

Jeder Benutzer hat seine eigene Bibliothek. Wer will, veröffentlicht einzelne Bücher, legt einen Standort fest, findet Bücher in der Nähe, befreundet sich und chattet. Unerwünschte Personen kommen auf eine persönliche Sperrliste.

Nicht Ziel: eigene Passwörter, Gruppen-Chat, Bilder im Chat, öffentliche Seiten ohne Anmeldung, gemeinsam geführte Bibliotheken.

## Vorgehen

| Weg | Bewertung |
|---|---|
| Eine Installation pro Benutzer | Verworfen: Suche, Freunde und Chat gingen nur mit Verbindungen zwischen den Installationen |
| Eigene Anmeldung mit Passwort | Verworfen: Passwörter zu verwahren bringt nur Risiko |
| **Ein Server, Besitzer je Buch, Identität aus dem geprüften Token** | Gewählt: kleinster Eingriff, alle Clients verwenden dieselbe Anmeldung weiter |

Joe hat entschieden, dass sich künftig jeder ein Konto anlegen kann. Geöffnet wird erst, wenn die Etappen 1 bis 4 im Betrieb getestet sind.

Geliefert wird in Etappen mit eigenen Pull Requests:

1. Benutzer und getrennte Bibliotheken
2. Veröffentlichen, Profil, Standort, Suche in der Nähe, Freunde, Chat, Sperrliste (API, Web, CLI, MCP-Server)
3. Schutz für die offene Registrierung: Personen melden, Grenzen je Benutzer, Konto löschen, Datenschutz und Impressum
4. Eigene Anmeldung mit Google statt Cloudflare Access, denn dort sind nur 50 Benutzer kostenlos. App, CLI und MCP-Server melden sich dann bei Bookly selbst an
5. Dieselben Funktionen in der iOS-App

## Entscheidungen

### Benutzer

- Die UI prüft die Anmeldung und schickt die E-Mail-Adresse im Header `X-Bookly-User` an die API. Die API glaubt dem Header nur zusammen mit dem internen Schlüssel. Beim ersten Aufruf entsteht das Konto von selbst.
- Die E-Mail-Adresse sehen andere Benutzer nie. Sichtbar ist nur ein selbst gewählter Name. Ohne Namen ist man für andere nicht zu finden und kann niemanden anschreiben.
- Bücher **und Autoren** gehören genau einem Benutzer. Sonst würde das Umbenennen oder Löschen eines Autors fremde Bibliotheken ändern.
- Zugriffe laufen über `CurrentUser`. Ist kein Benutzer gesetzt, schlägt der Zugriff fehl, statt alles zu zeigen. Fremde Einträge antworten mit „nicht gefunden“, damit niemand erkennt, dass es sie gibt.
- Bestehende Bücher landen bei der Migration in einer Bibliothek ohne Konto. `Users__FirstOwner` nennt die E-Mail-Adresse, der sie gehört. Fehlt die Angabe, startet die API nicht: So bekommt niemand versehentlich fremde Bücher.

### Veröffentlichen

- Jedes Buch ist privat, bis sein Besitzer es veröffentlicht. Es gibt genau zwei Stufen.
- Andere sehen von veröffentlichten Büchern nur Katalogdaten, Cover und ob das Buch gerade verliehen ist. Notizen, Bewertung, Lesestatus, Lesedaten und der Name des Ausborgers bleiben privat.
- Bücher auf der Merkliste sieht niemand sonst, auch wenn sie veröffentlicht sind: Man besitzt sie nicht.
- Lässt ein Client das Feld beim Speichern weg, bleibt der bisherige Wert. Sonst würde eine ältere App veröffentlichte Bücher beim Bearbeiten wieder verstecken.

### Standort

- Freiwillig, jederzeit löschbar, gesetzt über eine Ortssuche oder den Standort des Geräts.
- Gespeichert wird nur auf zwei Nachkommastellen gerundet, also auf rund einen Kilometer. Andere sehen ausschließlich die Entfernung in ganzen Kilometern, nie Ort oder Koordinaten.
- Die Ortssuche fragt Open-Meteo (Daten von GeoNames) vom Server aus. Dorthin geht nur der eingetippte Ort, kein Hinweis auf den Benutzer.

### Freunde, Chat, Sperrliste

- Freundschaft braucht eine Anfrage und die Zustimmung. Zwei gegenseitige Anfragen gelten als Zustimmung.
- Schreiben können einander alle Benutzer mit Namen, die sich nicht gesperrt haben. Höchstens 30 Nachrichten pro Minute und Benutzer.
- Nachrichten holt der Browser alle paar Sekunden ab. Eine dauerhafte Verbindung zwischen UI und API lohnt sich für diese Größe nicht.
- Eine Sperre wirkt in beide Richtungen: Beide finden einander, ihre Bücher und ihren Chat nicht mehr, eine Freundschaft endet. Der Gesperrte erfährt davon nichts, für ihn gibt es die Person nicht. Nach dem Aufheben ist der Chat wieder da, die Freundschaft nicht.
- Durchgesetzt wird alles in den Use Cases der API. Web, iOS-App, CLI und MCP-Server können die Regeln daher nicht umgehen, auch nicht über Coveradressen.

### Schutz

- Meldungen gehen an den Betreiber, das ist die Adresse aus `Users__FirstOwner`. Die letzten zehn Nachrichten der gemeldeten Person werden kopiert, weil der Betreiber sonst keinen Zugang zu Chats hat. Mit „Erledigt“ verschwinden sie wieder.
- Eine Kontosperre wirkt sofort in der API und damit für alle Clients. Das Konto bleibt bestehen, sonst käme dieselbe Person mit einem leeren neu herein.
- Grenzen gelten je Benutzer im Speicher der API. Es gibt nur eine Instanz, ein gemeinsamer Zähler ist nicht nötig.
- Konten entstehen beim ersten Aufruf. Offene Seiten fragen aber laufend nach und würden ein gelöschtes Konto sofort neu anlegen. Darum bleibt die Adresse gesperrt, bis zwei Minuten lang nichts mehr kommt.
- Impressum und Datenschutzerklärung sind ohne Anmeldung lesbar. Die Angaben zur Person kommen aus der Konfiguration, weil das Repository öffentlich ist.

### Anmeldung

- Die Anmeldung mit Google steckt in der UI, denn sie ist der einzige Teil, der aus dem Netz erreichbar ist. Google muss die E-Mail-Adresse bestätigt haben, sonst könnte jemand eine fremde angeben.
- App, CLI und claude.ai finden den Anmeldeserver über die Standards (RFC 9728, 8414, 7591, PKCE). Weil die UI dieselben anbietet wie Cloudflare, ändert sich an den Clients nichts.
- OAuth selbst kommt von OpenIddict, nicht aus eigener Hand. Eigene Teile sind nur die Registrierung von Programmen und die Seite für die Zustimmung.
- Jeder darf ein Programm unter jedem Namen registrieren. Darum fragt Bookly bei jeder Anmeldung nach und zeigt, wohin der Zugriff geht.
- Die Tokens werden bei jedem Aufruf nachgeschlagen, ein Widerruf wirkt sofort. Sie liegen in einer SQLite-Datei beim Sitzungsschlüssel, damit die UI keinen Zugang zur Datenbank mit den Büchern braucht.
- Ein Konto entsteht nur, wenn die Anmeldung keine zehn Minuten alt ist. Sonst würde eine alte Anmeldung auf einem zweiten Gerät ein gelöschtes Konto wieder anlegen.
- Cloudflare Access bleibt als zweiter Weg für alle, die Bookly nur für einen festen Kreis betreiben.

## Rückweg

Vor der Auslieferung wird die Datenbank gesichert. Die Migration der ersten Etappe lässt sich zurücknehmen, solange nur ein Benutzer Bücher hat. Danach gibt es mehrere Bücher mit derselben ISBN, und das alte Schema würde sie ablehnen.
