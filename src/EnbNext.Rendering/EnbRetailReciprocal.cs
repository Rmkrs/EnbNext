using NativeReal = EnbNext.Rendering.EnbRetailLineArithmetic.Register;

namespace EnbNext.Rendering;

/// <summary>The reciprocal of a square root as the client's math library has it.</summary>
internal static class EnbRetailReciprocal
{
    //00405F1A ->00447C40. Three Newton steps with the native seed and
    // bitwise half argument; no platform sqrt or tuned approximation.
    internal static NativeReal ReciprocalSquareRoot(float square)
    {
        uint bits = BitConverter.SingleToUInt32Bits(square);
        NativeReal half = BitConverter.UInt32BitsToSingle(unchecked(bits - 0x800000));
        NativeReal value = BitConverter.UInt32BitsToSingle(unchecked(0xBE6EB508u - bits) >> 1);
        //DC CB/CA multiply ST3/ST2 by ST0 rather than replacing ST0;
        // preserve that optimized Newton expression's operand order.
        NativeReal squared = value * value * half;
        NativeReal first = 1.5 - squared;
        NativeReal corrected = squared * first * first;
        NativeReal second = 1.5 - corrected;
        return value * first * second * (1.5 - corrected * second * second);
    }
}
