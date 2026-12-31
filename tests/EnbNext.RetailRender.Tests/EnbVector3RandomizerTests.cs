using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbVector3RandomizerTests
{
    private static void Reset(int seed = 0, int index = 0)
    {
        EnbRandom3Class.Global.Seed = seed;
        EnbRandom3Class.Global.Index = index;
    }

    private static float Unit(EnbRandom3Class r) => (float)r.Next() * EnbVector3Randomizer.IntScale;

    [Fact]
    public void Random3MatchesHandComputedRounds()
    {
        // Values worked out separately from the raw of 009D0250 (32-bit integer steps, SAR in the rotate; the second
        // keys read at [ESI + 00BC7780] after ESI += 4, i.e. 00BC7784..00BC7790).
        var r = new EnbRandom3Class(0, 0);
        Assert.Equal(unchecked((int)0xAD2EAA18), r.Next());
        Assert.Equal(0x667051BB, r.Next());
        Assert.Equal(unchecked((int)0xBEB8385D), r.Next());
        Assert.Equal(0x1293A6D6, r.Next());
        Assert.Equal(unchecked((int)0x9A1C341D), r.Next());
        Assert.Equal(5, r.Index);
        Assert.Equal(0, r.Seed);
        Assert.Equal(750964402, new EnbRandom3Class(0x12345678, 7).Next());
    }

    [Fact]
    public void GlobalStartsAtZero()
    {
        // 00A159C0 builds 00C40B10 with (0, 0); the first draw of a fresh state equals the hand value.
        var fresh = new EnbRandom3Class(0, 0);
        Assert.Equal(unchecked((int)0xAD2EAA18), fresh.Next());
        Assert.NotNull(EnbRandom3Class.Global);
    }

    [Fact]
    public void ScaleConstantIsTwoToTheMinus31()
    {
        Assert.Equal(0x30000000u, BitConverter.SingleToUInt32Bits(EnbVector3Randomizer.IntScale));
    }

    [Fact]
    public void BoxDrawsEachAxisTimesItsExtent()
    {
        Reset();
        var box = new EnbSolidBoxRandomizer(new Vector3(2f, 3f, 4f));
        var v = Vector3.Zero;
        box.GetVector(ref v);
        Assert.Equal(0xBFA5A2ACu, BitConverter.SingleToUInt32Bits(v.X));
        Assert.Equal(0x4019A87Au, BitConverter.SingleToUInt32Bits(v.Y));
        Assert.Equal(0xC0028F8Fu, BitConverter.SingleToUInt32Bits(v.Z));
        Assert.Equal(3, EnbRandom3Class.Global.Index);
    }

    [Fact]
    public void ConstructorsClampAtZero()
    {
        var box = new EnbSolidBoxRandomizer(new Vector3(-1f, float.NaN, 5f));
        Assert.Equal(new Vector3(0f, 0f, 5f), box.Extents);
        Assert.Equal(0f, new EnbSolidSphereRandomizer(-2f).Radius);
        Assert.Equal(0f, new EnbHollowSphereRandomizer(float.NaN).Radius);
        var c = new EnbSolidCylinderRandomizer(-1f, 2f);
        Assert.Equal(0f, c.Height);
        Assert.Equal(2f, c.Radius);
    }

    [Fact]
    public void ClassIdsAndExtents()
    {
        var box = new EnbSolidBoxRandomizer(new Vector3(1f, 7f, 3f));
        Assert.Equal(0, box.ClassId);
        Assert.Equal(7f, box.GetMaximumExtent());
        Assert.Equal(9f, new EnbSolidBoxRandomizer(new Vector3(1f, 7f, 9f)).GetMaximumExtent());
        Assert.Equal(1, new EnbSolidSphereRandomizer(2f).ClassId);
        Assert.Equal(2f, new EnbSolidSphereRandomizer(2f).GetMaximumExtent());
        Assert.Equal(2, new EnbHollowSphereRandomizer(2f).ClassId);
        var c = new EnbSolidCylinderRandomizer(5f, 2f);
        Assert.Equal(3, c.ClassId);
        Assert.Equal(5f, c.GetMaximumExtent());
        Assert.Equal(6f, new EnbSolidCylinderRandomizer(5f, 6f).GetMaximumExtent());
    }

    [Fact]
    public void ScaleZeroesANonPositiveFactor()
    {
        var box = new EnbSolidBoxRandomizer(new Vector3(1f, 2f, 3f));
        box.Scale(2f);
        Assert.Equal(new Vector3(2f, 4f, 6f), box.Extents);
        box.Scale(float.NaN);
        Assert.Equal(Vector3.Zero, box.Extents);
        var c = new EnbSolidCylinderRandomizer(1f, 2f);
        c.Scale(0.5f);
        Assert.Equal(0.5f, c.Height);
        Assert.Equal(1f, c.Radius);
        var s = new EnbSolidSphereRandomizer(4f);
        s.Scale(-1f);
        Assert.Equal(0f, s.Radius);
    }

    [Fact]
    public void SolidSphereRejectsOutsidePoints()
    {
        Reset(0, 0);
        var s = new EnbSolidSphereRandomizer(2f);
        var v = Vector3.Zero;
        s.GetVector(ref v);
        // Replay the draws: the loop keeps drawing triples until the squared length is not above r^2.
        var r = new EnbRandom3Class(0, 0);
        Vector3 e;
        do
        {
            e = new Vector3(Unit(r) * 2f, Unit(r) * 2f, Unit(r) * 2f);
        } while (e.X * e.X + e.Y * e.Y + e.Z * e.Z > 4f);
        Assert.Equal(e, v);
        Assert.Equal(r.Index, EnbRandom3Class.Global.Index);
        Assert.True(v.X * v.X + v.Y * v.Y + v.Z * v.Z <= 4f);
    }

    [Fact]
    public void HollowSphereScalesByTheInverseSquareRoot()
    {
        Reset(0, 0);
        var h = new EnbHollowSphereRandomizer(3f);
        var v = Vector3.Zero;
        h.GetVector(ref v);
        var r = new EnbRandom3Class(0, 0);
        Vector3 e;
        float s;
        do
        {
            e = new Vector3(Unit(r), Unit(r), Unit(r));
            s = e.X * e.X + e.Y * e.Y + e.Z * e.Z;
        } while (s > 1f || !(s > 0f));
        float k = EnbCollisionMath.InvSqrt(s) * 3f;
        Assert.Equal(new Vector3(k * e.X, k * e.Y, k * e.Z), v);
        Assert.InRange(v.Length(), 2.99f, 3.01f);
    }

    [Fact]
    public void CylinderDrawsHeightThenTheDisc()
    {
        Reset(0, 0);
        var c = new EnbSolidCylinderRandomizer(10f, 1f);
        var v = Vector3.Zero;
        c.GetVector(ref v);
        var r = new EnbRandom3Class(0, 0);
        float x = Unit(r) * 10f, y, z;
        do
        {
            y = Unit(r);
            z = Unit(r);
        } while (z * z + y * y > 1f);
        Assert.Equal(new Vector3(x, y, z), v);
    }

    [Fact]
    public void CloneCopiesTheValues()
    {
        var c = (EnbSolidCylinderRandomizer)new EnbSolidCylinderRandomizer(3f, 4f).Clone();
        Assert.Equal(3f, c.Height);
        Assert.Equal(4f, c.Radius);
        var b = (EnbSolidBoxRandomizer)new EnbSolidBoxRandomizer(new Vector3(1f, 2f, 3f)).Clone();
        Assert.Equal(new Vector3(1f, 2f, 3f), b.Extents);
        Assert.Equal(5f, ((EnbHollowSphereRandomizer)new EnbHollowSphereRandomizer(5f).Clone()).Radius);
        Assert.Equal(6f, ((EnbSolidSphereRandomizer)new EnbSolidSphereRandomizer(6f).Clone()).Radius);
        var d = new EnbSolidSphereRandomizer(1f);
        d.ScalarDeletingDestructor(0);
        Assert.False(d.Freed);
        d.ScalarDeletingDestructor(1);
        Assert.True(d.Freed);
    }

    [Fact]
    public void RecordsRoundTrip()
    {
        var rec = new EnbW3dVolumeRandomizer { ClassId = 3, Value1 = BitConverter.SingleToInt32Bits(4f),
            Value2 = BitConverter.SingleToInt32Bits(2f) };
        var c = Assert.IsType<EnbSolidCylinderRandomizer>(EnbVector3Randomizer.FromRecord(rec));
        Assert.Equal(4f, c.Height);
        Assert.Equal(2f, c.Radius);
        var back = new EnbW3dVolumeRandomizer();
        EnbVector3Randomizer.ToRecord(c, ref back);
        Assert.Equal(rec, back);

        var box = new EnbW3dVolumeRandomizer { ClassId = 0, Value1 = BitConverter.SingleToInt32Bits(1f),
            Value2 = BitConverter.SingleToInt32Bits(-2f), Value3 = BitConverter.SingleToInt32Bits(3f) };
        var b = Assert.IsType<EnbSolidBoxRandomizer>(EnbVector3Randomizer.FromRecord(box));
        Assert.Equal(new Vector3(1f, 0f, 3f), b.Extents);
        var boxBack = new EnbW3dVolumeRandomizer();
        EnbVector3Randomizer.ToRecord(b, ref boxBack);
        Assert.Equal(0, boxBack.ClassId);
        Assert.Equal(0, boxBack.Value2);

        Assert.IsType<EnbSolidSphereRandomizer>(EnbVector3Randomizer.FromRecord(new EnbW3dVolumeRandomizer { ClassId = 1 }));
        Assert.IsType<EnbHollowSphereRandomizer>(EnbVector3Randomizer.FromRecord(new EnbW3dVolumeRandomizer { ClassId = 2 }));
        Assert.Null(EnbVector3Randomizer.FromRecord(new EnbW3dVolumeRandomizer { ClassId = 4 }));
        Assert.Null(EnbVector3Randomizer.FromRecord(new EnbW3dVolumeRandomizer { ClassId = -1 }));
        var sphereBack = new EnbW3dVolumeRandomizer { Value2 = 77 };
        EnbVector3Randomizer.ToRecord(new EnbHollowSphereRandomizer(2.5f), ref sphereBack);
        Assert.Equal(2, sphereBack.ClassId);
        Assert.Equal(2.5f, BitConverter.Int32BitsToSingle(sphereBack.Value1));
        Assert.Equal(77, sphereBack.Value2);
    }
}
