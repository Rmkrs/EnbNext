using System.Numerics;

namespace EnbNext.Assets;

/// <summary>Current client 00490150 / 004902D0 / 004904B0. Despite the old
/// decompiler names these are HSV, not HSL. Texture and particle colors are
/// adjusted before interpolation, rather than tinting the final fragment.</summary>
public static class EnbCurrentRetailHsvRuntime
{

    public static Vector3 ShiftRgb(Vector3 rgb, Vector3 shift)
    {
        //004904C5/E5: only an ordered greater comparison selects the left
        //maximum.004904FF/517: less or unordered selects the left minimum.
        float maximum = rgb.X > rgb.Y ? rgb.X : rgb.Y;
        maximum = maximum > rgb.Z ? maximum : rgb.Z;
        float minimum = LessOrUnordered(rgb.X, rgb.Y) ? rgb.X : rgb.Y;
        minimum = LessOrUnordered(minimum, rgb.Z) ? minimum : rgb.Z;
        float delta = maximum - minimum;
        float saturation = EqualOrUnordered(maximum, 0) ? 0 : delta / maximum;
        float value = ClampNative(maximum + shift.Z);
        float hue = -1;
        //00490531/54: unordered equality takes the same sentinel branch as
        //achromatic input. Hue/S shifts are applied only by004905FD.
        if (!EqualOrUnordered(saturation, 0))
        {
            hue = EqualOrUnordered(maximum, rgb.X) ? (rgb.Y - rgb.Z) / delta :
                EqualOrUnordered(maximum, rgb.Y) ? (rgb.Z - rgb.X) / delta + 2 : (rgb.X - rgb.Y) / delta + 4;
            hue *= 60;
            if (LessOrUnordered(hue, 0)) hue += 360;
            if (!LessOrUnordered(hue, 0))
            {
                hue += shift.X;
                saturation += shift.Y;
            }
        }
        if (LessOrUnordered(hue, 0)) hue += 360;
        if (hue > 360) hue -= 360;
        saturation = ClampNative(saturation);
        if (EqualOrUnordered(saturation, 0)) return new(value);
        if (EqualOrUnordered(hue, 360)) hue = 0;
        float sector = hue * (1f / 60f);
        //00A264EC returns a signed64-bit integer; the switch consumes EAX.
        //Masked x87 invalid conversion yields8000000000000000, whose low
        //word is zero. A direct float->int conversion has different behavior.
        double integral = Math.Floor((double)sector);
        long converted = integral < -9223372036854775808d || integral >= 9223372036854775808d
            ? long.MinValue : (long)integral;
        int whole = unchecked((int)converted);
        float fraction = sector - whole;
        float p = (1 - saturation) * value;
        float q = (1 - fraction * saturation) * value;
        float t = (1 - (1 - fraction) * saturation) * value;
        return whole switch
        {
            0 => new(value, t, p), 1 => new(q, value, p), 2 => new(p, value, t),
            3 => new(p, q, value), 4 => new(t, p, value), 5 => new(value, p, q),
            // 004904B0's default switch arm leaves the input RGB unchanged.
            // A float just below 360 can round to sector 6 after multiplication.
            _ => rgb
        };
    }

    /// <summary>One shift applied to many RGB565 words, as in a texture's block endpoints: each distinct word is
    /// shifted once and its result reused, which gives exactly what shifting every word gives.</summary>
    // Its tables are native, taken for the conversion and freed when it ends; an inactive shift takes none.
    internal readonly unsafe ref struct Rgb565Shift
    {
        private readonly Vector3 _shift;
        private readonly ushort* _shifted;
        private readonly ulong* _known;
        internal Rgb565Shift(Vector3 shift,bool active=true)
        {
            _shift = shift;
            if (!active) return;
            _shifted = (ushort*)System.Runtime.InteropServices.NativeMemory.Alloc(65536, sizeof(ushort));
            _known = (ulong*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(1024, sizeof(ulong));
        }
        internal ushort Apply(ushort packed)
        {
            ref ulong known = ref _known[packed >> 6];
            ulong bit = 1UL << (packed & 63);
            if ((known & bit) != 0) return _shifted[packed];
            ushort shifted = ShiftRgb565(packed, _shift);
            _shifted[packed] = shifted;
            known |= bit;
            return shifted;
        }
        public void Dispose()
        {
            System.Runtime.InteropServices.NativeMemory.Free(_shifted);
            System.Runtime.InteropServices.NativeMemory.Free(_known);
        }
    }

    internal static ushort ShiftRgb565(ushort packed, Vector3 shift)
    {
        // Native expands with zero low bits, not bit replication.
        var rgb = new Vector3((packed & 0xf800) >> 8, (packed & 0x7e0) >> 3, (packed & 31) << 3) * (1f / 255f);
        var changed = ShiftRgb(rgb, shift);
        //009A0E97..009A0F0E selects RC truncate before the PC24 FMUL,
        //FISTP dword and unmasked RGB word OR. The565 consumer extracts
        //bytes from that combined word, including overflow/negative bits.
        int packedRgb = TruncateColorByte(changed.X) << 16 |
            TruncateColorByte(changed.Y) << 8 | TruncateColorByte(changed.Z);
        return (ushort)(((packedRgb >> 16 & 248) << 8) |
            ((packedRgb >> 8 & 252) << 3) | ((packedRgb & 255) >> 3));
    }

    private static int TruncateColorByte(float value)
    {
        double exact = (double)value * 255;
        float product = (float)exact;
        if (product > 0 && product > exact) product = MathF.BitDecrement(product);
        else if (product < 0 && product < exact) product = MathF.BitIncrement(product);
        return !float.IsFinite(product) || product < -2147483648d || product >= 2147483648d
            ? int.MinValue : (int)product;
    }

    private static bool LessOrUnordered(float left, float right)
        => left < right || float.IsNaN(left) || float.IsNaN(right);
    private static bool EqualOrUnordered(float left, float right)
        => left == right || float.IsNaN(left) || float.IsNaN(right);
    private static float ClampNative(float value)
        => LessOrUnordered(value, 0) ? 0 : value > 1 ? 1 : value;
    //009A0D67..D97 tests x87 C3, so NaN compares equal to zero for
    //this gate. Infinity still requests recoloring.
    internal static bool ChangesDdsColor(Vector3 shift)
        => !EqualOrUnordered(shift.X, 0) || !EqualOrUnordered(shift.Y, 0) || !EqualOrUnordered(shift.Z, 0);
}
