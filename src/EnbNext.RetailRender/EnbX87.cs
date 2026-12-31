namespace EnbNext.RetailRender;

/// <summary>x87 steps at precision control 24 bits (round to nearest) that plain float arithmetic does not give.</summary>
public static class EnbX87
{
    /// <summary>FLD m32 then FSTP m32 on a float's int bits: the value passes the x87 stack, so a signalling NaN is
    /// stored quiet (0x400000 set, payload kept); every other value comes back unchanged (at 24-bit precision a float
    /// loads and stores exactly, denormals included).</summary>
    public static int FldFstp(int bits) => (bits & 0x7F800000) == 0x7F800000 && (bits & 0x7FFFFF) != 0 ? bits | 0x400000 : bits;

    /// <summary>FMUL of two floats with the control word at 24-bit precision and rounding toward zero (FLDCW 0xC00, as
    /// the colour packs set it before their multiplies): the exact product (exact in double) cut to a 24-bit mantissa
    /// toward zero. Products past the float range are not handled (the packs multiply by 255).</summary>
    public static float MulChop(float a, float b)
    {
        double exact = (double)a * b;
        float r = (float)exact;
        if (Math.Abs((double)r) > Math.Abs(exact)) r = r > 0f ? MathF.BitDecrement(r) : MathF.BitIncrement(r);
        return r;
    }

    /// <summary>FILD of a zero-extended 32-bit value (exact), then FMUL by a float: the exact product rounded once to a
    /// 24-bit mantissa.</summary>
    public static float MulU32(uint a, float b)
    {
        if (a < 1u << 29 || !float.IsFinite(b) || b == 0f) return (float)((double)a * b);
        uint bits = BitConverter.SingleToUInt32Bits(b);
        int exponent = (int)((bits >> 23) & 0xFF);
        ulong mantissa = bits & 0x7FFFFF;
        if (exponent == 0) exponent = -149;
        else
        {
            mantissa |= 0x800000;
            exponent -= 150;
        }
        ulong product = a * mantissa;
        int length = 64 - System.Numerics.BitOperations.LeadingZeroCount(product);
        if (length > 24)
        {
            int shift = length - 24;
            ulong kept = product >> shift;
            ulong rest = product & ((1UL << shift) - 1);
            ulong half = 1UL << (shift - 1);
            if (rest > half || (rest == half && (kept & 1) != 0)) kept++;
            product = kept;
            exponent += shift;
        }
        float magnitude = (float)Math.ScaleB(product, exponent);
        return (bits & 0x80000000) != 0 ? -magnitude : magnitude;
    }

    /// <summary>The CRT's floor at 00A26D75 (Ghidra calls it CRuntimeRoundToCurrentFpuMode): it installs the control
    /// word at 00BCF788 (0x173F: rounding down, every exception masked) through 00A31CAF, FRNDINTs (00A31AD8), then restores
    /// the caller's word; so the result is floor(x), exact on a double; infinities and NaN pass through (its 0x7FF0
    /// branch).</summary>
    public static double CrtFloor(double x) => Math.Floor(x);

    /// <summary>ceil 00A27827: as <see cref="CrtFloor"/> with the round-up control word; exact on a double.</summary>
    public static double CrtCeil(double x) => Math.Ceiling(x);

    /// <summary>FILD of an int, then FSQRT at the 24-bit precision control (006D8DC0): the exact root rounded once to
    /// the nearest float. The double root is rounded to a float and moved to its neighbour when the exact root lies
    /// past the midpoint (the midpoints squared are exact in a double).</summary>
    public static float SqrtI32(int n)
    {
        double s = Math.Sqrt(n);
        float f = (float)s;
        if (!(f > 0f)) return f;
        float hi = MathF.BitIncrement(f), lo = MathF.BitDecrement(f);
        double midHi = ((double)f + hi) * 0.5, midLo = ((double)f + lo) * 0.5;
        if (midHi * midHi < n) return hi;
        if (midLo * midLo > n) return lo;
        return f;
    }

