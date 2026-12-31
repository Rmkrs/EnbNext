namespace EnbNext.RetailRender;

/// <summary>ApplyHslColorAdjustment 004904B0 (thunk 00402707) and the per-pixel steps its texture callers wrap around it.
/// The x87 runs at 24-bit precision there, so every step is float arithmetic.</summary>
public static class EnbHslAdjust
{
    /// <summary>00AE8BB4: 1/255 (0x3B808081), the scale the callers unpack channel bytes with.</summary>
    public const float ByteScale = 1f / 255f;
    private const float Sixtieth = 0.016666668f; // 00AEA674 (0x3C888889)

    /// <summary>004904B0(rgb, adj): max / min of the three (g against r, then b; an unordered compare takes the second
    /// operand for the max and the first for the min); max 0: h = -1.0 (00AE784C), s = 0; else s = (max - min) / max, and
    /// s 0 gives h = -1.0; else h from the channel equal to the max ((g - b) / delta, (b - r) / delta + 2.0, (r - g) /
    /// delta + 4.0) times 60.0, plus 360.0 when negative; a non-negative h takes h += adj[0], s += adj[1]; v = adj[2] +
    /// max either way. Then h below 0 gets + 360, above 360 gets - 360 (once each); s and v clamped to [0, 1]. s 0: r = g
    /// = b = v. Else h (360 counts as 0) times 0.016666668, i = floor of that (00A26D75, the CRT floor),
    /// then __ftol 00A264EC, f = h - i, p = (1 - s)v, q = (1 - fs)v, t = (1 - (1 - f)s)v and by i (jump
    /// table 004907FC): 0 (v, t, p), 1 (q, v, p), 2 (p, v, t), 3 (p, q, v), 4 (t, p, v), 5 (v, p, q); any other i leaves
    /// rgb as it was.</summary>
    public static void ApplyHslColorAdjustment(Span<float> rgb, ReadOnlySpan<float> adj)
    {
        float r = rgb[0], g = rgb[1], b = rgb[2];
        float max = r > g ? r : g;
        if (!(max > b)) max = b;
        float min = r >= g ? g : r;
        if (min >= b) min = b;
        float h, s;
        bool adjust = false;
        if (EqualOrUnordered(max, 0f))
        {
            h = -1f;
            s = 0f;
        }
        else
        {
            float delta = max - min;
            s = delta / max;
            if (EqualOrUnordered(s, 0f)) h = -1f;
            else
            {
                if (EqualOrUnordered(r, max)) h = (g - b) / delta;
                else if (EqualOrUnordered(g, max)) h = (b - r) / delta + 2f;
                else if (EqualOrUnordered(b, max)) h = (r - g) / delta + 4f;
                // local_18 when no channel equals the maximum (only with a NaN): nothing in the call wrote it, so 0.
                else h = 0f;
                h *= 60f;
                adjust = true;
                if (BelowOrUnordered(h, 0f))
                {
                    h += 360f;
                    if (BelowOrUnordered(h, 0f)) adjust = false;
                }
            }
        }
        float v;
        if (adjust)
        {
            h += adj[0];
            s += adj[1];
            v = max + adj[2];
        }
        else v = adj[2] + max;
        if (BelowOrUnordered(h, 0f)) h += 360f;
        if (h > 360f) h -= 360f;
        if (BelowOrUnordered(s, 0f)) s = 0f;
        else if (s > 1f) s = 1f;
        if (BelowOrUnordered(v, 0f)) v = 0f;
        else if (v > 1f) v = 1f;
        if (EqualOrUnordered(s, 0f))
        {
            rgb[0] = v; rgb[1] = v; rgb[2] = v;
            return;
        }
        float sector = (EqualOrUnordered(h, 360f) ? 0f : h) * Sixtieth;
        int i = (int)EnbX87.Ftol(EnbX87.CrtFloor(sector));
        if ((uint)i > 5) return;
        float f = sector - i;
        float p = (1f - s) * v;
        float q = (1f - f * s) * v;
        float t = (1f - (1f - f) * s) * v;
        (rgb[0], rgb[1], rgb[2]) = i switch
        {
            0 => (v, t, p),
            1 => (q, v, p),
            2 => (p, v, t),
            3 => (p, q, v),
            4 => (t, p, v),
            _ => (v, p, q),
        };
    }

