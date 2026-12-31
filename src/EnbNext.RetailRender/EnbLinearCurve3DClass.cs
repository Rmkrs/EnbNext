using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The WW3D LinearCurve3DClass (Curve3DClass constructor 008D3AD0, vtable 00B005AC) the LinearRandomSeek
/// effect keeps at +0xF0: +4 the post-load flag, +8 IsLooping, +0xC the keys (DynamicVectorClass, vtable 00B0C6B8).
/// Slots ported: vt+0x14 008D4210 Evaluate, vt+0x2C 008D3E40 Add_Key, vt+0x34 008D3F80 Clear_Keys (the keys' vt+0xC,
/// 008D4C90). vt+0 006F1A30 (008D3C40, then FreeMemory with bit 0) is the destructor.</summary>
public sealed class EnbLinearCurve3DClass
{
    /// <summary>+0xC.</summary>
    public EnbHeapDynamicVector<EnbCurve3DKey> Keys = EnbHeapDynamicVector<EnbCurve3DKey>.Empty;

    /// <summary>vt+0x2C 008D3E40(point, time): i = 0; while i is below the count and key i's time is below the time or
    /// unordered (FLD key, FCOMP time, TEST AH,0x1 / JZ) i + 1; the key inserted at i through the keys' grow rule
    /// (EnbHeapDynamicVector.Insert). Returns i.</summary>
    public int AddKey(Vector3 point, float time)
    {
        int i = 0;
        while (i < Keys.ActiveCount)
        {
            if (time <= Keys[i].Time) break;
            i++;
        }
        Keys.Insert(i, new EnbCurve3DKey { Point = point, Time = time });
        return i;
    }

    /// <summary>The Curve3DClass destructor 008D3C40 (fastcall): the vtable 00B0C680, the keys' vtable 00B0C6D0 and their
    /// VectorClass part (<see cref="EnbHeapDynamicVector{T}.Destruct"/>), the vtable 00AE84D0. vt+0 006F1A30 is it, then
    /// FreeMemory with bit 0.</summary>
    public void Destruct() => Keys.Destruct();

    /// <summary>vt+0x34 008D3F80: a jump to the keys' vt+0xC (008D4C90).</summary>
    public void ClearKeys() => Keys.Clear();

    /// <summary>vt+0x14 008D4210(time, out) (thiscall, RET 8), in the asm order: the time below key 0's or unordered (TEST
    /// AH,0x1) -&gt; key 0's point; not below the last key's (TEST AH,0x1 clear) -&gt; its point. Else i = 0, while the time
    /// is above key i + 1's (TEST AH,0x41: ordered greater) i + 1; A = key i, B = key i + 1; d = B - A per axis; u = (time -
    /// A.t) / (B.t - A.t) (FDIVP) stored as float; per axis d * u + A.</summary>
    public void Evaluate(float time, out Vector3 result)
    {
        var keys = Keys.All;
        if (!(time >= keys[0].Time))
        {
            result = keys[0].Point;
            return;
        }
        int n = Keys.ActiveCount;
        if (!(time < keys[n - 1].Time))
        {
            result = keys[n - 1].Point;
            return;
        }
        int i = 0;
        while (time > keys[i + 1].Time) i++;
        ref readonly var a = ref keys[i];
        ref readonly var b = ref keys[i + 1];
        float dx = b.Point.X - a.Point.X;
        float dy = b.Point.Y - a.Point.Y;
        float dz = b.Point.Z - a.Point.Z;
        float u = (time - a.Time) / (b.Time - a.Time);
        float x = dx * u;
        float y = dy * u;
        float z = dz * u;
        result = new Vector3(x + a.Point.X, y + a.Point.Y, z + a.Point.Z);
    }
}
