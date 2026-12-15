# LimitGlance auf dem Mac

Voraussetzung: macOS 13 (Ventura) oder neuer. Läuft auf Apple-Chips (M1 …) und Intel-Macs.

## 1. Herunterladen und installieren

1. Öffne die [neueste Version](https://github.com/JanikWeiss/LimitGlance/releases/latest) und lade **`LimitGlance-mac.dmg`** herunter.
2. Doppelklicke die heruntergeladene Datei. Es öffnet sich ein Fenster mit dem LimitGlance-Symbol und dem Ordner „Programme“.
3. Ziehe **LimitGlance** auf **Programme**.
4. Wirf das Laufwerk „LimitGlance“ im Finder links aus (Auswerfen-Pfeil).

## 2. Beim ersten Öffnen: Warnung von macOS

Die App ist nicht bei Apple notarisiert (das kostet 99 $ im Jahr). macOS warnt deshalb beim ersten Start. So öffnest du sie trotzdem:

1. Öffne den Ordner **Programme** und doppelklicke **LimitGlance**.
   Es erscheint: *„LimitGlance“ kann nicht geöffnet werden …* → Klicke **Fertig** (bzw. **OK**).
2. Öffne **Systemeinstellungen** → **Datenschutz & Sicherheit**.
3. Scrolle ganz nach unten zum Abschnitt **Sicherheit**. Dort steht: *„LimitGlance“ wurde blockiert …* → Klicke **Dennoch öffnen**.
4. Bestätige noch einmal mit **Dennoch öffnen** und gib dein Mac-Passwort ein (oder Touch ID).

Das ist nur einmal nötig.

<details>
<summary>Alternative für Fortgeschrittene (Terminal)</summary>

```bash
xattr -dr com.apple.quarantine /Applications/LimitGlance.app
```
Danach lässt sich die App normal öffnen. Es erscheint keine Ausgabe, wenn es geklappt hat.
</details>

## 3. Anmelden

Beim ersten Start öffnet sich automatisch ein Fenster mit der Anmeldeseite von claude.ai.

- Melde dich an wie im Browser (E-Mail-Code, Google oder Firmen-Login/SSO).
- Sobald die Anmeldung geklappt hat, steht oben „Angemeldet als …“ und das Fenster schließt sich.
- Falls die Google-Anmeldung in diesem Fenster nicht klappt: **Mit E-Mail fortfahren** wählen und den Code aus der Mail eingeben.

## 4. Benutzen

- Oben rechts in der **Menüleiste** erscheinen zwei Prozentzahlen, jeweils mit einem dünnen Farbbalken darunter: links das 5-Stunden-Fenster, rechts die Woche. Andere Darstellungen kannst du in den Einstellungen wählen.
- **Klick darauf** öffnet die Übersicht mit Countdown, Zeitmarke, Modell-Limits und Zusatznutzung.
- Das **Zahnrad** öffnet die Einstellungen: Autostart, wie oft aktualisiert wird, Darstellung in der Menüleiste, eigene Farben, Benachrichtigungen, Organisation wechseln, Abmelden.
- Benachrichtigungen: Beim ersten Mal fragt macOS, ob LimitGlance Mitteilungen senden darf → **Erlauben**.

## Updates

Neue Versionen gibt es unter [Releases](https://github.com/JanikWeiss/LimitGlance/releases). Einfach die neue App in den Programme-Ordner ziehen und „Ersetzen“ wählen. Die Anmeldung bleibt erhalten.

Die Anmeldung liegt verschlüsselt im Schlüsselbund. Weil die App nicht von Apple beglaubigt ist, fragt macOS nach einem Update evtl. einmal: *„LimitGlance möchte auf den Schlüsselbund zugreifen“*. Dann dein Mac-Passwort eingeben und **Immer erlauben** klicken.

## Deinstallieren

1. In der Übersicht unten rechts auf das Ein/Aus-Symbol klicken (Beenden).
2. LimitGlance aus „Programme“ in den Papierkorb ziehen.
3. Optional die gespeicherten Daten löschen: Finder → Menü **Gehe zu** → **Gehe zum Ordner …** → `~/Library/Application Support/LimitGlance` → Ordner löschen. Die Anmeldung im Schlüsselbund entfernst du vorher in der App über **Einstellungen → Abmelden** (oder in der App *Schlüsselbundverwaltung*, Eintrag „LimitGlance“).
