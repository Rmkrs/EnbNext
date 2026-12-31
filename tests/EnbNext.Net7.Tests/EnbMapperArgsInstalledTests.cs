using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The arguments of a texture mapper against the port of retail's own reader (EnbIniClass, 009C8380), with senseless texts and with those of every installed model;
/// and what a player sees of names that retail does not know.</summary>
public sealed class EnbMapperArgsInstalledTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string[] Names = ["UPerSec", "VPerSec", "UScale", "VScale", "UStep", "VStep", "SPS", "ClampFix", "Period", "UAmp", "UFreq", "UPhase", "VAmp", "VFreq", "VPhase", "Speed",
        "UCenter", "VCenter", "FPS", "Log2Width", "Last", "Offset", "Axis", "UOffset", "VOffset", "BumpRotation", "BumpScale", "VStart", "UseReflect"];

    private static void Same(string text, string[] names)
    {
        byte[] bytes = [.. "[Args]\n"u8, .. Encoding.Latin1.GetBytes(text)];
        using var retail = new EnbIniClass();
        retail.LoadFromFile(new EnbIniTestDocs.TextFile("args", bytes));
        var args = EnbMapperArgs.FromText(text);
        Span<byte> first = stackalloc byte[2];
        foreach (string name in names)
        {
            byte[] key = Encoding.ASCII.GetBytes(name);
            Assert.True(retail.GetFloat("Args"u8, key, 77.5f) == args.GetFloat(key, 77.5f), $"{name} as a number in: {text}");
            Assert.True(retail.GetInt("Args"u8, key, 77) == args.GetInt(key, 77), $"{name} as a whole number in: {text}");
            Assert.True(retail.GetBool("Args"u8, key, true) == args.GetBool(key, true) && retail.GetBool("Args"u8, key, false) == args.GetBool(key, false), $"{name} as yes or no in: {text}");
            retail.GetString("Args"u8, key, "Z"u8, first);
            Assert.True(first[0] == args.GetFirst(key, (byte)'Z'), $"{name} as a letter in: {text}");
        }
    }

    [Fact]
    public void Senseless_arguments_are_read_as_retail_reads_them()
    {
        string[] parts = ["A", "a", "B", "=", "=", "=", "\n", "\n", "\n", "\r\n", " ", " ", "\t", ";", "#", "[", "]", "[x]", "[]", "[x] z", "1.5", "-2", "+.5e3", "7", "50%", "$1F", "0Ah", "0x", "h", "$", "yes", "No", "t", "0", "\u00A0", "\u0085", "\u00E9", ".", "-", "+"];
        var random = new Random(269);
        for (int round = 0; round < 60_000; round++)
            Same(string.Concat(Enumerable.Range(0, random.Next(14)).Select(_ => parts[random.Next(parts.Length)])), ["A", "B", "h"]);
    }

    /// <summary>009DB030 looks for the end of its work at a place it may have made 0 itself: blanks stay behind some texts, and "h " is no hexadecimal number.</summary>
    [Fact]
    public void The_oddities_of_retails_trim_are_kept()
    {
        Same("      A=  h ", ["A"]);
        Same("      A=  h   ", ["A"]);
        Same("        A=   Ah\r\n", ["A"]);
        Same("     A   =7", ["A"]);
        Assert.Equal((0, 0, 10), (EnbMapperArgs.FromText("      A=  h ").GetInt("A"u8, 77), EnbMapperArgs.FromText("      A=  h   ").GetInt("A"u8, 77), EnbMapperArgs.FromText("        A=   Ah\r\n").GetInt("A"u8, 77)));
    }

    // Every material chunk (0x2B) of the installed models, with the name of its file.
    private static void Materials(Action<string, byte[]> see, Func<string, bool> of)
    {
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(EnbInstalledAssetLocator.TryLocate()!.MixFilesDirectory)!;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var location in catalog.AllResources)
            if (location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) && of(location.Name) && seen.Add(location.Name) && catalog.TryReadResource(location, out byte[] bytes)) Walk(bytes, location.Name);

        void Walk(ReadOnlySpan<byte> bytes, string file)
        {
            for (int o = 0; o + 8 <= bytes.Length;)
            {
                uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes[o..]), size = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(o + 4)..]);
                int n = (int)(size & 0x7FFFFFFF);
                if (n > bytes.Length - o - 8) return;
                if (type == 0x2B) see(file, bytes.Slice(o, 8 + n).ToArray());
                else if ((size & 0x80000000) != 0) Walk(bytes.Slice(o + 8, n), file);
                o += 8 + n;
            }
        }
    }

    private static string? Arguments(byte[] material, uint chunk)
    {
        for (int o = 8; o + 8 <= material.Length; o += 8 + (int)(BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(o + 4)) & 0x7FFFFFFF))
            if (BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(o)) == chunk)
            {
                var text = material.AsSpan(o + 8, (int)(BinaryPrimitives.ReadUInt32LittleEndian(material.AsSpan(o + 4)) & 0x7FFFFFFF));
                int end = text.IndexOf((byte)0);
                return Encoding.Latin1.GetString(end < 0 ? text : text[..end]);
            }
        return null;
    }

    [Fact]
    public void The_arguments_of_every_installed_model_are_read_as_retail_reads_them()
    {
        var texts = new HashSet<string>();
        Materials((_, m) => { foreach (uint id in (uint[])[0x2E, 0x2F]) if (Arguments(m, id) is { } text) texts.Add(text); }, _ => true);
        Assert.True(texts.Count > 100, texts.Count + " texts");
        foreach (string text in texts) Same(text, Names);
    }

    private static EnbTextureMapperClass[] MappersWith(string file, string key)
    {
        List<EnbTextureMapperClass> found = [];
        Materials((_, m) =>
        {
            for (int stage = 0; stage < 2; stage++)
            {
                if (Arguments(m, 0x2Eu + (uint)stage)?.Split('\n').Any(l => l.TrimStart().StartsWith(key + "=", StringComparison.Ordinal)) != true) continue;
                using var loader = new EnbChunkLoadClass(new EnbIniTestDocs.TextFile("m", m));
                Assert.True(loader.OpenChunk());
                var material = new EnbVertexMaterialClass();
                Assert.Equal(0, material.Load(loader));
                if (material.Mappers[stage] is { } mapper) found.Add(mapper);
            }
        }, name => name.StartsWith(file, StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(found);
        return [.. found];
    }

    /// <summary>"fps=2" stands in 846 materials; retail asks for "FPS" (00BA1D40) and finds nothing. A random mapper has 0 then and stays at its first picture, a grid 1 a second.</summary>
    [Fact]
    public void A_speed_in_small_letters_is_unknown_to_retail()
    {
        var kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
        Assert.All(MappersWith("", "fps"), m =>
        {
            kinds[m.GetType().Name] = kinds.GetValueOrDefault(m.GetType().Name) + 1;
            if (m is EnbRandomMapperClass random) Assert.Equal(0f, random.StepsPerMs);
            else Assert.Equal(1000, Assert.IsAssignableFrom<EnbGridMapperClass>(m).Period);
        });
        output.WriteLine(string.Join(", ", kinds.Select(k => k.Key + " " + k.Value)));
        Assert.Contains("EnbRandomMapperClass", kinds.Keys);
    }

    /// <summary>"UperSec": the texture stands still in U.</summary>
    [Fact]
    public void A_shift_with_a_wrong_letter_stands_still() => Assert.All((EnbTextureMapperClass[])[.. MappersWith("jbar06", "UperSec"), .. MappersWith("nbar013", "UperSec")], m => Assert.Equal(0f, Assert.IsAssignableFrom<EnbLinearOffsetMapperClass>(m).UPerMs));

    /// <summary>"UOffSet" and "VOffSet": no shift at the start.</summary>
    [Fact]
    public void An_offset_with_a_wrong_letter_shifts_nothing() => Assert.All(MappersWith("bst66a", "UOffSet"), m =>
    {
        var mapper = Assert.IsAssignableFrom<EnbLinearOffsetMapperClass>(m);
        Assert.Equal((0f, 0f), (mapper.UCurrent, mapper.VCurrent));
    });
}
