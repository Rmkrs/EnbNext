using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The evaluation both 3D splines share: 008D60F0, 008D6270 and the interval search 008D3F90.</summary>
internal static class EnbHermiteSpline3DMath
{
    private const float Three = 3f;   // 00AE7960
    private const float Six = 6f;     // 00B024F4
    private const float Four = 4f;    // 00AEA664

    /// <summary>008D3F90(time, &amp;i0, &amp;i1, &amp;t): i = 0; while the time is above key i + 1's
    /// (FCOMP with TEST AH,0x41: ordered greater) i + 1; i0 = i, i1 = i + 1, t = (time - t_i) / (t_i1 - t_i).</summary>
    private static float FindInterval(ReadOnlySpan<EnbCurve3DKey> keys, float time, out int i0)
    {
        int i = 0;
        while (time > keys[i + 1].Time) i++;
        i0 = i;
        return (time - keys[i].Time) / (keys[i + 1].Time - keys[i].Time);
    }

    /// <summary>The start of 008D60F0: the time below key 0's or unordered (TEST AH,0x1) gives key 0's point, above the last key's (TEST
    /// AH,0x41) the last one's.</summary>
    public static bool IsOutside(ReadOnlySpan<EnbCurve3DKey> keys, int count, float time, out Vector3 result)
    {
        if (!(time >= keys[0].Time))
        {
            result = keys[0].Point;
            return true;
        }
        if (time > keys[count - 1].Time)
        {
            result = keys[count - 1].Point;
            return true;
        }
        result = default;
        return false;
    }

    /// <summary>The rest of 008D60F0: t2 = t*t, t3 = t2*t; h0 = ((t3 + t3) - t2*3) + 1, h1 = t2*3 - (t3 + t3), h2 = (t3 - (t2 + t2)) + t,
    /// h3 = t3 - t2.</summary>
    public static void Evaluate(ReadOnlySpan<EnbCurve3DKey> keys, ReadOnlySpan<EnbHermiteTangents> tangents, float time, out Vector3 result)
    {
        float t = FindInterval(keys, time, out int i);
        float t2 = t * t;
        float t3 = t2 * t;
        float twoT3 = t3 + t3;
        float threeT2 = t2 * Three;
        float h0 = (twoT3 - threeT2) + 1f;
        float h1 = threeT2 - twoT3;
        float h2 = (t3 - (t2 + t2)) + t;
        float h3 = t3 - t2;
        Combine(keys, tangents, i, h0, h1, h2, h3, out result);
    }

    /// <summary>The start of 008D6270: the time held between the first key's (which an unordered one gets too) and the last key's.</summary>
    public static float Hold(ReadOnlySpan<EnbCurve3DKey> keys, int count, float time)
    {
        float first = keys[0].Time;
        float last = keys[count - 1].Time;
        if (!(time > first)) time = first;
        if (time >= last) time = last;
        return time;
    }

    /// <summary>The rest of 008D6270: t2 = t*t; d0 = t2*6 - t*6, d1 = t*6 - t2*6, d2 = (t2*3 - t*4) + 1, d3 = t2*3 - (t + t).</summary>
    public static void EvaluateDerivative(ReadOnlySpan<EnbCurve3DKey> keys, ReadOnlySpan<EnbHermiteTangents> tangents, float time, out Vector3 result)
    {
        float t = FindInterval(keys, time, out int i);
        float t2 = t * t;
        float sixT2 = t2 * Six;
        float sixT = t * Six;
        float d0 = sixT2 - sixT;
        float d1 = sixT - sixT2;
        float d2 = (t2 * Three - t * Four) + 1f;
        float d3 = t2 * Three - (t + t);
        Combine(keys, tangents, i, d0, d1, d2, d3, out result);
    }

