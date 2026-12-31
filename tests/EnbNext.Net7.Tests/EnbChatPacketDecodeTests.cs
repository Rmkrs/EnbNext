using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the lists and errors of the chat and the actions to confirm are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbChatPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static string[] Texts(EnbHeapVector<EnbHeapString>* texts)
    {
        var all = new string[texts->Count];
        for (int i = 0; i < all.Length; i++) all[i] = texts->First[i].ToString();
        return all;
    }

    private static EnbPacketTestFrame List() => new EnbPacketTestFrame().Int(7).Shared("channel").Int(3).Shared("one").Shared("").Shared("a third one that is longer than the first room")
        .Int(2).Shared("x").Shared("yz");

    [Fact]
    public void AChatListHasTwoListsOfTexts()
    {
        var packet = List().Make<EnbChatListPacket>(0xA4);
        Assert.Equal((7, "channel", List().Length), (packet->Field0C, packet->Text10.ToString(), Size(packet)));
        Assert.Equal(["one", "", "a third one that is longer than the first room"], Texts(&packet->Texts20));
        Assert.Equal(["x", "yz"], Texts(&packet->Texts30));
        Assert.Equal((3L, 2L), (packet->Texts20.End - packet->Texts20.First, packet->Texts30.End - packet->Texts30.First));     // room for the count, at once
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbChatListPacket>(0xA4);
        // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
        Assert.Equal((-256, 14), (packet->Field0C, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(int.MaxValue, 2)]
    [InlineData(-1, 0)]
    [InlineData(int.MinValue, 0)]
    public void ACountTheFrameCannotHoldIsWhatTheFrameHas(int count, int read)
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Int(7).Shared("").Int(count).Shared("a").Shared("").Make<EnbChatListPacket>(0xA4);     // five bytes: two texts
        Assert.Equal((read, 0), (packet->Texts20.Count, packet->Texts30.Count));
        if (read == 2) Assert.Equal(("a", ""), (packet->Texts20.First[0].ToString(), packet->Texts20.First[1].ToString()));
        Assert.Equal(count < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }

    [Fact]
    public void AListOfEmptyTextsFillsItsFrame()
    {
        var packet = new EnbPacketTestFrame().Int(7).Shared("").Int(0).Int(3).Shared("").Shared("").Shared("").Make<EnbChatListPacket>(0xA4);
        Assert.Equal((0, 3), (packet->Texts20.Count, packet->Texts30.Count));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AChatErrorIsTwoNumbersAndThreeTexts()
    {
        var body = new EnbPacketTestFrame().Int(5, 6).Shared("a").Shared("bc").Shared("def");
        var packet = body.Make<EnbChatErrorPacket>(0xA6);
        Assert.Equal((5, 6, "a", "bc", "def", body.Length), (packet->Field0C, packet->Field10, packet->Text14.ToString(), packet->Text24.ToString(), packet->Text34.ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbChatErrorPacket>(0xA6);
        // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
        Assert.Equal((0, -1, 14), (packet->Field0C, packet->Field10, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAnswerToACallForHelpIsReadFieldByField()
    {
        var packet = new EnbPacketTestFrame().Int(5, 6).Byte(7).Make<EnbCtaResponsePacket>(0xBD);
        Assert.Equal((5, 6, (byte)7, 9), (packet->AvatarId, packet->RequestType, packet->Success, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbCtaResponsePacket>(0xBD);
        // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
        Assert.Equal((-256, -1, (byte)0), (packet->AvatarId, packet->RequestType, packet->Success));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnActionToConfirmHasItsTypeBeforeItsId()
    {
        var body = new EnbPacketTestFrame().Net(5, 6).Shared("Really?");
        var packet = body.Make<EnbConfirmedActionOfferPacket>(0xBE);
        Assert.Equal((5u, 6u, "Really?", body.Length), (packet->Type, packet->Id, packet->Message.ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbConfirmedActionOfferPacket>(0xBE);
        Assert.Equal((0u, 0u), (packet->Type, packet->Id));
        EnbPacket.Delete(&packet->Base);
        var timeout = new EnbPacketTestFrame().Net(5, 6).Make<EnbConfirmedActionTimeoutPacket>(0xBF);
        Assert.Equal((5u, 6u, 8), (timeout->Type, timeout->Id, Size(timeout)));
        EnbPacket.Delete(&timeout->Base);
        timeout = new EnbPacketTestFrame().Net(5, 6).Make<EnbConfirmedActionTimeoutPacket>(0xBF, 4);
        Assert.Equal((5u, 0u), (timeout->Type, timeout->Id));
        EnbPacket.Delete(&timeout->Base);
    }

    [Theory]
    [InlineData(0xA4)]
    [InlineData(0xA6)]
    [InlineData(0xBD)]
    [InlineData(0xBE)]
    [InlineData(0xBF)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode == 0xA4 ? List() : new EnbPacketTestFrame().Int(1, 2).Shared("one").Shared("a second one that is longer than the first room").Shared("x");
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
