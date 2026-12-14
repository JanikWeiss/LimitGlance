using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

[Collection("Strings")]
public class FormatTests : IDisposable
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 16, 0, 0, TimeSpan.Zero); // Sa 17:00 Berlin

    public FormatTests() => Strings.OverrideGerman(true);
    public void Dispose() => Strings.OverrideGerman(null);

    [Theory]
    [InlineData(30, "< 1 Min.")]
    [InlineData(60, "1 Min.")]
    [InlineData(61, "2 Min.")]
    [InlineData(3600, "1 Std.")]
    [InlineData(2 * 3600 + 14 * 60, "2 Std. 14 Min.")]
    [InlineData(3 * 86400 + 4 * 3600, "3 T. 4 Std.")]
    [InlineData(86400, "1 T.")]
    public void DurationGerman(int seconds, string expected) =>
        Assert.Equal(expected, TimeFormat.Duration(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void DurationEnglish()
    {
        Strings.OverrideGerman(false);
        Assert.Equal("2 h 14 min", TimeFormat.Duration(TimeSpan.FromMinutes(134)));
    }

    [Theory]
    [InlineData("#2BB0A6", 0x2B, 0xB0, 0xA6)]
    [InlineData("ef4444", 0xEF, 0x44, 0x44)]
    public void ParsesHexColors(string hex, int r, int g, int b) =>
        Assert.Equal(((byte)r, (byte)g, (byte)b), ColorSettings.Rgb(hex));

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData(null)]
    public void InvalidHexFallsBack(string? hex)
    {
        Assert.Null(ColorSettings.Rgb(hex));
        Assert.Equal(((byte)0x2B, (byte)0xB0, (byte)0xA6), ColorSettings.RgbOr(hex, ColorSettings.DefaultSession));
    }

    [Fact]
    public void ResetCreditTexts()
    {
        var soon = new ResetCredit(ResetKind.Full, null, 2, new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero), true);
        var later = new ResetCredit(ResetKind.Model, "Fable", 2, new DateTimeOffset(2027, 3, 9, 7, 59, 0, TimeSpan.Zero), false);
        var open = new ResetCredit(ResetKind.Model, null, 1, null, true);
        Assert.Equal("Voller Reset", TimeFormat.ResetTitle(soon));
        Assert.Equal("läuft ab Mo. 11:00", TimeFormat.ResetDetail(soon, Now, Berlin));
        Assert.Equal("Fable-Reset", TimeFormat.ResetTitle(later));
        Assert.Equal("läuft ab 09.03.2027 · gerade nicht einlösbar", TimeFormat.ResetDetail(later, Now, Berlin));
        Assert.Equal("Modell-Reset", TimeFormat.ResetTitle(open));
        Assert.Equal("ohne Ablaufdatum", TimeFormat.ResetDetail(open, Now, Berlin));
    }

    [Fact]
    public void ResetMomentToday() =>
        Assert.Equal("heute 19:20", TimeFormat.ResetMoment(new DateTimeOffset(2026, 12, 12, 18, 20, 0, TimeSpan.Zero), Now, Berlin));

    [Fact]
    public void ResetMomentTomorrow() =>
        Assert.Equal("morgen 09:00", TimeFormat.ResetMoment(new DateTimeOffset(2026, 12, 13, 8, 0, 0, TimeSpan.Zero), Now, Berlin));

    [Fact]
    public void ResetMomentWeekday() =>
        Assert.Equal("Di. 10:00", TimeFormat.ResetMoment(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero), Now, Berlin));

    [Fact]
    public void ResetLine()
    {
        var limit = new UsageLimit(LimitKind.Session, null, 42, Now.AddMinutes(134));
        Assert.Equal("Reset in 2 Std. 14 Min. · heute 19:14", TimeFormat.ResetLine(limit, Now, Berlin));
        Assert.Equal("Startet mit der nächsten Nachricht", TimeFormat.ResetLine(limit with { ResetsAt = null }, Now, Berlin));
    }

    [Fact]
    public void MoneyGerman() => Assert.Equal("12,40 €", TimeFormat.Money(1240, "EUR"));

    [Fact]
    public void EffectivePercentDropsToZeroAfterReset()
    {
        var limit = new UsageLimit(LimitKind.Session, null, 80, Now.AddMinutes(-1));
        Assert.Equal(0, limit.EffectivePercent(Now));
    }

    [Fact]
    public void PaceIsComputedFromWindow()
    {
        // 5-Stunden-Fenster, noch 1 Stunde übrig → 80 % der Zeit vergangen.
        var limit = new UsageLimit(LimitKind.Session, null, 95, Now.AddHours(1));
        Assert.Equal(0.8, limit.ElapsedFraction(Now)!.Value, 3);
        Assert.True(limit.IsAheadOfPace(Now));
        Assert.False((limit with { Percent = 50 }).IsAheadOfPace(Now));
    }

    [Fact]
    public void ProjectionRunsOutOrLasts()
    {
        // 5 Stunden, 2 Stunden vorbei, 64 % verbraucht → 32 %/Std. → die restlichen 36 % reichen 67,5 Minuten.
        var session = new UsageLimit(LimitKind.Session, null, 64, Now.AddHours(3));
        var p = session.Projection(Now)!;
        Assert.True(p.RunsOut);
        Assert.Equal(Now.AddMinutes(67.5), p.RunsOutAt);
        Assert.Equal("Bei diesem Tempo leer in 1 Std. 8 Min.", TimeFormat.PaceLine(session, Now));

        // 30 % nach 2 Stunden → 15 %/Std. → reicht länger als die 3 Stunden bis zum Reset.
        Assert.Equal("Reicht bei diesem Tempo bis zum Reset", TimeFormat.PaceLine(session with { Percent = 30 }, Now));
        Assert.Equal("Reicht bei diesem Tempo bis zum Reset", TimeFormat.PaceLine(session with { Percent = 0 }, Now));

        // Woche: 1 Tag vorbei, 45 % → die restlichen 55 % reichen 29 Std. 20 Min.
        var weekly = new UsageLimit(LimitKind.Weekly, null, 45, Now.AddDays(6));
        Assert.Equal("Bei diesem Tempo leer in 1 T. 5 Std.", TimeFormat.PaceLine(weekly, Now));
    }

    [Fact]
    public void ProjectionNeedsEnoughData()
    {
        // Erst 10 Minuten im Fenster: zu früh für eine Prognose.
        Assert.Null(new UsageLimit(LimitKind.Session, null, 20, Now.AddMinutes(290)).Projection(Now));
        // Woche: erst 8 Stunden vorbei (unter 5 % von 7 Tagen).
        Assert.Null(new UsageLimit(LimitKind.Weekly, null, 20, Now.AddDays(7).AddHours(-8)).Projection(Now));
        // Schon voll, ohne Reset oder nach dem Reset: keine Prognose.
        Assert.Null(new UsageLimit(LimitKind.Session, null, 100, Now.AddHours(1)).Projection(Now));
        Assert.Null(new UsageLimit(LimitKind.Session, null, 50, null).Projection(Now));
        Assert.Null(new UsageLimit(LimitKind.Session, null, 50, Now.AddMinutes(-1)).Projection(Now));
        Assert.Null(TimeFormat.PaceLine(new UsageLimit(LimitKind.Session, null, 50, null), Now));
    }
}

[CollectionDefinition("Strings", DisableParallelization = true)]
public class StringsCollection { }
