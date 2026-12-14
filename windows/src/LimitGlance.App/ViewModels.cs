using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class LimitRowViewModel : Observable
{
    private string _title = "", _percentText = "", _resetText = "", _paceText = "", _spoken = "";
    private double _fraction, _pace = -1;
    private Brush _fill = Brushes.Teal;
    private bool _ahead;

    public string Title { get => _title; set => Set(ref _title, value); }
    public string PercentText { get => _percentText; set => Set(ref _percentText, value); }
    public string ResetText { get => _resetText; set => Set(ref _resetText, value); }
    public string PaceText { get => _paceText; set => Set(ref _paceText, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public double Pace { get => _pace; set => Set(ref _pace, value); }
    public Brush Fill { get => _fill; set => Set(ref _fill, value); }
    /// <summary>Läuft das Limit bei gleichem Tempo vor dem Reset voll? (Prognose in Warnfarbe)</summary>
    public bool IsAhead { get => _ahead; set => Set(ref _ahead, value); }
    public bool HasPace => _paceText.Length > 0;
    /// <summary>Der ganze Inhalt der Karte als ein Satz, für die Sprachausgabe (Narrator).</summary>
    public string SpokenText { get => _spoken; set => Set(ref _spoken, value); }

    public void Update(UsageLimit limit, string title, System.Windows.Media.Color accent, DateTimeOffset now)
    {
        var pct = limit.EffectivePercent(now);
        Title = title;
        PercentText = TimeFormat.Percent(pct);
        Fraction = pct / 100;
        Pace = limit.ElapsedFraction(now) ?? -1;
        ResetText = TimeFormat.ResetLine(limit, now);
        IsAhead = limit.Projection(now)?.RunsOut == true;
        if (Set(ref _paceText, TimeFormat.PaceLine(limit, now) ?? "", nameof(PaceText))) Raise(nameof(HasPace));
        SpokenText = string.Join(". ", new[] { $"{title}: {PercentText}", ResetText, PaceText }.Where(t => t.Length > 0));
        var color = Theme.ForSeverity(SeverityExtensions.ForPercent(pct), accent);
        if (Fill is not SolidColorBrush b || b.Color != color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Fill = brush;
        }
    }
}

/// <summary>Eine Zeile in der Karte "Verfügbare Resets".</summary>
public sealed class ResetRowViewModel : Observable
{
    private string _title = "", _detail = "", _countText = "";
    private Brush _accent = Brushes.Teal, _badge = Brushes.Transparent;
    private double _iconOpacity = 1;

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Detail { get => _detail; set => Set(ref _detail, value); }
    public string CountText { get => _countText; set => Set(ref _countText, value); }
    public Brush Accent { get => _accent; set => Set(ref _accent, value); }
    public Brush Badge { get => _badge; set => Set(ref _badge, value); }
    public double IconOpacity { get => _iconOpacity; set => Set(ref _iconOpacity, value); }

    public void Update(ResetCredit r, DateTimeOffset now)
    {
        Title = TimeFormat.ResetTitle(r);
        Detail = TimeFormat.ResetDetail(r, now);
        CountText = $"×{r.Count}";
        IconOpacity = r.UsableNow ? 1 : 0.55;
        var color = r.Kind switch
        {
            ResetKind.Session or ResetKind.Full => Theme.Session,
            ResetKind.Weekly => Theme.Weekly,
            _ => Theme.Model,
        };
        if (Accent is not SolidColorBrush b || b.Color != color)
        {
            var accent = new SolidColorBrush(color);
            accent.Freeze();
            Accent = accent;
            var badge = new SolidColorBrush(Color.FromArgb(0x30, color.R, color.G, color.B));
            badge.Freeze();
            Badge = badge;
        }
    }
}

/// <summary>Alles, was das Popup anzeigt. Wird jede Sekunde neu berechnet, damit die Countdowns laufen.</summary>
public sealed class FlyoutViewModel : Observable
{
    private string _organization = "", _updatedText = "", _errorText = "", _statusTitle = "", _statusBody = "", _extraText = "";
    private bool _signedIn, _hasSession, _hasWeekly, _hasModels, _hasExtra, _hasStatus, _hasError, _isRefreshing;
    private double _extraFraction;

    public LimitRowViewModel Session { get; } = new();
    public LimitRowViewModel Weekly { get; } = new();
    public ObservableCollection<LimitRowViewModel> Models { get; } = new();
    public ObservableCollection<ResetRowViewModel> Resets { get; } = new();
    private bool _hasResets;
    public bool HasResets { get => _hasResets; set => Set(ref _hasResets, value); }
    public string ResetsTitle => T("resets.title");
    public string RedeemText => T("resets.redeem");
    public string RedeemTip => T("resets.redeem.help");

    public string Organization { get => _organization; set => Set(ref _organization, value); }
    public string UpdatedText { get => _updatedText; set => Set(ref _updatedText, value); }
    public string ErrorText { get => _errorText; set => Set(ref _errorText, value); }
    public string StatusTitle { get => _statusTitle; set => Set(ref _statusTitle, value); }
    public string StatusBody { get => _statusBody; set => Set(ref _statusBody, value); }
    public string ExtraText { get => _extraText; set => Set(ref _extraText, value); }
    public double ExtraFraction { get => _extraFraction; set => Set(ref _extraFraction, value); }
    public bool SignedIn { get => _signedIn; set { if (Set(ref _signedIn, value)) Raise(nameof(SignedOut)); } }
    public bool SignedOut => !SignedIn;
    public bool HasSession { get => _hasSession; set => Set(ref _hasSession, value); }
    public bool HasWeekly { get => _hasWeekly; set => Set(ref _hasWeekly, value); }
    public bool HasModels { get => _hasModels; set => Set(ref _hasModels, value); }
    public bool HasExtra { get => _hasExtra; set => Set(ref _hasExtra, value); }
    public bool HasStatus { get => _hasStatus; set => Set(ref _hasStatus, value); }
    public bool HasError { get => _hasError; set => Set(ref _hasError, value); }
    public bool IsRefreshing { get => _isRefreshing; set => Set(ref _isRefreshing, value); }

    // Feste Texte für die Oberfläche
    public string AppName => T("app.name");
    public string Disclaimer => T("app.disclaimer");
    public string SignInText => T("action.signIn");
    public string TaglineText => T("app.tagline");
    public string ExtraTitle => T("extra.title");
    public string ModelsHeader => T("limit.models.header");
    public string RefreshTip => T("action.refresh");
    public string SettingsTip => T("action.settings");
    public string OpenUsageTip => T("action.openUsagePage");

    public void Update(Services.UsageService service)
    {
        var now = DateTimeOffset.UtcNow;
        var snap = service.Snapshot;
        SignedIn = service.IsSignedIn;
        IsRefreshing = service.IsRefreshing;
        Organization = snap?.OrganizationName ?? service.Credentials?.OrganizationName ?? "";

        HasSession = snap?.Session is not null;
        if (snap?.Session is { } s) Session.Update(s, T("limit.session"), Theme.Session, now);
        HasWeekly = snap?.Weekly is not null;
        if (snap?.Weekly is { } w) Weekly.Update(w, T("limit.weekly"), Theme.Weekly, now);

        var models = snap?.Models ?? Array.Empty<UsageLimit>();
        while (Models.Count > models.Count) Models.RemoveAt(Models.Count - 1);
        while (Models.Count < models.Count) Models.Add(new LimitRowViewModel());
        for (var i = 0; i < models.Count; i++)
            Models[i].Update(models[i], models[i].Name ?? "", Theme.Model, now);
        HasModels = models.Count > 0;

        var resets = snap?.Resets ?? Array.Empty<ResetCredit>();
        while (Resets.Count > resets.Count) Resets.RemoveAt(Resets.Count - 1);
        while (Resets.Count < resets.Count) Resets.Add(new ResetRowViewModel());
        for (var i = 0; i < resets.Count; i++) Resets[i].Update(resets[i], now);
        HasResets = SignedIn && resets.Count > 0;

        if (snap?.Extra is { Enabled: true } ex)
        {
            HasExtra = true;
            var used = TimeFormat.Money(ex.UsedMinor ?? 0, ex.Currency);
            ExtraText = ex.LimitMinor is { } lim
                ? T("extra.ofLimit", used, TimeFormat.Money(lim, ex.Currency))
                : T("extra.noLimit", used);
            ExtraFraction = (ex.Percent ?? 0) / 100;
        }
        else HasExtra = false;

        (HasStatus, StatusTitle, StatusBody) = snap?.Status switch
        {
            PlanStatus.NoWindowLimits => (true, T("status.noWindowLimits.title"), T("status.noWindowLimits.body")),
            PlanStatus.DashboardDisabled => (true, T("status.dashboardDisabled.title"), T("status.dashboardDisabled.body")),
            PlanStatus.NoData => (true, T("status.noData.title"), T("status.noData.body")),
            _ => (false, "", ""),
        };

        if (service.LastError is { } err && SignedIn)
        {
            HasError = true;
            ErrorText = snap is not null && !err.RequiresSignIn ? $"{err.UserMessage} {T("error.staleData")}." : err.UserMessage;
        }
        else HasError = false;

        UpdatedText = IsRefreshing ? T("updated.refreshing")
            : snap is null ? T("updated.never")
            : TimeFormat.UpdatedAgo(snap.FetchedAt, now);
    }

    public static string Tooltip(Services.UsageService service)
    {
        var now = DateTimeOffset.UtcNow;
        var snap = service.Snapshot;
        var lines = new List<string> { T("app.name") };
        if (!service.IsSignedIn) lines.Add(T("error.notSignedIn"));
        else if (snap is null) lines.Add(T("updated.never"));
        else
        {
            if (snap.Session is { } s)
                lines.Add($"{T("limit.session.short")}: {TimeFormat.Percent(s.EffectivePercent(now))}" +
                          (s.ResetsAt is { } r && r > now ? $" · {TimeFormat.Duration(r - now)}" : ""));
            if (snap.Weekly is { } w)
                lines.Add($"{T("limit.weekly.short")}: {TimeFormat.Percent(w.EffectivePercent(now))}" +
                          (w.ResetsAt is { } r2 && r2 > now ? $" · {TimeFormat.ResetMoment(r2, now)}" : ""));
            if (snap.Status != PlanStatus.Limits) lines.Add(snap.Status switch
            {
                PlanStatus.NoWindowLimits => T("status.noWindowLimits.title"),
                PlanStatus.DashboardDisabled => T("status.dashboardDisabled.title"),
                _ => T("status.noData.title"),
            });
        }
        if (service.LastError is { } e) lines.Add("⚠ " + e.UserMessage);
        var text = string.Join("\n", lines);
        return text.Length > 120 ? text[..120] : text;
    }
}
