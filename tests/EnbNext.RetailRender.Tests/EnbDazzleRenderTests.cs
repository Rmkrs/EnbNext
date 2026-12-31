using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbDazzleRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbDazzleRenderTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make(), ResolutionWidth = 800, ResolutionHeight = 600 };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDazzleTables.Reset();
        EnbDazzleLayer.Active = null;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        _dx8.ResolutionWidth = 800;
        _dx8.ResolutionHeight = 600;
        EnbDazzleTables.InitFromIni(EnbRetailIniDocument.Parse(
            "[Dazzles_List]\n0=Sun\n[Sun]\nDazzleTextureName=dazzle.tga\nHaloTextureName=halo.tga\n" +
            "DazzleScaleX=0.1\nDazzleScaleY=0.2\nHaloScaleX=0.3\nHaloScaleY=0.4\n" +
            "DazzleColor=1,0.5,0.25\nHaloColor=0.5,1,2\nRadius=3\n"));
        EnbDazzleTables.Lensflares =
        [
            new EnbLensflareClass
            {
                TextureName = "flare.tga",
                FlareCount = 2,
                Locations = [0.5f, -1.5f],
                Sizes = [0.25f, 0.125f],
                Colors = [1f, 1f, 1f, 3f, 0.5f, 0.1f],
                UVs = [0f, 0f, 0.5f, 0.5f, 0.5f, 0.5f, 1f, 1f],
            },
        ];
        EnbDazzleTables.LensflareCount = 1;
        EnbDazzleTables.Types[0]!.LensflareIndex = 0;
    }

    public void Dispose()
    {
        EnbDazzleTables.Reset();
        EnbDazzleLayer.Active = null;
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
    }

    private static EnbDazzleRenderObjClass MakeDazzle(float intensity, float halo)
    {
        var d = new EnbDazzleRenderObjClass(0)
        {
            DazzleScale = 2f,
            Size = 0.5f,
            Intensity = intensity,
            HaloIntensity = halo,
            ScreenPosition = new Vector3(0.1f, 0.2f, 0.3f),
            ProjectedPosition = new Vector4(0.1f, 0.2f, 0.3f, 1f),
        };
        d.SetTransform(EnbMatrix3D.Identity);
        return d;
    }

    private static (float X, float Y, float Z, uint C, float U, float V) Vertex(ReadOnlySpan<byte> vb, int i)
    {
        var at = vb.Slice(i * 0x2C, 0x2C);
        return (BinaryPrimitives.ReadSingleLittleEndian(at), BinaryPrimitives.ReadSingleLittleEndian(at[4..]),
            BinaryPrimitives.ReadSingleLittleEndian(at[8..]), BinaryPrimitives.ReadUInt32LittleEndian(at[0x18..]),
            BinaryPrimitives.ReadSingleLittleEndian(at[0x1C..]), BinaryPrimitives.ReadSingleLittleEndian(at[0x20..]));
    }

    [Fact]
    public void TheColourPackClampsAndChops()
    {
        Assert.Equal(0xFFCC6633u, EnbDazzleRender.PackColour(0.8f, 0.4f, 0.2f));
        // 0.3 * 255 = 76.5 chops to 76; 1.2 clamps to 1.0.
        Assert.Equal(0xFF4C99FFu, EnbDazzleRender.PackColour(0.5f * 0.6f, 0.6f, 1.2f));
    }

    [Fact]
    public void TheLensFlareCornersFollow0096A420()
    {
        var flare = EnbDazzleTables.Lensflares[0]!;
        var bytes = new byte[8 * 0x2C];
        int count = 0;
        var pos = new Vector3(0.3f, 0.4f, 0.7f);
        EnbDazzleRender.RenderLensflare(flare, bytes, ref count, 1f, 2f, 0.5f, pos);
        Assert.Equal(8, count);
        float len = MathF.Sqrt(0.3f * 0.3f + 0.4f * 0.4f) + 1f;
        float a = -1.5f * 0.3f, b = -1.5f * 0.4f, s = len * 0.125f, c = s * 1f, d = s * 2f;
        var v4 = Vertex(bytes, 4);
        Assert.Equal((c + a, b - d, 0.7f), (v4.X, v4.Y, v4.Z));
        Assert.Equal((0.5f, 0.5f), (v4.U, v4.V));
        Assert.Equal(EnbDazzleRender.PackColour(1.5f, 0.25f, 0.05f), v4.C);
        Assert.Equal(0xFFFF3F0Cu, v4.C);
        var v5 = Vertex(bytes, 5);
        Assert.Equal((c + a, d + b, 1f, 0.5f), (v5.X, v5.Y, v5.U, v5.V));
        var v6 = Vertex(bytes, 6);
        Assert.Equal((a - c, d + b, 1f, 1f), (v6.X, v6.Y, v6.U, v6.V));
        var v7 = Vertex(bytes, 7);
        Assert.Equal((a - c, b - d, 0.5f, 1f), (v7.X, v7.Y, v7.U, v7.V));
        Assert.Equal(0xFF7F7F7Fu, Vertex(bytes, 0).C);
    }

    [Fact]
    public void TheLayerDrawsHaloThenDazzleThenFlaresAndRestoresTheTransforms()
    {
        var layer = new EnbDazzleLayer();
        var d = MakeDazzle(0.8f, 0.6f);
        layer.Lists[0] = d;
        d.OnLayer = true;
        var camera = new EnbCameraClass();
        _dx8.SetWorldTransform(Matrix4x4.CreateTranslation(1f, 2f, 3f));
        EnbDazzleRender.RenderLayer(layer, camera);

        // The draws: halo (2 triangles), dazzle (2), flares (4), each over the flare count + 4 vertices.
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Equal(["DrawIndexedPrimitive 4 0 12 0 2", "DrawIndexedPrimitive 4 0 12 0 2", "DrawIndexedPrimitive 4 0 12 0 4"], draws);
        Assert.Equal(8, _dx8.IndexBaseVertex);
        Assert.Equal(EnbDazzleTables.HaloShader, _dx8.Shader);
        Assert.Same(EnbDazzleTables.Lensflares[0]!.Texture, _dx8.CachedTextures[0]);
        Assert.NotNull(EnbDazzleTables.Types[0]!.HaloTexture);
        Assert.NotNull(EnbDazzleTables.Types[0]!.DazzleTexture);

        // The projection: identity for the draws, then the saved one back.
        int last = _device.Calls.FindLastIndex(c => c == "SetTransform 3");
        var projections = _device.Calls.Select((c, i) => (c, i)).Where(x => x.c.StartsWith("SetTransform", StringComparison.Ordinal)).ToList();
        Assert.True(projections.Count >= 2);
        Assert.Equal(Matrix4x4.Identity, _device.Transforms[^2]);
        Assert.Equal(_device.GetTransform(3), _device.Transforms[^1]);
        Assert.True(last > 0);
        // The world cache written back, both identity bits cleared, both matrices to send.
        Assert.Equal(Matrix4x4.CreateTranslation(1f, 2f, 3f), _dx8.World);
        Assert.Equal(0u, (uint)(_dx8.Dirty & (EnbDX8DirtyMask.WorldIdentity | EnbDX8DirtyMask.ViewIdentity)));

        // The layer list cleared.
        Assert.Null(layer.Lists[0]);
        Assert.False(d.OnLayer);

        // The vertices: dazzle at 0..3, halo at 4..7, flares at 8..15.
        var vb = ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Lock(0, 0, 0);
        float aspectY = 800f / 600f;
        float sx = 0.1f * 2f, sy = 0.2f * 2f * aspectY, s = 0.5f;
        var v0 = Vertex(vb, 0);
        Assert.Equal((sx * s + 0.1f, s * -sy + 0.2f, 0.3f), (v0.X, v0.Y, v0.Z));
        Assert.Equal(0xFFCC6633u, v0.C);
        var v2 = Vertex(vb, 2);
        Assert.Equal((0.1f - sx * s, 0.2f - s * -sy, 1f, 1f), (v2.X, v2.Y, v2.U, v2.V));
        float hx = 0.3f, hy = 0.4f * aspectY;
        var h1 = Vertex(vb, 5);
        Assert.Equal((hx + 0.1f, hy + 0.2f, 1f, 0f), (h1.X, h1.Y, h1.U, h1.V));
        Assert.Equal(0xFF4C99FFu, h1.C);
        var h3 = Vertex(vb, 7);
        Assert.Equal((-hx + 0.1f, -hy + 0.2f, 0f, 1f), (h3.X, h3.Y, h3.U, h3.V));
        var f0 = Vertex(vb, 8);
        float len = MathF.Sqrt(0.1f * 0.1f + 0.2f * 0.2f) + 1f;
        float fs = len * 0.25f;
        Assert.Equal((fs * 1f + 0.5f * 0.1f, 0.5f * 0.2f - fs * aspectY, 0.3f), (f0.X, f0.Y, f0.Z));
        Assert.Equal(EnbDazzleRender.PackColour(0.8f, 0.8f, 0.8f), f0.C);
    }

    [Fact]
    public void ADrawLeavesTheTextureThatWasSetWithTheReferencesOfItsOwners()
    {
        var before = EnbW3DAssetManager.Instance!.GetTexture("before.tga", 0, 0, true)!;
        int own = before.RefCount;
        (int, int, int) first = default;
        for (int i = 0; i < 3; i++)
        {
            _dx8.SetTexture(0, before);
            Assert.Equal(own + 1, before.RefCount);
            var layer = new EnbDazzleLayer();
            layer.Lists[0] = MakeDazzle(0.8f, 0.6f);
            EnbDazzleRender.RenderLayer(layer, new EnbCameraClass());
            Assert.Equal(own, before.RefCount);
            // The last one, the flare's, is on the stage; the two others have no more than their type.
            var type = EnbDazzleTables.Types[0]!;
            var now = (type.HaloTexture!.RefCount, type.DazzleTexture!.RefCount, EnbDazzleTables.Lensflares[0]!.Texture!.RefCount);
            if (i == 0) first = now;
            Assert.Equal(first, now);
            Assert.Equal((own, own, own + 1), now);
        }
    }

    [Fact]
    public void NothingToDrawRetiresTheBufferWithoutTouchingTheTransforms()
    {
        var layer = new EnbDazzleLayer();
        var d = MakeDazzle(0f, 0f);
        layer.Lists[0] = d;
        var camera = new EnbCameraClass();
        EnbDazzleRender.RenderLayer(layer, camera);
        Assert.DoesNotContain(_device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        Assert.Null(layer.Lists[0]);
        Assert.False(EnbDynamicVBAccess.GpuInUse);
    }

    [Fact]
    public void OnlyTheHaloDrawsAtBaseVertexZero()
    {
        var layer = new EnbDazzleLayer();
        layer.Lists[0] = MakeDazzle(0f, 0.6f);
        EnbDazzleRender.RenderLayer(layer, new EnbCameraClass());
        var draws = _device.Calls.Where(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToList();
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 0 2"], draws);
        Assert.Equal(0, _dx8.IndexBaseVertex);
        Assert.Equal(EnbDazzleTables.DazzleShader, _dx8.Shader);
        Assert.Same(EnbDazzleTables.Types[0]!.HaloTexture, _dx8.CachedTextures[0]);
        Assert.Null(EnbDazzleTables.Types[0]!.DazzleTexture);
    }

    [Fact]
    public void NoCameraDrawsNothing()
    {
        var layer = new EnbDazzleLayer();
        layer.Lists[0] = MakeDazzle(0.8f, 0.6f);
        EnbDazzleRender.RenderLayer(layer, null);
        Assert.Empty(_device.Calls);
        Assert.NotNull(layer.Lists[0]);
    }
}
