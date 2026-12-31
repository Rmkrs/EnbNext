using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The oriented box sweeps 008C89B0 / 008C8B90 / 008C8880 over 008C5460 (008C7100, 008C72F0, 008C6FD0, 00447C40)
/// behind the box Cast_AABox / Cast_OBBox slots.</summary>
public sealed class EnbBoxRenderObjSweepTests
{
    private static EnbW3dBox Bytes(bool oriented, Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), oriented ? 0x11u : 0x10u);
        void V(int at, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), v.Z);
        }
        V(0x2C, center);
        V(0x38, extent);
        return new EnbW3dBox(bytes);
    }

    private static EnbOBBoxClass Obb(Vector3 c, Vector3 e) => new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = c, Extent = e };

    private static EnbOBBoxCollisionTest ObbTest(Vector3 c, Vector3 move) => new()
    {
        CollisionType = 2,
        Box = Obb(c, Vector3.One),
        Move = move,
        Result = new EnbCastResultStruct { Fraction = 1f },
    };

    [Fact]
    public void AnOBBoxSweptIntoAnAABoxHitsItsNearFace()
    {
        var box = new EnbAABoxRenderObjClass(Bytes(false, new Vector3(10f, 0f, 0f), Vector3.One));
        var test = ObbTest(Vector3.Zero, new Vector3(20f, 0f, 0f));
        Assert.True(box.CastOBBox(ref test));
        Assert.Same(box, test.CollidedRenderObj);
        Assert.Equal(8f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), test.Result.Normal);
    }

    [Fact]
    public void AnAABoxSweptIntoAnOBBoxAndAStartInside()
    {
        var box = new EnbOBBoxRenderObjClass(Bytes(true, new Vector3(0f, 10f, 0f), Vector3.One));
        var test = new EnbAABoxCollisionTest
        {
            CollisionType = 2,
            Box = new EnbAABoxClass { Center = Vector3.Zero, Extent = Vector3.One },
            Move = new Vector3(0f, 20f, 0f),
            Result = new EnbCastResultStruct { Fraction = 1f },
        };
        Assert.True(box.CastAABox(ref test));
        Assert.Equal(8f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(0f, -1f, 0f), test.Result.Normal);

        var inside = new EnbAABoxCollisionTest
        {
            CollisionType = 2,
            Box = new EnbAABoxClass { Center = new Vector3(0f, 10.5f, 0f), Extent = Vector3.One },
            Move = new Vector3(1f, 0f, 0f),
            Result = new EnbCastResultStruct { Fraction = 1f },
        };
        Assert.True(box.CastAABox(ref inside));
        Assert.True(inside.Result.StartBad);
        Assert.Equal(0f, inside.Result.Fraction);
    }

    [Fact]
    public void AnOBBoxSweptIntoATurnedOBBoxAndAMiss()
    {
        var box = new EnbOBBoxRenderObjClass(Bytes(true, Vector3.Zero, new Vector3(1f, 2f, 1f)));
        box.SetTransform(new EnbMatrix3D { M11 = 0f, M12 = -1f, M21 = 1f, M22 = 0f, M33 = 1f, M14 = 5f });
        var test = ObbTest(new Vector3(-10f, 0f, 0f), new Vector3(20f, 0f, 0f));
        Assert.True(box.CastOBBox(ref test));
        Assert.Equal(12f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), test.Result.Normal);

        var miss = ObbTest(new Vector3(-10f, 5f, 0f), new Vector3(20f, 0f, 0f));
        Assert.False(box.CastOBBox(ref miss));
        Assert.Null(miss.CollidedRenderObj);
    }

    [Fact]
    public void TheContactPointGoesTo008C74E0AndInvSqrtIsRetails()
    {
        var box = new EnbAABoxRenderObjClass(Bytes(false, new Vector3(10f, 0f, 0f), Vector3.One));
        var test = ObbTest(Vector3.Zero, new Vector3(20f, 0f, 0f));
        test.Result.ComputeContactPoint = true;
        Assert.True(box.CastOBBox(ref test));
        Assert.Equal(new Vector3(9f, 0f, 0f), test.Result.ContactPoint);
        Assert.Equal(0.5f, EnbCollisionMath.InvSqrt(4f), 5);
        Assert.Equal(1f, EnbCollisionMath.InvSqrt(1f), 5);
    }
}
