# App Store

So kommt die iOS-App in den App Store. Der erste Teil ist die Reihenfolge der Schritte, der zweite enthält alle Texte und Antworten zum Einfügen. Stand der Vorgaben von Apple: 31. Dezember 2026.

Die App heißt im Store und am iPhone **Büchernachbar**, denn „Bookly“ ist dort vergeben. Die Website heißt weiter Bookly. Den Namen legt `BOOKLY_APP_NAME` in `ios/Config/Bookly.xcconfig` fest. `<adresse>` steht für die Adresse von Bookly.

## Schritte

### 1. Apple Developer Program

Unter [developer.apple.com/programs/enroll](https://developer.apple.com/programs/enroll/) als Einzelperson anmelden (99 USD im Jahr). Der App Store zeigt danach den eigenen bürgerlichen Namen als Anbieter.

### 2. Kennungen anlegen

Unter [Identifiers](https://developer.apple.com/account/resources/identifiers/list):

1. App-ID `io.github.jfuerlinger.bookly` mit „Sign in with Apple“.
2. App-IDs `io.github.jfuerlinger.bookly.widget` und `io.github.jfuerlinger.bookly.share` ohne Zusätze. Fehlt eine, legt der Workflow aus Schritt 4 sie an.
3. Services ID und Schlüssel für die Anmeldung, siehe [README](../README.md#anmeldung). Die vier Werte `Login__Apple…` am Server setzen.

Ohne „Mit Apple anmelden“ lehnt Apple die App ab, weil es sonst nur die Google-Anmeldung gibt (Richtlinie 4.8).

### 3. App anlegen

In [App Store Connect](https://appstoreconnect.apple.com/apps) unter **Apps > + > Neue App**: Plattform iOS, Name `Büchernachbar`, Primärsprache Deutsch, Bundle-ID `io.github.jfuerlinger.bookly`, SKU `bookly-ios`. Erst hier zeigt sich endgültig, ob der Name frei ist.

Unter **Business** den Vertrag für kostenlose Apps annehmen und beim Digital Services Act den Händlerstatus angeben. Ohne diese Angabe gibt es die App in der EU nicht. Für ein privates, kostenloses Angebot kommt „kein Händler“ in Frage, das musst du selbst einschätzen.

### 4. Automatischer Upload

Der Workflow [iOS Release](../.github/workflows/ios-release.yml) baut, signiert und lädt hoch. Er braucht einmalig:

1. In App Store Connect unter **Benutzer und Zugriff > Integrationen** einen API-Schlüssel (Team-Schlüssel) mit der Rolle „Admin“ anlegen. Mit geringeren Rechten darf Xcode in der Cloud nicht für den Store signieren.
2. In GitHub unter **Settings > Environments** die Umgebung `app-store` anlegen, beschränkt auf den Branch `main`, mit:

| Art | Name | Wert |
|---|---|---|
| Secret | `ASC_KEY_ID` | Schlüssel-ID |
| Secret | `ASC_ISSUER_ID` | Issuer-ID |
| Secret | `ASC_KEY_P8` | Inhalt der Datei `.p8` |
| Variable | `APPLE_TEAM_ID` | Team-ID |
| Variable | `BOOKLY_SERVER` | `<adresse>` ohne `https://` |

Danach unter **Actions > iOS Release > Run workflow** die Version eingeben. Nach einigen Minuten Verarbeitung ist der Build in TestFlight. Ohne den Workflow geht es auch am Mac: dieselben Werte in `ios/Config/Local.xcconfig` eintragen, dann in Xcode **Product > Archive** und **Distribute App**.

### 5. Am iPhone testen

In TestFlight sich selbst als internen Tester hinzufügen und auf einem echten Gerät prüfen, denn der Simulator hat keine Kamera:

- [ ] Anmelden mit Apple, mit Google und „Ohne Anmeldung ausprobieren“
- [ ] Buch scannen, Kamerabild ist zu sehen
- [ ] Widget öffnet den Scanner
- [ ] Buch in der Amazon-App mit Büchernachbar teilen, als Taschenbuch und als E-Book
- [ ] Der Name ist am Home-Bildschirm vollständig zu lesen
- [ ] Standort setzen, Entdecken, Nachricht schicken, melden, sperren
- [ ] Mit einem Testkonto von Apple das Konto löschen. Danach fehlt die App in den Einstellungen des iPhones unter „Mit Apple anmelden“

### 6. Einreichen

Texte, Bilder und Antworten von unten eintragen, den Build wählen und **Zur Prüfung einreichen**. „Version manuell veröffentlichen“ lässt den Zeitpunkt offen.

Danach: Meldungen von Benutzern in der Regel innerhalb von 24 Stunden bearbeiten, das versprechen die Nutzungsbedingungen, und Apple verlangt rasche Reaktion. Im [Benutzerhandbuch](benutzerhandbuch/ios-app.md) den Hinweis ersetzen, dass es die App nicht im App Store gibt.

## Bekanntes Risiko

**Cover und Texte von Amazon:** Die Quelle bleibt eingeschaltet (Entscheidung vom 31. Dezember 2026). Amazons Nutzungsbedingungen erlauben den automatischen Abruf nicht, und Richtlinie 5.2.2 verlangt für fremde Dienste deren Erlaubnis. Fordert Apple einen Nachweis, hilft `Amazon__Enabled=false` am Server und ein erneutes Einreichen, eine neue Version der App braucht es dafür nicht. Bücher ohne Cover zeigen dann den Titel als Buchdeckel.

## Texte

**Name** (höchstens 30 Zeichen): `Büchernachbar`

**Untertitel** (30):

```text
Bücher scannen und verleihen
```

**Werbetext** (170):

```text
Strichcode scannen, fertig: Deine Bücher landen mit Cover und Autor in deiner Bibliothek. Und du weißt immer, wer sich was ausgeborgt hat.
```

**Schlüsselwörter** (100):

```text
bibliothek,bücherregal,isbn,scanner,buch,borgen,tauschen,sammlung,lesen,leseliste,merkliste,autor
```

**Beschreibung** (4000):

```text
Welche Bücher stehen daheim im Regal? Welche hast du gelesen, und wem hast du den Krimi geborgt? Diese App behält für dich den Überblick.

BÜCHER SCANNEN
Halte den Strichcode vor die Kamera. Titel, Autor und oft auch das Cover kommen von selbst dazu. Du kannst gleich das nächste Buch davorhalten und so ein ganzes Regal in einem Durchgang aufnehmen. Bücher ohne Strichcode trägst du von Hand ein.

DEINE BIBLIOTHEK
• Suchen, filtern und sortieren
• Lesestatus, Bewertung und eigene Notizen
• Merkliste für Bücher, die du noch möchtest
• Im Geschäft scannen und sofort sehen, ob du ein Buch schon hast
• Statistik über deine Sammlung

VERLEIHEN OHNE VERGESSEN
Trag ein, wer sich ein Buch ausgeborgt hat. Du siehst jederzeit, was wo ist und seit wann.

BÜCHER IN DER NÄHE
Wenn du möchtest, zeigst du einzelne Bücher anderen in deiner Umgebung und findest ihre. Im Chat fragst du nach und machst dir alles Weitere selbst aus. Unter „Für dich“ stehen Bücher, die zu deinen Bewertungen passen, immer mit dem Grund dafür.

DEINE DATEN GEHÖREN DIR
• Alles ist privat, bis du ein Buch selbst veröffentlichst
• Andere sehen nur die ungefähre Entfernung, nie deinen Standort
• Personen kannst du sperren und melden
• Keine Werbung. Empfehlungen entstehen nur aus deinen eigenen Bewertungen, und nur du siehst sie
• Dein Konto löschst du direkt in der App

SCHNELL ZUR HAND
Ein Widget für Home-Bildschirm, Sperrbildschirm und Kontrollzentrum öffnet direkt den Scanner. Deine Bibliothek steht dir auch im Browser zur Verfügung, dort unter dem Namen Bookly.

Die App ist kostenlos. Sie braucht eine Internetverbindung und ein Konto, das du mit Apple oder Google anlegst. Ausprobieren kannst du sie auch ohne Anmeldung.
```

**Neue Funktionen** (nur bei Updates, bei Version 1.0 leer)

| Feld | Wert |
|---|---|
| Support-URL | `https://<adresse>/kontakt` |
| Marketing-URL | leer |
| Datenschutz-URL | `https://<adresse>/datenschutz` |
| Copyright | `2027` und dein Name |
| Kategorie | Bücher, zweite: Lifestyle |
| Preis | Kostenlos |
| Länder | Österreich, Deutschland, Schweiz, denn die App gibt es nur auf Deutsch |
| Lizenzvertrag | Apples Standard-EULA. Die eigenen Nutzungsbedingungen stehen in der App |
| Inhaltsrechte | Ja, die App zeigt Inhalte Dritter (Buchdaten und Cover). Die Frage nach den Rechten daran beantwortest du selbst, siehe oben zu Amazon |

## Bilder

Der Workflow [iOS Store-Bilder](../.github/workflows/ios-store.yml) erzeugt sie mit erfundenen Beispieldaten in den verlangten Größen und legt sie als Artefakte `store-iphone` (1206 x 2622) und `store-ipad` (2064 x 2752) ab. Die Reihenfolge ergibt sich aus der Nummer im Dateinamen. Für das iPad genügen 1, 2 und 5, die anderen zeigen auf dem großen Bildschirm viel leere Fläche.

Daraus zeichnet `node ios/AppStore/render.cjs <aufnahmen> <ziel>` die fertigen Bilder mit Überschrift, dazu die **Kopfzeile** der Produktseite (`kopfzeile.png`, 3840 x 1646) und das Bild für die **Suchergebnisse** (`suchergebnisse.png`, 3840 x 2560). `<aufnahmen>` ist ein Ordner mit `iphone/` und `ipad/` aus den Artefakten. Die Kopfzeile nimmt App Store Connect nur als PNG an. Preise, Webadressen und Auszeichnungen sind in den Bildern nicht erlaubt.

## Datenschutzangaben

Unter **App-Datenschutz**: Ja, die App erfasst Daten. Alle folgenden Angaben sind **mit der Identität verknüpft**, dienen der **App-Funktionalität** und **nicht dem Tracking**. Standort und Benutzerinhalte dienen zusätzlich der **Produktpersonalisierung**, weil die Empfehlungen aus Bewertungen, Merkliste und Umkreis entstehen. Sie entsprechen `ios/Bookly/PrivacyInfo.xcprivacy`, Änderungen immer an beiden Stellen machen.

| Datentyp | Warum |
|---|---|
| E-Mail-Adresse | Anmeldung |
| Benutzer-ID | Konto und Name im Profil |
| Ungefährer Standort | Bücher in der Nähe, auf rund einen Kilometer gerundet |
| E-Mails oder Textnachrichten | Chat |
| Andere Benutzerinhalte | Bücher, Bewertungen, Notizen, Meldungen |

## Altersfreigabe

| Frage | Antwort |
|---|---|
| Kindersicherung, Altersprüfung | Nein |
| Uneingeschränkter Webzugriff | Nein |
| Nutzergenerierte Inhalte | Ja |
| Soziale Medien | Nein, es gibt keinen Feed, der Beiträge verbreitet |
| Nachrichten und Chat | Ja |
| Standort teilen | Nein, andere sehen nur gerundete Kilometer |
| Werbung | Nein |
| Gewalt, Sexualität, Glücksspiel, Drogen, Medizin | Nie |

Die Nutzungsbedingungen erlauben ein eigenes Konto ab 14 Jahren. Liegt die errechnete Freigabe darunter, eine höhere wählen. Bei Version 1.0 waren es 4+, gewählt ist „Ab 16 Jahren“, denn dazwischen gibt es nur 13.

## Angaben für die Prüfung

**Anmeldung erforderlich:** Nein, das Feld verlangt sonst Zugangsdaten. Benutzername und Passwort gibt es nicht, der Weg steht in den Notizen. Als Kontakt den eigenen Namen, Telefonnummer und E-Mail-Adresse eintragen.

**Notizen:**

```text
HOW TO SIGN IN WITHOUT AN ACCOUNT
1. Open the app and tap "Anmelden" (sign in).
2. On the web page that opens (our website is called Bookly), tap "Ohne Anmeldung ausprobieren" (try without signing in).
3. Tap "Erlauben" (allow) to return to the app.
You get your own sample library with books, nearby books, friends and a chat. All features work, including reporting, blocking and account deletion. The sample data starts over after about an hour without use. You can also use "Mit Apple anmelden" (Sign in with Apple) to create a real account.

WHAT THE APP DOES
It keeps track of the books you own at home: scan the ISBN barcode, set a reading status, and note who borrowed a book. Users may publish individual books so that people nearby can ask to borrow them. The app is in German, free, without ads or purchases.

SCANNING
Tab "Scannen". Point the camera at the barcode of any book, or type an ISBN, for example 9783596215225.

USER-GENERATED CONTENT (GUIDELINE 1.2)
- Names, messages and published books with abusive words are rejected by the server.
- Report and block: open a person's page, menu with the three dots, "Melden" (report) and "Sperren" (block).
- The operator reviews reports, normally within 24 hours, and can suspend accounts.
- The terms of use are linked on the sign-in page and in the profile. They do not tolerate objectionable content.
- Contact: "Hilfe und Kontakt" on the sign-in screen and in the profile.

ACCOUNT DELETION (GUIDELINE 5.1.1(v))
Tab "Bibliothek", person icon at the top left, "Konto löschen" at the bottom. This deletes all data at once and revokes the Sign in with Apple token.

LOCATION
Only used when the user taps "Aktuellen Standort verwenden" in the profile. It is rounded to about 1 km. Others only see a distance in whole kilometres.
```

## Welche Vorgabe wo erfüllt ist

| Richtlinie | Umsetzung |
|---|---|
| 1.2 Nutzergenerierte Inhalte | `WordFilter`, Melden, Sperren, Kontosperre, Kontaktseite |
| 2.1 Zugang für die Prüfung | Demo-Modus ohne Anmeldung |
| 4.8 Anmeldung | „Mit Apple anmelden“ neben Google |
| 5.1.1 Datenschutz und Kontolöschung | Links auf der Startseite und im Profil, Konto löschen im Profil, Widerruf bei Apple |
| Datenschutzmanifest | `ios/Bookly/PrivacyInfo.xcprivacy` |
| Exportkontrolle | `ITSAppUsesNonExemptEncryption` ist `false`, die App verwendet nur HTTPS und Funktionen von iOS |
| SDK | Ab April 2027 verlangt Apple Xcode 27, die Workflows laufen auf `xcode-27` |

Quellen: [App Review Guidelines](https://developer.apple.com/app-store/review/guidelines/), [Upcoming Requirements](https://developer.apple.com/support/upcoming-requirements/), [Screenshot specifications](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/), [Account deletion](https://developer.apple.com/help/app-review/guideline-reference/5-1-1-account-deletion/)
