namespace EnbNext.RetailRender.Tests;

// The last throws ported as retail behaves there.
public sealed class EnbRetailFaithfulRestThrowTests
{
    [Fact]
    public void TheDecalVectorResizedToZeroClearsAsItsVtableDoes()
    {
        // 0047E770(0) -> vt+0x0C 0047D0B0: active count 0, own block dropped, capacity 0; true.
        var vector = EnbNext.RetailMath.EnbHeapDynamicVector<System.Numerics.Vector3>.Empty;
        Assert.True(vector.Resize(3));
        vector.ActiveCount = 2;
        Assert.True(vector.Resize(0));
        Assert.Equal((0, 0, false), (vector.ActiveCount, vector.VectorMax, vector.IsAllocated));
        Assert.True(vector.All.IsEmpty);
    }

    [Fact]
    public void ANegativeResizeIsAFailedAllocation()
    {
        var vector = EnbNext.RetailMath.EnbHeapDynamicVector<System.Numerics.Vector3>.Empty;
        Assert.True(vector.Resize(2));
        Assert.False(vector.Resize(-1));
        Assert.Equal((2, true, true), (vector.VectorMax, vector.IsAllocated, vector.IsValid));
        vector.Destruct();

        var list = new EnbDynamicVectorClass<string>();
        Assert.True(list.Resize(4));
        list.ActiveCount = 3;
        Assert.False(list.Resize(-5));
        Assert.Equal((4, 3, true), (list.VectorMax, list.ActiveCount, list.IsValid));
    }

    [Fact]
    public void AColourIndexPastTheArraysReadsTheSourceWords()
    {
        // 009473F0(index): +0x4C + index * 4; 2..9 are the pass colour sources; 0 does nothing, else the null page faults.
        var material = new EnbMaterialDescription();
        material.MakeColourArrayUnique(2);
        material.MakeColourArrayUnique(9);
        material.DiffuseColorSource[1] = 1;
        Assert.Throws<NullReferenceException>(() => material.MakeColourArrayUnique(3));
    }

    [Theory]
    [InlineData(2f, double.PositiveInfinity, float.PositiveInfinity)]
    [InlineData(0.5f, double.PositiveInfinity, 0f)]
    [InlineData(2f, double.NegativeInfinity, 0f)]
    [InlineData(-0.5f, double.NegativeInfinity, float.PositiveInfinity)]
    [InlineData(float.PositiveInfinity, 2.0, float.PositiveInfinity)]
    [InlineData(float.PositiveInfinity, -2.0, 0f)]
    [InlineData(float.PositiveInfinity, 0.0, 1f)]
    [InlineData(float.NegativeInfinity, 3.0, float.NegativeInfinity)]
    [InlineData(float.NegativeInfinity, 2.0, float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity, -2.0, 0f)]
    [InlineData(0f, -1.0, float.PositiveInfinity)]
    [InlineData(-0f, -1.0, float.NegativeInfinity)]
    [InlineData(-0f, -2.0, float.PositiveInfinity)]
    public void PowTakesTheCrtSpecialCases(float x, double y, float expected)
        => Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(EnbX87.CrtPow(x, (float)y)));

    [Fact]
    public void PowGivesNaNAndTheIndefinite()
    {
        Assert.True(float.IsNaN(EnbX87.CrtPow(float.NaN, 0f)));
        Assert.True(float.IsNaN(EnbX87.CrtPow(2f, float.NaN)));
        // |x| 1 to an infinite power: the indefinite 00BD2368 (FFF8...), negative quiet NaN.
        Assert.Equal(unchecked((int)0xFFC00000), BitConverter.SingleToInt32Bits(EnbX87.CrtPow(1f, float.PositiveInfinity)));
        Assert.Equal(unchecked((int)0xFFC00000), BitConverter.SingleToInt32Bits(EnbX87.CrtPow(-1f, float.NegativeInfinity)));
        Assert.Equal(-0f, EnbX87.CrtPow(float.NegativeInfinity, -3f));
        Assert.True(float.IsNegative(EnbX87.CrtPow(float.NegativeInfinity, -3f)));
    }
}
