namespace LimitGlance.Core;

public enum UsageErrorKind
{
    NotSignedIn,
    Unauthorized,
    Cloudflare,
    RateLimited,
    Network,
    /// <summary>Das Gerät hat gerade kein Netz. Kein Fehler von claude.ai.</summary>
    Offline,
    Server,
    Decoding,
    NoOrganization,
}

public sealed class UsageException : Exception
{
    public UsageErrorKind Kind { get; }
    public int? StatusCode { get; }
    public TimeSpan? RetryAfter { get; }

    public UsageException(UsageErrorKind kind, string? message = null, int? statusCode = null, TimeSpan? retryAfter = null, Exception? inner = null)
        : base(message ?? kind.ToString(), inner)
    {
        Kind = kind;
        StatusCode = statusCode;
        RetryAfter = retryAfter;
    }

    /// <summary>Text für die Anzeige.</summary>
    public string UserMessage => Kind switch
    {
        UsageErrorKind.NotSignedIn => Strings.T("error.notSignedIn"),
        UsageErrorKind.Unauthorized => Strings.T("error.unauthorized"),
        UsageErrorKind.Cloudflare => Strings.T("error.cloudflare"),
        UsageErrorKind.RateLimited => Strings.T("error.rateLimited", TimeFormat.Duration(RetryAfter ?? TimeSpan.FromMinutes(5))),
        UsageErrorKind.Network => Strings.T("error.network"),
        UsageErrorKind.Offline => Strings.T("error.offline"),
        UsageErrorKind.Server => Strings.T("error.server", StatusCode ?? 0),
        UsageErrorKind.Decoding => Strings.T("error.decoding"),
        UsageErrorKind.NoOrganization => Strings.T("error.noOrganization"),
        _ => Message,
    };

    /// <summary>Muss sich der Nutzer neu anmelden?</summary>
    public bool RequiresSignIn => Kind is UsageErrorKind.NotSignedIn or UsageErrorKind.Unauthorized;
}
