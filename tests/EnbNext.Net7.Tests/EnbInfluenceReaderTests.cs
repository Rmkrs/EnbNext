using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The influence object's per-frame reader 007E9560 (vt+8): the first-time room placement, the room search
/// through the room system and the boundary test, and the MainView fog / interface calls.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInfluenceReaderTests
{
    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private sealed class Ui(List<string> log) : IEnbMainViewInterface
    {
        public void Vt60() { }
        public void Vt64() { }
        public int Count3C { get; set; }
        public void Vt88(EnbRenderObjClass? obj) { }
        public bool Byte7C => false;
        public void Vt58() { }
        public void Vt5C() { }
        public void SelectView(uint index) => log.Add("view " + index);
        public void Vt8C(EnbRenderObjClass? obj) => log.Add("1DC " + obj?.GetName());
    }

    // A closed octahedron (radius r) wound outward; no face is parallel to an axis.
    private static EnbMeshClass Octa(string name, float r)
    {
        var model = new EnbMeshModelClass
        {
            Name = name,
            VertexCount = 6,
            PolygonCount = 8,
            PolygonIndices = [0, 2, 4, 1, 4, 2, 0, 4, 3, 0, 5, 2, 1, 3, 4, 1, 2, 5, 0, 3, 5, 1, 5, 3],
            Positions = [new(r, 0, 0), new(-r, 0, 0), new(0, r, 0), new(0, -r, 0), new(0, 0, r), new(0, 0, -r)],
            BoxMin = new Vector3(-r),
            BoxMax = new Vector3(r),
            SphereRadius = r,
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private const string Nebula =
        "[Room]\nFogColorR=255\nFogColorG=0\nFogColorB=0\nFogNearRange=10\nFogFarRange=20\n" +
        "[Between]\nFogColorR=0\nFogColorG=0\nFogColorB=255\nFogNearRange=30\nFogFarRange=40\n";

    private sealed class Fixture
    {
        public readonly List<string> Log = [];
        public readonly List<(uint, uint, int)> Reports = [];
        public EnbInfluenceObject Neb = null!;
        public EnbMainView View = null!;
        public EnbClientGameObject Tracked = null!;
        public EnbMeshClass TrackedMesh = null!;
        public EnbSimpleSceneClass World = new();
    }

    private static Fixture Make(bool rooms = true)
    {
        var fx = new Fixture();
        var files = new EnbRetailStaticMeshesTests.Files("nebula.ini", Encoding.Latin1.GetBytes(Nebula));
        var assets = new EnbW3DAssetManager { FileFactory = files };
        assets.AddPrototype(new Proto("missing", () =>
        {
            var mesh = Octa("NEBFX", 1f);
            mesh.Model!.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
            var holder = new EnbHLodClass("NEBFX", [mesh], 1);
            mesh.ReleaseRef();
            return holder;
        }));
        EnbW3DAssetManager.Instance = assets;
        var client = new EnbTestClient();
        fx.View = new EnbMainView { GameScene = new EnbGameScene(false), Interface138 = new Ui(fx.Log), Interface1DC = new Ui(fx.Log) };
        client.MainView1354 = fx.View;
        EnbRenderObjClass source = rooms ? new EnbHLodClass("NEB", [Octa(".nebula_root", 2f)], 1) : Octa("PLAIN", 1f);
        source.SetTransform(EnbMatrix3D.Identity);
        fx.Neb = new EnbInfluenceObject(client, -1, source, EnbRetailIniDocument.Parse(""), files, (m, f, l) => fx.Reports.Add((m, f, l)));
        fx.Tracked = new EnbClientGameObject { ObjectId = 5, ObjectType = 0x0A };
        fx.TrackedMesh = Octa("SHIP", 1f);
        fx.TrackedMesh.SetTransform(EnbMatrix3D.Identity);
        fx.Tracked.SetRenderObj(fx.TrackedMesh, -1, 1f);
        fx.TrackedMesh.AddToScene(fx.World);
        fx.Neb.SetTrackedObject(fx.Tracked);
        return fx;
    }

    [Fact]
    public void WithoutATrackedObjectTheRoomLeavesItsSceneAndTheAnswerIsFalse()
    {
        var fx = Make();
        Assert.True(fx.Neb.Update(new Vector3(5f, 0.2f, 0.3f))); // outside room 0's box: room 0 taken
        Assert.Same(fx.Neb.Room0, fx.Neb.CurrentRoom);
        Assert.Same(fx.World, fx.Neb.Room0!.RenderObject!.Scene);
        fx.Tracked.Destroy();
        Assert.Null(fx.Neb.Tracked);
        Assert.False(fx.Neb.Update(Vector3.Zero));
        Assert.Same(fx.Neb.Room0, fx.Neb.CurrentRoom);
        Assert.Empty(fx.Log);
    }

    [Fact]
    public void TheFirstCallPlacesEveryRoomByTheTrackedTransformAndFreesTheTable()
    {
        var fx = Make();
        var room = fx.Neb.Rooms![0]!;
        int refs = room.RefCount;
        var original = room.RenderObject!.Transform;
        var moved = EnbMatrix3D.Identity;
        moved.M14 = 100f;
        moved.M24 = -3f;
        fx.TrackedMesh.SetTransform(moved);
        fx.Neb.Update(new Vector3(500f, 0f, 0f));
        Assert.True(fx.Neb.RoomsPlaced);
        Assert.Null(fx.Neb.Rooms);
        Assert.Equal(refs - 1 + 1, room.RefCount); // the table's reference released, +0x78's added (room 0 taken)
        var expected = EnbMatrix3D.MultiplyTransform(moved, original);
        Assert.Equal(expected, room.RenderObject!.Transform);
        Assert.Equal(expected, room.BoundaryMesh!.Transform);
        Assert.Empty(fx.Reports);
    }

    [Fact]
    public void InsideRoomZeroItIsLeftAndTheBetweenFogAndViewTwoAreSet()
    {
        var fx = Make();
        fx.Neb.Update(new Vector3(5f, 0.2f, 0.3f));
        var room0 = fx.Neb.Room0!;
        int refs = room0.RefCount;
        Assert.Empty(fx.Log); // +0x78 is +0x7C: no MainView calls

        // The point inside room 0's boundary answers its +0x30 (1): room 0 is left; the one collected room answers it too,
        // so +0x78 is none and the Between fog goes on.
        fx.View.Byte130 = true;
        Assert.True(fx.Neb.Update(new Vector3(0.1f, 0.2f, 0.3f)));
        Assert.Null(fx.Neb.CurrentRoom);
        Assert.Equal(refs - 1, room0.RefCount);
        Assert.Equal(["1DC NEBFX", "view 2"], fx.Log);
        Assert.False(fx.View.Byte130);
        var scene = fx.View.GameScene!;
        Assert.True(scene.FogEnabled);
        Assert.Equal((30f, 40f), (scene.FogStart, scene.FogEnd));
        Assert.Equal(fx.Neb.BetweenFogColour, scene.FogColor);

        // Every call while +0x78 differs from +0x7C repeats the MainView calls (CMP / JZ, not a change test).
        fx.Neb.Update(new Vector3(0.1f, 0.2f, 0.3f));
        Assert.Equal(["1DC NEBFX", "view 2", "1DC NEBFX", "view 2"], fx.Log);
    }

    [Fact]
    public void InAnotherRoomTheRoomFogAndViewOneAreSet()
    {
        var fx = Make();
        fx.Neb.Update(new Vector3(5f, 0.2f, 0.3f));
        var other = EnbInfluenceRoom.Create(1);
        other.SetBoundaryMesh(Octa("INNER", 1f));
        ((EnbMeshClass)other.BoundaryMesh!).SetTransform(EnbMatrix3D.Identity);
        other.AddRef();
        fx.Neb.CurrentRoom!.ReleaseRef();
        fx.Neb.CurrentRoom = other; // +0x30 = 0: inside its boundary it stays
        Assert.True(fx.Neb.Update(new Vector3(0.1f, 0.2f, 0.3f)));
        Assert.Same(other, fx.Neb.CurrentRoom);
        Assert.Equal(["1DC NEBFX", "view 1"], fx.Log);
        var scene = fx.View.GameScene!;
        Assert.True(scene.FogEnabled);
        Assert.Equal((10f, 20f), (scene.FogStart, scene.FogEnd));
        Assert.Equal(fx.Neb.RoomFogColour, scene.FogColor);
    }

    [Fact]
    public void WithoutARoomTableTheAssertIsReported()
    {
        var fx = Make(rooms: false);
        Assert.Null(fx.Neb.Rooms);
        fx.Reports.Clear();
        Assert.True(fx.Neb.Update(Vector3.Zero));
        Assert.Equal([(0x00BA1620u, 0x00BA15E0u, 0x162)], fx.Reports);
        Assert.True(fx.Neb.RoomsPlaced);
        Assert.Null(fx.Neb.CurrentRoom);
        Assert.Empty(fx.Log); // +0x78 and +0x7C both none
    }
}
