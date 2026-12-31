using System.Runtime.Intrinsics.X86;

namespace EnbNext.RetailRender;

/// <summary>The CPU feature bits 009D6240 sets (run by 009D75C0 at start): with CPUID present (00C1EC90) the EDX of leaf 1
/// to 00C1EC0C, then 00C1EC91 = bit 4 (TSC), 00C1EC94 = bit 15 (CMOV), 00C1EC95 = bit 23 (MMX), 00C1EC93 = bit 26 (SSE2),
/// 00C1EC92 = bit 25 (SSE). The extended leaf 0x80000001 read for the vendor 3 (00C1EC96 / 00C1EC97) has no reader in
/// the wall and is not ported. Without CPUID (not x86) every bit stays 0, as retail's zeroed statics.</summary>
public static class EnbCpuDetect
{
    /// <summary>00C1EC0C: CPUID leaf 1 EDX.</summary>
    public static readonly uint FeatureEdx = X86Base.IsSupported ? (uint)X86Base.CpuId(1, 0).Edx : 0u;
    /// <summary>00C1EC91.</summary>
    public static readonly bool HasTsc = (FeatureEdx >> 4 & 1) != 0;
    /// <summary>00C1EC94: read by 00490070 (EnbPointGroupClass.ClampColour), 0048C590, 0067EA70, 006B7230, 006D80A0 and
    /// 009D64B0.</summary>
    public static readonly bool HasCmov = (FeatureEdx >> 15 & 1) != 0;
    /// <summary>00C1EC95.</summary>
    public static readonly bool HasMmx = (FeatureEdx >> 23 & 1) != 0;
    /// <summary>00C1EC92.</summary>
    public static readonly bool HasSse = (FeatureEdx >> 25 & 1) != 0;
    /// <summary>00C1EC93.</summary>
    public static readonly bool HasSse2 = (FeatureEdx >> 26 & 1) != 0;
}
