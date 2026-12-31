using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The life of a game object (006F2820, 006F2FE0, 00733700, 007362F0), its listeners (0073FDB0, 0073FB20) and what it reads in its
/// AuxData tree.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientObjectRuntimeTests : IDisposable
{
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    // Other tests put their own here, and some leave them.
    private readonly (Action<uint, uint, int>?, Action<uint, uint, int>?, Action<uint, uint, int>?, Action<uint, uint, int>?) _savedReports =
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure, EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure);
    private readonly EnbClientBase _client;

    public EnbClientObjectRuntimeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbLegoNode.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.ReportAssertionFailure = EnbLegoNode.ReportAssertionFailure = EnbRetailReport.ReportAssertionFailure;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new EnbClientBase { FrameTime = 1000 };
    }

    public void Dispose()
    {
        _client.Destroy();
        (EnbClientGameObject.ReportFailIfTriggered, EnbClientGameObject.ReportAssertionFailure, EnbLegoNode.ReportFailIfTriggered, EnbLegoNode.ReportAssertionFailure) = _savedReports;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    // As the handler of a create packet does it, 00733700.
    private EnbClientGameObject Add(uint id, byte type = 0)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        var robj = new EnbNullRenderObjClass("");
        obj.SetRenderObj(robj, 3, 1f);
        robj.ReleaseRef();
        _client.AddGameObject(obj);
        return obj;
    }

    // ProcessRemovePacket 007362F0.
    private void Remove(uint id)
    {
        var obj = _client.FindClientObjectByObjectId(id);
        _client.RemoveGameObject(id);
        if (obj is null) return;
        obj.DestroyMounts();
        obj.Destroy();
    }

    private static string Name(EnbAuxDataObject* tree) => tree == null ? "" : new string((sbyte*)tree->Property.Name.Text);

    [Theory]
    [InlineData((byte)0, "Ship")]
    [InlineData((byte)1, "Ship")]
    [InlineData((byte)3, "Planet")]
    [InlineData((byte)0x19, "Hulk")]
    [InlineData((byte)0x26, "Harvestable")]
    public void AnObjectHasTheTreeOfItsType(byte type, string name)
    {
        var obj = Add(0x4711, type);
        Assert.Equal((name, 0x4711u), (Name(obj.AuxDataTree), obj.AuxDataTree->ObjectId));
        Assert.Equal(typeof(EnbClientGameObject), obj.GetType());
        Assert.Empty(_reports);
        Remove(0x4711);
    }

    [Theory]
    [InlineData((byte)2, typeof(EnbClientGameObject))]
    [InlineData((byte)0x18, typeof(EnbClientGameObjectType18))]
    [InlineData((byte)0x1C, typeof(EnbClientGameObjectType1C))]
    [InlineData((byte)0x98, typeof(EnbClientGameObject))]
    public void ATypeWithoutATreeIsReportedByTheLegoController(byte type, Type made)
    {
        var obj = Add(5, type);
        Assert.Equal((made, type), (obj.GetType(), obj.ObjectType));
        Assert.True(obj.AuxDataTree == null);
        Assert.Equal([(0x00B95210u, 0x27)], _reports);
        obj.NormalizeAuxData();
        Remove(5);
    }

    [Fact]
    public void ANewObjectIsAsTheConstructorLeavesIt()
    {
        var obj = EnbClientGameObject.Create(_client, 1, 77);
        Assert.Same(_client, obj.Client);
        Assert.Equal((77u, (byte)1, 1f, 0f, 1f, -1), (obj.ObjectId, obj.ObjectType, obj.Radius, obj.RadiusAdjust, obj.Scale, obj.BaseId));
        Assert.Equal((uint.MaxValue, 4u), (obj.NodeId, obj.NodeFlags));
        Assert.Same(obj, obj.NodeObject);
        Assert.Same(obj, obj.SpatialRoot);
        Assert.Null(obj.RenderObject);
        Assert.IsType<EnbLegoAttachmentController>(obj.AttachmentController);
        Assert.Equal(0, obj.PositionState->Vt->Kind(obj.PositionState));
        Assert.Equal((Vector3.Zero, Vector3.Zero), (obj.GetPosition(), obj.GetVelocity()));
        Assert.Equal(0.02f * 0.1f, obj.BankRate.Rate);
        Assert.Equal([1, 1, 1, 1], ((ReadOnlySpan<int>)obj.DamageLevels).ToArray());
        Assert.Equal(1, obj.TractorLevel);
        obj.Destroy();
        var other = EnbClientGameObject.Create(_client, 0, 78);
        Assert.Equal(0.025f * 0.0125f, other.BankRate.Rate);
        other.Destroy();
    }

    [Fact]
    public void AnObjectIsFoundMovedReadAndRemoved()
    {
        var obj = Add(9);
        Assert.Same(obj, _client.FindClientObjectByObjectId(9));
        // As the handler of a positional packet: the old state goes, a new one comes.
        var update = new EnbSimplePositionalData { Time = 1000, Position = new(10, 20, 30), Orientation = Quaternion.Identity, Velocity = new(0.5f, 0, 0) };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbSimplePositionState.New(&update);
        _client.FrameTime = 1100;
        Assert.Equal((new Vector3(60, 20, 30), new Vector3(0.5f, 0, 0)), (obj.GetPosition(), obj.GetVelocity()));
        Remove(9);
        Assert.Null(_client.FindClientObjectByObjectId(9));
        Assert.Null(_client.GameObjects.First);
        Assert.Equal(uint.MaxValue, obj.ObjectId);
        Assert.True(obj.PositionState == null && obj.AuxDataTree == null);
        Assert.Null(obj.AttachmentController);
        Remove(9);
        Assert.Empty(_reports);
    }

    [Fact]
    public void WhatTheTreeSaysIsRead()
    {
        var obj = Add(9);
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        ship->IsOrganic.Value = 1;
        // Not valid yet: it counts as not there.
        Assert.True(obj.IsInorganicShipType());
        ship->IsOrganic.Property.State = 2;
        Assert.False(obj.IsInorganicShipType());
        ship->IsOrganic.Value = 0;
        Assert.True(obj.IsInorganicShipType());
        // vt+0x1C: changed goes back to valid.
        ship->Object.Property.State = 2;
        obj.NormalizeAuxData();
        Assert.Equal(1u, ship->IsOrganic.Property.State);
        Remove(9);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheThrustStateOfTheTreeShowsTheJets()
    {
        var obj = Add(9);
        var jets = new EnbNullRenderObjClass[EnbThrustJetSlots.Count];
        for (int i = 0; i < jets.Length; i++) obj.ThrustJets[i] = jets[i] = new EnbNullRenderObjClass("");
        obj.ThrustJetsReady = true;
        var ship = (EnbShipAuxData*)obj.AuxDataTree;
        ship->EngineThrustState.Value = 2;
        obj.GetTransform28(true);
        Assert.All(jets, j => Assert.True(j.IsHidden()));
        ship->EngineThrustState.Property.State = 1;
        obj.GetTransform28(true);
        Assert.Equal([true, true, true, true, false, false], jets.Select(j => j.IsHidden()));
        foreach (var jet in jets) jet.AddRef();
        Remove(9);
        // The object's reference to each is gone, once.
        Assert.All(jets, j => Assert.Equal(1, j.RefCount));
        Assert.Null(obj.ThrustJets[0]);
    }

    private sealed class Listener(Action<Listener, EnbClientGameObject> told) : EnbObjectUpdateListener
    {
        protected override void ObjectRemoved(EnbClientGameObject obj) => told(this, obj);
    }

    [Fact]
    public void TheListenersAreToldWhileTheObjectStillHasItsState()
    {
        var obj = Add(9);
        var told = new List<string>();
        void Tell(string name, Listener me, EnbClientGameObject gone)
        {
            // Told first, unlinked after.
            Assert.Same(obj, gone);
            Assert.Same(obj, me.Object);
            Assert.True(gone.PositionState != null && gone.AuxDataTree != null);
            Assert.NotNull(gone.RenderObject);
            Assert.NotNull(gone.AttachmentController);
            Assert.Equal(9u, gone.ObjectId);
            told.Add(name);
        }
        Listener a = new((me, o) => Tell("a", me, o)), b = new((me, o) => Tell("b", me, o)), c = new((me, o) => Tell("c", me, o));
        a.Listen(obj);
        b.Listen(obj);
        c.Listen(obj);
        // The same object again: to the front.
        a.Listen(obj);
        b.Listen(null);
        Assert.Null(b.Object);
        Remove(9);
        Assert.Equal(["a", "c"], told);
        Assert.Null(a.Object);
        Assert.Null(c.Object);
        Assert.Null(obj.FirstListener);
    }

    [Fact]
    public void AListenerThatLeavesDuringTheCallIsNoTrouble()
    {
        var obj = Add(9);
        var told = new List<string>();
        Listener a = new((_, _) => told.Add("a")), b = new((me, _) => { told.Add("b"); me.Listen(null); }), c = new((_, _) => told.Add("c"));
        a.Listen(obj);
        b.Listen(obj);
        c.Listen(obj);
        Remove(9);
        Assert.Equal(["c", "b", "a"], told);
    }

    [Fact]
    public void AListenerThatTakesTheNextOneOutEndsTheWalk()
    {
        var obj = Add(9);
        var told = new List<string>();
        Listener a = new((_, _) => told.Add("a")), b = new((_, _) => told.Add("b"));
        var c = new Listener((_, _) => { told.Add("c"); b.Listen(null); });
        a.Listen(obj);
        b.Listen(obj);
        c.Listen(obj);
        Remove(9);
        // Retail holds b, which has no next any more; a is unlinked and not told.
        Assert.Equal(["c"], told);
        Assert.Null(a.Object);
        // One taken out that comes later is only missing.
        obj = Add(10);
        c = new Listener((_, _) => { told.Add("c"); a.Listen(null); });
        a.Listen(obj);
        b.Listen(obj);
        c.Listen(obj);
        told.Clear();
        Remove(10);
        Assert.Equal(["c", "b"], told);
    }

    [Fact]
    public void AListenerThatGoesToAnotherObjectDuringTheCallIsTakenOutThereToo()
    {
        EnbClientGameObject obj = Add(9), other = Add(10);
        var told = new List<string>();
        Listener a = new((_, _) => told.Add("a")), b = new((me, _) => { told.Add("b"); me.Listen(other); });
        a.Listen(obj);
        b.Listen(obj);
        Remove(9);
        Assert.Equal(["b", "a"], told);
        Assert.Null(b.Object);
        Assert.Null(other.FirstListener);
        Remove(10);
        Assert.Equal(["b", "a"], told);
    }

    [Fact]
    public void AListenerMayDestroyAnotherObjectDuringTheCall()
    {
        EnbClientGameObject obj = Add(9);
        Add(10);
        var told = new List<string>();
        Listener a = new((_, _) => told.Add("a")), b = new((_, _) => { told.Add("b"); Remove(10); }), c = new((_, _) => told.Add("c"));
        a.Listen(obj);
        b.Listen(obj);
        c.Listen(_client.FindClientObjectByObjectId(10));
        Remove(9);
        Assert.Equal(["b", "c", "a"], told);
        Assert.Null(c.Object);
        Assert.Equal(0, _client.GameObjects.Count);
    }

    private sealed class Part(string name, List<string> log) : IEnbGameObjectAttachmentController, IEnbGameObjectEffectSlot
    {
        public void RenderObjectChanged(int baseId, EnbRenderObjClass? renderObject) { }
        public void DestroyChildren() => log.Add(name + " children");
        public void Release() => log.Add(name + " release");
        public EnbMatrix3D GetChainTransform(EnbBoneChainView chain) => EnbMatrix3D.Identity;
        public void Update() { }
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => false;
        public void Activate(int value) { }
        public void SetEnding(int value) => log.Add($"{name} ending {value}");
        public void Deactivate() => log.Add(name + " stop");
        public void ReleaseRef() => log.Add(name + " release");
    }

    [Fact]
    public void TheEffectsEndBeforeTheListenersAndTheControllerAfter()
    {
        var log = new List<string>();
        var obj = Add(9);
        obj.EffectSlots[0] = new Part("first", log);
        obj.EffectSlots[3] = new Part("last", log);
        obj.AttachmentController = new Part("lego", log);
        new Listener((_, _) => log.Add("told")).Listen(obj);
        Remove(9);
        Assert.Equal(["first ending 1", "first stop", "first release", "last ending 1", "last stop", "last release", "told", "lego children", "lego release"], log);
    }

    [Fact]
    public void TheVelocityIsThatOfTheClientsTime()
    {
        var obj = Add(9);
        var data = new EnbAdvancedPositionalData { Time = 1000, Orientation = Quaternion.Identity, SpeedTarget = 1f, Acceleration = 0.001f };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbShipPositionState.New(1000, &data);
        float early = obj.GetVelocity().Length();
        _client.FrameTime = 1500;
        Assert.True(obj.GetVelocity().Length() > early + 0.3f, $"{early} {obj.GetVelocity().Length()}");
        Remove(9);
    }

    private sealed class Node : EnbClientGameObject
    {
        public int Deletes;
        protected internal override void DeleteNode()
        {
            Deletes++;
            base.DeleteNode();
        }
    }

    [Fact]
    public void TheRegistrysEndTakesEveryNodeOut()
    {
        var registry = new EnbClientRegistry<EnbClientGameObject>();
        registry.RemoveAll();
        Node a = new(), b = new(), c = new(), d = new();
        registry.Insert(a, 5);
        registry.Insert(b, 5 + 0x101);
        registry.Insert(c, 6);
        registry.Insert(d, 5 + 0x202);
        b.NodeFlags |= 0x20;
        registry.RemoveAll();
        // A deleted node lowers the count once, like the others.
        Assert.Equal((0, 0), (registry.Count, registry.UsedBuckets));
        Assert.Null(registry.First);
        Assert.Null(registry.Find(5));
        Assert.Equal((0, 1, 0, 0), (a.Deletes, b.Deletes, c.Deletes, d.Deletes));
        foreach (var node in new[] { a, b, c, d })
        {
            Assert.Null(node.NextNode);
            Assert.Null(node.PreviousNode);
            node.Destroy();
        }
    }

    [Fact]
    public void ATimeOffsetBeyondAnHourIsRefused()
    {
        foreach (int offset in (int[])[0, 1, -1, 3600000, -3600000]) Assert.False(EnbPositionUpdateChecks.RefusesTimeOffset(offset));
        Assert.Empty(_reports);
        foreach (int offset in (int[])[3600001, -3600001, int.MaxValue, int.MinValue]) Assert.True(EnbPositionUpdateChecks.RefusesTimeOffset(offset));
        Assert.Equal(Enumerable.Repeat((0x00B6E944u, 0), 4), _reports);
    }

    [Fact]
    public void AnObjectWithoutAClientIsItselfAndTheListOfItsParts()
    {
        // The tables and the classes first.
        for (int i = 0; i < 3; i++) new EnbClientGameObject().Destroy();
        var type = typeof(EnbClientGameObject);
        RuntimeHelpers.GetUninitializedObject(type);
        long start = GC.GetAllocatedBytesForCurrentThread();
        RuntimeHelpers.GetUninitializedObject(type);
        GC.KeepAlive(new List<int>()); // the parts as the server sent them
        long one = GC.GetAllocatedBytesForCurrentThread() - start;
        start = GC.GetAllocatedBytesForCurrentThread();
        var obj = new EnbClientGameObject();
        obj.Destroy();
        Assert.Equal(one, GC.GetAllocatedBytesForCurrentThread() - start);
    }
}

