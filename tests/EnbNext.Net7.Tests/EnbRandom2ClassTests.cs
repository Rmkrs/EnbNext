using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Random2Class 009D0080 / 009D0180 in the wall and the game's 00BDADC8 instance.</summary>
public sealed class EnbRandom2ClassTests
{
    [Fact]
    public void TheConstructorFillsTheTableWithRandom3Words()
    {
        var r = new EnbRandom2Class(0x1234);
        Assert.Equal(0, r.Index1);
        Assert.Equal(0x67, r.Index2);
        for (int i = 0; i < EnbRandom2Class.TableLength; i++)
            Assert.Equal(new EnbRandom3Class(0x1234, i).Next(), r.Table[i]);
    }

    [Fact]
    public void PicksAreTheSequenceOfASecondReadingOfTheRaw()
    {
        // The sums are those of a generator that was written apart from this one, from the same raw (its keys taken from 00BC7784), for every
        // shape of a range: with its ends the other way round and the full range too. It went with the client before the port.
        (int, int)[] ranges = [(0, 1), (0, 7), (5, -3), (0, 249), (-100, 100), (int.MinValue, int.MaxValue), (3, 3), (0, 1000000)];
        foreach (var (seed, wanted) in new (uint, ulong)[] { (0, 6279382193143877224), (1, 7792947017010081266), (0xDEADBEEF, 16097383106269572396) })
        {
            var walled = new EnbRandom2Class(unchecked((int)seed));
            ulong sum = 14695981039346656037;
            for (int n = 0; n < 2000; n++)
            {
                var (a, b) = ranges[n % ranges.Length];
                sum = unchecked((sum ^ (uint)walled.Pick(a, b)) * 1099511628211);
            }
            Assert.Equal(wanted, sum);
        }
    }

    [Fact]
    public void IndicesWrapAt250AndEqualBoundsOrTheFullRangeDrawNothing()
    {
        var r = new EnbRandom2Class(0);
        Assert.Equal(9, r.Pick(9, 9));
        Assert.Equal(0, r.Index1);
        int draws = 0;
        Assert.Equal(int.MinValue, r.Pick(int.MinValue, int.MaxValue));
        Assert.Equal(0, r.Index1);
        while (r.Index1 != 249) { r.Pick(0, int.MaxValue); draws++; }
        Assert.Equal(249, draws);
        Assert.Equal((0x67 + 249) % 250, r.Index2);
        r.Pick(0, int.MaxValue);
        Assert.Equal(0, r.Index1);
    }

    [Fact]
    public void TheGameInstanceIsSeededWithZero()
    {
        var fresh = new EnbRandom2Class(0);
        for (int i = 0; i < EnbRandom2Class.TableLength; i++)
            Assert.Equal(new EnbRandom3Class(0, i).Next(), fresh.Table[i]);
        Assert.NotNull(EnbGameRandom.Bdadc8);
    }
}
