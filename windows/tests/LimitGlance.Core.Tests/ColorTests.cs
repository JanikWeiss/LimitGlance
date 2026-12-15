using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

/// <summary>Farbrad und Hex-Feld der Windows-Einstellungen.</summary>
public class ColorTests
{
    [Theory]
    [InlineData("#2bb0a6", "#2BB0A6")]
    [InlineData("2BB0A6", "#2BB0A6")]
    [InlineData("  #2B B0 A6 ", "#2BB0A6")]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("f00", "#FF0000")]
    public void NormalizeHexAcceptsCommonForms(string input, string expected) =>
        Assert.Equal(expected, ColorSettings.NormalizeHex(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("#1234567")]
    [InlineData("rot")]
    public void NormalizeHexRejectsInvalid(string? input) => Assert.Null(ColorSettings.NormalizeHex(input));

    [Fact]
    public void HsvRoundTripForAllPresets()
    {
        foreach (var hex in ColorSettings.Presets)
        {
            var (r, g, b) = ColorSettings.Rgb(hex)!.Value;
            var (h, s, v) = ColorSettings.ToHsv(r, g, b);
            var back = ColorSettings.FromHsv(h, s, v);
            Assert.Equal(hex, ColorSettings.Hex(back.R, back.G, back.B));
        }
    }

    [Fact]
    public void HsvKnownValues()
    {
        Assert.Equal(((byte)255, (byte)0, (byte)0), ColorSettings.FromHsv(0, 1, 1));
        Assert.Equal(((byte)0, (byte)255, (byte)0), ColorSettings.FromHsv(120, 1, 1));
        Assert.Equal(((byte)0, (byte)0, (byte)255), ColorSettings.FromHsv(240, 1, 1));
        Assert.Equal(((byte)255, (byte)0, (byte)0), ColorSettings.FromHsv(360, 1, 1));
        Assert.Equal(((byte)255, (byte)255, (byte)255), ColorSettings.FromHsv(42, 0, 1));
        Assert.Equal(((byte)0, (byte)0, (byte)0), ColorSettings.FromHsv(42, 1, 0));
        var (h, s, v) = ColorSettings.ToHsv(0, 0, 255);
        Assert.Equal(240, h, 3);
        Assert.Equal(1, s, 3);
        Assert.Equal(1, v, 3);
    }

    [Fact]
    public void FullRgbRoundTripSample()
    {
        for (var r = 0; r < 256; r += 17)
        for (var g = 0; g < 256; g += 17)
        for (var b = 0; b < 256; b += 17)
        {
            var (h, s, v) = ColorSettings.ToHsv((byte)r, (byte)g, (byte)b);
            Assert.Equal(((byte)r, (byte)g, (byte)b), ColorSettings.FromHsv(h, s, v));
        }
    }
}
