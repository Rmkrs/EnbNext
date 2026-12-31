using System.Buffers.Binary;

namespace EnbNext.Assets;

/// <summary>
/// The statically linked VS2003 CRT sprintf of client.exe (00A266DA, _output 00A2EA38) for a format
/// whose only variadic argument is one float promoted to double. Every helper below is a port of the
/// named native routine; the result is the exact byte sequence sprintf writes (Latin-1 chars).
/// </summary>
public static class EnbRetailCrtFormat
{

    /// <summary>The "%.&lt;precision&gt;f" digits of _output for one float pushed as a double (FLD float / FSTP double):
    /// __cfltcvt 00A2E7BC to _cftof, no '#', the sign written by the conversion. False when the digits do not fit
    /// <paramref name="destination"/>.</summary>
    public static bool TryFormatFixed(float value, int precision, Span<char> destination, out int written)
    {
        Span<char> scratch = stackalloc char[512];
        written = 0;
        if (!FloatingPoint.TryConvert(Promote(value), 'f', precision, false, false, false, scratch, out int count) || count > destination.Length) return false;
        scratch[..count].CopyTo(destination); written = count; return true;
    }

    // x87 FLD/FSTP promotion. A signaling NaN is quieted; every float maps to a normal double.
    private static ulong Promote(float value)
    {
        uint bits = BitConverter.SingleToUInt32Bits(value);
        ulong sign = (ulong)(bits >> 31) << 63;
        uint exponent = (bits >> 23) & 0xff, fraction = bits & 0x7fffff;
        if (exponent == 0xff)
            return sign | 0x7ff0000000000000UL | (ulong)(fraction == 0 ? 0 : fraction | 0x400000) << 29;
        if (exponent == 0)
        {
            if (fraction == 0) return sign;
            int shift = 0;
            while ((fraction & 0x800000) == 0) { fraction <<= 1; shift++; }
            return sign | (ulong)(1023 - 126 - shift) << 52 | (ulong)(fraction & 0x7fffff) << 29;
        }
        return sign | (ulong)(exponent - 127 + 1023) << 52 | (ulong)fraction << 29;
    }

    /// <summary>__cfltcvt 00A2E7BC with _cftoe/_cftof/_cftog, _fltout2 and $I10_OUTPUT.</summary>
    private static class FloatingPoint
    {
        private const int BufferSize = 512;

        private ref struct Buffer
        {
            public Span<char> Chars;
            public int Highest;
            public char this[int index]
            {
                get => Chars[index];
                set { Chars[index] = value; if (index + 1 > Highest) Highest = index + 1; }
            }
            public int Length(int start) { int end = start; while (Chars[end] != '\0') end++; return end - start; }
            // 00A2E80D
            public void Shift(int start, int count)
            {
                if (count == 0) return;
                int length = Length(start);
                for (int i = length; i >= 0; i--) this[start + count + i] = Chars[start + i];
            }
        }

        [System.Runtime.CompilerServices.InlineArray(18)]
        private struct MantissaDigits {private char _first;}
        private struct Decimal
        {
            public char Sign;
            public int Point;
            public MantissaDigits Mantissa;
            public int MantissaLength;
        }
        public static bool TryConvert(ulong bits,char kind,int precision,bool caps,bool forcePoint,bool cropZeros,
            Span<char> chars,out int length)
        {
            length=0;
            chars.Clear();
            var buffer = new Buffer { Chars = chars };
            Decimal value = Output(bits);
            switch (kind)
            {
                case 'e':
                    ToString(ref buffer, (value.Sign == '-' ? 1 : 0) + (precision > 0 ? 1 : 0), precision + 1, ref value);
                    Exponential(ref buffer, precision, caps, ref value, false);
                    break;
                case 'f':
                    ToString(ref buffer, value.Sign == '-' ? 1 : 0, value.Point + precision, ref value);
                    Fixed(ref buffer, precision, ref value, false);
                    break;
                default:
                    int before = value.Point - 1, start = value.Sign == '-' ? 1 : 0;
                    ToString(ref buffer, start, precision, ref value);
                    int magnitude = value.Point - 1;
                    if (magnitude < -4 || magnitude >= precision) Exponential(ref buffer, precision, caps, ref value, true);
                    else
                    {
                        if (before < magnitude) buffer[start + buffer.Length(start) - 1] = '\0';
                        Fixed(ref buffer, precision, ref value, true);
                    }
                    break;
            }
            if (forcePoint) ForceDecimalPoint(ref buffer);
            if (cropZeros) CropZeros(ref buffer);
            if (buffer.Highest > BufferSize) return false;
            length=buffer.Length(0);return true;
        }

