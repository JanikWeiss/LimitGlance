namespace LimitGlance.Core;

/// <summary>
/// Die Anmeldedaten für claude.ai. Werden nur lokal gespeichert (unter Windows mit DPAPI verschlüsselt).
/// </summary>
public sealed class Credentials
{
    /// <summary>Wert des Cookies "sessionKey" (sk-ant-sid…).</summary>
    public string SessionKey { get; set; } = "";

    /// <summary>Weitere Cookies von claude.ai, vor allem die von Cloudflare (cf_clearance, __cf_bm).</summary>
    public Dictionary<string, string> Cookies { get; set; } = new();

    /// <summary>User-Agent des Browsers, in dem man sich angemeldet hat. Cloudflare bindet cf_clearance daran.</summary>
    public string UserAgent { get; set; } = ClaudeWebClient.DefaultUserAgent;

    public string? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }

    public bool IsValid => !string.IsNullOrWhiteSpace(SessionKey);

    public string CookieHeader()
    {
        var parts = new List<string> { $"sessionKey={SessionKey}" };
        parts.AddRange(Cookies.Where(c => c.Key != "sessionKey" && !string.IsNullOrEmpty(c.Value))
                              .Select(c => $"{c.Key}={c.Value}"));
        return string.Join("; ", parts);
    }

    /// <summary>Übernimmt Cookies aus einer Liste (Name, Wert), z. B. aus dem WebView.</summary>
    public static Credentials FromCookies(IEnumerable<KeyValuePair<string, string>> cookies, string userAgent)
    {
        var creds = new Credentials { UserAgent = userAgent };
        foreach (var (name, value) in cookies)
        {
            if (name == "sessionKey") creds.SessionKey = value;
            else if (IsUsefulCookie(name)) creds.Cookies[name] = value;
        }
        return creds;
    }

    /// <summary>Nur Cookies, die für die API relevant sind. Tracking-Cookies werden nicht gespeichert.</summary>
    public static bool IsUsefulCookie(string name) =>
        name is "cf_clearance" or "__cf_bm" or "_cfuvid" or "lastActiveOrg" or "anthropic-device-id" or "routingHint"
        || name.StartsWith("__Secure-", StringComparison.Ordinal);
}
