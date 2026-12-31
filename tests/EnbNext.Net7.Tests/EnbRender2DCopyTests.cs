using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The Render2D copy 00975230 (its new description 009461A0 is never sized, so the remap 00952080's per-vertex
/// arrays are AllocateMemory(0) blocks), the marker's Clone 006B8870 on it, and the bar's FSIN of the constant pi (the
/// x87 result).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRender2DCopyTests
{

    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 7)]
    [InlineData(8, 11)]
    [InlineData(0x1FE, 0x1FF)]
    [InlineData(0x1FF, 0x1FF)]
    public void TheBlockHoldsTheAllocatorSlotsEntries(int length, int capacity)
        => Assert.Equal(capacity, EnbRefPointerArray.BlockEntryCapacity(length));

    [Fact]
    public void AStorePastTheBlockKeepsItsReferenceAndAStoreInTheSlackReadsBack()
    {
        var vmat = new EnbVertexMaterialClass();
        var array = new EnbRefPointerArray<EnbVertexMaterialClass>(0);
        array.StoreInBlock(2, vmat);
        Assert.Same(vmat, array.PeekInBlock(2));
        Assert.Equal(2, vmat.RefCount);
        array.StoreInBlock(3, vmat);
        Assert.Null(array.PeekInBlock(3));
        Assert.Equal(3, vmat.RefCount);
        array.StoreInBlock(2, null);
        Assert.Equal(2, vmat.RefCount);
    }
}
