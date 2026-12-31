using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The box render objects' draw: the setup 009988E0, the release 00998980 and the draw 009989D0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbBoxRenderObjDrawTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbBoxRenderObjDrawTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
    }

    public void Dispose()
    {
        EnbBoxRenderObjClass.ReleaseDraw();
        EnbBoxRenderObjClass.DisplayMask = 0;
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
    }

    private static EnbW3dBox Bytes(Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x10u);
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return new EnbW3dBox(bytes);
    }

    [Fact]
    public void TheSetupMakesTheMaterialAndTheReleaseDropsIt()
    {
        EnbBoxRenderObjClass.InitDraw();
        var m = EnbBoxRenderObjClass.BoxMaterial!;
        Assert.True(EnbBoxRenderObjClass.DrawInitialized);
        Assert.Equal(0x884B3u, EnbBoxRenderObjClass.BoxShader);
        Assert.Equal(Vector3.Zero, m.GetAmbient());
        Assert.Equal(Vector3.Zero, m.GetDiffuse());
        Assert.Equal(Vector3.One, m.GetEmissive());
        Assert.Equal(1f, m.GetOpacity());
        Assert.Equal(0f, m.Material.Power);
        EnbBoxRenderObjClass.ReleaseDraw();
        Assert.Null(EnbBoxRenderObjClass.BoxMaterial);
        Assert.False(EnbBoxRenderObjClass.DrawInitialized);
    }

    [Fact]
    public void ADrawTakesTheTextureOffTheStageWithOneReference()
    {
        EnbBoxRenderObjClass.InitDraw();
        var box = new EnbAABoxRenderObjClass(Bytes(Vector3.Zero, Vector3.One));
        box.SetCollisionType(1);
        EnbBoxRenderObjClass.DisplayMask = uint.MaxValue;
        var before = EnbW3DAssetManager.Instance!.GetTexture("before.tga", 0, 0, true)!;
        int own = before.RefCount;
        _dx8.SetTexture(0, before);
        Assert.Equal(own + 1, before.RefCount);
        box.DrawBox();
        Assert.Null(_dx8.CachedTextures[0]);
        Assert.Equal(own, before.RefCount);
    }

    [Fact]
    public void TheColourChopsEachChannel()
    {
        // 0.25 * 255 = 63.75 -> 63, 0.5 * 255 = 127.5 -> 127.
        Assert.Equal(0x3FFF7F3Fu, EnbBoxRenderObjClass.PackColour(new Vector3(1f, 0.5f, 0.25f), 0.25f));
    }

    [Fact]
    public void TheCornersScaleTheUnitTable()
    {
        var bytes = new byte[8 * 0x2C];
        EnbBoxRenderObjClass.WriteBoxVertices(bytes, new Vector3(1f, 2f, 3f), new Vector3(0.5f, 1f, 2f), 0x11223344u);
        float F(int v, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(v * 0x2C + at));
        uint U(int v, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(v * 0x2C + at));
        Assert.Equal((1.5f, 3f, 5f), (F(0, 0), F(0, 4), F(0, 8)));
        Assert.Equal((0.5f, 1f, 1f), (F(6, 0), F(6, 4), F(6, 8)));
        Assert.Equal((1.5f, 1f, 1f), (F(7, 0), F(7, 4), F(7, 8)));
        Assert.Equal((0x3F13CD3Au, 0xBF13CD3Au, 0x3F13CD3Au), (U(3, 0xC), U(3, 0x10), U(3, 0x14)));
        Assert.Equal(0x11223344u, U(5, 0x18));
        Assert.Equal(36, EnbBoxRenderObjClass.BoxIndices.Length);
        Assert.Equal((ushort)7, EnbBoxRenderObjClass.BoxIndices[35]);
    }

    [Fact]
    public void TheDrawNeedsTheSetupAndTheMaskThenDrawsTwelveTriangles()
    {
        var box = new EnbAABoxRenderObjClass(Bytes(new Vector3(1f, 2f, 3f), Vector3.One));
        EnbBoxRenderObjClass.DisplayMask = 0xFFFFFFFFu;
        box.DrawBox();
        Assert.DoesNotContain(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

        EnbBoxRenderObjClass.InitDraw();
        EnbBoxRenderObjClass.DisplayMask = 0;
        box.DrawBox();
        Assert.DoesNotContain(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

        EnbBoxRenderObjClass.DisplayMask = 0xFFFFFFFFu;
        Assert.NotEqual(0u, (uint)box.GetCollisionType());
        box.DrawBox();
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Single(draws);
        Assert.StartsWith("DrawIndexedPrimitive 4 0 8 ", draws[0]);
        Assert.EndsWith(" 12", draws[0]);
        Assert.Same(EnbBoxRenderObjClass.BoxMaterial, _dx8.CachedMaterial);
        Assert.Null(_dx8.CachedTextures[0]);
    }
}
