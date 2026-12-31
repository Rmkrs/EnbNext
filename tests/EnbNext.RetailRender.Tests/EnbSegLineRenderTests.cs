using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>009BEB20 part 5: the line-space product, the per-chunk loop, the draw and the view restore.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSegLineRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbSegLineRenderTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
    }

    private static EnbMatrix3D Identity3 => new() { M11 = 1f, M22 = 1f, M33 = 1f };

    private List<string> Draws() =>
        _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();

    [Fact]
    public void TheLineSpaceTakesTheViewAsRowsAndAddsItsTranslationLast()
    {
        var view = new Matrix4x4(1f, 2f, 3f, 0f, 4f, 5f, 6f, 0f, 7f, 8f, 9f, 0f, 10f, 11f, 12f, 1f);
        var t = new EnbMatrix3D
        {
            M11 = 0.5f, M12 = 1.5f, M13 = 2.5f, M14 = 3.5f,
            M21 = -1f, M22 = 0.25f, M23 = 2f, M24 = -3f,
            M31 = 0.75f, M32 = -2f, M33 = 1.25f, M34 = 4f,
        };
        var m = EnbSegLineRendererClass.LineSpace(view, t);
        // V row 0 = (1, 4, 7, 10), row 1 = (2, 5, 8, 11), row 2 = (3, 6, 9, 12).
        Assert.Equal(((7f * 0.75f) + (4f * -1f)) + (1f * 0.5f), m.M11);
        Assert.Equal((((7f * 4f) + (4f * -3f)) + (1f * 3.5f)) + 10f, m.M14);
        Assert.Equal(((2f * 1.5f) + (5f * 0.25f)) + (8f * -2f), m.M22);
        Assert.Equal((((3f * 3.5f) + (6f * -3f)) + (9f * 4f)) + 12f, m.M34);
    }

    [Fact]
    public void OneChunkDrawsTheStripAndRestoresTheView()
    {
        var view = Matrix4x4.CreateTranslation(0f, 0f, 5f);
        _dx8.SetViewTransform(view);
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 0, Shader = 0 };
        Vector3[] pts = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(2f, 0.5f, 0f)];
        r.Render(Identity3, 3, pts, new EnbSphereClass(), null);
        var draws = Draws();
        Assert.Single(draws);
        Assert.Equal(view, _dx8.View);
        Assert.Equal(Matrix4x4.Identity, _dx8.World);
        Assert.NotNull(_dx8.CachedMaterial);
        // no texture: 0x10000 off; 0x80000 and 0x1800 off, 0x400 on.
        Assert.Equal(0x400u, _dx8.Shader);
        Assert.Equal(0u, r.Shader);
    }

    [Fact]
    public void ChunksShareTheirEndPoints()
    {
        _dx8.SetViewTransform(Matrix4x4.CreateTranslation(0f, 0f, 5f));
        // +0x1C = 6: (0x80 >> 6) + 1 = 3 points a chunk; 5 points -> starts 0 and 2.
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 0, Shader = 0, Word1C = 6 };
        Vector3[] pts = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(2f, 0.5f, 0f), new(3f, 0f, 0f), new(4f, 0.5f, 0f)];
        var colours = Enumerable.Repeat(new Vector4(1f, 1f, 1f, 1f), 5).ToArray();
        r.Render(Identity3, 5, pts, new EnbSphereClass(), colours);
        Assert.Equal(2, Draws().Count);
    }

    [Fact]
    public void NoColoursPastTheFirstChunkFaultOnTheRead()
    {
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 0, Shader = 0, Word1C = 6 };
        Vector3[] pts = [new(0f, 0f, 5f), new(1f, 0f, 5f), new(2f, 0.5f, 5f), new(3f, 0f, 5f), new(4f, 0.5f, 5f)];
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Render(Identity3, 5, pts, new EnbSphereClass(), null));
    }

    [Fact]
    public void AMappingModeAboveTwoFallsThrough()
    {
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 3u << 24, Shader = 0 };
        Vector3[] pts = [new(0f, 0f, 5f), new(1f, 0f, 5f)];
        r.Render(Identity3, 2, pts, new EnbSphereClass(), null);
        Assert.Single(Draws());
    }

    [Fact]
    public void AOnePointChunkNeverAdvancesTheStart()
    {
        // Retail's start + chunk - 1 stays at 0 with a chunk of one point: Render loops forever, as retail (not run).
        var r = new EnbSegLineRendererClass { Width = 1f, Bits = 0, Shader = 0, Word1C = 8 };
        Assert.Equal(1u, r.ChunkPointCount(2));
    }

    [Fact]
    public void TheFillWritesPositionColourAndUv()
    {
        var v = new[] { new EnbSegLineVertex { Position = new Vector3(1f, 2f, 3f), Colour = 0x80FF7F3Fu, U = 0.25f, V = 0.75f } };
        var bytes = new byte[0x2C];
        EnbSegLineRendererClass.FillVertices(bytes, v);
        float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(at));
        Assert.Equal((1f, 2f, 3f), (F(0), F(4), F(8)));
        Assert.Equal(0x80FF7F3Fu, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x18)));
        Assert.Equal((0.25f, 0.75f), (F(0x1C), F(0x20)));
    }
}
