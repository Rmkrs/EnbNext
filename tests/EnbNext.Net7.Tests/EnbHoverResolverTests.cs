using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

// The star map hover resolver 007B7880 -> 009671B0.
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHoverResolverTests
{
    private static readonly EnbClientGameObject[] s_objects = [.. Enumerable.Range(0, 10).Select(id => new EnbClientGameObject { ObjectId = (uint)id })];

    private sealed class Marker(int id, float x, float y, EnbRenderObjClass? obj = null) : IEnbHoverMarker
    {
        public EnbClientGameObject? GetObject() => s_objects[id];
        public float ScreenX => x;
        public float ScreenY => y;
        public EnbRenderObjClass? GetRenderObject()
        {
            obj?.AddRef();
            return obj;
        }
    }

    private static EnbStarMapHoverResolver Resolver(float x = 0.5f, float y = 0.5f)
    {
        var camera = new EnbCameraClass();
        camera.SetClipPlanes(1f, 1000f);
        return new EnbStarMapHoverResolver { X = x, Y = y, HalfWidth = 0.01f, HalfHeight = 0.01f, LayerCamera = camera };
    }

    [Fact]
    public void NoMarker_ReportsAndChangesNothing()
    {
        var lines = new List<int>();
        EnbStarMapHoverResolver.ReportFailIfTriggered = (_, _, l) => lines.Add(l);
        try
        {
            var r = Resolver();
            r.ConsiderMarker(null, Vector3.Zero, 1f, 1f);
            Assert.Equal(new[] { 0x42 }, lines);
            Assert.Equal(0, r.BestKind);
        }
        finally { EnbStarMapHoverResolver.ReportFailIfTriggered = null; }
    }

    [Fact]
    public void AMarkerUnderThePointer_IsKindThree_AndBeatsKindOne()
    {
        var r = Resolver();
        r.ConsiderMarker(new Marker(1, 0.7f, 0.5f), new Vector3(0.52f, 0.5f, -1f), 0.1f, 0.1f);
        Assert.Equal((1, 1), ((int?)r.Best?.ObjectId, r.BestKind));
        Assert.Equal(0.02f * 0.02f, r.BestScore, 6);
        r.ConsiderMarker(new Marker(2, 0.505f, 0.5f), new Vector3(0.9f, 0.9f, -1f), 0.1f, 0.1f);
        Assert.Equal((2, 3), ((int?)r.Best?.ObjectId, r.BestKind));
        // A kind 1 never replaces a kind 3.
        r.ConsiderMarker(new Marker(3, 0.7f, 0.5f), new Vector3(0.5f, 0.5f, -1f), 0.1f, 0.1f);
        Assert.Equal(2, (int?)r.Best?.ObjectId);
    }

    [Fact]
    public void TheSameKind_KeepsTheLowerScore()
    {
        var r = Resolver();
        r.ConsiderMarker(new Marker(1, 0.7f, 0.5f), new Vector3(0.55f, 0.5f, -1f), 0.1f, 0.1f);
        r.ConsiderMarker(new Marker(2, 0.7f, 0.5f), new Vector3(0.51f, 0.5f, -1f), 0.1f, 0.1f);
        r.ConsiderMarker(new Marker(3, 0.7f, 0.5f), new Vector3(0.53f, 0.5f, -1f), 0.1f, 0.1f);
        Assert.Equal(2, (int?)r.Best?.ObjectId);
    }

    [Fact]
    public void APointInFrontOfTheCamera_OrTooFar_IsNothing()
    {
        var r = Resolver();
        r.ConsiderMarker(new Marker(1, 0.7f, 0.5f), new Vector3(0.5f, 0.5f, 1f), 0.1f, 0.1f);
        r.ConsiderMarker(new Marker(2, 0.7f, 0.5f), new Vector3(0.8f, 0.5f, -1f), 0.1f, 0.1f);
        Assert.Equal(0, r.BestKind);
    }

    [Fact]
    public void TheMarkerUnderThePointerId_SetsTheCurrentKindOnly()
    {
        var r = Resolver();
        r.Current = s_objects[4];
        r.ConsiderMarker(new Marker(4, 0.5f, 0.5f), Vector3.Zero, 0.1f, 0.1f);
        Assert.Equal(3, r.CurrentKind);
        Assert.Equal(0, r.BestKind);
    }

    private static EnbAABoxRenderObjClass Box(Vector3 at, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x10u);
        void V(int o, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o + 8), v.Z);
        }
        V(0x2C, Vector3.Zero);
        V(0x38, extent);
        var box = new EnbAABoxRenderObjClass(new EnbW3dBox(bytes));
        var m = EnbMatrix3D.Identity;
        m.M14 = at.X; m.M24 = at.Y; m.M34 = at.Z;
        box.SetTransform(m);
        box.SetCollisionType(0x10);
        box.SetVisible(true);
        return box;
    }

    [Fact]
    public void ARenderObjectHit_IsKindTwo_AndItsReferenceIsReturned()
    {
        var r = Resolver();
        var box = Box(new Vector3(0f, 0f, -10f), new Vector3(2f, 2f, 2f));
        int before = box.RefCount;
        r.ConsiderMarker(new Marker(9, 0.7f, 0.5f, box), new Vector3(0.5f, 0.5f, -10f), 0.1f, 0f);
        Assert.Equal(before, box.RefCount);
        Assert.Equal((9, 2), ((int?)r.Best?.ObjectId, r.BestKind));
        Assert.Equal(10f, r.BestScore);
    }
}
