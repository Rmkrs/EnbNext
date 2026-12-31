using EnbNext.Net7.Protocol;
using Xunit;

namespace EnbNext.Net7.Tests;

public sealed class Net7RetailHashOrderTests
{
    // The traversal order as first written: every retain rebuilds sorted bucket chains from scratch.
    private static readonly uint[] Primes=[53,97,193,389,769,1543,3079,6151,12289,24593,49157,98317,196613,393241];
    private static (uint Count,uint[] Keys) Reference((uint Count,uint[] Keys) order,IEnumerable<uint> orderedKeys)
    {
        var incoming=orderedKeys.ToArray();var admitted=incoming.ToHashSet();uint count=order.Count;
        var buckets=new SortedDictionary<uint,List<uint>>();var retained=new HashSet<uint>();
        foreach(uint key in order.Keys)
            if(admitted.Contains(key))
            {
                if(!buckets.TryGetValue(key%count,out var chain))buckets[key%count]=chain=[];
                chain.Add(key);retained.Add(key);
            }
        foreach(uint key in incoming)
        {
            if(!retained.Add(key))continue;
            if(retained.Count>count)
            {
                uint next=Primes.First(p=>p>=retained.Count);
                var grown=new SortedDictionary<uint,List<uint>>();
                foreach(uint old in buckets.Values.SelectMany(c=>c))
                {
                    if(!grown.TryGetValue(old%next,out var chain))grown[old%next]=chain=[];
                    chain.Insert(0,old);
                }
                buckets=grown;count=next;
            }
            if(!buckets.TryGetValue(key%count,out var target))buckets[key%count]=target=[];
            target.Insert(0,key);
        }
        return (count,buckets.Values.SelectMany(c=>c).ToArray());
    }

    [Fact]
    public void InPlaceOrderAndRetainMatchTheReferenceThroughGrowthRemovalAndClear()
    {
        var random=new Random(7);
        var reference=(Count:193u,Keys:Array.Empty<uint>());
        var retained=Net7GalaxyMapOrder.Empty;
        var order=new Net7RetailHashOrder();
        var keys=new List<uint>();
        void Same()
        {
            keys.Clear();order.CopyKeysTo(keys);
            Assert.Equal(reference.Count,order.BucketCount);
            Assert.Equal(reference.Keys,keys);
            Assert.Equal(reference.Count,retained.BucketCount);
            Assert.Equal(reference.Keys,retained.Keys);
        }
        for(int step=0;step<1500;step++)
        {
            if(step==900){reference=Reference(reference,[]);retained=retained.Retain([]);order.Clear();Same();continue;}
            if(reference.Keys.Length>0 && random.Next(3)==0)
            {
                uint gone=reference.Keys[random.Next(reference.Keys.Length)];
                var rest=reference.Keys.Where(k=>k!=gone).ToArray();
                reference=Reference(reference,rest);retained=retained.Retain(rest);order.Remove(gone);
            }
            else
            {
                uint key=(uint)random.Next(5000);
                var more=reference.Keys.Append(key).ToArray();
                reference=Reference(reference,more);retained=retained.Retain(more);order.Add(key);
            }
            Same();
        }
        Assert.Same(retained,retained.Retain(retained.Keys.Reverse()));
        order.Reset();
        Assert.Equal(193u,order.BucketCount);
        Assert.Equal(0,order.Count);
    }
}
