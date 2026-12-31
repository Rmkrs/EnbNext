using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>RObj2Texture::Render_TextureMap 00497700 with 00918260, 00926720 and the surface lock / unlock
/// 0094D780 / 0094D7E0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapIconPassTests : IDisposable
{
    private sealed class Model : EnbRenderObjClass
    {
        public int Lod;
        public readonly List<(int Lod, bool Hidden)> Renders = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetLodCount() => 4;
        public override int GetLodLevel() => Lod;
        public override void SetLodLevel(int level) => Lod = level;
        public override void GetObjectSphere(ref EnbSphereClass sphere)
        {
            sphere.Center = new Vector3(1f, 2f, 3f);
            sphere.Radius = 4f;
        }
        public override void Render(ref EnbRenderInfoClass rinfo) => Renders.Add((Lod, IsHidden()));
    }

    private static Vector3 T(EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    private static void Reset()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
    }

    public void Dispose() => Reset();

    private static (RecordingDX8Device Device, EnbDX8Wrapper Dx8) Setup(int width, int height)
    {
        Reset();
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 800;
        dx8.ResolutionHeight = 600;
        var back = new RecordingDX8Device.ByteSurface(width, height, 21);
        // Pixel 0 black, pixel 1 blue 5, pixel 2 green 1, the rest red 0x80 (B, G, R, A in memory).
        back.Bytes[4] = 5;
        back.Bytes[9] = 1;
        for (int i = 3 * 4; i < back.Bytes.Length; i += 4) back.Bytes[i + 2] = 0x80;
        device.BackBuffer = back;
        return (device, dx8);
    }

    [Fact]
    public void TheResolutionFractionsClampAndDivide()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device());
        EnbWW3D.ResolutionFractions(dx8, 400, 900, out float fx, out float fy);
        Assert.Equal(0.5f, fx);
        Assert.Equal(1.0f, fy);
        EnbWW3D.ResolutionFractions(dx8, -3, 150, out fx, out fy);
        Assert.Equal(0f, fx);
        Assert.Equal(0.25f, fy);
    }

    [Fact]
    public void TheOrthographicPassDrawsTheModelAndBuildsAClampedTexture()
    {
        var (device, dx8) = Setup(4, 2);
        var icon = new EnbRObj2Texture();
        icon.Construct(4, 2, 0, 0, 0, 0);
        var model = new Model { Lod = 1 };
        int calls = dx8.CallCount;
        var texture = icon.RenderTextureMap(model, null)!;

        Assert.Equal([(3, false)], model.Renders);
        Assert.Equal(1, model.Lod);
        Assert.False(model.IsHidden());
        var camera = icon.Camera!;
        Assert.Equal(1, camera.ProjectionType);
        Assert.Equal(new Vector2(-4f, -4f), camera.ViewPlaneMin);
        Assert.Equal(new Vector2(4f, 4f), camera.ViewPlaneMax);
        Assert.Equal(new Vector3(1f, 2f, 7f), T(camera.Transform));
        Assert.Equal(new Vector3(3f, 4f, 7f), T(icon.Light!.Transform));
        Assert.Equal(4f * 0.01f, camera.ZNear);
        Assert.Equal(40f, camera.ZFar);
        // The viewport stays scaled: retail writes back the camera's own scaled floats.
        Assert.Equal(Vector2.Zero, camera.ViewportMin);
        Assert.Equal(new Vector2(4f / 800f, 2f / 600f), camera.ViewportMax);
        Assert.Contains("GetBackBuffer 0 0", device.Calls);
        Assert.Contains("CopyRects 0 0 4 2 0 0", device.Calls);
        Assert.True(dx8.CallCount > calls);
        Assert.Equal(1, texture.AddressU);
        Assert.Equal(1, texture.AddressV);
        Assert.Equal(0, texture.MipFilter);
        Assert.Equal(1, model.RefCount);
        var pixels = device.Textures[^1].Levels[0];
        Assert.Equal(0, pixels[3]);
        Assert.Equal(0xFF, pixels[7]);
        Assert.Equal(0xFF, pixels[11]);
        Assert.Equal(0xFF, pixels[15]);
        Assert.Equal(0x80, pixels[14]);
    }

    [Fact]
    public void APerspectivePassKeepsMatchingClipPlanesAndConvertsTheFormat()
    {
        var (device, _) = Setup(4, 2);
        var icon = new EnbRObj2Texture();
        icon.Construct(4, 2, 0, 0, 0, 0);
        icon.Orthographic = false;
        icon.Format = 4;
        icon.Camera!.SetClipPlanes(0.5f, 20f);
        var sphere = new EnbSphereClass { Center = Vector3.Zero, Radius = 2f };
        int textures = device.Textures.Count;
        var texture = icon.RenderTextureMap(new Model(), sphere)!;
        var camera = icon.Camera;
        Assert.Equal(0, camera.ProjectionType);
        Assert.Equal(0.5f, camera.ZNear);
        Assert.Equal(20f, camera.ZFar);
        Assert.Equal(new Vector3(0f, 0f, 2f), T(camera.Transform));
        Assert.Equal(textures + 2, device.Textures.Count);
        Assert.Equal(1, texture.AddressU);
        Assert.Equal(EnbDX8Wrapper.FromD3DFormat(device.Textures[^1].GetLevelDesc(0).Format), texture.Format);
    }
}
