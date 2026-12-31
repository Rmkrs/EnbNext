using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The screen element (vtable 00B1281C) and the screen sprite 00974CD0 (vtable 00B12618) on the walled UI
/// element 00976320.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceElementSpriteTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = EnbMainViewOptionsApplyTests.Dx8();

    public EnbInterfaceElementSpriteTests()
    {
        _dx8.ResolutionWidth = 640;
        _dx8.ResolutionHeight = 480;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private EnbTextureClass Texture(int format)
    {
        var t = EnbTextureClass.CreateBlank(_dx8, 8, 8, 2, 1, 0, false);
        t.Format = format;
        return t;
    }

    private static Vector3 P(EnbInterfaceElementRenderObj e, int i) => e.Model!.Positions![i];

    [Fact]
    public void TheQuadIsTheTexturesPixelSizeInClipSpace()
    {
        var texture = Texture(3);
        var e = new EnbScreenSpriteRenderObj(texture, 0.25f, 0.5f, false, false, false, false);
        float sw = 8f / 640f, sh = 8f / 480f;
        float x2 = sw + 0.25f, y2 = sh + 0.5f;
        Assert.Equal(1f, e.Aspect);
        Assert.Equal(4, e.FieldE0);
        Assert.Equal(2, e.NumPolys);
        Assert.Equal(0, e.FieldE4);
        Assert.Equal(new Vector3(-0.5f, 0f, 0f), P(e, 0));
        Assert.Equal(new Vector3((x2 + x2) - 1f, 0f, 0f), P(e, 1));
        Assert.Equal(new Vector3(-0.5f, 1f - (y2 + y2), 0f), P(e, 2));
        Assert.Equal(new Vector3((x2 + x2) - 1f, 1f - (y2 + y2), 0f), P(e, 3));
        var uv = e.Model!.Material!.UVArrays[0]!;
        Assert.Equal(new Vector2(0f, 0f), uv[0]);
        Assert.Equal(new Vector2(1f, 0f), uv[1]);
        Assert.Equal(new Vector2(0f, 1f), uv[2]);
        Assert.Equal(new Vector2(1f, 1f), uv[3]);
        // 00974BD0's odd parity: the first triangle has its last two indices swapped, the second does not.
        Assert.Equal(new ushort[] { 0, 2, 1, 1, 2, 3 }, e.Model.PolygonIndices.AsSpan(0, 6).ToArray());
        Assert.Equal(EnbScreenSpriteRenderObj.PresetShaderC0116C, e.Model!.Material!.Shaders[0]);
        Assert.Same(texture, e.Model!.Material!.Textures[0]);
        Assert.Equal(0, (int)e.Model!.Bits & 0x10);
        Assert.Equal(7, (int)e.Model!.Bits & 7);
    }

    [Fact]
    public void CentringSubtractsHalfTheScreenSize()
    {
        var e = new EnbScreenSpriteRenderObj(Texture(3), 0.5f, 0.5f, true, false, false, false);
        float sw = 8f / 640f, sh = 8f / 480f;
        float x = 0.5f - sw * 0.5f, y = 0.5f - sh * 0.5f;
        Assert.Equal(new Vector3((x + x) - 1f, 1f - (y + y), 0f), P(e, 0));
    }

    [Theory]
    [InlineData(2, false, false, false, EnbScreenSpriteRenderObj.PresetShaderC01138)]
    [InlineData(24, false, false, false, EnbScreenSpriteRenderObj.PresetShaderC01138)]
    [InlineData(3, false, false, false, EnbScreenSpriteRenderObj.PresetShaderC0116C)]
    [InlineData(25, false, false, false, EnbScreenSpriteRenderObj.PresetShaderC0116C)]
    [InlineData(2, false, false, true, EnbScreenSpriteRenderObj.PresetShaderC0116C)]
    [InlineData(2, true, false, false, EnbScreenSpriteRenderObj.PresetShaderC01180)]
    [InlineData(3, false, true, false, (EnbScreenSpriteRenderObj.PresetShaderC0116C & 0xFFFFE7FFu) | 0x400u)]
    public void TheShaderFollowsTheFlagsAndTheFormat(int format, bool preset, bool white, bool noSwitch, uint expected)
    {
        var e = new EnbScreenSpriteRenderObj(Texture(format), 0f, 0f, false, preset, white, noSwitch);
        Assert.Equal(expected, e.Model!.Material!.Shaders[0]);
        Assert.Equal(white ? 1 : 0, e.PeekMaterialInfo()!.VertexMaterials.Count);
    }

    [Fact]
    public void TheCloneKeepsTheClassTheAspectAndTheQuad()
    {
        var e = new EnbScreenSpriteRenderObj(Texture(2), 0.1f, 0.2f, false, false, true, false);
        e.SetAspect(0.75f);
        var clone = Assert.IsType<EnbScreenSpriteRenderObj>(e.Clone());
        Assert.Equal(7, clone.GetClassId());
        Assert.Equal(0.75f, clone.Aspect);
        for (int i = 0; i < 4; i++) Assert.Equal(P(e, i), P(clone, i));
    }

    [Fact]
    public void ThePositionAndTheResetUseTheScreenMapping()
    {
        var e = new EnbScreenSpriteRenderObj(Texture(3), 0f, 0f, false, false, false, false);
        e.SetAspect(0.75f);
        e.SetPosition(new Vector3(0.5f, 0.25f, 9f));
        float t = 0.75f * 0.25f;
        Assert.Equal(1f, e.Transform.M14);
        Assert.Equal(-(t + t), e.Transform.M24);
        Assert.Equal(0f, e.Transform.M34);
        e.SetVertexPosition(1, 0.5f, 0.5f, 3f);
        Assert.Equal(new Vector3(0f, 0.75f - (0.375f + 0.375f), 0f), P(e, 1));
        int slot = e.SlotIdsA4[0];
        e.ResetElement();
        Assert.Equal(0, e.NumPolys);
        Assert.Equal(0, e.FieldE0);
        Assert.Equal(slot, e.SlotIdsA4[0]);
        Assert.Equal(0, (int)e.Model!.Bits & 0x10);
    }
}
