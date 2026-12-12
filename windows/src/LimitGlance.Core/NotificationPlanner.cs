namespace LimitGlance.Core;

public sealed record PlannedNotification(string Key, string Title, string Body);

/// <summary>
/// Entscheidet, wann eine Benachrichtigung fällig ist (Schwelle überschritten, Limit wieder frei).
/// Jede Schwelle meldet sich pro Zeitfenster nur einmal.
/// </summary>
public sealed class NotificationPlanner
{
    public bool NotifySession { get; set; } = true;
    public bool NotifyWeekly { get; set; } = true;
    public bool NotifyReset { get; set; } = true;

    public static readonly double[] SessionThresholds = { 90 };
    public static readonly double[] WeeklyThresholds = { 75, 90 };

    // Schlüssel: Limit + Reset-Zeitpunkt + Schwelle → schon gemeldet.
    private readonly HashSet<string> _sent = new();
    private readonly Dictionary<string, (double Percent, DateTimeOffset? Reset)> _previous = new();

    public IReadOnlyCollection<string> SentKeys => _sent;
    public void Restore(IEnumerable<string> keys) { foreach (var k in keys) _sent.Add(k); }

    public List<PlannedNotification> Evaluate(UsageSnapshot snapshot, DateTimeOffset now)
    {
        var result = new List<PlannedNotification>();
        Check(snapshot.Session, "session", Strings.T("limit.session"), SessionThresholds, NotifySession, now, result);
        Check(snapshot.Weekly, "weekly", Strings.T("limit.weekly"), WeeklyThresholds, NotifyWeekly, now, result);
        return result;
    }

    private void Check(UsageLimit? limit, string id, string label, double[] thresholds, bool enabled,
        DateTimeOffset now, List<PlannedNotification> result)
    {
        if (limit is null) return;
        var percent = limit.EffectivePercent(now);
        var windowKey = limit.ResetsAt is { } r ? IsoDate.Format(r) : "none";

        if (_previous.TryGetValue(id, out var prev) && NotifyReset)
        {
            // Vorher (fast) voll, jetzt neues Fenster mit wenig Verbrauch → Reset melden.
            var newWindow = prev.Reset != limit.ResetsAt;
            if (prev.Percent >= 90 && percent < 50 && newWindow)
            {
                result.Add(new PlannedNotification($"{id}:reset:{windowKey}",
                    Strings.T("notify.reset.title", label), Strings.T("notify.reset.body")));
            }
        }
        _previous[id] = (percent, limit.ResetsAt);

        if (!enabled) return;
        // Nur die höchste neu überschrittene Schwelle melden.
        foreach (var t in thresholds.OrderByDescending(x => x))
        {
            if (percent < t) continue;
            var key = $"{id}:{windowKey}:{t}";
            if (_sent.Contains(key)) break;
            foreach (var lower in thresholds.Where(x => x <= t)) _sent.Add($"{id}:{windowKey}:{lower}");
            var remaining = limit.ResetsAt is { } reset && reset > now ? TimeFormat.Duration(reset - now) : "–";
            result.Add(new PlannedNotification(key,
                Strings.T("notify.threshold.title", label, Math.Round(percent)),
                Strings.T("notify.threshold.body", remaining)));
            break;
        }
    }
}
