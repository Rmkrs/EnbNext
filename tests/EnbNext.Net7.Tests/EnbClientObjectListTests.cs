using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The client's game objects (007274D0, 00727600, 00727070, 00726940, 00726C60; h, j).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbClientObjectListTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly List<uint> _texts = [];
    private readonly List<EnbClientBase> _clients = [];

    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;

    public EnbClientObjectListTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => { _lines.Add(line); _texts.Add(text.Address); };
        // The client's constructor asks it for splines.wsd; there is none here.
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
    }

    private EnbClientBase NewClient()
    {
        var client = new EnbClientBase();
        _clients.Add(client);
        return client;
    }

    public void Dispose()
    {
        foreach (var client in _clients) client.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
    }

    private static EnbClientGameObject Object(uint id) => new() { ObjectId = id };

    private static List<EnbClientGameObject> Walk(EnbClientBase client)
    {
        var seen = new List<EnbClientGameObject>();
        // SClientProcessAI 00744260's walk.
        for (var node = client.GameObjects.First; node is not null && node.NextNode is not null; node = node.NextNode) seen.Add(node.NodeObject!);
        return seen;
    }

    [Fact]
    public void ANewBucketGoesToTheFrontAndAFullOneBehindItsFirst()
    {
        var client = NewClient();
        Assert.Null(client.GameObjects.First);
        EnbClientGameObject a = Object(5), b = Object(6), c = Object(5 + 0x101), d = Object(5 + 0x202);
        foreach (var o in (EnbClientGameObject[])[a, b, c, d]) client.ClientAddGameObject(o);
        // b's bucket is newer than a's; c went behind a, then d behind a again.
        Assert.Equal([b, a, d, c], Walk(client));
        Assert.Equal((0x5Du, 0x5Cu, 0x5Eu, 0x5Fu), (a.NodeFlags, d.NodeFlags, c.NodeFlags, b.NodeFlags));
        Assert.Equal((4, 2), (client.GameObjects.Count, client.GameObjects.UsedBuckets));
        foreach (var o in (EnbClientGameObject[])[a, b, c, d]) Assert.Same(o, client.FindClientObjectByObjectId(o.ObjectId));
        Assert.Null(client.FindClientObjectByObjectId(5 + 0x303));
        Assert.Null(client.FindClientObjectByObjectId(7));
        Assert.Empty(_lines);
    }

    [Fact]
    public void ARemovedNodeHandsItsBucketAndItsFlagsOn()
    {
        var client = NewClient();
        EnbClientGameObject a = Object(5), c = Object(5 + 0x101), d = Object(5 + 0x202);
        foreach (var o in (EnbClientGameObject[])[a, c, d]) client.ClientAddGameObject(o);
        // The list is a, d, c. The first goes: d has the bucket.
        Assert.Same(a, client.ClientRemoveGameObject(5));
        Assert.Null(a.NextNode);
        Assert.Null(a.PreviousNode);
        Assert.Equal(0x44u, a.NodeFlags);
        Assert.Equal(0x5Du, d.NodeFlags);
        Assert.Null(client.FindClientObjectByObjectId(5));
        // The last goes: d is first and last.
        Assert.Same(c, client.ClientRemoveGameObject(5 + 0x101));
        Assert.Equal(0x5Fu, d.NodeFlags);
        Assert.Equal((1, 1), (client.GameObjects.Count, client.GameObjects.UsedBuckets));
        Assert.Same(d, client.ClientRemoveGameObject(5 + 0x202));
        Assert.Equal((0, 0), (client.GameObjects.Count, client.GameObjects.UsedBuckets));
        Assert.Null(client.GameObjects.First);
        Assert.Null(client.ClientRemoveGameObject(5 + 0x202));
        // A middle one leaves the others' flags alone.
        foreach (var o in (EnbClientGameObject[])[a, c, d]) client.ClientAddGameObject(o);
        client.ClientRemoveGameObject(5 + 0x202);
        Assert.Equal([a, c], Walk(client));
        Assert.Equal((0x5Du, 0x5Eu), (a.NodeFlags, c.NodeFlags));
    }

    [Fact]
    public void ASecondObjectOfAnIdIsLinkedAndTheFirstIsFoundUntilItGoes()
    {
        var client = NewClient();
        EnbClientGameObject first = Object(9), second = Object(9);
        client.ClientAddGameObject(first);
        client.ClientAddGameObject(second);
        Assert.Equal([first, second], Walk(client));
        Assert.Same(first, client.FindClientObjectByObjectId(9));
        Assert.Same(first, client.ClientRemoveGameObject(9));
        Assert.Same(second, client.FindClientObjectByObjectId(9));
        Assert.Empty(_lines);
    }

    [Fact]
    public void AnObjectWhoseIdIsNotTheRegisteredOneIsReportedAndNotFound()
    {
        var client = NewClient();
        var a = Object(9);
        client.ClientAddGameObject(a);
        // The same object under another id in the registry: the id look-up fails, the walk over the list reports 0xA5.
        client.GameObjects.Remove(a);
        client.GameObjects.Insert(a, 10);
        Assert.Null(client.FindClientObjectByObjectId(9));
        Assert.Equal([0xA5], _lines);
        Assert.Equal([0x00B6E944u], _texts);
    }

    [Fact]
    public void ThePlayerAndTheTargetAreFoundByTheirIds()
    {
        var client = NewClient();
        EnbClientGameObject a = Object(20), b = Object(21);
        client.AddGameObject(a);
        client.AddGameObject(b);
        Assert.Null(client.GetPlayerObject());
        client.PlayerObjectId = 20;
        Assert.Equal(0u, client.SetShipObjectId(21));
        Assert.Same(a, client.GetPlayerObject());
        Assert.Same(b, client.GetShipObject());
        Assert.Equal(21u, client.SetShipObjectId(0));
        Assert.True(client.TakeObjectsChanged());
        Assert.False(client.TakeObjectsChanged());
        client.RemoveGameObject(99);
        Assert.False(client.TakeObjectsChanged());
        client.RemoveGameObject(20);
        Assert.True(client.TakeObjectsChanged());
    }

    [Fact]
    public void AnObjectTakenOutDuringTheWalkEndsTheWalkAsItsNextIsGone()
    {
        // 00744260 reads the next pointer after the object's vt+0x20: an object that takes itself out has none then.
        var client = NewClient();
        EnbClientGameObject a = Object(1), b = Object(2), c = Object(3);
        foreach (var o in (EnbClientGameObject[])[a, b, c]) client.ClientAddGameObject(o);
        int seen = 0;
        for (var node = client.GameObjects.First; node is not null && node.NextNode is not null; node = node.NextNode)
        {
            seen++;
            if (ReferenceEquals(node, b)) client.ClientRemoveGameObject(2);
        }
        Assert.Equal(2, seen);
        Assert.Equal([c, a], Walk(client));
    }

    [Fact]
    public void DeleteGameObjectsTakesEachOneOutBeforeItIsDestroyed()
    {
        var client = NewClient();
        var gone = new List<uint>();
        for (uint id = 1; id <= 3; id++) client.ClientAddGameObject(new Probe(gone, client) { ObjectId = id });
        client.DeleteGameObjects();
        Assert.Equal([3u, 2, 1], gone);
        Assert.Null(client.GameObjects.First);
        Assert.Equal(0, client.GameObjects.Count);
    }

    [Fact]
    public void DeleteGameObjectsDropsWhatIsMountedOnAnObjectBeforeItIsDestroyed()
    {
        var client = NewClient();
        var gone = new List<uint>();
        var host = new MountHost(client);
        EnbClientGameObject parent = new Probe(gone, client) { ObjectId = 1, Client = host }, child = new Probe(gone, client) { ObjectId = 2, Client = host };
        parent.Mounts.Insert(default, 0);
        child.Mounts.Insert(default, 0);
        client.ClientAddGameObject(child);
        client.ClientAddGameObject(parent);
        Assert.True(parent.Mount(child, 0, 0));
        client.DeleteGameObjects();
        // The parent is first in the list; the child goes with its mounts, out of the client and destroyed, before the parent.
        Assert.Equal([2u], host.Removed);
        Assert.Equal([2u, 1], gone);
        Assert.Null(client.GameObjects.First);
    }

    [Fact]
    public void ANodeWithFlag20IsDeletedWhenItIsTakenOut()
    {
        var registry = new EnbClientRegistry<EnbClientGameObject>();
        DeletedNode kept = new(), deleted = new();
        registry.Insert(kept, 1);
        registry.Insert(deleted, 2);
        deleted.NodeFlags |= 0x20;
        registry.Remove(kept);
        registry.Remove(deleted);
        Assert.Equal((0, 1), (kept.Deletes, deleted.Deletes));
        Assert.Null(deleted.NextNode);
        Assert.Equal((0, 0), (registry.Count, registry.UsedBuckets));
    }

    private sealed class DeletedNode : EnbClientRegistryNode<EnbClientGameObject>
    {
        public int Deletes;
        protected internal override void DeleteNode() { Deletes++; base.DeleteNode(); }
    }

    private sealed class MountHost(EnbClientBase client) : IEnbGameObjectClient
    {
        public readonly List<uint> Removed = [];
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC => 0;
        public float ZMin10D4 => 0;
        public float ZMax10D8 => 0;
        public float XMin10DC => 0;
        public float YMin10E0 => 0;
        public float XMax10E4 => 0;
        public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => client.FindClientObjectByObjectId(id);
        public void RemoveGameObjectAndNotify(uint id) { Removed.Add(id); client.ClientRemoveGameObject(id); }
    }

    private sealed class Probe(List<uint> gone, EnbClientBase client) : EnbClientGameObject
    {
        public override void Destroy()
        {
            Assert.Null(client.GameObjects.Find(ObjectId));
            gone.Add(ObjectId);
            base.Destroy();
        }
    }

    [Fact]
    public void ADestroyedObjectLeavesTheListByItself()
    {
        // The end of 006F2FE0: the node's destructor unlinks it (its bucket is the business of ClientRemoveGameObject).
        var client = NewClient();
        EnbClientGameObject a = Object(1), b = Object(2);
        client.ClientAddGameObject(a);
        client.ClientAddGameObject(b);
        b.Destroy();
        Assert.Equal([a], Walk(client));
        Assert.Null(b.NextNode);
    }

    [Fact]
    public void AddingFindingWalkingAndRemovingAllocateNothing()
    {
        var client = NewClient();
        var objects = new EnbClientGameObject[600];
        for (uint i = 0; i < objects.Length; i++) objects[i] = Object(i * 7);
        long Round()
        {
            long found = 0;
            foreach (var o in objects) client.ClientAddGameObject(o);
            foreach (var o in objects) if (ReferenceEquals(client.FindClientObjectByObjectId(o.ObjectId), o)) found++;
            for (var node = client.GameObjects.First; node is not null && node.NextNode is not null; node = node.NextNode) found++;
            foreach (var o in objects) client.ClientRemoveGameObject(o.ObjectId);
            return found;
        }
        Assert.Equal(1200, Round());
        EnbAllocations.None(50, () => Round());
        Assert.Equal((0, 0), (client.GameObjects.Count, client.GameObjects.UsedBuckets));
    }
}
