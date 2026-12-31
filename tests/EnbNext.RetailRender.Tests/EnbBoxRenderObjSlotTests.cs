using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The box render objects' collision slots vt+0xD4..0xE0 (009997D0..009998D0, 0099A600..0099A720) with
/// 008E2B60 / 008E2DF0, 008E22D0, 008C50D0 and the base virtuals.</summary>
public sealed class EnbBoxRenderObjSlotTests
{
    private static EnbW3dBox Bytes(bool oriented, Vector3 center, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), oriented ? 0x11u : 0x10u); // collision type 1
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

    private static EnbAABoxRenderObjClass AA(Vector3 c, Vector3 e) => new(Bytes(false, c, e));
    private static EnbOBBoxRenderObjClass OB(Vector3 c, Vector3 e) => new(Bytes(true, c, e));

    private static bool CastAABox(EnbRenderObjClass obj, EnbAABoxCollisionTest test) => obj.CastAABox(ref test);

    private static EnbAABoxCollisionTest Sweep(Vector3 c, Vector3 e, Vector3 move, int type = 2) => new()
    {
        CollisionType = type,
        Box = new EnbAABoxClass { Center = c, Extent = e },
        Move = move,
        Result = new EnbCastResultStruct { Fraction = 1f },
    };

    private static EnbOBBoxClass Obb(Vector3 c, Vector3 e) => new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = c, Extent = e };

    [Fact]
    public void AnAABoxSweepHitsTheNearFace()
    {
        var box = AA(new Vector3(10f, 0f, 0f), Vector3.One);
        var test = Sweep(Vector3.Zero, Vector3.One, new Vector3(20f, 0f, 0f));
        Assert.True(box.CastAABox(ref test));
        Assert.Same(box, test.CollidedRenderObj);
        Assert.Equal(8f / 20f, test.Result.Fraction);
        Assert.Equal(new Vector3(-1f, 0f, 0f), test.Result.Normal);
    }

    [Fact]
    public void AnAABoxSweepStartingInsideAndAMiss()
    {
        var box = AA(Vector3.Zero, Vector3.One);
        var inside = Sweep(new Vector3(0.5f, 0f, 0f), Vector3.One, new Vector3(5f, 0f, 0f));
        Assert.True(box.CastAABox(ref inside));
        Assert.True(inside.Result.StartBad);
        Assert.Equal(0f, inside.Result.Fraction);

        var miss = Sweep(new Vector3(10f, -10f, 0f), Vector3.One, new Vector3(0f, 20f, 0f));
        Assert.False(box.CastAABox(ref miss));
        Assert.Null(miss.CollidedRenderObj);
        Assert.False(CastAABox(box, Sweep(new Vector3(-10f, 0f, 0f), Vector3.One, new Vector3(20f, 0f, 0f), type: 4)));
    }

    [Fact]
    public void TheIntersectionSlots()
    {
        var aa = AA(Vector3.Zero, Vector3.One);
        var ob = OB(Vector3.Zero, Vector3.One);
        var near = new EnbAABoxClass { Center = new Vector3(1.5f, 0f, 0f), Extent = Vector3.One };
        var far = new EnbAABoxClass { Center = new Vector3(3f, 0f, 0f), Extent = Vector3.One };
        Assert.True(aa.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = 2, Box = near }));
        Assert.False(aa.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = 2, Box = far }));
        Assert.False(aa.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = 4, Box = near }));
        Assert.True(ob.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = 2, Box = near }));
        Assert.False(ob.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = 2, Box = far }));

        var obNear = Obb(new Vector3(0f, 1.5f, 0f), Vector3.One);
        var obFar = Obb(new Vector3(0f, 3f, 0f), Vector3.One);
        Assert.True(aa.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = 2, Box = obNear }));
        Assert.False(aa.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = 2, Box = obFar }));
        Assert.True(ob.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = 2, Box = obNear }));
        Assert.False(ob.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = 2, Box = obFar }));
        Assert.False(ob.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = 4, Box = obNear }));
    }

    [Fact]
    public void TheBaseSlotsAreFalseAndTheOrientedSweepsPassTheirGuards()
    {
        var obj = new TestRenderObjClass();
        Assert.False(CastAABox(obj, Sweep(Vector3.Zero, Vector3.One, Vector3.UnitX)));
        var none = new EnbOBBoxCollisionTest { CollisionType = -1 };
        Assert.False(obj.CastOBBox(ref none));
        Assert.False(obj.IntersectAABox(new EnbAABoxIntersectionTest { CollisionType = -1 }));
        Assert.False(obj.IntersectOBBox(new EnbOBBoxIntersectionTest { CollisionType = -1 }));

        var ob = OB(Vector3.Zero, Vector3.One);
        Assert.False(CastAABox(ob, Sweep(Vector3.Zero, Vector3.One, Vector3.UnitX, type: 4)));
        Assert.True(CastAABox(ob, Sweep(Vector3.Zero, Vector3.One, Vector3.UnitX)));
        var aa = AA(Vector3.Zero, Vector3.One);
        var start = new EnbOBBoxCollisionTest { CollisionType = 2, Box = Obb(Vector3.Zero, Vector3.One), Result = new EnbCastResultStruct { Fraction = 1f } };
        Assert.True(aa.CastOBBox(ref start));
        Assert.True(start.Result.StartBad);
    }
}