        // 00A3D6A4 _fptostr
        private static void ToString(ref Buffer buffer, int start, int digits, ref Decimal value)
        {
            ReadOnlySpan<char> mantissa=value.Mantissa[..value.MantissaLength];
            int m = 0, p = start + 1;
            buffer[start] = '0';
            int remaining = digits;
            if (digits > 0)
            {
                for (; remaining > 0; remaining--)
                {
                    char c = m < mantissa.Length ? mantissa[m] : '\0';
                    if (c == '\0') c = '0'; else m++;
                    buffer[p++] = c;
                }
            }
            buffer[p] = '\0';
            char next = m < mantissa.Length ? mantissa[m] : '\0';
            if (remaining >= 0 && (sbyte)next >= '5')
            {
                p--;
                while (buffer[p] == '9') buffer[p--] = '0';
                buffer[p] = (char)(buffer[p] + 1);
            }
            if (buffer[start] == '1') value.Point++;
            else
            {
                int length = buffer.Length(start + 1);
                for (int i = 0; i <= length; i++) buffer[start + i] = buffer[start + 1 + i];
            }
        }

        // 00A2E56B _cftoe2
        private static void Exponential(ref Buffer buffer, int precision, bool caps, ref Decimal value, bool general)
        {
            if (general) buffer.Shift(value.Sign == '-' ? 1 : 0, precision > 0 ? 1 : 0);
            int p = 0;
            if (value.Sign == '-') { buffer[0] = '-'; p = 1; }
            if (precision > 0) { buffer[p] = buffer[p + 1]; p++; buffer[p] = '.'; }
            int q = p + precision + (general ? 0 : 1);
            foreach (char c in "e+000\0") buffer[q++] = c;
            q -= 6;
            if (caps) buffer[q] = 'E';
            q++;
            if (value.Mantissa[0] != '0')
            {
                int exponent = value.Point - 1;
                if (exponent < 0) { exponent = -exponent; buffer[q] = '-'; }
                q++;
                if (exponent >= 100) { buffer[q] = (char)(byte)(buffer[q] + exponent / 100); exponent %= 100; }
                q++;
                if (exponent >= 10) { buffer[q] = (char)(byte)(buffer[q] + exponent / 10); exponent %= 10; }
                buffer[q + 1] = (char)(byte)(buffer[q + 1] + exponent);
            }
        }

        // 00A2E682 _cftof2
        private static void Fixed(ref Buffer buffer, int precision, ref Decimal value, bool general)
        {
            int sign = value.Sign == '-' ? 1 : 0;
            if (general && value.Point - 1 == precision)
            {
                buffer[sign + value.Point - 1] = '0';
                buffer[sign + value.Point] = '\0';
            }
            int p = 0;
            if (sign != 0) { buffer[0] = '-'; p = 1; }
            if (value.Point < 1) { buffer.Shift(p, 1); buffer[p] = '0'; p++; }
            else p += value.Point;
            if (precision > 0)
            {
                buffer.Shift(p, 1);
                buffer[p] = '.';
                p++;
                if (value.Point < 0)
                {
                    int zeros = general || precision >= -value.Point ? -value.Point : precision;
                    buffer.Shift(p, zeros);
                    for (int i = 0; i < zeros; i++) buffer[p + i] = '0';
                }
            }
        }

