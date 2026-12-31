using System.Text.RegularExpressions;

namespace EnbNext.Net7.Tests;

/// <summary>A comment says what the code does. Who asked for it, when, in which piece of work, and places on a developer's PC stand in none of them, in src and in tests.</summary>
public sealed partial class NextPlainCommentsTests
{
    // A piece of work with its number, a listing, a day, a person of the project, a place on a PC, an earlier version by its working name.
    [GeneratedRegex("""
        (?<![\w-])[NMB]\d{1,2}-[A-Z][a-z]\w+ | \bch\d{4}\b | (?<![\w&("'])\#\d{1,3}[a-z]\b | \bi[12]\d\d[a-z]{1,2}\d?\b | \bimpl\d+[a-z]\d | \bm[4-7][a-z]\d\d\b | \bx87sym\b | \b(?:MAP|INV)-D\d+\b | \((?:[JTWFG]\d|S\d\d)\) | \b[Rr]eview\ round\b
        | \b\d{1,2}\ (?:Nov|Dec)(?:ember)?\b | \b[Rr]eviewer\b | \bimplementer\b | \b(?:lead|owner)(?:'s)?\ (?:ruling|rule|decision|fix-up)\b | \b[Tt]he\ [Ll]ead(?:'s|,|:|\ (?:said|says|ruled))
        | \b[Tt]he\ owner(?:,\ \d|:|\ (?:on|did|said|says|wants|asked|decided|played|saw)\b|'s\ (?:card|pictures?|PC|computer)\b) | \b[Aa]s\ the\ owner\b | \bsecond\ build\b | \brelease\ candidate\b | \btmp-work\b | \b[A-Z]:[\\/](?:Projects|git|Users)\b | \b[Tt]oday's\ client\b | \b[Pp]ublic\ Next\b
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Ours();

    [GeneratedRegex(@"^\s*//.*|(?<=[;{}),]\s*)//\s.*|<!--.*|(?<=^\s*)# .*")]
    private static partial Regex Comment();

    private static string? Found(string line) => Comment().Match(line) is { Success: true } comment && Ours().Match(comment.Value) is { Success: true } mark ? mark.Value : null;

    [Fact]
    public void NoCommentTellsOfTheWork()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "EnbNext.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        string[] files = [.. new[] { "src", "tests" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(root.FullName, d), "*", SearchOption.AllDirectories))
            .Where(static f => Path.GetExtension(f) is ".cs" or ".cpp" or ".h" or ".csproj" or ".props" or ".targets" or ".trace" && !f.Split(Path.DirectorySeparatorChar).Any(static p => p is "obj" or "bin"))];
        Assert.True(files.Length > 2000, files.Length.ToString());
        Assert.Empty(files.SelectMany(f => File.ReadLines(f).Select((line, i) => (line, i)).Where(static x => Found(x.line) is not null).Select(x => Path.GetRelativePath(root.FullName, f) + ":" + (x.i + 1) + ": " + Found(x.line))));
    }

    [Theory]
    [InlineData("    // The window of the map (N1-" + "Maps#13d).", true)]
    [InlineData("    int a = 0; // the rev" + "iewer saw it", true)]
    [InlineData("/// <summary>As decided on 31 " + "Dec.</summary>", true)]
    [InlineData("    /// <summary>The owner frees it: 0045A720.</summary>", false)]
    [InlineData("    string text = \"N1-Maps#13d\";", false)]
    public void ItIsTold(string line, bool told) => Assert.Equal(told, Found(line) is not null);
}
