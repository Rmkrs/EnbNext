using System.Numerics;
using EnbNext;

namespace EnbNext.Net7.Tests;

public sealed class EnbPortableBitsTests
{
    private static IEnumerable<ulong> Inputs()
    {
        yield return 0;yield return 1;yield return ulong.MaxValue;
        for(int bit=0;bit<64;bit++)
        {
            ulong p=1UL<<bit;
            yield return p;yield return p-1;yield return p+1;yield return p|(p>>1);yield return ~p;
        }
        var random=new Random(7);
        for(int i=0;i<200_000;i++)yield return (ulong)random.NextInt64()^((ulong)random.Next()<<40);
    }

    [Fact]
    public void Matches_bit_operations_for_every_input()
    {
        foreach(ulong value in Inputs())
        {
            uint low=(uint)value;
            Assert.Equal(BitOperations.Log2(value),EnbPortableBits.Log2(value));
            Assert.Equal(BitOperations.Log2(low),EnbPortableBits.Log2(low));
            Assert.Equal(BitOperations.LeadingZeroCount(value),EnbPortableBits.LeadingZeroCount(value));
            Assert.Equal(BitOperations.LeadingZeroCount(low),EnbPortableBits.LeadingZeroCount(low));
            Assert.Equal(BitOperations.TrailingZeroCount(value),EnbPortableBits.TrailingZeroCount(value));
            Assert.Equal(BitOperations.TrailingZeroCount(low),EnbPortableBits.TrailingZeroCount(low));
            Assert.Equal(BitOperations.TrailingZeroCount((int)low),EnbPortableBits.TrailingZeroCount((int)low));
            Assert.Equal(BitOperations.RoundUpToPowerOf2(low),EnbPortableBits.RoundUpToPowerOf2(low));
            Assert.Equal(BitOperations.PopCount(low),EnbPortableBits.PopCount(low));
        }
    }
}
