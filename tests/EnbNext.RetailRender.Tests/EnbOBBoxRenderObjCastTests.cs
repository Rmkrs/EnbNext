using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The OBBox Cast_Ray 0099A5A0 with CollisionMath 008C9770.</summary>
public sealed class EnbOBBoxRenderObjCastTests
{
    private static bool Cast(EnbRenderObjClass obj, EnbRayCollisionTest test) => obj.CastRay(ref test);

    private static EnbOBBoxRenderObjClass Box(Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x11); // oriented, collision type 1
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return new EnbOBBoxRenderObjClass(new EnbW3dBox(bytes));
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

    // A quarter turn about z, translated to x = 5: box axis 0 is world +y, axis 1 world -x.
    private static EnbOBBoxRenderObjClass Turned()
    {
        var box = Box(Vector3.Zero, new Vector3(1f, 2f, 1f));
        box.SetTransform(new EnbMatrix3D { M11 = 0f, M12 = -1f, M21 = 1f, M22 = 0f, M33 = 1f, M14 = 5f });
        return box;
    }

    [Fact]
    public void ARayAlongXHitsTheTurnedBoxOnItsAxisOneFace()
    {
        var box = Turned();
        var test = Test(new Vector3(-10f, 0f, 0f), new Vector3(10f, 0f, 0f));
        Assert.True(box.CastRay(ref test));
        Assert.Same(box, test.CollidedRenderObj);
        Assert.Equal(13f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), test.Result.Normal);
        Assert.Equal(new Vector3(3f, 0f, 0f), test.Result.ContactPoint);
    }

    [Fact]
    public void ASideZeroHitNegatesTheAxis()
    {
        var box = Turned();
        var test = Test(new Vector3(5f, -10f, 0f), new Vector3(5f, 10f, 0f));
        Assert.True(box.CastRay(ref test));
        Assert.Equal(9f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(0f, -1f, 0f), test.Result.Normal);
        Assert.Equal(new Vector3(5f, -1f, 0f), test.Result.ContactPoint);
    }

    [Fact]
    public void AMissAStartInsideAndTheMasks()
    {
        var box = Turned();
        Assert.False(Cast(box, Test(new Vector3(-10f, 3f, 0f), new Vector3(10f, 3f, 0f))));
        var inside = Test(new Vector3(5f, 0f, 0f), new Vector3(9f, 0f, 0f));
        Assert.True(box.CastRay(ref inside));
        Assert.True(inside.Result.StartBad);
        Assert.False(Cast(box, Test(new Vector3(-10f, 0f, 0f), new Vector3(10f, 0f, 0f), type: 4)));
        box.SetAnimationHidden(true);
        Assert.False(Cast(box, Test(new Vector3(-10f, 0f, 0f), new Vector3(10f, 0f, 0f))));
    }
}