    /// <summary>The texture callers' per-pixel wrap (0099C510's sites; 009A0D30's endpoints with alpha 0): r, g, b and a
    /// of an A8R8G8B8 dword times 1/255 (00AE8BB4), 004904B0 on (r, g, b), then each channel x 255.0 converted with the
    /// FPU rounding at chop (RC 0xC00) and packed as chop(b) | chop(a) &lt;&lt; 24 | chop(r) &lt;&lt; 16 | chop(g) &lt;&lt; 8
    /// as integers, so a channel outside [0, 255] spills into its neighbours as it does in retail.</summary>
    public static uint AdjustArgb(uint argb, ReadOnlySpan<float> adj)
    {
        Span<float> rgb = [(argb >> 16 & 0xFF) * ByteScale, (argb >> 8 & 0xFF) * ByteScale, (argb & 0xFF) * ByteScale];
        float a = (argb >> 24) * ByteScale;
        ApplyHslColorAdjustment(rgb, adj);
        return (uint)(Chop255(rgb[2]) | Chop255(a) << 24 | Chop255(rgb[0]) << 16 | Chop255(rgb[1]) << 8);
    }

    /// <summary>ConvertRgbToHsl 00490150 (thunk 0040D4B3)(hsl, rgb) (from its asm): max = r &gt; g ? r : g, then b when
    /// not below it; min = r &gt;= g ? g : r, then b when min &gt;= b (the unordered compares as 004904B0's); hsl[2] = max;
    /// hsl[1] = max 0 (or unordered) ? 0 : (max - min) / max; s 0 (or unordered): hsl[0] = -1.0 and return; else h from
    /// the channel equal to the max (r: (g - b) / delta, g: (b - r) / delta + 2.0 (00AE7964), b: (r - g) / delta + 4.0
    /// (00AEA664); none (only with a NaN): hsl[0] is kept as the caller left it), then hsl[0] = h * 60.0 (00AEA660),
    /// plus 360.0 (00AEA65C) when below 0 or unordered.</summary>
    public static void ConvertRgbToHsl(Span<float> hsl, ReadOnlySpan<float> rgb)
    {
        float r = rgb[0], g = rgb[1], b = rgb[2];
        float max = r > g ? r : g;
        if (!(max > b)) max = b;
        float min = r >= g ? g : r;
        if (min >= b) min = b;
        hsl[2] = max;
        float s = EqualOrUnordered(max, 0f) ? 0f : (max - min) / max;
        hsl[1] = s;
        if (EqualOrUnordered(s, 0f))
        {
            hsl[0] = -1f;
            return;
        }
        float delta = max - min;
        if (EqualOrUnordered(max, r)) hsl[0] = (g - b) / delta;
        else if (EqualOrUnordered(max, g)) hsl[0] = (b - r) / delta + 2f;
        else if (EqualOrUnordered(max, b)) hsl[0] = (r - g) / delta + 4f;
        float h = hsl[0] * 60f;
        hsl[0] = h;
        if (BelowOrUnordered(h, 0f)) hsl[0] = h + 360f;
    }

    /// <summary>ConvertHslToRgb 004902D0 (thunk 00406721)(rgb, hsl) (from its asm): s 0 (or unordered): r = g = b = l.
    /// Else h (360.0 counts as 0) times 0.016666668 (00AEA674), i = __ftol 00A264EC of the CRT floor 00A26D75 of it,
    /// f = sector - i, p = (1 - s)l, q = (1 - fs)l, t = (1 - (1 - f)s)l, and by i (jump table 00490438): 0 (l, t, p),
    /// 1 (q, l, p), 2 (p, l, t), 3 (p, q, l), 4 (t, p, l), 5 (l, p, q); any other i leaves rgb as it was.</summary>
    public static void ConvertHslToRgb(Span<float> rgb, ReadOnlySpan<float> hsl)
    {
        float s = hsl[1], l = hsl[2];
        if (EqualOrUnordered(s, 0f))
        {
            rgb[1] = l; rgb[2] = l; rgb[0] = l;
            return;
        }
        float sector = (EqualOrUnordered(hsl[0], 360f) ? 0f : hsl[0]) * Sixtieth;
        int i = (int)EnbX87.Ftol(EnbX87.CrtFloor(sector));
        float f = sector - i;
        float p = (1f - s) * l;
        float q = (1f - f * s) * l;
        float t = (1f - (1f - f) * s) * l;
        if ((uint)i > 5) return;
        (rgb[0], rgb[1], rgb[2]) = i switch
        {
            0 => (l, t, p),
            1 => (q, l, p),
            2 => (p, l, t),
            3 => (p, q, l),
            4 => (t, p, l),
            _ => (l, p, q),
        };
    }

