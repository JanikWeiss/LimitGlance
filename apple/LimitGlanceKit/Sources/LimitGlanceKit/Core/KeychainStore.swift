import Foundation
import Security

/// Speichert die Anmeldedaten (sessionKey + Cookies) in der Keychain statt in einer Datei.
///
/// - iPhone: Zugriffsgruppe = App Group (z. B. "group.de.name.lg.limitglance"). iOS erlaubt App-Group-Namen
///   als Keychain-Zugriffsgruppe, dadurch können App und Widget denselben Eintrag lesen, ohne dass ein
///   zusätzliches Entitlement nötig ist. Lesbar nach dem ersten Entsperren, nur auf diesem Gerät
///   (wird nicht in Backups oder auf andere Geräte übertragen).
/// - Mac: Anmelde-Schlüsselbund des Benutzers. Nach einem Update fragt macOS evtl. einmal,
///   ob LimitGlance weiter zugreifen darf ("Immer erlauben").
public enum KeychainStore {
    static let service = "LimitGlance"
    static let account = "claude.ai"

    public enum KeychainError: Error, Equatable {
        case status(OSStatus)
    }

    private static func baseQuery() -> [String: Any] {
        var q: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
        ]
        #if os(iOS)
        if let group = SharedStore.appGroupID {
            q[kSecAttrAccessGroup as String] = group
        }
        #endif
        return q
    }

    public static func read() -> Data? {
        var q = baseQuery()
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var result: CFTypeRef?
        let status = SecItemCopyMatching(q as CFDictionary, &result)
        guard status == errSecSuccess else { return nil }
        return result as? Data
    }

    @discardableResult
    public static func write(_ data: Data) -> Bool {
        let q = baseQuery()
        var attrs: [String: Any] = [kSecValueData as String: data]
        #if os(iOS)
        attrs[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        #endif
        let update = SecItemUpdate(q as CFDictionary, attrs as CFDictionary)
        if update == errSecSuccess { return true }
        if update == errSecItemNotFound {
            var add = q
            add.merge(attrs) { _, new in new }
            add[kSecAttrLabel as String] = "LimitGlance (claude.ai)"
            return SecItemAdd(add as CFDictionary, nil) == errSecSuccess
        }
        return false
    }

    public static func delete() {
        SecItemDelete(baseQuery() as CFDictionary)
    }
}
