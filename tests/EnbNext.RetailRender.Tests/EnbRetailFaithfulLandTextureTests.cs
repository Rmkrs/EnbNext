namespace EnbNext.RetailRender.Tests;

/// <summary>One row of each class of section 1f.</summary>
public sealed class EnbRetailFaithfulLandTextureTests
{
    [Fact]
    public void III_0091B310_AShortPackageNameFaultsInTheCopy()
        => Assert.Throws<ArgumentOutOfRangeException>(() => EnbThumbnailManager.CheckPackage("ab", false));

    [Fact]
    public void IUnset_0099C510_AFormatWithoutAnUnpackPacksTheZeroSlot()
    {
        var src = Enumerable.Repeat((byte)0xAA, 2 * 2 * 4).ToArray();
        var dst = Enumerable.Repeat((byte)0x55, 2 * 2 * 4).ToArray();
        // Format 0xB has no unpack (jump table 9A033C, JA past 0xD): the slot keeps what nothing in the call wrote, 0.
        EnbTextureLoadTask.ConvertSurfacePixels(dst, 2, 2, 8, 2, src, 2, 2, 8, 0xB, null, 0, true, new float[3]);
        Assert.Equal([0, 0, 0, 0], dst.AsSpan(0, 4).ToArray());
    }

    [Fact]
    public void III_0046C6E0_ALandWithoutAHeightFieldFaultsInTheCast()
    {
        var test = default(EnbOBBoxCollisionTest);
        Assert.Throws<NullReferenceException>(() => new EnbLandClass().CastOBBox(ref test));
    }
}
