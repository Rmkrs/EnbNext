using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The statically linked VS2003 C runtime's sscanf "%f" on a C string, as the D3DX8 assembler's float literal
/// action calls it (008F1007: sscanf 00A28059(+0xB0, "%f" 00B0D150, &amp;f)): a string stream (count = strlen) read by
/// _input 00A33CE0, its "%f" collection handed to __fassign 00A2E4CC (the slot 00BD0180) with flag 0, so _atoflt
/// 00A3D677 = __strgtold12 00A3D932 into a 12-byte long double, then _ld12tof 00A3D58C = _ld12cvt 00A3D40A with the
/// float format 00BD2FE8. __strgtold12 builds the value with __mtold12 00A3F400 and __multtenpow12 00A3F97A (whose
/// products are __ld12mul 00A3F75A over the 10^n tables 00BD3010 / 00BD3170). The 12-byte value is kept as its bytes
/// (+0 the extension word, +2 the low mantissa dword, +6 the high one, +10 the sign and exponent). The decimal point
/// 00BD0158 and the range 00BD2FD0..00BD32CC (the double and float formats and both tables) are read at run time from
/// the installed client.exe, each checked by its sha256.</summary>
public sealed class EnbCrtFloatScan
{
    public const uint DecimalPointVa = 0x00BD0158;
    public const uint TablesVa = 0x00BD2FD0;
    private const int DecimalPointLength = 4;
    private const int TablesLength = 764;
    private const string DecimalPointSha256 = "c245aff91259378234ae88c46d0e6a690a75034a5fc42bd61f2e3d03c9158b33";
    private const string TablesSha256 = "e6d525a83064d6dd4d87a5e1ca141dc88c1c1bd338a96062f7311bcb33c4196b";
    private const int FloatFormatOffset = 0x18;   // 00BD2FE8
    private const int PowersOffset = 0x40;        // 00BD3010: 10^1..10^7, 10^8..10^56, 10^64..10^448, 10^512..10^3584, 10^4096
    private const int NegativePowersOffset = 0x1A0; // 00BD3170: the same for 10^-n

    private readonly byte _decimalPoint;
    private readonly byte[] _tables;
    private readonly EnbCrtCType _ctype;

    private EnbCrtFloatScan(byte decimalPoint, byte[] tables, EnbCrtCType ctype)
    {
        _decimalPoint = decimalPoint;
        _tables = tables;
        _ctype = ctype;
    }

    /// <summary>The decimal point character (00BD0158) _output and its helpers write and _cropzeros looks for.</summary>
    public byte DecimalPoint => _decimalPoint;

    private static EnbCrtFloatScan? s_installed;

