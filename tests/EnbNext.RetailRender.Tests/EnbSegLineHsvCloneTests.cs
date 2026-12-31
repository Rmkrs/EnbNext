using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>0048B7B0's HSV-shifted branch and SegmentedLineClass Clone 009694E0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSegLineHsvCloneTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _manager;

    public EnbSegLineHsvCloneTests()
    {
        _manager = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        EnbW3DAssetManager.Instance = _manager;
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private EnbTextureClass? Entry(string name)
    {
        foreach (var e in _manager.NamedTextures())
            if (e.Name == name) return e.Texture;
        return null;
    }

    [Fact]
    public void Hsv_0048B7B0_AMissRegistersThePlainTextureAndRecoloursIt()
    {
        float[] hsv = [10f, 0f, 0f];
        var shifted = EnbSegmentedLineClass.GetTextureWithHsv("Beam", hsv, 0)!;
        var plain = Entry("beam")!;
        Assert.NotSame(plain, shifted);
        Assert.Equal(1, plain.RefCount); // the table's count only: 0048CB40 gave a result
        Assert.Same(shifted, Entry(EnbTableTexts.Recolor("Beam", hsv)));
        Assert.Equal(2, shifted.RefCount);
        // a hit of the key: reference + 1, nothing new made
        Assert.Same(shifted, EnbSegmentedLineClass.GetTextureWithHsv("BEAM", hsv, 0));
        Assert.Equal(3, shifted.RefCount);
    }

    [Fact]
    public void Hsv_0048B7B0_ARegisteredPlainTextureIsReused()
    {
        var plain = _manager.GetTexture("glow", 0, 0, true)!;
        Assert.Equal(2, plain.RefCount);
        var shifted = _manager.GetTextureWithHsv("Glow", [0f, 0.5f, 0f], 0)!;
        Assert.NotSame(plain, shifted);
        Assert.Equal(2, plain.RefCount);
    }

    [Fact]
    public void Hsv_0048B7B0_ABangNameRecoloursToNothingAndReturnsThePlainOne()
    {
        // 0048CB40 refuses a name starting with '!': the plain texture gets reference + 1 and is returned.
        var t = _manager.GetTextureWithHsv("!fx", [0f, 0f, 0.5f], 0)!;
        Assert.Same(Entry("!fx"), t);
        Assert.Equal(2, t.RefCount);
    }

    [Fact]
    public void Hsv_0048B7B0_NoNameIsNull()
    {
        Assert.Null(_manager.GetTextureWithHsv(null, [5f, 0f, 0f], 0));
        Assert.Null(_manager.GetTextureWithHsv("", [5f, 0f, 0f], 0));
    }

    [Fact]
    public void Hsv_0048B7B0_InsideTheWindowIsThePlainGetTexture()
    {
        var t = EnbSegmentedLineClass.GetTextureWithHsv("Plain", [1f, 0.01f, -0.01f], 0)!;
        Assert.Same(Entry("plain"), t);
        Assert.Equal(2, t.RefCount);
    }

    [Fact]
    public void Clone_009694E0_CopiesTheLineAndHasItsOwnPointBlock()
    {
        var line = new EnbSegmentedLineClass();
        line.SetPoints(3, [Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
        line.SetSubdivisionLevels(2);
        line.ScreenSize = 5f;
        line.LineRenderer.Opacity = 0.25f;
        line.LineRenderer.TextureTileFactor = 3f;
        var clone = (EnbSegmentedLineClass)line.Clone();
        Assert.Equal(0x1C, clone.GetClassId());
        Assert.Equal(2u, clone.SubdivisionLevel);
        Assert.Equal(5f, clone.ScreenSize);
        unsafe { Assert.True(line.PointLocations.Data != clone.PointLocations.Data); }
        Assert.Equal(line.PointLocations.Capacity, clone.PointLocations.Capacity);
        Assert.Equal(3, clone.PointLocations.Count);
        Assert.Equal(0.25f, clone.LineRenderer.Opacity);
        Assert.Equal(3f, clone.LineRenderer.TextureTileFactor);
        Assert.NotSame(line.LineRenderer, clone.LineRenderer);
        Assert.Equal([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], clone.PointLocations.Entries.ToArray());
        // retail shares the block and frees it twice: here neither line sees the other's points, and each frees its own
        clone.SetPoint(1, new Vector3(7f, 8f, 9f));
        Assert.Equal(Vector3.UnitX, line.PointLocations[1]);
        line.ReleaseRef();
        Assert.Equal(new Vector3(7f, 8f, 9f), clone.PointLocations[1]);
        clone.ReleaseRef();
        unsafe { Assert.True(line.PointLocations.Data == null && clone.PointLocations.Data == null); }

        // without points there is no block
        var none = (EnbSegmentedLineClass)new EnbSegmentedLineClass().Clone();
        unsafe { Assert.True(none.PointLocations.Data == null); }
        none.ReleaseRef();
    }

    [Fact]
    public void SetPoints_00968EF0_GrowsToTheCountAndEmptiesFirst()
    {
        var line = new EnbSegmentedLineClass();
        line.SetPoints(6, new Vector3[6]);
        Assert.Equal(6, line.PointLocations.Capacity); // 0 + 4 is below the count: the count
        Assert.Equal(6, line.PointLocations.Count);
        line.SetPoints(2, [Vector3.One, Vector3.One]);
        Assert.Equal(4, line.PointLocations.Capacity); // 6 / 4 = 1 > 0: emptied (vt+4(0)), then grown by 4
        Assert.Equal(2, line.PointLocations.Count);
        line.SetPoints(1, [Vector3.Zero]); // one point: nothing
        Assert.Equal(2, line.PointLocations.Count);
    }
}
