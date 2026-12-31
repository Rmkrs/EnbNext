using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>WW3D Render2DClass (0096F7C0, 0096FD40, 0096FDF0, 0096FB80, 00970650, 0096FE80, 009721E0).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRender2DRendererTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbRectClass _savedScreen = EnbRender2DRenderer.ScreenResolution;
    private readonly bool _savedBias = EnbRender2DRenderer.BiasEnabled;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbRender2DRendererTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make(), ResolutionWidth = 1024, ResolutionHeight = 768 };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbRender2DRenderer.ScreenResolution = _savedScreen;
        EnbRender2DRenderer.BiasEnabled = _savedBias;
    }

    [Fact]
    public void TheWrapperInitSetsTheScreenRectangleTo800By600()
    {
        Assert.Equal(800f, EnbRender2DRenderer.ScreenResolution.Right);
        Assert.Equal(600f, EnbRender2DRenderer.ScreenResolution.Bottom);
        Assert.Equal(0f, EnbRender2DRenderer.ScreenResolution.Left);
    }

    [Fact]
    public void TheConstructorKeepsTheDefaultShaderAndSixtySlotsPerVector()
    {
        var r = new EnbRender2DRenderer(null);
        Assert.Equal((0x8441Bu & 0xFFFFA4B7u) | 0x184A7u, r.Shader);
        Assert.Equal(1f, r.ScaleX);
        Assert.Equal(0x3C, r.Vertices.VectorMax);
        Assert.False(r.Indices.IsAllocated);
        Assert.Equal(10, r.Colors.GrowthStep);
    }

    [Fact]
    public void TheCoordinateRangeAndTheBiasFollowTheRawOrder()
    {
        EnbRender2DRenderer.BiasEnabled = true;
        EnbRender2DRenderer.SetScreenResolution(new EnbRectClass(0f, 0f, 640f, 480f));
        var r = new EnbRender2DRenderer(null);
        r.SetCoordinateRange(new EnbRectClass(0f, 0f, 640f, 480f));
        float sx = 2f / 640f, sy = -2f / 480f;
        Assert.Equal(sx, r.ScaleX);
        Assert.Equal(sy, r.ScaleY);
        Assert.Equal(-(sx * 0f) - 1f, r.OffsetX);
        Assert.Equal(1f - (0f * sy), r.OffsetY);
        Assert.Equal((-0.5f / (640f * 0.5f)) + r.OffsetX, r.BiasedOffsetX);
        Assert.Equal((-0.5f / (480f * -0.5f)) + r.OffsetY, r.BiasedOffsetY);
        var v = r.ConvertVert(320f, 240f);
        Assert.Equal((320f * sx) + r.BiasedOffsetX, v.X);
    }

    [Fact]
    public void QuadIndicesFlipWithTheScaleSign()
    {
        var r = new EnbRender2DRenderer(null);
        r.SetCoordinateRange(new EnbRectClass(0f, 0f, 640f, 480f)); // sx * sy < 0
        r.AddQuadIndices(4, false);
        Assert.Equal(new ushort[] { 4, 5, 6, 6, 5, 7 }, r.Indices.Items()[..6]);
        r.Reset();
        r.AddQuadIndices(0, true);
        Assert.Equal(new ushort[] { 1, 0, 2, 1, 2, 3 }, r.Indices.Items()[..6]);
    }

    [Fact]
    public void TheIndexVectorGrowsByTenPastItsSixtySlots()
    {
        var r = new EnbRender2DRenderer(null);
        for (int q = 0; q < 11; q++) r.AddQuadIndices((ushort)(q * 4), false);
        Assert.Equal(66, r.Indices.ActiveCount);
        Assert.Equal(70, r.Indices.VectorMax);
        Assert.True(r.Indices.IsAllocated);
    }

    [Fact]
    public void NothingIsDrawnWithoutIndicesOrWhenHidden()
    {
        var r = new EnbRender2DRenderer(null);
        r.Render();
        AddQuad(r);
        r.IsHidden = true;
        r.Render();
        Assert.Empty(_device.Calls);
    }

    [Fact]
    public void RenderDrawsTheQuadsAndRestoresTheViewAndTheProjection()
    {
        var view = Matrix4x4.CreateTranslation(1f, 2f, 3f);
        _dx8.SetViewTransform(view);
        var r = new EnbRender2DRenderer(null) { ZValue = 0.25f };
        AddQuad(r);
        r.Render();
        var calls = _device.Calls;
        int viewport = calls.IndexOf("SetViewport");
        int draw = calls.FindIndex(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        Assert.True(viewport >= 0 && draw > viewport);
        Assert.Equal(2, calls.Count(c => c == "SetTransform 3"));
        Assert.Equal(new EnbDX8Viewport { X = 0, Y = 0, Width = 1024, Height = 768, MinZ = 0f, MaxZ = 1f }, _device.Viewports[0]);
        Assert.Equal(view, _dx8.View);
        Assert.Equal(0, (int)(_dx8.Dirty & EnbDX8DirtyMask.ViewIdentity));
        Assert.Equal(Matrix4x4.Identity, _device.Transforms[0]);
        Assert.Equal(r.Shader, _dx8.Shader);
        Assert.NotNull(_dx8.CachedMaterial);
    }

    private static void AddQuad(EnbRender2DRenderer r)
    {
        ushort start = (ushort)r.Vertices.ActiveCount;
        r.AddQuadIndices(start, false);
        for (int i = 0; i < 4; i++)
        {
            int v = r.Vertices.UninitializedAdd();
            r.Vertices[v] = r.ConvertVert(i, i * 2);
            int t = r.UVCoordinates.UninitializedAdd();
            r.UVCoordinates[t] = new Vector2(i * 0.25f, 0f);
            int c = r.Colors.UninitializedAdd();
            r.Colors[c] = 0xFF00FF00u;
        }
    }
}