        // 00A2E40C _forcdecpt
        private static void ForceDecimalPoint(ref Buffer buffer)
        {
            int p = 0;
            if (buffer[0] is not ('e' or 'E'))
                do p++; while (buffer[p] is >= '0' and <= '9');
            char hold = buffer[p];
            buffer[p] = '.';
            char written;
            do
            {
                p++;
                char next = buffer[p];
                buffer[p] = hold;
                written = hold;
                hold = next;
            } while (written != '\0');
        }

        // 00A2E466 _cropzeros
        private static void CropZeros(ref Buffer buffer)
        {
            int p = 0;
            while (buffer[p] != '\0' && buffer[p] != '.') p++;
            if (buffer[p++] == '\0') return;
            while (buffer[p] != '\0' && buffer[p] != 'e' && buffer[p] != 'E') p++;
            int source = p;
            do p--; while (buffer[p] == '0');
            if (buffer[p] == '.') p--;
            char c;
            do { c = buffer[source++]; buffer[++p] = c; } while (c != '\0');
        }

        private static Decimal DecimalValue(char sign,int point,ReadOnlySpan<char> digits)
        {
            var value=new Decimal{Sign=sign,Point=point,MantissaLength=digits.Length};
            digits.CopyTo(value.Mantissa);return value;
        }

        // 00A3D71B _fltout2 = 00A3D777 __dtold + 00A3F4C7 $I10_OUTPUT(ld, 17, 0)
        private static Decimal Output(ulong bits)
        {
            // __dtold
            ushort top = (ushort)(bits >> 48);
            uint biased = (uint)(top & 0x7ff0) >> 4, low = (uint)bits, high = (uint)(bits >> 32);
            uint manHigh = 0x80000000, manLow;
            int exponent;
            if (biased == 0)
            {
                if ((high & 0xfffff) == 0 && low == 0) return DecimalValue(' ',0,"0");
                exponent = 0x3c01; manHigh = 0;
            }
            else exponent = biased == 0x7ff ? 0x7fff : (int)biased + 0x3c00;
            manHigh = low >> 21 | (high & 0xfffff) << 11 | manHigh;
            manLow = low << 11;
            while ((manHigh & 0x80000000) == 0) { manHigh = manLow >> 31 | manHigh << 1; manLow <<= 1; exponent--; }
            ushort expn = (ushort)(exponent & 0x7fff);
            char sign = (top & 0x8000) != 0 ? '-' : ' ';
            // $I10_OUTPUT
            if (expn == 0x7fff)
            {
                string special;
                if ((manHigh == 0x80000000 && manLow == 0) || (manHigh & 0x40000000) != 0)
                    special = sign == '-' && manHigh == 0xc0000000 ? manLow == 0 ? "1#IND" : "1#QNAN"
                        : manHigh == 0x80000000 && manLow == 0 ? "1#INF" : "1#QNAN";
                else special = "1#SNAN";
                return DecimalValue(sign,1,special);
            }
            int point = unchecked((short)(((((uint)expn >> 8) + (manHigh >> 24) * 2) * 0x4d - 0x134312f4 + (uint)expn * 0x4d10) >> 16));
            Span<byte> number = stackalloc byte[14];
            number.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(number[2..], manLow);
            BinaryPrimitives.WriteUInt32LittleEndian(number[6..], manHigh);
            BinaryPrimitives.WriteUInt16LittleEndian(number[10..], expn);
            MultiplyTenPower(number, -point);
            if (BinaryPrimitives.ReadUInt16LittleEndian(number[10..]) > 0x3ffe)
            {
                point++;
                Multiply(number, [0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xfb, 0x3f]);
            }
            int shift = BinaryPrimitives.ReadUInt16LittleEndian(number[10..]) - 0x3ffe;
            number[10] = number[11] = 0;
            for (int i = 0; i < 8; i++) ShiftLeft(number);
            if (shift < 0) for (uint i = (uint)-shift & 0xff; i != 0; i--) ShiftRight(number);
            Span<char> digits = stackalloc char[18];
            Span<byte> copy = stackalloc byte[12];
            for (int i = 0; i < digits.Length; i++)
            {
                number[..12].CopyTo(copy);
                ShiftLeft(number); ShiftLeft(number); Add(number, copy); ShiftLeft(number);
                digits[i] = (char)(number[11] + '0');
                number[11] = 0;
            }
            int last = 16;
            if (digits[17] > '4')
            {
                while (last >= 0 && digits[last] == '9') digits[last--] = '0';
                if (last < 0) { last = 0; point++; }
                digits[last]++;
            }
            else
            {
                while (last >= 0 && digits[last] == '0') last--;
                if (last < 0) return DecimalValue(' ',0,"0");
            }
            return DecimalValue(sign,point,digits[..(last+1)]);
        }

