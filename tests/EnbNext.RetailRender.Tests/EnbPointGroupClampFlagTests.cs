using System.Runtime.Intrinsics.X86;

namespace EnbNext.RetailRender.Tests;

/// <summary>00C1EC94, set by the CPU feature read 009D6240.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbPointGroupClampFlagTests
{
    [Fact]
    public void TheFlagIsCpuidLeafOneEdxBit15()
    {
        uint edx = X86Base.IsSupported ? (uint)X86Base.CpuId(1, 0).Edx : 0u;
        Assert.Equal(edx, EnbCpuDetect.FeatureEdx);
        Assert.Equal((edx & 0x8000) != 0, EnbCpuDetect.HasCmov);
        Assert.Equal((edx & 0x10) != 0, EnbCpuDetect.HasTsc);
        Assert.Equal((edx & 0x800000) != 0, EnbCpuDetect.HasMmx);
        Assert.Equal((edx & 0x2000000) != 0, EnbCpuDetect.HasSse);
        Assert.Equal((edx & 0x4000000) != 0, EnbCpuDetect.HasSse2);
    }

    [Fact]
    public void TheClampFollowsTheFlag()
    {
        Assert.Equal(EnbCpuDetect.HasCmov, EnbPointGroupClass.ClampByBits);
    }
}
