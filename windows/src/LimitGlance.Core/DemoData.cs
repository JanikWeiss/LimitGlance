namespace LimitGlance.Core;

/// <summary>Beispielzustände für Screenshots. Dieselben Werte wie DemoData.swift auf Mac und iPhone.</summary>
public enum DemoScenario
{
    /// <summary>Typischer Tag: 5 Std. 42 %, Woche 18 %, ein Modell-Limit.</summary>
    Normal,
    /// <summary>Fast aufgebraucht: 5 Std. 93 %, Woche 78 %, Zusatznutzung.</summary>
    Critical,
    /// <summary>Nutzungsbasiertes Enterprise: keine Zeitlimits, nur Ausgaben.</summary>
    UsageBased,
    /// <summary>Team ohne freigegebenes Nutzungs-Dashboard.</summary>
    DashboardDisabled,
    /// <summary>Nicht angemeldet.</summary>
    SignedOut,
    /// <summary>Netzwerkfehler mit alten Werten.</summary>
    StaleError,
}

public static class DemoData
{
    /// <summary>Name wie in Swift (normal, critical, usageBased, …), für Dateinamen.</summary>
    public static string Id(this DemoScenario s) => s switch
    {
        DemoScenario.Normal => "normal",
        DemoScenario.Critical => "critical",
        DemoScenario.UsageBased => "usageBased",
        DemoScenario.DashboardDisabled => "dashboardDisabled",
        DemoScenario.SignedOut => "signedOut",
        _ => "staleError",
    };

    public static bool SignedIn(this DemoScenario s) => s != DemoScenario.SignedOut;

    public static UsageException? Error(this DemoScenario s) =>
        s == DemoScenario.StaleError ? new UsageException(UsageErrorKind.Network, "offline") : null;

    public static UsageSnapshot? Snapshot(this DemoScenario s, DateTimeOffset now)
    {
        UsageLimit Limit(LimitKind kind, string? name, double pct, TimeSpan inFuture) => new(kind, name, pct, now + inFuture);
        var week = TimeSpan.FromDays(4) + TimeSpan.FromHours(3);
        var shortWeek = TimeSpan.FromDays(1) + TimeSpan.FromHours(6);
        switch (s)
        {
            case DemoScenario.Normal:
                return new UsageSnapshot(now.AddSeconds(-40), PlanStatus.Limits,
                    Limit(LimitKind.Session, null, 42, TimeSpan.FromMinutes(2 * 60 + 14)),
                    Limit(LimitKind.Weekly, null, 18, week),
                    new[] { Limit(LimitKind.ModelWeekly, "Opus", 11, week) },
                    null)
                {
                    OrganizationId = "demo", OrganizationName = "Beispiel GmbH",
                    Resets = new[] { new ResetCredit(ResetKind.Full, null, 2, now + TimeSpan.FromHours(2 * 24 + 5), true) },
                };
            case DemoScenario.Critical:
                return new UsageSnapshot(now.AddSeconds(-90), PlanStatus.Limits,
                    Limit(LimitKind.Session, null, 93, TimeSpan.FromMinutes(3 * 60 + 5)),
                    Limit(LimitKind.Weekly, null, 78, shortWeek),
                    new[] { Limit(LimitKind.ModelWeekly, "Opus", 64, shortWeek), Limit(LimitKind.ModelWeekly, "Sonnet", 22, shortWeek) },
                    new ExtraUsage(true, 1240, 5000, "EUR"))
                {
                    OrganizationId = "demo", OrganizationName = "Beispiel GmbH",
                    Resets = new[]
                    {
                        new ResetCredit(ResetKind.Full, null, 1, now + TimeSpan.FromHours(28), true),
                        new ResetCredit(ResetKind.Model, "Opus", 2, now + TimeSpan.FromDays(86), false),
                        new ResetCredit(ResetKind.Session, null, 1, null, true),
                    },
                };
            case DemoScenario.UsageBased:
                return new UsageSnapshot(now.AddSeconds(-20), PlanStatus.NoWindowLimits, null, null, Array.Empty<UsageLimit>(),
                    new ExtraUsage(true, 8812, null, "EUR")) { OrganizationId = "demo", OrganizationName = "Beispiel AG" };
            case DemoScenario.DashboardDisabled:
                return new UsageSnapshot(now.AddSeconds(-20), PlanStatus.DashboardDisabled, null, null, Array.Empty<UsageLimit>(), null)
                    { OrganizationId = "demo", OrganizationName = "Beispiel GmbH" };
            case DemoScenario.StaleError:
                return Snapshot(DemoScenario.Normal, now)! with { FetchedAt = now.AddMinutes(-25) };
            default:
                return null;
        }
    }
}
