using Microsoft.Web.WebView2.Core;

namespace LimitGlance.App.Services;

/// <summary>Gemeinsamer Datenordner für das Anmeldefenster (Edge WebView2) unter %LOCALAPPDATA%\LimitGlance\WebView2.</summary>
public static class WebViewEnvironment
{
    public static async Task<CoreWebView2Environment> CreateAsync() =>
        await CoreWebView2Environment.CreateAsync(null, Storage.WebViewFolder);
}