    /// <summary>0048FFB0 (thunk)(rgba, argb) (cdecl): each channel byte FILD (exact) times 1/255 (00AE8BB4), one rounding
    /// each, stored as r = byte 2, g = byte 1, b = byte 0, a = byte 3.</summary>
    public static void Unpack(Span<float> rgba, uint argb)
    {
        float a = (argb >> 24) * ByteScale;
        float g = (argb >> 8 & 0xFF) * ByteScale;
        float b = (argb & 0xFF) * ByteScale;
        rgba[0] = (argb >> 16 & 0xFF) * ByteScale;
        rgba[2] = b;
        rgba[1] = g;
        rgba[3] = a;
    }

    /// <summary>The shift step 0048D850 and the key loops of 0048DD00 / 0048E0F0 repeat on an (h, s, v) from
    /// ConvertRgbToHsl: h not below 0 (FCOMP 0.0, TEST AH,1: below or unordered skips) takes h += hsv[0], s += hsv[1]; v
    /// = v + hsv[2] either way (stored as a float); h below 0 or unordered gets + 360.0 (00AEA65C), then h above 360.0
    /// gets - 360.0; s below 0 or unordered -&gt; 0, above 1.0 (00AE7240) -&gt; 1.0 (inline FCOMs); v through 0048F3A0(v,
    /// 0, 1) (<see cref="Clamp"/>).</summary>
    public static void ShiftHsv(Span<float> hsv, ReadOnlySpan<float> shift)
    {
        ShiftHue(hsv, shift);
        hsv[2] = Clamp(hsv[2], 0f, 1f);
    }

    /// <summary>The same step in the single-colour branches of 0048DD00 / 0048E0F0 (asm 0048DEA5..0048DF9x): v clamped
    /// inline like s (below 0 or unordered -&gt; 0, above 1.0 -&gt; 1.0) instead of through 0048F3A0.</summary>
    public static void ShiftHsvInline(Span<float> hsv, ReadOnlySpan<float> shift)
    {
        ShiftHue(hsv, shift);
        float v = hsv[2];
        hsv[2] = BelowOrUnordered(v, 0f) ? 0f : v > 1f ? 1f : v;
    }

    private static void ShiftHue(Span<float> hsv, ReadOnlySpan<float> shift)
    {
        float h = hsv[0], s = hsv[1], v = hsv[2];
        if (!BelowOrUnordered(h, 0f))
        {
            h = h + shift[0];
            s = s + shift[1];
        }
        v = v + shift[2];
        if (BelowOrUnordered(h, 0f)) h = h + 360f;
        if (h > 360f) h = h - 360f;
        s = BelowOrUnordered(s, 0f) ? 0f : s > 1f ? 1f : s;
        hsv[0] = h;
        hsv[1] = s;
        hsv[2] = v;
    }

    /// <summary>0048F3A0 (thunk 0040F7A4)(x, lo, hi): lo when x is below lo or unordered, hi when x is above hi, else
    /// x.</summary>
    public static float Clamp(float x, float lo, float hi) => BelowOrUnordered(x, lo) ? lo : x > hi ? hi : x;

    /// <summary>x * 255.0 as an FMUL at 24-bit precision under the chop control word the packs load before it (FLDCW
    /// 0xC00 precedes the FLD 255.0 / FMUL in 00954960, asm 00955AC5..00955B0A): the product cut toward zero
    /// (EnbX87.MulChop), then FISTP at chop. 0x3F810101 gives 256 (256.99999988 cut to 256.99998), where a product
    /// rounded to nearest would give 257.</summary>
    public static int Chop255(float x) => (int)EnbX87.MulChop(x, 255f);

    // FCOM's C3 is set for equal and for unordered operands.
    private static bool EqualOrUnordered(float a, float b) => a == b || float.IsNaN(a) || float.IsNaN(b);
    // FCOM's C0 is set for below and for unordered operands.
    private static bool BelowOrUnordered(float a, float b) => !(a >= b);
}
