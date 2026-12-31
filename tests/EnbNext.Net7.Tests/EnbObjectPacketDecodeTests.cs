using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the packets of an object's life are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectPacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbObjectPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static EnbPacketTestFrame CreateBody() => new EnbPacketTestFrame().Int(0x40001234).Float(2.5f).Short(-1558).Byte(0xFE).Float(0.25f, 0.5f, -1f);

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Fact]
    public void ACreateIsReadFieldByField()
    {
        var packet = CreateBody().Make<EnbCreatePacket>(0x04);
        Assert.Equal((0x40001234, 2.5f, (short)-1558, (sbyte)-2, new Vector3(0.25f, 0.5f, -1f)),
            (packet->GameId, packet->Scale, packet->BaseAsset, packet->Type, packet->HsvShift));
        Assert.Equal((0x17, Old), (Size(packet), packet->Slot18));
        Assert.Equal(0x17, CreateBody().Length);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AFieldTheFrameHasNoBytesForKeepsWhatTheHeapHad()
    {
        // The frame ends in the middle of the second number of the shift: its first byte is new, the rest is old.
        var packet = CreateBody().Make<EnbCreatePacket>(0x04, 4 + 4 + 2 + 1 + 4 + 1);
        Assert.Equal(0.25f, packet->HsvShift.X);
        Assert.Equal(0, BitConverter.SingleToInt32Bits(packet->HsvShift.Y));
        Assert.Equal(Old, BitConverter.SingleToInt32Bits(packet->HsvShift.Z));
        Assert.Equal(0x17, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AFrameWithoutABodyGivesTheHighByteOfItsOpcode()
    {
        // The view of no bytes stands one byte before its data (004AB430).
        var packet = CreateBody().Make<EnbStartPacket>(0x05, 0);
        Assert.Equal(0, packet->PlayerId);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ThePacketsOfOneNumber()
    {
        var body = new EnbPacketTestFrame().Int(77);
        var start = body.Make<EnbStartPacket>(0x05);
        var remove = body.Make<EnbRemovePacket>(0x07);
        var avatar = body.Make<EnbClientAvatarPacket>(0x37);
        var ship = body.Make<EnbClientShipPacket>(0x47);
        Assert.Equal((77, 77, 77, 77), (start->PlayerId, remove->GameId, avatar->AvatarId, ship->ShipId));
        Assert.Equal((4, 4, 4, 4), (Size(start), Size(remove), Size(avatar), Size(ship)));
        Assert.Equal((Old, Old), (remove->Slot18, avatar->Slot18));
        Assert.Equal((start->Base.Id + 1, start->Base.Id + 3), (remove->Base.Id, ship->Base.Id));
        EnbPacket.Delete(&start->Base);
        EnbPacket.Delete(&remove->Base);
        EnbPacket.Delete(&avatar->Base);
        EnbPacket.Delete(&ship->Base);
    }

    [Fact]
    public void AChangeOfTheAssetHasItAsAWholeNumberAndTheScaleBehindIt()
    {
        var packet = new EnbPacketTestFrame().Int(9, 70000).Float(1.5f, 1f, 2f, 3f).Make<EnbChangeBaseAssetPacket>(0x26);
        Assert.Equal((9, 70000, 1.5f, new Vector3(1f, 2f, 3f), Old, 0x18),
            (packet->GameId, packet->BaseAsset, packet->Scale, packet->HsvShift, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAttachmentIsInNetworkOrder()
    {
        var body = new EnbPacketTestFrame().Net(0x01020304, 0x05060708, 2);
        var packet = body.Make<EnbCreateAttachmentPacket>(0x4A);
        Assert.Equal((0x01020304u, 0x05060708u, 2u, Old, Old, 0xC),
            (packet->ParentId, packet->ChildId, packet->Slot, packet->Field0C, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbCreateAttachmentPacket>(0x4A, 6);     // 05 06 and two old bytes, turned with them
        Assert.Equal((0x01020304u, 0x05060000u, 0u), (packet->ParentId, packet->ChildId, packet->Slot));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ASplineTakesABlockOfTheLengthItNames()
    {
        var packet = new EnbPacketTestFrame().Int(5).Byte(1, 2, 3, 4, 5, 6).Make<EnbSplinePacket>(0x38);
        Assert.Equal((5, 9), (packet->BlockSize, Size(packet)));
        Assert.Equal([1, 2, 3, 4, 5, 0xEE], new ReadOnlySpan<byte>(packet->Block, 6).ToArray());
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ASplineLongerThanItsFrameIsWhatTheFrameHasAndNoMoreIsAllocated()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        foreach (int length in new[] { 6, 100, int.MaxValue, -1, int.MinValue })
        {
            _lines.Clear();
            uint blocks = heap->GetUsedBlocks(), taken = heap->GetHeapSize();
            var packet = new EnbPacketTestFrame().Int(length).Byte(1, 2, 3, 4, 5).Make<EnbSplinePacket>(0x38);
            int read = length < 0 ? 0 : 5;
            Assert.Equal((read, 4 + read, blocks + (read == 0 ? 1u : 2u)), (packet->BlockSize, Size(packet), heap->GetUsedBlocks()));
            Assert.Equal(read == 0, packet->Block == null);
            Assert.InRange(heap->GetHeapSize() - taken, 0u, 0x4000u);
            Assert.Equal(length < 0 ? [0x4B] : [], _lines);
            EnbPacket.Delete(&packet->Base);
        }
    }

    [Theory]
    [InlineData(0x04)]
    [InlineData(0x05)]
    [InlineData(0x07)]
    [InlineData(0x26)]
    [InlineData(0x37)]
    [InlineData(0x47)]
    [InlineData(0x4A)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
        => new EnbPacketTestFrame().Int(1, 2, 3, 4, 5, 6, 7).EveryLengthLeavesBothHeapsAsTheyWere(opcode);

    [Fact]
    public void ASplineFreesItsBlockAsWell()
    {
        EnbRetailReport.DiagnosticManager = null;
        new EnbPacketTestFrame().Int(300).Byte(new byte[40]).EveryLengthLeavesBothHeapsAsTheyWere(0x38);
    }
}
