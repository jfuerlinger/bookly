# Die App für iPhone und iPad

[Zurück zur Übersicht](README.md)

Die Bookly-App zeigt dieselbe Bibliothek wie die Website. Was du in der einen änderst, siehst du auch in der anderen. Sie braucht iOS 18 oder neuer und eine Internetverbindung.

Die App gibt es nicht im App Store. Wie sie auf das iPhone kommt, steht in der [Anleitung zur Installation](https://github.com/jfuerlinger/bookly/blob/main/ios/README.md).

## Anmelden

1. Gib beim ersten Start die Adresse deiner Bibliothek ein, dieselbe wie im Browser.
2. Tippe auf **Anmelden** und melde dich mit demselben Konto an wie im Browser.
3. Fragt Bookly, ob die App auf deine Bibliothek zugreifen darf, wähle **Erlauben**.

<img src="bilder/ios-anmeldung.png" alt="Erster Start der App mit dem Feld für die Adresse der Bibliothek" width="300">

Du bleibst angemeldet, solange du die App regelmäßig verwendest. Abmelden kannst du dich in der **Bibliothek** im Menü mit den drei Punkten.

## Bibliothek und Bücher

| Bibliothek | Buch |
|---|---|
| <img src="bilder/ios-bibliothek.png" alt="Bibliothek in der App mit Filtern und Büchern als Kacheln" width="300"> | <img src="bilder/ios-buch.png" alt="Ein Buch in der App mit Bewertung, Lesestatus und Verleih" width="300"> |

- **Suchen und filtern:** Das Suchfeld und die Filter stehen über den Büchern, die Sortierung im Menü mit den drei Punkten.
- **Neu laden:** Ziehe die Liste nach unten.
- **Von Hand anlegen:** Tippe auf **+**.
- **Bewerten:** Tippe auf einen Stern. Ein zweiter Tipp auf denselben Stern nimmt die Bewertung zurück.
- **Status, Verleih und Notizen** änderst du direkt beim Buch, alles andere über **Bearbeiten**.

## Scannen

Öffne **Scannen** und halte den Strichcode vor die Kamera, sie startet von selbst. Bei jedem erkannten Buch vibriert das iPhone, der Rand wird grün und die ISBN erscheint. Etwa 15 bis 20 cm Abstand passen am besten. Du kannst gleich das nächste Buch davorhalten. Die Kamera musst du nur beim ersten Mal erlauben.

<img src="bilder/ios-scannen.png" alt="Scannen in der App mit einem aufgenommenen Buch und einer unbekannten ISBN" width="300">

Das Bild stammt von einem Gerät ohne Kamera. Bei dir ist oben das Kamerabild zu sehen.

Bei **Aufnehmen in** wählst du Bibliothek oder Merkliste. Die Meldungen bedeuten dasselbe wie auf der Website, siehe [Bücher scannen](scannen.md#was-nach-dem-scan-passiert). Einen fehlgeschlagenen Eintrag entfernst du, indem du ihn nach links wischst.

## Schnell scannen mit dem Widget

Das Widget öffnet mit einem Tipp direkt den Scanner.

<img src="bilder/ios-widget.png" alt="Das Widget „Buch scannen“ für den Home-Bildschirm" width="170">

| Wo | So fügst du es hinzu |
|---|---|
| **Home-Bildschirm** | Halte eine freie Stelle gedrückt, tippe auf **Bearbeiten**, dann auf **Widget hinzufügen** und suche nach Bookly. |
| **Sperrbildschirm** | Halte den Sperrbildschirm gedrückt, tippe auf **Anpassen** und füge bei den Widgets Bookly hinzu. |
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
| „Kein Zugriff auf die Kamera“ | Tippe auf **Einstellungen öffnen** und erlaube dort die Kamera. |
| „Kein Scanner auf diesem Gerät“ | Das Gerät hat keine Kamera. Tippe die ISBN ein. |
| Die App öffnet sich nicht mehr | Bei Installation mit einer kostenlosen Apple-ID läuft sie nach sieben Tagen ab und muss neu aufgespielt werden. |
