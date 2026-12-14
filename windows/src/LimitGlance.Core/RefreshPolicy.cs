namespace LimitGlance.Core;

/// <summary>
/// Entscheidet, wann das nächste Mal aktualisiert wird. Sparsam, damit claude.ai nicht unnötig belastet wird:
/// normales Intervall (mindestens 5 Minuten, wie ein offener Browser-Tab), nach Fehlern exponentiell länger, und kurz nach jedem Reset einmal extra.
/// </summary>
public sealed class RefreshPolicy
{
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MaximumBackoff = TimeSpan.FromMinutes(30);

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(5);
    public int ConsecutiveFailures { get; private set; }

    public void RecordSuccess() => ConsecutiveFailures = 0;
    public void RecordFailure() => ConsecutiveFailures = Math.Min(ConsecutiveFailures + 1, 10);

    public TimeSpan NextDelay(UsageSnapshot? snapshot, DateTimeOffset now, UsageException? lastError = null)
    {
        var interval = Interval < MinimumInterval ? MinimumInterval : Interval;

        if (lastError is { Kind: UsageErrorKind.RateLimited })
        {
            var wait = lastError.RetryAfter ?? TimeSpan.Zero;
            var backoff = Backoff(interval);
            return wait > backoff ? Min(wait, TimeSpan.FromHours(2)) : backoff;
        }
        // Ohne Netz nicht länger warten: Die App fragt ohnehin erst wieder, wenn das Netz zurück ist.
        if (lastError is { Kind: UsageErrorKind.Offline }) return interval;
        if (lastError is not null)
        {
            if (lastError.RequiresSignIn) return TimeSpan.FromHours(1);
            return Backoff(interval);
        }

        // Kurz nach einem Reset neu laden, damit die Anzeige nicht bis zum nächsten Intervall alt bleibt.
        if (snapshot?.NextReset(now) is { } reset)
        {
            var untilReset = reset - now + TimeSpan.FromSeconds(20);
            if (untilReset > TimeSpan.Zero && untilReset < interval) return untilReset;
        }
        return interval;
    }

    private TimeSpan Backoff(TimeSpan interval)
    {
        if (ConsecutiveFailures <= 0) return interval;
        var factor = Math.Pow(2, ConsecutiveFailures - 1);
        return Min(TimeSpan.FromTicks((long)(interval.Ticks * factor)), MaximumBackoff);
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}
