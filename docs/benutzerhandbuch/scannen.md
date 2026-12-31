# Bücher scannen

[Zurück zur Übersicht](README.md)

## Mit der Kamera

1. Öffne **Scannen**.
2. Wähle bei **Aufnehmen in**, wohin die Bücher kommen: **Bibliothek** für Bücher, die ihr besitzt, **Merkliste** für Bücher, die ihr noch haben wollt.
3. Tippe auf **Kamera starten** und halte den Strichcode in den Rahmen.

<img src="bilder/scannen-kamera.png" alt="Scanner am Handy: Der Rahmen um den Strichcode ist grün und „ISBN erkannt“ wird angezeigt" width="300">

Wird der Strichcode erkannt, wird der Rahmen kurz grün und „ISBN erkannt“ erscheint. Dazu vibriert das Handy. Geräte ohne Vibration im Browser, etwa das iPhone, spielen einen kurzen Ton.

Die Kamera läuft weiter, du kannst also gleich das nächste Buch davorhalten. Mit **Kamera beenden** hörst du auf.

Am iPhone und in Safari am Mac bleibt die Kamera danach noch bis zu 5 Minuten reserviert, damit der nächste Scan nicht wieder nach der Erlaubnis fragt. So lange kann auch die Kameraanzeige des Geräts leuchten. Aufgenommen wird dabei nichts.

## Ohne Kamera

Tippe die Nummer bei **oder ISBN eintippen** ein und wähle **Hinzufügen**. Bindestriche und Leerzeichen sind egal, auch die alten zehnstelligen ISBN funktionieren.

## Aus Amazon

Mit der [App für iPhone und iPad](ios-app.md#bücher-aus-amazon-übernehmen) nimmst du ein Buch über das Teilen-Menü von Amazon auf, ganz ohne Strichcode.

## Was nach dem Scan passiert

Unter **Gerade gescannt** steht zu jedem Buch das Ergebnis:

![Liste der gescannten Bücher mit den Ergebnissen „Aufgenommen“, „War schon da“ und „keine Buchdaten gefunden“](bilder/scannen-ergebnis.png)

| Meldung | Bedeutung |
|---|---|
| **Aufgenommen** | Das Buch ist neu in der Bibliothek oder auf der Merkliste. |
| **War schon da** | Das Buch gibt es schon, in Klammern steht sein Lesestatus. Es ändert sich nichts. |
| **keine Buchdaten gefunden** | Kein Katalog kennt die ISBN. Mit **Von Hand eintragen** legst du das Buch selbst an, die ISBN ist schon ausgefüllt. |

Tippe auf die **ISBN**, um sie in die Zwischenablage zu kopieren. Daneben erscheint kurz „Kopiert“, dann kannst du sie in jeder anderen App einfügen.

**Entfernen** räumt einen fehlgeschlagenen Eintrag aus der Liste. In der Bibliothek ändert sich dadurch nichts, denn gespeichert war davon noch nichts.

Die Buchdaten kommen aus der Deutschen Nationalbibliothek, Open Library und Google Books. Das gilt für deutsche wie für fremdsprachige Bücher. Kennt keiner davon das Buch oder fehlt danach noch etwas, versucht Bookly es zuletzt bei Amazon. Amazon sperrt solche Abfragen manchmal, dann bleibt die Lücke. Woher der Titel stammt, steht beim Buch unter **Details**.

Hat kein Katalog ein Cover, sucht Bookly es über die ISBN zuerst bei Amazon, dann bei Google.

Ein Buch von der Merkliste ist jetzt im Regal? Ein neuer Scan ändert den Status nicht. Öffne das Buch und tippe auf **Ungelesen**.

## Kamera dauerhaft erlauben

Die Namen der Menüs können je nach Version des Geräts etwas abweichen.

- **iPhone, in Safari:** Öffne auf der Bookly-Seite über die Adressleiste die Einstellungen für die Website und stelle **Kamera** auf **Erlauben**.
- **iPhone, Symbol am Home-Bildschirm:** iOS fragt nach jedem Start neu. Das lässt sich derzeit nicht abstellen ([bekannter Fehler bei Apple](https://bugs.webkit.org/show_bug.cgi?id=327237)). Wer oft scannt, öffnet Bookly besser direkt in Safari.
- **Android, in Chrome:** Wähle bei der Abfrage, dass die Kamera beim Besuch der Website immer erlaubt ist, nicht nur dieses Mal.
- **iPhone, in Chrome, Edge oder Firefox:** Diese Browser können sich die Erlaubnis am iPhone nicht merken. Nimm dort Safari.
- **Computer, in Firefox:** Hake bei der Abfrage **Diese Entscheidung merken** an und wähle **Erlauben**.
- **Computer, in Chrome oder Edge:** Klicke auf das Symbol für die Kamera oder die Website-Einstellungen in der Adressleiste und lass die Kamera zu.

## Wenn es nicht klappt

| Problem | Lösung |
|---|---|
| „Der Kamerazugriff ist nicht erlaubt“ | Erlaube die Kamera in den Browser-Einstellungen für die Seite und starte sie neu. |
| „Die Kamera wird gerade von einer anderen App verwendet“ | Schließe die andere App, etwa einen Videoanruf. |
| „Die Kamera steht nur über HTTPS zur Verfügung“ | Öffne Bookly über die Adresse mit `https://`. |
| Der Strichcode wird nicht erkannt | Sorge für mehr Licht, halte das Buch ruhig und etwas weiter weg. Sonst tippe die ISBN ein. |
| Der Strichcode ist keine ISBN | Bookly liest nur Strichcodes, die mit 978 oder 979 beginnen. Bei älteren Büchern steht die ISBN oft im Impressum. |
