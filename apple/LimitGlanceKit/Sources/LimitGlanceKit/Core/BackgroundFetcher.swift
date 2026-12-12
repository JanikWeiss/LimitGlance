import Foundation

/// Abruf ohne Oberfläche – für das Widget, die Hintergrundaktualisierung auf dem iPhone
/// und den Aktualisieren-Knopf im Widget. Liest und schreibt den gemeinsamen Speicher.
public enum BackgroundFetcher {
    public struct Result: Sendable {
        public var snapshot: UsageSnapshot?
        public var error: UsageError?
        public var signedIn: Bool
    }

    /// - Parameter maxAge: Ist der gespeicherte Stand jünger, wird nicht neu abgerufen.
    public static func fetch(maxAge: TimeInterval = 60) async -> Result {
        let cached = SharedStore.loadSnapshot()
        guard var creds = SharedStore.loadCredentials(), creds.isValid else {
            return Result(snapshot: nil, error: .notSignedIn, signedIn: false)
        }
        if let cached, Date().timeIntervalSince(cached.fetchedAt) < maxAge {
            return Result(snapshot: cached, error: nil, signedIn: true)
        }
        let client = ClaudeWebClient()
        do {
            var snap = try await client.fetchSnapshot(&creds)
            snap.organizationName = snap.organizationName ?? creds.organizationName
            SharedStore.saveCredentials(creds)
            SharedStore.saveSnapshot(snap)
            return Result(snapshot: snap, error: nil, signedIn: true)
        } catch let e as UsageError {
            SharedStore.saveCredentials(creds)
            return Result(snapshot: cached, error: e, signedIn: !e.requiresSignIn)
        } catch {
            return Result(snapshot: cached, error: .network(error.localizedDescription), signedIn: true)
        }
    }
}
