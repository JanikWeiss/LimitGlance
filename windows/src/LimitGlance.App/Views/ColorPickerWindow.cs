using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using LimitGlance.Core;
using static LimitGlance.Core.Strings;

namespace LimitGlance.App.Views;

/// <summary>
/// Kleines Fenster zur freien Farbwahl: Farbrad (Farbton rundherum, Sättigung nach außen),
/// Helligkeitsleiste darunter und ein Feld für den Hex-Code. Ergebnis in <see cref="SelectedHex"/>.
/// WPF hat (anders als SwiftUI auf dem Mac) keinen eingebauten Farbwähler, deshalb selbst gebaut.
/// </summary>
public sealed class ColorPickerWindow : Window
{
    private const double WheelSize = 200;
    private const double MarkerSize = 16;

    private double _h, _s, _v;
    private bool _syncingText;
    private readonly string _original;

    private readonly Canvas _wheel;
    private readonly Ellipse _shade;
    private readonly Ellipse _wheelMarker;
    private readonly Border _bar;
    private readonly LinearGradientBrush _barBrush;
    private readonly Canvas _barCanvas;
    private readonly Ellipse _barMarker;
    private readonly Border _newPreview;
    private readonly TextBox _hexBox;
    private readonly TextBlock _hexError;
    private readonly Button _applyButton;

    /// <summary>Die gewählte Farbe als "#RRGGBB", oder null, wenn abgebrochen.</summary>
    public string? SelectedHex { get; private set; }

    public ColorPickerWindow(string roleName, string currentHex)
    {
        _original = ColorSettings.NormalizeHex(currentHex) ?? ColorSettings.DefaultSession;
        var (r0, g0, b0) = ColorSettings.Rgb(_original)!.Value;
        (_h, _s, _v) = ColorSettings.ToHsv(r0, g0, b0);

        Title = T("colors.picker.title", roleName);
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBrush");
        SetResourceReference(ForegroundProperty, "TextBrush");
        SetResourceReference(FontFamilyProperty, "UiFont");
        SourceInitialized += (_, _) => Native.StyleWindow(this, rounded: false);

        // Farbrad
        _wheel = new Canvas
        {
            Width = WheelSize, Height = WheelSize, Focusable = true, Cursor = Cursors.Cross,
            Background = Brushes.Transparent, FocusVisualStyle = null,
        };
        AutomationProperties.SetName(_wheel, T("colors.picker.wheel"));
        _wheel.Children.Add(new Ellipse { Width = WheelSize, Height = WheelSize, Fill = new ImageBrush(WheelBitmap.Value) });
        _shade = new Ellipse { Width = WheelSize, Height = WheelSize, Fill = Brushes.Black, IsHitTestVisible = false };
        _wheel.Children.Add(_shade);
        _wheelMarker = Marker();
        _wheel.Children.Add(_wheelMarker);
        _wheel.MouseLeftButtonDown += (_, e) => { _wheel.Focus(); _wheel.CaptureMouse(); WheelPick(e.GetPosition(_wheel)); };
        _wheel.MouseMove += (_, e) => { if (_wheel.IsMouseCaptured) WheelPick(e.GetPosition(_wheel)); };
        _wheel.MouseLeftButtonUp += (_, _) => _wheel.ReleaseMouseCapture();
        _wheel.KeyDown += WheelKey;
        var wheelFocus = new Border
        {
            Child = _wheel, Padding = new Thickness(3), CornerRadius = new CornerRadius(WheelSize / 2 + 3),
            BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent,
        };
        _wheel.GotKeyboardFocus += (_, _) => { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) wheelFocus.SetResourceReference(Border.BorderBrushProperty, "TextBrush"); };
        _wheel.LostKeyboardFocus += (_, _) => wheelFocus.BorderBrush = Brushes.Transparent;

