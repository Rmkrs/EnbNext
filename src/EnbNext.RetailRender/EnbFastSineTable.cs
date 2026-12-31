namespace EnbNext.RetailRender;

/// <summary>The client's 1024-entry sine table at 00BF52CC, filled once by the math initializer 008C1F10 (its tail
/// 008C1F56..008C1FA2: FILD index, FMUL float 0x3BC90FDB (2pi / 1024), FSIN, FST float), and the table lookup the
/// client inlines where it wants a fast sine (as in 00939300).</summary>
public static class EnbFastSineTable
{
    /// <summary>00BF52CC: as 008C1F62..008C1F70 builds it: FILD i, FMUL float 0x3BC90FDB (00B0C61C) rounded to 24 bits,
    /// FSIN, FST float. FSIN is not affected by precision control: Math.Sin of the float argument stands for it.</summary>
    public static readonly float[] Sines = Build();

    private static float[] Build()
    {
        float step = BitConverter.UInt32BitsToSingle(0x3BC90FDBu);
        var sines = new float[1024];
        for (int i = 0; i < sines.Length; i++)
        {
            float argument = i * step;
            sines[i] = (float)Math.Sin(argument);
        }
        return sines;
    }

    /// <summary>The inlined float-to-int floor of 00939300 (asm 009393AA..0093940B, the same at 00939452..009394AE): from
    /// the float's bits, the integer part shifted out of the mantissa, one's-complemented for a negative value, plus 1
    /// when a negative value has no fraction bits (0 for -0).</summary>
    public static int FloatToIntFloor(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        int sign = (int)bits >> 31;
        uint magnitude = bits & 0x7FFFFFFFu;
        int exponent = (int)(magnitude >> 23) - 0x7F;
        int shift = (0x1F - exponent) & 31;
        uint mantissa = magnitude & 0x7FFFFFu;
        int noFraction = (((1u << shift) - 1u) & (mantissa << 8)) == 0 ? 1 : 0;
        int wholeMask = ~(exponent >> 31);
        int zeroOrWhole = ((int)(magnitude - 1u) >> 31) ^ wholeMask;
        uint whole = (((mantissa | 0xFF800000u) << 8) >> shift) & (uint)wholeMask;
        int adjust = noFraction & zeroOrWhole & sign;
        return adjust + (int)(whole ^ (uint)sign);
    }

    /// <summary>The lookup of 00939300 (asm 00939413..00939441): n = floor(t); f = t - n; (1 - f) * table[n &amp; 0x3FF] + f
    /// * table[(n + 1) &amp; 0x3FF], each step rounded to float. t is the angle times 1024 / 2pi (162.97466f, 00B0C654).</summary>
    public static float Lookup(float t)
    {
        int n = FloatToIntFloor(t);
        float fraction = t - n;
        float low = (1f - fraction) * Sines[n & 0x3FF];
        float high = fraction * Sines[(n + 1) & 0x3FF];
        return low + high;
    }
}
