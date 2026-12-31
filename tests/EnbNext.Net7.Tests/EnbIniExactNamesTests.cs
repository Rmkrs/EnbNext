using System.Text;
using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The ported client reads its ini files as retail does (009C8380): sections and keys by their exact bytes, the first of two equal ones. EnbIniClass is the port of retail's
/// reader over its own lists; the document must say the same of every installed file.</summary>
public sealed class EnbIniExactNamesTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly EnbRetailFileFactory s_files = Files();

    private static EnbRetailFileFactory Files()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        return new(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!));
    }

    private static EnbIniClass Retail(byte[] bytes)
    {
        var ini = new EnbIniClass();
        ini.LoadFromFile(new EnbIniTestDocs.TextFile("ini", bytes));
        return ini;
    }

    private static string Text(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);

    // Whatever retail's reader finds under each name it has, and in which order the entries stand. Which of two equal sections it finds is up to its qsort;
    // those that stand twice are compared only where it is asked for.
    private static string? Differs(byte[] bytes, HashSet<string> twice, bool also)
    {
        using var retail = Retail(bytes);
        var document = EnbRetailIniDocument.ParseRetail(Text(bytes));
        var names = new HashSet<string>();
        string? why = null;
        var seen = new HashSet<string>();
        for (var n = retail.FirstSection; n is { } section; n = section.Next)
            if (!seen.Add(Text(section.Name)) && !also) twice.Add(Text(section.Name));
        for (var n = retail.FirstSection; n is { } section; n = section.Next)
        {
            string name = Text(section.Name);
            if (!names.Add(name))
            {
                twice.Add(name);
                continue;
            }
            if (name.Trim().Length == 0) continue;                           // nobody asks for a section without a name
            if (!also && twice.Contains(name)) continue;
            var found = retail.FindSection(section.Name)!.Value;
            if (!document.TryGetSection(name, out var values))
            {
                why ??= $"[{name}] is not there";
                continue;
            }
            int i = 0;
            for (var e = found.FirstEntry; e is { } entry; e = entry.Next, i++)
            {
                string key = Text(entry.Key), value = Text(entry.Value);
                if (!document.TryGetEntry(name, i, out string k, out string v) || k != key || v != value) why ??= $"[{name}] entry {i}: retail {key}={value}, here {k}={v}";
                if (!values.TryGetValue(key, out string? by) || by != value) why ??= $"[{name}] {key}: retail {value}, here {by}";
            }
            if (values.Count != i) why ??= $"[{name}]: retail {i} entries, here {values.Count}";
        }
        return why ?? (names.Count == document.SectionCount ? null : $"retail {names.Count} sections, here {document.SectionCount}");
    }

    [Fact]
    public void Senseless_texts_are_read_as_retail_reads_them()
    {
        string[] parts = ["[A]", "[B]", "[a]", "[A", "]", "[ C ]", "[] x", "A", "a", "B", "=", "=", "=", "=1", "= 2 ", "=three", "\n", "\n", "\n", "\n", "\r\n", "\r", " ", " ", "\t", ";", "#", "\u00A0", "\u00E9"];
        var random = new Random(269);
        int documents = 0;
        for (int round = 0; round < 60_000; round++)
        {
            string text = string.Concat(Enumerable.Range(0, random.Next(20)).Select(_ => parts[random.Next(parts.Length)]));
            var twice = new HashSet<string>();
            string? why = Differs(Encoding.Latin1.GetBytes(text), twice, false);
            Assert.True(why is null, why + " in: " + text);
            if (EnbRetailIniDocument.ParseRetail(text).SectionCount != 0) documents++;
        }
        Assert.True(documents > 2_000, documents.ToString());
    }

    private static List<(string Name, byte[] Bytes)> Installed()
    {
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(EnbInstalledAssetLocator.TryLocate()!.MixFilesDirectory)!;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<(string, byte[])> all = [];
        foreach (var location in catalog.AllResources)
            if (location.Name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) && seen.Add(location.Name) && catalog.TryReadResource(location, out byte[] bytes)) all.Add((location.Name, bytes));
        string root = Path.GetDirectoryName(Path.GetDirectoryName(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath)!)!;
        foreach (string path in Directory.EnumerateFiles(root, "*.ini", SearchOption.AllDirectories))
            if (seen.Add(Path.GetFileName(path))) all.Add((Path.GetFileName(path), File.ReadAllBytes(path)));
        return all;
    }

    [Fact]
    public void Every_installed_file_is_read_as_retail_reads_it()
    {
        List<string> wrong = [], twice = [];
        var all = Installed();
        foreach (var (name, bytes) in all)
        {
            var here = new HashSet<string>();
            bool read = !name.StartsWith("starbasesounds", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("cskill_ability", StringComparison.OrdinalIgnoreCase); // EnbIniClass reads these
            if (Differs(bytes, here, read) is { } why) wrong.Add(name + ": " + why);
            twice.AddRange(here.Select(s => name + " [" + s + "]"));
        }
        output.WriteLine($"{all.Count} files; sections that stand twice: {string.Join(", ", twice)}");
        Assert.True(all.Count > 900, all.Count + " files");
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(20)));
    }

    [Theory]
    [InlineData("[A]\nx=1\nx=2\n", "A", "x", "1")]
    [InlineData("[A]\nx=\nx=2\n", "A", "x", "2")]
    [InlineData("[A]\nX=1\n", "A", "x", null)]
    [InlineData("[A]\nx=1\n", "a", "x", null)]
    [InlineData("[A]\ny=1\n[A]\nx=2\n", "A", "x", null)]
    [InlineData("[A]\n[A]\nx=2\n", "A", "x", "2")]
    [InlineData("[A] = 7\nx = 2 ; 3\n", "A", "x", "2")]
    [InlineData("[A]\n#x=1\nx\n", "A", "x", null)]
    [InlineData("x=1\n[A]\ny=2\n", "A", "x", null)]
    [InlineData("[A]\nx=a\rb\n", "A", "x", "ab")]
    [InlineData("[A]\nx=4", "A", "x", "4")]
    [InlineData("[A]\nx=  1 ;\n", "A", "x", "1")]
    [InlineData("[A]\nx=  1 \n", "A", "x", "1")]
    [InlineData("[A]\n      x=  h   \n", "A", "x", "h ")]          // 009DB030 leaves one
    public void A_name(string text, string section, string key, string? value)
    {
        var ini = EnbRetailIniDocument.ParseRetail(text);
        Assert.Equal(value, ini.TryGetSection(section, out var values) && values.TryGetValue(key, out string? found) ? found : null);
    }

    /// <summary>Also where a name of another case has the same place in the table.</summary>
    [Fact]
    public void No_other_case_is_ever_found()
    {
        for (int i = 0; i < 300; i++)
        {
            Assert.True(EnbRetailIniDocument.ParseRetail($"[s{i}]\nk{i}=1\n").TryGetSection("s" + i, out var values));
            Assert.Equal(("1", false), (values["k" + i], values.ContainsKey("K" + i)));
        }
    }

    /// <summary>Nothing of the ported renderer reads with the folding one; an empty document is no reading.</summary>
    [Fact]
    public void The_ported_readers_use_the_exact_one()
    {
        var folding = Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", "EnbNext.RetailRender"), "*.cs").Where(f => Regex.IsMatch(File.ReadAllText(f), @"EnbRetailIniDocument\s*\.(Load|Parse)\((?!"""")")).Select(Path.GetFileName);
        Assert.Empty(folding);
    }

    /// <summary>Next's own windows go on as before.</summary>
    [Fact]
    public void The_other_reader_still_folds_and_takes_the_last()
    {
        var ini = EnbRetailIniDocument.Parse("[A]\nX=1\nx=2\n#y=3\n[a]\nz\n");
        Assert.True(ini.TryGetSection("a", out var values));
        Assert.Equal(("2", "", false), (values["X"], values["Z"], values.ContainsKey("#y")));
    }

    /// <summary>What a player sees of it: six bases have no radius of their own ("radius", retail asks "Radius"), and nothing in the sector 3679 gets another colour ("Hue", retail
    /// asks "HUE").</summary>
    [Fact]
    public void Names_that_retail_does_not_know_are_not_found()
    {
        var bases = EnbRenderStateListStore.ReadIni(s_files, "cbasset.ini")!;
        foreach (int id in (int[])[3174, 3176, 3178, 3180, 3182, 3184])
        {
            Assert.True(bases.TryGetSection("BASE-" + id, out var values));
            Assert.Equal((true, 0f), (values.ContainsKey("radius"), EnbRetailIni.GetFloat(bases, "BASE-" + id, "Radius", 0f)));
        }
        var orbital = EnbRenderStateListStore.ReadIni(s_files, "orbital3679.ini")!;
        int hues = 0;
        foreach (var (_, values) in orbital.EnumerateSections())
        {
            if (values.ContainsKey("Hue")) hues++;
            Assert.False(values.ContainsKey("HUE"));
        }
        Assert.NotEqual(0, hues);
    }

    // The keys the ported readers ask a document for, by the text of the call.
    private static SortedDictionary<string, string> Asked()
    {
        var asked = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string project in (string[])["EnbNext.RetailRender", "EnbNext.Engine"])
            foreach (string path in Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", project), "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(path), @"(?:EnbRetailIni|EnbDazzleTables)\.Get\w+\((?:[^,()""]|\([^()]*\))+,\s*(?:[^,()""]|\([^()]*\)|""[^""]*"")+,\s*""(\w+)"""))
                    asked.TryAdd(m.Groups[1].Value, Path.GetFileName(path));
        return asked;
    }

    private static string RepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    /// <summary>A wrong letter in a name finds nothing and says nothing. So each name a ported reader asks for stands in client.exe letter by letter, or is made with a number behind it.</summary>
    [Fact]
    public void Every_name_that_is_asked_for_is_a_text_of_the_client()
    {
        string image = Encoding.Latin1.GetString(File.ReadAllBytes(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
        var asked = Asked();
        output.WriteLine(asked.Count + " names");
        Assert.True(asked.Count > 120, asked.Count + " names");
        Assert.Empty(asked.Where(a => !image.Contains("\0" + a.Key + "\0", StringComparison.Ordinal) && !image.Contains("\0" + a.Key.TrimEnd('0', '1', '2') + "%", StringComparison.Ordinal)).Select(a => a.Key + " (" + a.Value + ")"));
    }

    /// <summary>The names that the installed files have only in another case: retail does not find them, so neither does the port. Whoever asks for a new one looks here.</summary>
    [Fact]
    public void The_names_that_only_differ_by_case_are_known()
    {
        var folded = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, bytes) in Installed())
        {
            var document = EnbRetailIniDocument.ParseRetail(Text(bytes));
            for (int s = 0; s < document.SectionCount; s++)
                for (int i = 0; document.TryGetEntry(s, i, out string key, out _); i++)
                {
                    if (!folded.TryGetValue(key, out var set)) folded.Add(key, set = new(StringComparer.Ordinal));
                    set.Add(key);
                }
        }
        var other = Asked().Keys.Where(a => folded.TryGetValue(a, out var set) && !set.Contains(a)).Select(a => a + " (" + string.Join(", ", folded[a]) + ")").ToArray();
        output.WriteLine(string.Join("\n", other));
        Assert.Equal(["BONE (Bone)", "DURATION (Duration)", "Patch_Grid_Width (PATCH_GRID_WIDTH)", "VAL (Val)"], other);
    }
}
