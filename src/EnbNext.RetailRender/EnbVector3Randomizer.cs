using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The 0x10-byte W3dVolumeRandomizer chunk layout (+0 kind 0..3, +4 / +8 / +0xC the kind's values) as dwords.</summary>
public struct EnbW3dVolumeRandomizer
{
    /// <summary>+0: the kind (the randomizer's Class_ID).</summary>
    public int ClassId;
    /// <summary>+4.</summary>
    public int Value1;
    /// <summary>+8.</summary>
    public int Value2;
    /// <summary>+0xC.</summary>
    public int Value3;
}

/// <summary>Vector3Randomizer, base vtable 00B17118 (dtor 00A15AA0; the slots +4..+0x14 are the purecall 009CCD10).
/// Slot order of every kind: +0 scalar deleting destructor, +4 Class_ID, +8 Get_Vector, +0xC Get_Maximum_Extent,
/// +0x10 Scale, +0x14 Clone, +0x18 (+0x1C for the cylinder) the kind's values. The draws use the process-wide
/// Random3Class 00C40B10 (<see cref="EnbRandom3Class.Global"/>): (float)(FILD n) * 2^-31 (00B170F4, exact) gives
/// [-1, 1), times the extent rounded to 24 bits.</summary>
public abstract class EnbVector3Randomizer
{
    /// <summary>00B170F4: 2^-31.</summary>
    public const float IntScale = 4.656612873077393e-10f;

    /// <summary>Set when the scalar deleting destructor ran with bit 0 (FreeMemory).</summary>
    public bool Freed { get; private set; }

    /// <summary>The kind's scalar deleting destructor (00A15AC0 box, 00A15C50 solid sphere, 00A15E60 hollow sphere,
    /// 00A16050 cylinder; each as the base's 00A15AA0): the vtable back to 00B17118, FreeMemory when bit 0 is set.</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>vt+4.</summary>
    public abstract int ClassId { get; }

    /// <summary>vt+8: a random vector in the volume.</summary>
    public abstract void GetVector(ref Vector3 v);

    /// <summary>vt+0xC.</summary>
    public abstract float GetMaximumExtent();

    /// <summary>vt+0x10.</summary>
    public abstract void Scale(float factor);

    /// <summary>vt+0x14: a copy of the same kind (AllocateMemory and the base vtable first, then the kind's).</summary>
    public abstract EnbVector3Randomizer Clone();

    /// <summary>The draw (float)(FILD n) * 2^-31 of the global Random3Class.</summary>
    protected static float Unit() => EnbX87.MulI32(EnbRandom3Class.Global.Next(), IntScale);

    /// <summary>The scale factor of 00A15B80 / 00A15DA0 / 00A15F60 / 00A16180: FCOMP 0.0 (00AE7244), TEST AH,0x41,
    /// JZ: kept when above 0, else 0 (below, equal or unordered).</summary>
    protected static float ScaleFactor(float factor) => factor > 0f ? factor : 0f;

    /// <summary>The constructors' clamp (FCOMP 0.0, TEST AH,0x41, JNZ to FLD 0.0): the value when above 0, else 0.</summary>
    protected static float Clamp(float value) => value > 0f ? value : 0f;

    /// <summary>009155F0(record): by the kind 0..3 a new solid box (the three floats copied by FLD / FSTP into a local,
    /// then 00A159D0), solid sphere (00A15BC0(+4)), hollow sphere (00A15DD0(+4)) or solid cylinder (00A15F90(+4, +8));
    /// any other kind null. A static helper of the emitter definition (vt+0x128 of 00B10920).</summary>
    public static EnbVector3Randomizer? FromRecord(in EnbW3dVolumeRandomizer record)
    {
        switch ((uint)record.ClassId)
        {
            case 0:
                return new EnbSolidBoxRandomizer(new Vector3(Fld(record.Value1), Fld(record.Value2), Fld(record.Value3)));
            case 1:
                return new EnbSolidSphereRandomizer(BitConverter.Int32BitsToSingle(record.Value1));
            case 2:
                return new EnbHollowSphereRandomizer(BitConverter.Int32BitsToSingle(record.Value1));
            case 3:
                return new EnbSolidCylinderRandomizer(BitConverter.Int32BitsToSingle(record.Value1),
                    BitConverter.Int32BitsToSingle(record.Value2));
            default:
                return null;
        }
    }

    /// <summary>009156D0(randomizer, record): +0 = vt+4; then by vt+4 again: 0 the three floats of vt+0x18 (x by FLD /
    /// FSTP, y and z by MOV); 1 and 2 +4 = vt+0x18; 3 +4 = vt+0x1C (height), +8 = vt+0x18 (radius); any other kind
    /// writes only +0. A static helper of the emitter definition (vt+0x12C of 00B10920).</summary>
    public static void ToRecord(EnbVector3Randomizer randomizer, ref EnbW3dVolumeRandomizer record)
    {
        record.ClassId = randomizer.ClassId;
        switch (randomizer)
        {
            case EnbSolidBoxRandomizer box:
                record.Value1 = EnbX87.FldFstp(BitConverter.SingleToInt32Bits(box.Extents.X));
                record.Value2 = BitConverter.SingleToInt32Bits(box.Extents.Y);
                record.Value3 = BitConverter.SingleToInt32Bits(box.Extents.Z);
                break;
            case EnbSolidSphereRandomizer solid:
                record.Value1 = BitConverter.SingleToInt32Bits(solid.Radius);
                break;
            case EnbHollowSphereRandomizer hollow:
                record.Value1 = BitConverter.SingleToInt32Bits(hollow.Radius);
                break;
            case EnbSolidCylinderRandomizer cylinder:
                record.Value1 = BitConverter.SingleToInt32Bits(cylinder.Height);
                record.Value2 = BitConverter.SingleToInt32Bits(cylinder.Radius);
                break;
        }
    }

    private static float Fld(int bits) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(bits));
}

