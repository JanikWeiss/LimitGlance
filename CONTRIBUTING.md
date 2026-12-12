# Mitmachen

Danke fürs Interesse! Issues und Pull Requests sind willkommen, gern auf Deutsch oder Englisch.

## Grundregeln

- Die Datenquelle (siehe [docs/API.md](docs/API.md)) ist inoffiziell. Neue Felder bitte **in beiden Parsern** (Swift und C#) gleich umsetzen und eine Testdatei in `fixtures/` mit Erwartung in `fixtures/expected.json` ergänzen.
- Neue Texte bitte in **beiden** Tabellen eintragen: `apple/LimitGlanceKit/Sources/LimitGlanceKit/Core/Strings.swift` und `windows/src/LimitGlance.Core/Strings.cs`. Ein Test prüft, dass die Schlüssel übereinstimmen.
- Keine Analyse-/Tracking-Bibliotheken, keine anderen Server als claude.ai.
- Kein Anthropic- oder Claude-Logo verwenden.

## Bauen

**Windows (auch auf Mac/Linux möglich):**
```bash
dotnet test windows/tests/LimitGlance.Core.Tests
dotnet build windows/src/LimitGlance.App -r win-x64
```

**Apple (Mac mit Xcode 16 oder neuer):**
```bash
cd apple/LimitGlanceKit && swift test
cd .. && xcodegen generate   # nur nötig, wenn project.yml geändert wurde
open LimitGlance.xcodeproj
```
