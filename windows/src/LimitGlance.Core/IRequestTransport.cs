namespace LimitGlance.Core;

/// <summary>Antwort von claude.ai: HTTP-Status, Text und ggf. Retry-After.</summary>
public sealed record TransportResponse(int Status, string Body, TimeSpan? RetryAfter = null);

/// <summary>
/// Weg, auf dem die Anfragen an claude.ai gehen. Standard ist ein normaler HTTP-Client.
/// Unter Windows schickt die App die Anfragen stattdessen über den eingebauten Edge-Browser (WebView2),
/// in dem man sich angemeldet hat: genau so, wie die Seite claude.ai/settings/usage selbst ihre Daten lädt.
/// </summary>
public interface IRequestTransport
{
    /// <summary>GET auf eine Adresse unter https://claude.ai/api/…; Weiterleitungen werden nicht verfolgt.</summary>
    Task<TransportResponse> GetAsync(string url, Credentials creds, CancellationToken ct);
}