/// <summary>Solid box randomizer, vtable 00B170FC, 0x10 bytes: +4..+0xC the half extents.</summary>
public sealed class EnbSolidBoxRandomizer : EnbVector3Randomizer
{
    /// <summary>+4..+0xC; vt+0x18 00A15A50 returns their address.</summary>
    public Vector3 Extents;

    /// <summary>00A159D0(&amp;extents): each component clamped at 0 (above 0 kept, else 0).</summary>
    public EnbSolidBoxRandomizer(Vector3 extents)
    {
        Extents = new Vector3(Clamp(extents.X), Clamp(extents.Y), Clamp(extents.Z));
    }

    private EnbSolidBoxRandomizer(EnbSolidBoxRandomizer other) => Extents = other.Extents;

    /// <summary>00A15A40: 0.</summary>
    public override int ClassId => 0;

    /// <summary>00A15AE0: x, y, z in turn = (draw * 2^-31) * extent.</summary>
    public override void GetVector(ref Vector3 v) => GetVector(Extents, ref v);

    /// <summary>00A15AE0 for a box that lies on its caller's stack (009C2390).</summary>
    internal static void GetVector(Vector3 extents, ref Vector3 v)
    {
        v.X = Unit() * extents.X;
        v.Y = Unit() * extents.Y;
        v.Z = Unit() * extents.Z;
    }

    /// <summary>00A15B50: a = x unless y is at least x (ordered), then y; the result a when above z, else z.</summary>
    public override float GetMaximumExtent()
    {
        float a = Extents.Y >= Extents.X ? Extents.Y : Extents.X;
        return a > Extents.Z ? a : Extents.Z;
    }

    /// <summary>00A15B80(factor): factor above 0 kept, else 0; each extent = factor * extent.</summary>
    public override void Scale(float factor)
    {
        float f = ScaleFactor(factor);
        Extents.X = f * Extents.X;
        Extents.Y = f * Extents.Y;
        Extents.Z = f * Extents.Z;
    }

    /// <summary>00A15A60: a new box with the three dwords copied.</summary>
    public override EnbVector3Randomizer Clone() => new EnbSolidBoxRandomizer(this);
}

/// <summary>Solid sphere randomizer, vtable 00B17130, 8 bytes: +4 the radius.</summary>
public sealed class EnbSolidSphereRandomizer : EnbVector3Randomizer
{
    /// <summary>+4; vt+0x18 00A15C10.</summary>
    public float Radius;

    /// <summary>00A15BC0(radius): clamped at 0.</summary>
    public EnbSolidSphereRandomizer(float radius) => Radius = Clamp(radius);

    private EnbSolidSphereRandomizer(EnbSolidSphereRandomizer other) => Radius = other.Radius;

    /// <summary>00A15C00: 1.</summary>
    public override int ClassId => 1;

    /// <summary>00A15C70: r2 = r * r (stored float); x, y, z = (draw * 2^-31) * r, again while ((x * x + y * y) +
    /// z * z) is above r2 (the FCOMP, TEST AH,0x41: equal or unordered ends the loop).</summary>
    public override void GetVector(ref Vector3 v)
    {
        float r2 = Radius * Radius;
        while (true)
        {
            v.X = Unit() * Radius;
            v.Y = Unit() * Radius;
            float z = Unit() * Radius;
            v.Z = z;
            float sum = v.X * v.X + v.Y * v.Y + z * z;
            if (!(sum > r2)) return;
        }
    }

