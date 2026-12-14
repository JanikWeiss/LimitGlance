namespace LimitGlance.Core;

/// <summary>Art eines Limits.</summary>
public enum LimitKind
{
    /// <summary>Das 5-Stunden-Fenster.</summary>
    Session,
    /// <summary>Das Wochenlimit über alle Modelle.</summary>
    Weekly,
    /// <summary>Ein Wochenlimit für ein bestimmtes Modell (z. B. Opus).</summary>
    ModelWeekly,
}

/// <summary>Wie die Nutzungsdaten eines Kontos aussehen.</summary>
public enum PlanStatus
{
    /// <summary>Es gibt 5-Stunden- und/oder Wochenlimits.</summary>
    Limits,
    /// <summary>Nutzungsbasierter Plan (z. B. neues Enterprise): keine Zeitfenster, nur Ausgaben.</summary>
    NoWindowLimits,
    /// <summary>Team/Enterprise: Der Admin hat das Nutzungs-Dashboard für Mitglieder nicht freigegeben.</summary>
    DashboardDisabled,
    /// <summary>Die Antwort enthält gar keine Daten (z. B. Free-Konto).</summary>
    NoData,
}

/// <summary>Ein einzelnes Limit mit Auslastung und Reset-Zeitpunkt.</summary>
public sealed record UsageLimit(
    LimitKind Kind,
    string? Name,
    double Percent,
    DateTimeOffset? ResetsAt)
{
    public static readonly TimeSpan SessionWindow = TimeSpan.FromHours(5);
    public static readonly TimeSpan WeeklyWindow = TimeSpan.FromDays(7);

    public TimeSpan Window => Kind == LimitKind.Session ? SessionWindow : WeeklyWindow;

    /// <summary>Auslastung zum Zeitpunkt <paramref name="now"/>. Nach dem Reset 0, solange keine frischen Daten da sind.</summary>
    public double EffectivePercent(DateTimeOffset now) =>
        ResetsAt is { } r && now >= r ? 0 : Math.Clamp(Percent, 0, 100);

    /// <summary>Wie viel des Zeitfensters schon verstrichen ist (0..1), oder null wenn kein Reset bekannt ist.</summary>
    public double? ElapsedFraction(DateTimeOffset now)
    {
        if (ResetsAt is not { } r) return null;
        if (now >= r) return null;
        var remaining = (r - now).TotalSeconds;
        var fraction = 1 - remaining / Window.TotalSeconds;
        return Math.Clamp(fraction, 0, 1);
    }

    /// <summary>True, wenn der Verbrauch schneller steigt als die Zeit vergeht (über der Diagonale).</summary>
    public bool IsAheadOfPace(DateTimeOffset now) =>
        ElapsedFraction(now) is { } f && EffectivePercent(now) / 100.0 > f + 0.05;

    /// <summary>
    /// Prognose: Reicht das Limit bis zum Reset, wenn es so weitergeht wie bisher in diesem Fenster?
    /// Rechnet mit dem Durchschnitt seit Fensterbeginn (Reset minus Fensterlänge). null, wenn es dafür noch zu früh ist
    /// (weniger als 5 % des Fensters, mindestens 15 Minuten), kein Reset bekannt ist oder das Limit schon voll ist.
    /// </summary>
    public PaceProjection? Projection(DateTimeOffset now)
    {
        if (ResetsAt is not { } reset || now >= reset) return null;
        var percent = EffectivePercent(now);
        if (percent >= 100) return null;
        var elapsed = Window - (reset - now);
        var minimum = TimeSpan.FromSeconds(Math.Max(Window.TotalSeconds * 0.05, 15 * 60));
        if (elapsed < minimum) return null;
        if (percent <= 0) return new PaceProjection(false, null);
        var perSecond = percent / elapsed.TotalSeconds;
        var runsOutAt = now + TimeSpan.FromSeconds((100 - percent) / perSecond);
        return runsOutAt < reset ? new PaceProjection(true, runsOutAt) : new PaceProjection(false, null);
    }
}

/// <summary>Ergebnis von <see cref="UsageLimit.Projection"/>: läuft das Limit vor dem Reset voll, und wann?</summary>
public sealed record PaceProjection(bool RunsOut, DateTimeOffset? RunsOutAt);

/// <summary>Art eines gutgeschriebenen Resets.</summary>
public enum ResetKind
{
    /// <summary>setzt nur das 5-Stunden-Fenster zurück</summary>
    Session,
    /// <summary>setzt nur das Wochenlimit zurück</summary>
    Weekly,
    /// <summary>setzt 5 Stunden und Woche zurück</summary>
    Full,
    /// <summary>5 Stunden plus die Wochennutzung eines Modells (z. B. Fable)</summary>
    Model,
    /// <summary>unbekannte Art</summary>
    Other,
}

/// <summary>
/// Gutgeschriebene Resets, die man auf claude.ai unter Einstellungen → Nutzung einlösen kann ("Reset for free").
/// Mehrere gleicher Art werden zusammengefasst; ExpiresAt ist der früheste Ablauf.
/// </summary>
public sealed record ResetCredit(ResetKind Kind, string? ModelName, int Count, DateTimeOffset? ExpiresAt, bool UsableNow);

/// <summary>Zusatznutzung / Ausgabenlimit. Beträge in der kleinsten Währungseinheit (Cent).</summary>
public sealed record ExtraUsage(bool Enabled, double? UsedMinor, double? LimitMinor, string Currency, bool OutOfCredits = false)
{
    public double? Percent => UsedMinor is { } u && LimitMinor is { } l && l > 0 ? Math.Clamp(u / l * 100, 0, 100) : null;
}

/// <summary>Eine Organisation (persönliches Konto, Team oder Enterprise).</summary>
public sealed record Organization(string Uuid, string Name, IReadOnlyList<string> Capabilities);

/// <summary>Alles, was eine App zu einem Zeitpunkt über die Nutzung weiß.</summary>
public sealed record UsageSnapshot(
    DateTimeOffset FetchedAt,
    PlanStatus Status,
    UsageLimit? Session,
    UsageLimit? Weekly,
    IReadOnlyList<UsageLimit> Models,
    ExtraUsage? Extra)
{
    public string? OrganizationName { get; init; }
    public string? OrganizationId { get; init; }

    /// <summary>Verfügbare Resets (leer, wenn keine oder unbekannt).</summary>
    public IReadOnlyList<ResetCredit> Resets { get; init; } = Array.Empty<ResetCredit>();

    /// <summary>Alle Zeitfenster-Limits in Anzeige-Reihenfolge.</summary>
    public IEnumerable<UsageLimit> AllLimits()
    {
        if (Session is not null) yield return Session;
        if (Weekly is not null) yield return Weekly;
        foreach (var m in Models) yield return m;
    }

    /// <summary>Der nächste Zeitpunkt, an dem ein Limit zurückgesetzt wird.</summary>
    public DateTimeOffset? NextReset(DateTimeOffset now) =>
        AllLimits().Select(l => l.ResetsAt).Where(r => r is { } d && d > now).Min();
}

/// <summary>Warnstufe für Farben und Benachrichtigungen.</summary>
public enum Severity { Normal, Warning, Critical }

public static class SeverityExtensions
{
    public static Severity ForPercent(double percent) => percent switch
    {
        >= 90 => Severity.Critical,
        >= 75 => Severity.Warning,
        _ => Severity.Normal,
    };
}
