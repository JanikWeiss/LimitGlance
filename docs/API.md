# Woher die Zahlen kommen

Es gibt **keine offizielle Schnittstelle** für die Nutzungslimits von claude.ai. LimitGlance liest dieselben Daten, die claude.ai selbst unter **Einstellungen → Nutzung** anzeigt. Das ist inoffiziell und kann sich jederzeit ändern.

## Anmeldung

Die Apps öffnen `https://claude.ai/login` in einem eingebetteten Browser (WebView2 unter Windows, WKWebView auf Mac/iPhone). Nach der Anmeldung setzt claude.ai das Cookie `sessionKey`. Die App übernimmt nur dieses Cookie und ein paar technisch nötige Cookies (Cloudflare: `cf_clearance`, `__cf_bm`, …). **Passwörter sieht die App nie.**

Gespeichert wird ausschließlich lokal:

| Plattform | Ort | Schutz |
|---|---|---|
| Windows | `%LOCALAPPDATA%\LimitGlance\credentials.bin` | mit DPAPI verschlüsselt (nur dein Windows-Konto kann es lesen) |
| Mac | Schlüsselbund „Anmeldung“, Eintrag `LimitGlance` / `claude.ai` | vom macOS-Schlüsselbund verschlüsselt |
| iPhone | Schlüsselbund mit gemeinsamer Zugriffsgruppe (App + Widget, = App-Group-ID) | verschlüsselt, „nach dem ersten Entsperren“, nur dieses Gerät (kein iCloud-Sync, nicht in Backups übertragbar) |

Ältere Versionen (bis 0.1.0) speicherten auf Mac und iPhone eine Datei `credentials.json`. Sie wird beim ersten Start automatisch in den Schlüsselbund übernommen und gelöscht. Einstellungen und der letzte Stand (ohne Anmeldedaten) liegen weiter als Datei vor, damit das Widget sie lesen kann.

Die Apps senden Daten ausschließlich an `claude.ai`. Keine Analyse, kein Tracking, keine eigenen Server.

## Abfragen

Alle Anfragen gehen mit den Cookies und browserüblichen Kopfzeilen an `https://claude.ai`:

1. `GET /api/organizations` – Liste der Konten/Organisationen (`uuid`, `name`, `capabilities`).
2. `GET /api/organizations/{uuid}/usage?cedar_ember=1` – die eigentlichen Limits plus gutgeschriebene Resets. Lehnt claude.ai den Zusatzparameter ab (400/403/404), fragt die App einmal ohne ihn und merkt sich das für diese Organisation.
3. `GET /api/organizations/{uuid}/overage_spend_limit` – Zusatznutzung, nur wenn die Antwort von (2) kein Feld `extra_usage` enthält.

Gibt es mehrere Organisationen (z. B. privat + Team), nimmt die App die erste mit 5-Stunden-/Wochenlimits. In den Einstellungen kann man umschalten.

## Aufbau der Antwort von `/usage`

```json
{
  "five_hour":   { "utilization": 42.0, "resets_at": "2026-12-12T18:20:00.123456+00:00" },
  "seven_day":   { "utilization": 18,   "resets_at": "2026-12-15T09:00:00Z" },
  "seven_day_opus":   null,
  "seven_day_sonnet": { "utilization": 30, "resets_at": "…" },
  "limits": [
    { "kind": "session",       "percent": 20, "resets_at": "…", "scope": null },
    { "kind": "weekly_all",    "percent": 13, "resets_at": "…", "scope": null },
    { "kind": "weekly_scoped", "percent": 21, "resets_at": "…", "scope": { "model": { "display_name": "Fable" } } }
  ],
  "extra_usage": { "is_enabled": true, "monthly_limit": 5000, "used_credits": 1240.0, "currency": "EUR" },
  "member_dashboard_available": true,
  "cedar_ember": {
    "eligible": true,
    "grants": [
      { "id": "…", "resets_left": 1, "paused": false, "usable_now": true,
        "clears": ["five_hour", "seven_day"], "starts_at": "…", "ends_at": "2026-12-15T22:00:00+00:00" }
    ]
  }
}
```