    /// <summary>The tables read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbCrtFloatScan Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("00A28059: no installed client.exe to read the CRT float tables 00BD2FD0 from"),
        EnbCrtCType.Installed));

    /// <summary>Reads 00BD0158 (4 bytes) and 00BD2FD0 (764 bytes) from the client executable, each checked against its
    /// sha256 from the trace.</summary>
    public static EnbCrtFloatScan Load(string clientExecutablePath, EnbCrtCType ctype)
    {
        byte[] point = EnbClientImage.Read(clientExecutablePath, DecimalPointVa, DecimalPointLength, DecimalPointSha256, "the CRT decimal point");
        byte[] tables = EnbClientImage.Read(clientExecutablePath, TablesVa, TablesLength, TablesSha256, "the CRT float tables");
        return new EnbCrtFloatScan(point[0], tables, ctype);
    }

    private int Format(int index) => BinaryPrimitives.ReadInt32LittleEndian(_tables.AsSpan(FloatFormatOffset + index * 4));

    // ---- 00A28059 sscanf / 00A33CE0 _input, the "%f" path on a string stream ----

    /// <summary>sscanf(text, "%f", &amp;f) 00A28059: the text is a C string (its count the bytes before the first 0). _input
    /// skips white space (_whiteout 00A3476D: isspace 00A26358 of each character _inc 00A3473C reads, EOF past the
    /// count), then collects at most 0x15D characters (no width given): a '-' kept or a '+' dropped, digits (isdigit,
    /// the table &amp; 4), the decimal point 00BD0158 and digits, then, once a digit was seen, 'e' / 'E' (kept as 'e'), a
    /// '-' kept or a '+' dropped, and digits. With no digit nothing is assigned (0 returned); else the collection goes
    /// to __fassign(0, &amp;f, text) and 1 is returned with the float bits.</summary>
    public int ScanFloat(ReadOnlySpan<byte> text, out uint bits) => ScanFloat(text, 0, out bits, out _);

    /// <summary>The same "%f" conversion from the index start (sscanf with more conversions after it, as "%f %f %f"
    /// 00B726A8 of 004A3810); end = the index of the character _input gives back (ungetc), the text's count at its end.</summary>
    public int ScanFloat(ReadOnlySpan<byte> text, int start, out uint bits, out int end)
    {
        int count = text.IndexOf((byte)0);
        if (count >= 0) text = text[..count];
        int at = start;
        static int Inc(ReadOnlySpan<byte> text, ref int at) => at < text.Length ? text[at++] : -1;

        int c;
        do c = Inc(text, ref at); while (_ctype.IsSpace(c));

        Span<byte> buf = stackalloc byte[0x160];
        int length = 0;
        int width = 0;
        int digits = 0;
        if (c == '-')
        {
            buf[length++] = (byte)'-';
            width--;
            c = Inc(text, ref at);
        }
        else if (c == '+')
        {
            width--;
            c = Inc(text, ref at);
        }
        width = 0x15D;
        while (_ctype.IsDigit(c) && width-- != 0)
        {
            digits++;
            buf[length++] = (byte)c;
            c = Inc(text, ref at);
        }
        if (c == _decimalPoint && width-- != 0)
        {
            c = Inc(text, ref at);
            buf[length++] = _decimalPoint;
            while (_ctype.IsDigit(c) && width-- != 0)
            {
                digits++;
                buf[length++] = (byte)c;
                c = Inc(text, ref at);
            }
        }
        if (digits != 0 && (c == 'e' || c == 'E') && width-- != 0)
        {
            buf[length++] = (byte)'e';
            c = Inc(text, ref at);
            bool sign = false;
            if (c == '-')
            {
                buf[length++] = (byte)'-';
                sign = true;
            }
            else if (c == '+') sign = true;
            if (sign)
            {
                if (width-- != 0) c = Inc(text, ref at);
                else width = 0;
            }
            while (_ctype.IsDigit(c) && width-- != 0)
            {
                digits++;
                buf[length++] = (byte)c;
                c = Inc(text, ref at);
            }
        }
        // ungetc 00A34756 of the last character: the stream is dropped here.
        end = c == -1 ? at : at - 1;
        if (digits == 0)
        {
            bits = 0;
            return 0;
        }
        buf[length++] = 0;
        bits = AtoFlt(buf[..length]);
        return 1;
    }

    /// <summary>_atoflt 00A3D677 (__fassign 00A2E4CC flag 0): __strgtold12(ld12, &amp;end, text, 0, 0, 0, 0), then
    /// _ld12tof 00A3D58C; the float bits.</summary>
    public uint AtoFlt(ReadOnlySpan<byte> text)
    {
        Span<byte> ld12 = stackalloc byte[12];
        ld12.Clear();
        StrgToLd12(ld12, text);
        Ld12Cvt(ld12, out uint bits);
        return bits;
    }

    // ---- 00A3D932 __strgtold12 (mult12, scale, decpt, implicit_E all 0) ----

    /// <summary>00A3D932: the state machine over the C string (the end pointer it stores is not used by _atoflt).
    /// Up to 25 mantissa digits are kept (more before the point count in the exponent adjustment); 25 kept digits
    /// become 24, digit 23 raised by one when it is 5 or more (the asm compares and raises the same byte -0x45); trailing
    /// zero digits are dropped; __mtold12, then the exponent (signed) plus the adjustment: above 0x1450 overflow (the
    /// infinity 0x7FFF / 0x80000000, flag 2), below -0x1450 underflow (0, flag 1), else __multtenpow12. No digit at all
    /// gives 0 with flag 4. The sign 0x8000 is or'ed into the exponent word in every case.</summary>
    public int StrgToLd12(Span<byte> ld12, ReadOnlySpan<byte> s)
    {
        static int At(ReadOnlySpan<byte> s, int k) => k < s.Length ? s[k] : 0;
        Span<sbyte> man = stackalloc sbyte[25];
        man.Clear();
        int manlen = 0;
        ushort manSign = 0;
        int expSign = 1, expAdj = 0, exp = 0;
        bool foundDigit = false;
        int flags = 0;
        int p = 0;
        while (At(s, p) == 0x20 || At(s, p) == 9 || At(s, p) == 10 || At(s, p) == 13) p++;
        int state = 0;
        bool done = false;
        while (!done)
        {
            int c = At(s, p);
            p++;
            bool nz = '0' < (sbyte)c && (sbyte)c < ':';
            switch (state)
            {
                case 0:
                    if (nz) { state = 3; p--; }
                    else if (c == _decimalPoint) state = 5;
                    else if (c == '+') { manSign = 0; state = 2; }
                    else if (c == '-') { manSign = 0x8000; state = 2; }
                    else if (c == '0') state = 1;
                    else done = true;
                    break;
                case 1:
                    foundDigit = true;
                    if (nz) { state = 3; p--; }
                    else if (c == _decimalPoint) state = 4;
                    else if (c == '+' || c == '-') { state = 11; p--; }
                    else if (c != '0') { if (IsExponentLetter(c)) state = 6; else done = true; }
                    break;
                case 2:
                    if (nz) { state = 3; p--; }
                    else if (c == _decimalPoint) state = 5;
                    else if (c == '0') state = 1;
                    else done = true;
                    break;
                case 3:
                    foundDigit = true;
                    while (_ctype.IsDigit((byte)c))
                    {
                        if (manlen < 0x19) man[manlen++] = (sbyte)(c - 0x30);
                        else expAdj++;
                        c = At(s, p);
                        p++;
                    }
                    if (c == _decimalPoint) state = 4;
                    else AfterMantissa(c, ref state, ref p, ref done);
                    break;
                case 4:
                    foundDigit = true;
                    if (manlen == 0)
                    {
                        while (c == '0')
                        {
                            expAdj--;
                            c = At(s, p);
                            p++;
                        }
                    }
                    while (_ctype.IsDigit((byte)c))
                    {
                        if (manlen < 0x19)
                        {
                            manlen++;
                            expAdj--;
                            man[manlen - 1] = (sbyte)(c - 0x30);
                        }
                        c = At(s, p);
                        p++;
                    }
                    AfterMantissa(c, ref state, ref p, ref done);
                    break;
                case 5:
                    if (_ctype.IsDigit((byte)c)) { state = 4; p--; }
                    else done = true;
                    break;
                case 6:
                    if (nz) { state = 9; p--; }
                    else if (c == '+') state = 7;
                    else if (c == '-') { expSign = -1; state = 7; }
                    else if (c == '0') state = 8;
                    else done = true;
                    break;
                case 7:
                    if (nz) { state = 9; p--; }
                    else if (c == '0') state = 8;
                    else done = true;
                    break;
                case 8:
                    while (c == '0')
                    {
                        c = At(s, p);
                        p++;
                    }
                    if ('0' < (sbyte)c && (sbyte)c < ':') { state = 9; p--; }
                    else done = true;
                    break;
                case 9:
                    exp = 0;
                    while (_ctype.IsDigit((byte)c))
                    {
                        exp = (sbyte)c + exp * 10 - 0x30;
                        if (exp > 0x1450)
                        {
                            exp = 0x1451;
                            break;
                        }
                        c = At(s, p);
                        p++;
                    }
                    while (_ctype.IsDigit((byte)c))
                    {
                        c = At(s, p);
                        p++;
                    }
                    done = true;
                    break;
                default: // 11: implicit_E is 0
                    done = true;
                    break;
            }
        }

        uint lo = 0, hi = 0;
        ushort xt = 0, ex = 0;
        if (!foundDigit)
        {
            flags = 4;
        }
        else
        {
            int mp = manlen;
            if (manlen > 0x18)
            {
                if (man[23] >= 5) man[23]++;
                manlen = 0x18;
                expAdj++;
                mp--;
            }
            bool overflow = false, underflow = false;
            if (manlen != 0)
            {
                while (man[--mp] == 0)
                {
                    manlen--;
                    expAdj++;
                }
                Span<byte> tmp = stackalloc byte[12];
                tmp.Clear();
                Mtold12(man, manlen, tmp);
                int e = exp;
                if (expSign < 0) e = -e;
                e += expAdj;
                if (e > 0x1450) overflow = true;
                else if (e < -0x1450) underflow = true;
                else
                {
                    MultTenPow12(tmp, e, 0);
                    xt = U16(tmp, 0);
                    lo = U32(tmp, 2);
                    hi = U32(tmp, 6);
                    ex = U16(tmp, 10);
                }
            }
            if (overflow)
            {
                lo = 0;
                ex = 0x7FFF;
                hi = 0x80000000;
                xt = 0;
                flags = 2;
            }
            else if (underflow)
            {
                xt = 0; ex = 0; hi = 0; lo = 0;
                flags = 1;
            }
        }
        W32(ld12, 6, hi);
        W32(ld12, 2, lo);
        W16(ld12, 10, (ushort)(ex | manSign));
        W16(ld12, 0, xt);
        return flags;
    }

    private static bool IsExponentLetter(int c) => c is 'D' or 'E' or 'd' or 'e';

    // LAB_00a3db27: '+' / '-' go to state 11 (the character read again), 'D' 'E' 'd' 'e' to 6, else the end.
    private static void AfterMantissa(int c, ref int state, ref int p, ref bool done)
    {
        if (c == '+' || c == '-') { state = 11; p--; }
        else if (IsExponentLetter(c)) state = 6;
        else done = true;
    }

    // ---- 00A3F400 __mtold12 ----

    /// <summary>00A3F400: the digits into the 12-byte value as dwords (LO +0, MED +4, HI +8): per digit x = x*4 + x, *2
    /// (00A3F3A5 shifts, ___add_12 00A3F347), plus the digit (sign-extended); then 16-bit steps up while HI is 0
    /// (exponent - 16), single shifts until HI &amp; 0x8000; the exponent word starts at 0x404E.</summary>
    public static void Mtold12(ReadOnlySpan<sbyte> digits, int count, Span<byte> ld12)
    {
        ushort expn = 0x404E;
        Span<uint> x = stackalloc uint[3], tmp = stackalloc uint[3];
        x.Clear();
        for (int k = 0; k < count; k++)
        {
            tmp[0] = x[0]; tmp[1] = x[1]; tmp[2] = x[2];
            Shl12(x);
            Shl12(x);
            Add12(x, tmp);
            Shl12(x);
            tmp[0] = unchecked((uint)(int)digits[k]);
            tmp[1] = 0;
            tmp[2] = 0;
            Add12(x, tmp);
        }
        while (x[2] == 0)
        {
            x[2] = x[1] >> 16;
            expn = unchecked((ushort)(expn + 0xFFF0));
            x[1] = x[0] >> 16 | x[1] << 16;
            x[0] <<= 16;
        }
        while ((x[2] & 0x8000) == 0)
        {
            Shl12(x);
            expn = unchecked((ushort)(expn + 0xFFFF));
        }
        W32(ld12, 0, x[0]);
        W32(ld12, 4, x[1]);
        W32(ld12, 8, x[2]);
        W16(ld12, 10, expn);
    }

    // 00A3F326 __addl: the sum and its carry.
    private static bool Addl(uint x, uint y, out uint sum)
    {
        sum = unchecked(x + y);
        return sum < x || sum < y;
    }

    // 00A3F347 ___add_12.
    internal static void Add12(Span<uint> x, ReadOnlySpan<uint> y)
    {
        if (Addl(x[0], y[0], out x[0]))
        {
            if (Addl(x[1], 1, out x[1])) x[2] = unchecked(x[2] + 1);
        }
        if (Addl(x[1], y[1], out x[1])) x[2] = unchecked(x[2] + 1);
        Addl(x[2], y[2], out x[2]);
    }

    // 00A3F3A5 __shl_12.
    internal static void Shl12(Span<uint> x)
    {
        uint a = x[0], b = x[1];
        x[0] = a << 1;
        x[1] = b << 1 | a >> 31;
        x[2] = x[2] << 1 | b >> 31;
    }

    // 00A3F3D3 __shr_12.
    internal static void Shr12(Span<uint> x)
    {
        uint b = x[1];
        x[1] = b >> 1 | x[2] << 31;
        x[2] >>= 1;
        x[0] = x[0] >> 1 | b << 31;
    }

    // ---- 00A3F97A __multtenpow12 ----

    /// <summary>00A3F97A: nothing for a power 0; a negative power uses 10^-n (00BD3170) with its magnitude; mult12 0
    /// clears the extension word; then per octal digit of the power, from the lowest (the table row advancing by 7
    /// entries), a non-zero digit d multiplies by row entry d - 1 (__ld12mul), an entry whose extension word is 0x8000
    /// or more taken with its low mantissa dword less one.</summary>
    public void MultTenPow12(Span<byte> ld12, int pow, int mult12)
    {
        if (pow == 0) return;
        int table = PowersOffset;
        if (pow < 0)
        {
            pow = -pow;
            table = NegativePowersOffset;
        }
        if (mult12 == 0) W16(ld12, 0, 0);
        int row = -8;
        Span<byte> y = stackalloc byte[12];
        while (pow != 0)
        {
            row += 7;
            int last3 = pow & 7;
            pow >>= 3;
            if (last3 == 0) continue;
            _tables.AsSpan(table + (row + last3) * 12, 12).CopyTo(y);
            if (U16(y, 0) > 0x7FFF) W32(y, 2, unchecked(U32(y, 2) - 1));
            Ld12Mul(ld12, y);
        }
    }

    // ---- 00A3F75A __ld12mul ----

    /// <summary>00A3F75A: x = x * y. The sign is the xor; an exponent 0x7FFF on either side or a sum above 0xBFFD gives
    /// the infinity; a sum of 0x3FBF or less gives 0; a zero exponent counts one more (a zero x keeps its mantissa with
    /// the exponent word 0, a zero y gives 0). The five 16-bit words of each mantissa (+0..+8) multiply into a 12-byte
    /// sum (x word i+j against y word 4-j at sum offset 2i, a carry raising the word at 2i+4 by one, 16 bits); the sum
    /// less 0x3FFE; normalised by left shifts while positive and the top bit clear; at 0 or below one less, then right
    /// shifts to 0 with the lost low bits sticky in bit 0; rounded up when the low word is above 0x8000 or the low 17
    /// bits are 0x18000 (the mantissa dwords +2 / +6 and the word +10 in turn); 0x7FFF or more gives the infinity; else
    /// x = sum +2..+11 with the exponent and sign.</summary>
    public static void Ld12Mul(Span<byte> x, ReadOnlySpan<byte> y)
    {
        ushort ex = U16(x, 10), ey = U16(y, 10);
        int sign = (ex ^ ey) & 0x8000;
        int expx = ex & 0x7FFF, expy = ey & 0x7FFF;
        int expsum = expx + expy;
        if (expx >= 0x7FFF || expy >= 0x7FFF || (ushort)expsum > 0xBFFD)
        {
            PutInfinity(x, sign);
            return;
        }
        if ((ushort)expsum <= 0x3FBF)
        {
            W32(x, 8, 0); W32(x, 4, 0); W32(x, 0, 0);
            return;
        }
        if (expx == 0)
        {
            expsum++;
            if ((U32(x, 8) & 0x7FFFFFFF) == 0 && U32(x, 4) == 0 && U32(x, 0) == 0)
            {
                W16(x, 10, 0);
                return;
            }
        }
        if (expy == 0)
        {
            expsum++;
            if ((U32(y, 8) & 0x7FFFFFFF) == 0 && U32(y, 4) == 0 && U32(y, 0) == 0)
            {
                W32(x, 8, 0); W32(x, 4, 0); W32(x, 0, 0);
                return;
            }
        }
        Span<byte> t = stackalloc byte[12];
        t.Clear();
        int roffs = 0;
        for (int i = 0; i < 5; i++)
        {
            int poffs = i * 2, qoffs = 8;
            for (int j = 5 - i; j > 0; j--)
            {
                uint prod = (uint)U16(x, poffs) * U16(y, qoffs);
                if (Addl(U32(t, roffs), prod, out uint r))
                {
                    W32(t, roffs, r);
                    W16(t, roffs + 4, unchecked((ushort)(U16(t, roffs + 4) + 1)));
                }
                else W32(t, roffs, r);
                poffs += 2;
                qoffs -= 2;
            }
            roffs += 2;
        }
        expsum = unchecked((ushort)(expsum + 0xC002));
        Span<uint> w = stackalloc uint[3];
        Load(t, w);
        if ((short)expsum > 0)
        {
            do
            {
                if ((w[2] & 0x80000000) != 0) break;
                Shl12(w);
                expsum = unchecked((ushort)(expsum + 0xFFFF));
            } while ((short)expsum > 0);
        }
        if ((short)expsum < 1)
        {
            expsum = unchecked((ushort)(expsum - 1));
            if ((short)expsum < 0)
            {
                int n = -(short)expsum;
                expsum = unchecked((ushort)(expsum + n));
                int sticky = 0;
                do
                {
                    if ((w[0] & 1) != 0) sticky++;
                    Shr12(w);
                } while (--n != 0);
                if (sticky != 0) w[0] |= 1;
            }
        }
        Store(w, t);
        if (U16(t, 0) > 0x8000 || (U32(t, 0) & 0x1FFFF) == 0x18000)
        {
            if (U32(t, 2) == 0xFFFFFFFF)
            {
                W32(t, 2, 0);
                if (U32(t, 6) == 0xFFFFFFFF)
                {
                    W32(t, 6, 0);
                    if (U16(t, 10) == 0xFFFF)
                    {
                        W16(t, 10, 0x8000);
                        expsum = unchecked((ushort)(expsum + 1));
                    }
                    else W16(t, 10, unchecked((ushort)(U16(t, 10) + 1)));
                }
                else W32(t, 6, unchecked(U32(t, 6) + 1));
            }
            else W32(t, 2, unchecked(U32(t, 2) + 1));
        }
        if ((ushort)expsum > 0x7FFE)
        {
            PutInfinity(x, sign);
            return;
        }
        W16(x, 0, U16(t, 2));
        W32(x, 2, U32(t, 4));
        W32(x, 6, U32(t, 8));
        W16(x, 10, (ushort)(expsum | sign));
    }

    // LAB_00a3f95a: +0 and +4 zero, +8 = 0x7FFF8000 plus 0x80000000 for the sign.
    private static void PutInfinity(Span<byte> x, int sign)
    {
        W32(x, 4, 0);
        W32(x, 0, 0);
        W32(x, 8, unchecked((sign != 0 ? 0x80000000u : 0u) + 0x7FFF8000u));
    }

    // ---- 00A3D40A _ld12cvt (the float format 00BD2FE8: max 128, min -127, precision 24, exponent width 8, 32 bits, bias 127) ----

    /// <summary>00A3D40A: the mantissa as three dwords (+6, +2, the word +0 &lt;&lt; 16), exponent less 0x3FFF. A zero
    /// exponent: 0 (status 0 for a zero mantissa, else 2). Else, the mantissa kept, _RoundMan(precision) (a carry adds
    /// one to the exponent); below min - precision: 0 (2); above min: from max on the infinity (the top bit shifted
    /// right by the exponent width, exponent max + bias, 1), else the top bit cleared, shifted by the width, exponent
    /// + bias (0); else (min or below) the kept mantissa shifted right by min - exponent, rounded at the precision
    /// again, shifted by the width + 1, exponent 0 (2). The first dword gets the exponent &lt;&lt; (31 - width) and the
    /// sign.</summary>
    public int Ld12Cvt(ReadOnlySpan<byte> ld12, out uint bits)
    {
        int max = Format(0), min = Format(1), precision = Format(2), expWidth = Format(3), formatBits = Format(4), bias = Format(5);
        ushort e16 = U16(ld12, 10);
        Span<uint> m = [U32(ld12, 6), U32(ld12, 2), (uint)U16(ld12, 0) << 16];
        Span<uint> saved = stackalloc uint[3];
        int biased = e16 & 0x7FFF;
        int exp = biased - 0x3FFF;
        int status;
        if (exp == -0x3FFF)
        {
            exp = 0;
            if (IsZeroMan(m)) status = 0;
            else
            {
                FillZeroMan(m);
                status = 2;
            }
        }
        else
        {
            m.CopyTo(saved);
            if (RoundMan(m, precision)) exp = biased - 0x3FFE;
            if (exp < min - precision)
            {
                FillZeroMan(m);
                exp = 0;
                status = 2;
            }
            else if (min < exp)
            {
                if (max <= exp)
                {
                    FillZeroMan(m);
                    m[0] |= 0x80000000;
                    ShrMan(m, expWidth);
                    exp = bias + max;
                    status = 1;
                }
                else
                {
                    m[0] &= 0x7FFFFFFF;
                    exp = bias + exp;
                    ShrMan(m, expWidth);
                    status = 0;
                }
            }
            else
            {
                saved.CopyTo(m);
                ShrMan(m, min - exp);
                RoundMan(m, precision);
                ShrMan(m, expWidth + 1);
                exp = 0;
                status = 2;
            }
        }
        m[0] = unchecked((uint)(exp << ((31 - expWidth) & 0x1F))) | ((e16 & 0x8000) != 0 ? 0x80000000u : 0u) | m[0];
        bits = m[0];
        return status;
    }

    // 00A3D2AF _RoundMan: the bit at the precision set and _ZeroTail(precision + 1) false: _IncMan(precision - 1);
    // the bits from the precision on cleared.
    private static bool RoundMan(Span<uint> m, int precision)
    {
        bool carry = false;
        int nl = precision / 32;
        int nb = 31 - precision % 32;
        if ((m[nl] & (1u << nb)) != 0 && !ZeroTail(m, precision + 1)) carry = IncMan(m, precision - 1);
        m[nl] &= uint.MaxValue << nb;
        for (int i = nl + 1; i < 3; i++) m[i] = 0;
        return carry;
    }

    // 00A3D210 _ZeroTail: the bits after position nbit (its word below 31 - nbit % 32, the later words) all 0.
    private static bool ZeroTail(Span<uint> m, int nbit)
    {
        int nl = nbit / 32;
        if ((m[nl] & ~(uint.MaxValue << (31 - nbit % 32))) != 0) return false;
        for (int i = nl + 1; i < 3; i++)
            if (m[i] != 0) return false;
        return true;
    }

    // 00A3D259 _IncMan: one added at position nbit, the carry up through the earlier words; the last carry returned.
    private static bool IncMan(Span<uint> m, int nbit)
    {
        int nl = nbit / 32;
        bool carry = Addl(m[nl], 1u << (31 - nbit % 32), out m[nl]);
        for (int i = nl - 1; i >= 0 && carry; i--) carry = Addl(m[i], 1, out m[i]);
        return carry;
    }

    // 00A3D37D _ShrMan: each word shifted right by n % 32 with the bits carried into the next; then words moved by n / 32.
    private static void ShrMan(Span<uint> m, int n)
    {
        int nl = n / 32, nb = n % 32;
        uint carry = 0;
        for (int i = 0; i < 3; i++)
        {
            uint v = m[i];
            m[i] = v >> nb | carry;
            carry = (v & ~(uint.MaxValue << nb)) << ((32 - nb) & 0x1F);
        }
        for (int i = 2; i >= 0; i--) m[i] = i < nl ? 0 : m[i - nl];
    }

    // 00A3D362 _IsZeroMan / 00A3D356 _FillZeroMan.
    private static bool IsZeroMan(Span<uint> m) => m[0] == 0 && m[1] == 0 && m[2] == 0;
    private static void FillZeroMan(Span<uint> m) { m[0] = 0; m[1] = 0; m[2] = 0; }

    private static ushort U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);
    private static uint U32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b[at..]);
    private static void W16(Span<byte> b, int at, ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(b[at..], v);
    private static void W32(Span<byte> b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b[at..], v);
    private static void Load(ReadOnlySpan<byte> b, Span<uint> w) { w[0] = U32(b, 0); w[1] = U32(b, 4); w[2] = U32(b, 8); }
    private static void Store(ReadOnlySpan<uint> w, Span<byte> b) { W32(b, 0, w[0]); W32(b, 4, w[1]); W32(b, 8, w[2]); }
}