    /// <summary>00A15D90: the radius.</summary>
    public override float GetMaximumExtent() => Radius;

    /// <summary>00A15DA0(factor): factor above 0 kept, else 0; radius = factor * radius.</summary>
    public override void Scale(float factor) => Radius = ScaleFactor(factor) * Radius;

    /// <summary>00A15C20.</summary>
    public override EnbVector3Randomizer Clone() => new EnbSolidSphereRandomizer(this);
}

/// <summary>Hollow sphere randomizer, vtable 00B1714C, 8 bytes: +4 the radius.</summary>
public sealed class EnbHollowSphereRandomizer : EnbVector3Randomizer
{
    /// <summary>+4; vt+0x18 00A15E20.</summary>
    public float Radius;

    /// <summary>00A15DD0(radius): clamped at 0.</summary>
    public EnbHollowSphereRandomizer(float radius) => Radius = Clamp(radius);

    private EnbHollowSphereRandomizer(EnbHollowSphereRandomizer other) => Radius = other.Radius;

    /// <summary>00A15E10: 2.</summary>
    public override int ClassId => 2;

    /// <summary>00A15E80: x, y, z = draw * 2^-31; s = (x * x + y * y) + z * z (stored float); drawn again while s is
    /// above 1.0 (00AE7240) or s is not above 0.0 (00AE7244, unordered included); then k = 00447C40(s) * radius and
    /// each component = k * component.</summary>
    public override void GetVector(ref Vector3 v)
    {
        float s;
        while (true)
        {
            v.X = Unit();
            v.Y = Unit();
            float z = Unit();
            v.Z = z;
            s = v.X * v.X + v.Y * v.Y + z * z;
            if (s > 1f) continue;
            if (!(s > 0f)) continue;
            break;
        }
        float k = EnbCollisionMath.InvSqrt(s) * Radius;
        v.X = k * v.X;
        v.Y = k * v.Y;
        v.Z = k * v.Z;
    }

    /// <summary>00A15F50: the radius.</summary>
    public override float GetMaximumExtent() => Radius;

    /// <summary>00A15F60(factor): factor above 0 kept, else 0; radius = factor * radius.</summary>
    public override void Scale(float factor) => Radius = ScaleFactor(factor) * Radius;

    /// <summary>00A15E30.</summary>
    public override EnbVector3Randomizer Clone() => new EnbHollowSphereRandomizer(this);
}

/// <summary>Solid cylinder randomizer (along x), vtable 00B17168, 0xC bytes: +4 the height, +8 the radius.</summary>
public sealed class EnbSolidCylinderRandomizer : EnbVector3Randomizer
{
    /// <summary>+4; vt+0x1C 00A16010.</summary>
    public float Height;
    /// <summary>+8; vt+0x18 00A16000.</summary>
    public float Radius;

    /// <summary>00A15F90(height, radius): each clamped at 0.</summary>
    public EnbSolidCylinderRandomizer(float height, float radius)
    {
        Height = Clamp(height);
        Radius = Clamp(radius);
    }

    private EnbSolidCylinderRandomizer(EnbSolidCylinderRandomizer other)
    {
        Height = other.Height;
        Radius = other.Radius;
    }

    /// <summary>00A15FF0: 3.</summary>
    public override int ClassId => 3;

    /// <summary>00A16070: x = (draw * 2^-31) * height stored; r2 = r * r; y, z = (draw * 2^-31) * r, again while
    /// (z * z + y * y) is above r2; then y and z stored.</summary>
    public override void GetVector(ref Vector3 v)
    {
        v.X = Unit() * Height;
        float r2 = Radius * Radius;
        float y, z;
        do
        {
            y = Unit() * Radius;
            z = Unit() * Radius;
        } while (z * z + y * y > r2);
        v.Z = z;
        v.Y = y;
    }

    /// <summary>00A16160: the height unless the radius is at least the height (ordered), then the radius.</summary>
    public override float GetMaximumExtent() => Radius >= Height ? Radius : Height;

    /// <summary>00A16180(factor): factor above 0 kept, else 0; height and radius each = factor * value.</summary>
    public override void Scale(float factor)
    {
        float f = ScaleFactor(factor);
        Height = f * Height;
        Radius = f * Radius;
    }

    /// <summary>00A16020.</summary>
    public override EnbVector3Randomizer Clone() => new EnbSolidCylinderRandomizer(this);
}