    /// <summary>The CRT acos 00A26B20 on a float argument in ST0 (FST double, 00A30FE8's exponent test, then 00A26B3D):
    /// 00A30F75 loads (caller's word AND 0x300) OR 0x7F, so the caller's precision control (24 bits) stays and rounding
    /// is to nearest; for |x| below 1: FLD1 FADD (1 + x), FLD1 FSUB (1 - x), FMULP, FSQRT, each rounded to 24 bits, then
    /// FPATAN(sqrt, x) at full precision; the exit 00A3100B with the precision exception masked and raised goes through
    /// 00A30F17, which stores the result as a double and reloads it. |x| exactly 1 gives FLDZ (+1) or FLDPI (-1);
    /// past 1, infinities and NaN give the indefinite 00BD21D0 (NaN) through the error handler.</summary>
    public static double CrtAcos(float x)
    {
        if (!(Math.Abs(x) < 1f))
        {
            if (x == 1f) return 0.0;
            if (x == -1f) return Math.PI;
            return double.NaN;
        }
        float plus = 1f + x;
        float minus = 1f - x;
        float root = MathF.Sqrt(minus * plus);
        return Math.Atan2(root, x);
    }

    /// <summary>_CIpow 00A27C90 on float operands (FLD x, FLD y; both stored as doubles, exact) through 00A27CB2: 00A30F75
    /// loads (caller's word AND 0x300) OR 0x7F, so the 24-bit precision control stays. A NaN operand (x or y) gives x + y
    /// (FADDP, error flag 1 or 7: 00A30F00 sets errno only). Otherwise an infinite operand goes to 00A339E7: y +inf gives
    /// +inf for |x| above 1, 0 below, the indefinite NaN 00BD2368 at 1 (error flag); y -inf gives 0 above 1, +inf below,
    /// the indefinite at 1; x +inf gives +inf for y above 0, 0 below, 1 at 0; x -inf the same with -inf / -0 for an odd
    /// integer y (00A33B17). x zero (a float's double is never denormal): y zero gives 1 (FLD1); y negative gives +inf
    /// (00BD2500), negated when x is -0 and y an odd integer, through the error path 00A30F00 (errno only); y positive
    /// gives 0 (FLDZ), negated when x is -0 and y an odd integer (00A27E85: CL 1 odd, 2 even, 0 not an integer). x
    /// negative: y not an integer gives the indefinite NaN (00BD21D0) through the error path; else |x| and, for an odd y,
    /// the result negated (FCHS). Then FYL2X (z = y * log2|x|), and 00A30F60: n = FRNDINT(z) (nearest even), f = z - n
    /// (FSUBR, rounded to 24 bits), F2XM1, FLD1 FADDP (rounded to 24 bits), FSCALE by n (exact); the exit 00A31049 restores
    /// the caller's word. z is held as a double here (64 bits on the x87) and 2^f as a double before its 24-bit rounding;
    /// results past a float's exponent range (the exit's rescaling) are not reached by the gamma ramp 00926E80.</summary>
    public static float CrtPow(float x, float y) => CrtPow(x, (double)y);

    /// <summary>_CIpow 00A27C90 with y loaded exactly from an integer (FILD of a zero-extended dword, as Render
    /// 0096BFC0 loads its frame count at 0096C72C): the same steps as the float form on the exact y.</summary>
    public static float CrtPow(float x, uint y) => CrtPow(x, (double)y);

    private static float CrtPow(float x, double y)
    {
        if (float.IsNaN(x) || double.IsNaN(y)) return (float)(x + y);
        if (float.IsInfinity(x) || double.IsInfinity(y)) return (float)PowInfinite(x, y);
        if (x == 0f)
        {
            if (y == 0) return 1f;
            if (y < 0) return float.IsNegative(x) && IntegerKind(y) == 1 ? float.NegativeInfinity : float.PositiveInfinity;
            return float.IsNegative(x) && IntegerKind(y) == 1 ? -0f : 0f;
        }
        bool negate = false;
        if (x < 0f)
        {
            int kind = IntegerKind(y);
            if (kind == 0) return float.NaN;
            negate = kind == 1;
            x = -x;
        }
        double z = y * Math.Log2(x);
        double n = Math.Round(z, MidpointRounding.ToEven);
        float f = (float)(z - n);
        float m = (float)double.Exp2(f);
        float r = (float)Math.ScaleB((double)m, (int)n);
        return negate ? -r : r;
    }

