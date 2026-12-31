# Die App für iPhone und iPad

[Zurück zur Übersicht](README.md)

Die App heißt **Büchernachbar** und zeigt dieselbe Bibliothek wie die Website Bookly. Was du in der einen änderst, siehst du auch in der anderen. Sie braucht iOS 18 oder neuer und eine Internetverbindung.

Die App gibt es nicht im App Store. Wie sie auf das iPhone kommt, steht in der [Anleitung zur Installation](https://github.com/jfuerlinger/bookly/blob/main/ios/README.md).

Du erkennst die App am Bücherregal, das du auch von der Anmeldeseite kennst. Im dunklen Modus wird das App-Symbol dunkel.

<img src="bilder/ios-symbol.png" alt="Das App-Symbol mit dem Bücherregal, links hell und rechts dunkel" width="300">

## Anmelden

1. Fragt die App beim ersten Start nach der Adresse deiner Bibliothek, gib dieselbe ein wie im Browser. Ist die Adresse schon vorgegeben, erreichst du das Feld über **Eigenen Server verwenden**.
2. Tippe auf **Anmelden** und melde dich mit demselben Konto an wie im Browser.
3. Bookly fragt, ob die App auf dein Regal zugreifen darf. Sie erscheint dabei als rotes Buch, das über einer Lücke im Regal wartet. Hast du die Anmeldung gerade selbst gestartet, wähle **Erlauben**, sonst **Ablehnen**.

| Erster Start | Zugriff erlauben |
|---|---|
| <img src="bilder/ios-anmeldung.png" alt="Erster Start der App mit dem Feld für die Adresse der Bibliothek" width="300"> | <img src="bilder/zugriff-erlauben.png" alt="Frage, ob die App auf das Regal zugreifen darf, mit den Schaltflächen „Erlauben“ und „Ablehnen“ über einem Bücherregal" width="300"> |

Du bleibst angemeldet, solange du die App regelmäßig verwendest. Abmelden kannst du dich in der **Bibliothek** im Menü mit den drei Punkten.

## Bibliothek und Bücher

| Bibliothek | Buch |
|---|---|
| <img src="bilder/ios-bibliothek.png" alt="Bibliothek in der App mit Filtern und Büchern als Kacheln" width="300"> | <img src="bilder/ios-buch.png" alt="Ein Buch in der App mit Bewertung, Lesestatus und Verleih" width="300"> |

- **Suchen und filtern:** Das Suchfeld und die Filter stehen über den Büchern, die Sortierung im Menü mit den drei Punkten.
- **Nach Strichcode suchen:** Tippe oben auf das Symbol mit dem Strichcode und halte das Buch vor die Kamera. Bookly zeigt dir, ob du es schon hast, und nimmt dabei nichts auf. Eine ISBN kannst du auch ins Suchfeld tippen.
- **Neu laden:** Ziehe die Liste nach unten.
- **Von Hand anlegen:** Tippe auf **+**.
- **Bewerten:** Tippe auf einen Stern. Ein zweiter Tipp auf denselben Stern nimmt die Bewertung zurück.
- **Status, Verleih, Sichtbarkeit und Notizen** änderst du direkt beim Buch, alles andere über **Bearbeiten**.

## Scannen

Öffne **Scannen** und halte den Strichcode vor die Kamera, sie startet von selbst. Bei jedem erkannten Buch vibriert das iPhone, der Rand wird grün und die ISBN erscheint. Etwa 15 bis 20 cm Abstand passen am besten. Du kannst gleich das nächste Buch davorhalten. Die Kamera musst du nur beim ersten Mal erlauben.

<img src="bilder/ios-scannen.png" alt="Scannen in der App mit einem aufgenommenen Buch und einer unbekannten ISBN" width="300">

Das Bild stammt von einem Gerät ohne Kamera. Bei dir ist oben das Kamerabild zu sehen.

Bei **Aufnehmen in** wählst du Bibliothek oder Merkliste. Die Meldungen bedeuten dasselbe wie auf der Website, siehe [Bücher scannen](scannen.md#was-nach-dem-scan-passiert). Einen fehlgeschlagenen Eintrag entfernst du, indem du ihn nach links wischst. Tippst du auf eine ISBN in der Liste, wird sie in die Zwischenablage kopiert.

## Bücher aus Amazon übernehmen

Ein Buch, das du bei Amazon ansiehst, kommt mit wenigen Tipps in deine Bibliothek. Du brauchst dafür Version 1.1 der App oder neuer und musst darin angemeldet sein.

1. Öffne das Buch in der Amazon-App oder in Safari und tippe auf das Teilen-Symbol.
2. Tippe in der Reihe mit den Apps auf **Büchernachbar**. Fehlt es dort, wische ganz nach rechts, tippe auf **Mehr** und füge es hinzu.
3. Bookly nimmt das Buch gleich auf und zeigt es dir. Hast du es noch nicht gekauft, tippe auf **Lieber auf die Merkliste**. **Fertig** bringt dich zurück zu Amazon.

<img src="bilder/ios-teilen.png" alt="Nach dem Teilen aus Amazon: Cover, Titel und die Meldung „In deine Bibliothek aufgenommen“" width="300">

Am sichersten klappt es mit der gedruckten Ausgabe. Bei E-Books muss Bookly erst bei Amazon nachsehen, zu welcher ISBN sie gehören, und Amazon sperrt das manchmal. An Bookly geht nur der Link, nicht der übrige geteilte Text.

## Bücher in der Nähe

| Alle | Für dich | Buch einer anderen Person |
|---|---|---|
| <img src="bilder/ios-entdecken.png" alt="Bücher anderer Benutzer in der Nähe mit Name und Entfernung" width="220"> | <img src="bilder/ios-fuer-dich.png" alt="Empfohlene Bücher in der App, darunter jeweils der Grund" width="220"> | <img src="bilder/ios-angebot.png" alt="Das Buch einer anderen Person mit der Schaltfläche „Nachfragen“" width="220"> |

**Entdecken** zeigt veröffentlichte Bücher anderer im Umkreis. Dafür brauchst du einen Standort, siehe [Profil](#profil). Den Umkreis wählst du rechts oben. **Nachfragen** öffnet den Chat mit einem fertigen Text, den du vor dem Senden noch ändern kannst.

**Für dich** zeigt nur Bücher, die zu deinen [Bewertungen](lesen-und-verleihen.md#bewertung) passen, und den Grund dafür. Welche Genres und Autoren Bookly aus deinen Sternen liest, siehst du auf der [Website](entdecken.md#dein-geschmack). Auch Genres änderst du dort.

Ein eigenes Buch veröffentlichst du auf seiner Seite mit **Veröffentlicht**. Was andere dann sehen, steht unter [Entdecken und veröffentlichen](entdecken.md).

## Nachrichten und Freunde

| Nachrichten | Chat | Freunde |
|---|---|---|
| <img src="bilder/ios-nachrichten.png" alt="Liste der Chats mit Zahl der ungelesenen Nachrichten" width="220"> | <img src="bilder/ios-chat.png" alt="Ein Chat in der App" width="220"> | <img src="bilder/ios-freunde.png" alt="Freunde und eine offene Anfrage" width="220"> |

- **Neues:** Die rote Zahl beim Symbol zählt ungelesene Nachrichten und offene Freundschaftsanfragen. Sie erscheint nur, solange die App offen ist, Mitteilungen am Sperrbildschirm gibt es nicht.
- **Freunde** findest du ganz oben unter **Nachrichten**. Such nach dem Namen und tippe dann auf **Als Freund hinzufügen**.
- **Melden und sperren** kannst du jemanden auf seiner Seite im Menü mit den drei Punkten. Im Chat kommst du über das Symbol rechts oben dorthin.

Mehr dazu unter [Freunde und Nachrichten](freunde-und-nachrichten.md).

## Profil

<img src="bilder/ios-profil.png" alt="Profil in der App mit Name und Standort" width="300">

Dein Profil öffnest du in der **Bibliothek** links oben. Dort stellst du Name und Standort ein, veröffentlichst alle Bücher auf einmal, hebst Sperren auf und löschst dein Konto. Ganz unten stehen Datenschutz, Nutzungsbedingungen und Kontakt. Für **Aktuellen Standort verwenden** fragt das iPhone einmal um Erlaubnis. Es ist dasselbe Profil wie auf der [Website](benutzer.md#dein-profil).

## Schnell scannen mit dem Widget

Das Widget öffnet mit einem Tipp direkt den Scanner.

<img src="bilder/ios-widget.png" alt="Das Widget „Buch scannen“ für den Home-Bildschirm" width="170">

| Wo | So fügst du es hinzu |
|---|---|
| **Home-Bildschirm** | Halte eine freie Stelle gedrückt, tippe auf **Bearbeiten**, dann auf **Widget hinzufügen** und suche nach Büchernachbar. |
| **Sperrbildschirm** | Halte den Sperrbildschirm gedrückt, tippe auf **Anpassen** und füge bei den Widgets Büchernachbar hinzu. |
| **Kontrollzentrum** | Öffne es, tippe links oben auf **+**, dann auf **Steuerelement hinzufügen** und suche nach **Buch scannen**. |

Die Namen der Menüs können je nach iOS-Version etwas abweichen. Auf iPhones mit Aktionstaste lässt sich das Steuerelement auch dort hinterlegen.

## Statistik

<img src="bilder/ios-statistik.png" alt="Statistik in der App im dunklen Modus" width="300">

Ein Tipp auf einen Status oder einen Autor öffnet die passenden Bücher. Export und Import gibt es nur auf der [Website](statistik-und-sicherung.md).

## Handbuch in der App

Dieses Handbuch öffnest du in der **Bibliothek** im Menü mit den drei Punkten unter **Handbuch** oder beim Scannen über das Fragezeichen. Beim ersten Mal meldest du dich dafür noch einmal an.

## Wenn es nicht klappt

| Problem | Lösung |
|---|---|
| „Unter dieser Adresse antwortet kein Bookly“ | Prüfe die Adresse auf Tippfehler. |
| „Dieser Server erlaubt keine Anmeldung aus der App“ | Die Anmeldung für Apps ist am Server noch nicht eingeschaltet, siehe [Server vorbereiten](https://github.com/jfuerlinger/bookly/blob/main/ios/README.md#server-vorbereiten). |
| „Büchernachbar darf deinen Standort nicht verwenden“ | Erlaube den Standort in den Einstellungen des iPhones bei Büchernachbar oder such nach deinem Ort. |
| „Kein Zugriff auf die Kamera“ | Tippe auf **Einstellungen öffnen** und erlaube dort die Kamera. |
| „Kein Scanner auf diesem Gerät“ | Das Gerät hat keine Kamera. Tippe die ISBN ein. |
| „Das ist kein Link zu einem Buch bei Amazon“ | Teile direkt die Seite des Buchs, nicht eine Liste oder ein Suchergebnis. |
| „Amazon nennt dazu keine ISBN“ | Wähle bei Amazon die gedruckte Ausgabe und teile diese. |
| „Amazon verrät gerade nicht, welches Buch das ist“ | Tippe die ISBN unter **Scannen** ein. Sie steht bei Amazon in den Produktinformationen. |
| Die App öffnet sich nicht mehr | Bei Installation mit einer kostenlosen Apple-ID läuft sie nach sieben Tagen ab und muss neu aufgespielt werden. |
