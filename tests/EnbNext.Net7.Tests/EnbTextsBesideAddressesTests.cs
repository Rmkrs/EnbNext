using System.Text;
using System.Text.RegularExpressions;

namespace EnbNext.Net7.Tests;

/// <summary>"Spawn%02d" of client.exe (00B8B4B0) stood in src as "Spawn_00", for Ghidra writes _ where a name of its own cannot have a sign. The installed client.exe is read: a text in src that has the letters and digits of the one at the address
/// beside it, but other signs, and a format that differs from one of client.exe by a _ or a blank alone, are wrong or stand below with their reason.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed partial class EnbTextsBesideAddressesTests
{
    private const char Value = '\u0001';

    /// <summary>The file, the text of client.exe, and why src has another.</summary>
    private static readonly (string File, string Retail, string Why)[] s_other =
    [
        ("EnbAttributeSkillGadget", "Activated Skill", "retail writes the ends of the lines behind it by themselves; src has them in the text"),
        ("EnbAttributeSkillGadget", "Passive Skill", "the same"),
        ("EnbBrowserLinks", "characterid", "the name of a field; src has the whole of what is sent, with its = and &"),
        ("EnbBrowserLinks", "lkey", "the same"),
        ("EnbSClient.Commands", "OOC", "the name of the channel; the text of src beside it is the command"),
        ("EnbNextComposeWindow", "%s.%s", "a number and a name in a list of Next's own"),
        ("EnbOwnClock", "%3d : %s : %s", "the time of the stopwatch, which is Next's own"),
        ("EnbOpenGlVs11Shader", "%s-%03d", "a line of a shader"),
    ];

    [GeneratedRegex(@"(\$?)""((?:[^""\\]|\\.)*)""")]
    private static partial Regex Literal();
    [GeneratedRegex(@"\b00([AB][0-9A-F]{5})\b")]
    private static partial Regex Address();
    [GeneratedRegex(@"\{[^}]*\}|%[0-9.]*[a-z]")]
    private static partial Regex Part();
    [GeneratedRegex("[^a-z0-9\u0001]")]
    private static partial Regex Sign();

    // The parts that are put in, whatever they are, and small letters.
    private static string Form(string text) => Part().Replace(text.ToLowerInvariant(), Value.ToString());
    private static string Loose(string form) => form.Replace("_", "").Replace(" ", "");

    [InstalledRetailFact(windowsOnly: true)]
    public void EachIsTheOneOfClientExe()
    {
        byte[] image = File.ReadAllBytes(EnbOneRetailHostTests.ClientExecutable);
        var forms = new HashSet<string>();
        var loose = new Dictionary<string, string>();
        for (int i = 0, start = -1; i < image.Length; i++)
        {
            if (image[i] is >= 32 and < 127) { if (start < 0) start = i; continue; }
            if (start >= 0 && image[i] == 0 && i - start > 2)
            {
                string text = Encoding.ASCII.GetString(image, start, i - start), form = Form(text);
                forms.Add(form);
                if (text.Contains('%')) loose[Loose(form)] = text;
            }

            start = -1;
        }

        string? at = AppContext.BaseDirectory;
        while (at != null && !Directory.Exists(Path.Combine(at, "src", "EnbNext.Engine"))) at = Path.GetDirectoryName(at);
        Assert.NotNull(at);
        int beside = 0, put = 0;
        var found = new HashSet<(string, string)>();
        var wrong = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string project in new[] { "EnbNext.Engine", "EnbNext.RetailRender", "EnbNext.RetailMath", "EnbNext.Net7" })
            foreach (string path in Directory.GetFiles(Path.Combine(at, "src", project), "*.cs", SearchOption.AllDirectories))
            {
                if (path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                foreach (string line in File.ReadLines(path))
                {
                    if (!line.Contains('"')) continue;
                    var texts = Literal().Matches(line).Select(static m => (Filled: m.Groups[1].Length != 0, Text: Plain(m.Groups[2].Value))).Where(static t => t.Text.Length > 1).ToArray();
                    foreach (var (filled, text) in texts)
                    {
                        if (!filled) continue;
                        put++;
                        if (loose.TryGetValue(Loose(Form(text)), out string? retail) && !forms.Contains(Form(text))) Tell(retail, text);
                    }

                    if (texts.Length == 0 || line.AsSpan().TrimStart().StartsWith("//") || line.Contains("ReportFail") || line.Contains("ReportAssert")) continue;
                    foreach (Match address in Address().Matches(line))
                    {
                        int start = Convert.ToInt32(address.Groups[1].Value, 16) - 0x400000, end = start;
                        if (start < 0xAE0000 - 0x400000) continue;
                        while (end < image.Length && image[end] is >= 32 and < 127 or 9 or 10 or 13) end++;
                        if (end - start < 2 || end >= image.Length || image[end] != 0) continue;
                        beside++;
                        string retail = Encoding.ASCII.GetString(image, start, end - start), form = Form(retail);
                        if (texts.Any(t => Form(t.Text) == form)) continue;
                        foreach (var (_, text) in texts)
                            if (Sign().Replace(Form(text), "") == Sign().Replace(form, "")) Tell(retail, text);
                    }

                    void Tell(string retail, string text)
                    {
                        found.Add((file, retail.ToLowerInvariant()));
                        if (!s_other.Any(o => o.File == file && o.Retail.Equals(retail, StringComparison.OrdinalIgnoreCase))) wrong.Add($"{file}: src has \"{text}\", client.exe \"{retail}\"");
                    }
                }
            }

        Assert.True(beside > 500 && put > 300, $"{beside} {put}");
        Assert.True(wrong.Count == 0, "the signs are others than in client.exe (take its text, or name it in the list with a reason):\n" + string.Join('\n', wrong));
        Assert.Empty(s_other.Select(static o => (o.File, o.Retail.ToLowerInvariant())).Except(found));
    }

    /// <summary>A name that a model does not have is told by the rig, whoever asks: no test is green on the root.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ABoneThatIsNotThereIsTold()
    {
        var told = Assert.ThrowsAny<Exception>(static () => EnbInstalledInterfaceRig.With(static rig =>
        {
            var door = rig.Assets.CreateRenderObj("jbar06")!;
            door.GetBoneTransform("Spawn_00");
            door.GetBoneTransform("ROOTTRANSFORM");
            door.ReleaseRef();
        }));
        Assert.EndsWith("(Spawn_00, JBAR06)", told.Message);
        Assert.Null(EnbNext.RetailRender.EnbRenderObjClass.BoneIsMissing);
    }

    private static string Plain(string text)
        => (text.EndsWith("\\0", StringComparison.Ordinal) ? text[..^2] : text).Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\\\", "\\");
}