    // 00A339E7(x, y, &result) for an infinite x or y (neither NaN): the result as a double.
    private static double PowInfinite(double x, double y)
    {
        double ax = x < 0.0 ? -x : x;
        double indefinite = BitConverter.Int64BitsToDouble(unchecked((long)0xFFF8000000000000UL));
        if (double.IsPositiveInfinity(y)) return ax > 1.0 ? double.PositiveInfinity : ax >= 1.0 ? indefinite : 0.0;
        if (double.IsNegativeInfinity(y)) return ax <= 1.0 ? (ax >= 1.0 ? indefinite : double.PositiveInfinity) : 0.0;
        if (x > 0.0) return y > 0.0 ? double.PositiveInfinity : y < 0.0 ? 0.0 : 1.0;
        bool odd = IntegerKind(y) == 1;
        if (y > 0.0) return odd ? double.NegativeInfinity : double.PositiveInfinity;
        if (y < 0.0) return odd ? -0.0 : 0.0;
        return 1.0;
    }

    // 00A27E85 / 00A33B17: 0 when y is not an integer, 1 for an odd integer, 2 for an even one.
    private static int IntegerKind(double y)
    {
        double d = y;
        if (Math.Round(d, MidpointRounding.ToEven) != d) return 0;
        double h = d * 0.5;
        return Math.Round(h, MidpointRounding.ToEven) == h ? 2 : 1;
    }

    /// <summary>__CIfmod 00A26E5A (__cintrindisp2 over the table 00BCF790) on ST1 = x, ST0 = y: the FPREM loop, whose
    /// remainder is exact (sign of x) at any precision control, left in ST0. Both operands here are exact doubles (a
    /// float or a double constant), so the IEEE remainder of the double operation is the register's value. An infinite
    /// x or a zero y gives NaN (the invalid FPREM; the dispatcher's error path is not reached by the mappers, whose
    /// divisors are the constants 2 pi and 1.0, or by the dazzle blink, which runs only for a period above
    /// 0).</summary>
    public static double CrtFmod(double x, double y) => x % y;

    /// <summary>FILD of a zero-extended 32-bit value (exact), then FADD of a float: the exact sum rounded once to a
    /// 24-bit mantissa.</summary>
    public static float AddU32(uint a, float b)
    {
        if (!float.IsFinite(b)) return (float)(a + (double)b);
        double s = a + (double)b, bv = s - a;
        return RoundTo24(s, (a - (s - bv)) + (b - bv));
    }

    /// <summary>FILD qword of two zero-extended 32-bit values (both exact), then FMUL: the exact product rounded once to a
    /// 24-bit mantissa.</summary>
    public static float MulU32U32(uint a, uint b)
        => MulTo24(a, b);

    /// <summary>FILD of a 32-bit integer (exact), then FMUL by a float: the exact product rounded once.</summary>
    public static float MulI32(int n, float b)
    {
        if (!float.IsFinite(b) || b == 0f || n == 0) return (float)((double)n * b);
        return MulTo24(n, b);
    }

    /// <summary>FILD of a zero-extended 32-bit value (exact), then FDIV by a float: the exact quotient rounded once.</summary>
    public static float DivU32(uint n, float d) => !float.IsFinite(d) || d == 0f || n == 0 ? (float)((double)n / d) : DivTo24(n, d);

    /// <summary>FILD of a 32-bit integer (exact), then FDIV by a float: the exact quotient rounded once.</summary>
    public static float DivI32(int n, float d)
    {
        if (!float.IsFinite(d) || d == 0f || n == 0) return (float)((double)n / d);
        return DivTo24(n, d);
    }

    /// <summary>FIDIV dword: a float divided by the exact 32-bit integer, rounded once.</summary>
    public static float DivByI32(float a, int n)
    {
        if (!float.IsFinite(a) || a == 0f || n == 0) return (float)(a / (double)n);
        return DivTo24(a, n);
    }

    /// <summary>FILD qword of a zero-extended 32-bit value (exact) under FDIVR of a float: the float divided by the exact
    /// value, rounded once.</summary>
    public static float DivByU32(float a, uint n)
    {
        if (!float.IsFinite(a) || a == 0f || n == 0) return (float)(a / (double)n);
        return DivTo24(a, n);
    }

