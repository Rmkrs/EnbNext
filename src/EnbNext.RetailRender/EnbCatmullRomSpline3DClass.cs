using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>A Curve3DClass key: +0 the point, +0xC the time (16 bytes).</summary>
public struct EnbCurve3DKey
{
    public Vector3 Point;
    public float Time;
}

/// <summary>A HermiteSpline3DClass tangent pair: +0 InTangent, +0xC OutTangent (24 bytes).</summary>
public struct EnbHermiteTangents
{
    public Vector3 InTangent;
    public Vector3 OutTangent;
}

/// <summary>The WW3D Catmull-Rom spline (Curve3DClass constructor 008D3AD0, the Hermite part inline in 006F0FD0, vtable
/// 00B004D0) the SplineRandomSeek effect keeps at +0xEC: +4 the post-load flag, +8 IsLooping, +0xC the keys
/// (DynamicVectorClass, vtable 00B0C6B8), +0x24 TangentsDirty, +0x28 the tangents (DynamicVectorClass, vtable 00B00528).
/// Slots ported: vt+0x14 008D60F0 Evaluate, vt+0x2C 008D6400 Add_Key (over 008D3E40), vt+0x34 008D6530 Clear_Keys,
/// vt+0x38 008D6270 Evaluate_Derivative, vt+0x44 008D57E0 Update_Tangents.</summary>
public sealed class EnbCatmullRomSpline3DClass
{
    private const float Half = 0.5f;  // 00AE7930
    private const float Quarter = 0.25f;  // 00AE7A38
    /// <summary>+8: 0 from 008D3AD0.</summary>
    public bool IsLooping;
    /// <summary>+0xC.</summary>
    public EnbHeapDynamicVector<EnbCurve3DKey> Keys = EnbHeapDynamicVector<EnbCurve3DKey>.Empty;
    /// <summary>+0x24: 1 from 006F0FD0.</summary>
    public bool TangentsDirty = true;
    /// <summary>+0x28.</summary>
    public EnbHeapDynamicVector<EnbHermiteTangents> Tangents = EnbHeapDynamicVector<EnbHermiteTangents>.Empty;

    /// <summary>The destructor 006F1250 inlines for the spline at effect +0xEC (the tangents' vtable 00B00544 has vt+0
    /// 006F2490): the tangents (+0x28, vtable 00B00544) VectorClass part, then the Curve3DClass destructor 008D3C40 (the
    /// keys' VectorClass part).</summary>
    public void Destruct()
    {
        Tangents.Destruct();
        Keys.Destruct();
    }

    /// <summary>vt+0x2C 008D6400(point, time): i = 008D3E40 (the first key whose time is not below the time, else the
    /// count; the key inserted there through the keys' grow rule); TangentsDirty set; i below 0 or above the tangent count
    /// -&gt; i; a zero tangent pair inserted at i through the tangents' grow rule. Returns i.</summary>
    public int AddKey(Vector3 point, float time)
    {
        int i = 0;
        while (i < Keys.ActiveCount)
        {
            if (time <= Keys[i].Time) break;
            i++;
        }
        Keys.Insert(i, new EnbCurve3DKey { Point = point, Time = time });
        TangentsDirty = true;
        if (i < 0 || Tangents.ActiveCount < i) return i;
        Tangents.Insert(i, default);
        return i;
    }

    /// <summary>vt+0x34 008D6530: the tangents' vt+0xC (006F1FD0), the keys' vt+0xC (008D3F80 -&gt; 008D4C90),
    /// TangentsDirty set.</summary>
    public void ClearKeys()
    {
        Tangents.Clear();
        Keys.Clear();
        TangentsDirty = true;
    }

    private ReadOnlySpan<EnbCurve3DKey> KeySpan => Keys.Entries;
    private ReadOnlySpan<EnbHermiteTangents> TangentSpan => Tangents.Entries;

    /// <summary>vt+0x14 008D60F0(time, out): outside the keys the nearest one's point; else TangentsDirty -&gt; vt+0x44, then the evaluation (<see
    /// cref="EnbHermiteSpline3DMath"/>).</summary>
    public void Evaluate(float time, out Vector3 result)
    {
        if (EnbHermiteSpline3DMath.IsOutside(KeySpan, Keys.ActiveCount, time, out result)) return;
        if (TangentsDirty) UpdateTangents();
        EnbHermiteSpline3DMath.Evaluate(KeySpan, TangentSpan, time, out result);
    }

    /// <summary>vt+0x38 008D6270(time, out): the time held between the keys; TangentsDirty -&gt; vt+0x44; then the slope.</summary>
    public void EvaluateDerivative(float time, out Vector3 result)
    {
        time = EnbHermiteSpline3DMath.Hold(KeySpan, Keys.ActiveCount, time);
        if (TangentsDirty) UpdateTangents();
        EnbHermiteSpline3DMath.EvaluateDerivative(KeySpan, TangentSpan, time, out result);
    }

