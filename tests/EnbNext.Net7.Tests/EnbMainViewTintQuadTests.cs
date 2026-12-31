using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's tinted quad 00510D40, from its raw asm and the presets 00930ED0 / 00930F60.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewTintQuadTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbMainViewTintQuadTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbDynamicVBAccess.GpuBuffer = null;
        EnbDynamicVBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbDynamicVBAccess.GpuBuffer = null;
        EnbDynamicVBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private byte[] VertexBytes() => ((RecordingDX8Device.Buffer)EnbDynamicVBAccess.GpuBuffer!.DeviceBuffer!).Bytes;

    [Fact]
    public void Presets_AreTwoMaterialsTheFirstWithDiffuseSourceOne()
    {
        var first = EnbVertexMaterialPresets.Presets[0]!;
        var second = EnbVertexMaterialPresets.Presets[1]!;
        Assert.Equal((1, false, true, 1), (first.DiffuseSource, first.Lighting, first.Dirty, first.RefCount));
        Assert.Equal((0, false, true, 1), (second.DiffuseSource, second.Lighting, second.Dirty, second.RefCount));
        Assert.Same(first, EnbVertexMaterialPresets.Get(0));
        Assert.Equal(2, first.RefCount);
    }

    [Fact]
    public void TintQuad_WritesTheFourCornersInTheChoppedColour()
    {
        EnbMainView.RenderTintQuad(new Vector3(0.5f, 0.25f, 1f));
        var bytes = VertexBytes();
        // r 127.5 -> 127, g 63.75 -> 63, b 255, a 0: b | a << 24 | r << 16 | g << 8.
        const uint Colour = 0x007F3FFF;
        float[,] corners = { { 1f, 1f }, { 1f, -1f }, { -1f, -1f }, { -1f, 1f } };
        for (int i = 0; i < 4; i++)
        {
            var at = bytes.AsSpan(i * 0x2C);
            Assert.Equal(corners[i, 0], BinaryPrimitives.ReadSingleLittleEndian(at));
            Assert.Equal(corners[i, 1], BinaryPrimitives.ReadSingleLittleEndian(at[4..]));
            Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(at[8..]));
            Assert.Equal(Colour, BinaryPrimitives.ReadUInt32LittleEndian(at[0x18..]));
        }
        Assert.Contains("DrawIndexedPrimitive 4 0 4 0 2", _device.Calls);
    }

    [Fact]
    public void TintQuad_ColourProductsRoundToFloatBeforeTheChopAndAreNotMasked()
    {
        // 0x3F810101 * 255 is 256.99999988 exactly; at 24-bit precision it rounds to 257.0, chopped 257, shifted into
        // the alpha byte. -0.5 * 255 = -127.5 chops to -127 and its sign bits cover the whole dword.
        EnbMainView.RenderTintQuad(new Vector3(BitConverter.UInt32BitsToSingle(0x3F810101), 0.25f, 0.5f));
        Assert.Equal(0x01013F7Fu, BinaryPrimitives.ReadUInt32LittleEndian(VertexBytes().AsSpan(0x18)));
        EnbDynamicVBAccess.GpuCursor = 0;
        EnbMainView.RenderTintQuad(new Vector3(0f, 0f, -0.5f));
        Assert.Equal(0xFFFFFF81u, BinaryPrimitives.ReadUInt32LittleEndian(VertexBytes().AsSpan(0x18)));
    }

    [Fact]
    public void TintQuad_SetsIdentityTransformsAndRestoresViewAndProjectionButNotWorld()
    {
        var view = Matrix4x4.CreateTranslation(1f, 2f, 3f);
        var world = Matrix4x4.CreateTranslation(4f, 5f, 6f);
        var projection = Matrix4x4.CreateScale(2f, 3f, 4f) with { M34 = 1f };
        _dx8.SetViewTransform(view);
        _dx8.SetWorldTransform(world);
        _dx8.SetTransformCached(3, Matrix4x4.Transpose(projection));
        int mark = _device.Calls.Count;

        EnbMainView.RenderTintQuad(new Vector3(1f, 1f, 1f));

        Assert.Equal(view, _dx8.View);
        Assert.Equal(Matrix4x4.Identity, _dx8.World);
        Assert.Equal(EnbMainView.ShaderC01134 | 7, _dx8.Shader);
        Assert.Same(EnbVertexMaterialPresets.Presets[0], _dx8.CachedMaterial);
        // The preset: 1 (its slot) + 1 (the cache); the handed-out reference was released.
        Assert.Equal(2, EnbVertexMaterialPresets.Presets[0]!.RefCount);
        var calls = _device.Calls.Skip(mark).ToList();
        Assert.Equal(2, calls.Count(c => c == "SetTransform 3"));
        Assert.Equal(projection, _device.GetTransform(3));
        int identityAt = calls.IndexOf("SetTransform 3");
        Assert.Equal(Matrix4x4.Identity, _device.Transforms[^2]);
        int drawAt = calls.FindIndex(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        Assert.True(identityAt >= 0 && identityAt < drawAt);
        Assert.Equal(0u, _dx8.ProjectionDword630);
        Assert.Equal(0u, _dx8.ProjectionDword5B0);
    }

    [Fact]
    public void TintQuad_ViewIdentityWhileDirtyComesBackAsASentIdentity()
    {
        _dx8.SetViewIdentity();
        EnbMainView.RenderTintQuad(Vector3.Zero);
        Assert.Equal(Matrix4x4.Identity, _dx8.View);
        Assert.Equal((EnbDX8DirtyMask)0, _dx8.Dirty & EnbDX8DirtyMask.ViewIdentity);
    }
}
