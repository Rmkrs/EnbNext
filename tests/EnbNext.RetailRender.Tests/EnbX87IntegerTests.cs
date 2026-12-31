using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The operations of a float with an exact integer, rounded once: against a calculation without any rounding before the
/// last, and without an allocation, since the emitters and the lines draw their random numbers through them.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbX87IntegerTests
{
    [Fact]
    public void They_round_the_exact_result_once()
    {
        var random = new Random(4);
        int[] ints = [0, 1, -1, 2, 3, 7, -10, 0x1000001, 0x1000003, -0x1000001, 0x3FFFFFFF, 0x40000001, int.MaxValue, int.MinValue, int.MinValue + 1];
        uint[] floats = [0x00000000, 0x80000000, 0x00000001, 0x80000001, 0x007FFFFF, 0x00800000, 0x00800001, 0x30000000, 0x30C90FDB, 0x3F800000, 0xBF800000,
            0x3F800001, 0x3F7FFFFF, 0x3A83126F, 0x4B800001, 0x4B800003, 0x4F000000, 0x4F800000, 0xCF800001, 0x7F7FFFFF, 0xFF7FFFFF, 0x70FFFFFF,
            0x7F800000, 0xFF800000, 0x7FC00000, 0xFFC00001, 0x7FA00000]; // infinities and NaNs
        foreach (int n in ints)
            foreach (uint f in floats) Check(n, BitConverter.UInt32BitsToSingle(f));
        for (int i = 0; i < 200_000; i++)
        {
            int n = random.Next(int.MinValue, int.MaxValue) >> random.Next(0, 32);
            uint f = (uint)random.NextInt64(0, 1L << 32);
            if (i % 2 == 0) f = f & 0x807FFFFF | (uint)random.Next(127 - 40, 127 + 40) << 23; // near 1, where a sum has something to round
            if (i % 8 == 0) f &= 0xFFFFF000; // short mantissas, whose products end on the middle
            Check(n, BitConverter.UInt32BitsToSingle(f));
        }
    }

    private static void Check(int n, float b)
    {
        uint u = (uint)n;
        if (!float.IsFinite(b) || b == 0 || n == 0)
        {
            // Nothing to round: what the operation gives in doubles.
            Same((float)((double)n * b), EnbX87.MulI32(n, b), "mul", n, b);
            Same((float)((double)n / b), EnbX87.DivI32(n, b), "div", n, b);
            Same((float)(b / (double)n), EnbX87.DivByI32(b, n), "div by", n, b);
            Same((float)(b / (double)u), EnbX87.DivByU32(b, u), "div by unsigned", n, b);
            Same((float)(u + (double)b), EnbX87.AddU32(u, b), "add", n, b);
            if (!float.IsFinite(b)) return;
        }
        var (m, e) = Parts(b);
        if (n != 0 && b != 0)
        {
            Same(Round((BigInteger)n * m, 1, e), EnbX87.MulI32(n, b), "mul", n, b);
            Same(m.Sign < 0 ? Round(-(BigInteger)n, -m, -e) : Round(n, m, -e), EnbX87.DivI32(n, b), "div", n, b);
            Same(n < 0 ? Round(-m, -(BigInteger)n, e) : Round(m, n, e), EnbX87.DivByI32(b, n), "div by", n, b);
            Same(Round(m, u, e), EnbX87.DivByU32(b, u), "div by unsigned", n, b);
        }
        Same(e >= 0 ? Round((BigInteger)u + (m << e), 1, 0) : Round(((BigInteger)u << -e) + m, 1, e), EnbX87.AddU32(u, b), "add", n, b);
        uint v = BitConverter.SingleToUInt32Bits(b);
        Same(Round((BigInteger)u * v, 1, 0), EnbX87.MulU32U32(u, v), "mul unsigned", n, b);
    }

    /// <summary>Quotients built to lie next to the middle between two floats, which random values never hit: m odd with 25 bits and m * n
    /// = a * 2^s +- 1, so a * 2^s / n is m -+ 1 / n.</summary>
    [Fact]
    public void A_quotient_beside_the_middle_goes_to_its_side()
    {
        Assert.Equal(0x3C3A7B65u, BitConverter.SingleToUInt32Bits(EnbX87.DivByI32(9790295f, 860159111)));
        var random = new Random(11);
        int cases = 0;
        for (int i = 0; i < 20_000; i++)
        {
            ulong m = 1ul << 24 | (uint)random.Next(1 << 24) | 1, inverse = m;
            for (int k = 0; k < 6; k++) inverse *= 2 - m * inverse;
            for (int s = 28; s <= 32; s++)
                foreach (ulong n in new[] { inverse & (1ul << s) - 1, (0 - inverse) & (1ul << s) - 1 })
                {
                    ulong a = (m * n + (1ul << (s - 1))) >> s;
                    if (a == 0 || a >= 1 << 24) continue;
                    cases++;
                    Check(unchecked((int)(uint)n), a);
                    Check(unchecked(-(int)(uint)n), a);
                    Check(unchecked((int)(uint)n), -(float)a);
                }
        }
        Assert.True(cases > 100_000, cases.ToString());
    }

    /// <summary>An unsigned number over a signed one, at random and beside the middle (as above, with a up to 25 bits).</summary>
    [Fact]
    public void An_unsigned_number_over_a_signed_one_is_rounded_once()
    {
        static void Quotient(uint a, int n)
        {
            float expected = a == 0 || n == 0 ? (float)((double)a / n) : n < 0 ? Round(-(BigInteger)a, -(BigInteger)n, 0) : Round(a, n, 0);
            float actual = EnbX87.DivU32ByI32(a, n);
            if (BitConverter.SingleToInt32Bits(expected) != BitConverter.SingleToInt32Bits(actual)) Assert.Fail($"{a} / {n}: {expected:R}, not {actual:R}");
            if (a > int.MaxValue) return;
            Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(EnbX87.DivI32ByI32((int)a, n)));
            if (a != 0 && n != 0) Assert.Equal(-expected, EnbX87.DivI32ByI32(-(int)a, n));
        }
        foreach (uint a in (uint[])[0, 1, 3, 0x1000001, int.MaxValue, 0x80000000, uint.MaxValue])
            foreach (int n in (int[])[0, 1, -1, 7, 0x1000003, int.MaxValue, int.MinValue]) Quotient(a, n);
        var random = new Random(12);
        for (int i = 0; i < 100_000; i++) Quotient((uint)random.NextInt64(0, 1L << 32) >> random.Next(0, 32), random.Next(int.MinValue, int.MaxValue) >> random.Next(0, 31));
        int differ = 0;
        for (int i = 0; i < 20_000; i++)
        {
            ulong m = 1ul << 24 | (uint)random.Next(1 << 24) | 1, inverse = m;
            for (int k = 0; k < 6; k++) inverse *= 2 - m * inverse;
            for (int s = 29; s <= 31; s++)
                foreach (ulong n in new[] { inverse & (1ul << s) - 1, (0 - inverse) & (1ul << s) - 1 })
                {
                    uint a = (uint)((m * n + (1ul << (s - 1))) >> s);
                    if (a == 0) continue;
                    if ((float)((double)a / n) != EnbX87.DivU32ByI32(a, (int)n)) differ++;
                    Quotient(a, (int)n);
                    Quotient(a, -(int)n);
                }
        }
        // The way over a double would be wrong here.
        Assert.True(differ > 0);
    }

    private static void Same(float expected, float actual, string what, int n, float b)
    {
        if (BitConverter.SingleToInt32Bits(expected) != BitConverter.SingleToInt32Bits(actual))
            Assert.Fail($"{what} {n} {b:R}: {expected:R}, not {actual:R}");
    }

    private static (BigInteger, int) Parts(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        int exponent = (int)((bits >> 23) & 0xFF);
        long mantissa = bits & 0x7FFFFF | (exponent == 0 ? 0u : 0x800000u);
        return ((bits & 0x80000000) != 0 ? -mantissa : mantissa, exponent == 0 ? -149 : exponent - 150);
    }

    // num / den * 2^exp (den > 0) rounded once to a 24-bit mantissa, nearest, ties to even.
    private static float Round(BigInteger num, BigInteger den, int exp)
    {
        if (num.IsZero) return 0f;
        var magnitude = BigInteger.Abs(num);
        int k = Math.Max(0, 27 - (int)(magnitude.GetBitLength() - den.GetBitLength())) + 1;
        var quotient = BigInteger.DivRem(magnitude << k, den, out var remainder);
        int shift = (int)quotient.GetBitLength() - 24;
        var kept = quotient >> shift;
        var rest = quotient - (kept << shift);
        var half = BigInteger.One << (shift - 1);
        if (rest > half || rest == half && (!remainder.IsZero || !kept.IsEven)) kept += 1;
        float value = (float)Math.ScaleB((double)kept, exp - k + shift);
        return num.Sign < 0 ? -value : value;
    }

    [Fact]
    public void They_allocate_nothing()
    {
        float sum = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i < 1000; i++)
                sum += EnbX87.MulI32(i, 0.3f) + EnbX87.DivI32(i, 0.3f) + EnbX87.DivByI32(0.3f, i) + EnbX87.DivByU32(0.3f, (uint)i)
                    + EnbX87.AddU32((uint)i, 0.3f) + EnbX87.MulU32U32((uint)i, 3) + EnbX87.MulU32((uint)i, 0.3f) + EnbX87.SubI32(0.3f, i);
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.True(float.IsFinite(sum));
    }
}
