using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>008C74E0's axis-0 path: the jump to 008C878A reads x0 / x1 / x2 from the stack slots [ESP+0x18] /
/// [ESP+0x1C] / [ESP+0x20], which that path never writes; the port reads what the last 008C74E0 on the same thread
/// left there and does not throw.</summary>
public sealed class EnbObbContactResidueTests
{
    private static readonly float C = MathF.Sqrt(0.5f);

    private static EnbOBBoxClass Obb(Vector3 c) => new() { M11 = 1f, M22 = 1f, M33 = 1f, Center = c, Extent = Vector3.One };

    private static EnbOBBoxClass TurnedZ(Vector3 c) => new() { M11 = C, M12 = -C, M21 = C, M22 = C, M33 = 1f, Center = c, Extent = Vector3.One };

    private static EnbOBBoxClass TurnedY(Vector3 c) => new() { M11 = C, M13 = C, M22 = 1f, M31 = -C, M33 = C, Center = c, Extent = Vector3.One };

    private static EnbCastResultStruct Result() => new() { Fraction = 1f, ComputeContactPoint = true };

    // Touching faces (x slab: u0 = r, u1 = u0, so not inside and no fraction) moving along y: no test sets an axis,
    // so 008C5460 ends with Fraction 0 and axis 0.
    private static EnbCastResultStruct AxisZero(Vector3 at)
    {
        var result = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(Obb(at), new Vector3(0f, 0.5f, 0f), Obb(at + new Vector3(2f, 0f, 0f)), ref result));
        Assert.Equal(0f, result.Fraction);
        Assert.False(result.StartBad);
        return result;
    }

    [Fact]
    public void AFreshThreadReadsAZeroResidue()
    {
        EnbCastResultStruct result = default;
        var t = new Thread(() => result = AxisZero(new Vector3(3f, 4f, 5f)));
        t.Start();
        t.Join();
        // A centre + 0 A0 + 0 A2 + 0 A1 + 0 * move.
        Assert.Equal(new Vector3(3f, 4f, 5f), result.ContactPoint);
    }

    [Fact]
    public void AnAFaceContactLeavesYInTheSlots()
    {
        var first = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(Obb(new Vector3(0f, 0.5f, 0f)), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref first));
        // Axis 1: y = B extent * (-1, -0, -0).
        Assert.Equal(new Vector3(-1f, 0f, 0f), EnbCollisionMath.StackResidue);
        var result = AxisZero(Vector3.Zero);
        Assert.Equal(new Vector3(-1f, 0f, 0f), result.ContactPoint);
    }

    [Fact]
    public void ABFaceContactWritesNoSlot()
    {
        var first = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(Obb(new Vector3(0f, 0.5f, 0f)), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref first));
        var second = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(TurnedZ(Vector3.Zero), new Vector3(20f, 0f, 0f), Obb(new Vector3(10f, 0f, 0f)), ref second));
        Assert.Equal(new Vector3(-1f, 0f, 0f), EnbCollisionMath.StackResidue);
        var result = AxisZero(new Vector3(1f, 1f, 1f));
        Assert.Equal(new Vector3(0f, 1f, 1f), result.ContactPoint);
    }

    [Fact]
    public void ACrossAxisContactLeavesBxX1AndX2()
    {
        var first = Result();
        Assert.True(EnbCollisionMath.CastOBBoxOBBox(TurnedZ(Vector3.Zero), new Vector3(20f, 0f, 0f), TurnedY(new Vector3(10f, 0f, 0f)), ref first));
        var r = EnbCollisionMath.StackResidue;
        // Axis 14: [ESP+0x18] keeps bx = Fraction * 0 + 10 from 008C7577; x1 = sel(d1 = c, side -1) * 1 = -1.
        Assert.Equal(10f, r.X);
        Assert.Equal(-1f, r.Y);
        var result = AxisZero(Vector3.Zero);
        // Identity A at the origin: ((x0 * 1 + x2 * 0) + x1 * 0) + 0 and so on.
        Assert.Equal(r, result.ContactPoint);
    }
}
