namespace EnbNext.RetailRender.Tests;

/// <summary>This class pins the rule most rows port to: a DynamicVectorClass (add 0091F2F0) grows by its step of
/// 10, not by doubling, and a deleted entry's slot keeps its old value past the count.</summary>
public sealed class EnbContainerInventoryDoc
{
    [Fact]
    public void VectorGrowsByItsStepAndKeepsTheStaleSlot()
    {
        var vector = new EnbDynamicVectorClass<int>();
        Assert.Equal(0, vector.VectorMax);
        for (int i = 0; i < 21; i++) Assert.True(vector.Add(i));
        Assert.Equal(30, vector.VectorMax);
        vector.DeleteValue(5);
        Assert.Equal(20, vector.Count);
        Assert.Equal(20, vector[19]);
        Assert.Equal(20, vector[20]);
    }
}
