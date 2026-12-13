using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LimitGlance.Core;

namespace LimitGlance.App.Services;

/// <summary>Zeichnet das Symbol unten rechts in der Taskleiste: zwei Balken oder die Prozentzahl.</summary>
public static class TrayIconRenderer
{
    private const int Size = 32;

    public static ImageSource Render(UsageSnapshot? snap, string style, bool signedIn, bool hasError)
    {
        var now = DateTimeOffset.UtcNow;
        var dark = Theme.TaskbarIsDark;
        var fg = dark ? Colors.White : Color.FromRgb(0x1B, 0x1B, 0x1B);
        var track = dark ? Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x40, 0x00, 0x00, 0x00);

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (!signedIn || snap is null || snap.Status != PlanStatus.Limits)
            {
                DrawRings(dc, fg, track);
            }
            else if (style is "number" or "twoNumbers")
            {
                // "number": 5 Std. (sonst Woche). "twoNumbers": dieses Symbol zeigt 5 Std., ein zweites die Woche.
                var limit = snap.Session ?? snap.Weekly;
                DrawNumber(dc, limit, limit == snap.Session ? Theme.Session : Theme.Weekly, now, fg, track);
            }
            else
            {
                var s = snap.Session?.EffectivePercent(now);
                var w = snap.Weekly?.EffectivePercent(now);
                DrawBar(dc, new Rect(1, 4, Size - 2, 11), (s ?? 0) / 100,
                    Theme.ForSeverity(SeverityExtensions.ForPercent(s ?? 0), Theme.Session), track);
                DrawBar(dc, new Rect(1, 18, Size - 2, 11), (w ?? 0) / 100,
                    Theme.ForSeverity(SeverityExtensions.ForPercent(w ?? 0), Theme.Weekly), track);
            }

            if (hasError)
            {
                // kleiner Punkt oben rechts: Werte sind evtl. nicht aktuell
                dc.DrawEllipse(new SolidColorBrush(Theme.Warning), new Pen(new SolidColorBrush(dark ? Colors.Black : Colors.White), 1.5),
                    new Point(Size - 5, 5), 4.5, 4.5);
            }
        }

        var bmp = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Zweites Symbol bei "twoNumbers": die Woche als Zahl mit lila Balken.</summary>
    public static ImageSource RenderWeekly(UsageSnapshot? snap, bool signedIn)
    {
        var now = DateTimeOffset.UtcNow;
        var dark = Theme.TaskbarIsDark;
        var fg = dark ? Colors.White : Color.FromRgb(0x1B, 0x1B, 0x1B);
        var track = dark ? Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x40, 0x00, 0x00, 0x00);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (!signedIn || snap?.Weekly is not { } w) DrawRings(dc, fg, track);
            else DrawNumber(dc, w, Theme.Weekly, now, fg, track);
        }
        var bmp = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Große Prozentzahl, darunter ein Balken in der Farbe des Limits (türkis = 5 Std., lila = Woche).</summary>
    private static void DrawNumber(DrawingContext dc, UsageLimit? limit, Color accent, DateTimeOffset now, Color fg, Color track)
    {
        var pct = limit?.EffectivePercent(now) ?? 0;
        var color = Theme.ForSeverity(SeverityExtensions.ForPercent(pct), accent);
        var text = Math.Round(pct).ToString("0", CultureInfo.InvariantCulture);
        var fontSize = text.Length >= 3 ? 15 : 21;
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed),
            fontSize, new SolidColorBrush(fg), 1.0);
        dc.DrawText(ft, new Point((Size - ft.Width) / 2, (Size - 8 - ft.Height) / 2 + 1));
        DrawBar(dc, new Rect(2, Size - 7, Size - 4, 6), pct / 100, color, track);
    }

    private static void DrawBar(DrawingContext dc, Rect rect, double fraction, Color fill, Color track)
    {
        var r = rect.Height / 2.5;
        dc.DrawRoundedRectangle(new SolidColorBrush(track), null, rect, r, r);
        fraction = Math.Clamp(fraction, 0, 1);
        if (fraction <= 0) return;
        var w = Math.Max(rect.Height, rect.Width * fraction);
        dc.DrawRoundedRectangle(new SolidColorBrush(fill), null, new Rect(rect.X, rect.Y, w, rect.Height), r, r);
    }

    private static void DrawRings(DrawingContext dc, Color fg, Color track)
    {
        var c = new Point(Size / 2.0, Size / 2.0);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Theme.Session), 3.5), c, 12.5, 12.5);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Theme.Weekly), 3.5), c, 7, 7);
        dc.DrawEllipse(new SolidColorBrush(fg), null, c, 2.5, 2.5);
    }
}
