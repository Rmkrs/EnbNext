using System.Buffers.Binary;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge's held-scene switch 0053BBC0 with the mesh's 005B92B0 / 005B9290 / 005B9930, with its
/// callback on the interface's signal map and its station ambient audio.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeHoldTests
{
    private sealed class Model : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public IEnbSceneClass? AddedTo;
        public EnbMatrix3D Given;
        public override void RemoveFromScene() => Calls.Add("remove");
        public override void AddToScene(IEnbSceneClass scene)
        {
            Calls.Add("add");
            AddedTo = scene;
        }
        public override void SetTransform(in EnbMatrix3D m)
        {
            Calls.Add("transform");
            Given = m;
        }
        public override void AddSubObjectToBone(EnbRenderObjClass obj, ReadOnlySpan<char> bone) => Calls.Add("bone " + bone.ToString());
        public override EnbRenderObjClass Clone() => new Model();
        public override int GetClassId() => 0;
    }

    private sealed class Item : EnbBridgeMeshItem
    {
        public Item(EnbBridgeInterfaceMesh mesh, int key) : base(mesh) => Key1C = key;
    }

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => 0f;
    }

    // The real constructor 0053B040 (its own mesh, an empty bridgesounds.ini); a test mesh replaces +8 after it.
    private static EnbClientBridge Bridge(EnbBridgeInterfaceMesh? mesh = null)
    {
        var bridge = new EnbClientBridge(new EnbTestClient(), new Options(), new EnbIniTestDocs.TextFiles(""));
        if (mesh is not null) bridge.Mesh8 = mesh;
        return bridge;
    }

    private static EnbBridgeInterfaceMesh MeshWithEntries(int count)
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0) { Count6C = count };
        mesh.Entries4C.Resize(count, null);
        for (int i = 0; i < count; i++) mesh.Entries4C.Vector![i] = new EnbBridgeMeshList();
        return mesh;
    }

    private static Item Add(EnbBridgeInterfaceMesh mesh, int entry, int key)
    {
        var item = new Item(mesh, key) { Entry18 = entry };
        var list = mesh.Entries4C.Vector![entry]!;
        EnbIniListNode.LinkAfter(list.Tail.Prev!, item.Node04);
        return item;
    }

    [Fact]
    public void TheSameObjectChangesNothing()
    {
        var bridge = Bridge();
        bridge.CameraIndex18 = 2;
        bridge.Byte20 = 1;
        bridge.SwitchHeld(null);
        Assert.Equal(0, bridge.CameraIndex1C);
        Assert.Equal(1, bridge.Byte20);
    }

    [Fact]
    public void ASceneWithoutModelOrAvatarIsHeldAndTheItemsAreDeleted()
    {
        var mesh = MeshWithEntries(2);
        var a = Add(mesh, 0, 3);
        var b = Add(mesh, 1, 7);
        var bridge = Bridge(mesh);
        bridge.CameraIndex18 = 2;
        bridge.Byte20 = 1;
        var scene = new EnbSimpleSceneClass();
        bridge.SwitchHeld(scene);
        Assert.Same(scene, bridge.Held14);
        Assert.Equal(2, scene.RefCount);
        Assert.True(a.Freed);
        Assert.True(b.Freed);
        Assert.Null(a.Node04.Next);
        Assert.Same(mesh.Entries4C.Vector![0]!.Tail, mesh.Entries4C.Vector[0]!.Head.Next);
        Assert.Equal(2, bridge.CameraIndex1C);
        Assert.Equal(0, bridge.Byte20);
    }

    [Fact]
    public void AKeyDeletesOnlyItsItems()
    {
        var mesh = MeshWithEntries(1);
        var a = Add(mesh, 0, 3);
        var b = Add(mesh, 0, 7);
        var c = Add(mesh, 0, 3);
        mesh.DeleteItems(3);
        Assert.True(a.Freed);
        Assert.False(b.Freed);
        Assert.True(c.Freed);
        var list = mesh.Entries4C.Vector![0]!;
        Assert.Same(b.Node04, list.Head.Next);
        Assert.Same(list.Tail, b.Node04.Next);
    }

    [Fact]
    public void ASceneWithAModelAddsItSetsTheChairTransformAndConnects()
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        var model = new Model();
        mesh.Model1C = model;
        var bridge = Bridge(mesh);
        var scene = new EnbSimpleSceneClass();
        int before = EnbSignalMap.Interface.SlotCount(0);
        bridge.SwitchHeld(scene);
        Assert.Equal(before + 1, EnbSignalMap.Interface.SlotCount(0));
        Assert.Equal(["add", "transform"], model.Calls);
        Assert.Same(scene, model.AddedTo);
        Assert.Equal(EnbClientBridge.ChairTransform, model.Given);
        Assert.Same(scene, bridge.Held14);
        bridge.SwitchHeld(null);
        Assert.Equal(before, EnbSignalMap.Interface.SlotCount(0));
    }

    [Fact]
    public void WithAnAvatarTheModelTakesItOnTheMainChair()
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => null);
        try
        {
            var mesh = new EnbBridgeInterfaceMesh(null, 0);
            var model = new Model();
            mesh.Model1C = model;
            var bridge = Bridge(mesh);
            var data = new EnbClientAvatarData();
            BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x10), 1);
            bridge.Avatar10 = new EnbClientAvatarObject(data, 0, 0, null);
            bridge.SwitchHeld(new EnbSimpleSceneClass());
            Assert.Equal(1, bridge.Ambient80.Channel24);            // the race
            Assert.Equal(["add", "transform", "bone main_chair"], model.Calls);
            bridge.Avatar10 = null;
            bridge.SwitchHeld(null);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    [Fact]
    public void AnOldSceneRemovesTheModelAndIsReleased()
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        var model = new Model();
        mesh.Model1C = model;
        var bridge = Bridge(mesh);
        var old = new EnbSimpleSceneClass();
        bridge.Held14 = old;
        bridge.SwitchHeld(null);
        Assert.Equal(["remove"], model.Calls);
        Assert.Null(bridge.Held14);
        Assert.Equal(0, old.RefCount);
    }

    [Fact]
    public void WithAnAvatarAndNoModelTheAmbientSoundsBegin()
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbBridgeAvatarTests.Assets(_ => null);
        try
        {
            var bridge = Bridge();
            bridge.Avatar10 = new EnbClientAvatarObject(new EnbClientAvatarData(), 0, 0, null);
            bridge.CameraIndex18 = 3;
            bridge.SwitchHeld(new EnbSimpleSceneClass());
            Assert.Equal(0, bridge.Ambient80.Channel24);            // the race
            Assert.Equal(3, bridge.CameraIndex1C);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