        // Helligkeit
        _barBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        _barBrush.GradientStops.Add(new GradientStop(Colors.Black, 0));
        _barBrush.GradientStops.Add(new GradientStop(Colors.White, 1));
        _barCanvas = new Canvas { Height = 14, Width = WheelSize, Background = Brushes.Transparent };
        _barMarker = Marker();
        _barCanvas.Children.Add(_barMarker);
        _bar = new Border
        {
            Width = WheelSize, Height = 14, CornerRadius = new CornerRadius(7), Background = _barBrush,
            Child = _barCanvas, Focusable = true, Cursor = Cursors.Hand, Margin = new Thickness(3, 14, 3, 0),
            BorderThickness = new Thickness(1), FocusVisualStyle = null,
        };
        _bar.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        AutomationProperties.SetName(_bar, T("colors.picker.brightness"));
        _bar.ToolTip = T("colors.picker.brightness");
        _bar.MouseLeftButtonDown += (_, e) => { _bar.Focus(); _bar.CaptureMouse(); BarPick(e.GetPosition(_barCanvas)); };
        _bar.MouseMove += (_, e) => { if (_bar.IsMouseCaptured) BarPick(e.GetPosition(_barCanvas)); };
        _bar.MouseLeftButtonUp += (_, _) => _bar.ReleaseMouseCapture();
        _bar.KeyDown += BarKey;
        _bar.GotKeyboardFocus += (_, _) => { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) _bar.SetResourceReference(Border.BorderBrushProperty, "TextBrush"); };
        _bar.LostKeyboardFocus += (_, _) => _bar.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var left = new StackPanel();
        left.Children.Add(wheelFocus);
        left.Children.Add(_bar);

        // Rechte Seite: Vorschau vorher/neu, Hex-Feld
        var oldPreview = new Border
        {
            Height = 44, CornerRadius = new CornerRadius(8, 8, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(r0, g0, b0)), ToolTip = $"{T("colors.picker.before")}: {_original}",
            Cursor = Cursors.Hand,
        };
        oldPreview.MouseLeftButtonUp += (_, _) => SetFromHex(_original, updateText: true);
        _newPreview = new Border { Height = 44, CornerRadius = new CornerRadius(0, 0, 8, 8) };
        var previews = new StackPanel { Width = 150 };
        previews.Children.Add(Caption(T("colors.picker.before")));
        var previewStack = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 4) };
        previewStack.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        var inner = new StackPanel();
        inner.Children.Add(oldPreview);
        inner.Children.Add(_newPreview);
        previewStack.Child = inner;
        previews.Children.Add(previewStack);
        previews.Children.Add(Caption(T("colors.picker.after")));

        var hexLabel = Caption(T("colors.picker.hex"));
        hexLabel.Margin = new Thickness(0, 18, 0, 4);
        _hexBox = new TextBox
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 14, Padding = new Thickness(6, 5, 6, 5),
            MaxLength = 9, ToolTip = T("colors.picker.hexHint"), CharacterCasing = CharacterCasing.Upper,
        };
        _hexBox.SetResourceReference(BackgroundProperty, "CardBrush");
        _hexBox.SetResourceReference(ForegroundProperty, "TextBrush");
        _hexBox.SetResourceReference(BorderBrushProperty, "CardBorderBrush");
        _hexBox.SetResourceReference(TextBox.CaretBrushProperty, "TextBrush");
        AutomationProperties.SetName(_hexBox, T("colors.picker.hex"));
        _hexBox.TextChanged += (_, _) => HexTyped();
        _hexBox.LostKeyboardFocus += (_, _) => { if (ColorSettings.NormalizeHex(_hexBox.Text) is { } hex) SetFromHex(hex, updateText: true); };
        _hexBox.GotKeyboardFocus += (_, _) => _hexBox.SelectAll();
        _hexError = new TextBlock
        {
            Text = T("colors.picker.hexInvalid"), FontSize = 11, TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x4B, 0x4B)), Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 4, 0, 0), MaxWidth = 150,
        };

        var right = new StackPanel { Margin = new Thickness(22, 3, 0, 0), Width = 150 };
        right.Children.Add(previews);
        right.Children.Add(hexLabel);
        right.Children.Add(_hexBox);
        right.Children.Add(_hexError);

        var body = new StackPanel { Orientation = Orientation.Horizontal };
        body.Children.Add(left);
        body.Children.Add(right);

        // Knöpfe
        _applyButton = new Button { Content = T("colors.picker.apply"), IsDefault = true, MinWidth = 110 };
        _applyButton.SetResourceReference(StyleProperty, "AccentButton");
        _applyButton.Click += (_, _) => Apply();
        var cancel = new Button { Content = T("colors.picker.cancel"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 8, 12, 8), FontSize = 13 };
        cancel.SetResourceReference(StyleProperty, "LinkButton");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(_applyButton);

        var root = new StackPanel { Margin = new Thickness(22, 20, 22, 18) };
        root.Children.Add(body);
        root.Children.Add(buttons);
        Content = root;

        Refresh(updateText: true);
        Loaded += (_, _) => _wheel.Focus();
    }

    private static TextBlock Caption(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 12 };
        t.SetResourceReference(TextBlock.ForegroundProperty, "SubtleTextBrush");
        return t;
    }

    private static Ellipse Marker()
    {
        var e = new Ellipse
        {
            Width = MarkerSize, Height = MarkerSize, Stroke = Brushes.White, StrokeThickness = 2.5, IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 0.6 },
        };
        return e;
    }

    // MARK: Eingaben

    private void WheelPick(Point p)
    {
        var r = WheelSize / 2;
        var dx = p.X - r;
        var dy = r - p.Y;
        _h = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
        _s = Math.Min(1, Math.Sqrt(dx * dx + dy * dy) / r);
        // Wer im dunklen Rad tippt, will meistens eine sichtbare Farbe: Helligkeit dann anheben.
        if (_v < 0.15) _v = 1;
        Refresh(updateText: true);
    }

    private void BarPick(Point p)
    {
        _v = Math.Clamp(p.X / WheelSize, 0, 1);
        Refresh(updateText: true);
    }

    private void WheelKey(object sender, KeyEventArgs e)
    {
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 2;
        switch (e.Key)
        {
            case Key.Left: _h = (_h + step + 360) % 360; break;
            case Key.Right: _h = (_h - step + 360) % 360; break;
            case Key.Up: _s = Math.Min(1, _s + step / 100.0); break;
            case Key.Down: _s = Math.Max(0, _s - step / 100.0); break;
            default: return;
        }
        e.Handled = true;
        Refresh(updateText: true);
    }

    private void BarKey(object sender, KeyEventArgs e)
    {
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.1 : 0.02;
        switch (e.Key)
        {
            case Key.Left or Key.Down: _v = Math.Max(0, _v - step); break;
            case Key.Right or Key.Up: _v = Math.Min(1, _v + step); break;
            case Key.Home: _v = 0; break;
            case Key.End: _v = 1; break;
            default: return;
        }
        e.Handled = true;
        Refresh(updateText: true);
    }

    private void HexTyped()
    {
        if (_syncingText) return;
        var digits = _hexBox.Text.Trim().TrimStart('#').Replace(" ", "");
        var hex = ColorSettings.NormalizeHex(_hexBox.Text);
        // Dreistellige Codes ("#abc") erst beim Verlassen des Felds übernehmen, sonst springt die Farbe beim Tippen.
        if (hex is not null && digits.Length == 6) SetFromHex(hex, updateText: false);
        var bad = digits.Any(c => !Uri.IsHexDigit(c)) || (digits.Length >= 6 && hex is null);
        _hexError.Visibility = bad ? Visibility.Visible : Visibility.Collapsed;
        _applyButton.IsEnabled = !bad;
    }

    private void SetFromHex(string hex, bool updateText)
    {
        var (r, g, b) = ColorSettings.Rgb(hex)!.Value;
        var (h, s, v) = ColorSettings.ToHsv(r, g, b);
        // Bei Grau gibt es keinen Farbton: den bisherigen behalten, damit das Rad nicht nach Rot springt.
        if (s > 0) _h = h;
        _s = s;
        _v = v;
        Refresh(updateText);
    }

    private void Apply()
    {
        var typed = ColorSettings.NormalizeHex(_hexBox.Text);
        SelectedHex = typed ?? CurrentHex;
        DialogResult = true;
    }

    // MARK: Anzeige

    private string CurrentHex
    {
        get
        {
            var (r, g, b) = ColorSettings.FromHsv(_h, _s, _v);
            return ColorSettings.Hex(r, g, b);
        }
    }

    private void Refresh(bool updateText)
    {
        var (r, g, b) = ColorSettings.FromHsv(_h, _s, _v);
        var color = Color.FromRgb(r, g, b);
        _newPreview.Background = new SolidColorBrush(color);
        _newPreview.ToolTip = $"{T("colors.picker.after")}: {ColorSettings.Hex(r, g, b)}";
        _shade.Opacity = 1 - _v;

        var radius = WheelSize / 2;
        var angle = _h * Math.PI / 180;
        Canvas.SetLeft(_wheelMarker, radius + Math.Cos(angle) * _s * radius - MarkerSize / 2);
        Canvas.SetTop(_wheelMarker, radius - Math.Sin(angle) * _s * radius - MarkerSize / 2);
        _wheelMarker.Fill = new SolidColorBrush(color);

        var (fr, fg, fb) = ColorSettings.FromHsv(_h, _s, 1);
        _barBrush.GradientStops[1].Color = Color.FromRgb(fr, fg, fb);
        Canvas.SetLeft(_barMarker, _v * (WheelSize - 2) - MarkerSize / 2);
        Canvas.SetTop(_barMarker, (12 - MarkerSize) / 2);
        _barMarker.Fill = new SolidColorBrush(color);

        AutomationProperties.SetHelpText(_wheel, ColorSettings.Hex(r, g, b));
        AutomationProperties.SetHelpText(_bar, $"{Math.Round(_v * 100)} %");
        if (updateText) SyncText();
    }

    private void SyncText()
    {
        _syncingText = true;
        var caret = _hexBox.CaretIndex;
        _hexBox.Text = CurrentHex;
        _hexBox.CaretIndex = Math.Min(caret, _hexBox.Text.Length);
        _hexError.Visibility = Visibility.Collapsed;
        _applyButton.IsEnabled = true;
        _syncingText = false;
    }

    // MARK: Bild des Farbrads (einmal berechnet, auch für den kleinen Knopf in den Einstellungen)

    /// <summary>Farbrad bei voller Helligkeit: Rot rechts, gegen den Uhrzeigersinn über Gelb und Grün, außen satt, innen weiß.</summary>
    public static readonly Lazy<BitmapSource> WheelBitmap = new(() => RenderWheel(400));

    private static BitmapSource RenderWheel(int size)
    {
        var pixels = new byte[size * size * 4];
        var r = size / 2.0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x + 0.5 - r;
                var dy = r - (y + 0.5);
                var d = Math.Sqrt(dx * dx + dy * dy);
                var alpha = Math.Clamp(r - d, 0, 1); // weicher Rand
                if (alpha <= 0) continue;
                var h = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                var (cr, cg, cb) = ColorSettings.FromHsv(h, Math.Min(1, d / r), 1);
                var i = (y * size + x) * 4;
                // Pbgra32: vormultipliziertes Alpha
                pixels[i] = (byte)(cb * alpha);
                pixels[i + 1] = (byte)(cg * alpha);
                pixels[i + 2] = (byte)(cr * alpha);
                pixels[i + 3] = (byte)(255 * alpha);
            }
        }
        var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4);
        bmp.Freeze();
        return bmp;
    }
}