    /// <summary>FILD qword of a zero-extended 32-bit value (exact), then FIDIV dword by a 32-bit integer: the exact quotient rounded once.</summary>
    public static float DivU32ByI32(uint n, int d) => n == 0 || d == 0 ? (float)((double)n / d) : DivTo24(n, d);

    /// <summary>FILD of a 32-bit integer (exact), then FIDIV dword by another (0066D383): the exact quotient rounded once.</summary>
    public static float DivI32ByI32(int n, int d) => n == 0 || d == 0 ? (float)((double)n / d) : DivTo24(n, d);

    /// <summary>FILD of a 32-bit integer (exact) under FADD of a float: the exact sum rounded once.</summary>
    public static float AddI32(int n, float b) => AddToFloat(b, n);

    /// <summary>FISUB dword: a float minus the exact 32-bit integer, rounded once.</summary>
    public static float SubI32(float a, int n) => AddToFloat(a, -(double)n);

    /// <summary>__ftol 00A264EC: the x87 value truncated toward zero by FISTP qword (out of range or NaN: the integer
    /// indefinite 0x8000000000000000).</summary>
    public static long Ftol(double x)
    {
        if (double.IsNaN(x) || x >= 9223372036854775808.0 || x < -9223372036854775808.0) return long.MinValue;
        return (long)Math.Truncate(x);
    }

    // The product of two values that lie exactly in a double, neither of them 0 or not finite, rounded once to 24 bits.
    private static float MulTo24(double a, double b)
    {
        double p = a * b;
        return RoundTo24(p, Math.FusedMultiplyAdd(a, b, -p));
    }

    // The same for the quotient of a 32-bit integer and a float, either way round: what is left of n - q * d is exact and has the sign
    // of the quotient's error, turned round for a negative d. A float over an integer of more than 28 bits can lie 2^-57 of itself
    // beside the middle between two 24-bit values, which its double does not show.
    private static float DivTo24(double n, double d)
    {
        double q = n / d, rest = Math.FusedMultiplyAdd(-q, d, n);
        return RoundTo24(q, d < 0 ? -rest : rest);
    }

    // hi + lo rounded once to a 24-bit mantissa, nearest, ties to even, with the exponent of a register, then stored as a float. hi
    // is the double nearest the exact value and 0 or a normal double; of lo, the rest, only the sign counts: it decides when hi lies
    // on the middle between two such values.
    private static float RoundTo24(double hi, double lo)
    {
        const long Rest = (1L << 29) - 1, Half = 1L << 28;
        long bits = BitConverter.DoubleToInt64Bits(hi), rest = bits & Rest, kept = bits - rest;
        bool up = rest > Half || (rest == Half && (lo == 0 ? (kept & (1L << 29)) != 0 : lo > 0 == hi > 0));
        return (float)BitConverter.Int64BitsToDouble(up ? kept + (1L << 29) : kept);
    }

    /// <summary>The float nearest hi + lo, where lo is the exact error of hi (|lo| at most half an ulp of hi): one
    /// rounding of the exact value, as an x87 operation under 24-bit precision control gives it.</summary>
    public static float RoundToFloat(double hi, double lo)
    {
        float f = (float)hi;
        double diff = hi - f;
        if (lo == 0 || diff == 0) return f;
        float other = diff > 0 ? MathF.BitIncrement(f) : MathF.BitDecrement(f);
        double half = Math.Abs(((double)other - f) * 0.5);
        if (Math.Abs(diff) != half) return f;
        // hi sits on the midpoint: lo decides which side the exact value is on.
        return (diff > 0) == (lo > 0) ? other : f;
    }

    /// <summary>FADD of two values held exactly as doubles, rounded once to 24 bits.</summary>
    public static float AddToFloat(double a, double b)
    {
        double s = a + b;
        double bv = s - a;
        double err = (a - (s - bv)) + (b - bv);
        return RoundToFloat(s, err);
    }

    /// <summary>FMUL of two values held exactly as doubles, rounded once to 24 bits.</summary>
    public static float MulToFloat(double a, double b)
    {
        double p = a * b;
        return RoundToFloat(p, Math.FusedMultiplyAdd(a, b, -p));
    }
}