    // The shared tail of 008D60F0 / 008D6270: ((c3 * in[i1] + c2 * out[i0]) + c0 * p[i0]) + c1 * p[i1] per axis.
    private static void Combine(ReadOnlySpan<EnbCurve3DKey> keys, ReadOnlySpan<EnbHermiteTangents> tangents, int i, float c0, float c1, float c2, float c3, out Vector3 result)
    {
        ref readonly var p0 = ref keys[i].Point;
        ref readonly var p1 = ref keys[i + 1].Point;
        ref readonly var o0 = ref tangents[i].OutTangent;
        ref readonly var n1 = ref tangents[i + 1].InTangent;
        result.X = c3 * n1.X + c2 * o0.X + c0 * p0.X + c1 * p1.X;
        result.Y = c3 * n1.Y + c2 * o0.Y + c0 * p0.Y + c1 * p1.Y;
        result.Z = c3 * n1.Z + c2 * o0.Z + c0 * p0.Z + c1 * p1.Z;
    }
}

/// <summary>A spline through points with tangents its maker gives (0x40 bytes on the retail heap, vtable 00B02968: the slots of
/// <see cref="EnbCatmullRomSpline3DClass"/> but the last one, 007186D0, which works out no tangents and only clears +0x24). A position state made
/// during play owns it (00718510), so it lies on the retail heap here too. Its one user calls the slots it needs, so the port has them as methods.</summary>
public unsafe struct EnbHermiteSpline3D
{
    /// <summary>+0xC</summary>
    public EnbHeapDynamicVector<EnbCurve3DKey> Keys;
    /// <summary>+0x24</summary>
    public bool TangentsDirty;
    /// <summary>+0x28</summary>
    public EnbHeapDynamicVector<EnbHermiteTangents> Tangents;

    /// <summary>The constructor, inline in 00718510 (008D3AD0 for the first part).</summary>
    public static EnbHermiteSpline3D* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbHermiteSpline3D>();
        self->Keys.Construct();
        self->TangentsDirty = true;
        self->Tangents.Construct();
        return self;
    }

    /// <summary>vt+0(1) 007186F0 over 00718720: the tangents' block, then the keys' (008D3C40), then the spline.</summary>
    public static void Delete(EnbHermiteSpline3D* self)
    {
        self->Tangents.Destruct();
        self->Keys.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>vt+0x2C 008D6400 (over 008D3E40): a key in front of the first one whose time is not below its own, with two tangents of 0; its
    /// place.</summary>
    public int AddKey(Vector3 point, float time)
    {
        int i = 0;
        while (i < Keys.ActiveCount && !(Keys.Vector[i].Time >= time)) i++;
        Keys.Insert(i, new EnbCurve3DKey { Point = point, Time = time });
        TangentsDirty = true;
        Tangents.Insert(i, default);
        return i;
    }

    /// <summary>vt+0x3C 008D6550</summary>
    public readonly void SetTangents(int index, Vector3 inTangent, Vector3 outTangent)
    {
        Tangents.Vector[index].InTangent = inTangent;
        Tangents.Vector[index].OutTangent = outTangent;
    }

    private readonly ReadOnlySpan<EnbCurve3DKey> KeySpan => new(Keys.Vector, Keys.ActiveCount);
    private readonly ReadOnlySpan<EnbHermiteTangents> TangentSpan => new(Tangents.Vector, Tangents.ActiveCount);

    /// <summary>vt+0x14 008D60F0</summary>
    public void Evaluate(float time, out Vector3 result)
    {
        if (EnbHermiteSpline3DMath.IsOutside(KeySpan, Keys.ActiveCount, time, out result)) return;
        TangentsDirty = false;
        EnbHermiteSpline3DMath.Evaluate(KeySpan, TangentSpan, time, out result);
    }

    /// <summary>vt+0x38 008D6270</summary>
    public void EvaluateDerivative(float time, out Vector3 result)
    {
        time = EnbHermiteSpline3DMath.Hold(KeySpan, Keys.ActiveCount, time);
        TangentsDirty = false;
        EnbHermiteSpline3DMath.EvaluateDerivative(KeySpan, TangentSpan, time, out result);
    }
}
