using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The Font3D data maker: Get_Font3DData 0091E8E0 / Add_Font3DData 0091E980, the constructor 00982340,
/// Load_Font_Image 00982750, the grid measure 00982610, Minimize_Font_Image 00982420 (raw); and 00973870's NaN arms.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbFont3DDataLoadTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbTextStyleLoadFiles _files = new();
    private readonly EnbDX8Wrapper _dx8 = EnbTextStyleLoadFiles.Display(800, 600);

    public EnbFont3DDataLoadTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8, FileFactory = _files };
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    /// <summary>An uncompressed 32-bit top-down TGA: opaque white where <paramref name="opaque"/> says, else
    /// transparent black.</summary>
    private static byte[] Targa32(int width, int height, Func<int, int, bool> opaque)
    {
        var bytes = new byte[18 + width * height * 4];
        bytes[2] = 2;
        bytes[12] = (byte)width;
        bytes[13] = (byte)(width >> 8);
        bytes[14] = (byte)height;
        bytes[15] = (byte)(height >> 8);
        bytes[16] = 32;
        bytes[17] = 0x28;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (!opaque(x, y)) continue;
            int at = 18 + (y * width + x) * 4;
            bytes[at] = bytes[at + 1] = bytes[at + 2] = bytes[at + 3] = 0xFF;
        }
        return bytes;
    }

    private static float F(int n, int d) => (float)n / d;

    [Fact]
    public void AStripFontIsMeasuredByColumnsAndPackedIntoA128Square()
    {
        _files.AddBytes("strip.tga", Targa32(64, 4, (x, y) => (x is 1 or 2 or 5) && y == 3));
        var data = new EnbFont3DDataClass(_dx8, _files, "strip.tga");
        Assert.Equal("STRIP.TGA", data.Name);
        Assert.Equal(1, data.RefCount);
        Assert.Equal(4, data.CharHeight);
        Assert.Equal(2, data.CharWidths[0]);
        Assert.Equal(1, data.CharWidths[1]);
        Assert.Equal(0, data.CharWidths[2]);
        Assert.Equal(0, data.CharWidths[0x7F]);
        // Packed: code 0 at x 0, code 1 at x 2, then every empty code at x 3 (s = 0x80 for a width below 256).
        Assert.Equal(0f, data.UOffsetTable[0]);
        Assert.Equal(F(2, 128), data.UOffsetTable[1]);
        Assert.Equal(F(3, 128), data.UOffsetTable[2]);
        Assert.Equal(F(3, 128), data.UOffsetTable[0xFF]);
        Assert.All(data.VOffsetTable, v => Assert.Equal(0f, v));
        Assert.Equal(0.5f * F(2, 64), data.UWidthTable[0]);
        Assert.Equal(0.5f * F(1, 64), data.UWidthTable[1]);
        Assert.Equal(0f, data.UWidthTable[2]);
        Assert.Equal(F(4, 128) * 1f, data.VHeight);
        var device = (RecordingDX8Device)_dx8.Device;
        Assert.Contains((128, 128, 26u), device.ImageSurfaceRequests);
        Assert.NotNull(data.Texture);
        Assert.True(EnbFont3DDataClass.WorkingSurface.IsNull);
    }

    [Fact]
    public void AGridFontIsMeasuredByItsGlyphsAlphaThenPacked()
    {
        // 32 x 32 (not above 4 * 8): a 16 x 16 grid of 2 x 2 cells. 'A' (col 1, row 4) has (3, 9); 'B' has (4, 9), (5, 9).
        _files.AddBytes("grid.tga", Targa32(32, 32, (x, y) => y == 9 && x is 3 or 4 or 5));
        var data = new EnbFont3DDataClass(_dx8, _files, "grid.tga");
        Assert.Equal(2, data.CharHeight);
        Assert.Equal(1, data.CharWidths[0x41]);
        Assert.Equal(2, data.CharWidths[0x42]);
        // An empty cell's bounds stay crossed: right = min x, no width.
        Assert.Equal(0, data.CharWidths[0]);
        Assert.Equal(0, data.CharWidths[0x43]);
        Assert.Equal(0f, data.UOffsetTable[0x41]);
        Assert.Equal(F(1, 128), data.UOffsetTable[0x42]);
        Assert.Equal(F(3, 128), data.UOffsetTable[0x43]);
        Assert.Equal(0.25f * F(1, 32), data.UWidthTable[0x41]);
        Assert.Equal(0.25f * F(2, 32), data.UWidthTable[0x42]);
        Assert.Equal(0f, data.UWidthTable[0]);
        Assert.All(data.VOffsetTable, v => Assert.Equal(0f, v));
        Assert.Equal(0.25f * 0.0625f, data.VHeight);
    }

    [Fact]
    public void GetFont3DDataFindsTheNameWithoutCaseAndAddsAtTheHead()
    {
        _files.AddBytes("a.tga", Targa32(64, 4, (x, y) => x == 1));
        _files.AddBytes("b.tga", Targa32(64, 4, (x, y) => x == 2));
        var manager = EnbW3DAssetManager.Instance!;
        var a = manager.GetFont3DData("a.tga");
        Assert.Equal(2, a.RefCount);
        var again = manager.GetFont3DData("A.TGA");
        Assert.Same(a, again);
        Assert.Equal(3, a.RefCount);
        var b = manager.GetFont3DData("b.tga");
        Assert.Same(b, manager.Font3DDatas.Head!.Value4);
        Assert.Same(a, manager.Font3DDatas.Head.Next0!.Value4);
        Assert.Same(manager.Font3DDatas.Head.Next0, manager.Font3DDatas.Tail);
    }

    [Fact]
    public void TheTotalExtentsUnionTakesTheRawsUnorderedArms()
    {
        var text = new EnbRender2DTextRenderer(null);
        text.TotalExtents = new EnbRectClass(1f, 1f, 1f, 1f);
        text.UnionTotalExtents(new EnbRectClass(float.NaN, float.NaN, float.NaN, float.NaN));
        Assert.Equal(1f, text.TotalExtents.Left);
        Assert.True(float.IsNaN(text.TotalExtents.Top));
        Assert.Equal(1f, text.TotalExtents.Right);
        Assert.Equal(1f, text.TotalExtents.Bottom);
        text.TotalExtents = new EnbRectClass(float.NaN, float.NaN, float.NaN, float.NaN);
        text.UnionTotalExtents(new EnbRectClass(2f, 2f, 2f, 2f));
        Assert.True(float.IsNaN(text.TotalExtents.Left));
        Assert.Equal(2f, text.TotalExtents.Top);
        Assert.True(float.IsNaN(text.TotalExtents.Right));
        Assert.True(float.IsNaN(text.TotalExtents.Bottom));
        text.TotalExtents = new EnbRectClass(0f, 0f, 4f, 4f);
        text.UnionTotalExtents(new EnbRectClass(-1f, 1f, 5f, 3f));
        Assert.Equal(new EnbRectClass(-1f, 0f, 5f, 4f), text.TotalExtents);
    }
}
