using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The mount array readers 00725610 / 007257F0 / 00725120 / 00725A90 / 00725C60, the type 0x1C object's vt+0x14 /
/// vt+0x18 (0070E780 / 0070E7D0) and CreateAttachmentPacketClass::Process 00733BB0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGameObjectMountTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class Recorder : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public override EnbRenderObjClass Clone() => new Recorder();
        public override int GetClassId() => 0x7F;
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone) { Calls.Add("add " + bone); return true; }
        public override int RemoveSubObject(EnbRenderObjClass obj) { Calls.Add("remove"); return 1; }
        public override void CaptureBone(int index) => Calls.Add("capture " + index);
        public override void ReleaseBone(int index) => Calls.Add("release " + index);
    }

    private sealed class Client : IEnbGameObjectClient
    {
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public readonly Dictionary<uint, EnbClientGameObject> Objects = new();
        public readonly List<uint> Removed = [];
        public uint Time10BC => 0;
        public float ZMin10D4 => 0;
        public float ZMax10D8 => 0;
        public float XMin10DC => 0;
        public float YMin10E0 => 0;
        public float XMax10E4 => 0;
        public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => Objects.GetValueOrDefault(id);
        public void RemoveGameObjectAndNotify(uint id) { Removed.Add(id); Objects.Remove(id); }
    }

    private static T Make<T>(T go, Client client, string mounts, int baseId) where T : EnbClientGameObject
    {
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse(mounts);
        go.Client = client;
        go.LoadMountTable(baseId);
        client.Objects[go.ObjectId] = go;
        return go;
    }

    private static void SetRenderObject(EnbClientGameObject go, EnbRenderObjClass robj)
    {
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        using (EnbTestJets.Make()) go.SetRenderObj(robj, go.BaseId, 1f);
    }

    [Fact]
    public void MountLinksPutsTheChildOnTheBoneAndPlacesIt()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 1 }, client, "[BASE-1]\nMount0=4 1,0,0,10,0,1,0,20,0,0,1,30\nMount1=6\n", 1);
        var child = Make(new EnbClientGameObject { ObjectId = 2 }, client, "", 2);
        var pr = new Recorder();
        var cr = new Recorder();
        SetRenderObject(parent, pr);
        SetRenderObject(child, cr);
        Assert.True(parent.Mount(child, 1, 0));
        Assert.Same(child, parent.Mounts[1].Mounted);
        Assert.Same(parent, child.Mounts[0].MountedOn);
        Assert.Same(parent, child.SpatialRoot);
        Assert.Equal(["add 6"], pr.Calls);
        Assert.Equal(10f, child.LocalTransform.M14);
        Assert.Equal(30f, child.LocalTransform.M34);
        Assert.Equal(6, parent.GetMountIndex(1));
        Assert.Equal(-1, parent.GetMountIndex(2));
        Assert.False(parent.Mount(child, 2, 0));
        Assert.False(parent.Mount(null, 0, 0));
    }

    private static void Ends(Action work) => Assert.True(Task.Run(work).Wait(TimeSpan.FromSeconds(20)), "it does not end");

    [Fact]
    public void AMountThatWouldCloseARingIsRefused()
    {
        var lines = new List<int>();
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        try
        {
            var client = new Client();
            const string two = "[BASE-1]\nMount0=1\nMount1=2\n";
            // As the handler of packet 4A does it. A type 0x1D is in the walk of the radius too.
            EnbClientGameObject New(uint id) => Make(new EnbClientGameObject { ObjectId = id, ObjectType = 0x1D }, client, two, 1);
            bool Mount(EnbClientGameObject on, EnbClientGameObject obj, int element = 0) => on.MoveOnto(obj, element);
            EnbClientGameObject a = New(1), b = New(2), c = New(3), d = New(4);
            Assert.False(Mount(a, a));
            Assert.True(Mount(a, b));
            Assert.False(Mount(b, a));
            Assert.True(Mount(b, c, 1));
            Assert.False(Mount(c, a));
            Assert.Equal([0, 0, 0], lines);
            Assert.Null(c.Mounts[0].Mounted);
            Assert.True(Mount(c, d) && Mount(a, New(5), 1));
            Assert.Equal(3, lines.Count);
            // The removal ends, and takes all that is on it along.
            a.DestroyMounts();
            Assert.Equal([4u, 3, 2, 5], client.Removed);
        }
        finally { EnbRetailReport.DiagnosticManager = saved; }
    }

    /// <summary>What one object carries as retail's links have it, for a comparison before and after.</summary>
    private static string Links(IEnumerable<EnbClientGameObject> all) => string.Join(' ', all.Select(o => o.ObjectId + ":" + string.Join(',',
        Enumerable.Range(0, o.Mounts.Count).Select(k => $"{o.Mounts[k].Mounted?.ObjectId}/{o.Mounts[k].MountedOn?.ObjectId}")) + "@" + o.SpatialRoot.ObjectId + " " + o.LocalTransform.M14 + " " + o.Radius));

    private readonly List<int> _lines = [];

    private void Reported(Action work)
    {
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        try { work(); }
        finally { EnbRetailReport.DiagnosticManager = saved; }
    }

    private const string TwoPlaces = "[BASE-1]\nMount0=1 1,0,0,3,0,1,0,0,0,0,1,0\nMount1=2 1,0,0,5,0,1,0,0,0,0,1,0\n";

    private static bool Mount(EnbClientGameObject on, EnbClientGameObject obj, int element = 0) => on.MoveOnto(obj, element);

    [Fact]
    public void AnObjectThatIsMountedAgainMoves() => Reported(() =>
    {
        var client = new Client();
        EnbClientGameObject New(uint id) => Make(new EnbClientGameObject { ObjectId = id, ObjectType = 0x1D, Radius = 1f }, client, TwoPlaces, 1);
        EnbClientGameObject[] o = [New(0), New(1), New(2), New(3), New(4), New(5)];
        var bones = o.Select(_ => new Recorder()).ToArray();
        for (int i = 0; i < o.Length; i++) SetRenderObject(o[i], bones[i]);
        string Did()
        {
            string text = string.Join(' ', bones.Select((r, i) => i + ":" + string.Join(',', r.Calls)).Where(t => !t.EndsWith(':')));
            foreach (var r in bones) r.Calls.Clear();
            return text;
        }
        string bare = Links(o);
        Assert.True(Mount(o[1], o[2]) && Mount(o[2], o[5]));
        Assert.Equal("1:add 1 2:add 1", Did());
        // The same place again: nothing.
        string before = Links(o);
        Assert.True(Mount(o[1], o[2]));
        Assert.Equal((before, ""), (Links(o), Did()));
        // A place that is not there: retail's no, and it stays where it is.
        Assert.False(Mount(o[3], o[2], 2) || Mount(o[3], o[2], -1));
        Assert.Equal((before, ""), (Links(o), Did()));
        // To the other place of its carrier, and to another carrier, with what hangs on it.
        Assert.True(Mount(o[1], o[2], 1));
        Assert.Equal((null, o[2], 5f), (o[1].Mounts[0].Mounted, o[1].Mounts[1].Mounted, o[2].LocalTransform.M14));
        Assert.Equal("1:remove,add 2", Did());
        Assert.True(Mount(o[3], o[2]));
        Assert.Equal("1:remove 3:add 1", Did());
        Assert.Equal((null, o[2], o[3], o[3], o[5]), (o[1].Mounts[1].Mounted, o[3].Mounts[0].Mounted, o[2].Mounts[0].MountedOn, o[2].SpatialRoot, o[2].Mounts[0].Mounted));
        // On a place that is taken: the one that was there leaves it.
        Assert.True(Mount(o[3], o[4]));
        Assert.Equal("3:remove,add 1", Did());
        Assert.Equal((o[4], null, o[2]), (o[3].Mounts[0].Mounted, o[2].Mounts[0].MountedOn, o[2].SpatialRoot));
        // The one below takes the place of the one between: C from B to the place of B.
        Assert.True(Mount(o[1], o[2]));
        Assert.True(Mount(o[1], o[5]));
        Assert.Equal((o[5], null, null), (o[1].Mounts[0].Mounted, o[2].Mounts[0].Mounted, o[2].Mounts[0].MountedOn));
        // All off again: as at the start, also the radius.
        Assert.True(o[1].Unmount(o[5], -1, -1) && o[3].Unmount(o[4], -1, -1));
        Assert.Equal(bare, Links(o));
        Assert.Empty(_lines);
        // What moved is ended with its new carrier, once, and not with the old one.
        Assert.True(Mount(o[1], o[2]) && Mount(o[3], o[2]));
        o[1].DestroyMounts();
        Assert.Empty(client.Removed);
        o[3].DestroyMounts();
        Assert.Equal([2u], client.Removed);
        // A refused one stays where it is: a ring.
        Assert.True(Mount(o[0], o[1]) && Mount(o[1], o[4]));
        before = Links(o);
        Did();
        Assert.False(Mount(o[4], o[1]));
        Assert.Equal((before, "", 1), (Links(o), Did(), _lines.Count));
    });

    /// <summary>Every place below its root is worked out from there, however the chain came about.</summary>
    private static void CheckPlaces(params EnbClientGameObject[] all)
    {
        foreach (var obj in all)
        {
            var root = obj;
            float x = 0f;
            for (; root.Carrier is { } carrier; root = carrier)
                for (int i = 0; i < carrier.Mounts.Count; i++)
                    if (ReferenceEquals(carrier.Mounts[i].Mounted, root)) x += carrier.Mounts[i].Transform.M14;
            Assert.Equal((root.ObjectId, x), (obj.SpatialRoot.ObjectId, obj.LocalTransform.M14));
        }
    }

    [Fact]
    public void WhatItCarriesIsPlacedAnewWithIt()
    {
        var client = new Client();
        EnbClientGameObject New(uint id) => Make(new EnbClientGameObject { ObjectId = id }, client, TwoPlaces, 1);
        EnbClientGameObject a = New(1), b = New(2), c = New(3), d = New(4), e = New(5), f = New(6);
        EnbClientGameObject[] all = [a, b, c, d, e, f];
        // From below: each is mounted for the first time and carries already.
        Assert.True(Mount(c, e, 1) && Mount(b, c) && Mount(b, f, 1) && Mount(a, b));
        CheckPlaces(all);
        Assert.Equal((1u, 11f), (e.SpatialRoot.ObjectId, e.LocalTransform.M14));
        // To another carrier.
        Assert.True(Mount(d, b, 1));
        CheckPlaces(all);
        Assert.Equal((4u, 13f), (e.SpatialRoot.ObjectId, e.LocalTransform.M14));
        // From a place that is taken by another; what it carries comes off with it.
        Assert.True(Mount(d, a, 1));
        CheckPlaces(all);
        Assert.Equal(2u, e.SpatialRoot.ObjectId);
        Assert.True(b.Unmount(c, -1, -1));
        CheckPlaces(all);
        // The carrier it hung on goes; the place of those below is not asked of it any more.
        Assert.True(Mount(a, c) && Mount(b, c));
        d.DestroyMounts();
        d.Destroy();
        CheckPlaces(b, c, e, f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _ = b.Unmount(c, -1, -1) && Mount(b, c, i & 1);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void AChainOfMoreThan64IsRefused() => Reported(() =>
    {
        var client = new Client();
        uint next = 1;
        EnbClientGameObject New() => Make(new EnbClientGameObject { ObjectId = next++, ObjectType = 0x1D }, client, TwoPlaces, 1);
        EnbClientGameObject[] Chain(int count, bool fromBelow)
        {
            var c = Enumerable.Range(0, count).Select(_ => New()).ToArray();
            if (fromBelow) for (int i = count - 2; i >= 0; i--) Assert.True(Mount(c[i], c[i + 1], i & 1));
            else for (int i = 0; i + 1 < count; i++) Assert.True(Mount(c[i], c[i + 1], i & 1));
            return c;
        }
        foreach (bool fromBelow in (bool[])[false, true])
        {
            _lines.Clear();
            var full = Chain(EnbPositionUpdateChecks.MostMounts, fromBelow);
            // One more below, one more above; a side branch at the top has room.
            Assert.False(Mount(full[^1], New()));
            Assert.False(Mount(New(), full[0]));
            Assert.True(Mount(full[0], New(), 1));
            Assert.Equal(2, _lines.Count);
            // Two chains together.
            EnbClientGameObject[] upper = Chain(40, fromBelow), lower = Chain(25, fromBelow);
            Assert.False(Mount(upper[^1], lower[0]));
            Assert.True(Mount(upper[^2], lower[0], 1));
            // The way up finds a ring at its end.
            Assert.False(Mount(full[^1], full[0]));
            client.Removed.Clear();
            full[0].DestroyMounts();
            Assert.Equal(EnbPositionUpdateChecks.MostMounts, client.Removed.Count);
            Assert.Equal(client.Removed.Count, client.Removed.Distinct().Count());
        }
    });

    [Fact]
    public void TheMiddleOneOfAChainLeavesItsCarrier()
    {
        var client = new Client();
        EnbClientGameObject New(uint id) => Make(new EnbClientGameObject { ObjectId = id }, client, "", 1);
        EnbClientGameObject a = New(1), b = New(2), c = New(3);
        Assert.True(Mount(a, b) && Mount(b, c));
        // Packet 07 for the middle one: what it carries goes with it, and its carrier is free again.
        b.DestroyMounts();
        b.Destroy();
        Assert.Equal([3u], client.Removed);
        Assert.Null(a.Mounts[0].Mounted);
        a.DestroyMounts();
        Assert.Equal([3u], client.Removed);
        Assert.True(Mount(a, New(4)));
    }

    // 00725C60 as retail has it: into an object for every element that holds it.
    private static float RetailRadius(EnbClientGameObject on, float px, float py, float pz, float r)
    {
        for (int k = 0; k < on.Mounts.Count; k++)
        {
            if (on.Mounts[k].Mounted is not { ObjectType: 0x1D } c) continue;
            float t0 = c.LocalTransform.M14, t1 = c.LocalTransform.M24, t2 = c.LocalTransform.M34;
            float a = t0 + px, b = t1 + py, z = t2 + pz, aa = a * a;
            float sum = (b * b + z * z) + aa;
            if (sum != 0f && !float.IsNaN(sum))
            {
                double inv = EnbCollisionMath.InvSqrt((z * z + b * b) + aa);
                a = (float)(a * inv);
                b = (float)(b * inv);
                z = (float)(inv * z);
            }
            a *= c.MountRadius;
            b *= c.MountRadius;
            z *= c.MountRadius;
            float dx = (a + t0) - px, dy = (b + t1) - py, dz = (z + t2) - pz;
            float d = MathF.Sqrt((dz * dz + dy * dy) + dx * dx);
            if (d > r) r = d;
            r = RetailRadius(c, t0, t1, t2, r);
        }
        return r;
    }

    [Fact]
    public void TheRadiusIsRetailsAndGoesIntoAnObjectOnce()
    {
        var client = new Client();
        const string four = "[BASE-1]\nMount0=1\nMount1=2\nMount2=3\nMount3=4\n";
        var random = new Random(20261222);
        int below = 0, shared = 0;
        for (int round = 0; round < 400; round++)
        {
            var o = Enumerable.Range(1, 9).Select(i => Make(new EnbClientGameObject { ObjectId = (uint)i, ObjectType = (byte)(random.Next(8) == 0 ? 3 : 0x1D) }, client, four, 1)).ToArray();
            foreach (var x in o)
            {
                x.MountRadius = random.Next(12) == 0 ? float.NaN : random.NextSingle() * 50f;
                x.LocalTransform.M14 = random.Next(6) == 0 ? 0f : random.NextSingle() * 200f - 100f;
                x.LocalTransform.M24 = random.Next(6) == 0 ? 0f : random.NextSingle() * 200f - 100f;
                x.LocalTransform.M34 = random.Next(6) == 0 ? 0f : random.NextSingle() * 200f - 100f;
            }
            // Only later ones on earlier ones, some of them on many elements.
            for (int i = 0; i < o.Length - 1; i++)
                for (int k = 0; k < 4; k++)
                    if (random.Next(3) != 0) o[i].Mounts[k].Mounted = o[random.Next(i + 1, o.Length)];
            if (o.SelectMany(x => Enumerable.Range(0, 4).Select(k => x.Mounts[k].Mounted)).Where(x => x is not null).GroupBy(x => x).Any(g => g.Count() > 1)) shared++;
            float start = random.Next(20) == 0 ? float.NaN : random.NextSingle() * 60f;
            float expected = RetailRadius(o[0], 0f, 0f, 0f, start), got = o[0].ComputeMountRadius(0f, 0f, 0f, start);
            Assert.Equal(BitConverter.SingleToUInt32Bits(expected), BitConverter.SingleToUInt32Bits(got));
            if (expected > start) below++;
        }
        Assert.True(below > 200 && shared > 300, $"{below} {shared}");
        // Sixty objects, each on both elements of the one before.
        var chain = Enumerable.Range(10, 60).Select(i => Make(new EnbClientGameObject { ObjectId = (uint)i, ObjectType = 0x1D, Radius = i }, client, four, 1)).ToArray();
        for (int i = 0; i + 1 < chain.Length; i++)
            for (int k = 0; k < 2; k++) chain[i].Mounts[k].Mounted = chain[i + 1];
        Ends(() => Assert.True(chain[0].ComputeMountRadius(0f, 0f, 0f, 0f) >= 0f));
    }

    [Fact]
    public void UnmountFindsTheElementsAndUndoesTheMount()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 1 }, client, "[BASE-1]\nMount0=4 1,0,0,10,0,1,0,20,0,0,1,30\n", 1);
        var child = Make(new EnbClientGameObject { ObjectId = 2 }, client, "", 2);
        var pr = new Recorder();
        SetRenderObject(parent, pr);
        SetRenderObject(child, new Recorder());
        parent.Mount(child, 0, 0);
        Assert.True(parent.Unmount(child, -1, -1));
        Assert.Null(parent.Mounts[0].Mounted);
        Assert.Null(child.Mounts[0].MountedOn);
        Assert.Same(child, child.SpatialRoot);
        Assert.Equal(0f, child.LocalTransform.M14);
        Assert.Equal(["add 4", "remove"], pr.Calls);
        Assert.False(parent.Unmount(child, -1, -1));
    }

    [Fact]
    public void DestroyMountsRemovesAndDestroysTheMountedObjects()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 1 }, client, "[BASE-1]\nMount0=0\n", 1);
        var child = Make(new EnbClientGameObject { ObjectId = 2 }, client, "", 2);
        parent.Mount(child, 0, 0);
        parent.DestroyMounts();
        Assert.Equal([2u], client.Removed);
        Assert.Null(parent.Mounts[0].Mounted);
    }

    [Fact]
    public void AMountedObjectDestroyedUnmountsItself()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 1 }, client, "[BASE-1]\nMount0=0\n", 1);
        var child = Make(new EnbClientGameObject { ObjectId = 2 }, client, "", 2);
        parent.Mount(child, 0, 0);
        child.DestroyMounts();
        Assert.Null(parent.Mounts[0].Mounted);
        Assert.Empty(client.Removed);
    }

    [Fact]
    public void TheType1CObjectCapturesAndReleasesTheMountBone()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 7 }, client, "[BASE-1]\nMount0=9\n", 1);
        var child = Make(new EnbClientGameObjectType1C { ObjectId = 8, ObjectType = 0x1C }, client, "", 2);
        var pr = new Recorder();
        SetRenderObject(parent, pr);
        parent.Mount(child, 0, 0);
        Assert.Equal(7u, child.HolderId);
        Assert.Equal(9, child.HolderSlot);
        parent.Unmount(child, 0, 0);
        Assert.Equal(0u, child.HolderId);
        Assert.Equal(-1, child.HolderSlot);
        Assert.Equal(uint.MaxValue, child.AimId);
        Assert.Equal(["capture 9", "release 9"], pr.Calls);
    }

    [Fact]
    public void A1DChildWidensTheMountRadius()
    {
        var client = new Client();
        var parent = Make(new EnbClientGameObject { ObjectId = 1, Radius = 2f }, client, "[BASE-1]\nMount0=0 1,0,0,3,0,1,0,4,0,0,1,0\n", 1);
        var child = Make(new EnbClientGameObject { ObjectId = 2, ObjectType = 0x1D, Radius = 5f }, client, "[BASE-2]\nMount0=0\n", 2);
        parent.Mount(child, 0, 0);
        // the child at (3, 4, 0): v = (0.6, 0.8, 0) * 5 + (3, 4, 0) -> distance 10 from the parent.
        Assert.Equal(10f, parent.Radius, 4);
    }
}
