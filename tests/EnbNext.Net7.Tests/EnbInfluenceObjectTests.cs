using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The influence / nebula object 007E87C0 (004061A4's target): its rooms, fog fields, the 0x137 object's material,
/// the vtable slots 007E8520 / 007E8550 / 007E8620 / 007E8650 and the destructor 007E9380.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInfluenceObjectTests
{
    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private static EnbMeshClass Mesh(string name, float size, EnbVertexMaterialClass? material = null, uint shader = 0)
    {
        var model = new EnbMeshModelClass
        {
            Name = name,
            VertexCount = 3,
            PolygonCount = 1,
            PolygonIndices = [0, 1, 2],
            Positions = [new(-size, -size, 0f), new(size, 0f, 0f), new(0f, size, size)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.CurrentMaterial.Shaders[0] = shader;
        if (material is not null) model.MaterialInfo.VertexMaterials.Add(material);
        return new EnbMeshClass { Model = model };
    }

    private const string Nebula =
        "[Room]\nFogColorR=255\nFogColorG=128\nFogColorB=7\nFogNearRange=10\nFogFarRange=2000.5\n" +
        "[Between]\nSkyBoxColorR=51\nSkyBoxColorG=102\nSkyBoxColorB=204\nFogColorR=1\nFogColorG=2\nFogColorB=3\nFogNearRange=5\n";

    private static float Unpack(int v) => (float)(v * (double)BitConverter.Int32BitsToSingle(0x3B808081));

    private static (IEnbFileFactory Files, EnbVertexMaterialClass Material, List<EnbMeshClass> Made) Assets()
    {
        var files = new EnbRetailStaticMeshesTests.Files("nebula.ini", Encoding.Latin1.GetBytes(Nebula));
        var material = new EnbVertexMaterialClass();
        var made = new List<EnbMeshClass>();
        var assets = new EnbW3DAssetManager { FileFactory = files };
        // No BASE-311 in basset.ini: 006F51D0 makes "missing" (00B93CE0) through the asset manager.
        assets.AddPrototype(new Proto("missing", () =>
        {
            var mesh = Mesh("NEBFX", 1f, material, 0xFFFFFFFFu);
            made.Add(mesh);
            var holder = new EnbHLodClass("NEBFX", [mesh], 1);
            mesh.ReleaseRef();
            return holder;
        }));
        EnbW3DAssetManager.Instance = assets;
        return (files, material, made);
    }

    private static EnbHLodClass Rooms(out EnbMeshClass boundary, out EnbMeshClass extra)
    {
        boundary = Mesh(".nebula_root", 2f);
        var hlod = new EnbHLodClass("NEB", [boundary], 1);
        extra = Mesh("EXTRA", 1f);
        hlod.AddSubObjectToBone(extra, 0);
        return hlod;
    }

    [Fact]
    public void TheConstructorBuildsTheRoomsTheFogAndTheNebulaMaterial()
    {
        var (files, material, made) = Assets();
        var reports = new List<(uint, uint, int)>();
        var hlod = Rooms(out var boundary, out _);
        int materialRefs = material.RefCount;
        var neb = new EnbInfluenceObject(null, 9, hlod, EnbRetailIniDocument.Parse(""), files, (m, f, l) => reports.Add((m, f, l)));

        Assert.Empty(reports);
        Assert.Equal(9, neb.Word24);
        Assert.Equal(-1, neb.Node.Id);
        Assert.Equal(4u, neb.Node.Flags);
        Assert.Equal(1, neb.RoomCount);
        var room = Assert.Single(neb.Rooms!)!;
        Assert.Same(room, neb.Room0);
        Assert.True(room.LeaveAnswer);
        Assert.Equal(3, room.RefCount); // made, the system's Add_Object, +0x7C
        Assert.Equal(1, neb.RoomSystem.ObjectCount);
        Assert.NotNull(room.CullLink);
        // The additional model wrapped Room00 in an HLOD; the lod model is its boundary (a clone, named as the root).
        var wrapped = Assert.IsType<EnbHLodClass>(room.RenderObject);
        Assert.Equal("Room00", wrapped.GetName());
        var mesh = Assert.IsType<EnbMeshClass>(room.BoundaryMesh);
        Assert.NotSame(boundary, mesh);
        Assert.Equal(".nebula_root", mesh.GetName());
        Assert.Equal(mesh.GetBoundingBox().Center, room.CullBox.Center);
        Assert.Equal(mesh.GetBoundingBox().Extent, room.CullBox.Extent);
        Assert.Null(neb.CurrentRoom);
        Assert.False(neb.RoomsPlaced);

        Assert.Equal(new Vector3(Unpack(255), Unpack(128), Unpack(7)), neb.RoomFogColour);
        Assert.Equal(10f, neb.RoomFogNear);
        Assert.Equal(2000.5f, neb.RoomFogFar);
        Assert.Equal(new Vector3(Unpack(1), Unpack(2), Unpack(3)), neb.BetweenFogColour);
        Assert.Equal(5f, neb.BetweenFogNear);
        Assert.Equal(1f, neb.BetweenFogFar);

        Assert.IsType<EnbHLodClass>(neb.NebulaObject);
        Assert.Equal(new Vector3(Unpack(51), Unpack(102), Unpack(204)), material.GetEmissive());
        Assert.Equal(materialRefs, material.RefCount); // 004061A4 never releases it; the port does
        Assert.Equal((0xFFFFFFFFu & ~0x1800u) | 0x400u, Assert.Single(made).Model!.CurrentMaterial.Shaders[0]);

        neb.Destroy();
        Assert.Null(neb.Rooms);
        Assert.Null(neb.Room0);
        Assert.Null(neb.NebulaObject);
        Assert.Equal(0, room.RefCount);
        Assert.Null(room.RenderObject);
        Assert.Equal(0, neb.RoomSystem.ObjectCount);
    }

    [Fact]
    public void AnObjectThatIsNotAnHLodReportsAndMakesNoRooms()
    {
        var (files, material, _) = Assets();
        var reports = new List<(uint, uint, int)>();
        var neb = new EnbInfluenceObject(null, 0, Mesh("PLAIN", 1f), EnbRetailIniDocument.Parse(""), files, (m, f, l) => reports.Add((m, f, l)));
        Assert.Equal([(0x00B6E944u, 0x00BA15E0u, 0x119)], reports);
        Assert.Null(neb.Rooms);
        Assert.Null(neb.Room0);
        Assert.Equal(0, neb.RoomCount);
        Assert.Equal(new Vector3(Unpack(51), Unpack(102), Unpack(204)), material.GetEmissive());
        neb.Destroy();
    }

    [Fact]
    public void ALodModelNamedNeitherWayIsNoBoundaryAndARoomWithoutOneThrows()
    {
        var (files, _, _) = Assets();
        var hlod = new EnbHLodClass("NEB", [Mesh("NEB.HULL", 1f)], 1);
        // 007E87C0 calls the room boundary's vt+0x50 untested: retail faults, so does the port.
        Assert.Throws<NullReferenceException>(() =>
            new EnbInfluenceObject(null, 0, hlod, EnbRetailIniDocument.Parse(""), files, (_, _, _) => { }));
        Assert.True(EnbInfluenceRoom.AsciiEqualsIgnoreCase(".RootTransform", ".roottransform"));
        Assert.False(EnbInfluenceRoom.AsciiEqualsIgnoreCase("Ä", "ä"));
    }

    [Fact]
    public void TheTrackedObjectGivesTheSphereAndItsRemovalClearsIt()
    {
        var (files, _, _) = Assets();
        var neb = new EnbInfluenceObject(null, 0, Rooms(out _, out _), EnbRetailIniDocument.Parse(""), files, (_, _, _) => { });
        var go = new EnbClientGameObject { ObjectId = 42, ObjectType = 3 };
        var target = Mesh("SHIP", 3f);
        go.SetRenderObj(target, -1, 1f);
        int refs = target.RefCount;

        neb.SetTrackedObject(null);
        Assert.Null(neb.Tracked);
        Assert.Equal(0f, neb.Sphere.Radius);

        neb.SetTrackedObject(go);
        Assert.Same(go, neb.Tracked);
        Assert.Equal(target.GetBoundingSphere().Center, neb.Sphere.Center);
        Assert.Equal(target.GetBoundingSphere().Radius, neb.Sphere.Radius);
        Assert.Equal(refs, target.RefCount);

        neb.SetSphere(new EnbSphereClass { Center = Vector3.One, Radius = 2f });
        Assert.Equal(2f, neb.Sphere.Radius);
        neb.SetName("NOSUCH"); // no sub-object of that name: the object itself
        Assert.Equal("NOSUCH", neb.Name);
        Assert.Equal(target.GetBoundingSphere().Radius, neb.Sphere.Radius);

        go.Destroy();
        Assert.Null(neb.Tracked);
        Assert.Null(go.FirstListener);
        neb.Destroy();
        Assert.Null(neb.Name);
    }
}
