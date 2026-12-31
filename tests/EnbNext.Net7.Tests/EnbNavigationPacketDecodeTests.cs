using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the target, the galaxy map and the navigation points are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbNavigationPacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbNavigationPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Fact]
    public void ASetTargetIsTwoNumbers()
    {
        var packet = new EnbPacketTestFrame().Int(7, 8).Make<EnbSetTargetPacket>(0x19);
        Assert.Equal((7, 8, 8), (packet->Field0C, packet->TargetId, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Int(7, 8).Make<EnbSetTargetPacket>(0x19, 4);
        Assert.Equal((7, Old), (packet->Field0C, packet->TargetId));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AGalaxyMapIsABlockWithItsSize()
    {
        var packet = new EnbPacketTestFrame().Int(3, 5).Byte(1, 2, 3, 4, 5, 6).Make<EnbGalaxyMapPacket>(0x97);
        Assert.Equal((3, 5, 0, 13), (packet->Type, packet->DataSize, packet->Slot18, Size(packet)));
        Assert.Equal([1, 2, 3, 4, 5, 0xEE], new ReadOnlySpan<byte>(packet->Data, 6).ToArray());
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbGalaxyMapPacket>(0x97);
        Assert.Equal((-256, 0), (packet->Type, packet->DataSize));      // the first byte is the last one of the header
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    public void AGalaxyMapLargerThanItsFrameIsWhatTheFrameHas(int size)
    {
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Int(3, size).Byte(1, 2, 3, 4, 5).Make<EnbGalaxyMapPacket>(0x97);
        int read = size < 0 ? 0 : 5;
        Assert.Equal((3, read, 8 + read, blocks + (read == 0 ? 1u : 2u)), (packet->Type, packet->DataSize, Size(packet), EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
        Assert.Equal(read == 0, packet->Data == null);
        if (read != 0) Assert.Equal([1, 2, 3, 4, 5], new ReadOnlySpan<byte>(packet->Data, 5).ToArray());
        Assert.Equal(size < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ANavigationPointIsReadFieldByField()
    {
        var body = new EnbPacketTestFrame().Int(7).Float(2.5f).Byte(8).Int(9).Byte(10);
        int length = body.Length;
        var packet = body.Byte(1, 2, 3).Make<EnbNavigationPacket>(0x99);
        Assert.NotEqual(1, (&packet->IsHuge)[1]);          // the last field is one byte
        Assert.Equal((7, 2.5f, (byte)8, 9, (byte)10, -1), (packet->GameId, packet->Signature, packet->PlayerHasVisited, packet->NavType, packet->IsHuge, packet->Slot18));
        Assert.Equal(length, Size(packet));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbNavigationPacket>(0x99);
        Assert.Equal((0, 0f, (byte)0, -1, (byte)0), (packet->GameId, packet->Signature, packet->PlayerHasVisited, packet->NavType, packet->IsHuge));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ANavigationPointGoesByItsId()
    {
        var packet = new EnbPacketTestFrame().Int(7).Make<EnbNavigationDeletePacket>(0x9A);
        Assert.Equal((7, -1, 4), (packet->GameId, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbNavigationDeletePacket>(0x9A);
        Assert.Equal(0, packet->GameId);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AWarpIndexIsOneNumber()
    {
        var packet = new EnbPacketTestFrame().Int(7).Make<EnbWarpIndexPacket>(0x9C);
        Assert.Equal((7, 4), (packet->Index, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbWarpIndexPacket>(0x9C);
        // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
        Assert.Equal(-256, packet->Index);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x19)]
    [InlineData(0x97)]
    [InlineData(0x99)]
    [InlineData(0x9A)]
    [InlineData(0x9C)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        new EnbPacketTestFrame().Int(1, 20).Byte(new byte[20]).EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
