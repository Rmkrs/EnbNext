using System.Buffers.Binary;

namespace EnbNext.RetailRender;

/// <summary>The statically linked VS2003 C runtime's "%g" of a double, as sprintf 00A266DA reaches it: _output 00A2EA38
/// (precision 6 when none is given, 1 for an explicit 0), _cfltcvt 00A2E7BC (installed by 00A25E3A into 00BD0178) to
/// _cftog 00A2E729, then _cropzeros 00A2E466 (00BD017C). _cftog: _fltout2 00A3D71B (__dtold 00A3D777, $I10_OUTPUT
/// 00A3F4C7 with 17 digits), _fptostr 00A3D6A4, then _cftoe2 00A2E56B or _cftof2 00A2E682 in their g forms. The power
/// tables and the decimal point come from the installed client.exe through EnbCrtFloatScan.</summary>
public static class EnbCrtFloatFormat
{
    /// <summary>The FOS that $I10_OUTPUT fills: the decimal exponent (+0), the sign character (+2, '-' or ' '), the
    /// digits (+4, ManLen at +3).</summary>
    public ref struct Fos
    {
        public short Exp;
        public char Sign;
        public ReadOnlySpan<char> Man;
    }

    /// <summary>The STRFLT of _fltout2: sign (+0), decpt (+4), flag (+8), mantissa (+0xC).</summary>
    public ref struct StrFlt
    {
        public char Sign;
        public int Decpt;
        public int Flag;
        public ReadOnlySpan<char> Mantissa;
    }

    // $I10_OUTPUT's local 12-byte constant: ten bytes 0xCC, then the exponent word 0x3FFB (0.1).
    private static readonly byte[] OneTenth = [0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xFB, 0x3F];

    /// <summary>The digits I10Output writes at most.</summary>
    private const int MaxDigits = 0x17;

    /// <summary>sprintf(text, "%g", value) with the given precision (-1 when the format gives none): the length, no closing 0.</summary>
    public static int FormatG(double value, Span<char> text, int precision = -1, EnbCrtFloatScan? crt = null)
    {
        crt ??= EnbCrtFloatScan.Installed;
        if (precision < 0) precision = 6;
        else if (precision == 0) precision = 1;
        Span<char> buf = stackalloc char[0x200];
        buf.Clear();
        CfToG(value, buf, precision, false, crt);
        CropZeros(buf, (char)crt.DecimalPoint);
        int n = Strlen(buf, 0);
        buf[..n].CopyTo(text);
        return n;
    }

    /// <summary>__dtold 00A3D777: the double into the 10-byte long double (mantissa low, high, exponent word). Zero
    /// (either sign) gives all zero; a zero exponent field takes 0x3C01 without the integer bit, 0x7FF takes 0x7FFF,
    /// else the field + 0x3C00; the mantissa shifted left until its top bit is set, the exponent one less per step.</summary>
    public static void DoubleToLd(double value, out uint manlo, out uint manhi, out ushort exp)
    {
        ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
        uint lo = unchecked((uint)bits);
        uint hi = (uint)(bits >> 32);
        ushort top = (ushort)(hi >> 16);
        int field = (top & 0x7FF0) >> 4;
        uint integerBit = 0x80000000;
        int e;
        if (field == 0)
        {
            if ((hi & 0xFFFFF) == 0 && lo == 0)
            {
                manlo = 0; manhi = 0; exp = 0;
                return;
            }
            e = 0x3C01;
            integerBit = 0;
        }
        else if (field == 0x7FF) e = 0x7FFF;
        else e = field + 0x3C00;
        uint mh = lo >> 21 | (hi & 0xFFFFF) << 11 | integerBit;
        uint ml = lo << 11;
        while ((mh & 0x80000000) == 0)
        {
            mh = ml >> 31 | mh << 1;
            ml <<= 1;
            e += 0xFFFF;
        }
        manlo = ml;
        manhi = mh;
        exp = (ushort)(top & 0x8000 | unchecked((ushort)e));
    }

