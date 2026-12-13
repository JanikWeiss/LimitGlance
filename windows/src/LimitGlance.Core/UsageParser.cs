using System.Text.Json;

namespace LimitGlance.Core;

/// <summary>
/// Übersetzt die Antworten von claude.ai in ein <see cref="UsageSnapshot"/>.
/// Die Regeln sind in docs/API.md beschrieben und werden mit den Dateien in fixtures/ getestet.
/// Die Swift-Version (apple/LimitGlanceKit/.../UsageParser.swift) folgt exakt denselben Regeln.
/// </summary>
public static class UsageParser
{
    public static UsageSnapshot ParseUsage(string json, DateTimeOffset fetchedAt, ExtraUsage? fallbackExtra = null)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new FormatException("Usage response is not a JSON object");

        var limits = root.TryGetProperty("limits", out var l) && l.ValueKind == JsonValueKind.Array
            ? l.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList()
            : new List<JsonElement>();

        // 1) 5-Stunden-Fenster: Feld five_hour, sonst Eintrag kind == "session" in limits[].
        var session = ReadWindow(root, "five_hour", LimitKind.Session, null)
                      ?? ReadLimitEntry(limits, "session", LimitKind.Session);

        // 2) Woche: Feld seven_day, sonst kind == "weekly_all".
        var weekly = ReadWindow(root, "seven_day", LimitKind.Weekly, null)
                     ?? ReadLimitEntry(limits, "weekly_all", LimitKind.Weekly);

        // 3) Modell-Wochenlimits: alte Einzelfelder zuerst, dann limits[] mit scope.model.
        var models = new List<UsageLimit>();
        foreach (var (field, name) in new[] { ("seven_day_opus", "Opus"), ("seven_day_sonnet", "Sonnet") })
        {
            var m = ReadWindow(root, field, LimitKind.ModelWeekly, name);
            // utilization 0 ohne Reset bedeutet bei diesen Feldern "keine Daten".
            if (m is not null && !(m.Percent == 0 && m.ResetsAt is null)) models.Add(m);
        }
        foreach (var entry in limits)
        {
            if (GetString(entry, "kind") is { } kind && kind != "weekly_scoped") continue;
            if (!entry.TryGetProperty("scope", out var scope) || scope.ValueKind != JsonValueKind.Object) continue;
            if (!scope.TryGetProperty("model", out var model) || model.ValueKind != JsonValueKind.Object) continue;
            var name = GetString(model, "display_name");
            var percent = GetDouble(entry, "percent");
            if (string.IsNullOrWhiteSpace(name) || percent is null) continue;
            if (models.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
            models.Add(new UsageLimit(LimitKind.ModelWeekly, name, percent.Value, IsoDate.Parse(GetString(entry, "resets_at"))));
        }

        // 4) Zusatznutzung / Ausgabenlimit.
        ExtraUsage? extra = null;
        if (root.TryGetProperty("extra_usage", out var ex) && ex.ValueKind == JsonValueKind.Object)
            extra = ParseExtra(ex);
        extra ??= fallbackExtra is { Enabled: true } ? fallbackExtra : null;

        // 5) Status bestimmen.
        bool? dashboard = root.TryGetProperty("member_dashboard_available", out var d) && d.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? d.GetBoolean() : null;
        PlanStatus status;
        if (session is not null || weekly is not null || models.Count > 0) status = PlanStatus.Limits;
        else if (extra is { Enabled: true }) status = PlanStatus.NoWindowLimits;
        else if (dashboard == false) status = PlanStatus.DashboardDisabled;
        else status = PlanStatus.NoData;

        return new UsageSnapshot(fetchedAt, status, session, weekly, models, extra);
    }

    /// <summary>Liest ein Objekt mit Zusatznutzung (aus extra_usage oder /overage_spend_limit).</summary>
    public static ExtraUsage? ParseExtra(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var currency = (GetString(e, "currency") ?? GetString(e, "spend_limit_currency") ?? "USD").ToUpperInvariant();
        var limit = GetDouble(e, "monthly_limit") ?? GetDouble(e, "monthly_credit_limit") ?? GetDouble(e, "spend_limit_amount_cents");
        if (limit is <= 0) limit = null;
        var used = GetDouble(e, "used_credits") ?? GetDouble(e, "balance_cents");
        bool enabled = GetBool(e, "is_enabled") ?? limit is > 0;
        if (!enabled) return null;
        return new ExtraUsage(true, used, limit, currency, GetBool(e, "out_of_credits") ?? false);
    }

    public static ExtraUsage? ParseExtra(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return ParseExtra(doc.RootElement);
    }

    public static IReadOnlyList<Organization> ParseOrganizations(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<Organization>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
        foreach (var o in doc.RootElement.EnumerateArray())
        {
            var uuid = GetString(o, "uuid");
            if (!IsSafeId(uuid)) continue; // landet später im URL-Pfad
            var caps = o.TryGetProperty("capabilities", out var c) && c.ValueKind == JsonValueKind.Array
                ? c.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
                : new List<string>();
            result.Add(new Organization(uuid, GetString(o, "name") ?? uuid, caps));
        }
        return result;
    }

    /// <summary>
    /// Organisations-IDs werden in die Adresse eingesetzt. Nur Buchstaben, Ziffern und Bindestriche
    /// zulassen, damit eine manipulierte ID (z. B. mit "/", "?" oder "..") keine andere Adresse bilden kann.
    /// </summary>
    public static bool IsSafeId(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static UsageLimit? ReadWindow(JsonElement root, string field, LimitKind kind, string? name)
    {
        if (!root.TryGetProperty(field, out var w) || w.ValueKind != JsonValueKind.Object) return null;
        var util = GetDouble(w, "utilization");
        if (util is null) return null;
        return new UsageLimit(kind, name, util.Value, IsoDate.Parse(GetString(w, "resets_at")));
    }

    private static UsageLimit? ReadLimitEntry(List<JsonElement> limits, string kind, LimitKind target)
    {
        foreach (var e in limits)
        {
            if (GetString(e, "kind") != kind) continue;
            if (e.TryGetProperty("scope", out var s) && s.ValueKind == JsonValueKind.Object) continue;
            var percent = GetDouble(e, "percent");
            if (percent is null) continue;
            return new UsageLimit(target, null, percent.Value, IsoDate.Parse(GetString(e, "resets_at")));
        }
        return null;
    }

    private static string? GetString(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? GetDouble(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetDouble(),
            JsonValueKind.String when double.TryParse(v.GetString(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var d) => d,
            _ => null,
        };
    }

    private static bool? GetBool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
}
