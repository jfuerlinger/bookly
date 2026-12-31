# Bookly für iPhone und iPad

Am iPhone und im App Store heißt die App „Büchernachbar“, siehe `BOOKLY_APP_NAME` in `Config/Bookly.xcconfig`.

Native App in SwiftUI, ab iOS 18. Sie spricht mit demselben Server wie die Web-Oberfläche und verwendet dieselbe Anmeldung.

- Bibliothek mit Suche, Filter und Sortierung
- Strichcodes scannen, auch mehrere hintereinander, mit Vibration bei jeder erkannten ISBN
- Bücher aus dem Teilen-Menü übernehmen, etwa aus der Amazon-App
- Widget für Homescreen und Sperrbildschirm sowie ein Element im Kontrollzentrum, die direkt den Scanner öffnen
- Lesestatus, Bewertung, Notizen und Verleih
- Bücher von Hand anlegen, bearbeiten und löschen
- Bücher veröffentlichen und in der Nähe finden, Freunde, Chat, Melden und Sperren
- Profil mit Name, Standort, Sperrliste und Kontolöschung
- Statistik
- Benutzerhandbuch direkt in der App

Import und Export gibt es nur im Web. Die Gründe für den Aufbau stehen im [Design](../docs/superpowers/specs/2026-12-27-ios-app-design.md).

## Auf das eigene iPhone bringen

Voraussetzungen: ein Mac mit Xcode 26 oder neuer (für den App Store Xcode 27) und eine Apple-ID.

1. `cp ios/Config/Local.example.xcconfig ios/Config/Local.xcconfig` und dort die eigene Team-ID eintragen. Git ignoriert die Datei.
2. `open ios/Bookly.xcodeproj`
3. iPhone anschließen, oben als Ziel wählen und auf ▶ klicken. Beim ersten Mal verlangt das iPhone den Entwicklermodus (Einstellungen > Datenschutz & Sicherheit).
4. In der App die Adresse der Bibliothek eingeben und anmelden.

Mit einer kostenlosen Apple-ID läuft die App sieben Tage, dann muss sie neu aufgespielt werden. Mit dem Apple Developer Program hält sie ein Jahr. Wie sie zu TestFlight und in den App Store kommt, steht in [App Store](../docs/app-store.md).

## Server vorbereiten

Mit der [Google-Anmeldung von Bookly](../README.md#anmeldung) ist nichts zu tun. Hinter Cloudflare Access braucht die Anwendung einmalig **Managed OAuth** (Zero Trust > Access controls > Applications > Advanced settings) mit dieser erlaubten Redirect-Adresse:

```
io.github.jfuerlinger.bookly:/oauth/callback
```

## Entwickeln

Mit dem Startargument `-demo` (im Scheme vorbereitet, aber ausgeschaltet) läuft ein Debug-Build ohne Server mit einer Beispielbibliothek, mit `-dark` dazu im dunklen Modus. Gegen den lokalen Server geht es mit der Adresse `http://localhost:5044`. Der Simulator hat keine Kamera, dort die ISBN eintippen.

```bash
cd ios
xcodebuild test -project Bookly.xcodeproj -scheme Bookly -destination 'platform=iOS Simulator,name=iPhone 17'
```

`-share` zeigt die Ansicht der Teilen-Erweiterung mit Beispieldaten, `-share-sheet` öffnet das echte Teilen-Menü. Die Erweiterung (`BooklyShare`) übersetzt nur die Dateien aus `Bookly/`, die im Projekt für sie eingetragen sind. Braucht sie eine weitere, wird das unter **Target Membership** gesetzt.

Die CI (`.github/workflows/ios.yml`) führt dieselben Tests aus und legt Bilder aller Ansichten als Artefakt `ios-screenshots` ab.

Das App-Symbol zeigt das Bücherregal der Anmeldeseite in drei Fassungen (hell, dunkel, getönt). Änderungen gehören in `ios/AppIcon/render.cjs`, das die Bilder im Asset-Katalog neu schreibt.
