namespace LimitGlance.Core;

/// <summary>
/// Ausweichweg, falls Cloudflare direkte Anfragen blockiert: Die Anfrage wird dann
/// in einem unsichtbaren Browserfenster (WebView2) gestellt, das wie ein normaler Browser aussieht.
/// </summary>
public interface IBrowserFetcher
{
    Task<(int Status, string Body)> FetchAsync(string url, CancellationToken ct);
}
