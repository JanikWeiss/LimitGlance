using System.Globalization;

namespace LimitGlance.Core;

/// <summary>Formatiert Restzeiten und Reset-Zeitpunkte für die Anzeige.</summary>
public static class TimeFormat
{
    /// <summary>"2 Std. 14 Min." bzw. "3 T. 4 Std." – immer höchstens zwei Einheiten.</summary>
    public static string Duration(TimeSpan span)
    {
        if (span < TimeSpan.FromMinutes(1)) return Strings.T("unit.lessThanMinute");
        // Aufrunden auf ganze Minuten, damit "0 Min." nie erscheint und der Wert zum Reset passt.
        var totalMinutes = (long)Math.Ceiling(span.TotalMinutes);
        var days = totalMinutes / (24 * 60);
        var hours = totalMinutes % (24 * 60) / 60;
        var minutes = totalMinutes % 60;
        if (days > 0)
            return hours > 0
                ? $"{Strings.T("unit.days", days)} {Strings.T("unit.hours", hours)}"
                : Strings.T("unit.days", days);
        if (hours > 0)
            return minutes > 0
                ? $"{Strings.T("unit.hours", hours)} {Strings.T("unit.minutes", minutes)}"
                : Strings.T("unit.hours", hours);
        return Strings.T("unit.minutes", minutes);
    }

    /// <summary>"18:20", "morgen 09:00" oder "Mo. 09:00" in der lokalen Zeitzone.</summary>
    public static string ResetMoment(DateTimeOffset reset, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var r = TimeZoneInfo.ConvertTime(reset, zone);
        var n = TimeZoneInfo.ConvertTime(now, zone);
        var culture = Strings.Culture;
        var time = r.ToString(Strings.IsGerman ? "HH:mm" : culture.DateTimeFormat.ShortTimePattern, culture);
        var dayDiff = (r.Date - n.Date).Days;
        if (dayDiff <= 0) return Strings.T("reset.today", time);
        if (dayDiff == 1) return Strings.T("reset.tomorrow", time);
        var weekday = culture.DateTimeFormat.GetAbbreviatedDayName(r.DayOfWeek);
        if (Strings.IsGerman && !weekday.EndsWith('.')) weekday += ".";
        return $"{weekday} {time}";
    }

    /// <summary>Innerhalb einer Woche wie <see cref="ResetMoment"/> ("Mo. 09:00"), sonst als Datum ("09.03.2027").</summary>
    public static string ExpiryMoment(DateTimeOffset date, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var d = TimeZoneInfo.ConvertTime(date, zone);
        var n = TimeZoneInfo.ConvertTime(now, zone);
        if ((d.Date - n.Date).Days < 7) return ResetMoment(date, now, zone);
        return Strings.IsGerman
            ? d.ToString("dd.MM.yyyy", Strings.Culture)
            : d.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    /// <summary>"Voller Reset", "Fable-Reset", …</summary>
    public static string ResetTitle(ResetCredit r) => r.Kind switch
    {
        ResetKind.Session => Strings.T("resets.kind.session"),
        ResetKind.Weekly => Strings.T("resets.kind.weekly"),
        ResetKind.Full => Strings.T("resets.kind.full"),
        ResetKind.Model => r.ModelName is { } m ? Strings.T("resets.kind.model", m) : Strings.T("resets.kind.modelGeneric"),
        _ => Strings.T("resets.kind.other"),
    };

    /// <summary>"läuft ab Mo. 09:00 · gerade nicht einlösbar"</summary>
    public static string ResetDetail(ResetCredit r, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        var parts = new List<string>
        {
            r.ExpiresAt is { } e ? Strings.T("resets.expires", ExpiryMoment(e, now, zone)) : Strings.T("resets.noExpiry"),
        };
        if (!r.UsableNow) parts.Add(Strings.T("resets.notNow"));
        return string.Join(" · ", parts);
    }

    /// <summary>Komplette Reset-Zeile, z. B. "Reset in 2 Std. 14 Min. · heute 18:20".</summary>
    public static string ResetLine(UsageLimit limit, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        if (limit.ResetsAt is not { } reset) return Strings.T("reset.notStarted");
        if (reset <= now) return Strings.T("reset.now");
        return $"{Strings.T("reset.in", Duration(reset - now))} · {ResetMoment(reset, now, zone)}";
    }

    /// <summary>"Bei diesem Tempo leer in 1 Std. 20 Min." oder "Reicht bei diesem Tempo bis zum Reset"; null, wenn noch keine Prognose möglich ist.</summary>
    public static string? PaceLine(UsageLimit limit, DateTimeOffset now) => limit.Projection(now) switch
    {
        { RunsOut: true, RunsOutAt: { } at } => Strings.T("pace.runsOut", Duration(at - now)),
        { RunsOut: false } => Strings.T("pace.lasts"),
        _ => null,
    };

    public static string UpdatedAgo(DateTimeOffset fetchedAt, DateTimeOffset now)
    {
        var age = now - fetchedAt;
        return age < TimeSpan.FromMinutes(1)
            ? Strings.T("updated.justNow")
            : Strings.T("updated.ago", Duration(age));
    }

    public static string Money(double minorUnits, string currency)
    {
        var culture = Strings.Culture;
        var value = (decimal)minorUnits / 100m;
        try
        {
            var nfi = (NumberFormatInfo)culture.NumberFormat.Clone();
            nfi.CurrencySymbol = currency switch
            {
                "EUR" => "€",
                "USD" => "$",
                "GBP" => "£",
                _ => currency,
            };
            return value.ToString("C2", nfi);
        }
        catch
        {
            return $"{value:0.00} {currency}";
        }
    }

    public static string Percent(double percent) =>
        Math.Round(percent, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " %";
}
