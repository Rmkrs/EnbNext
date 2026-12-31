using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The packets of the galaxy map (0x97) and of the way (0x9C). What each type of 0x97 does stands in <see cref="EnbGalaxyMapClientTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyPacketTests : EnbEffectPacketTestBase, IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();     // the galaxy asks its files for the layout
    private readonly EnbGalaxyMapClient* _galaxy = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();

    public EnbGalaxyPacketTests()
    {
        EnbGalaxyMapClient.Construct(_galaxy, false);
        Client.Galaxy12A0 = _galaxy;
        Lines.Clear();
    }

    void IDisposable.Dispose()
    {
        EnbGalaxyMapClient.Destruct(_galaxy);
        EnbRetailHeap.FreeMemory(_galaxy);
        Dispose();
        _text.Dispose();
    }

    internal static EnbPacketTestFrame Galaxy(int type, EnbPacketTestFrame data) => new EnbPacketTestFrame().Int(type, data.Length).Append(data);
    internal static EnbPacketTestFrame Place(int count) => Galaxy(4, new EnbPacketTestFrame().Int(0x1234).Text("Sol").Text("Luna").Text("Orbit").Int(count));
    internal static EnbPacketTestFrame System(int id) => Galaxy(5, new EnbPacketTestFrame().Int(0, id).Text("Sol").Float(0, 0, 0, 0, 0, 0, 1).Int(0));
    internal static EnbPacketTestFrame Sector(int type, int number, int id, int system) => Galaxy(type, new EnbPacketTestFrame().Int(number, id, system).Text("S").Int(1).Float(0, 0, 0));
    internal static EnbPacketTestFrame Gate(int number, int from, int to) => Galaxy(9, new EnbPacketTestFrame().Int(number, from, to));
    internal static EnbPacketTestFrame Gone(params int[] numbers) => Galaxy(2, new EnbPacketTestFrame().Int(numbers));
    internal static EnbPacketTestFrame Known(params byte[] bits) => Galaxy(3, new EnbPacketTestFrame().Byte(bits));

    private (int Systems, int Sectors, int Gates) Counts => (_galaxy->Data.Systems14.Count, _galaxy->Data.Sectors2C.Count, _galaxy->Data.Gates44.Count);

    [Fact]
    public void TheDataGoToTheClientsGalaxyByTheirType()
    {
        Run(0x97, Place(20));
        Assert.Equal((1, 20, 0x98), (_galaxy->Place7C, _galaxy->Data.MaxDataObjects74, EnbPacketTestClient.Sent[^1].Opcode));       // answered to this client
        Run(0x97, System(100));
        for (int i = 0; i < 4; i++) Run(0x97, Sector(new[] { 6, 7, 8, 11 }[i], 6 + i, 6 + i, 100));
        Run(0x97, Gate(17, 6, 7));
        Assert.Equal((1, 4, 1), Counts);
        Run(0x97, Known(0xFF, 1, 2));
        Assert.True(_galaxy->Known80 != null);
        Run(0x97, Gone(17));
        Assert.Equal((1, 4, 0), Counts);
        Assert.Empty(Lines);
        int version = _galaxy->Version78;
        foreach (int type in new[] { -1, 0, 1, 10, 12 }) Run(0x97, Galaxy(type, new EnbPacketTestFrame().Int(6)));
        Assert.Equal([0x957, 0x957, 0x957, 0x957, 0x957], Lines);
        Assert.Equal((version, (1, 4, 0)), (_galaxy->Version78, Counts));
    }

    [Fact]
    public void WithoutAGalaxyItIsReported()
    {
        Client.Galaxy12A0 = null;
        Run(0x97, System(100));
        Assert.Equal([0x936], Lines);
        Assert.Equal((0, 0, 0), Counts);
    }

    [Fact]
    public void ADamagedPacketLeavesNoBlock()
    {
        Run(0x97, Place(20));
        var whole = new[] { Place(20), System(100), Sector(6, 6, 6, 100), Gate(17, 6, 7), Known(1, 2, 3), Gone(17) };
        uint blocks = 0;
        for (int round = 0; round < 3; round++)
        {
            foreach (var body in whole)
                for (int length = 0; length < body.Length; length++)
                {
                    var packet = body.Make(0x97, length);
                    Assert.True(packet->Vt->ProcessPacket(packet, Client));
                    EnbPacket.Delete(packet);
                }
            Run(0x97, Place(20));
            if (round == 1) blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    private sealed class NoRadar : IEnbMainViewRadar
    {
        public void Refresh() { }
    }

    /// <summary>What the radar does with it stands in <see cref="EnbRadarSystemTests"/>: here the way to its third point, and to none (the constructor's -1), which ends it.</summary>
    [Fact]
    public void TheRadarHearsWhichPointOfTheWayComesNext()
    {
        Run(0x9C, new EnbPacketTestFrame().Int(2));
        Assert.Equal([0x8F1], Lines);                   // no main view
        var view = Client.MainView1354 = (EnbMainView)RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        Run(0x9C, new EnbPacketTestFrame().Int(2));
        view.Radar80 = new NoRadar();
        Run(0x9C, new EnbPacketTestFrame().Int(2));
        Assert.Equal([0x8F1, 0x8F4, 0x8F4], Lines);     // no radar
        Client.MainView1354 = null;
    }

    [Fact]
    public void KnownDataMakeNothingOnTheGcHeap()
    {
        var bodies = new[] { Known(1, 2, 3), Gate(17, 6, 7), Gone(17) };
        byte** frames = stackalloc byte*[bodies.Length];
        for (int i = 0; i < bodies.Length; i++) frames[i] = bodies[i].Frame(0x97);
        Run(0x97, Place(20));
        Run(0x97, System(100));
        Run(0x97, Sector(6, 6, 6, 100));
        Run(0x97, Sector(6, 7, 7, 100));
        long before = 0;
        for (int round = 0; round < 250; round++)
        {
            if (round == 50) before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < bodies.Length; i++)
            {
                var packet = EnbPacketFactory.FromFrame(frames[i]);
                packet->Vt->ProcessPacket(packet, Client);
                EnbPacket.Delete(packet);
            }
        }
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        for (int i = 0; i < bodies.Length; i++) EnbRetailHeap.FreeMemory(frames[i]);
        Assert.Equal(0, made);
        Assert.Equal((1, 2, 0), Counts);
        Assert.Empty(Lines);
    }
}
