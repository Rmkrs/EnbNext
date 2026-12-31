namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbGameSceneTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;

    public EnbGameSceneTests()
        => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private sealed class Probe(string? name, int classId) : EnbRenderObjClass
    {
        public override int GetNumPolys() => 0;
        public override EnbRenderObjClass Clone() => new Probe(name, classId);
        public override int GetClassId() => classId;
        public override string? GetName() => name;
    }

    [Fact]
    public void Constructor_0075ECF0_MakesTheManagerDefinitionAndCullingSystems()
    {
        var scene = new EnbGameScene(false);
        Assert.NotNull(scene.ProjectorManager);
        var d = scene.ShadowDefinition!;
        Assert.True(d.Byte08);
        Assert.False(d.Additive);
        Assert.Equal(0.75f, d.Intensity);
        Assert.Equal(3000f, d.Float14);
        Assert.Equal(0x40, d.TextureSize);
        Assert.NotNull(scene.StaticCullingSystem);
        Assert.NotNull(scene.DynamicCullingSystem);
        Assert.Equal(0x10002, scene.GetClassId());
        var bare = new EnbGameScene(true);
        Assert.Null(bare.ProjectorManager);
        Assert.Null(bare.ShadowDefinition);
        Assert.NotNull(bare.StaticCullingSystem);
    }

    [Fact]
    public void Add_0075F180_SortsByNameAndClass()
    {
        var scene = new EnbGameScene(true);
        var planet = new Probe("PLT_Earth", 5);
        var clouds = new Probe("Clouds_a", 0);
        var mesh = new Probe("box", 0);
        var hlod = new Probe("ship", 0x19);
        var other = new Probe("thing", 7);
        var land = new Probe("terrain", 0x23);
        foreach (var o in new[] { planet, clouds, mesh, hlod, other, land }) scene.AddRenderObject(o);
        Assert.Contains(planet, scene.PlanetList.Items());
        Assert.Contains(clouds, scene.CloudList.Items());
        Assert.DoesNotContain(clouds, scene.MeshList.Items());
        Assert.Contains(mesh, scene.MeshList.Items());
        Assert.Contains(hlod, scene.MeshList.Items());
        Assert.DoesNotContain(other, scene.MeshList.Items());
        Assert.Same(land, scene.Land);
        Assert.Contains(land, scene.MeshList.Items());
        Assert.Equal(3, planet.RefCount);
        Assert.Equal(2, other.RefCount);
        Assert.Equal(4, land.RefCount);
        scene.AddRenderObject(mesh);
        Assert.Equal(3, mesh.RefCount); // the render list and the mesh list; the second time links nothing and counts nothing (00965D80, 009D1040)
    }

    [Fact]
    public void Remove_0075F440_ReleasesEveryListAndTheLand()
    {
        var scene = new EnbGameScene(true);
        var planet = new Probe("plt1", 5);
        var land = new Probe(null, 0x23);
        scene.AddRenderObject(planet);
        scene.AddRenderObject(land);
        scene.RemoveRenderObject(planet);
        Assert.Equal(1, planet.RefCount);
        Assert.Empty(scene.PlanetList.Items());
        scene.RemoveRenderObject(land);
        Assert.Null(scene.Land);
        Assert.Equal(1, land.RefCount);
        var stranger = new Probe(null, 0x23);
        scene.RemoveRenderObject(stranger); // the 0x6A assert reports and goes on: +0xD8 released (none) and cleared
        Assert.Null(scene.Land);
    }

    [Fact]
    public void RemoveAll_0075F560_EmptiesTheListsTheRenderListAndTheLand()
    {
        var scene = new EnbGameScene(true);
        var objs = new[] { new Probe("plt", 1), new Probe("clouds", 1), new Probe("m", 0), new Probe("l", 0x23) };
        foreach (var o in objs) scene.AddRenderObject(o);
        scene.RemoveAllRenderObjects();
        Assert.Empty(scene.RenderList.Items());
        Assert.Empty(scene.MeshList.Items());
        Assert.Null(scene.Land);
        Assert.All(objs, o => Assert.Equal(1, o.RefCount));
    }

    [Fact]
    public void Add_00495070_RegistersRslCullingByFlags()
    {
        var scene = new EnbGameScene(true);
        var staticObj = new EnbRslRenderObjClass(0) { SceneFlags = 0x18 };
        var dynamicObj = new EnbRslRenderObjClass(0) { SceneFlags = 0x08 };
        var plain = new EnbRslRenderObjClass(0);
        scene.AddRenderObject(staticObj);
        scene.AddRenderObject(dynamicObj);
        scene.AddRenderObject(plain);
        Assert.Same(scene.StaticCullingSystem, staticObj.CullObject!.CullLink!.System);
        Assert.Same(scene.DynamicCullingSystem, dynamicObj.CullObject!.CullLink!.System);
        Assert.Null(plain.CullObject);
        scene.RemoveRenderObject(staticObj);
        scene.RemoveRenderObject(dynamicObj);
        Assert.Null(staticObj.CullObject.CullLink);
        Assert.Null(dynamicObj.CullObject.CullLink);
    }

    [Fact]
    public void Add_00495430_MakesTheProjectionTargetWithAManager()
    {
        var scene = new EnbGameScene(false);
        var receiver = new EnbRslRenderObjClass(0) { SceneFlags = 0x40 };
        scene.AddRenderObject(receiver);
        Assert.NotNull(receiver.ProjectionTarget);
        Assert.NotNull(receiver.CullObject);
        var caster = new EnbRslRenderObjClass(0) { SceneFlags = 0x20 };
        // The shadow source's render target (00498120 / 00926790) is made.
        Assert.Null(Record.Exception(() => scene.AddRenderObject(caster)));
    }

    [Fact]
    public void PreRender_0075F8B0_NeedsAManager()
    {
        var camera = new EnbCameraClass();
        new EnbGameScene(true).PreRenderProjectors(camera);
        var scene = new EnbGameScene(false);
        scene.PreRenderProjectors(camera);
        var land = new EnbLandClass();
        scene.AddRenderObject(land);
        scene.PreRenderProjectors(camera);
        Assert.Empty(land.Projectors.AsSpan().ToArray());
    }

    /// <summary>A projector without a material pass, so without anything to set up for it.</summary>
    private sealed class BareProjector : EnbTexProjectClass { public override void PreRender(in EnbMatrix3D cameraTransform) { } }

    /// <summary>00495990: what the camera sees in the dynamic system goes on one list, what it sees in the static one on another. A projector
    /// reaches the receivers of both, one the camera does not see gets none, and the lists give back every target.</summary>
    [Fact]
    public void PrePass_00495990_HasAListForEachSystem()
    {
        var scene = new EnbGameScene(false);
        var moving = new EnbRslRenderObjClass(0) { SceneFlags = 0x48 };
        var standing = new EnbRslRenderObjClass(0) { SceneFlags = 0x58 };
        var behind = new EnbRslRenderObjClass(0) { SceneFlags = 0x48 };
        foreach (var obj in new[] { moving, standing, behind })
        {
            scene.AddRenderObject(obj);
            float z = obj == behind ? 10f : -10f;
            obj.CullObject!.SetCullBox(new EnbAABoxClass { Center = new(0, 0, z), Extent = new(1f) });
        }
        Assert.Same(scene.DynamicCullingSystem, moving.CullObject!.CullLink!.System);
        Assert.Same(scene.StaticCullingSystem, standing.CullObject!.CullLink!.System);
        var projector = new BareProjector { Intensity = 1f, WorldBox = new EnbOBBoxClass { M11 = 1, M22 = 1, M33 = 1, Extent = new(50f) } };
        projector.Flags |= 0x60;
        projector.SetCullBox(new EnbAABoxClass { Extent = new(50f) }, true);
        scene.ProjectorManager!.AddDynamicProjector(projector);
        scene.ProjectorManager.DynamicProjectorsEnabled = true;
        var refs = (moving.ProjectionTarget!.RefCount, standing.ProjectionTarget!.RefCount);
        for (int pass = 0; pass < 2; pass++)
        {
            scene.ApplyProjectorsPrePass(new EnbCameraClass());
            Assert.Equal([projector], moving.ProjectionTarget.Projectors.Items());
            Assert.Equal([projector], standing.ProjectionTarget.Projectors.Items());
            Assert.Empty(behind.ProjectionTarget!.Projectors.Items());
            Assert.Equal(refs, (moving.ProjectionTarget.RefCount, standing.ProjectionTarget.RefCount));
        }
    }

    [Fact]
    public void Destructor_0075EED0_ReleasesEverything()
    {
        var scene = new EnbGameScene(false);
        var objs = new[] { new Probe("plt", 1), new Probe("x", 0), new Probe("l", 0x23) };
        foreach (var o in objs) scene.AddRenderObject(o);
        scene.ReleaseRef();
        Assert.All(objs, o => Assert.Equal(1, o.RefCount));
        Assert.Null(scene.ProjectorManager);
        Assert.Null(scene.StaticCullingSystem);
    }
}
