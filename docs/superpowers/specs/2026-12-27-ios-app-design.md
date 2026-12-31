# Bookly: native iOS-App

Stand: 27. Dezember 2026

## Ziel

Die Bibliothek am iPhone ohne Browser verwenden: schnell scannen (mit Vibration), stöbern, Lesestatus und Verleih pflegen.

Nicht Ziel: Offline-Betrieb, Mitteilungen, Import und Export (bleiben im Web). Die Veröffentlichung im App Store kam am 31. Dezember 2026 dazu, siehe [App Store](../../app-store.md).

## Wege

| Frage | Verworfen | Gewählt |
|---|---|---|
| Technik | .NET MAUI (kein nativer Scanner, großes Paket), Web-Ansicht in einer Hülle (keine native App) | **SwiftUI ab iOS 18**, ohne fremde Bibliotheken |
| Anmeldung | Cookie aus einer eingebetteten Web-Ansicht (Google sperrt diese), Service-Token in der App (ein Geheimnis für alle, keine Person dahinter) | **Managed OAuth von Cloudflare Access** im Systembrowser, mit PKCE |
| Zugang zur API | API direkt veröffentlichen (zweite Tür, zweite Prüfung) | **UI reicht `/api/library/*` weiter** und prüft wie bisher das signierte Token |
| Scanner | VisionKit (`DataScannerViewController`), blieb am iPhone schwarz | **AVFoundation** mit eigener Vorschau |

## Entscheidungen

- **Anmeldung:** Die App fragt den Server nach seinen OAuth-Adressen, registriert sich selbst und öffnet die Anmeldung mit `ASWebAuthenticationSession`. Access- und Refresh-Token liegen im Schlüsselbund, nur auf diesem Gerät. Regeln und erlaubte Konten bleiben allein in Cloudflare.
- **Serveradresse wird beim ersten Start eingegeben:** Das Repo ist öffentlich und enthält keine Adressen des Betriebs. Der Build für den App Store bekommt die Adresse als Einstellung (`BOOKLY_SERVER`) und fragt nicht danach. Unverschlüsseltes HTTP geht nur im lokalen Netz, für die Entwicklung.
- **Weiterleitungen werden nicht verfolgt:** So landet das Token nie auf einem anderen Server.
- **Scanner nimmt nur gültige ISBN-13 (978/979):** Preis- und Zusatzcodes am Buchrücken lösen nichts aus. Jede erkannte ISBN vibriert sofort, noch vor der Antwort des Servers.
- **Widget für den schnellen Scan:** Homescreen, Sperrbildschirm und Kontrollzentrum. Es zeigt keine Daten und braucht daher weder das Token noch eine App-Gruppe. Es öffnet nur `bookly://scan`; mehr kann auch eine fremde App über diese Adresse nicht auslösen.
- **Cover** kommen über `coverPath` vom eigenen Server und bleiben am Gerät gespeichert. Fehlt ein Bild, erscheint der Titel als Buchdeckel wie im Web.
- **Projektdatei von Hand, ohne Generator:** Xcode-Ordner werden synchronisiert, neue Dateien brauchen keinen Eintrag.
- **Prüfung in der CI:** GitHubs Mac-Rechner bauen die App und führen Unit- und Oberflächentests im Simulator aus. Die Oberflächentests verwenden eine eingebaute Beispielbibliothek (nur in Debug-Builds).

## Einmalige Einstellung in Cloudflare Access

In der Access-Anwendung unter „Advanced settings“ **Managed OAuth** einschalten, mit der erlaubten Redirect-Adresse `io.github.jfuerlinger.bookly:/oauth/callback`. Zurück geht es durch Ausschalten; die Web-Oberfläche ist davon nicht betroffen.
