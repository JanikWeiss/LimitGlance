using System.Net;
using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

public class ClientTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> Routes = new();
        public readonly List<HttpRequestMessage> Requests = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            var path = request.RequestUri!.AbsolutePath;
            return Task.FromResult(Routes.TryGetValue(path, out var f) ? f(request) : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{}") });
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name + ".json"));

    [Fact]
    public async Task PicksOrganizationWithLimitsAndRemembersIt()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations"] = _ => Json("""[{"uuid":"personal","name":"Privat"},{"uuid":"team","name":"Firma"}]""");
        h.Routes["/api/organizations/personal/usage"] = _ => Json(Fixture("dashboard_disabled"));
        h.Routes["/api/organizations/team/usage"] = _ => Json(Fixture("team_limits_array"));

        var client = new ClaudeWebClient(h);
        var creds = new Credentials { SessionKey = "sk-ant-sid01-test" };
        var snap = await client.FetchSnapshotAsync(creds);

        Assert.Equal(PlanStatus.Limits, snap.Status);
        Assert.Equal("team", creds.OrganizationId);
        Assert.Equal("Firma", snap.OrganizationName);
        Assert.Contains(h.Requests, r => r.Headers.GetValues("Cookie").Single().Contains("sessionKey=sk-ant-sid01-test"));

        // Zweiter Abruf geht direkt an die gemerkte Organisation.
        h.Requests.Clear();
        await client.FetchSnapshotAsync(creds);
        Assert.DoesNotContain(h.Requests, r => r.RequestUri!.AbsolutePath == "/api/organizations");
    }

    [Fact]
    public async Task AsksForResetsAndFallsBackWhenTheQueryIsRejected()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations/o/usage"] = r => r.RequestUri!.Query.Contains("cedar_ember")
            ? Json("""{"error":"bad request"}""", HttpStatusCode.BadRequest)
            : Json(Fixture("pro_basic"));
        var client = new ClaudeWebClient(h);
        var creds = new Credentials { SessionKey = "x", OrganizationId = "o" };

        var snap = await client.FetchSnapshotAsync(creds);
        Assert.Equal(PlanStatus.Limits, snap.Status);
        Assert.Equal(2, h.Requests.Count);
        Assert.Equal("?cedar_ember=1", h.Requests[0].RequestUri!.Query);

        // gemerkt: beim nächsten Mal gleich ohne Zusatzparameter
        h.Requests.Clear();
        await client.FetchSnapshotAsync(creds);
        Assert.Single(h.Requests);
        Assert.Equal("", h.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task ReadsResetsFromUsage()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations/o/usage"] = _ => Json(Fixture("limit_resets"));
        var client = new ClaudeWebClient(h);
        var snap = await client.FetchSnapshotAsync(new Credentials { SessionKey = "x", OrganizationId = "o" });
        Assert.Contains(snap.Resets, r => r.Kind == ResetKind.Session);
    }

    [Fact]
    public async Task UnauthorizedIsReported()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations"] = _ => Json("""{"type":"error","error":{"type":"permission_error"}}""", HttpStatusCode.Forbidden);
        var client = new ClaudeWebClient(h);
        var e = await Assert.ThrowsAsync<UsageException>(() => client.FetchSnapshotAsync(new Credentials { SessionKey = "x" }));
        Assert.True(e.RequiresSignIn);
    }

    [Fact]
    public async Task CloudflareHtmlIsReportedNotBypassed()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations/o/usage"] = _ => Json("<!DOCTYPE html><html>Just a moment...</html>", HttpStatusCode.Forbidden);
        var client = new ClaudeWebClient(h);
        var e = await Assert.ThrowsAsync<UsageException>(() => client.FetchSnapshotAsync(new Credentials { SessionKey = "x", OrganizationId = "o" }));
        Assert.Equal(UsageErrorKind.Cloudflare, e.Kind);
    }

    private sealed class FakeTransport(Func<string, TransportResponse> respond) : IRequestTransport
    {
        public List<string> Urls { get; } = new();
        public Task<TransportResponse> GetAsync(string url, Credentials creds, CancellationToken ct)
        {
            Urls.Add(url);
            return Task.FromResult(respond(url));
        }
    }

    [Fact]
    public async Task TransportIsUsedInsteadOfHttp()
    {
        var t = new FakeTransport(url => url.Contains("/usage")
            ? new TransportResponse(200, Fixture("pro_basic"))
            : new TransportResponse(200, "{}"));
        var client = new ClaudeWebClient(new FakeHandler(), t);
        var snap = await client.FetchSnapshotAsync(new Credentials { SessionKey = "x", OrganizationId = "o" });
        Assert.Equal(42, snap.Session!.Percent);
        Assert.Contains("https://claude.ai/api/organizations/o/usage?cedar_ember=1", t.Urls);
    }

    [Fact]
    public async Task TransportErrorsAreClassified()
    {
        var creds = new Credentials { SessionKey = "x", OrganizationId = "o" };
        var noAnswer = new ClaudeWebClient(new FakeHandler(), new FakeTransport(_ => new TransportResponse(0, "timeout")));
        Assert.Equal(UsageErrorKind.Network, (await Assert.ThrowsAsync<UsageException>(() => noAnswer.FetchSnapshotAsync(creds))).Kind);

        var limited = new ClaudeWebClient(new FakeHandler(), new FakeTransport(_ => new TransportResponse(429, "{}", TimeSpan.FromSeconds(90))));
        var e = await Assert.ThrowsAsync<UsageException>(() => limited.FetchSnapshotAsync(creds));
        Assert.Equal(UsageErrorKind.RateLimited, e.Kind);
        Assert.Equal(TimeSpan.FromSeconds(90), e.RetryAfter);
    }

    [Fact]
    public async Task RateLimitCarriesRetryAfter()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations/o/usage"] = _ =>
        {
            var r = Json("{}", HttpStatusCode.TooManyRequests);
            r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            return r;
        };
        var client = new ClaudeWebClient(h);
        var e = await Assert.ThrowsAsync<UsageException>(() => client.FetchSnapshotAsync(new Credentials { SessionKey = "x", OrganizationId = "o" }));
        Assert.Equal(UsageErrorKind.RateLimited, e.Kind);
        Assert.Equal(TimeSpan.FromSeconds(120), e.RetryAfter);
    }

    [Fact]
    public async Task ForbiddenOnEveryOrgMeansDashboardDisabled()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations"] = _ => Json("""[{"uuid":"t","name":"Firma"}]""");
        h.Routes["/api/organizations/t/usage"] = _ => Json("""{"error":{"type":"permission_error"}}""", HttpStatusCode.Forbidden);
        var client = new ClaudeWebClient(h);
        var snap = await client.FetchSnapshotAsync(new Credentials { SessionKey = "x" });
        Assert.Equal(PlanStatus.DashboardDisabled, snap.Status);
    }

    [Fact]
    public void SetCookieUpdatesSessionAndCloudflareCookies()
    {
        var creds = new Credentials { SessionKey = "old" };
        ClaudeWebClient.ApplySetCookieHeaders(creds, new[]
        {
            "sessionKey=new-value; Path=/; Secure; HttpOnly",
            "cf_clearance=abc; Path=/; Domain=.claude.ai",
            "ajs_user_id=tracking; Path=/",
            "__cf_bm=; Max-Age=0",
        });
        Assert.Equal("new-value", creds.SessionKey);
        Assert.Equal("abc", creds.Cookies["cf_clearance"]);
        Assert.False(creds.Cookies.ContainsKey("ajs_user_id"));
        Assert.Equal("sessionKey=new-value; cf_clearance=abc", creds.CookieHeader());
    }

    [Fact]
    public void UnsafeOrganizationIdsAreIgnored()
    {
        var orgs = UsageParser.ParseOrganizations("""
            [{"uuid":"0f1e2d3c-aaaa-bbbb-cccc-1234567890ab","name":"OK"},
             {"uuid":"../../logout","name":"Pfad"},
             {"uuid":"x?y=1","name":"Query"},
             {"uuid":"evil.example/","name":"Host"}]
            """);
        Assert.Equal(new[] { "0f1e2d3c-aaaa-bbbb-cccc-1234567890ab" }, orgs.Select(o => o.Uuid));
    }

    [Fact]
    public async Task UnsafeStoredOrganizationIdIsNotPutIntoUrl()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations"] = _ => Json("""[{"uuid":"team","name":"Firma"}]""");
        h.Routes["/api/organizations/team/usage"] = _ => Json(Fixture("team_limits_array"));
        var client = new ClaudeWebClient(h);
        var creds = new Credentials { SessionKey = "x", OrganizationId = "../../evil" };

        await client.FetchSnapshotAsync(creds);

        Assert.Equal("team", creds.OrganizationId);
        Assert.DoesNotContain(h.Requests, r => r.RequestUri!.AbsolutePath.Contains("evil"));
    }

    [Fact]
    public async Task RedirectIsNotFollowedAndReportedAsError()
    {
        var h = new FakeHandler();
        h.Routes["/api/organizations"] = _ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.Found);
            r.Headers.Location = new Uri("https://example.com/steal");
            return r;
        };
        var client = new ClaudeWebClient(h);
        var e = await Assert.ThrowsAsync<UsageException>(() => client.FetchSnapshotAsync(new Credentials { SessionKey = "x" }));
        Assert.Equal(302, e.StatusCode);
        Assert.Single(h.Requests);
    }
}
