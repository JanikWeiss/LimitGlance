import Foundation

/// Einstellungen der Apps (Mac und iPhone).
public struct AppSettings: Codable, Hashable, Sendable {
    public enum MenuBarStyle: String, Codable, CaseIterable, Sendable {
        case twoNumbers, barsAndPercent, bars, percent
    }

    public var intervalMinutes: Int = 5
    public var menuBarStyle: MenuBarStyle = .twoNumbers
    public var notifySession = true
    public var notifyWeekly = true
    public var notifyReset = true
    public var sentNotificationKeys: [String] = []
    /// Eigene Farben. nil = Standardfarben (ältere Einstellungsdateien haben das Feld nicht).
    public var colors: ColorSettings?

    public init() {}
}

/// Speicherort für Anmeldedaten, letzten Stand und Einstellungen.
/// Auf dem iPhone liegt alles im gemeinsamen App-Group-Ordner, damit das Widget es lesen kann.
public enum SharedStore {
    /// Name der App Group aus der Info.plist (Schlüssel "LimitGlanceAppGroup"). Leer auf dem Mac.
    public static var appGroupID: String? {
        let id = Bundle.main.object(forInfoDictionaryKey: "LimitGlanceAppGroup") as? String
        return (id?.isEmpty == false && id?.contains("$(") == false) ? id : nil
    }

    public static var directory: URL {
        let fm = FileManager.default
        if let group = appGroupID, let url = fm.containerURL(forSecurityApplicationGroupIdentifier: group) {
            return url
        }
        let base = fm.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("LimitGlance", isDirectory: true)
        try? fm.createDirectory(at: base, withIntermediateDirectories: true)
        return base
    }

    private static var credentialsURL: URL { directory.appendingPathComponent("credentials.json") }
    private static var snapshotURL: URL { directory.appendingPathComponent("last-usage.json") }
    private static var settingsURL: URL { directory.appendingPathComponent("settings.json") }

    private static let encoder: JSONEncoder = {
        let e = JSONEncoder()
        e.dateEncodingStrategy = .iso8601
        e.outputFormatting = [.prettyPrinted, .sortedKeys]
        return e
    }()

    private static let decoder: JSONDecoder = {
        let d = JSONDecoder()
        d.dateDecodingStrategy = .iso8601
        return d
    }()

    // MARK: Anmeldedaten

    public static func loadCredentials() -> Credentials? {
        if let data = KeychainStore.read(), let creds = try? decoder.decode(Credentials.self, from: data) {
            return creds
        }
        return migrateLegacyFile()
    }

    /// Version 0.1.0 hat die Anmeldedaten in einer Datei gespeichert. Einmalig in die Keychain übernehmen
    /// und die Datei löschen.
    private static func migrateLegacyFile() -> Credentials? {
        guard let data = try? Data(contentsOf: credentialsURL),
              let creds = try? decoder.decode(Credentials.self, from: data) else { return nil }
        if KeychainStore.write(data) {
            try? FileManager.default.removeItem(at: credentialsURL)
        }
        return creds
    }

    /// Ist (noch) mit dieser Sitzung angemeldet? Verhindert, dass ein laufender Abruf im Widget
    /// oder Hintergrund die Anmeldedaten nach dem Abmelden wieder auf die Platte schreibt.
    public static func stillSignedIn(as sessionKey: String) -> Bool {
        loadCredentials()?.sessionKey == sessionKey
    }

    public static func saveCredentials(_ creds: Credentials?) {
        guard let creds else {
            KeychainStore.delete()
            try? FileManager.default.removeItem(at: credentialsURL)
            try? FileManager.default.removeItem(at: snapshotURL)
            return
        }
        guard let data = try? encoder.encode(creds) else { return }
        if KeychainStore.write(data) {
            try? FileManager.default.removeItem(at: credentialsURL)
        } else {
            // Notfall (z. B. Signatur ohne Zugriff auf die Keychain): wie bisher als geschützte Datei.
            write(data, to: credentialsURL, secret: true)
        }
    }

    // MARK: Letzter Stand

    public static func loadSnapshot() -> UsageSnapshot? {
        guard let data = try? Data(contentsOf: snapshotURL) else { return nil }
        return try? decoder.decode(UsageSnapshot.self, from: data)
    }

    public static func saveSnapshot(_ snapshot: UsageSnapshot) {
        guard let data = try? encoder.encode(snapshot) else { return }
        write(data, to: snapshotURL, secret: false)
    }

    // MARK: Einstellungen

    public static func loadSettings() -> AppSettings {
        guard let data = try? Data(contentsOf: settingsURL),
              let s = try? decoder.decode(AppSettings.self, from: data) else { return AppSettings() }
        return s
    }

    public static func saveSettings(_ settings: AppSettings) {
        guard let data = try? encoder.encode(settings) else { return }
        write(data, to: settingsURL, secret: false)
    }

    private static func write(_ data: Data, to url: URL, secret: Bool) {
        #if os(iOS)
        // Nach dem ersten Entsperren lesbar, damit das Widget auch bei gesperrtem Bildschirm aktualisieren kann.
        try? data.write(to: url, options: [.atomic, .completeFileProtectionUntilFirstUserAuthentication])
        #else
        try? data.write(to: url, options: .atomic)
        if secret {
            // Nur für den eigenen Benutzer lesbar
            try? FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: url.path)
        }
        #endif
    }
}
