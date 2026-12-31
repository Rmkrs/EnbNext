using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The quaternion slerp 008D2030 and the arc-cosine table it reads (00BF82CC, 1024 floats, filled by the math
/// initializer 008C1F10).</summary>
public static class EnbQuaternionSlerp
{
    /// <summary>00BF82CC: as 008C1F19..008C1F36 builds it: FILD (i - 512), FMUL float 2^-9 (00AFE93C), FST float, the CRT
    /// acos 00A26B20 (EnbX87.CrtAcos), FSTP float.</summary>
    public static readonly float[] Acos = BuildAcos();

    private static float[] BuildAcos()
    {
        var table = new float[1024];
        for (int i = 0; i < table.Length; i++)
        {
            float argument = (i - 512) * (1f / 512f);
            table[i] = (float)EnbX87.CrtAcos(argument);
        }
        return table;
    }

    /// <summary>00B0C624: 1 - |cos| below it blends linearly.</summary>
    public static readonly float LinearEpsilon = BitConverter.UInt32BitsToSingle(0x322BCC76u);
    /// <summary>00B0C658: |cos| above it takes the CRT acos instead of the table.</summary>
    public const float TableLimit = 0.975f;
    /// <summary>00B0C654: radians to sine-table steps (1024 / 2pi).</summary>
    public const float SineScale = 162.97466f;

    /// <summary>008D2030(out, a, b, t) in the asm's order, each step a float (x87 at 24-bit precision): c = ((a.x*b.x +
    /// a.z*b.z) + a.y*b.y) + b.w*a.w; a negative c is negated and remembered. 1 - c below 00B0C624: s0 = 1 - t, s1 = t.
    /// Else the angle: c at most 0.975 (00B0C658) from the table (x = c * 512 (00AFE938), n = floor(x) by the bit trick,
    /// f = x - n, (1 - f) * 00BF8ACC[n] + f * 00BF8AD0[n]), otherwise the CRT acos 00A26B20 (EnbX87.CrtAcos);
    /// inv = 1 / sine(angle * 00B0C654); at = angle * t; s0 = sine((angle - at) * 00B0C654) * inv; s1 = sine(at *
    /// 00B0C654) * inv, each sine the table lookup of 00BF52CC. s1 negated when c was. out = s0 * a + s1 * b, w as
    /// s0 * a.w + s1 * b.w.</summary>
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
    {
        float c = a.X * b.X;
        c += a.Z * b.Z;
        c += a.Y * b.Y;
        c += b.W * a.W;
        bool flip = c < 0f;
        if (flip) c = -c;
        float s0, s1;
        if (1f - c < LinearEpsilon)
        {
            s0 = 1f - t;
            s1 = t;
        }
        else
        {
            // The angle stays in ST0: from the table it is a float sum; from the CRT acos it keeps the extended result
            // (precision control does not round FPATAN), so it is held as a double and each step below rounds once.
            double angle;
            if (c <= TableLimit)
            {
                float x = c * 512f;
                int n = EnbFastSineTable.FloatToIntFloor(x);
                float f = x - n;
                float low = (1f - f) * Acos[512 + n];
                float high = f * Acos[513 + n];
                angle = low + high;
            }
            else angle = EnbX87.CrtAcos(c);
            float inverse = 1f / EnbFastSineTable.Lookup(EnbX87.MulToFloat(angle, SineScale));
            float at = EnbX87.MulToFloat(angle, t);
            float rest = EnbX87.AddToFloat(angle, -(double)at);
            s0 = EnbFastSineTable.Lookup(rest * SineScale) * inverse;
            s1 = EnbFastSineTable.Lookup(at * SineScale) * inverse;
        }
        if (flip) s1 = -s1;
        return new Quaternion(s0 * a.X + s1 * b.X, s0 * a.Y + s1 * b.Y, s0 * a.Z + s1 * b.Z, s0 * a.W + s1 * b.W);
    }
}
