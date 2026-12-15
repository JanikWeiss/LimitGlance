using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LimitGlance.App.Views;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App.Services;

/// <summary>
/// Erzeugt Vorschaubilder mit Beispieldaten (Popup, Szene mit Taskleiste, Symbole, Einstellungen).
/// Start: <c>LimitGlance.exe --render-screenshots &lt;Ordner&gt;</c>. Es wird nichts abgerufen und nichts gespeichert.
/// </summary>
public static class Screenshots
{
    private const double Dpi = 192; // wie ein Bildschirm mit 200 % Skalierung

    /// <summary>
    /// Setzt alle Symbol-Varianten auf echte Taskleisten-Symbole. Fängt Fehler wie den aus v0.2.0 ab, bei dem
    /// H.NotifyIcon das Bild nicht verarbeiten konnte und die App beim Start abstürzte.
    /// </summary>
    private static async Task TraySmokeTestAsync(UsageService service)
    {
        using var tray = new H.NotifyIcon.TaskbarIcon { ToolTipText = "LimitGlance Test" };
        tray.ForceCreate(enablesEfficiencyMode: false);
        foreach (var scenario in Enum.GetValues<DemoScenario>())
        {
            service.EnterDemo(scenario);
            foreach (var px in new[] { 16, 20, 24, 32, TrayIconRenderer.TrayPixelSize })
            {
                foreach (var style in new[] { "twoNumbers", "number", "bars" })
                    TrayIconRenderer.Apply(tray, TrayIconRenderer.Render(service.Snapshot, style, service.IsSignedIn, service.LastError is not null, px));
                TrayIconRenderer.Apply(tray, TrayIconRenderer.RenderWeekly(service.Snapshot, service.IsSignedIn, px));
            }
        }
        TrayIconRenderer.Apply(tray, TrayIconRenderer.Render(null, "twoNumbers", signedIn: false, hasError: false));
        await Task.Delay(1500); // Zeit für eventuelle asynchrone Fehler
        Console.WriteLine("Tray-Test ok");
    }

    /// <summary>
    /// Prüft den Abrufweg über den unsichtbaren Browser: Eine Anfrage ohne gültige Anmeldung muss eine echte
    /// Antwort von claude.ai liefern (z. B. 401/403), nicht hängen bleiben.
    /// </summary>
    private static async Task TransportSmokeTestAsync()
    {
        var transport = new WebViewTransport();
        var r = await transport.GetAsync(ClaudeWebClient.BaseUrl + "/api/organizations",
            new Credentials { SessionKey = "sk-ant-sid01-selftest" }, CancellationToken.None);
        Console.WriteLine($"Browser-Abruf: HTTP {r.Status}, {r.Body.Length} Zeichen");
        Log.Info($"Selbsttest Browser-Abruf: HTTP {r.Status}, {r.Body.Length} Zeichen");
        if (r.Status == 0) throw new InvalidOperationException("Browser-Abruf ohne Antwort: " + r.Body);
        await transport.ClearAsync();
    }

    /// <summary>
    /// Misst, wie schnell das Popup aufgeht und wie lange das Zeichnen der Taskleisten-Symbole dauert.
    /// Ergebnisse stehen in der Logdatei. Grobe Grenzen, damit ein deutlicher Rückschritt auffällt.
    /// </summary>
    private static async Task PerformanceTestAsync(UsageService service, string? liveShotDir = null)
    {
        service.EnterDemo(DemoScenario.Normal);
        FlyoutWindow.ForceBackdrop = true; // auf dem Testrechner sind Transparenzeffekte oft aus
        var flyout = new FlyoutWindow(service);
        var times = new List<double>();
        for (var i = 0; i < 6; i++)
        {
            flyout.ShowFlyout();
            await Task.Delay(400);
            times.Add(flyout.LastOpenMs);
            flyout.HideFlyout();
            await Task.Delay(150);
        }
        // Ein echtes Bildschirmfoto des Popups, so wie es auf dem Desktop erscheint (mit Acrylic, wenn Windows es kann).
        // Zeigt, ob der durchscheinende Hintergrund wirklich gezeichnet wird und nicht etwa schwarz bleibt.
        if (liveShotDir is not null)
        {
            flyout.ShowFlyout();
            await Task.Delay(800);
            SaveScreen(flyout, Path.Combine(liveShotDir, "windows-live-flyout.png"));
            Log.Info($"Popup-Hintergrund: {(flyout.HasBackdrop ? "Acrylic" : "einfarbig")} (Windows-Build {Environment.OSVersion.Version.Build})");
            flyout.HideFlyout();
        }
        flyout.Close();
        var warm = times.Skip(1).ToList();
        Log.Info($"Leistung: Popup erstes Öffnen {times[0]:F0} ms, danach im Schnitt {warm.Average():F0} ms (max {warm.Max():F0} ms)");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 50; i++)
        {
            TrayIconRenderer.ToIcon(TrayIconRenderer.Render(service.Snapshot, "twoNumbers", true, false, 24)).Dispose();
            TrayIconRenderer.ToIcon(TrayIconRenderer.RenderWeekly(service.Snapshot, true, 24)).Dispose();
        }
        var perIcon = watch.Elapsed.TotalMilliseconds / 100;
        Log.Info($"Leistung: Taskleisten-Symbol zeichnen {perIcon:F1} ms je Symbol");

