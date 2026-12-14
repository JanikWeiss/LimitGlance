using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

[Collection("Strings")]
public class PolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 16, 0, 0, TimeSpan.Zero);

    private static UsageSnapshot Snap(double session, DateTimeOffset? reset, double weekly = 10) =>
        new(Now, PlanStatus.Limits,
            new UsageLimit(LimitKind.Session, null, session, reset),
            new UsageLimit(LimitKind.Weekly, null, weekly, Now.AddDays(3)),
            Array.Empty<UsageLimit>(), null);

    [Fact]
    public void UsesIntervalNormally()
    {
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(5) };
        Assert.Equal(TimeSpan.FromMinutes(5), p.NextDelay(Snap(10, Now.AddHours(2)), Now));
    }

    [Fact]
    public void RefreshesShortlyAfterReset()
    {
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(5) };
        Assert.Equal(TimeSpan.FromSeconds(80), p.NextDelay(Snap(10, Now.AddMinutes(1)), Now));
    }

    [Fact]
    public void BacksOffExponentially()
    {
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(5) };
        var err = new UsageException(UsageErrorKind.Network);
        p.RecordFailure();
        Assert.Equal(TimeSpan.FromMinutes(5), p.NextDelay(null, Now, err));
        p.RecordFailure();
        Assert.Equal(TimeSpan.FromMinutes(10), p.NextDelay(null, Now, err));
        for (var i = 0; i < 10; i++) p.RecordFailure();
        Assert.Equal(RefreshPolicy.MaximumBackoff, p.NextDelay(null, Now, err));
        p.RecordSuccess();
        Assert.Equal(TimeSpan.FromMinutes(5), p.NextDelay(null, Now));
    }

    [Fact]
    public void OfflineDoesNotBackOff()
    {
        // Ohne Netz wird nicht länger gewartet: Die App fragt wieder, sobald das Netz zurück ist.
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(5) };
        for (var i = 0; i < 3; i++) p.RecordFailure();
        Assert.Equal(TimeSpan.FromMinutes(5), p.NextDelay(null, Now, new UsageException(UsageErrorKind.Offline)));
        Strings.OverrideGerman(true);
        try
        {
            Assert.Equal("Offline. LimitGlance aktualisiert, sobald du wieder online bist.", new UsageException(UsageErrorKind.Offline).UserMessage);
            Assert.False(new UsageException(UsageErrorKind.Offline).RequiresSignIn);
        }
        finally { Strings.OverrideGerman(null); }
    }

    [Fact]
    public void NeverPollsMoreOftenThanEveryFiveMinutes()
    {
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(1) };
        Assert.Equal(TimeSpan.FromMinutes(5), p.NextDelay(Snap(10, Now.AddHours(2)), Now));
    }

    [Fact]
    public void RespectsRetryAfter()
    {
        var p = new RefreshPolicy { Interval = TimeSpan.FromMinutes(5) };
        p.RecordFailure();
        var err = new UsageException(UsageErrorKind.RateLimited, retryAfter: TimeSpan.FromMinutes(10));
        Assert.Equal(TimeSpan.FromMinutes(10), p.NextDelay(null, Now, err));
    }

    [Fact]
    public void NotifiesOncePerThresholdAndWindow()
    {
        Strings.OverrideGerman(true);
        try
        {
            var n = new NotificationPlanner();
            var reset = Now.AddHours(1);
            Assert.Empty(n.Evaluate(Snap(50, reset), Now));
            var first = n.Evaluate(Snap(91, reset), Now);
            Assert.Single(first);
            Assert.Equal("5-Stunden-Fenster: 91 % verbraucht", first[0].Title);
            Assert.Empty(n.Evaluate(Snap(95, reset), Now));

            // Neues Fenster nach Reset → Reset-Hinweis.
            var after = Now.AddHours(1).AddMinutes(1);
            var resetNote = n.Evaluate(Snap(2, after.AddHours(5)), after);
            Assert.Contains(resetNote, x => x.Title == "5-Stunden-Fenster ist wieder frei");
        }
        finally { Strings.OverrideGerman(null); }
    }

    [Fact]
    public void WeeklyJumpsStraightToHighestThreshold()
    {
        var n = new NotificationPlanner();
        var list = n.Evaluate(Snap(0, null, weekly: 92), Now);
        Assert.Single(list);
        Assert.Contains(":90", list[0].Key);
        Assert.Empty(n.Evaluate(Snap(0, null, weekly: 93), Now));
    }
}
