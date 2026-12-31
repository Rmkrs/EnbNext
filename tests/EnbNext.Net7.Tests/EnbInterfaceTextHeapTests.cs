using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using static EnbNext.Net7.Tests.EnbInterfaceTextTestSetup;

namespace EnbNext.Net7.Tests;

/// <summary>Every string a text element, its styles and its sounds take from the retail heap goes back where retail frees it (the
/// element's destructor 006D4FD0, 0067F490, 009CF4B0 at the end of each function with a stack string). These tests run alone, so the
/// heap's count is theirs.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceTextHeapTests : IDisposable
{
    private readonly Func<ReadOnlySpan<byte>, EnbAudioSoundEffect?> _savedCreate = EnbTextSoundList.CreateSoundEffect;
    private readonly EnbInterfaceTextTestSetup _text = new();

    public void Dispose()
    {
        EnbTextSoundList.CreateSoundEffect = _savedCreate;
        _text.Dispose();
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private int Life()
    {
        int asked = 0;
        EnbTextSoundList.CreateSoundEffect = name =>
        {
            asked += EnbStringClass.StrLen(name);
            return null;
        };
        var o = _text.Element("HELLO");
        o.Byte406 = 1;
        o.SetTextWidgetText(Z("A LONGER TEXT"), 0);
        o.SetTextWidgetText(Z("NEW"), 1);
        foreach (int direction in (int[])[0, 3, 4])
        {
            foreach (int type in (int[])[5, 0xA, 0x10, 0x14])
            {
                o.Fields270[0] = 400;
                o.StepEffect(new EnbTextEffect { Type = type, Direction = direction, Initial = 0f, Intensity = 1f, Speed = 1f });
            }
        }
        o.Style.Pair68.Name.AssignCString(Z("open"));
        o.Fields270[7] = 1;
        o.Field440 = 0;
        o.Fields270[0] = 0;
        o.Byte300 = 1;
        o.UpdateTimer();
        o.ReleaseRef();
        var style = new EnbTextStyle();
        style.Destroy();
        return asked;
    }

    [Fact]
    public void ATextElementGivesBackAllItsStrings()
    {
        Assert.Equal(4, Life());
        uint used = Used;
        for (int i = 0; i < 20; i++) Life();
        // Each made effect of the test holds a name of one byte that nothing frees: 1 + 8 + 4, twelve in a life.
        Assert.Equal(used + 20 * 12 * 13, Used);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFontChangeWhileALongerTextWaitsShowsNoText(bool dirty)
    {
        var o = _text.Element("HI");
        o.Effects[8] = new EnbTextEffect { Type = 4 };
        o.SetTextWidgetText(Z("A LONGER TEXT"), 2);
        Assert.Equal(1, o.Byte405);
        if (dirty) Dirty(13 + 8);
        // 006CE5D8 makes room for the waiting text, which drops the copy of the shown one.
        o.ChangeFont(0);
        Assert.Equal(1, o.TextTexture.HeldText.Length);
        o.ReleaseRef();
    }

    // Free blocks of this size are full of letters after it.
    private static void Dirty(uint bytes)
    {
        byte** p = stackalloc byte*[16];
        for (int i = 0; i < 16; i++)
        {
            p[i] = (byte*)EnbRetailHeap.AllocateMemory(bytes);
            new Span<byte>(p[i], (int)bytes).Fill((byte)'A');
        }
        for (int i = 0; i < 16; i++) EnbRetailHeap.FreeMemory(p[i]);
    }

    [Fact]
    public void CutTextsAndUnloadedStylesGiveTheirStringsBack()
    {
        var names = new EnbStringClass[4];
        for (int i = 0; i < 4; i++) names[i] = new EnbStringClass();
        var style = new EnbTextStyle();
        uint used = Used;
        EnbTextStyleManager.ReadNames("first,second,third,fourth\0"u8, names);
        Assert.Equal("first"u8.ToArray(), names[0].Text.ToArray());
        foreach (ref var name in names.AsSpan()) name.Free();
        Assert.Equal(used, Used);
        EnbTextStyleManager.ReadJustify("LEFT,TOP\0"u8, style);
        Assert.Equal(used, Used);
        style.Destroy();

        var files = EnbTextStyleLoadFiles.Minimal().Add("page.ini",
            "[STR-0]\r\nStringID=One\r\nString0=a text\r\nString1=more\r\nEffectOn=a,b\r\n[STR-1]\r\nStringID=Two\r\n[WRAP-0]\r\nStringID=Three\r\n");
        used = Used;
        _text.Manager.LoadStyles(files, "page.ini");
        Assert.NotNull(_text.Manager.FindStyle(Z("Two")));
        Assert.True(Used > used);
        _text.Manager.UnloadStyles(files, "page.ini");
        Assert.Null(_text.Manager.FindStyle(Z("Two")));
        Assert.Equal(used, Used);
    }

    [Fact]
    public void TheHolderFreesTheTextBeforeAndItsLast()
    {
        var holder = new EnbFontTextTexture();
        // The shared surface is made by the first text and made again, in the same size of block, by a wider one.
        holder.Build(_text.Font, Z("AB"), 0);
        uint used = Used - (3 + 4);
        holder.Build(_text.Font, Z("ABC"), 0);
        Assert.Equal(used + 4 + 4, Used);
        holder.Build(_text.Font, Z("ABCDEF"), 0);
        Assert.Equal(used + 7 + 4, Used);
        // Another holder keeps the shared surface.
        EnbFontTextTexture.HoldersMade++;
        holder.Destroy();
        Assert.Equal(used, Used);
    }
}