        if (warm.Average() > 300) throw new InvalidOperationException($"Popup öffnet zu langsam ({warm.Average():F0} ms)");
        if (perIcon > 50) throw new InvalidOperationException($"Symbol zeichnen zu langsam ({perIcon:F1} ms)");
    }

    public static async Task RunAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        // Standardsprache der Vorschaubilder: Deutsch (mit --lang en auf Englisch)
        var args = Environment.GetCommandLineArgs();
        var langIndex = Array.IndexOf(args, "--lang");
        Strings.OverrideGerman(!(langIndex >= 0 && langIndex + 1 < args.Length && args[langIndex + 1] == "en"));
        var log = new List<string>();
        var service = new UsageService(new AppSettings());
        await TraySmokeTestAsync(service);
        await TransportSmokeTestAsync();
        await PerformanceTestAsync(service, dir);
        // Die gezeichneten Bilder haben keinen Desktop dahinter: dort den normalen, einfarbigen Hintergrund verwenden.
        FlyoutWindow.UseBackdrop = false;
        FlyoutWindow.ForceBackdrop = false;

        foreach (var dark in new[] { false, true })
        {
            var scheme = dark ? "dark" : "light";
            Theme.Apply(forceDark: dark);
            Theme.TaskbarDarkOverride = dark;

            foreach (var scenario in Enum.GetValues<DemoScenario>())
            {
                service.EnterDemo(scenario);
                var flyout = new FlyoutWindow(service);
                var image = await RenderWindowAsync(flyout);
                flyout.Close();
                Save(image, Path.Combine(dir, $"windows-flyout-{scenario.Id()}-{scheme}.png"), log);

                if (scenario is DemoScenario.Normal or DemoScenario.Critical)
                {
                    var tray = new[]
                    {
                        TrayIconRenderer.Render(service.Snapshot, "twoNumbers", service.IsSignedIn, service.LastError is not null),
                        TrayIconRenderer.RenderWeekly(service.Snapshot, service.IsSignedIn),
                    };
                    Save(RenderElement(Scene(image, tray, dark)), Path.Combine(dir, $"windows-scene-{scenario.Id()}-{scheme}.png"), log);
                }
            }

            // Beispiel mit eigenen Farben (blau/pink)
            Theme.ApplyColors(new ColorSettings { Session = "#3B82F6", Weekly = "#EC4899" });
            service.EnterDemo(DemoScenario.Normal);
            var customFlyout = new FlyoutWindow(service);
            var customImage = await RenderWindowAsync(customFlyout);
            customFlyout.Close();
            var customTray = new[]
            {
                TrayIconRenderer.Render(service.Snapshot, "twoNumbers", service.IsSignedIn, false),
                TrayIconRenderer.RenderWeekly(service.Snapshot, service.IsSignedIn),
            };
            Save(RenderElement(Scene(customImage, customTray, dark)), Path.Combine(dir, $"windows-scene-customColors-{scheme}.png"), log);
            Theme.ApplyColors(null);

            service.EnterDemo(DemoScenario.Normal);
            var settings = new SettingsWindow(service);
            Save(await RenderWindowAsync(settings), Path.Combine(dir, $"windows-settings-{scheme}.png"), log);
            settings.Close();

            var picker = new ColorPickerWindow(Strings.T("colors.session"), "#3B82F6");
            Save(await RenderWindowAsync(picker), Path.Combine(dir, $"windows-colorpicker-{scheme}.png"), log);
            picker.Close();

            Save(RenderElement(TrayStyles(service, dark)), Path.Combine(dir, $"windows-tray-styles-{scheme}.png"), log);
        }

        File.WriteAllLines(Path.Combine(dir, "windows-render.log"), log);
    }

    /// <summary>Echtes Bildschirmfoto der Fensterfläche (inklusive dem, was Windows dahinter zeichnet).</summary>
    private static void SaveScreen(Window w, string path)
    {
        var source = PresentationSource.FromVisual(w);
        var scale = source?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        var x = (int)Math.Round(w.Left * scale) - 24;
        var y = (int)Math.Round(w.Top * scale) - 24;
        var width = (int)Math.Round(w.ActualWidth * scale) + 48;
        var height = (int)Math.Round(w.ActualHeight * scale) + 48;
        using var bmp = new System.Drawing.Bitmap(width, height);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(width, height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    // MARK: Fenster unsichtbar (außerhalb des Bildschirms) zeigen und zeichnen

    private static async Task<BitmapSource> RenderWindowAsync(Window w)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = -20000;
        w.Top = -20000;
        w.ShowActivated = false;
        w.ShowInTaskbar = false;
        w.Show();
        // Layout, Bindungen und Hintergrund-Ladevorgänge abwarten
        for (var i = 0; i < 4; i++)
        {
            w.UpdateLayout();
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await Task.Delay(120);
        }
        var width = w.ActualWidth;
        var height = w.ActualHeight;
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(width * Dpi / 96), (int)Math.Ceiling(height * Dpi / 96),
            Dpi, Dpi, PixelFormats.Pbgra32);
        bmp.Render(w);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource RenderElement(FrameworkElement e)
    {
        var size = new Size(double.IsNaN(e.Width) ? 800 : e.Width, double.IsNaN(e.Height) ? 600 : e.Height);
        e.Measure(size);
        e.Arrange(new Rect(size));
        e.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Dpi / 96), (int)Math.Ceiling(size.Height * Dpi / 96),
            Dpi, Dpi, PixelFormats.Pbgra32);
        bmp.Render(e);
        bmp.Freeze();
        return bmp;
    }

    // MARK: Szene: Hintergrundbild, Taskleiste wie unter Windows 11, Popup darüber

    private static FrameworkElement Scene(BitmapSource flyout, ImageSource[] trayIcons, bool dark)
    {
        const double width = 900, taskbarHeight = 48, margin = 12;
        var flyoutW = flyout.PixelWidth * 96 / Dpi;
        var flyoutH = flyout.PixelHeight * 96 / Dpi;
        var height = Math.Max(620, flyoutH + taskbarHeight + 2 * margin + 30);

        var canvas = new Canvas
        {
            Width = width,
            Height = height,
            Background = new LinearGradientBrush(
                dark ? Color.FromRgb(0x0B, 0x1A, 0x3A) : Color.FromRgb(0x9C, 0xC4, 0xF2),
                dark ? Color.FromRgb(0x2C, 0x16, 0x45) : Color.FromRgb(0xE9, 0xD6, 0xF7), 35),
        };

        // Taskleiste
        var fg = new SolidColorBrush(dark ? Colors.White : Color.FromRgb(0x1B, 0x1B, 0x1B));
        var taskbar = new Border
        {
            Width = width,
            Height = taskbarHeight,
            Background = new SolidColorBrush(dark ? Color.FromArgb(0xEE, 0x1C, 0x1C, 0x1C) : Color.FromArgb(0xEE, 0xF3, 0xF3, 0xF3)),
            BorderBrush = new SolidColorBrush(dark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x20, 0, 0, 0)),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        Canvas.SetTop(taskbar, height - taskbarHeight);
        canvas.Children.Add(taskbar);

        var tray = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock Glyph(string g) => new()
        {
            Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 15,
            Foreground = fg, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        tray.Children.Add(Glyph("")); // ^ (ausgeblendete Symbole)
        foreach (var trayIcon in trayIcons)
        {
            var iconHost = new Border
            {
                Background = trayIcon == trayIcons[0]
                    ? new SolidColorBrush(dark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x18, 0, 0, 0))
                    : Brushes.Transparent,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 8, 8, 8),
                Margin = new Thickness(2, 0, 0, 0),
                Child = new Image { Source = trayIcon, Width = 16, Height = 16 },
            };
            RenderOptions.SetBitmapScalingMode(iconHost.Child, BitmapScalingMode.HighQuality);
            tray.Children.Add(iconHost);
        }
        tray.Children.Add(Glyph("")); // WLAN
        tray.Children.Add(Glyph("")); // Lautstärke
        tray.Children.Add(Glyph("")); // Akku
        var clock = new StackPanel { Margin = new Thickness(8, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        clock.Children.Add(new TextBlock { Text = "09:41", FontSize = 12, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Right, FontFamily = new FontFamily("Segoe UI") });
        clock.Children.Add(new TextBlock { Text = "12.12.2026", FontSize = 12, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Right, FontFamily = new FontFamily("Segoe UI") });
        tray.Children.Add(clock);
        tray.Measure(new Size(width, taskbarHeight));
        Canvas.SetLeft(tray, width - tray.DesiredSize.Width);
        Canvas.SetTop(tray, height - taskbarHeight + (taskbarHeight - tray.DesiredSize.Height) / 2);
        canvas.Children.Add(tray);

        // Startknopf-Andeutung in der Mitte
        var start = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(3),
            Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x8C, 0xF0), Color.FromRgb(0x4C, 0xC2, 0xFF), 45),
        };
        Canvas.SetLeft(start, width / 2 - 11);
        Canvas.SetTop(start, height - taskbarHeight + 13);
        canvas.Children.Add(start);

        // Popup
        var popup = new Border
        {
            Width = flyoutW,
            Height = flyoutH,
            CornerRadius = new CornerRadius(8),
            Background = new ImageBrush(flyout),
            Effect = new DropShadowEffect { BlurRadius = 32, ShadowDepth = 8, Direction = 270, Opacity = dark ? 0.6 : 0.28 },
        };
        Canvas.SetLeft(popup, width - flyoutW - margin);
        Canvas.SetTop(popup, height - taskbarHeight - margin - flyoutH);
        canvas.Children.Add(popup);
        return canvas;
    }

    // MARK: Alle Symbol-Varianten nebeneinander

    private static FrameworkElement TrayStyles(UsageService service, bool dark)
    {
        var grid = new StackPanel
        {
            Width = 440,
            Background = new SolidColorBrush(dark ? Color.FromRgb(0x1C, 0x1C, 0x1C) : Color.FromRgb(0xF3, 0xF3, 0xF3)),
        };
        var fg = new SolidColorBrush(dark ? Color.FromRgb(0xB4, 0xB4, 0xB4) : Color.FromRgb(0x5F, 0x5F, 0x5F));
        var rows = new (string Style, DemoScenario Scenario, string Label)[]
        {
            ("twoNumbers", DemoScenario.Normal, T("settings.trayStyle.twoNumbers") + " (normal)"),
            ("twoNumbers", DemoScenario.Critical, T("settings.trayStyle.twoNumbers") + " (kritisch)"),
            ("bars", DemoScenario.Normal, T("settings.trayStyle.bars") + " (normal)"),
            ("number", DemoScenario.Normal, T("settings.trayStyle.number") + " (normal)"),
            ("bars", DemoScenario.Critical, T("settings.trayStyle.bars") + " (kritisch)"),
            ("number", DemoScenario.Critical, T("settings.trayStyle.number") + " (kritisch)"),
            ("bars", DemoScenario.StaleError, T("settings.trayStyle.bars") + " (Verbindungsfehler)"),
            ("bars", DemoScenario.SignedOut, T("action.signIn")),
        };
        foreach (var (style, scenario, label) in rows)
        {
            service.EnterDemo(scenario);
            var icon = TrayIconRenderer.Render(service.Snapshot, style, service.IsSignedIn, service.LastError is not null);
            var row = new DockPanel { Margin = new Thickness(14, 6, 14, 6), Height = 32 };
            var images = new StackPanel { Orientation = Orientation.Horizontal };
            // Originalgröße (16 Punkte) und vergrößert (32 Punkte)
            var icons = style == "twoNumbers"
                ? new[] { icon, TrayIconRenderer.RenderWeekly(service.Snapshot, service.IsSignedIn) }
                : new[] { icon };
            foreach (var i in icons)
                images.Children.Add(new Image { Source = i, Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            images.Children.Add(new Border { Width = 8 });
            foreach (var i in icons)
                images.Children.Add(new Image { Source = i, Width = 32, Height = 32, Margin = new Thickness(2, 0, 0, 0) });
            DockPanel.SetDock(images, Dock.Right);
            row.Children.Add(images);
            row.Children.Add(new TextBlock { Text = label, Foreground = fg, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Segoe UI") });
            grid.Children.Add(row);
        }
        grid.Measure(new Size(440, double.PositiveInfinity));
        grid.Height = grid.DesiredSize.Height + 8;
        return grid;
    }

    private static void Save(BitmapSource image, string path, List<string> log)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(image));
        using var fs = File.Create(path);
        enc.Save(fs);
        log.Add($"{Path.GetFileName(path)} {image.PixelWidth}x{image.PixelHeight}");
    }
}