        // 00BD3010 (+10^n) and 00BD3170 (-10^n): two base-eight groups reach every promoted binary32.
        private static ReadOnlySpan<byte> Positive =>
        [
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0xa0,0x02,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0xc8,0x05,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0xfa,0x08,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x40,0x9c,0x0c,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x50,0xc3,0x0f,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x24,0xf4,0x12,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x80,0x96,0x98,0x16,0x40,
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x20,0xbc,0xbe,0x19,0x40,
            0x00,0x00,0x00,0x00,0x00,0x04,0xbf,0xc9,0x1b,0x8e,0x34,0x40,
            0x00,0x00,0x00,0xa1,0xed,0xcc,0xce,0x1b,0xc2,0xd3,0x4e,0x40,
            0x20,0xf0,0x9e,0xb5,0x70,0x2b,0xa8,0xad,0xc5,0x9d,0x69,0x40,
            0xd0,0x5d,0xfd,0x25,0xe5,0x1a,0x8e,0x4f,0x19,0xeb,0x83,0x40,
            0x71,0x96,0xd7,0x95,0x43,0x0e,0x05,0x8d,0x29,0xaf,0x9e,0x40,
            0xf9,0xbf,0xa0,0x44,0xed,0x81,0x12,0x8f,0x81,0x82,0xb9,0x40,
        ];
        private static ReadOnlySpan<byte> Negative =>
        [
            0xcd,0xcc,0xcd,0xcc,0xcc,0xcc,0xcc,0xcc,0xcc,0xcc,0xfb,0x3f,
            0x71,0x3d,0x0a,0xd7,0xa3,0x70,0x3d,0x0a,0xd7,0xa3,0xf8,0x3f,
            0x5a,0x64,0x3b,0xdf,0x4f,0x8d,0x97,0x6e,0x12,0x83,0xf5,0x3f,
            0xc3,0xd3,0x2c,0x65,0x19,0xe2,0x58,0x17,0xb7,0xd1,0xf1,0x3f,
            0xd0,0x0f,0x23,0x84,0x47,0x1b,0x47,0xac,0xc5,0xa7,0xee,0x3f,
            0x40,0xa6,0xb6,0x69,0x6c,0xaf,0x05,0xbd,0x37,0x86,0xeb,0x3f,
            0x33,0x3d,0xbc,0x42,0x7a,0xe5,0xd5,0x94,0xbf,0xd6,0xe7,0x3f,
            0xc2,0xfd,0xfd,0xce,0x61,0x84,0x11,0x77,0xcc,0xab,0xe4,0x3f,
            0x2f,0x4c,0x5b,0xe1,0x4d,0xc4,0xbe,0x94,0x95,0xe6,0xc9,0x3f,
            0x92,0xc4,0x53,0x3b,0x75,0x44,0xcd,0x14,0xbe,0x9a,0xaf,0x3f,
            0xde,0x67,0xba,0x94,0x39,0x45,0xad,0x1e,0xb1,0xcf,0x94,0x3f,
            0x24,0x23,0xc6,0xe2,0xbc,0xba,0x3b,0x31,0x61,0x8b,0x7a,0x3f,
            0x61,0x55,0x59,0xc1,0x7e,0xb1,0x53,0x7c,0x12,0xbb,0x5f,0x3f,
            0xd7,0xee,0x2f,0x8d,0x06,0xbe,0x92,0x85,0x15,0xfb,0x44,0x3f,
        ];

