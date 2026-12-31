# Bücher aus dem Teilen-Menü von Amazon

Stand: 31. Dezember 2026

## Ziel

Joe teilt unter iOS ein Buch aus Amazon mit „Büchernachbar“, danach steht es in der Bibliothek.

Nicht Ziel: Teilen aus anderen Shops, eine Teilen-Funktion im Web oder unter Android.

## Vorgehen

| Weg | Bewertung |
|---|---|
| Kurzbefehl (Shortcuts) statt Erweiterung | Verworfen: muss jeder selbst einrichten, keine Anmeldung der App |
| Erweiterung öffnet die App, die App nimmt das Buch auf | Verworfen: iOS erlaubt Teilen-Erweiterungen das Öffnen der App nicht |
| App erkennt das Buch am Gerät | Verworfen: Änderungen bei Amazon bräuchten eine neue App-Version, CLI und MCP-Server hätten nichts davon |
| **Erweiterung schickt den Link an den Server** | Gewählt: eine Stelle für die Erkennung, dieselbe Funktion in App, CLI und MCP-Server |

## Entscheidungen

- **Ohne Rückfrage:** Das Teilen nimmt das Buch sofort als ungelesen auf. Danach lässt es sich mit einem Tipp auf die Merkliste setzen.
- **Erkennung:** Die Produktnummer gedruckter Bücher ist ihre ISBN-10 und steht im Link. Kurzen Links folgt der Server Schritt für Schritt und nur zu Adressen von Amazon, damit niemand ihn andere Adressen aufrufen lässt. Nur ohne ISBN-10 liest `AmazonProvider` die Produktseite, mit denselben Pausen wie sonst.
- **Schalter:** `Amazon__Enabled=false` verhindert jeden Aufruf bei Amazon. Volle Links zu gedruckten Büchern brauchen keinen und gehen weiter.
- **Status 424**, wenn Amazon nicht antwortet: 502 bis 504 verstehen die Programme als Ausfall von Bookly.
- **Anmeldung:** Die Erweiterung ist Mitglied der Schlüsselbundgruppe, in der die App ihre Anmeldung schon ablegt. Niemand muss sich neu anmelden. Weil jedes Refresh-Token nur einmal gilt, sieht `Session` vor und nach dem Erneuern nach, ob die andere Seite schneller war.
- **Datenschutz:** Vom geteilten Inhalt gehen nur Webadressen an den Server, gespeichert wird der Link nicht.
