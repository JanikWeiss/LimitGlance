using System.Text.RegularExpressions;
using LimitGlance.Core;
using Xunit;

namespace LimitGlance.Core.Tests;

/// <summary>Die Texte von Windows und Apple sollen dieselben Schlüssel haben.</summary>
public class StringsParityTests
{
    [Fact]
    public void SwiftAndCSharpHaveSameKeys()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "apple"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var swift = File.ReadAllText(Path.Combine(dir!.FullName, "apple", "LimitGlanceKit", "Sources", "LimitGlanceKit", "Core", "Strings.swift"));

        var tableStart = swift.IndexOf("static let table", StringComparison.Ordinal);
        var tableEnd = swift.IndexOf("appleOnlyKeys", StringComparison.Ordinal);
        var tableText = swift[tableStart..tableEnd];
        var swiftKeys = Regex.Matches(tableText, "^\\s*\"([a-zA-Z.]+)\":", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
        var appleOnly = Regex.Matches(swift[tableEnd..], "\"([a-zA-Z.]+)\"").Select(m => m.Groups[1].Value).ToHashSet();

        var csharpKeys = Strings.Keys.ToHashSet();
        Assert.Empty(csharpKeys.Except(swiftKeys));
        Assert.Empty(swiftKeys.Except(csharpKeys).Except(appleOnly));
    }
}
