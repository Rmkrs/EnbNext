using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The interface layout map DAT_00BE67BC (006C4C80 / 006C4F50), LoadInterfaceLayoutIni 006C52B0 and its release
/// 006C55B0 with the key 006C4A80, and the style manager's file load 006C1500 / unload 006C1AA0 with the style read
/// 006C0430 (006C2340 / 006C2890 / 006C2A10).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceLayoutIniTests
{
    private static byte[] C(string s) => Encoding.Latin1.GetBytes(s + "\0");

    private static string Text(EnbStringClass s) => Encoding.Latin1.GetString(s.Text);

    private const string Panel =
        "[BASE]\r\nFontType=space6\r\nBlendType=additive\r\nWidth=12.5\r\n" +
        "[STR-0]\r\nTemplate0=BASE\r\nStringID=Title\r\nColor=WHITE\r\nAltColor=BLACK\r\nJustify=LEFT,BOTTOM\r\n" +
        "Offset=3,4\r\nRotate90=1\r\nSoundOnID=click\r\nSoundOnVol=0.5\r\nEffectOn=a,b,,d\r\n" +
        "String0=Hello\r\nString2=World\r\n" +
        "[STR-1]\r\nStringID=Title\r\nWidth=99\r\n" +
        "[WRAP-0]\r\nStringID=Body\r\nAltBlendType=ALPHA_TEST\r\nString1=Late\r\n";

    private static (EnbTextStyleManager Manager, EnbTextStyleLoadFiles Files) Setup(string name = "Panel.ini")
    {
        var files = EnbTextStyleLoadFiles.Minimal().Add(name, Panel).Add("fc_default.ini", "[STR-0]\r\nStringID=Default\r\n");
        var manager = EnbTextStyleLoadFiles.Manager(files, 800, 600);
        return (manager, files);
    }

    [Fact]
    public void TheStyleReadFollowsTheTemplateAndEachKey()
    {
        var (m, files) = Setup();
        var saved = EnbTextStyleManager.Instance;
        EnbTextStyleManager.Instance = m;
        try
        {
            m.LoadStyles(files, "panel.ini");
            var s = m.FindStyle(C("Title"))!;
            Assert.Equal("Title", Text(s.Name));
            Assert.Equal("space6", Text(s.FontNames[0]));
            Assert.Equal(2, s.Dword14);
            Assert.Equal(12.5f, s.F4C);
            Assert.Equal("WHITE", Text(s.ColourNames[0]));
            Assert.Equal("BLACK", Text(s.ColourNames[1]));
            Assert.Equal(3, s.Dword2C);
            Assert.Equal(2, s.Dword30);
            Assert.Equal(3f, s.F34);
            Assert.Equal(4f, s.F38);
            Assert.Equal(1, s.Byte64);
            Assert.Equal("click", Text(s.Pair68.Name));
            Assert.Equal(0.5f, s.Pair68.A);
            Assert.Equal(-1f, s.Pair68.B);
            Assert.Equal("a", Text(s.Names8C[0]));
            Assert.Equal("b", Text(s.Names8C[1]));
            Assert.Equal("", Text(s.Names8C[2]));
            Assert.Equal("d", Text(s.Names8C[3]));
            // String1 is missing: a miss, and String2 is appended after a space.
            Assert.Equal("Hello World", Text(s.String08));
            var w = m.FindStyle(C("Body"))!;
            Assert.Equal(6, w.Dword18);
            // String0 is missing, so String1 is appended to the empty text with its space.
            Assert.Equal(" Late", Text(w.String08));
        }
        finally
        {
            EnbTextStyleManager.Instance = saved;
        }
    }

    [Fact]
    public void ADuplicateStringIdKeepsTheFirstStyle()
    {
        var (m, files) = Setup();
        var saved = EnbTextStyleManager.Instance;
        EnbTextStyleManager.Instance = m;
        try
        {
            m.LoadStyles(files, "panel.ini");
            Assert.Equal(12.5f, m.FindStyle(C("Title"))!.F4C);
            Assert.Equal(2, m.Styles.Count);
        }
        finally
        {
            EnbTextStyleManager.Instance = saved;
        }
    }

    [Fact]
    public void BlendTypeAndJustifyMatchTheirNames()
    {
        var t = new EnbStringClass();
        t.AssignCString(C("Multiply"));
        Assert.Equal(3, EnbTextStyleManager.BlendType(ref t));
        t.AssignCString(C("none"));
        Assert.Equal(0, EnbTextStyleManager.BlendType(ref t));
        var style = new EnbTextStyle();
        EnbTextStyleManager.ReadJustify(C("RANDOM"), style);
        Assert.Equal(5, style.Dword2C);
        Assert.Equal(0, style.Dword30);
    }

    [Fact]
    public void TheKeyIsLowerCasedInTheCLocale()
    {
        Assert.Equal("fc_panel.ini", EnbInterfaceLayoutMap.LowerKey(C("FC_Panel.INI")));
        Assert.Equal("\u00c9x", EnbInterfaceLayoutMap.LowerKey(new byte[] { 0xC9, (byte)'X', 0 }));
    }

    [Fact]
    public void TheMapCountsUsesAndLoadsAndUnloadsOnTheFirstAndLast()
    {
        var (m, files) = Setup();
        var saved = EnbTextStyleManager.Instance;
        EnbTextStyleManager.Instance = m;
        try
        {
            var map = new EnbInterfaceLayoutMap(files);
            Assert.Equal(193, map.Files.BucketCount);
            Assert.NotNull(m.FindStyle(C("Default")));
            Assert.Equal(1, map.Files.Find("fc_default.ini")!.UseCount);

            int asked = files.Asked.Count;
            map.Load(files, C("PANEL.ini"));
            Assert.Equal(asked + 1, files.Asked.Count);
            Assert.Equal("panel.ini", files.Asked[^1]);
            map.Load(files, C("panel.INI"));
            Assert.Equal(asked + 1, files.Asked.Count);
            var entry = map.Files.Find("panel.ini")!;
            Assert.Equal(2, entry.UseCount);
            Assert.NotNull(m.FindStyle(C("Body")));

            map.Load(files, C(""));
            Assert.Equal(2, map.Files.Count);

            map.Release(files, C("Panel.ini"));
            Assert.Equal(1, entry.UseCount);
            Assert.NotNull(m.FindStyle(C("Title")));
            map.Release(files, C("Panel.ini"));
            Assert.Null(map.Files.Find("panel.ini"));
            Assert.Equal(1, map.Files.Count);
            Assert.Null(m.FindStyle(C("Title")));
            Assert.Null(m.FindStyle(C("Body")));
            Assert.NotNull(m.FindStyle(C("Default")));

            // An unknown name changes nothing.
            map.Release(files, C("other.ini"));
            Assert.Equal(1, map.Files.Count);

            map.Load(files, C("panel.ini"));
            map.Destroy(files);
            Assert.Equal(0, map.Files.Count);
            Assert.Equal(0, m.Styles.Count);
        }
        finally
        {
            EnbTextStyleManager.Instance = saved;
        }
    }

    [Fact]
    public void EraseKeyUnlinksEveryNodeOfTheKey()
    {
        var map = new EnbLegoHashMap<EnbInterfaceLayoutEntry>(100);
        map.Set("a", new EnbInterfaceLayoutEntry { Name = "a" });
        map.Set("b", new EnbInterfaceLayoutEntry { Name = "b" });
        var replaced = new EnbInterfaceLayoutEntry { Name = "a2" };
        map.Set("a", replaced);
        Assert.Equal(2, map.Count);
        Assert.Same(replaced, map.Find("a"));
        Assert.Equal(1, map.EraseKey("a"));
        Assert.Equal(0, map.EraseKey("a"));
        Assert.Equal(1, map.Count);
        Assert.NotNull(map.Find("b"));
    }
}
