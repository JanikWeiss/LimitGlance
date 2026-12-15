<div align="center">

<img src="docs/images/icon.png" width="112" alt="LimitGlance-Symbol">

# LimitGlance

**Deine Claude-Limits auf einen Blick: in der Mac-Menüleiste und unten rechts in der Windows-Taskleiste.**

5-Stunden-Fenster · Wochenlimit · Modell-Limits · Reset-Countdown · Zusatznutzung

[Download](https://github.com/JanikWeiss/LimitGlance/releases/latest) · [Mac](docs/MAC.md) · [Windows](docs/WINDOWS.md) · [English](#english)

<br>

<img src="docs/screenshots/mac-scene-normal-dark.png" width="49%" alt="LimitGlance auf dem Mac: Menüleiste mit beiden Prozentzahlen und geöffnete Übersicht"> <img src="docs/screenshots/windows-scene-normal-dark.png" width="49%" alt="LimitGlance unter Windows: zwei Zahlen in der Taskleiste und geöffnetes Popup">

</div>

> [!IMPORTANT]
> **Inoffiziell.** LimitGlance ist ein privates Open-Source-Projekt und **nicht mit Anthropic verbunden**, nicht von Anthropic geprüft oder unterstützt. „Claude“ ist eine Marke von Anthropic. Die App liest dieselben Daten, die claude.ai unter *Einstellungen → Nutzung* anzeigt. Diese Schnittstelle ist nicht dokumentiert und kann sich jederzeit ändern.
>
> **Nutzung auf eigenes Risiko.** Die [Verbraucher-AGB von Anthropic](https://www.anthropic.com/legal/consumer-terms) untersagen den Zugriff auf claude.ai „durch automatisierte Mittel, z. B. Bots oder Skripte“, sofern Anthropic das nicht ausdrücklich erlaubt. LimitGlance fragt automatisch in Abständen ab. Theoretisch kann Anthropic das als Verstoß werten.

## Was die App zeigt

- **5-Stunden-Fenster** und **Wochenlimit** in Prozent, mit Balken
- **Reset-Countdown**, live, z. B. „Reset in 2 Std. 14 Min. · heute 19:14“
- **Zeitmarke** auf jedem Balken: Wie viel vom Zeitfenster ist schon vorbei?
- **Prognose:** „Reicht bei diesem Tempo bis zum Reset“ oder, wenn es knapp wird, „Bei diesem Tempo leer in 40 Min.“ (lokal berechnet, keine zusätzliche Abfrage)
- **Gutgeschriebene Resets** („Reset for free“) mit Link zum Einlösen auf claude.ai
- **Modell-Wochenlimits** (z. B. Opus, Sonnet), wenn dein Plan welche hat
- **Zusatznutzung / Ausgabenlimit** (z. B. „12,40 € von 50,00 €“)
- **Benachrichtigungen** bei 90 % im 5-Stunden-Fenster, bei 75 % und 90 % der Woche und wenn ein volles Limit wieder frei ist
- Deutsch und Englisch, helles und dunkles Design

## Welche Pläne?

| Plan | Was angezeigt wird |
|---|---|
| Pro, Max | 5 Stunden, Woche, ggf. Modell-Limits, Zusatznutzung |
| Team | wie oben – sofern der Admin das **Nutzungs-Dashboard für Mitglieder** freigegeben hat. Sonst zeigt die App einen Hinweis. |
| Enterprise (älter, pro Platz) | wie Team |
| Enterprise (nutzungsbasiert) | Keine 5-Stunden-/Wochenlimits vorhanden. Die App sagt das und zeigt die Ausgaben, falls claude.ai sie liefert. |
| Free | claude.ai liefert keine Limits |

## Installation

| Gerät | So geht's |
|---|---|
| **Mac** (macOS 13+) | `LimitGlance-mac.dmg` aus den [Releases](https://github.com/JanikWeiss/LimitGlance/releases/latest) laden → [Anleitung](docs/MAC.md) |
| **Windows** (10/11) | `LimitGlance-windows-x64.exe` aus den [Releases](https://github.com/JanikWeiss/LimitGlance/releases/latest) laden, starten → [Anleitung](docs/WINDOWS.md) |

**Updates:** Die App sucht nicht selbst nach neuen Versionen (sie spricht nur mit claude.ai). Wer benachrichtigt werden möchte: oben auf dieser Seite **Watch → Custom → Releases** anklicken.

<details>
<summary>iPhone und Widget (für Bastler, ohne Support)</summary>

Im Code steckt auch eine iPhone-App mit Widget für Home- und Sperrbildschirm. Es gibt sie nicht im App Store und keine fertige Datei. Wer einen Mac mit Xcode hat, kann sie selbst bauen und aufspielen, am einfachsten mit [Claude Code](https://claude.com/claude-code): [Anleitung mit Start-Prompt](docs/IPHONE.md). Mit kostenloser Apple-ID läuft die App jeweils 7 Tage.

</details>

## Datenschutz

- Anmeldung direkt bei claude.ai in einem eingebetteten Browserfenster. **Dein Passwort sieht die App nie**, sie übernimmt nur das Sitzungs-Cookie.
- Alles bleibt auf deinem Gerät (Mac: im Schlüsselbund, Windows: mit DPAPI verschlüsselt). Die App spricht **nur mit claude.ai** – keine eigenen Server, keine Statistiken, kein Tracking.
- Abfragen sparsam: höchstens alle 5 Minuten, bei Fehlern seltener. Details: [docs/API.md](docs/API.md)

## Aufbau

```
apple/      Swift: LimitGlanceKit (gemeinsame Logik + Oberfläche), Mac-App, iPhone-App und Widget (zum Selbstbauen)
windows/    C#/.NET 10: Core-Bibliothek mit Tests, WPF-Tray-App mit WebView2
fixtures/   gemeinsame Testdaten für beide Sprachen
docs/       Anleitungen und Beschreibung der Datenquelle
```

Mitmachen: siehe [CONTRIBUTING.md](CONTRIBUTING.md). Für Claude Code gibt es eine [CLAUDE.md](CLAUDE.md).

## Danke

Die Datenquelle und viele Details stammen aus den Erfahrungen von [Usage4Claude](https://github.com/f-is-h/Usage4Claude) und [Usage Monitor for Claude](https://github.com/jens-duttke/usage-monitor-for-claude).

## Lizenz

[MIT](LICENSE)

---

## English

**LimitGlance shows your Claude usage limits at a glance** – in the macOS menu bar and the Windows notification area: 5-hour window, weekly limit, per-model limits, live reset countdown, extra usage, notifications.

**Unofficial.** Not affiliated with, endorsed or reviewed by Anthropic. It reads the same data claude.ai shows under *Settings → Usage*; that interface is undocumented and may change at any time. **Use at your own risk:** Anthropic's [consumer terms](https://www.anthropic.com/legal/consumer-terms) prohibit accessing claude.ai through automated means unless explicitly permitted, and LimitGlance polls automatically.

- **Mac / Windows:** download from [Releases](https://github.com/JanikWeiss/LimitGlance/releases/latest). The apps are not paid-signed, so macOS/Windows will warn on first launch. In short: on macOS open *System Settings › Privacy & Security* and click *Open Anyway*; on Windows click *More info › Run anyway* ([Mac](docs/MAC.md), [Windows](docs/WINDOWS.md), German).
- **Updates:** the app does not check for updates itself. Click **Watch › Custom › Releases** at the top of this page to get notified.
- **iPhone (DIY, unsupported):** the code also contains an iPhone app with widgets. It is not on the App Store and there is no ready-made download; you can build it yourself with a Mac and Xcode, see [docs/IPHONE.md](docs/IPHONE.md).
- **Privacy:** sign-in happens on claude.ai inside an embedded browser; the app only keeps the session cookie, stores it locally and talks to nothing but claude.ai.
- **Plans:** Pro, Max, Team (admin must enable the member usage dashboard), Enterprise. Usage-based Enterprise plans have no 5-hour/weekly limits; the app says so.

License: MIT.
