# LimitGlance unter Windows

Voraussetzung: Windows 10 (ab 21H2) oder Windows 11. Keine Installation und keine Adminrechte nötig.

## 1. Herunterladen

1. Öffne die [neueste Version](https://github.com/JanikWeiss/LimitGlance/releases/latest).
2. Lade **`LimitGlance-windows-x64.exe`** herunter (für fast alle PCs). Nur bei Windows-Laptops mit Snapdragon-Prozessor: `LimitGlance-windows-arm64.exe`.
3. Lege die Datei an einen festen Ort, z. B. in einen neuen Ordner `C:\Users\<dein Name>\Programme\LimitGlance\`. (Nicht im Download-Ordner lassen, falls du den öfter aufräumst – der Autostart zeigt auf genau diese Datei.)

## 2. Beim ersten Start: SmartScreen

Die App ist nicht kostenpflichtig signiert. Windows zeigt deshalb beim ersten Start einen blauen Hinweis *„Der Computer wurde durch Windows geschützt“*:

1. Klicke auf **Weitere Informationen**.
2. Klicke auf **Trotzdem ausführen**.

Das ist nur einmal nötig. Manche Virenscanner melden neue, unbekannte Programme ebenfalls. Du kannst die Prüfsumme mit `SHA256SUMS.txt` aus dem Release vergleichen (PowerShell: `Get-FileHash .\LimitGlance-windows-x64.exe`).

## 3. Anmelden

Es öffnet sich ein Fenster mit der Anmeldeseite von claude.ai.

- Melde dich an wie im Browser (E-Mail-Code, Google oder Firmen-Login/SSO).
- Sobald es geklappt hat, schließt sich das Fenster von selbst.
- Falls die Google-Anmeldung hier nicht klappt: **Mit E-Mail fortfahren** und den Code aus der Mail eingeben.

## 4. Benutzen

- Unten rechts in der Taskleiste erscheinen zwei LimitGlance-Symbole mit den Prozentzahlen: das mit dem **türkisen** Strich ist das 5-Stunden-Fenster, das mit dem **lila** Strich die Woche. Wird es knapp, färbt sich der Strich orange bzw. rot.
- **Immer sichtbar:** LimitGlance stellt seine beiden Symbole beim ersten Start auf „immer in der Taskleiste anzeigen“ (links 5 Stunden, rechts Woche). Stehen sie trotzdem nur hinter dem kleinen Pfeil **^**, zieh sie mit der Maus aus dem Pfeil-Menü in die Taskleiste oder schalte sie unter **Einstellungen → Personalisierung → Taskleiste → Andere Symbole der Taskleiste** ein. Wichtig: Windows merkt sich das je Speicherort der EXE. Ersetze bei Updates also die alte Datei, statt die neue woanders abzulegen.
  (Windows 11: Einstellungen → Personalisierung → Taskleiste → *Andere Taskleistensymbole* → LimitGlance **Ein**.)
- **Linksklick** öffnet die Übersicht, **Rechtsklick** das Menü (Aktualisieren, Einstellungen, Beenden).
- Über das **Zahnrad** in der Übersicht: Autostart, Aktualisierungsintervall, Symbol-Darstellung (zwei Prozentzahlen, zwei Balken in einem Symbol oder nur die 5-Stunden-Zahl), eigene Farben (Vorschläge oder frei über Farbrad und Hex-Code), Benachrichtigungen, Organisation, Abmelden.
- Wenn du mit der Maus über dem Symbol bleibst, siehst du die Werte auch als Text.

## Updates

Neue Version herunterladen und die alte `.exe` damit ersetzen (vorher über Rechtsklick → **Beenden** schließen). Anmeldung und Einstellungen bleiben erhalten.

## Deinstallieren

1. In den Einstellungen **Beim Anmelden starten** ausschalten.
2. Rechtsklick auf das Symbol → **Beenden**.
3. Die `.exe` löschen.
4. Optional die Daten löschen: `Win + R` drücken, `%LOCALAPPDATA%\LimitGlance` eingeben, Ordner löschen.
