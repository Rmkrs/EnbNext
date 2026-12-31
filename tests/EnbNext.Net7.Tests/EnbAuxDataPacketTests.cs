using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets with the data of an object, of the player and of a kind of item do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataPacketTests : EnbEffectPacketTestBase, IDisposable
{
    public EnbAuxDataPacketTests() => Client.LocalPlayer.Initialize(1);

    void IDisposable.Dispose()
    {
        Client.LocalPlayer.Destroy();
        Dispose();
    }

    // The first time in a tree, and its number.
    private static int TimeOf(EnbAuxDataObject* tree, out EnbAuxDataTime* time)
    {
        var lookup = EnbAuxDataLookup.Of(tree);
        for (int i = 0; i < lookup->PropertyCount; i++)
        {
            time = EnbAuxDataTime.From(lookup->Resolve(i));
            if (time != null) return i;
        }
        throw new InvalidOperationException("no time");
    }

    private static EnbPacketTestFrame Time(int id, int index, int time) => new EnbPacketTestFrame().Int(id).Short(21).Byte(0).Int(1, index, time, 0, 0);

    [Fact]
    public void TheDataGoToTheTreeOfTheObjectOrToThePlayers()
    {
        var obj = Add(5);
        int own = TimeOf(Client.LocalPlayer.Player, out var players), index = TimeOf(obj.AuxDataTree, out var objects);
        Run(0x1B, Time(5, index, 5000));
        Assert.Equal((4600L, 0L), (objects->Value, players->Value));       // the server is 400 ahead
        Run(0x1B, Time(0, own, 7000));
        Assert.Equal((4600L, 6600L), (objects->Value, players->Value));
        Run(0x1B, Time(77, index, 9000));
        Assert.Equal((4600L, 6600L), (objects->Value, players->Value));
        Assert.Empty(Lines);
        Assert.Equal(400, Client.ServerTimeOffset);
    }

    [Fact]
    public void ThePlayersVariablesAreOneTree()
    {
        static EnbPacketTestFrame Valid(int id) => new EnbPacketTestFrame().Int(id).Short(17).Byte(0).Int(0, 1, 1, 0);
        var status = EnbAuxDataLookup.Of(Client.LocalPlayer.PlayerVar)->Resolve(1);
        var players = EnbAuxDataLookup.Of(Client.LocalPlayer.Player)->Resolve(1);
        Assert.Equal((0u, 0u), (status->State, players->State));
        Run(0x1C, Valid(1));
        Run(0x1C, Valid(-1));
        Assert.Equal([0, 0], Lines);
        Assert.Equal((0u, 0u), (status->State, players->State));
        Run(0x1C, Valid(0));
        Assert.Equal((2u, 0u), (status->State, players->State));
        Run(0x1C, new EnbPacketTestFrame().Int(0).Short(17).Byte(0).Int(0, 0, 1, 1));       // not valid any more: to the last byte
        Assert.Equal((0u, 0u), (status->State, players->State));
        Assert.Equal(2, Lines.Count);
    }

    /// <summary>A property number that is not there, in each of the three lists (4A8FD0): reported (0x43), the packet ends there and what was before it stays.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    [InlineData(100000)]
    public void ANumberThatIsNotThereEndsThePacket(int wrong)
    {
        int own = TimeOf(Client.LocalPlayer.Player, out var time);
        var status = EnbAuxDataLookup.Of(Client.LocalPlayer.PlayerVar)->Resolve(1);
        Run(0x1B, new EnbPacketTestFrame().Int(0).Short(25).Byte(0).Int(3, own, 7000, wrong, own, 8000));
        Assert.Equal(6600L, time->Value);                        // the first one stays, the one behind it is not read
        Assert.Equal([0x43], Lines);
        Lines.Clear();
        Run(0x1C, new EnbPacketTestFrame().Int(0).Short(25).Byte(0).Int(0, 3, 1, wrong, 1, 0));
        Assert.Equal(2u, status->State);
        Assert.Equal([0x43], Lines);
        Lines.Clear();
        Run(0x1C, new EnbPacketTestFrame().Int(0).Short(25).Byte(0).Int(0, 0, 3, wrong, 1, 1));
        Assert.Equal(2u, status->State);
        Assert.Equal([0x43], Lines);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 100; i++) Run(0x1B, new EnbPacketTestFrame().Int(0).Short(25).Byte(0).Int(3, own, 7000, wrong, own, 8000));
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    /// <summary>The server says 6 bytes more than there are when a ship's engines start or stop (the 6 are those in front of the data).</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(20000)]
    public void AShipsEnginesAreReadThoughThePacketSaysMoreThanItHas(int more)
    {
        var obj = Add(5);
        const int id = EnbAuxDataTestData.EngineThrustState;
        byte[] data = Convert.FromHexString("01020000000000040003000000");     // the short form, as the server sends it: the 3 for this one value
        Assert.Equal(1, data[0]);
        var state = EnbAuxDataValue<int>.From(EnbAuxDataLookup.Of(obj.AuxDataTree)->Resolve(id));
        Assert.Equal((0u, true), (state->Property.State, state->Value != 3));
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        Run(0x1B, new EnbPacketTestFrame().Int(5).Short((short)(data.Length + more)).Byte(data));
        Assert.Equal((2u, 3), (state->Property.State, state->Value));
        Assert.Empty(Lines);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    [Fact]
    public void WithoutATreeOrDataNothingChanges()
    {
        Run(0x1B, new EnbPacketTestFrame().Int(0).Short(0));
        Assert.Equal([0x2A], Lines);                    // the buffer's own report
        Client.LocalPlayer.Destroy();
        Run(0x1B, Time(0, 1, 7000));
        Run(0x1C, Time(0, 1, 7000));
        Assert.Single(Lines);
    }

    private static EnbPacketTestFrame Item(uint id, string name = "Laser", int type = 4, short icon = -1) => new EnbPacketTestFrame().Net((int)id).Int(2, 3, type).Byte(0).Int(0, 0)
        .NetShort(41, icon, 43).Net(51, 52, 53).Int(54).Shared(name).Shared("Text").Shared("Maker");

    [Fact]
    public void TheFirstPacketOfAnItemMakesIt()
    {
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int count = Client.Items.Count;
        Run(0x25, Item(1001));
        var item = Client.FindItem(1001)!;
        Assert.Equal((1001u, 2, 3, 4), (item.Id00, item.Category04, item.Subcategory08, item.ItemType0C));
        Assert.Equal((41, 43, 51, 52, 53, 54), (item.GameBasset44, item.TechLevel48, item.Cost4C, item.MaxStack50, item.EffectUsage54, item.Flags58));
        Assert.Equal(("Laser", "Text", "Maker", 1), (item.Name14.ToString(), item.Text24.ToString(), item.Text34.ToString(), item.Info5C->Counted.RefCount));
        Assert.Null(item.Icon10);
        Run(0x25, Item(1001 + 0x101, "Other"));         // the same bucket
        Assert.Equal((count + 2, "Other"), (Client.Items.Count, Client.FindItem(1001 + 0x101)!.Name14.ToString()));
        Assert.Empty(Lines);

        Run(0x25, Item(1001));
        Assert.Empty(Lines);
        Run(0x25, Item(1001, "Laser2", 5));
        Assert.Equal([0x4D2, 0x4D3], Lines);
        Run(0x25, Item(1001, "Lase"));
        Run(0x25, Item(1001, type: 5));
        Assert.Equal([0x4D2, 0x4D3, 0x4D3, 0x4D2], Lines);
        Assert.Same(item, Client.FindItem(1001));
        Assert.Equal((count + 2, 4, "Laser"), (Client.Items.Count, item.ItemType0C, item.Name14.ToString()));
        Client.DeleteItems();
        Assert.True(EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() <= before);       // the "Null Item" has gone too
    }

    [Fact]
    public void TheIconIsTheSecondNumber()
    {
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[BASE-41]\nIcon=wrong.tga\n");
        try
        {
            Run(0x25, Item(7, icon: 40));                // 41 is the asset of the item in space
            Assert.Null(Client.FindItem(7)!.Icon10);
        }
        finally { EnbItemsTestWorld.ForgetBasset(); }
    }

    [Fact]
    public void ThePacketsMakeNothingOnTheHeapOfTheCollector()
    {
        var obj = Add(5);
        int index = TimeOf(obj.AuxDataTree, out _);
        EnbAuxDataLookup.Of(Client.LocalPlayer.PlayerVar);
        Run(0x25, Item(1001));
        EnbPacketTestFrame[] bodies = [Time(5, index, 5000), new EnbPacketTestFrame().Int(0).Short(13).Byte(0).Int(0, 0, 0), Item(1001)];
        short[] opcodes = [0x1B, 0x1C, 0x25];
        void All()
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                var packet = bodies[i].Make(opcodes[i]);
                packet->Vt->ProcessPacket(packet, Client);
                EnbPacket.Delete(packet);
            }
        }
        for (int i = 0; i < 50; i++) All();
        EnbAllocations.None(1000, All);
    }
}
