using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the ranges and times of a sector, the redirect and the handoff are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSectorPacketDecodeTests : IDisposable
{
    private const uint Old = 0;
    // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
    private const uint OldBehindHeader = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbSectorPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbTimerOrigin.Reset();
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

    [Fact]
    public void ADepthRangeIsTwoNumbers()
    {
        var packet = new EnbPacketTestFrame().Float(1.5f, 2.5f).Make<EnbSetZBandPacket>(0x2A);
        Assert.Equal((1.5f, 2.5f, 8), (packet->Min, packet->Max, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbSetZBandPacket>(0x2A);
        Assert.Equal((OldBehindHeader, Old), (Bits(packet->Min), Bits(packet->Max)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ABoxIsTwoCornersEachReadInOnePiece()
    {
        var body = new EnbPacketTestFrame().Float(1, 2, 3, 4);
        var packet = body.Make<EnbSetBBoxPacket>(0x2B);
        Assert.Equal((1f, 2f, 3f, 4f, 16), (packet->XMin, packet->YMin, packet->XMax, packet->YMax, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbSetBBoxPacket>(0x2B, 12);
        Assert.Equal((1f, 2f, 3f, Old), (packet->XMin, packet->YMin, packet->XMax, Bits(packet->YMax)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ATimeIsStampedWhenItIsRead()
    {
        uint now = 1000;
        EnbTimerOrigin.Reset(() => now);
        Assert.Equal(0u, EnbTimerOrigin.GetMilliseconds());
        now = 1234;
        var body = new EnbPacketTestFrame().Int(5, 6, 7);
        var packet = body.Make<EnbSetClientTimePacket>(0x34);
        Assert.Equal((5u, 6u, 7u, 234u, 12), (packet->ClientSent, packet->ServerReceived, packet->ServerSent, packet->ClientReceived, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        now = 1300;
        packet = body.Make<EnbSetClientTimePacket>(0x34, 4);
        Assert.Equal((5u, Old, Old, 300u), (packet->ClientSent, packet->ServerReceived, packet->ServerSent, packet->ClientReceived));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ARedirectKeepsItsAddressAsItCame()
    {
        var body = new EnbPacketTestFrame().Int(5).Byte(127, 0, 0, 1).NetShort(0x0D01);
        var packet = body.Make<EnbClientRedirectPacket>(0x36);
        Assert.Equal((5, 0x0100007Fu, (ushort)0x010D, 10), (packet->Field0C, packet->Ip, packet->Port, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbClientRedirectPacket>(0x36, 8);
        Assert.Equal((5, 0x0100007Fu, (ushort)0), (packet->Field0C, packet->Ip, packet->Port));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AClientTypeIsOneNumber()
    {
        var packet = new EnbPacketTestFrame().Int(5).Make<EnbSetClientTypePacket>(0x3C);
        Assert.Equal((5, 4), (packet->Type, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbSetClientTypePacket>(0x3C);
        Assert.Equal(OldBehindHeader, (uint)packet->Type);
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Join(params int[] ticket)
        => new EnbPacketTestFrame().Net(1, 2, 3).Net(4, 5).Net(6, 7, 8, 9, 10, 11).Int(ticket);

    private static EnbPacketTestFrame Handoff() => Join(21, 22, 23, 24, 25).Shared("Luna").Shared("Sol").Shared("a sector whose name is longer than the first room").Shared("Tau Ceti");

    private static uint[] Fields(EnbSectorJoinData* join)
        => [join->Field04, join->Field08, join->Field0C, join->Sector, join->Fields1C[0], join->Fields1C[1], join->Fields1C[2], join->Fields1C[3], join->Fields1C[4]];

    private static uint[] Ticket(EnbSectorJoinData* join) => new ReadOnlySpan<uint>(join->Ticket, 5).ToArray();

    [Fact]
    public void AHandoffBringsTheNextServersDataAndFourNames()
    {
        var packet = Handoff().Make<EnbServerHandoffPacket>(0x3A);
        var join = &packet->Join;
        Assert.Equal([1, 2, 3, 6, 7, 8, 9, 10, 11], Fields(join));
        // Only the halves of the 64-bit number change places: their bytes stay in network order.
        Assert.Equal(0x04000000_05000000ul, join->Id);
        Assert.Equal([21, 22, 23, 24, 25], Ticket(join));
        Assert.False(join->NoTicket);
        Assert.Equal(("Luna", "Sol", "a sector whose name is longer than the first room", "Tau Ceti"),
            (packet->SourceSector.ToString(), packet->SourceSystem.ToString(), packet->DestSector.ToString(), packet->DestSystem.ToString()));
        Assert.Equal(Handoff().Length, Size(packet));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public void ATicketOfZeroesIsNone(int set, bool none)
    {
        var ticket = new int[5];
        if (set >= 0) ticket[set] = 1 << 24;
        var packet = Join(ticket).Make<EnbServerHandoffPacket>(0x3A);
        Assert.Equal(none, packet->Join.NoTicket);
        Assert.Equal((0x40 + 8, ""), (Size(packet), packet->DestSystem.ToString()));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AShortHandoffKeepsTheZeroesOfItsConstructor()
    {
        var packet = Handoff().Make<EnbServerHandoffPacket>(0x3A, 8);
        // The third number goes through the local that still holds the first one, as it came.
        Assert.Equal([1, 2, 1, 0, 0, 0, 0, 0, 0], Fields(&packet->Join));
        Assert.Equal((0ul, true), (packet->Join.Id, packet->Join.NoTicket));
        EnbPacket.Delete(&packet->Base);
        packet = Handoff().Make<EnbServerHandoffPacket>(0x3A, 0x0C + 4);        // half of the 64-bit number
        Assert.Equal((0x04000000_00000000ul, 0u), (packet->Join.Id, packet->Join.Sector));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ANameLongerThanItsFrameIsWhatTheFrameHas()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var packet = Join(0, 0, 0, 0, 0).Shared("Luna").Short(-1).Chars("Sol").Make<EnbServerHandoffPacket>(0x3A);
        Assert.Equal(("Luna", "Sol", "", ""), (packet->SourceSector.ToString(), packet->SourceSystem.ToString(), packet->DestSector.ToString(), packet->DestSystem.ToString()));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }

    [Theory]
    [InlineData(0x2A)]
    [InlineData(0x2B)]
    [InlineData(0x34)]
    [InlineData(0x36)]
    [InlineData(0x3A)]
    [InlineData(0x3C)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        Handoff().EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
