using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>A document (009C7C60) lies on the retail heap, whoever makes it destroys it (009C7FC0), and reading one makes no managed bytes but those of its file. That every installed file is read as
/// before stands in <see cref="EnbIniExactNamesTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbIniBytesTests(ITestOutputHelper output)
{
    private static (uint Blocks, int Texts) Live => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbRuntimeHeap.LiveOfThread);
    private static string S(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);
    private static string? Value(EnbIniClass ini, string section, string key) => ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(key)) is { } entry ? S(entry.Value) : null;
    private static string Whole(EnbIniClass ini)
    {
        var text = new StringBuilder();
        for (var s = ini.FirstSection; s is { } section; s = section.Next)
        {
            text.Append('[').Append(S(section.Name)).Append(']');
            for (var e = section.FirstEntry; e is { } entry; e = entry.Next) text.Append(S(entry.Key)).Append('=').Append(S(entry.Value)).Append(';');
        }
        return text.ToString();
    }

    private static void Load(EnbIniClass ini, string text) => ini.LoadFromFile(new EnbIniTestDocs.TextFile("disk.ini", Encoding.Latin1.GetBytes(text)));

    [Fact]
    public void A_document_gives_back_what_it_took()
    {
        var before = Live;
        var ini = new EnbIniClass();
        Assert.Equal((before.Blocks + 4, before.Texts), Live); // itself, its list, its index, its name
        Assert.Equal((false, true, "<unknown>", false), (ini.IsNull, default(EnbIniClass).IsNull, S(ini.Name), ini.IsLoaded));
        Load(ini, "[A]\nk=1\nj=2\n[EMPTY]\n[B]\nx=y\n");
        // The table of the document, two sections with a table each, three entries; two names and three times two texts.
        Assert.Equal((before.Blocks + 4 + 1 + 4 + 3, before.Texts + 2 + 6), Live);
        Assert.Equal(("[A]k=1;j=2;[B]x=y;", "disk.ini"), (Whole(ini), S(ini.Name)));
        ini.Clear();
        Assert.Equal((before.Blocks + 4, before.Texts), Live);
        Assert.Equal(("", "<unknown>", 0, false), (Whole(ini), S(ini.Name), ini.SectionIndex.Count, ini.IsLoaded));
        Assert.Null(ini.FindSection("A"u8));
        Load(ini, "[C]\nz=1\n"); // it goes on after it was emptied
        Assert.Equal("1", Value(ini, "C", "z"));
        ini.Dispose();
        Assert.Equal(before, Live);
        default(EnbIniClass).Dispose();
        Assert.Equal(before, Live);
    }

    [Fact]
    public void What_is_put_in_and_taken_out_leaves_nothing()
    {
        var before = Live;
        using (var ini = new EnbIniClass())
        {
            Load(ini, "[A]\nk=1\nj=2\nl=3\n[B]\nx=y\n");
            var loaded = Live;
            Assert.True(ini.PutString("A"u8, "k"u8, "other"u8)); // the old entry goes, the new one stands last
            Assert.Equal(loaded, Live);
            Assert.Equal("[A]j=2;l=3;k=other;[B]x=y;", Whole(ini));
            Assert.True(ini.PutString("A"u8, "j"u8, ""u8)); // no value: it goes
            Assert.Equal((loaded.Blocks - 1, loaded.Texts - 2), Live);
            Assert.Null(Value(ini, "A", "j"));
            Assert.Equal(("3", "other"), (Value(ini, "A", "l"), Value(ini, "A", "k")));
            Assert.True(ini.PutString("NEW"u8, "a"u8, "b"u8)); // the section, its table and the entry
            Assert.Equal((loaded.Blocks + 2, loaded.Texts + 1), Live);
            ini.RemoveSection("A"u8);
            ini.RemoveSection("nobody"u8);
            Assert.Equal("[B]x=y;[NEW]a=b;", Whole(ini));
            Assert.Null(ini.FindSection("A"u8));
            // A file read into a document that has sections is put in line by line (009CAAF0).
            Load(ini, "[B]\nx=z\n; no\n[NEW]\nc=d\n[D]\ne=f\n");
            Assert.Equal("[B]x=z;[NEW]a=b;c=d;[D]e=f;", Whole(ini));
        }
        Assert.Equal(before, Live);
    }

    [Fact]
    public void Many_sections_and_entries_are_found_and_go()
    {
        var text = new StringBuilder();
        for (int i = 0; i < 90; i++)
        {
            text.Append("[S").Append(i).Append("]\n");
            for (int k = 0; k < 35; k++) text.Append('k').Append(k).Append('=').Append(i * 100 + k).Append('\n');
            text.Append("k3=again\n"); // the first one stays
        }
        string? told = null;
        var heard = EnbTestReports.Hear(EnbTestReports.None, (_, t) => told = t);
        var before = Live;
        try
        {
            using var ini = new EnbIniClass();
            Load(ini, text.ToString());
            Assert.Equal("00BC61CC INIClass::Load - Duplicate Entry \"k3\" in section \"S89\" (disk.ini)\n", told);
            for (int i = 0; i < 90; i++)
            {
                Assert.Equal(35, ini.FindSection(Encoding.ASCII.GetBytes("S" + i))!.Value.EntryCount);
                for (int k = 0; k < 35; k++) Assert.Equal(i * 100 + k, ini.GetInt(Encoding.ASCII.GetBytes("S" + i), Encoding.ASCII.GetBytes("k" + k), -1));
            }
        }
        finally { heard.Dispose(); }
        Assert.Equal(before, Live);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Reading_a_document_makes_no_managed_bytes_but_the_files_own() => EnbCharacterViewTests.With(rig =>
    {
        static long Of(Action a)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            a();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        var files = EnbGameFiles.Factory;
        foreach (string name in (string[])["fa_fe_avatar00.ini", "fa_fe_class00.ini", "effect.ini", "basset.ini"])
        {
            byte[] room = new byte[4096];
            void File()
            {
                var file = files.GetFile(name)!;
                _ = file.FileName();
                file.IsAvailable(0);
                file.Open(1);
                while (file.Read(room) > 0) { }
                file.Close();
                files.ReturnFile(file);
            }
            void Document()
            {
                using var ini = new EnbIniClass();
                Assert.True(ini.LoadFile(files, name));
                Assert.Equal(-7, ini.GetInt("nobody"u8, "nothing"u8, -7));
                for (var s = ini.FirstSection; s is { } section; s = section.Next)
                {
                    float sum = 0f;
                    for (var e = section.FirstEntry; e is { } entry; e = entry.Next) sum += ini.GetFloat(section.Name, entry.Key, 0f) + ini.GetVector2(section.Name, entry.Key, default).X;
                }
            }
            File();
            Document();
            var before = Live;
            long file = Of(File), document = Of(Document);
            output.WriteLine($"{name}: the file {file} bytes, the document {document}");
            Assert.InRange(document, 0, file + 600);
            Assert.Equal(before, Live);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_texts_of_a_window_come_and_go() => EnbCharacterViewTests.With(rig =>
    {
        var files = EnbGameFiles.Factory;
        var map = EnbInterfaceLayoutMap.Instance!;
        var file = EnbInterfaceLayoutMap.CString("fa_buy_ship01.ini");
        void Round()
        {
            map.Load(files, file);
            map.Release(files, file);
        }
        Round();
        var before = Live;
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        Round();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        output.WriteLine($"fa_buy_ship01.ini loaded and released: {bytes} managed bytes");
        Assert.Equal(before, Live);
        Assert.InRange(bytes, 1, 40_000); // the styles themselves, which are managed (managed-exceptions.md)
    });
}
