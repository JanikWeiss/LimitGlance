using System.Net;
using System.Net.Http.Headers;

namespace LimitGlance.Core;

/// <summary>
/// Liest die Nutzungsdaten von claude.ai – dieselben, die claude.ai unter Einstellungen &gt; Nutzung anzeigt.
/// Es gibt dafür keine offizielle Schnittstelle; siehe docs/API.md.
/// </summary>
public sealed class ClaudeWebClient
{
    public const string BaseUrl = "https://claude.ai";
    public const string DefaultUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0";

    private readonly HttpClient _http;
    private readonly IRequestTransport? _transport;
    private readonly HashSet<string> _resetsQueryRejected = new();

    /// <summary>Zusatzparameter, mit dem claude.ai die gutgeschriebenen Resets mitliefert (Block "cedar_ember").</summary>
    public const string ResetsQuery = "cedar_ember=1";

    public ClaudeWebClient(HttpMessageHandler? handler = null, IRequestTransport? transport = null)
    {
        _transport = transport;
        handler ??= new SocketsHttpHandler
        {
            UseCookies = false, // Cookies setzen wir selbst, damit sie zu den gespeicherten Anmeldedaten passen.
            // Keine Weiterleitungen folgen: Der Cookie-Header (mit sessionKey) würde sonst unverändert
            // an das Weiterleitungsziel geschickt, auch wenn das nicht claude.ai ist.
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
    }

    public async Task<IReadOnlyList<Organization>> GetOrganizationsAsync(Credentials creds, CancellationToken ct = default)
    {
        string body;
        try
        {
            body = await GetAsync("/api/organizations", creds, ct).ConfigureAwait(false);
        }
        catch (UsageException e) when (e.Kind == UsageErrorKind.Server && e.StatusCode == 403)
        {
            // Wenn schon die Kontoliste verweigert wird, ist die Sitzung ungültig.
            throw new UsageException(UsageErrorKind.Unauthorized, statusCode: 403);
        }
        try { return UsageParser.ParseOrganizations(body); }
        catch (Exception e) { throw new UsageException(UsageErrorKind.Decoding, inner: e); }
    }

    public async Task<UsageSnapshot> GetUsageAsync(string orgId, Credentials creds, CancellationToken ct = default)
    {
        if (!UsageParser.IsSafeId(orgId)) throw new UsageException(UsageErrorKind.Server, statusCode: 404);
        var body = await GetUsageBodyAsync(orgId, creds, ct).ConfigureAwait(false);
        ExtraUsage? overage = null;
        UsageSnapshot snap;
        try { snap = UsageParser.ParseUsage(body, DateTimeOffset.UtcNow); }
        catch (Exception e) { throw new UsageException(UsageErrorKind.Decoding, inner: e); }

        if (snap.Extra is null && !body.Contains("\"extra_usage\"", StringComparison.Ordinal))
        {
            // Ältere Antworten enthalten kein Feld extra_usage; dann gibt es die Zusatznutzung
            // nur über einen eigenen Endpunkt.
            overage = await TryGetOverageAsync(orgId, creds, ct).ConfigureAwait(false);
            if (overage is not null)
                snap = UsageParser.ParseUsage(body, snap.FetchedAt, overage);
        }
        return snap with { OrganizationId = orgId };
    }

    /// <summary>
    /// Fragt die Nutzung mit Resets ab. Lehnt claude.ai den Zusatzparameter ab (400/403/404),
    /// einmal ohne ihn versuchen und sich das für diese Organisation merken.
    /// </summary>
    private async Task<string> GetUsageBodyAsync(string orgId, Credentials creds, CancellationToken ct)
    {
        var path = $"/api/organizations/{orgId}/usage";
        bool rejected;
        lock (_resetsQueryRejected) rejected = _resetsQueryRejected.Contains(orgId);
        if (rejected) return await GetAsync(path, creds, ct).ConfigureAwait(false);
        try
        {
            return await GetAsync(path + "?" + ResetsQuery, creds, ct).ConfigureAwait(false);
        }
        catch (UsageException e) when (e.Kind == UsageErrorKind.Server && e.StatusCode is 400 or 403 or 404)
        {
            var body = await GetAsync(path, creds, ct).ConfigureAwait(false);
            lock (_resetsQueryRejected) _resetsQueryRejected.Add(orgId);
            return body;
        }
    }

    private async Task<ExtraUsage?> TryGetOverageAsync(string orgId, Credentials creds, CancellationToken ct)
    {
        if (!UsageParser.IsSafeId(orgId)) return null;
        try
        {
            var body = await GetAsync($"/api/organizations/{orgId}/overage_spend_limit", creds, ct).ConfigureAwait(false);
            return UsageParser.ParseExtra(body);
        }
        catch (UsageException e) when (e.Kind is not UsageErrorKind.Unauthorized)
        {
            return null; // optional
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Holt den aktuellen Stand. Ist noch keine Organisation gewählt, wird die passende gesucht
    /// (die erste mit 5-Stunden-/Wochenlimits, sonst die erste mit Daten) und in <paramref name="creds"/> gemerkt.
    /// </summary>
    public async Task<UsageSnapshot> FetchSnapshotAsync(Credentials creds, CancellationToken ct = default)
    {
        if (!creds.IsValid) throw new UsageException(UsageErrorKind.NotSignedIn);

        if (!string.IsNullOrEmpty(creds.OrganizationId))
        {
            try
            {
                var s = await GetUsageAsync(creds.OrganizationId!, creds, ct).ConfigureAwait(false);
                return s with { OrganizationName = creds.OrganizationName };
            }
            catch (UsageException e) when (e.Kind == UsageErrorKind.Server && e.StatusCode is 403 or 404)
            {
                // Organisation existiert nicht mehr oder hat keinen Zugriff: neu wählen.
                creds.OrganizationId = null;
            }
        }

        var orgs = await GetOrganizationsAsync(creds, ct).ConfigureAwait(false);
        var (org, snapshot) = await ChooseOrganizationAsync(orgs, creds, ct).ConfigureAwait(false);
        creds.OrganizationId = org.Uuid;
        creds.OrganizationName = org.Name;
        return snapshot with { OrganizationName = org.Name };
    }

    public async Task<(Organization Org, UsageSnapshot Snapshot)> ChooseOrganizationAsync(
        IReadOnlyList<Organization> orgs, Credentials creds, CancellationToken ct)
    {
        if (orgs.Count == 0) throw new UsageException(UsageErrorKind.NoOrganization);

        var candidates = new List<(Organization, UsageSnapshot)>();
        UsageException? lastError = null;
        foreach (var org in orgs.Take(6))
        {
            try
            {
                var snap = await GetUsageAsync(org.Uuid, creds, ct).ConfigureAwait(false);
                if (snap.Status == PlanStatus.Limits) return (org, snap);
                candidates.Add((org, snap));
            }
            catch (UsageException e) when (!e.RequiresSignIn && e.Kind != UsageErrorKind.RateLimited)
            {
                lastError = e;
            }
        }
        var best = candidates.OrderBy(c => c.Item2.Status switch
        {
            PlanStatus.NoWindowLimits => 0,
            PlanStatus.DashboardDisabled => 1,
            _ => 2,
        }).FirstOrDefault();
        if (best.Item1 is not null) return best;
        if (lastError is { Kind: UsageErrorKind.Server, StatusCode: 403 })
        {
            // Sitzung gültig (Kontoliste kam ja), aber keine Organisation gibt Nutzungsdaten frei.
            var org = orgs[0];
            return (org, new UsageSnapshot(DateTimeOffset.UtcNow, PlanStatus.DashboardDisabled, null, null,
                Array.Empty<UsageLimit>(), null) { OrganizationId = org.Uuid });
        }
        throw lastError ?? new UsageException(UsageErrorKind.NoOrganization);
    }

    private async Task<string> GetAsync(string path, Credentials creds, CancellationToken ct)
    {
        if (!creds.IsValid) throw new UsageException(UsageErrorKind.NotSignedIn);
        var url = BaseUrl + path;

        if (_transport is not null)
        {
            var r = await _transport.GetAsync(url, creds, ct).ConfigureAwait(false);
            if (r.Status == 0) throw new UsageException(UsageErrorKind.Network, r.Body);
            var err = Classify(r.Status, r.Body, r.RetryAfter);
            if (err is null) return r.Body;
            throw err;
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        ApplyBrowserHeaders(req, creds);

        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UsageException(UsageErrorKind.Network, "timeout");
        }
        catch (HttpRequestException e)
        {
            throw new UsageException(UsageErrorKind.Network, e.Message, inner: e);
        }

        using (resp)
        {
            UpdateCookies(creds, resp);
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var status = (int)resp.StatusCode;
            var error = Classify(status, body, resp.Headers.RetryAfter);
            if (error is null) return body;
            // Bei einer Cloudflare-Prüfung wird bewusst nichts umgangen: Fehler melden, später erneut versuchen
            // (mit wachsendem Abstand). Hilft das nicht, meldet man sich im Anmeldefenster neu an.
            throw error;
        }
    }

    /// <summary>Ordnet eine HTTP-Antwort einem Fehler zu, oder null bei Erfolg.</summary>
    public static UsageException? Classify(int status, string body, RetryConditionHeaderValue? retryAfter) =>
        Classify(status, body, retryAfter?.Delta ?? (retryAfter?.Date is { } d ? d - DateTimeOffset.UtcNow : null));

    /// <summary>Ordnet eine HTTP-Antwort einem Fehler zu, oder null bei Erfolg.</summary>
    public static UsageException? Classify(int status, string body, TimeSpan? retryAfter)
    {
        var looksLikeHtml = body.Contains("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase)
                            || body.Contains("<html", StringComparison.OrdinalIgnoreCase);
        if (status is >= 200 and < 300)
            return looksLikeHtml ? new UsageException(UsageErrorKind.Cloudflare, statusCode: status) : null;
        if (status == 429)
        {
            return new UsageException(UsageErrorKind.RateLimited, statusCode: status, retryAfter: retryAfter);
        }
        if (looksLikeHtml && status is 403 or 503)
            return new UsageException(UsageErrorKind.Cloudflare, statusCode: status);
        if (status == 401) return new UsageException(UsageErrorKind.Unauthorized, statusCode: status);
        if (status == 403)
        {
            // Eindeutige Hinweise auf eine abgelaufene Sitzung. Ein allgemeines 403 kann auch heißen,
            // dass nur diese Organisation keine Nutzungsdaten freigibt – das prüft FetchSnapshotAsync.
            if (body.Contains("account_session_invalid", StringComparison.Ordinal)
                || body.Contains("authentication_error", StringComparison.Ordinal))
                return new UsageException(UsageErrorKind.Unauthorized, statusCode: status);
            return new UsageException(UsageErrorKind.Server, statusCode: status);
        }
        return new UsageException(UsageErrorKind.Server, statusCode: status);
    }

    private static void ApplyBrowserHeaders(HttpRequestMessage req, Credentials creds)
    {
        var h = req.Headers;
        h.TryAddWithoutValidation("Accept", "*/*");
        h.TryAddWithoutValidation("Accept-Language", Strings.IsGerman ? "de-DE,de;q=0.9,en;q=0.8" : "en-US,en;q=0.9");
        h.TryAddWithoutValidation("User-Agent", string.IsNullOrWhiteSpace(creds.UserAgent) ? DefaultUserAgent : creds.UserAgent);
        h.TryAddWithoutValidation("anthropic-client-platform", "web_claude_ai");
        h.TryAddWithoutValidation("Origin", BaseUrl);
        h.TryAddWithoutValidation("Referer", BaseUrl + "/settings/usage");
        h.TryAddWithoutValidation("Sec-Fetch-Dest", "empty");
        h.TryAddWithoutValidation("Sec-Fetch-Mode", "cors");
        h.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        h.TryAddWithoutValidation("Cookie", creds.CookieHeader());
    }

    /// <summary>Übernimmt neue Cookie-Werte (z. B. einen erneuerten sessionKey) aus der Antwort.</summary>
    public static void UpdateCookies(Credentials creds, HttpResponseMessage resp)
    {
        if (!resp.Headers.TryGetValues("Set-Cookie", out var values)) return;
        ApplySetCookieHeaders(creds, values);
    }

    public static void ApplySetCookieHeaders(Credentials creds, IEnumerable<string> setCookieHeaders)
    {
        foreach (var header in setCookieHeaders)
        {
            var first = header.Split(';', 2)[0];
            var eq = first.IndexOf('=');
            if (eq <= 0) continue;
            var name = first[..eq].Trim();
            var value = first[(eq + 1)..].Trim();
            var deleted = string.IsNullOrEmpty(value)
                          || header.Contains("Max-Age=0", StringComparison.OrdinalIgnoreCase)
                          || header.Contains("Max-Age=-", StringComparison.OrdinalIgnoreCase);
            if (name == "sessionKey")
            {
                if (!deleted) creds.SessionKey = value;
                // Ein gelöschter sessionKey wird nicht übernommen: Der nächste 401 meldet das sauber.
            }
            else if (Credentials.IsUsefulCookie(name))
            {
                if (deleted) creds.Cookies.Remove(name);
                else creds.Cookies[name] = value;
            }
        }
    }
}
