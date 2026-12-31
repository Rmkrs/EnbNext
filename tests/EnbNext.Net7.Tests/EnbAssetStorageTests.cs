using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbAssetStorageTests
{
    [Fact]
    public void AssetArraysFromAFewKilobytesStartInTheOldGeneration()
    {
        var large = EnbAssetStorage.Array<EnbColor32>(4096);
        var small = EnbAssetStorage.Array<EnbColor32>(16);
        // The pinned object heap is part of the oldest generation: young collections neither mark nor move it.
        Assert.Equal(GC.MaxGeneration, GC.GetGeneration(large));
        Assert.Equal(16, small.Length);
        Assert.All(large, pixel => Assert.Equal(default, pixel));
        Assert.Equal(4096, large.Length);
    }
}
