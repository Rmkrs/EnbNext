using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The tiled screen sprite 00974420 and TextureClass over a surface 0094B5B0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceElementTiledSpriteTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = EnbMainViewOptionsApplyTests.Dx8();
    private readonly EnbW3DAssetManager _assets;

    public EnbInterfaceElementTiledSpriteTests()
    {
        _dx8.ResolutionWidth = 640;
        _dx8.ResolutionHeight = 480;
        _assets = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbW3DAssetManager.Instance = _assets;
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    /// <summary>The named texture made loaded with a width x height surface (format 2), as Get_Texture finds it.</summary>
    private EnbTextureClass Named(string name, int width, int height)
    {
        var t = _assets.GetTexture(name, 1, 0, true)!;
        t.Loaded = true;
        t.Surface = _dx8.CreateTexture(width, height, 2, 1, 0);
        t.Format = 2;
        t.Width = width;
        t.Height = height;
        return t;
    }

    private static Vector3 P(EnbInterfaceElementRenderObj e, int i) => e.Model!.Positions![i];

    private static Vector3 Screen(float x, float y) => new((x + x) - 1f, 1f - (y + y), 0f);

    [Fact]
    public void A300By100TextureIsThreeTilesOf128()
    {
        Named("tiles.tga", 300, 100);
        var e = new EnbScreenSpriteRenderObj("tiles.tga", 0f, 0f, false, false, false, -1, -1, false);
        Assert.Equal(12, e.FieldE0);
        Assert.Equal(6, e.NumPolys);
        Assert.Equal(EnbScreenSpriteRenderObj.PresetShaderC01138, e.Model!.Material!.Shaders[0]);
        Assert.Equal(0x10, (int)e.Model!.Bits & 0x10);
        float dw = 128f / 640f, dh = 100f / 480f;
        // tile 0 at pixel (0, 0), tile 2 at pixel 256 with tw = 44.
        Assert.Equal(Screen(0f, 0f), P(e, 0));
        Assert.Equal(Screen(dw, 0f), P(e, 1));
        Assert.Equal(Screen(0f, dh), P(e, 2));
        float tx2 = 256f / 640f;
        Assert.Equal(Screen(tx2, 0f), P(e, 8));
        Assert.Equal(Screen(tx2 + 44f / 640f, dh), P(e, 11));
        var uv = e.Model!.Material!.UVArrays[0]!;
        Assert.Equal(new Vector2(1f, 100f / 128f), uv[3]);
        Assert.Equal(new Vector2(44f / 128f, 0f), uv[9]);
        Assert.Equal(new Vector2(44f / 128f, 100f / 128f), uv[11]);
        var t0 = e.Model!.Material!.GetTexture(0, 0, 0)!;
        var t2 = e.Model!.Material!.GetTexture(4, 0, 0)!;
        Assert.NotSame(t0, t2);
        Assert.Equal(128, t2.Width);
        Assert.Equal(1, t2.AddressU);
        Assert.Equal(1, t2.AddressV);
        Assert.True(t2.Loaded);
    }

    [Fact]
    public void AGivenSizeAndCentringOverrideTheSurfaces()
    {
        Named("small.tga", 64, 64);
        var e = new EnbScreenSpriteRenderObj("small.tga", 0.5f, 0.5f, true, true, false, 32, 16, false);
        // T = 008C8F30(16) = 16: two tiles of 16.
        Assert.Equal(8, e.FieldE0);
        Assert.Equal(EnbScreenSpriteRenderObj.PresetShaderC01180, e.Model!.Material!.Shaders[0]);
        float x = 0.5f - (32f / 640f) * 0.5f, y = 0.5f - (16f / 480f) * 0.5f;
        Assert.Equal(Screen(x, y), P(e, 0));
        Assert.Equal(Screen(16f / 640f + x, y), P(e, 4));
    }

    [Fact]
    public void TheCloneOfAMultiTileSpriteTakesThePastBlockPath()
    {
        Named("wide.tga", 300, 100);
        var e = new EnbScreenSpriteRenderObj("wide.tga", 0f, 0f, false, false, false, -1, -1, false);
        var clone = Assert.IsType<EnbScreenSpriteRenderObj>(e.Clone());
        // 00975230's description holds 3 per-polygon entries: polygons 3..5 read null.
        Assert.NotNull(clone.Model!.Material!.GetTexture(0, 0, 0));
        Assert.Null(clone.Model!.Material!.GetTexture(4, 0, 0));
    }

    [Fact]
    public void TheTextureOverASurfaceTakesItsSizeAndFormat()
    {
        var surface = EnbSurfaceClass.Create(_dx8, 32, 16, 2);
        var t = EnbTextureClass.CreateFromSurface(_dx8, surface, 1);
        Assert.Equal(32, t.Width);
        Assert.Equal(16, t.Height);
        Assert.Equal(2, t.Format);
        Assert.Equal(0, t.MipFilter);
        Assert.True(t.Loaded);
        Assert.True(t.Byte0F);
        Assert.False(t.AllowCompression);
        Assert.Equal(1, t.Pool);
        Assert.NotNull(t.Surface);
    }
}
