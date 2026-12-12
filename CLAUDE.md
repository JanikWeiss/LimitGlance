# CLAUDE.md – Hinweise für Claude Code

LimitGlance zeigt die Nutzungslimits von claude.ai (5-Stunden-Fenster, Woche, Modell-Limits, Zusatznutzung) als Mac-Menüleisten-App, iPhone-App mit Widget und Windows-Tray-App. Inoffiziell, nicht mit Anthropic verbunden. Kommunikation mit Nutzer:innen dieses Repos bitte auf **Deutsch**, einfach und Schritt für Schritt – viele sind keine Entwickler:innen.

## Aufbau

- `apple/LimitGlanceKit/` – Swift-Paket mit der gesamten Logik (`Core/`) und gemeinsamen SwiftUI-Bausteinen (`UI/`). Tests: `cd apple/LimitGlanceKit && swift test`.
- `apple/macOS/`, `apple/iOS/`, `apple/Widget/` – die drei Apple-Ziele. Projekt wird aus `apple/project.yml` mit XcodeGen erzeugt; `apple/LimitGlance.xcodeproj` ist eingecheckt.
- `apple/Config/Signing.xcconfig` – Standardwerte. **Eigene Signatur immer in `apple/Config/Signing.local.xcconfig`** (von Git ignoriert), nie in der eingecheckten Datei.
- `windows/` – .NET 10: `LimitGlance.Core` (Logik, plattformunabhängig, xUnit-Tests) und `LimitGlance.App` (WPF, WebView2, H.NotifyIcon).
- `fixtures/` – gemeinsame Testdaten; Swift und C# müssen dieselben Ergebnisse liefern (`expected.json`).
- `docs/API.md` – die inoffizielle Datenquelle und alle Regeln.

Wichtige Regeln: Parser-Änderungen immer in Swift **und** C# plus Fixture. Texte in beiden `Strings`-Tabellen. Keine Tracking-Bibliotheken, keine Server außer claude.ai, kein Anthropic-Logo.

## iPhone-App bauen und installieren

Ziel: Die App auf dem angeschlossenen iPhone der Person installieren. Arbeite die Schritte der Reihe nach ab, erkläre jeweils kurz auf Deutsch, was du tust, und halte an, wenn die Person etwas tun muss.

1. **Voraussetzungen prüfen**
   - `xcodebuild -version` → Xcode 16 oder neuer. Fehlt Xcode oder kommt ein Fehler zu den Command Line Tools: Person bitten, Xcode aus dem App Store zu installieren und einmal zu starten; danach `sudo xcode-select -s /Applications/Xcode.app`.
   - `xcrun devicectl list devices` → ein iPhone mit Status „connected“/„available“. Sonst: Person bitten, das iPhone per Kabel anzuschließen, zu entsperren und „Vertrauen“ zu tippen.
   - Entwicklermodus: Falls Build/Installation mit „Developer Mode“ scheitert, Person durch `docs/IPHONE.md` Teil A Schritt 5 führen.

2. **Team-ID ermitteln** (10 Zeichen, Großbuchstaben/Ziffern)
   - Zuerst: `defaults read com.apple.dt.Xcode IDEProvisioningTeamByIdentifier 2>/dev/null` bzw. `defaults read com.apple.dt.Xcode IDEProvisioningTeams 2>/dev/null` → `teamID`.
   - Sonst aus einem vorhandenen Zertifikat: `security find-certificate -a -c "Apple Development" -p | openssl x509 -noout -subject` → der Wert hinter `OU=` ist die Team-ID.
   - Gibt es keins von beidem: Die Person ist vermutlich nicht in Xcode angemeldet → bitte `Xcode → Settings → Accounts → + → Apple Account` erledigen lassen und erneut prüfen. Notfalls `open apple/LimitGlance.xcodeproj` und die Person bei Ziel „LimitGlance“ unter *Signing & Capabilities* ihr Team wählen lassen; die Team-ID steht dann in `apple/LimitGlance.xcodeproj/project.pbxproj` als `DEVELOPMENT_TEAM` (diese Änderung danach mit `git checkout apple/LimitGlance.xcodeproj` verwerfen).
   - Gibt es mehrere Teams, die Person fragen, welches.

3. **Signatur eintragen** – Datei `apple/Config/Signing.local.xcconfig` anlegen:
   ```
   DEVELOPMENT_TEAM = <TEAM-ID>
   BUNDLE_ID_PREFIX = <eindeutiges Präfix>
   ```
   Präfix: aus dem macOS-Benutzernamen ableiten, nur Kleinbuchstaben/Ziffern/Punkte, z. B. `de.<benutzername>.lg`. Existiert die Datei schon, Werte beibehalten (sonst neue App-IDs → Limit von 10 pro Woche bei kostenlosen Konten).

4. **Bauen und installieren**: `apple/scripts/install-iphone.sh` ausführen (Timeout großzügig, erster Build 3–8 Minuten). Das Skript erzeugt bei Bedarf das Xcode-Projekt (installiert dafür XcodeGen über Homebrew), findet das iPhone, baut mit `-allowProvisioningUpdates` und installiert per `devicectl`.
   Typische Fehler und Lösungen stehen in `docs/IPHONE.md` unter „Wenn etwas nicht klappt“. Bei „bundle identifier not available“ das Präfix ändern. Bei Schlüsselbund-Abfragen die Person bitten, ihr Mac-Passwort einzugeben und „Immer erlauben“ zu klicken.

5. **Abschluss**: Der Person sagen, dass sie auf dem iPhone unter *Einstellungen → Allgemein → VPN und Geräteverwaltung* dem Entwickler vertrauen muss (nur kostenlose Apple-ID), dann die App öffnen, anmelden und das Widget hinzufügen (`docs/IPHONE.md` Teil D). Hinweis auf die 7-Tage-Grenze bei kostenlosen Apple-IDs und dass `apple/scripts/install-iphone.sh` erneut ausgeführt werden kann.

## Sonstige Befehle

```bash
dotnet test windows/tests/LimitGlance.Core.Tests          # C#-Tests (Linux/Mac/Windows)
dotnet build windows/src/LimitGlance.App -r win-x64       # Windows-App bauen (geht auch auf Mac/Linux)
cd apple/LimitGlanceKit && swift test                     # Swift-Tests (Mac)
cd apple && xcodegen generate                             # Xcode-Projekt nach Änderungen an project.yml
python3 tools/make_icons.py                               # App-Symbole neu erzeugen (Pillow)
```

Releases: Tag `vX.Y.Z` pushen → `.github/workflows/release.yml` baut Mac-DMG/ZIP und Windows-EXEs und legt einen Release-Entwurf an.
