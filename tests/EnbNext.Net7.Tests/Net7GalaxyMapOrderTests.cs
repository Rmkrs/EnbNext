using EnbNext.Net7.Protocol;
using Xunit;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

public sealed class Net7GalaxyMapOrderTests
{
    [Fact]
    public void SourcePrependAndViewPrependHaveDifferentCollisionOrder()
    {
        var source=Net7GalaxyMapOrder.Empty.Retain([0,193,386,1]);
        Assert.Equal(new uint[]{386,193,0,1},source.Keys);
        Assert.Equal(new uint[]{0,193,386,1},Net7GalaxyMapOrder.Empty.Retain(source.Keys).Keys);
        var removed=source.Retain([0,386,1]);
        Assert.Equal(new uint[]{386,0,1},removed.Keys);
        Assert.Equal(new uint[]{193,386,0,1},removed.Retain([0,386,1,193]).Keys);
    }

    [Fact]
    public void GrowthMovesOldHeadsAndRemovalDoesNotShrinkBuckets()
    {
        uint[] keys=[0,389,..Enumerable.Range(1,192).Select(i=>(uint)i)];
        var grown=Net7GalaxyMapOrder.Empty.Retain(keys);
        Assert.Equal(389u,grown.BucketCount);
        Assert.Equal(new uint[]{389,0},grown.Keys.Take(2));
        var reduced=grown.Retain([0,389]);
        Assert.Equal(389u,reduced.BucketCount);
        Assert.Equal(new uint[]{389,0},reduced.Keys);
    }

    // Records read in place give the order their keys give, and the same membership in any order keeps the same
    // table without allocating.
    [Fact]
    public void RecordKeysRetainLikeTheirKeysAndAnUnchangedMembershipAllocatesNothing()
    {
        (uint Hash,string Name)[] records=[(386,"c"),(0,"a"),(193,"b"),(1,"d")];
        var order=Net7GalaxyMapOrder.Empty.Retain(records,static r=>r.Hash);
        Assert.Equal(Net7GalaxyMapOrder.Empty.Retain([386,0,193,1]).Keys,order.Keys);
        (uint Hash,string Name)[] reordered=[records[3],records[1],records[0],records[2]];
        Func<(uint Hash,string Name),uint> hash=static r=>r.Hash;
        Assert.Same(order,order.Retain(reordered,hash));
        EnbAllocations.None(64, () => Assert.Same(order,order.Retain(reordered,hash)));
    }

    // A changed membership is rebuilt in the thread's kept table: what it makes is the published order alone.
    [Fact]
    public void ChangedMembershipMakesOnlyThePublishedOrder()
    {
        uint[] first=[386,0,193,1],second=[386,0,5,1];
        Func<uint,uint> key=static k=>k;
        var order=Net7GalaxyMapOrder.Empty.Retain(first,key);
        for(int i=0;i<4;i++)order=order.Retain(i%2==0?second:first,key);
        Assert.Equal(Net7GalaxyMapOrder.Empty.Retain(first).Retain(second).Retain(first).Keys,order.Retain(second,key).Retain(first,key).Keys);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<64;i++)order=order.Retain(i%2==0?second:first,key);
        long made=GC.GetAllocatedBytesForCurrentThread()-before;
        // The order object each time; its keys are native.
        Assert.InRange(made,64*24,64*48);
    }
}
