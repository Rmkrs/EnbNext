using System.Buffers.Binary;
using EnbNext.Net7.Protocol;

namespace EnbNext.Net7.Tests;

public sealed class Net7GalaxyMapLocationTests
{
    public const string Captured = "040000001F000000BBA301005369726975730053776F6F70696E67204561676C65000077010000";

    [Fact]
    public void SmallerLocationCountKeepsHigherSlots()
    {
        var map = new Net7GalaxyMapData([], [new(0, 999, "", [], [], 0, 0)],
            [new(6, 7, 4120, 0, "", 6, []), new(6, 9, 4515, 0, "", 6, [])],
            [new(8, 4120, 4515), new(20, 4120, 4515)]);
        // 008365C0 raw 00836604/00836606: a smaller count is stored, AllData is not shrunk.
        var resized = Net7GalaxyMapUpdates.ResizeAllData(map, 8);
        Assert.Equal(8u, resized.RecordCount);
        Assert.Equal(Net7GalaxyMapUpdates.ResizeAllData(map, 30).AllData!.Keys.Order().ToArray(), resized.AllData!.Keys.Order().ToArray());
        Assert.Contains(20u, resized.AllData!.Keys);
        Assert.Equal(map.Gates, resized.Gates);
        Assert.Equal(resized.AllData!.Keys.Order().ToArray(), Net7GalaxyMapUpdates.ResizeAllData(resized, 21).AllData!.Keys.Order().ToArray());
        // A later 00836B70 removal of a slot above the count still finds its owner.
        byte[] remove = new byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(remove, 2);
        BinaryPrimitives.WriteUInt32LittleEndian(remove.AsSpan(4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(remove.AsSpan(8), 20);
        Assert.Single(Net7GalaxyMapUpdates.Apply(resized, remove).Gates);
    }
}
