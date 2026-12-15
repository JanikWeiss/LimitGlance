# CLAUDE.md – Hinweise für Claude Code

LimitGlance zeigt die Nutzungslimits von claude.ai (5-Stunden-Fenster, Woche, Modell-Limits, Zusatznutzung) als Mac-Menüleisten-App und Windows-Tray-App. Inoffiziell, nicht mit Anthropic verbunden. Kommunikation mit Nutzer:innen dieses Repos bitte auf **Deutsch**, einfach und Schritt für Schritt – viele sind keine Entwickler:innen.

## Aufbau

- `apple/LimitGlanceKit/` – Swift-Paket mit der gesamten Logik (`Core/`) und gemeinsamen SwiftUI-Bausteinen (`UI/`). Tests: `cd apple/LimitGlanceKit && swift test`.
- `apple/macOS/` – die Mac-App. Projekt wird aus `apple/project.yml` mit XcodeGen erzeugt; `apple/LimitGlance.xcodeproj` ist eingecheckt. Veröffentlicht werden nur Mac und Windows.
- `apple/Config/Signing.xcconfig` – Standardwerte. **Eigene Signatur immer in `apple/Config/Signing.local.xcconfig`** (von Git ignoriert), nie in der eingecheckten Datei.
- `windows/` – .NET 10: `LimitGlance.Core` (Logik, plattformunabhängig, xUnit-Tests) und `LimitGlance.App` (WPF, WebView2, H.NotifyIcon).
- `fixtures/` – gemeinsame Testdaten; Swift und C# müssen dieselben Ergebnisse liefern (`expected.json`).
- `docs/API.md` – die inoffizielle Datenquelle und alle Regeln.

Wichtige Regeln: Parser-Änderungen immer in Swift **und** C# plus Fixture. Texte in beiden `Strings`-Tabellen. Keine Tracking-Bibliotheken, keine Server außer claude.ai, kein Anthropic-Logo.

## Sonstige Befehle

```bash
dotnet test windows/tests/LimitGlance.Core.Tests          # C#-Tests (Linux/Mac/Windows)
dotnet build windows/src/LimitGlance.App -r win-x64       # Windows-App bauen (geht auch auf Mac/Linux)
cd apple/LimitGlanceKit && swift test                     # Swift-Tests (Mac)
cd apple && xcodegen generate                             # Xcode-Projekt nach Änderungen an project.yml
python3 tools/make_icons.py                               # App-Symbole neu erzeugen (Pillow)
```

Releases: Tag `vX.Y.Z` pushen → `.github/workflows/release.yml` baut Mac-DMG/ZIP und Windows-EXEs und legt einen Release-Entwurf an.
