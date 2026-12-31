using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

// The world pick 00512BB0, the CRT qsort 00A29387 and the comparators 0040980E / 0040A213, the game object's
// vt+0x24 006F4C20 / vt+0x30 006F2CC0.
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbWorldPickTests
{
    private sealed class Obj(byte type, Vector3 at, float radius, uint id = 0) : IEnbMainViewGameObject
    {
        public EnbRenderObjClass? RenderObject => null;
        public byte ObjectType => type;
        public uint ObjectId => id;
        public Vector3 GetPosition() => at;
        public float GetDistanceRadius() => radius;
    }

    private sealed class Node(IEnbMainViewGameObject? obj, IEnbClientObjectListNode? next) : IEnbClientObjectListNode
    {
        public IEnbClientObjectListNode? Next => next;
        public IEnbMainViewGameObject? Object => obj;
    }

    private sealed class Client(IEnbClientObjectListNode head, uint id112C = 0) : IEnbMainViewPickClient
    {
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public readonly List<int> Asserts = [];
        public IEnbMainViewSClient? GetSClient() => null;
        public int Mode => 0;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) => Asserts.Add(line);
        public IEnbMainViewGameObject? GetPlayerObject() => null;
        public IEnbClientObjectListNode? ObjectList => head;
        public uint Id112C => id112C;
    }

    private static IEnbClientObjectListNode List(params IEnbMainViewGameObject[] objs)
    {
        IEnbClientObjectListNode node = new Node(null, null); // the tail
        for (int i = objs.Length - 1; i >= 0; i--) node = new Node(objs[i], node);
        return node;
    }

    private static EnbMainView View(Client client)
    {
        var camera = new EnbCameraClass();
        camera.SetClipPlanes(1f, 1000f);
        return new EnbMainView { Client = client, Camera = camera };
    }

    [Fact]
    public void APlainObjectOnTheRay_IsPicked()
    {
        var o = new Obj(1, new Vector3(0f, 0f, -50f), 5f);
        Assert.Same(o, View(new Client(List(o))).PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));
        Assert.Equal(1, EnbMainView.PickInfoCount);
        Assert.Equal(-1f, EnbMainView.PickInfos[0].Size);
        Assert.Equal(2500f, EnbMainView.PickInfos[0].Distance2);
    }

    [Fact]
    public void AnObjectOffTheRay_OrSkippedByType_IsNotPicked()
    {
        var off = new Obj(1, new Vector3(40f, 0f, -50f), 5f);
        var skipped = new Obj(5, new Vector3(0f, 0f, -50f), 5f);
        var self = new Obj(0, new Vector3(0f, 0f, -60f), 5f, 7);
        Assert.Null(View(new Client(List(off, skipped, self), 7)).PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));
        Assert.Equal(0, EnbMainView.PickInfoCount);
    }

    [Fact]
    public void TheClearFlag_SetsItForTheList()
    {
        // No target: the flag is set, so the type 0 object with the client's +0x112C id is skipped.
        var self = new Obj(0, new Vector3(0f, 0f, -60f), 5f, 7);
        Assert.Null(View(new Client(List(self), 7)).PickWorldObjectAtScreenPoint(0.5f, 0.5f, false));
        var other = new Obj(0, new Vector3(0f, 0f, -60f), 5f, 8);
        Assert.Same(other, View(new Client(List(other), 7)).PickWorldObjectAtScreenPoint(0.5f, 0.5f, false));
    }

    [Fact]
    public void ANearSizedObject_OccludesTheFarOne()
    {
        var near = new Obj(2, new Vector3(0f, 0f, -20f), 5f);
        var far = new Obj(1, new Vector3(0f, 0f, -100f), 5f);
        var client = new Client(List(near, far));
        Assert.Same(near, View(client).PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));
        Assert.True(EnbMainView.PickInfos[0].Occluder);
        Assert.Empty(client.Asserts);
        Assert.Same(far, View(new Client(List(far))).PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));
    }

    [Fact]
    public void TheEmptyList_HeadWithoutNext_PicksNothing()
    {
        Assert.Null(View(new Client(new Node(null, null))).PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));
    }

    [Fact]
    public void Qsort_SortsDescendingWithTheComparatorShape()
    {
        var rng = new Random(5);
        foreach (int n in new[] { 0, 1, 2, 5, 8, 9, 17, 40, 64 })
        {
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = rng.Next(20);
            EnbCrtQsort.Sort<int>(a, 4, (x, y) => Math.Sign(y - x));
            for (int i = 1; i < n; i++) Assert.True(a[i - 1] >= a[i]);
        }
    }

    [Fact]
    public void Qsort_ShortSortOfTwoEquals_SwapsThem()
    {
        // 00A294DB: the largest stays at lo for a tie and is swapped to hi.
        var a = new[] { 0, 1 };
        EnbCrtQsort.Sort<int>(a, 4, (x, y) => 0);
        Assert.Equal(new[] { 1, 0 }, a);
    }

    private sealed class GClient : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC => 0;
        public float ZMin10D4 => -10f;
        public float ZMax10D8 => 10f;
        public float XMin10DC => -100f;
        public float YMin10E0 => -100f;
        public float XMax10E4 => 100f;
        public float YMax10E8 => 100f;
    }

    private static unsafe EnbClientGameObject At(byte type, Vector3 position)
    {
        var o = new EnbClientGameObject { ObjectType = type, Client = new GClient() };
        var state = EnbTestPositionState.New(EnbMatrix3D.Identity);
        state->Position = position;
        EnbTestPositionState.Give(o, state);
        return o;
    }

    [Fact]
    public void GetClientObjectPosition_ClampsTypeOneToTheSector()
    {
        var o = At(1, new Vector3(500f, -500f, -50f));
        Assert.Equal(new Vector3(100f, -100f, -10f), o.GetPosition());
        var t = At(2, new Vector3(500f, -500f, -50f));
        Assert.Equal(new Vector3(500f, -500f, -50f), t.GetPosition());
        t.Radius = 3f;
        Assert.Equal(3f, t.GetDistanceRadius());
        Assert.Equal(Vector3.Zero, new EnbClientGameObject { ObjectType = 2, Client = new GClient() }.GetPosition());
    }
}
