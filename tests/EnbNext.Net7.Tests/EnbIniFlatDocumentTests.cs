using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbIniFlatDocumentTests
{
    [Fact]
    public void EdgeCasesReadAsTheDictionaryParserDid()
    {
        const string text = "loose=ignored\r\n[One]\nA = 1\r\nb=2 ; trailing\n\n  BARE  \n=novalue\n[two] ; note\nx=\n[ONE]\na=3\nC=4\r[bad] junk\nk=v\n#hash=1\n[ ]\nz=1\n[Three]\n";
        AssertSame(Reference(text), EnbRetailIniDocument.Parse(text));
        var document = EnbRetailIniDocument.Parse(text);
        Assert.True(document.TryGetSection("one", out var one));
        Assert.Equal(["A", "b", "BARE", "C", "[bad] junk", "k", "[ ]", "z"], one.Keys);
        Assert.Equal("3", one["a"]);
        Assert.Equal("", one["bare"]);
        Assert.False(one.ContainsKey("x"));
        Assert.True(document.TryGetSection("TWO", out var two));
        Assert.True(two.ContainsKey("X"));
        Assert.False(two.ContainsKey("a"));
        Assert.True(document.TryGetSection("three", out var three));
        Assert.Empty(three);
        Assert.False(document.TryGetSection("four", out _));
        Assert.Same(one, document.EnumerateSections().First().Value);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("utf8bom")]
    [InlineData("utf16le")]
    [InlineData("utf16be")]
    [InlineData("invalid")]
    [InlineData("empty")]
    public void LoadReadsTheFileAsReadAllTextDoes(string form)
    {
        const string text = "[One]\r\nA=caf\u00e9 1\nb = 2\r\n[Two]\nx=\u20ac\n";
        byte[] bytes = form switch
        {
            "plain" => System.Text.Encoding.UTF8.GetBytes(text),
            "utf8bom" => [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(text)],
            "utf16le" => [0xFF, 0xFE, .. System.Text.Encoding.Unicode.GetBytes(text)],
            "utf16be" => [0xFE, 0xFF, .. System.Text.Encoding.BigEndianUnicode.GetBytes(text)],
            "invalid" => [.. System.Text.Encoding.UTF8.GetBytes("[S]\nk=a"), 0xE9, 0xFF, (byte)'b', (byte)'\n', (byte)'z', (byte)'=', 0xC3],
            _ => [],
        };
        string path = Path.Combine(Path.GetTempPath(), $"enbnext-ini-{Guid.NewGuid():N}.ini");
        File.WriteAllBytes(path, bytes);
        try
        {
            AssertSame(Reference(File.ReadAllText(path)), EnbRetailIniDocument.Load(path));
        }
        finally { File.Delete(path); }
    }

    [InstalledRetailFact]
    public void InstalledIniFilesReadAsTheDictionaryParserDid()
    {
        if (EnbInstalledAssetLocator.TryLocate() is not { } paths) return;
        int files = 0;
        foreach (string path in Directory.EnumerateFiles(paths.RootDirectory, "*.ini", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path);
            AssertSame(Reference(text), EnbRetailIniDocument.Parse(text));
            AssertSame(Reference(text), EnbRetailIniDocument.Load(path));
            files++;
        }
        Assert.True(files > 10);
    }

    private static void AssertSame(List<(string Name, List<KeyValuePair<string, string>> Values)> expected, EnbRetailIniDocument actual)
    {
        Assert.Equal(expected.Count, actual.SectionCount);
        Assert.Equal(expected.Select(s => s.Name), actual.SectionNames);
        int index = 0;
        foreach (var (name, values) in actual.EnumerateSections())
        {
            var want = expected[index++];
            Assert.Equal(want.Name, name);
            Assert.Equal(want.Values, values.ToList());
            Assert.Equal(want.Values.Count, values.Count);
            Assert.True(actual.TryGetSection(name.ToUpperInvariant(), out var found));
            Assert.Same(values, found);
            foreach (var (key, value) in want.Values)
            {
                Assert.True(values.TryGetValue(key.ToLowerInvariant(), out string? read));
                Assert.Equal(value, read);
                Assert.Equal(value, values[key.ToUpperInvariant()]);
            }
        }
    }

    // The dictionary form the document was read into before it became flat tables.
    private static List<(string Name, List<KeyValuePair<string, string>> Values)> Reference(string text)
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        Dictionary<string, string>? current = null;
        using var reader = new StringReader(text);
        string? raw;
        while ((raw = reader.ReadLine()) is not null)
        {
            string line = raw.Trim();
            int semicolon = line.IndexOf(';');
            if (semicolon >= 0) line = line[..semicolon].TrimEnd();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.Length >= 2 && line[0] == '[' && line.IndexOf(']') is int close && close > 1)
            {
                string trailing = line[(close + 1)..].TrimStart();
                string name = line[1..close].Trim();
                if ((trailing.Length == 0 || trailing.StartsWith(';') || trailing.StartsWith('#')) && name.Length != 0)
                {
                    if (!sections.TryGetValue(name, out current)) { current = new(StringComparer.OrdinalIgnoreCase); sections.Add(name, current); order.Add(name); }
                    continue;
                }
            }
            if (current is null) continue;
            int equals = line.IndexOf('=');
            if (equals < 0) { current[line] = string.Empty; continue; }
            string key = line[..equals].Trim();
            if (key.Length != 0) current[key] = line[(equals + 1)..].Trim();
        }
        return order.Select(name => (name, sections[name].ToList())).ToList();
    }
}
