namespace EnbNext.RetailRender.Tests;

/// <summary>Only retail's behaviour, no invented failure. This class pins one row the inventory lists as already
/// retail's (class ok): HLodClass Get_Sub_Object 0098E050 past the end gives no object instead of a custom
/// throw.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRetailFaithfulInventoryDoc
{
    [Fact]
    public void GetSubObjectPastTheEndGivesNoObject()
    {
        var hlod = new EnbHLodClass("H", [new EnbMeshClass()], 1);
        Assert.Null(hlod.GetSubObject(1));
    }
}