    /// <summary>vt+0x44 008D57E0, in the asm order. n = the key count; below 2: n times tangent 0's in and
    /// out zeroed (retail indexes slot 0 every pass). Tangent 0's in and tangent n-1's out zeroed. Looping: out[0] = (p1 -
    /// p[n-2]) * 0.5, in[n-1] = out[0]; else out[0] = (p1 - p0) * 0.25, in[n-1] = (p[n-1] - p[n-2]) * 0.25. dl = t[n-1] -
    /// t[n-2], d0 = t1 - t0, s = d0 + dl: in[n-1] *= (dl + dl) / s, out[0] *= (d0 + d0) / s. Each inner i: in[i] = (p[i+1] -
    /// p[i-1]) * 0.5, out[i] = in[i]; D = t[i+1] - t[i-1]; in[i] *= ((t[i] - t[i-1]) * 2) / D, out[i] *= ((t[i+1] - t[i]) *
    /// 2) / D. TangentsDirty cleared.</summary>
    public void UpdateTangents()
    {
        int n = Keys.ActiveCount;
        // n 0: retail writes tangent -1's out (before the array); the port's index faults there.
        var keys = Keys.All;
        var tan = Tangents.All;
        if (n < 2)
        {
            for (int i = 0; i < n; i++)
            {
                tan[0].InTangent = Vector3.Zero;
                tan[0].OutTangent = Vector3.Zero;
            }
        }
        int l = n - 1;
        tan[0].InTangent = Vector3.Zero;
        tan[l].OutTangent = Vector3.Zero;
        if (IsLooping)
        {
            tan[0].OutTangent.X = (keys[1].Point.X - keys[l - 1].Point.X) * Half;
            tan[0].OutTangent.Y = (keys[1].Point.Y - keys[l - 1].Point.Y) * Half;
            tan[0].OutTangent.Z = (keys[1].Point.Z - keys[l - 1].Point.Z) * Half;
            tan[l].InTangent = tan[0].OutTangent;
        }
        else
        {
            tan[0].OutTangent.X = (keys[1].Point.X - keys[0].Point.X) * Quarter;
            tan[0].OutTangent.Y = (keys[1].Point.Y - keys[0].Point.Y) * Quarter;
            tan[0].OutTangent.Z = (keys[1].Point.Z - keys[0].Point.Z) * Quarter;
            tan[l].InTangent.X = (keys[l].Point.X - keys[l - 1].Point.X) * Quarter;
            tan[l].InTangent.Y = (keys[l].Point.Y - keys[l - 1].Point.Y) * Quarter;
            tan[l].InTangent.Z = (keys[l].Point.Z - keys[l - 1].Point.Z) * Quarter;
        }
        float dl = keys[l].Time - keys[l - 1].Time;
        float d0 = keys[1].Time - keys[0].Time;
        float s = d0 + dl;
        float kl = (dl + dl) / s;
        float k0 = (d0 + d0) / s;
        tan[l].InTangent.X = kl * tan[l].InTangent.X;
        tan[l].InTangent.Y = kl * tan[l].InTangent.Y;
        tan[l].InTangent.Z = kl * tan[l].InTangent.Z;
        tan[0].OutTangent.X = k0 * tan[0].OutTangent.X;
        tan[0].OutTangent.Y = k0 * tan[0].OutTangent.Y;
        tan[0].OutTangent.Z = k0 * tan[0].OutTangent.Z;
        for (int i = 1; i < n - 1; i++)
        {
            tan[i].InTangent.X = (keys[i + 1].Point.X - keys[i - 1].Point.X) * Half;
            tan[i].InTangent.Y = (keys[i + 1].Point.Y - keys[i - 1].Point.Y) * Half;
            tan[i].InTangent.Z = (keys[i + 1].Point.Z - keys[i - 1].Point.Z) * Half;
            tan[i].OutTangent = tan[i].InTangent;
            float d = keys[i + 1].Time - keys[i - 1].Time;
            float a = keys[i].Time - keys[i - 1].Time;
            float kin = (a + a) / d;
            float b = keys[i + 1].Time - keys[i].Time;
            float kout = (b + b) / d;
            tan[i].InTangent.X = kin * tan[i].InTangent.X;
            tan[i].InTangent.Y = kin * tan[i].InTangent.Y;
            tan[i].InTangent.Z = kin * tan[i].InTangent.Z;
            tan[i].OutTangent.X = kout * tan[i].OutTangent.X;
            tan[i].OutTangent.Y = kout * tan[i].OutTangent.Y;
            tan[i].OutTangent.Z = kout * tan[i].OutTangent.Z;
        }
        TangentsDirty = false;
    }
}
