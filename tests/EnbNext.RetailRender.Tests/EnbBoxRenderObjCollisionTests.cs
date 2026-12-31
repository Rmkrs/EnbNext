using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The AABox Cast_Ray 00999770 with CollisionMath 008C9500 and the face normals 00BF9640
/// (008C8F90).</summary>
public sealed class EnbBoxRenderObjCollisionTests
{
    private static bool Cast(EnbRenderObjClass obj, EnbRayCollisionTest test) => obj.CastRay(ref test);

    private static EnbAABoxRenderObjClass Box(Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x10); // collision type 1 -> bits (1 << 1) | 1
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return new EnbAABoxRenderObjClass(new EnbW3dBox(bytes));
    }

    private static EnbRayCollisionTest Test(Vector3 p0, Vector3 p1, int type = 2)
    {
        var d = p1 - p0;
        return new EnbRayCollisionTest
        {
            CollisionType = type,
            Ray = new EnbLineSegClass { P0 = p0, P1 = p1, Delta = d, Direction = Vector3.Normalize(d), Length = d.Length() },
            Result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true },
        };
    }

    [Fact]
    public void ARayHitsTheNearFaceWithItsNormal()
    {
        var box = Box(new Vector3(10f, 0f, 0f), new Vector3(1f, 1f, 1f));
        var test = Test(new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f));
        Assert.True(box.CastRay(ref test));
        Assert.Same(box, test.CollidedRenderObj);
        Assert.Equal(9f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), test.Result.Normal);
        Assert.Equal(new Vector3(9f, 0f, 0f), test.Result.ContactPoint);
    }

    [Fact]
    public void FromAboveTheNormalIsPlusZAndAMissIsFalse()
    {
        var box = Box(Vector3.Zero, new Vector3(2f, 2f, 2f));
        var down = Test(new Vector3(0.5f, 0.5f, 10f), new Vector3(0.5f, 0.5f, -10f));
        Assert.True(box.CastRay(ref down));
        Assert.Equal(new Vector3(0f, 0f, 1f), down.Result.Normal);
        Assert.Equal(0.4f, down.Result.Fraction);

        var miss = Test(new Vector3(5f, 0f, 10f), new Vector3(5f, 0f, -10f));
        Assert.False(box.CastRay(ref miss));
        Assert.Null(miss.CollidedRenderObj);
    }

    [Fact]
    public void AStartInsideSetsStartBadAndAFartherHitKeepsTheFraction()
    {
        var box = Box(Vector3.Zero, new Vector3(1f, 1f, 1f));
        var inside = Test(Vector3.Zero, new Vector3(5f, 0f, 0f));
        Assert.True(box.CastRay(ref inside));
        Assert.True(inside.Result.StartBad);

        var nearer = Test(new Vector3(-10f, 0f, 0f), new Vector3(10f, 0f, 0f));
        nearer.Result.Fraction = 0.1f;
        Assert.False(box.CastRay(ref nearer));
        Assert.Equal(0.1f, nearer.Result.Fraction);
    }

    [Fact]
    public void TheTypeMaskAndAnimationHiddenSkipTheTest()
    {
        var box = Box(Vector3.Zero, new Vector3(1f, 1f, 1f));
        Assert.False(Cast(box, Test(new Vector3(-5f, 0f, 0f), new Vector3(5f, 0f, 0f), type: 4)));
        box.SetAnimationHidden(true);
        Assert.False(Cast(box, Test(new Vector3(-5f, 0f, 0f), new Vector3(5f, 0f, 0f))));
    }

    [Fact]
    public void TheWorldBoxFollowsThePosition()
    {
        var box = Box(Vector3.Zero, new Vector3(1f, 1f, 1f));
        box.SetPosition(new Vector3(0f, 0f, 50f));
        var test = Test(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 100f));
        Assert.True(box.CastRay(ref test));
        Assert.Equal(new Vector3(0f, 0f, -1f), test.Result.Normal);
        Assert.Equal(0.49f, test.Result.Fraction);
    }
}
