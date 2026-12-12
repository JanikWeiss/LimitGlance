# LimitGlance auf dem iPhone

LimitGlance gibt es **nicht im App Store**. Du baust die App selbst und spielst sie per Kabel auf dein iPhone. Das klingt schwieriger, als es ist: Den technischen Teil kann **Claude Code** für dich übernehmen. Du brauchst nur ein paar Klicks in Xcode und auf dem iPhone.

## Was du brauchst

| | |
|---|---|
| **Mac** | mit macOS 15 oder neuer und ca. 20 GB freiem Speicher |
| **Xcode** | kostenlos im Mac App Store |
| **iPhone** | mit iOS 17 oder neuer, dazu ein USB-Kabel |
| **Apple-ID** | deine normale Apple-ID reicht. Kostenlos läuft die App jeweils **7 Tage**, danach einfach neu aufspielen (2 Minuten). Mit bezahltem Entwicklerkonto (99 $/Jahr) ein Jahr. |
| **Claude Code** | optional, macht es aber sehr bequem ([Installation](https://docs.claude.com/en/docs/claude-code/overview)) |

## Teil A – einmalige Vorbereitung (ca. 30 Minuten, meist Wartezeit)

1. **Xcode installieren:** Mac App Store öffnen → nach „Xcode“ suchen → **Laden**. Das dauert eine Weile.
2. **Xcode einmal starten.** Beim ersten Start fragt Xcode nach Komponenten → **iOS** anhaken → **Download & Install**.
3. **Apple-ID in Xcode eintragen:** Menü **Xcode → Settings…** (bzw. Einstellungen) → Reiter **Accounts** → unten links **+** → **Apple Account** → mit deiner Apple-ID anmelden. Danach erscheint dort ein Team „Dein Name (Personal Team)“. Fenster schließen.
4. **iPhone verbinden:** iPhone per Kabel an den Mac stecken und entsperren. Auf dem iPhone erscheint *„Diesem Computer vertrauen?“* → **Vertrauen** → iPhone-Code eingeben.
5. **Entwicklermodus einschalten** (nur iOS 16 und neuer):
   iPhone → **Einstellungen → Datenschutz & Sicherheit** → ganz unten **Entwicklermodus** → einschalten → iPhone startet neu → nach dem Neustart **Einschalten** bestätigen.
   *Siehst du den Punkt „Entwicklermodus“ nicht? Dann einmal Teil B starten – nach dem ersten Versuch taucht er auf.*

## Teil B – App bauen und aufspielen mit Claude Code (empfohlen)

1. Öffne das Programm **Terminal** (Spotlight: `⌘ + Leertaste`, „Terminal“ tippen, Enter).
2. Kopiere diese Zeilen ins Terminal und drücke Enter. Sie laden LimitGlance in deinen Benutzerordner und starten Claude Code darin:

   ```bash
   cd ~ && git clone https://github.com/JanikWeiss/LimitGlance.git && cd LimitGlance && claude
   ```

   *Falls `git` fehlt, bietet macOS an, die „Command Line Developer Tools“ zu installieren → **Installieren** → danach die Zeile noch einmal ausführen.*
3. Wenn Claude Code bereit ist, füge diesen **Start-Prompt** ein und drücke Enter:

   ```text
   Bitte baue die iPhone-App LimitGlance aus diesem Repository und installiere sie auf meinem
   angeschlossenen iPhone. Folge dabei genau dem Abschnitt „iPhone-App bauen und installieren“
   in CLAUDE.md. Ich habe Xcode installiert, mich in Xcode mit meiner Apple-ID angemeldet und
   mein iPhone per Kabel verbunden. Erkläre mir jeden Schritt kurz auf Deutsch und sag mir
   genau, wenn ich etwas am iPhone oder in Xcode tun muss.
   ```

4. Claude Code richtet die Signatur ein, baut die App und spielt sie auf. Bestätige die Befehle, die es ausführen möchte.
5. Weiter mit **Teil D**.

## Teil C – ohne Claude Code (von Hand)

1. Terminal öffnen und das Projekt laden:
   ```bash
   cd ~ && git clone https://github.com/JanikWeiss/LimitGlance.git && cd LimitGlance
   ```
2. Deine **Team-ID** herausfinden (10 Zeichen, z. B. `ABCDE12345`). Im Terminal:
   ```bash
   defaults read com.apple.dt.Xcode IDEProvisioningTeamByIdentifier | grep teamID
   ```
   Kommt nichts heraus, hast du dich in Xcode noch nicht angemeldet (Teil A, Schritt 3).
3. Lege die Datei `apple/Config/Signing.local.xcconfig` an (z. B. mit TextEdit, „Als reinen Text“ speichern) mit diesem Inhalt – mit **deinen** Werten:
   ```text
   DEVELOPMENT_TEAM = ABCDE12345
   BUNDLE_ID_PREFIX = de.deinname.lg
   ```
   `BUNDLE_ID_PREFIX` muss weltweit eindeutig sein. Nimm z. B. `de.vornamenachname.lg`.
4. Im Terminal (im Ordner `LimitGlance`):
   ```bash
   apple/scripts/install-iphone.sh
   ```
   Beim ersten Mal fragt macOS evtl., ob `codesign` auf den Schlüsselbund zugreifen darf → Mac-Passwort eingeben → **Immer erlauben**.

## Teil D – auf dem iPhone

1. **Entwickler vertrauen** (nur beim ersten Mal, nur mit kostenloser Apple-ID):
   **Einstellungen → Allgemein → VPN und Geräteverwaltung** → unter *Entwickler-App* deine Apple-ID antippen → **„… vertrauen“** → **Vertrauen**.
2. **LimitGlance öffnen** und bei claude.ai anmelden. Falls Google hier nicht klappt: **Mit E-Mail fortfahren** und den Code eingeben.
3. **Widget hinzufügen:** Auf dem Home-Bildschirm lange auf eine freie Stelle drücken → oben links **Bearbeiten** → **Widget hinzufügen** → nach **LimitGlance** suchen → Größe wählen → **Widget hinzufügen**.
   Für den **Sperrbildschirm**: Sperrbildschirm lange drücken → **Anpassen** → **Sperrbildschirm** → Widget-Feld antippen → LimitGlance.

Das Widget aktualisiert sich etwa alle 15 Minuten (iOS entscheidet das selbst), der Countdown läuft live. Mit dem kleinen ↻-Knopf im Widget lädst du sofort neu.

## Nach 7 Tagen (kostenlose Apple-ID)

Die App startet dann nicht mehr. Kein Problem: iPhone anstecken und im Terminal

```bash
cd ~/LimitGlance && git pull && apple/scripts/install-iphone.sh
```

ausführen (oder Claude Code bitten: „Bitte installiere LimitGlance erneut auf meinem iPhone“). Anmeldung und Widget bleiben erhalten.

## Wenn etwas nicht klappt

| Meldung | Lösung |
|---|---|
| *No Account for Team* / *requires a development team* | Teil A, Schritt 3 prüfen und `DEVELOPMENT_TEAM` in `Signing.local.xcconfig` eintragen. |
| *Failed to register bundle identifier* / *not available* | `BUNDLE_ID_PREFIX` ist schon vergeben → anderen, eindeutigeren Wert nehmen. |
| *Maximum App ID limit reached* | Kostenlose Apple-IDs dürfen 10 App-IDs pro Woche anlegen. Eine Woche warten oder beim alten `BUNDLE_ID_PREFIX` bleiben. |
| *Developer Mode disabled* | Teil A, Schritt 5. |
| *Untrusted Developer* beim Öffnen | Teil D, Schritt 1. |
| *device is locked* | iPhone entsperren und angesteckt lassen. |
| Widget zeigt „In der App anmelden“, obwohl angemeldet | App Group fehlt in der Signatur. In Xcode bei **beiden** Zielen (LimitGlance und LimitGlanceWidget) unter *Signing & Capabilities* prüfen, dass dieselbe App Group `group.<dein Präfix>.limitglance` angehakt ist. |
