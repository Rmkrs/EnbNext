using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the messages of the server are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMessagePacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbMessagePacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);
    private static string? Text(byte* text) => Marshal.PtrToStringAnsi((nint)text);

    [Theory]
    [InlineData(0x1D)]
    [InlineData(0x1E)]
    public void AMessageIsALengthANumberAndItsCharacters(short opcode)
    {
        var body = new EnbPacketTestFrame().Short(6).Byte(200).Text("Hello");
        var packet = body.Make<EnbMessageStringPacket>(opcode);
        Assert.Equal((6, 200, true, "Hello"), (packet->TextSize, packet->Number, packet->OwnsText, Text(packet->Text)));
        Assert.Equal(body.Length, Size(packet));
        Assert.True(packet->Base.Vt == (opcode == 0x1D ? EnbMessageStringPacket.Table : EnbMessageStringPacket.GroupTable));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Short(3).Byte(1).Chars("abcd").Make<EnbMessageStringPacket>(opcode);     // no 0 among the three
        Assert.Equal((3, "abc"), (packet->TextSize, Text(packet->Text)));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0x1D, 6)]
    [InlineData(0x1E, 6)]
    [InlineData(0x1D, 0x7FFF)]
    [InlineData(0x1E, -1)]
    public void AMessageLongerThanItsFrameIsWhatTheFrameHas(short opcode, short length)
    {
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Short(length).Byte(1).Chars("Hello").Make<EnbMessageStringPacket>(opcode);
        Assert.Equal(length < 0 ? (0, "", 3) : (5, "Hello", 8), (packet->TextSize, Text(packet->Text), Size(packet)));
        Assert.Equal(length < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    [Fact]
    public void AMessageThatDoesNotOwnItsTextLeavesIt()
    {
        var packet = new EnbPacketTestFrame().Short(2).Byte(1).Text("a").Make<EnbMessageStringPacket>(0x1D);
        byte* text = packet->Text;
        packet->OwnsText = false;
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks - 1, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        EnbRetailHeap.FreeMemory(text);
    }

    [Theory]
    [InlineData(0x20)]
    [InlineData(0x21)]
    [InlineData(0x22)]
    public void ALineIsTwoTextsAndTwoNumbers(short opcode)
    {
        var body = new EnbPacketTestFrame().Text("Shields low").Text("combat").Int(3000, 5);
        var packet = body.Make<EnbMessageLinePacket>(opcode);
        Assert.Equal(("Shields low", "combat", 3000, 5), (Text(packet->Text), Text(packet->EphemeralType), packet->TimeMs, packet->DisplayPriority));
        Assert.Equal(body.Length, Size(packet));
        Assert.True(packet->Base.Vt == (opcode switch { 0x20 => EnbMessageLinePacket.PriorityTable, 0x21 => EnbMessageLinePacket.QueueTable, _ => EnbMessageLinePacket.PushTable }));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbMessageLinePacket>(opcode, 19);
        Assert.Equal(("combat", 0, 0), (Text(packet->EphemeralType), packet->TimeMs, packet->DisplayPriority));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ASuperLineIsOneTextAndAClearHasNothing()
    {
        var packet = new EnbPacketTestFrame().Text("Welcome").Make<EnbSuperLinePacket>(0x23);
        Assert.Equal(("Welcome", 8), (Text(packet->Text), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        var clear = new EnbPacketTestFrame().Make(0x24);
        Assert.Equal(0, Size(clear));
        EnbPacket.Delete(clear);
    }

    [Fact]
    public void AChatLineHasItsShipBeforeItsCharacters()
    {
        var body = new EnbPacketTestFrame().Short(3).Byte(9).Int(77).Text("Hi");
        var packet = body.Make<EnbMessageChatPacket>(0x5F);
        Assert.Equal((3, (byte)9, 77, true, "Hi", body.Length), (packet->TextSize, packet->Colour, packet->ShipId, packet->OwnsText, Text(packet->Text), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbMessageChatPacket>(0x5F, 3);
        Assert.Equal((0, Old, ""), (packet->TextSize, packet->ShipId, Text(packet->Text)));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x1D)]
    [InlineData(0x1E)]
    [InlineData(0x20)]
    [InlineData(0x21)]
    [InlineData(0x22)]
    [InlineData(0x23)]
    [InlineData(0x24)]
    [InlineData(0x5F)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = new EnbPacketTestFrame();
        if (opcode is 0x1D or 0x1E) body.Short(30).Byte(1);
        else if (opcode == 0x5F) body.Short(30).Byte(1).Int(2);
        body.Text("a text of the server, and").Text("another one behind it").Int(1, 2).EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
