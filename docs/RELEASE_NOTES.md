**LimitGlance zeigt dein 5-Stunden-Fenster, dein Wochenlimit und die Reset-Zeiten von claude.ai.** Inoffiziell, nicht mit Anthropic verbunden.

### Neu in 0.2.6

- **Windows: Farben frei wählen.** Neben den fertigen Vorschlägen gibt es in den Einstellungen bei jeder Farbe ein kleines Farbrad. Ein Klick öffnet die freie Farbwahl: Farbe im Rad antippen oder ziehen, darunter die Helligkeit einstellen, oder direkt einen Hex-Code wie #2BB0A6 eingeben. Rechts siehst du vorher und neu im Vergleich, ein Klick auf „Vorher“ holt die alte Farbe zurück. Auf dem Mac ging das schon über den Farbwähler von macOS.

### Neu in 0.2.5

- **Ohne Internet:** Hat dein Gerät gerade kein Netz (WLAN aus, Flugmodus, Zug), zeigt LimitGlance „Offline“ und den letzten Stand, statt immer längere Pausen einzulegen. Sobald das Netz zurück ist, aktualisiert die App nach wenigen Sekunden von selbst. Das gilt für Mac, iPhone, Widget und Windows.
- **Nach dem Aufklappen oder Aufwachen:** Die App wartet ein paar Sekunden, bis das WLAN wieder verbunden ist, und holt dann die Zahlen. Vorher kam dabei oft kurz eine Fehlermeldung und die Zahlen blieben bis zu 5 Minuten alt.
- **Mac:** Der Prüflauf misst jetzt auch auf dem Mac, wie schnell das Fenster unter dem Symbol aufgebaut und das Symbol gezeichnet wird.

### Neu in 0.2.4

- **Prognose auf allen Geräten:** Unter jedem Limit steht jetzt, ob es bei deinem bisherigen Tempo bis zum Reset reicht. Wird es knapp, steht dort in Orange zum Beispiel „Bei diesem Tempo leer in 40 Min.“. Das rechnet die App selbst aus, es gibt dafür keine zusätzliche Abfrage bei claude.ai.
- **Windows 11:** Das Popup hat jetzt den leicht durchscheinenden Hintergrund (Acrylic) wie die Popups von Windows selbst, etwa die Schnelleinstellungen. Sind in Windows die Transparenzeffekte aus oder ist Windows älter, bleibt es wie bisher.
- **Windows:** Die Taste Esc schließt das Popup.
- **Barrierefreiheit:** Die Sprachausgabe liest jede Limit-Karte als einen Satz vor (Windows-Sprachausgabe, VoiceOver), und auf dem Mac nennt VoiceOver beim Menüleisten-Symbol beide Zahlen.

### Neu in 0.2.3

- **Windows:** Die beiden Zahlen stehen jetzt direkt in der Taskleiste statt hinter dem Pfeil ^, links 5 Stunden, rechts Woche.
- **Windows:** Das Popup geht flüssiger auf (es wird nicht mehr das ganze Fenster verschoben, sondern nur der Inhalt sanft eingeblendet), und die App startet schneller (vorkompiliert).
- **Mac:** Neuer Standard in der Menüleiste: beide Prozentzahlen nebeneinander (links 5 Stunden, rechts Woche), jeweils mit einem dünnen Farbbalken darunter. Die alten Stile gibt es weiter in den Einstellungen.

### Neu in 0.2.2

- **Windows:** Nach der Anmeldung kam „claude.ai verlangt gerade eine Browser-Prüfung“ und es wurden keine Zahlen geladen. Die Windows-App fragt claude.ai jetzt über den eingebauten Edge-Browser, in dem du dich angemeldet hast, genau wie die Seite „Einstellungen > Nutzung“ selbst. Nichts wird umgangen oder vorgetäuscht.

### Neu in 0.2.1

- **Windows:** Absturz kurz nach dem Start behoben (das Taskleisten-Symbol hatte ein Bildformat, das Windows-seitig nicht verarbeitet wurde). Betraf alle, die 0.2.0 auf Windows gestartet haben.
- **Windows:** Unerwartete Fehler beenden die App nicht mehr wortlos, sondern zeigen eine Meldung. Details landen in `%LOCALAPPDATA%\LimitGlance\limitglance.log` (ohne Anmeldedaten).

### Neu in 0.2.0

- **Windows:** Rechts unten in der Taskleiste stehen jetzt zwei Zahlen, links das 5-Stunden-Fenster und rechts die Woche in Prozent. Die alten Stile (Balken, eine Zahl) gibt es weiter in den Einstellungen.
- **Eigene Farben** auf Mac, iPhone, Widget und Windows: Farben für 5 Stunden, Woche, Warnung und kritisch frei wählbar, mit Vorlagen und „Zurücksetzen“.
- **Gutgeschriebene Resets** werden in der Übersicht angezeigt (Anzahl, Art und bis wann gültig), mit Link zu claude.ai zum Einlösen. Nicht im Widget.
- **Mac und iPhone:** Die Anmeldung liegt jetzt im Schlüsselbund statt in einer Datei. Wer 0.1.0 benutzt hat, muss sich nicht neu anmelden.
- Demo-Modus zum Ausprobieren ohne Konto.

### Downloads

| Datei | Für |
|---|---|
| `LimitGlance-mac.dmg` / `LimitGlance-mac.zip` | Mac (macOS 13 oder neuer, Apple-Chip und Intel) |
| `LimitGlance-windows-x64.exe` | Windows 10/11 auf normalen PCs |
| `LimitGlance-windows-arm64.exe` | Windows 11 auf ARM (z. B. Snapdragon-Laptops) |

iPhone: selbst bauen, siehe [docs/IPHONE.md](https://github.com/JanikWeiss/LimitGlance/blob/main/docs/IPHONE.md).

Beim ersten Start warnen macOS bzw. Windows, weil die Apps nicht kostenpflichtig signiert sind. Wie man sie trotzdem öffnet: [Mac](https://github.com/JanikWeiss/LimitGlance/blob/main/docs/MAC.md) · [Windows](https://github.com/JanikWeiss/LimitGlance/blob/main/docs/WINDOWS.md).

Prüfsummen stehen in `SHA256SUMS.txt`.
