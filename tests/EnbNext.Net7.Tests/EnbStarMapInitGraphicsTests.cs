using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>StarMapObjectPresentationInitializeGraphics 007BEF50 with 0051A6F0 / 007BF770 and the 00B069B8 element
/// (007BF470 / 007BF450).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapInitGraphicsTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.CurrentCamera = null;
        EnbWW3D.StaticSortList = null;
        EnbWW3D.SortingRenderer = null;
    }

    private sealed class Model : EnbRenderObjClass
    {
        public readonly List<EnbMatrix3D> Transforms = [];
        public readonly List<EnbMatrix3D> RenderedWith = [];
        public Vector2 Bounds;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetNumBones() => 0;
        public override void GetObjectSphere(ref EnbSphereClass sphere)
        {
            sphere.Center = new Vector3(1f, 2f, 3f);
            sphere.Radius = 4f;
        }
        public override void SetTransform(in EnbMatrix3D m)
        {
            Transforms.Add(m);
            base.SetTransform(in m);
        }
        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            RenderedWith.Add(Transform);
            Bounds = rinfo.Camera.ViewPlaneMax;
        }
    }

    private sealed class Presentation(EnbClientGameObject? obj) : EnbStarMapObjectPresentation
    {
        public int Calls;
        public override EnbClientGameObject? GetGameObject()
        {
            Calls++;
            return obj;
        }
    }

    private static RecordingDX8Device Setup()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        dx8.ResolutionWidth = 800;
        dx8.ResolutionHeight = 600;
        device.BackBuffer = new RecordingDX8Device.ByteSurface(0x100, 0x100, 21);
        return device;
    }

    private static (EnbClientGameObject Obj, Model Model) Ship(byte type)
    {
        var obj = new EnbClientGameObject { ObjectId = 1, ObjectType = type };
        var model = new Model();
        obj.SetRenderObj(model, -1, 1f);
        var start = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = 10f,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = 20f,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = 30f,
        };
        model.SetTransform(in start);
        model.Transforms.Clear();
        return (obj, model);
    }

    private static unsafe void SetNavigationByte14(EnbClientGameObject obj, byte value) =>
        EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 0f, 0, 0, value);

    [Fact]
    public void ARotatedModelImageGoesOnANewElementAndTheTransformComesBack()
    {
        var device = Setup();
        var (obj, model) = Ship(3);
        SetNavigationByte14(obj, 0);
        var p = new Presentation(obj);
        p.InitializeGraphics();

        Assert.Equal(2, p.Calls);
        // The rotation first, the saved transform last (the icon pass's proxy sets the wrapped model's in between).
        Assert.Equal(3, model.Transforms.Count);
        Assert.Equal(30f, model.Transforms[^1].M34);
        Assert.Equal(new Vector2(4f * 0.70710677f, 4f * 0.70710677f), model.Bounds);
        var r = model.Transforms[0];
        Assert.Equal(-4.371138828673793e-8f, r.M11);
        Assert.Equal(-1f, r.M12);
        Assert.Equal(1f, r.M21);
        Assert.Equal(-4.371138828673793e-8f, r.M22);
        Assert.Equal(1f, r.M33);
        Assert.Equal(0f, r.M14);
        Assert.Single(model.RenderedWith);
        Assert.Equal(-1f, model.RenderedWith[0].M12);
        Assert.Equal(new Vector3(10f, 20f, 30f), new Vector3(model.Transform.M14, model.Transform.M24, model.Transform.M34));
        Assert.Equal(1f, model.Transform.M11);

        // The small size (byte +0x14 clear) and the sphere radius * 0.70710677f, centred on the model's sphere.
        Assert.Contains("CopyRects 0 0 128 128 0 0", device.Calls);
        var texture = p.Texture!;
        Assert.Equal(1, texture.RefCount);
        Assert.Equal(1, texture.AddressU);

        var element = Assert.IsType<EnbStarMapIconElementRenderObj>(p.Element);
        Assert.Equal(1, element.RefCount);
        Assert.Equal(4, element.StaticSortLevel);
        Assert.Equal((EnbMeshModelBits)0, element.Model!.Bits & (EnbMeshModelBits)0x10);
        Assert.Equal(-1.0f, p.Field34);
        var test = default(EnbRayCollisionTest);
        Assert.False(element.CastRay(ref test));
    }

    [Fact]
    public void TheNavigationByteSelectsTheLargeSize()
    {
        var device = Setup();
        var (obj, _) = Ship(3);
        SetNavigationByte14(obj, 1);
        new Presentation(obj).InitializeGraphics();
        EnbNavigationData.Delete(obj.Address);
        Assert.Contains("CopyRects 0 0 256 256 0 0", device.Calls);

        device = Setup();
        (obj, _) = Ship(3);
        new Presentation(obj).InitializeGraphics();
        Assert.Contains("CopyRects 0 0 128 128 0 0", device.Calls);
    }

    [Fact]
    public void AnInorganicPlayerShipUsesThePreviewSphere()
    {
        Setup();
        var (obj, model) = Ship(1);
        obj.Byte0FC = true;
        var p = new Presentation(obj);
        p.InitializeGraphics();
        Assert.False(obj.Byte0FC);
        Assert.NotNull(p.Texture);
        // r = (75 * 0.70710677f) * 1.5: the orthographic camera's bounds.
        float r = 75f * 0.70710677f;
        r *= 1.5f;
        Assert.Single(model.RenderedWith);
        Assert.Equal(new Vector2(r, r), model.Bounds);
    }

    [Fact]
    public void AnElementAlreadyThereLeavesEverything()
    {
        var (obj, model) = Ship(3);
        var p = new Presentation(obj);
        var existing = new EnbStarMapIconElementRenderObj(2, 4);
        p.Element = existing;
        p.InitializeGraphics();
        Assert.Same(existing, p.Element);
        Assert.Equal(0, p.Calls);
        Assert.Empty(model.Transforms);
    }

    [Fact]
    public void NoObjectOrNoRenderObjectReportsAndReturns()
    {
        var lines = new List<int>();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        var p = new Presentation(null);
        p.InitializeGraphics();
        var bare = new Presentation(new EnbClientGameObject { ObjectType = 3 });
        bare.InitializeGraphics();
        Assert.Equal([0x100, 0x102], lines);
        Assert.Null(p.Element);
        Assert.Null(bare.Texture);
    }
}