`cedar_ember` sind die Resets, die man auf claude.ai unter *Einstellungen → Nutzung* mit „Reset for free“ einlösen kann (5-Stunden-, Wochen-, Voll- oder Modell-Reset). Ohne `?cedar_ember=1` ist der Block `null`. Quelle der Feldnamen: [CodexBar docs/claude.md](https://github.com/steipete/CodexBar/blob/main/docs/claude.md) und eigene Testdaten; für Team/Enterprise noch nicht bestätigt.

## Regeln (gleich in Swift und C#)

1. **5-Stunden-Fenster:** `five_hour`, sonst der `limits`-Eintrag mit `kind = "session"` ohne `scope`.
2. **Woche:** `seven_day`, sonst `kind = "weekly_all"` ohne `scope`.
3. **Modelle:** zuerst `seven_day_opus` / `seven_day_sonnet` (ignoriert, wenn `utilization = 0` und `resets_at = null`), dann alle `weekly_scoped`-Einträge mit `scope.model.display_name`, ohne doppelte Namen.
4. **Zusatznutzung:** `extra_usage`, wenn `is_enabled`; sonst `/overage_spend_limit`. Beträge sind in Cent. `monthly_limit = null` heißt: keine Obergrenze.
5. **Status:**
   - `limits`: mindestens ein Zeitfenster vorhanden
   - `noWindowLimits`: keine Zeitfenster, aber Zusatznutzung/Ausgaben → nutzungsbasierter Plan (neue Enterprise-Verträge)
   - `dashboardDisabled`: `member_dashboard_available = false` oder jede Organisation antwortet mit 403 → Admin muss das Nutzungs-Dashboard für Mitglieder freigeben (Team/Enterprise)
   - `noData`: sonst (z. B. Free)
6. **Resets:** nur wenn `cedar_ember.eligible = true`. Gezählt wird `resets_left` (ganze Zahl 1 bis 50) jeder Gutschrift, die nicht `paused` ist, schon begonnen hat (`starts_at`) und noch nicht abgelaufen ist (`ends_at`); ein unlesbares Datum zählt nicht. Art nach `clears`: `five_hour` + `seven_day` = voll, nur `seven_day` = Woche, ein anderes `seven_day_…` = Modell (Name, wenn es genau ein `weekly_scoped`-Modell gibt), nur `five_hour` = 5 Stunden. Gleiche Arten werden addiert, frühester Ablauf zählt, Sortierung nach Ablauf. Mehr als 50 insgesamt oder mehr als 200 Gutschriften: nichts anzeigen. Die Apps lösen nie selbst ein, sie öffnen nur die Nutzungsseite. Resets erscheinen in der Übersicht, nicht im Widget.
7. **Zeiten:** Sekundenbruchteile werden abgeschnitten. Nach `resets_at` zeigt die App 0 %, bis frische Daten kommen.
8. **Prognose** (nur Anzeige, lokal gerechnet): Fensterbeginn = `resets_at` minus 5 Stunden bzw. 7 Tage. Verbrauch pro Sekunde = Prozent ÷ vergangene Zeit. Erreicht dieser Durchschnitt 100 % vor `resets_at`, zeigt die App „Bei diesem Tempo leer in …“ (Warnfarbe), sonst „Reicht bei diesem Tempo bis zum Reset“. Keine Prognose, solange weniger als 5 % des Fensters vorbei sind (mindestens 15 Minuten), ohne Reset-Zeit oder bei 100 %.

Die Testdaten in [`fixtures/`](../fixtures) mit den erwarteten Ergebnissen in `expected.json` werden von beiden Test-Suites geprüft.

## Fehler und Rücksicht auf claude.ai

| Antwort | Bedeutung | Reaktion |
|---|---|---|
| 401, 403 auf `/organizations` | Sitzung abgelaufen | „Bitte neu anmelden“, nur noch stündlich versuchen |
| 403 mit HTML / 200 mit HTML | Cloudflare-Prüfung | Nichts umgehen: Fehler anzeigen, später mit wachsendem Abstand erneut; bleibt es, neu anmelden |
| 429 | zu viele Anfragen | `Retry-After` beachten, sonst exponentiell warten (max. 30 Min.) |
| sonstige | Server/Netz | exponentiell warten |
| kein Netz (Gerät offline) | WLAN aus, Flugmodus, gerade aufgewacht | gar nicht erst fragen, „Offline“ anzeigen, nicht länger warten; sobald das Netz zurück ist, nach 3 Sekunden aktualisieren (zählt nicht als Abfrage) |

Standard-Intervall: alle 5 Minuten (einstellbar 5, 10, 15 oder 30, nie öfter als alle 5 Minuten, auch nicht im Widget). Nach Fehlern wächst der Abstand bis 30 Minuten, bei Drosselung (429) gilt `Retry-After` bis 2 Stunden. Zusätzlich 20 Sekunden nach jedem Reset und 5 Sekunden nach dem Aufwachen aus dem Ruhezustand (dann ist das WLAN meist wieder verbunden). Countdown und Zeitmarke werden lokal berechnet, dafür ist keine Anfrage nötig.

## Windows: Abruf über den eingebauten Browser

Unter Windows lässt claude.ai Anfragen eines normalen .NET-HTTP-Clients meist nicht durch (Cloudflare erkennt, dass es kein Browser ist). Die Windows-App schickt die Anfragen deshalb über ein unsichtbares Edge-Fenster (WebView2) mit demselben Browserprofil wie das Anmeldefenster: Sie öffnet einmal `https://claude.ai/robots.txt` und ruft von dort per `fetch()` die Adressen oben ab, mit den Cookies des Browsers. Das ist derselbe Weg, auf dem `claude.ai/settings/usage` seine Daten lädt. Es werden keine Prüfungen gelöst, keine Kopfzeilen gefälscht und keine Seiten automatisch bedient. Mac und iPhone fragen weiterhin direkt (URLSession).

## Andere Wege, die wir bewusst nicht nutzen

- **`api.anthropic.com/api/oauth/usage` mit dem Claude-Code-Token:** funktioniert bei Team-Konten oft nicht (403), wird stark gedrosselt, und die Verbraucher-AGB untersagen seit Februar 2026, Pro/Max-OAuth-Tokens in fremden Tools zu verwenden.
- **Claude-Code-Statuszeile (`rate_limits`):** offiziell, aber nur für Pro/Max und nur während Claude Code läuft.

Vorbilder und Quellen: [Usage4Claude](https://github.com/f-is-h/Usage4Claude) (MIT), [Usage Monitor for Claude](https://github.com/jens-duttke/usage-monitor-for-claude).
