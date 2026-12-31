using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// OBBoxCollisionTestClass's constructor 0092DF40, its creator 0075FB00 (the game scene's swept box over the mesh list),
// and SpecialRenderInfoClass's constructor 009310B0.
public sealed class EnbCollisionTestCtorTests
{
    private sealed class Probe : EnbRenderObjClass
    {
        public int ClassId;
        public bool Overlaps;
        public bool WritesBox = true;
        public EnbAABoxClass ObjectBox;
        public int Casts;
        public EnbAABoxIntersectionTest LastBoxTest;
        public Vector3 LastSweepMin;

        public override bool IntersectAABox(in EnbAABoxIntersectionTest test)
        {
            LastBoxTest = test;
            return Overlaps;
        }

        public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
        {
            Casts++;
            LastSweepMin = test.SweepMin;
            test.Result.Fraction = test.Result.Fraction * 0.5f;
            return true;
        }

        public override void GetObjectBox(ref EnbAABoxClass box)
        {
            if (WritesBox) box = ObjectBox;
        }

        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => ClassId;
    }

    private static EnbOBBoxClass Box(Vector3 c, Vector3 e) => new()
    {
        M11 = 1f, M22 = 1f, M33 = 1f, Center = c, Extent = e,
    };

    [Fact]
    public void TheConstructorCopiesAndPadsTheSweepBox()
    {
        var box = Box(new Vector3(1f, 2f, 3f), Vector3.One);
        var move = new Vector3(2f, -1f, 0f);
        var result = new EnbCastResultStruct { Fraction = 0.75f };
        var test = new EnbOBBoxCollisionTest(box, move, result, 0x10);
        Assert.Equal(0x10, test.CollisionType);
        Assert.Null(test.CollidedRenderObj);
        Assert.Equal(0.75f, test.Result.Fraction);
        Assert.Equal(move, test.Move);
        Assert.Equal(box.Center, test.Box.Center);
        float e = 1f + 0.01f;
        Assert.Equal(new Vector3(1f - e, (2f + -1f) - e, 3f - e), test.SweepMin);
        Assert.Equal(new Vector3((2f + 1f) + e, e + 2f, e + 3f), test.SweepMax);
    }

    [Fact]
    public void ARotatedBoxPadsByItsWorldExtentAndAnUnorderedEndOnlyMovesTheMinimum()
    {
        // Basis rows (0, 1, 0), (1, 0, 0), (0, 0, 1): the x extent is the box's y extent.
        var box = new EnbOBBoxClass { M12 = 1f, M21 = 1f, M33 = 1f, Center = Vector3.Zero, Extent = new Vector3(1f, 2f, 3f) };
        var test = new EnbOBBoxCollisionTest(box, new Vector3(float.NaN, 0f, 0f), default, 1);
        Assert.Equal(2f + 0.01f, test.SweepMax.X);
        Assert.True(float.IsNaN(test.SweepMin.X));
        Assert.Equal(-(1f + 0.01f), test.SweepMin.Y);
        Assert.Equal(3f + 0.01f, test.SweepMax.Z);
    }

    [Fact]
    public void TheCastAllWalkCastsOverlappingObjectsAndTheLandClass()
    {
        var scene = new EnbGameScene(true);
        var hit = new Probe { Overlaps = true };
        var miss = new Probe { Overlaps = false };
        var land = new Probe { Overlaps = false, ClassId = 0x23 };
        var excluded = new Probe { Overlaps = true };
        foreach (var p in new[] { hit, miss, land, excluded }) scene.MeshList.AddTail(p);
        var result = new EnbCastResultStruct { Fraction = 1f };
        var box = Box(Vector3.Zero, Vector3.One);
        var end = Box(new Vector3(4f, 0f, 0f), new Vector3(2f, 1f, 1f));
        scene.CollideSweptOBBox(box, end, new Vector3(4f, 0f, 0f), ref result, excluded, true);
        Assert.Equal((1, 0, 1, 0), (hit.Casts, miss.Casts, land.Casts, excluded.Casts));
        Assert.Equal(0.25f, result.Fraction);
        // The 16 corners span x -1..6, y / z -1..1: centre (max + min) * 0.5, extent (max - min) * 0.5, type 0x10.
        Assert.Equal(0x10, hit.LastBoxTest.CollisionType);
        Assert.Equal(new Vector3(2.5f, 0f, 0f), hit.LastBoxTest.Box.Center);
        Assert.Equal(new Vector3(3.5f, 1f, 1f), hit.LastBoxTest.Box.Extent);
        Assert.Equal(new Vector3(-1.01f, -1.01f, -1.01f), hit.LastSweepMin);
    }

    [Fact]
    public void TheNearWalkTestsTheEndCentreAgainstTheObjectBoxGrownByTheEndRadius()
    {
        var scene = new EnbGameScene(true);
        var end = Box(new Vector3(10f, 0f, 0f), new Vector3(3f, 0f, 4f)); // radius 5
        var near = new Probe { Overlaps = true, ObjectBox = new EnbAABoxClass { Center = Vector3.Zero, Extent = Vector3.One } };
        var m = EnbMatrix3D.Identity;
        m.M14 = 4f; // local centre x = 10 - 4 = 6, inside 1 + 5
        near.SetTransform(m);
        var far = new Probe { Overlaps = true, ObjectBox = new EnbAABoxClass { Center = Vector3.Zero, Extent = Vector3.One } };
        var excludedLand = new Probe { Overlaps = true, ClassId = 0x23 };
        foreach (var p in new[] { near, far, excludedLand }) scene.MeshList.AddTail(p);
        var result = new EnbCastResultStruct { Fraction = 1f };
        scene.CollideSweptOBBox(Box(Vector3.Zero, Vector3.One), end, new Vector3(10f, 0f, 0f), ref result, excludedLand, false);
        Assert.Equal((1, 0, 1), (near.Casts, far.Casts, excludedLand.Casts));
        Assert.Equal(0.25f, result.Fraction);
    }

    [Fact]
    public void AnObjectBoxTheObjectDoesNotWriteIsZero()
    {
        // 0075FB00's object box stack slot: nothing in the call wrote it, so 0; the zero box widened by the end box
        // radius holds the local centre, so the object is cast.
        var scene = new EnbGameScene(true);
        var probe = new Probe { Overlaps = true, WritesBox = false };
        scene.MeshList.AddTail(probe);
        var result = new EnbCastResultStruct { Fraction = 1f };
        scene.CollideSweptOBBox(Box(Vector3.Zero, Vector3.One), Box(Vector3.Zero, Vector3.One), Vector3.Zero, ref result, null, false);
        Assert.Equal(1, probe.Casts);
    }

    [Fact]
    public void TheSpecialRenderInfoConstructorSetsTheType()
    {
        var camera = new EnbCameraClass();
        var info = new EnbSpecialRenderInfoClass(camera, 1);
        Assert.Equal(1, info.RenderType);
    }
}