    /// <summary>$I10_OUTPUT 00A3F4C7(ld, ndigits, flags, fos). Sign from the exponent word's bit 15. Zero: exp 0, sign
    /// ' ', "0", 1. Exponent 0x7FFF: "1#INF" / "1#IND" / "1#QNAN" / "1#SNAN" (exp 1), 0. Else the estimate r10 =
    /// (short)((((e &gt;&gt; 8) + (manhi &gt;&gt; 24) * 2) * 0x4D + e * 0x4D10 - 0x134312F4) &gt;&gt; 16) (arithmetic); the 12-byte
    /// value {0, manlo, manhi, e} times 10^-r10 (00A3F97A, mult12 1); an exponent of 0x3FFF or more takes r10 + 1 and
    /// times 0.1 (00A3F75A). With flag 1 the digit count is ndigits + r10 (0 or less gives the zero form); at most 21.
    /// The exponent word cleared, 8 left shifts, then (0x3FFE - e) &amp; 0xFF right shifts when e is below 0x3FFE; count + 1
    /// digits, each x * 10 (two shifts, the copy added, a shift) and the top byte taken. The last digit rounds: 5 or more
    /// carries into the one before it (nines to zeros; past the first, exp + 1 and the first digit is 1); otherwise
    /// trailing zeros are dropped, all zero giving the zero form. Returns 1.</summary>
    public static int I10Output(uint manlo, uint manhi, ushort expWord, int ndigits, int flags, EnbCrtFloatScan crt, Span<char> man, out Fos fos)
    {
        ushort e = (ushort)(expWord & 0x7FFF);
        fos.Sign = (expWord & 0x8000) == 0 ? ' ' : '-';
        fos.Exp = 0;
        fos.Man = "";
        if (e == 0 && manhi == 0 && manlo == 0) return Zero(ref fos);
        if (e == 0x7FFF)
        {
            fos.Exp = 1;
            bool sign = (expWord & 0x8000) != 0;
            if ((manhi == 0x80000000 && manlo == 0) || (manhi & 0x40000000) != 0)
            {
                if (!sign || manhi != 0xC0000000) fos.Man = manhi != 0x80000000 || manlo != 0 ? "1#QNAN" : "1#INF";
                else fos.Man = manlo != 0 ? "1#QNAN" : "1#IND";
            }
            else fos.Man = "1#SNAN";
            return 0;
        }
        int estimate = unchecked((int)((uint)((e >> 8) + (int)(manhi >> 24) * 2) * 0x4D + (uint)e * 0x4D10 + 0xECBCED0C));
        short r10 = unchecked((short)(estimate >> 16));
        Span<byte> ld = stackalloc byte[12];
        ld.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(ld[2..], manlo);
        BinaryPrimitives.WriteUInt32LittleEndian(ld[6..], manhi);
        BinaryPrimitives.WriteUInt16LittleEndian(ld[10..], e);
        crt.MultTenPow12(ld, -r10, 1);
        if (BinaryPrimitives.ReadUInt16LittleEndian(ld[10..]) >= 0x3FFF)
        {
            r10++;
            EnbCrtFloatScan.Ld12Mul(ld, OneTenth);
        }
        fos.Exp = r10;
        int nd = ndigits;
        if ((flags & 1) != 0)
        {
            nd = ndigits + r10;
            if (nd <= 0) return Zero(ref fos);
        }
        if (nd > 0x15) nd = 0x15;
        int shift = BinaryPrimitives.ReadUInt16LittleEndian(ld[10..]) - 0x3FFE;
        BinaryPrimitives.WriteUInt16LittleEndian(ld[10..], 0);
        Span<uint> x = [BinaryPrimitives.ReadUInt32LittleEndian(ld), BinaryPrimitives.ReadUInt32LittleEndian(ld[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(ld[8..])];
        for (int i = 0; i < 8; i++) EnbCrtFloatScan.Shl12(x);
        if (shift < 0)
            for (int n = -shift & 0xFF; n > 0; n--) EnbCrtFloatScan.Shr12(x);
        int p = 0;
        Span<uint> tmp = stackalloc uint[3];
        for (int count = nd + 1; count > 0; count--)
        {
            tmp[0] = x[0]; tmp[1] = x[1]; tmp[2] = x[2];
            EnbCrtFloatScan.Shl12(x);
            EnbCrtFloatScan.Shl12(x);
            EnbCrtFloatScan.Add12(x, tmp);
            EnbCrtFloatScan.Shl12(x);
            man[p++] = (char)((x[2] >> 24) + '0');
            x[2] &= 0x00FFFFFF;
        }
        char last = man[p - 1];
        int q = p - 2;
        if (last >= '5')
        {
            while (q >= 0 && man[q] == '9')
            {
                man[q] = '0';
                q--;
            }
            if (q < 0)
            {
                q++;
                fos.Exp++;
            }
            man[q]++;
        }
        else
        {
            while (q >= 0 && man[q] == '0') q--;
            if (q < 0) return Zero(ref fos);
        }
        fos.Man = man[..(q + 1)];
        return 1;
    }

    private static int Zero(ref Fos fos)
    {
        fos.Exp = 0;
        fos.Sign = ' ';
        fos.Man = "0";
        return 1;
    }

    /// <summary>_fltout2 00A3D71B: __dtold, then $I10_OUTPUT(ld, 17, 0); sign, decpt (the exponent), the flag and the
    /// digits.</summary>
    public static StrFlt FltOut2(double value, EnbCrtFloatScan crt, Span<char> digits)
    {
        DoubleToLd(value, out uint manlo, out uint manhi, out ushort exp);
        int flag = I10Output(manlo, manhi, exp, 0x11, 0, crt, digits, out var fos);
        return new StrFlt { Sign = fos.Sign, Decpt = fos.Exp, Flag = flag, Mantissa = fos.Man };
    }

    /// <summary>_fptostr 00A3D6A4(buf, digits, pflt): buf[0] = '0', then the digits copied (zeros past the mantissa's
    /// end); with digits 0 or more and the next mantissa digit above '4', a carry back through nines; a leading '1'
    /// raises decpt and stays, else the string moves down one.</summary>
    public static void FpToStr(Span<char> buf, int at, int digits, ref StrFlt flt)
    {
        var mantissa = flt.Mantissa;
        int m = 0;
        buf[at] = '0';
        int p = at + 1;
        for (int k = 0; k < digits; k++)
        {
            char c = m < mantissa.Length ? mantissa[m] : '\0';
            if (c == '\0') c = '0';
            else m++;
            buf[p++] = c;
        }
        buf[p] = '\0';
        char next = m < mantissa.Length ? mantissa[m] : '\0';
        if (digits >= 0 && next > '4')
        {
            while (buf[--p] == '9') buf[p] = '0';
            buf[p]++;
        }
        if (buf[at] == '1') flt.Decpt++;
        else
        {
            int n = Strlen(buf, at + 1);
            buf.Slice(at + 1, n + 1).CopyTo(buf[at..]);
        }
    }

    /// <summary>_cftog 00A2E729(value, buf, ndigit, caps): _fltout2; magnitude = decpt - 1; _fptostr past the sign with
    /// ndigit digits; with the new magnitude below -4 or at least ndigit, _cftoe2(.., g 1); else the digits lose their
    /// last character when the rounding raised the magnitude, and _cftof2(.., g 1).</summary>
    public static void CfToG(double value, Span<char> buf, int ndigit, bool caps, EnbCrtFloatScan crt)
    {
        Span<char> digits = stackalloc char[MaxDigits];
        var flt = FltOut2(value, crt, digits);
        int before = flt.Decpt - 1;
        int start = flt.Sign == '-' ? 1 : 0;
        FpToStr(buf, start, ndigit, ref flt);
        int magnitude = flt.Decpt - 1;
        if (magnitude < -4 || magnitude >= ndigit)
        {
            CfToE2(buf, ndigit, caps, flt, true, (char)crt.DecimalPoint);
            return;
        }
        if (before < magnitude)
        {
            int end = start + Strlen(buf, start);
            buf[end - 1] = '\0';
        }
        CfToF2(buf, ndigit, flt, true, (char)crt.DecimalPoint);
    }

    /// <summary>_cftoe2 00A2E56B(buf, ndigit, caps, pflt, g): with g the digits shift up one (when ndigit &gt; 0); the
    /// sign; with ndigit &gt; 0 the first digit moves down and the decimal point follows it; "e+000" at the point +
    /// ndigit (+1 without g), 'E' for caps; unless the mantissa starts with '0', the exponent decpt - 1: '-' and its
    /// magnitude for a negative, then the hundreds, tens and units added to the three digits.</summary>
    public static void CfToE2(Span<char> buf, int ndigit, bool caps, StrFlt flt, bool g, char decimalPoint)
    {
        bool negative = flt.Sign == '-';
        if (g) Shift(buf, negative ? 1 : 0, ndigit > 0 ? 1 : 0);
        int p = 0;
        if (negative)
        {
            buf[0] = '-';
            p = 1;
        }
        if (ndigit > 0)
        {
            buf[p] = buf[p + 1];
            p++;
            buf[p] = decimalPoint;
        }
        int e = p + ndigit + (g ? 0 : 1);
        "e+000\0".CopyTo(buf[e..]);
        if (caps) buf[e] = 'E';
        if (flt.Mantissa[0] != '0')
        {
            int x = flt.Decpt - 1;
            if (x < 0)
            {
                x = -x;
                buf[e + 1] = '-';
            }
            if (x >= 100)
            {
                buf[e + 2] += (char)(x / 100);
                x %= 100;
            }
            if (x >= 10)
            {
                buf[e + 3] += (char)(x / 10);
                x %= 10;
            }
            buf[e + 4] += (char)x;
        }
    }

    /// <summary>_cftof2 00A2E682(buf, ndigit, pflt, g): with g and decpt - 1 == ndigit, a '0' at that digit and the end
    /// after it; the sign; decpt 0 or less: a '0' inserted in front, else past decpt digits; with ndigit &gt; 0 the decimal
    /// point inserted, and for a negative decpt -decpt zeros after it (ndigit when neither g nor -decpt &lt;= ndigit).</summary>
    public static void CfToF2(Span<char> buf, int ndigit, StrFlt flt, bool g, char decimalPoint)
    {
        int sign = flt.Sign == '-' ? 1 : 0;
        int decpt = flt.Decpt;
        if (g && decpt - 1 == ndigit)
        {
            buf[sign + decpt - 1] = '0';
            buf[sign + decpt] = '\0';
        }
        int p = 0;
        if (sign != 0)
        {
            buf[0] = '-';
            p = 1;
        }
        if (flt.Decpt < 1)
        {
            Shift(buf, p, 1);
            buf[p] = '0';
            p++;
        }
        else p += flt.Decpt;
        if (ndigit > 0)
        {
            Shift(buf, p, 1);
            buf[p] = decimalPoint;
            int d = flt.Decpt;
            if (d < 0)
            {
                int n = g || -d <= ndigit ? -d : ndigit;
                Shift(buf, p + 1, n);
                for (int k = 0; k < n; k++) buf[p + 1 + k] = '0';
            }
        }
    }

    /// <summary>_cropzeros 00A2E466: past the decimal point (none: nothing), to the 'e' / 'E' or the end; back over
    /// zeros, and over the point too when it is reached; the rest (the exponent or the end) moved down after it.</summary>
    public static void CropZeros(Span<char> buf, char decimalPoint)
    {
        int s = 0;
        while (buf[s] != '\0' && buf[s] != decimalPoint) s++;
        if (buf[s] == '\0') return;
        char c;
        do
        {
            s++;
            c = buf[s];
        }
        while (c != '\0' && c != 'e' && c != 'E');
        int t = s;
        int u;
        do
        {
            u = t;
            t = u - 1;
        }
        while (buf[t] == '0');
        if (buf[t] == decimalPoint) t = u - 2;
        do
        {
            c = buf[s++];
            buf[++t] = c;
        }
        while (c != '\0');
    }

    // 00A2E80D _shift: the string at s moved up by n (with its end) when n is not 0.
    private static void Shift(Span<char> buf, int at, int n)
    {
        if (n == 0) return;
        int len = Strlen(buf, at);
        buf.Slice(at, len + 1).CopyTo(buf[(at + n)..]);
    }

    private static int Strlen(Span<char> buf, int at)
    {
        int n = 0;
        while (buf[at + n] != '\0') n++;
        return n;
    }
}
