import Foundation

/// Alle Texte auf Deutsch und Englisch. Gleiche Schlüssel wie windows/src/LimitGlance.Core/Strings.cs
/// (ein Test prüft, dass beide Tabellen dieselben Schlüssel haben).
public enum L10n {
    /// Für Tests: Sprache erzwingen. nil = Systemsprache.
    public static var germanOverride: Bool?

    public static var isGerman: Bool {
        if let o = germanOverride { return o }
        return Locale.preferredLanguages.first?.hasPrefix("de") ?? false
    }

    public static var locale: Locale { isGerman ? Locale(identifier: "de_DE") : Locale.current }

    public static func t(_ key: String) -> String {
        guard let pair = table[key] else { return key }
        return isGerman ? pair.0 : pair.1
    }

    public static func t(_ key: String, _ args: CustomStringConvertible...) -> String {
        var text = t(key)
        for (i, arg) in args.enumerated() {
            text = text.replacingOccurrences(of: "{\(i)}", with: arg.description)
        }
        return text
    }

    static let table: [String: (String, String)] = [
        "app.name": ("LimitGlance", "LimitGlance"),
        "app.tagline": ("Deine Claude-Limits auf einen Blick", "Your Claude limits at a glance"),
        "app.disclaimer": ("Inoffiziell. Nicht mit Anthropic verbunden.", "Unofficial. Not affiliated with Anthropic."),

        "limit.session": ("5-Stunden-Fenster", "5-hour window"),
        "limit.session.short": ("5 Std.", "5h"),
        "limit.weekly": ("Wochenlimit", "Weekly limit"),
        "limit.weekly.short": ("Woche", "Week"),
        "limit.model": ("{0} · Woche", "{0} · weekly"),
        "limit.models.header": ("Modelle", "Models"),

        "reset.in": ("Reset in {0}", "Resets in {0}"),
        "reset.at": ("{0}", "{0}"),
        "reset.now": ("Wird zurückgesetzt …", "Resetting …"),
        "reset.notStarted": ("Startet mit der nächsten Nachricht", "Starts with your next message"),
        "reset.tomorrow": ("morgen {0}", "tomorrow {0}"),
        "reset.today": ("heute {0}", "today {0}"),

        "updated.ago": ("Aktualisiert vor {0}", "Updated {0} ago"),
        "updated.justNow": ("Gerade aktualisiert", "Updated just now"),
        "updated.never": ("Noch keine Daten", "No data yet"),
        "updated.refreshing": ("Wird aktualisiert …", "Refreshing …"),

        "pace.runsOut": ("Bei diesem Tempo leer in {0}", "At this pace, runs out in {0}"),
        "pace.lasts": ("Reicht bei diesem Tempo bis zum Reset", "At this pace, lasts until reset"),

        "resets.title": ("Verfügbare Resets", "Available resets"),
        "resets.redeem": ("Einlösen", "Redeem"),
        "resets.redeem.help": ("Resets löst du auf claude.ai unter Einstellungen → Nutzung ein", "Redeem resets on claude.ai under Settings → Usage"),
        "resets.kind.session": ("5-Stunden-Reset", "5-hour reset"),
        "resets.kind.weekly": ("Wochen-Reset", "Weekly reset"),
        "resets.kind.full": ("Voller Reset", "Full reset"),
        "resets.kind.model": ("{0}-Reset", "{0} reset"),
        "resets.kind.modelGeneric": ("Modell-Reset", "Model reset"),
        "resets.kind.other": ("Reset", "Reset"),
        "resets.expires": ("läuft ab {0}", "expires {0}"),
        "resets.noExpiry": ("ohne Ablaufdatum", "no expiry"),
        "resets.notNow": ("gerade nicht einlösbar", "not redeemable right now"),

        "extra.title": ("Zusatznutzung", "Extra usage"),
        "extra.ofLimit": ("{0} von {1}", "{0} of {1}"),
        "extra.noLimit": ("{0} · ohne Obergrenze", "{0} · no cap"),

        "status.noWindowLimits.title": ("Keine Zeitlimits", "No time-based limits"),
        "status.noWindowLimits.body": ("Dein Plan wird nach Nutzung abgerechnet. Es gibt kein 5-Stunden- und kein Wochenlimit, nur Ausgaben.",
                                       "Your plan is billed by usage. There is no 5-hour or weekly limit, only spend."),
        "status.dashboardDisabled.title": ("Nutzungsdaten nicht freigegeben", "Usage data not shared"),
        "status.dashboardDisabled.body": ("Bei Team- und Enterprise-Konten muss ein Admin das Nutzungs-Dashboard für Mitglieder einschalten.",
                                          "On Team and Enterprise plans an admin has to enable the usage dashboard for members."),
        "status.noData.title": ("Keine Nutzungsdaten", "No usage data"),
        "status.noData.body": ("claude.ai liefert für dieses Konto keine Limits, zum Beispiel beim kostenlosen Plan.",
                               "claude.ai returns no limits for this account, for example on the free plan."),

        "error.notSignedIn": ("Nicht angemeldet", "Not signed in"),
        "error.unauthorized": ("Anmeldung abgelaufen. Bitte neu anmelden.", "Session expired. Please sign in again."),
        "error.cloudflare": ("claude.ai verlangt gerade eine Browser-Prüfung. LimitGlance versucht es später erneut. Bleibt der Fehler, bitte neu anmelden.", "claude.ai is asking for a browser check. LimitGlance will try again later. If this persists, please sign in again."),
        "error.rateLimited": ("Zu viele Anfragen. Nächster Versuch in {0}.", "Too many requests. Next try in {0}."),
        "error.network": ("Keine Verbindung zu claude.ai", "Can't reach claude.ai"),
        "error.offline": ("Offline. LimitGlance aktualisiert, sobald du wieder online bist.", "Offline. LimitGlance will refresh once you're back online."),
        "error.server": ("claude.ai antwortet mit Fehler {0}", "claude.ai responded with error {0}"),
        "error.decoding": ("Antwort von claude.ai nicht lesbar. Eventuell hat sich die Seite geändert.", "Couldn't read claude.ai's response. The site may have changed."),
        "error.noOrganization": ("Kein Konto mit Nutzungsdaten gefunden", "No account with usage data found"),
        "error.staleData": ("Zeige letzte bekannte Werte", "Showing last known values"),

        "action.signIn": ("Bei claude.ai anmelden", "Sign in to claude.ai"),
        "action.signOut": ("Abmelden", "Sign out"),
        "action.refresh": ("Aktualisieren", "Refresh"),
        "action.settings": ("Einstellungen …", "Settings …"),
        "action.quit": ("Beenden", "Quit"),
        "action.openUsagePage": ("Nutzung auf claude.ai öffnen", "Open usage on claude.ai"),
        "action.open": ("Öffnen", "Open"),

        "login.title": ("Bei claude.ai anmelden", "Sign in to claude.ai"),
        "login.hint": ("Melde dich wie gewohnt an. Das Fenster schließt sich danach von selbst. Falls die Google-Anmeldung hier nicht klappt: „Mit E-Mail fortfahren“ und den Code aus der Mail eingeben.",
                       "Sign in as usual. This window closes by itself afterwards. If Google sign-in doesn't work here, choose “Continue with email” and enter the code from the mail."),
        "login.validating": ("Anmeldung erkannt, prüfe Zugang …", "Signed in, checking access …"),
        "login.success": ("Angemeldet als {0}", "Signed in as {0}"),
        "login.manual": ("Session-Key manuell eingeben", "Enter session key manually"),
        "login.manual.hint": ("Nur für Fortgeschrittene: Wert des Cookies „sessionKey“ von claude.ai (beginnt mit sk-ant-sid).",
                              "Advanced: value of the claude.ai cookie “sessionKey” (starts with sk-ant-sid)."),

        "error.unexpected.title": ("LimitGlance: Fehler", "LimitGlance: error"),
        "error.unexpected.body": ("Es ist ein unerwarteter Fehler aufgetreten:\n\n{0}\n\nDetails stehen in der Logdatei:\n{1}", "An unexpected error occurred:\n\n{0}\n\nDetails are in the log file:\n{1}"),
        "login.webviewFailed": ("Der Anmeldebrowser (Microsoft Edge WebView2) ist abgestürzt. Fenster schließen und LimitGlance neu starten. Hilft das nicht, unten den Session-Key manuell eingeben.", "The sign-in browser (Microsoft Edge WebView2) crashed. Close this window and restart LimitGlance. If that doesn't help, enter the session key manually below."),

        "settings.title": ("Einstellungen", "Settings"),
        "settings.general": ("Allgemein", "General"),
        "settings.autostart": ("Beim Anmelden starten", "Launch at login"),
        "settings.interval": ("Aktualisieren alle", "Refresh every"),
        "settings.interval.minutes": ("{0} Min.", "{0} min"),
        "settings.trayStyle": ("Symbol zeigt", "Icon shows"),
        "settings.trayStyle.bars": ("Zwei Balken", "Two bars"),
        "settings.trayStyle.twoNumbers": ("Zwei Prozentzahlen (5 Std. und Woche)", "Two percentages (5h and week)"),
        "settings.trayStyle.twoNumbers.hint": ("Zwei Symbole: links 5 Stunden (türkis), rechts Woche (lila). LimitGlance stellt sie auf „immer in der Taskleiste anzeigen“. Stehen sie trotzdem nur hinter dem Pfeil ^, zieh sie mit der Maus in die Taskleiste.", "Two icons: left 5 hours (teal), right week (purple). LimitGlance sets them to always show on the taskbar. If they still only appear behind the ^ arrow, drag them onto the taskbar."),
        "settings.trayStyle.number": ("Prozentzahl (5 Std.)", "Percentage (5h)"),
        "settings.colors": ("Farben", "Colors"),
        "colors.session": ("5-Stunden-Fenster", "5-hour window"),
        "colors.weekly": ("Woche", "Week"),
        "colors.warning": ("Warnung (ab 75 %)", "Warning (from 75 %)"),
        "colors.critical": ("Kritisch (ab 90 %)", "Critical (from 90 %)"),
        "colors.reset": ("Standardfarben wiederherstellen", "Restore default colors"),
        "colors.footer": ("Gilt für Übersicht, Symbol und Widget.", "Used in the overview, the icon and the widget."),
        "colors.footer.windows": ("Gilt für die Übersicht und die Symbole in der Taskleiste.", "Used in the overview and the taskbar icons."),
        "colors.custom": ("Eigene Farbe …", "Custom color …"),
        "colors.picker.title": ("Farbe wählen: {0}", "Choose color: {0}"),
        "colors.picker.wheel": ("Farbrad", "Color wheel"),
        "colors.picker.brightness": ("Helligkeit", "Brightness"),
        "colors.picker.hex": ("Hex-Code", "Hex code"),
        "colors.picker.hexHint": ("z. B. #2BB0A6", "e.g. #2BB0A6"),
        "colors.picker.hexInvalid": ("Bitte 6 Zeichen aus 0 bis 9 und A bis F", "Please use 6 characters from 0 to 9 and A to F"),
        "colors.picker.before": ("Vorher", "Before"),
        "colors.picker.after": ("Neu", "New"),
        "colors.picker.apply": ("Übernehmen", "Apply"),
        "colors.picker.cancel": ("Abbrechen", "Cancel"),
        "settings.notifications": ("Benachrichtigungen", "Notifications"),
        "settings.notify.session": ("Bei 90 % im 5-Stunden-Fenster", "At 90 % of the 5-hour window"),
        "settings.notify.weekly": ("Bei 75 % und 90 % des Wochenlimits", "At 75 % and 90 % of the weekly limit"),
        "settings.notify.reset": ("Wenn ein volles Limit wieder frei ist", "When a maxed-out limit resets"),
        "settings.account": ("Konto", "Account"),
        "settings.organization": ("Organisation", "Organization"),
        "settings.about": ("Über", "About"),

        "notify.threshold.title": ("{0}: {1} % verbraucht", "{0}: {1} % used"),
        "notify.threshold.body": ("Reset in {0}.", "Resets in {0}."),
        "notify.reset.title": ("{0} ist wieder frei", "{0} has reset"),
        "notify.reset.body": ("Du kannst wieder loslegen.", "You're good to go again."),

        "unit.lessThanMinute": ("< 1 Min.", "< 1 min"),
        "unit.minutes": ("{0} Min.", "{0} min"),
        "unit.hours": ("{0} Std.", "{0} h"),
        "unit.days": ("{0} T.", "{0} d"),

        // Nur Apple
        "widget.signInFirst": ("In der App anmelden", "Sign in in the app"),
        "widget.description": ("Zeigt 5-Stunden-Fenster und Wochenlimit.", "Shows your 5-hour window and weekly limit."),
        "menubar.style.twoNumbers": ("Zwei Prozentzahlen (5 Std. und Woche)", "Two percentages (5h and week)"),
        "menubar.style.barsAndPercent": ("Balken und Prozent", "Bars and percentage"),
        "menubar.style.bars": ("Nur Balken", "Bars only"),
        "menubar.style.percent": ("Nur Prozent", "Percentage only"),
        "settings.widgetHint": ("Widget hinzufügen: Home-Bildschirm lange drücken, oben links auf „Bearbeiten“ und dann „Widget hinzufügen“, nach LimitGlance suchen.",
                                "Add the widget: long-press the Home Screen, tap “Edit”, then “Add Widget” and search for LimitGlance."),
    ]

    /// Schlüssel, die nur in der Apple-Version vorkommen (für den Vergleichstest).
    public static let appleOnlyKeys: Set<String> = [
        "widget.signInFirst", "widget.description",
        "menubar.style.twoNumbers", "menubar.style.barsAndPercent", "menubar.style.bars", "menubar.style.percent", "settings.widgetHint",
    ]

    public static var allKeys: [String] { Array(table.keys) }
}
