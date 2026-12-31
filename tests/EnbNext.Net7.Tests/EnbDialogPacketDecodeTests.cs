using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the dialogs, the emotes, the chat's events and the notes are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDialogPacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbDialogPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);
    private static string? Text(byte* text) => Marshal.PtrToStringAnsi((nint)text);

    [Fact]
    public void ATimeComesBehindItsColour()
    {
        var packet = new EnbPacketTestFrame().Byte(9).Int(77).Make<EnbMessageTimePacket>(0x60);
        Assert.Equal((77, (byte)9, 5), (packet->Time, packet->Colour, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ADialogIsALengthATypeAndItsText()
    {
        var body = new EnbPacketTestFrame().Short(6).Int(-3).Text("Hello");
        var packet = body.Make<EnbDialogPacket>(0x62);
        Assert.Equal((6, -3, "Hello", body.Length), (packet->TextSize, packet->Type, Text(packet->Text), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbDialogPacket>(0x62, 11);
        Assert.Equal((5, "Hello", 11), (packet->TextSize, Text(packet->Text), Size(packet)));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnEmotesIdIsInNetworkOrder()
    {
        var packet = new EnbPacketTestFrame().Net(77).Int(88).Make<EnbNotifyEmotePacket>(0xA2);
        Assert.Equal((77u, 88, -1, 8), (packet->GameId, packet->Emote, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Event() => new EnbPacketTestFrame().Int(1, 2).Shared("a").Shared("bc").Shared("").Shared("def").Shared("g").Shared("hi");

    [Fact]
    public void AChatEventHasSixTextsAndABlock()
    {
        var body = Event().Int(3).Byte(7, 8, 9);
        var packet = body.Make<EnbChatEventPacket>(0xA5);
        Assert.Equal((1, 2, "a", "bc", "", "def"), (packet->Field0C, packet->Field10, packet->Text14.ToString(), packet->Text24.ToString(), packet->Text34.ToString(), packet->Text44.ToString()));
        Assert.Equal(("g", "hi", 3, true, body.Length), (packet->Text54.ToString(), packet->Text64.ToString(), packet->DataSize, packet->OwnsData, Size(packet)));
        Assert.Equal([7, 8, 9], new ReadOnlySpan<byte>(packet->Data, 3).ToArray());
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbChatEventPacket>(0xA5);
        Assert.Equal((0, 0, 0, 24), (packet->Field0C, packet->Field10, packet->DataSize, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(4, 3, 0)]
    [InlineData(-1, 0, 1)]
    [InlineData(int.MaxValue, 3, 0)]
    public void AChatEventsBlockIsWhatTheFrameHasOfIt(int size, int read, int reports)
    {
        var packet = Event().Int(size).Byte(7, 8, 9).Make<EnbChatEventPacket>(0xA5);
        Assert.Equal((read, read != 0, read == 0, reports), (packet->DataSize, packet->OwnsData, packet->Data == null, _lines.Count));
        if (read != 0) Assert.Equal((7, 9), (packet->Data[0], packet->Data[2]));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Notes(int count)
    {
        var body = new EnbPacketTestFrame();
        for (int i = 0; i < count; i++) body.Net(100 + i, 200 + i).Chars(("note " + i).PadRight(0x41, '\0'));
        return body;
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 0, 2)]           // each is 0x49 bytes, but 0x4C have to be there: retail loses the last one
    [InlineData(3, 2, 2)]
    [InlineData(3, 3, 3)]
    public void NotesAreReadWhileTheFrameHas4CBytesMore(int sent, int behind, int read)
    {
        var packet = Notes(sent).Byte(new byte[behind]).Make<EnbNoteListPacket>(0xB7);
        Assert.Equal((read, read * 0x4C), (packet->Count, Size(packet)));
        int i = 0;
        var before = packet->Head;
        for (var node = packet->Head->Next; node != packet->Head; before = node, node = node->Next, i++)
        {
            Assert.Equal((100u + (uint)i, 200u + (uint)i, "note " + i), (node->Note.Field00, node->Note.Field04, Text(node->Note.Title)));
            Assert.True(node->Previous == before);
        }
        Assert.Equal(read, i);
        Assert.True(packet->Head->Previous == before);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ANotesContentIsANumberATitleAndAText()
    {
        string title = new('t', 0x41);
        var body = new EnbPacketTestFrame().Net(77).Chars(title).Text("the note");
        var packet = body.Make<EnbNoteContentPacket>(0xB8);
        Assert.Equal((77u, title, "the note", body.Length), (packet->Field0C, Encoding.Latin1.GetString(packet->Title, 0x41), Text(packet->Text), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbNoteContentPacket>(0xB8);
        Assert.Equal(0u, packet->Field0C);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x60)]
    [InlineData(0x62)]
    [InlineData(0xA2)]
    [InlineData(0xA5)]
    [InlineData(0xB7)]
    [InlineData(0xB8)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x62 => new EnbPacketTestFrame().Short(20).Int(1).Byte(new byte[20]),
            0xA5 => Event().Shared("a text that is longer than the first room of a text").Int(5).Byte(1, 2, 3, 4, 5),
            0xB7 => Notes(4),
            _ => new EnbPacketTestFrame().Int(1).Chars(new string('x', 0x41)).Text("a note"),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
