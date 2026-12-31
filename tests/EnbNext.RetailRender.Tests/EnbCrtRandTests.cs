using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbCrtRandTests
{
    [Fact]
    public void ANewInstanceGivesTheMsvcSequenceForSeedOne()
    {
        var rand = new EnbCrtRand();
        Assert.Equal(1u, rand.State);
        Assert.Equal([41, 18467, 6334, 26500, 19169], Enumerable.Range(0, 5).Select(_ => rand.Next()).ToArray());
    }

    [Fact]
    public void OneCallAdvancesTheState()
    {
        var rand = new EnbCrtRand();
        rand.Next();
        Assert.Equal(0x343FDu + 0x269EC3u, rand.State);
    }

    [Fact]
    public void CallersOfSharedInterleaveOnOneSequence()
    {
        var saved = EnbCrtRand.Shared;
        try
        {
            EnbCrtRand.Shared = new EnbCrtRand();
            var first = EnbCrtRand.Shared;
            int a = first.Next();
            int b = EnbCrtRand.Shared.Next();
            int c = first.Next();
            Assert.Equal([41, 18467, 6334], new[] { a, b, c });
        }
        finally
        {
            EnbCrtRand.Shared = saved;
        }
    }
}
