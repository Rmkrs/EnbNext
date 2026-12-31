using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The list of the live handles that both test projects keep lies outside the GC heap.</summary>
public sealed class EnbHandleSetTests
{
    // Handles lie close together: eight bytes each, in blocks.
    private static nint Handle(int i) => unchecked((nint)0x1F0_0000_1000) + i * 8;

    [Theory]
    [InlineData(1, 40)]
    [InlineData(1, 5000)]
    [InlineData(4096, 300)]
    public void ItHoldsWhatIsInItAndNothingElse(int room, int numbers)
    {
        var random = new Random(289);
        var set = new EnbHandleSet(room);
        var expected = new HashSet<nint>();
        for (int i = 0; i < 60_000; i++)
        {
            nint handle = Handle(random.Next(numbers));
            if (random.Next(100) < (i / 10_000 % 2 == 0 ? 70 : 35)) Assert.Equal(expected.Add(handle), set.Add(handle));
            else Assert.Equal(expected.Remove(handle), set.Remove(handle));
            Assert.Equal(expected.Count, set.Count);
        }

        for (int i = 0; i < numbers; i++) Assert.Equal(expected.Contains(Handle(i)), set.Remove(Handle(i)));
        Assert.Equal(0, set.Count);
        set.Free();
    }

    [Fact]
    public void ItGrowsWithoutAByteOnTheGcHeap()
    {
        var set = new EnbHandleSet(1);
        nint next = 8;
        EnbAllocations.None(10, () =>
        {
            for (int i = 0; i < 10_000; i++) set.Add(next += 8);
        });
        for (nint handle = 16; handle <= next; handle += 8) Assert.True(set.Remove(handle));
        Assert.Equal(0, set.Count);
        set.Free();
    }
}
