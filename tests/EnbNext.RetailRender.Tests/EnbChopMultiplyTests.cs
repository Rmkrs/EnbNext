using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The colour packs multiply under FLDCW 0xC00: the product is cut toward zero at 24 bits.</summary>
public sealed class EnbChopMultiplyTests
{
    private static readonly float Above1 = BitConverter.Int32BitsToSingle(0x3F810101);

    [Fact]
    public void TheProductIsCutTowardZero()
    {
        Assert.Equal(256.99998f, EnbX87.MulChop(Above1, 255f));
        Assert.Equal(-256.99998f, EnbX87.MulChop(-Above1, 255f));
        Assert.Equal(127.5f, EnbX87.MulChop(0.5f, 255f));
        Assert.Equal(0f, EnbX87.MulChop(0f, 255f));
    }

    [Fact]
    public void TheBoxPackUsesTheCutProduct()
    {
        // 256 in the red byte carries into the alpha byte as retail's OR does.
        Assert.Equal(0xFF000000u, EnbBoxRenderObjClass.PackColour(new Vector3(Above1, 0f, 0f), 1f));
    }
}