        // 00A3F97A __multtenpow12(ld, power, 1)
        private static void MultiplyTenPower(Span<byte> number, int power)
        {
            if (power == 0) return;
            ReadOnlySpan<byte> table = Positive;
            if (power < 0) { power = -power; table = Negative; }
            Span<byte> factor = stackalloc byte[12];
            for (int group = 0; power != 0; group++)
            {
                int last = power & 7;
                power >>= 3;
                if (last == 0) continue;
                table.Slice((group * 7 + last - 1) * 12, 12).CopyTo(factor);
                if (BinaryPrimitives.ReadUInt16LittleEndian(factor) > 0x7fff)
                    BinaryPrimitives.WriteUInt32LittleEndian(factor[2..], BinaryPrimitives.ReadUInt32LittleEndian(factor[2..]) - 1);
                Multiply(number, factor);
            }
        }

        // 00A3F75A __ld12mul
        private static void Multiply(Span<byte> x, ReadOnlySpan<byte> y)
        {
            ushort ex = BinaryPrimitives.ReadUInt16LittleEndian(x[10..]), ey = BinaryPrimitives.ReadUInt16LittleEndian(y[10..]);
            ushort sign = (ushort)((ex ^ ey) & 0x8000);
            ex &= 0x7fff; ey &= 0x7fff;
            ushort sum = (ushort)(ex + ey);
            if (ex >= 0x7fff || ey >= 0x7fff || sum > 0xbffd)
            {
                x[..12].Clear();
                BinaryPrimitives.WriteUInt32LittleEndian(x[8..], (sign != 0 ? 0x80000000u : 0) + 0x7fff8000);
                return;
            }
            if (sum <= 0x3fbf) { x[..12].Clear(); return; }
            if (ex == 0)
            {
                sum++;
                if ((BinaryPrimitives.ReadUInt32LittleEndian(x[8..]) & 0x7fffffff) == 0 &&
                    BinaryPrimitives.ReadUInt32LittleEndian(x[4..]) == 0 && BinaryPrimitives.ReadUInt32LittleEndian(x) == 0)
                { BinaryPrimitives.WriteUInt16LittleEndian(x[10..], 0); return; }
            }
            if (ey == 0)
            {
                sum++;
                if ((BinaryPrimitives.ReadUInt32LittleEndian(y[8..]) & 0x7fffffff) == 0 &&
                    BinaryPrimitives.ReadUInt32LittleEndian(y[4..]) == 0 && BinaryPrimitives.ReadUInt32LittleEndian(y) == 0)
                { x[..12].Clear(); return; }
            }
            Span<byte> t = stackalloc byte[14];
            t.Clear();
            for (int i = 0; i < 5; i++)
            {
                int poffs = i * 2, qoffs = 8, roffs = i * 2;
                for (int j = 5 - i; j > 0; j--, poffs += 2, qoffs -= 2)
                {
                    uint product = (uint)BinaryPrimitives.ReadUInt16LittleEndian(x[poffs..]) * BinaryPrimitives.ReadUInt16LittleEndian(y[qoffs..]);
                    uint r = BinaryPrimitives.ReadUInt32LittleEndian(t[roffs..]), total = unchecked(r + product);
                    BinaryPrimitives.WriteUInt32LittleEndian(t[roffs..], total);
                    if (total < r || total < product)
                        BinaryPrimitives.WriteUInt16LittleEndian(t[(roffs + 4)..], (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(t[(roffs + 4)..]) + 1));
                }
            }
            sum = unchecked((ushort)(sum + 0xc002));
            while ((short)sum > 0 && (t[11] & 0x80) == 0) { ShiftLeft(t); sum--; }
            if ((short)sum <= 0)
            {
                sum--;
                int sticky = 0;
                while ((short)sum < 0) { if ((t[0] & 1) != 0) sticky++; ShiftRight(t); sum++; }
                if (sticky != 0) t[0] |= 1;
            }
            if (BinaryPrimitives.ReadUInt16LittleEndian(t) > 0x8000 || (BinaryPrimitives.ReadUInt32LittleEndian(t) & 0x1ffff) == 0x18000)
            {
                if (BinaryPrimitives.ReadUInt32LittleEndian(t[2..]) == uint.MaxValue)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(t[2..], 0);
                    if (BinaryPrimitives.ReadUInt32LittleEndian(t[6..]) == uint.MaxValue)
                    {
                        BinaryPrimitives.WriteUInt32LittleEndian(t[6..], 0);
                        ushort top = BinaryPrimitives.ReadUInt16LittleEndian(t[10..]);
                        if (top == ushort.MaxValue) { BinaryPrimitives.WriteUInt16LittleEndian(t[10..], 0x8000); sum++; }
                        else BinaryPrimitives.WriteUInt16LittleEndian(t[10..], (ushort)(top + 1));
                    }
                    else BinaryPrimitives.WriteUInt32LittleEndian(t[6..], BinaryPrimitives.ReadUInt32LittleEndian(t[6..]) + 1);
                }
                else BinaryPrimitives.WriteUInt32LittleEndian(t[2..], BinaryPrimitives.ReadUInt32LittleEndian(t[2..]) + 1);
            }
            if (sum > 0x7ffe)
            {
                x[..12].Clear();
                BinaryPrimitives.WriteUInt32LittleEndian(x[8..], (sign != 0 ? 0x80000000u : 0) + 0x7fff8000);
                return;
            }
            t.Slice(2, 10).CopyTo(x);
            BinaryPrimitives.WriteUInt16LittleEndian(x[10..], (ushort)(sum | sign));
        }

