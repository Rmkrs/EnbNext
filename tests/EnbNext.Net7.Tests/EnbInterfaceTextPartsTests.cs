using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Retail's StringClass (009CF040 / 009CF3D0 / 009CF2D0 / 009CF4B0 / 0048C500 / 0048CA70), the text style
/// 006BDA40 / 006BE0E0 / 0067F490 / 006D0F70 and the font text texture holder 006D8B90.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceTextPartsTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly uint _savedMask = EnbStringClass.TemporaryMask;
    private readonly EnbDX8Wrapper _dx8 = EnbMainViewOptionsApplyTests.Dx8();

    public EnbInterfaceTextPartsTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbStringClass.TemporaryMask = 0;
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbStringClass.TemporaryMask = _savedMask;
    }

    private static string S(EnbStringClass s) => Encoding.ASCII.GetString(s.Text);

    private static byte[] C(string s) => Encoding.ASCII.GetBytes(s + "\0");

    [Fact]
    public void TheDefaultStringIsTheSharedEmptyString()
    {
        var s = new EnbStringClass();
        Assert.False(s.HasBuffer);
        Assert.Equal(0, s.GetLength());
        Assert.Equal("", S(s));
    }

    [Fact]
    public void ACStringAssignMakesAHeapBufferOfItsSize()
    {
        var s = new EnbStringClass();
        s.AssignCString(C("abc"));
        Assert.Equal(4, s.Capacity);
        Assert.Equal(3, s.CachedLength);
        Assert.Equal(-1, s.TemporarySlot);
        Assert.Equal("abc", S(s));
        // A shorter text reuses the buffer.
        byte* before = s.Ptr;
        s.AssignCString(C("x"));
        Assert.True(before == s.Ptr);
        Assert.Equal(1, s.CachedLength);
        Assert.Equal("x", S(s));
    }

    [Fact]
    public void EnsureCapacityDropsTheTextOnlyWhenItGrowsAndAlwaysClearsTheLength()
    {
        var s = new EnbStringClass();
        s.AssignCString(C("hello"));
        s.EnsureCapacity(6);
        Assert.Equal("hello", S(s));
        Assert.Equal(0, s.CachedLength);
        byte* before = s.Ptr;
        s.SetLength(5);
        s.EnsureCapacity(10);
        Assert.Equal(10, s.Capacity);
        Assert.True(s.Ptr != before);
        Assert.Equal(0, s.CachedLength);
    }

    [Fact]
    public void GrowKeepsTheText()
    {
        var s = new EnbStringClass();
        s.AssignCString(C("hello"));
        s.Grow(20);
        Assert.Equal(20, s.Capacity);
        Assert.Equal("hello", S(s));
        Assert.Equal(0, s.CachedLength);
    }

    [Fact]
    public void AssignCountsAndCachesTheSourcesLength()
    {
        var a = new EnbStringClass();
        a.AssignCString(C("style"));
        a.SetLength(0);
        var b = new EnbStringClass();
        b.Assign(a);
        Assert.Equal(5, a.CachedLength);
        Assert.Equal(5, b.CachedLength);
        Assert.Equal("style", S(b));
        Assert.True(a.Ptr != b.Ptr);
    }

    [Fact]
    public void TemporaryBuffersComeFromTheEightSlotsAndFreeTheirBit()
    {
        var a = new EnbStringClass();
        var b = new EnbStringClass();
        a.SetBufferCapacity(10, true);
        b.SetBufferCapacity(0xF8, true);
        Assert.Equal(0, a.TemporarySlot);
        Assert.Equal(1, b.TemporarySlot);
        Assert.Equal(0xF8, a.Capacity);
        Assert.Equal(3u, EnbStringClass.TemporaryMask);
        a.Bytes[0] = (byte)'q';
        byte* slot = a.Ptr;
        a.Free();
        Assert.False(a.HasBuffer);
        Assert.Equal(2u, EnbStringClass.TemporaryMask);
        Assert.Equal(0, slot[0]);
        // 0xF9 is past the temporary size: a heap buffer.
        var c = new EnbStringClass();
        c.SetBufferCapacity(0xF9, true);
        Assert.Equal(-1, c.TemporarySlot);
        b.Free();
        Assert.Equal(0u, EnbStringClass.TemporaryMask);
    }

    [Fact]
    public void TheStyleResetWritesRetailsDefaults()
    {
        var st = new EnbTextStyle();
        Assert.Equal("NewStringInfo", S(st.Name));
        Assert.Equal(13, st.Name.CachedLength);
        Assert.Equal("", S(st.String08));
        Assert.Equal("space6", S(st.FontNames[0]));
        Assert.Equal("space6", S(st.FontNames[1]));
        Assert.Equal("WHITE", S(st.ColourNames[0]));
        Assert.Equal("BLACK", S(st.ColourNames[1]));
        Assert.Equal(1, st.Dword2C);
        Assert.Equal(3, st.Dword30);
        Assert.Equal(1f, st.F58);
        Assert.Equal(1f, st.F5C);
        Assert.Equal(0f, st.F50);
        Assert.Equal(1f, st.Pair74.A);
        Assert.Equal(-1f, st.Pair74.B);
        Assert.Equal("", S(st.NamesDC[3]));
        Assert.Equal(1, st.NamesDC[3].Capacity);
        var copy = new EnbTextStylePairCopy();
        st.Pair68.Name.AssignCString(C("shadow"));
        st.Pair68.A = 2f;
        copy.Pair.Assign(in st.Pair68);
        Assert.Equal("shadow", S(copy.Pair.Name));
        Assert.Equal(2f, copy.Pair.A);
        Assert.Equal(-1f, copy.Pair.B);
        st.Destroy();
        Assert.True(st.Destroyed);
        st.Destroy();
    }

    private sealed class EnbTextStylePairCopy
    {
        public EnbTextStyleNamedPair Pair = new();
    }

    [Fact]
    public void TheFontTextureHolderStartsWithA32SquareFormat7Texture()
    {
        int holders = EnbFontTextTexture.HoldersMade, textures = EnbFontTextTexture.TexturesMade;
        var h = new EnbFontTextTexture();
        Assert.Equal(0x20, h.Size);
        Assert.True(h.Text == null);
        Assert.Null(h.Font);
        Assert.NotNull(h.Texture);
        Assert.Equal(7, h.Texture!.Format);
        Assert.Equal(0x20, h.Texture.Width);
        Assert.Equal(0x20, h.Texture.Height);
        Assert.False(h.Texture.RecoveryRegistered);
        Assert.Equal(holders + 1, EnbFontTextTexture.HoldersMade);
        Assert.Equal(textures + 1, EnbFontTextTexture.TexturesMade);
    }
}