/// <summary>The blocks of the retail heap: nothing else may use it meanwhile.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed unsafe class EnbClientObjectBlockTests
{
    [Fact]
    public void AThousandObjectsLeaveNoBlock()
    {
        var saved = EnbClientGameObject.Files;
        var savedReports = EnbRetailReport.DiagnosticManager;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => { };
        var client = new EnbClientBase { FrameTime = 1000 };
        try
        {
            byte[] types = [0, 1, 2, 3, 4, 8, 0xB, 0xC, 0x18, 0x19, 0x1C, 0x22, 0x25, 0x26, 0x27, 0x29];
            var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
            void Round(uint count)
            {
                for (uint i = 0; i < count; i++)
                {
                    var obj = EnbClientGameObject.Create(client, types[i % types.Length], 100 + i);
                    client.AddGameObject(obj);
                    // What the packets 00736140 and 00735ED0 leave in it.
                    obj.Text0D8.AssignManaged("a text of its own");
                    var def = new EnbRegionMaterialDef { Metal = 3 };
                    obj.RegionMaterialDefs.Append(&def);
                    if (obj.AuxDataTree != null) EnbAuxDataLookup.Of(obj.AuxDataTree);
                }
                Assert.Equal((int)count, client.GameObjects.Count);
                for (uint i = 0; i < count; i++)
                {
                    var obj = client.FindClientObjectByObjectId(100 + i)!;
                    client.RemoveGameObject(100 + i);
                    obj.DestroyMounts();
                    obj.Destroy();
                }
            }
            Round(32);
            long blocks = heap->GetUsedBlocks(), bytes = heap->GetUsedBytes();
            Round(1000);
            Assert.Equal((blocks, bytes), ((long)heap->GetUsedBlocks(), (long)heap->GetUsedBytes()));
        }
        finally
        {
            client.Destroy();
            EnbClientGameObject.Files = saved;
            EnbRetailReport.DiagnosticManager = savedReports;
        }
    }
}