        // 00A3F3A5 / 00A3F3D3 / 00A3F347
        private static void ShiftLeft(Span<byte> v)
        {
            uint a = BinaryPrimitives.ReadUInt32LittleEndian(v), b = BinaryPrimitives.ReadUInt32LittleEndian(v[4..]), c = BinaryPrimitives.ReadUInt32LittleEndian(v[8..]);
            BinaryPrimitives.WriteUInt32LittleEndian(v, a << 1);
            BinaryPrimitives.WriteUInt32LittleEndian(v[4..], b << 1 | a >> 31);
            BinaryPrimitives.WriteUInt32LittleEndian(v[8..], c << 1 | b >> 31);
        }
        private static void ShiftRight(Span<byte> v)
        {
            uint a = BinaryPrimitives.ReadUInt32LittleEndian(v), b = BinaryPrimitives.ReadUInt32LittleEndian(v[4..]), c = BinaryPrimitives.ReadUInt32LittleEndian(v[8..]);
            BinaryPrimitives.WriteUInt32LittleEndian(v, a >> 1 | b << 31);
            BinaryPrimitives.WriteUInt32LittleEndian(v[4..], b >> 1 | c << 31);
            BinaryPrimitives.WriteUInt32LittleEndian(v[8..], c >> 1);
        }
        private static void Add(Span<byte> x, ReadOnlySpan<byte> y)
        {
            ulong low = (ulong)BinaryPrimitives.ReadUInt32LittleEndian(x) + BinaryPrimitives.ReadUInt32LittleEndian(y);
            ulong middle = (ulong)BinaryPrimitives.ReadUInt32LittleEndian(x[4..]) + BinaryPrimitives.ReadUInt32LittleEndian(y[4..]) + (low >> 32);
            uint highValue = unchecked(BinaryPrimitives.ReadUInt32LittleEndian(x[8..]) + BinaryPrimitives.ReadUInt32LittleEndian(y[8..]) + (uint)(middle >> 32));
            BinaryPrimitives.WriteUInt32LittleEndian(x, (uint)low);
            BinaryPrimitives.WriteUInt32LittleEndian(x[4..], (uint)middle);
            BinaryPrimitives.WriteUInt32LittleEndian(x[8..], highValue);
        }
    }
}
