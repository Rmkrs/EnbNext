using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the packets that open windows, play sounds and answer small questions are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfacePacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbInterfacePacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);
    private static string? Text(byte* text) => Marshal.PtrToStringAnsi((nint)text);

    [Fact]
    public void TheShortOnesAreReadInTheirOrder()
    {
        var open = new EnbPacketTestFrame().Int(1, 2).Make<EnbOpenInterfacePacket>(0x66);
        Assert.Equal((1, 2, 8), (open->UiChange, open->UiType, Size(open)));
        EnbPacket.Delete(&open->Base);
        var click = new EnbPacketTestFrame().Byte(1).Int(77).Make<EnbClickIndicatorPacket>(0x69);
        Assert.Equal(((byte)1, 77, 5), (click->TurnOn, click->ObjId, Size(click)));
        EnbPacket.Delete(&click->Base);
        var command = new EnbPacketTestFrame().Int(3, 4).Make<EnbSoundCommandPacket>(0x6B);
        Assert.Equal((3, 4, 8), (command->Command, command->Channel, Size(command)));
        EnbPacket.Delete(&command->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheTwoIdsAreInNetworkOrderAndHaveAValueBefore()
    {
        var set = new EnbPacketTestFrame().Net(77).Make<EnbManufactureSetPacket>(0x7F);
        Assert.Equal((77u, 4), (set->ManufactureId, Size(set)));
        EnbPacket.Delete(&set->Base);
        var loot = new EnbPacketTestFrame().Net(88).Make<EnbLootHulkPermissionPacket>(0x8C);
        Assert.Equal((88u, 4), (loot->HulkGameId, Size(loot)));
        EnbPacket.Delete(&loot->Base);
        // A frame with no body: its first read gets the byte before it, the high one of the opcode, and the number is turned.
        // The blocks that are free now had a number there.
        var before = stackalloc EnbManufactureSetPacket*[16];
        for (int i = 0; i < 16; i++) before[i] = new EnbPacketTestFrame().Net(-1).Make<EnbManufactureSetPacket>(0x7F);
        for (int i = 0; i < 16; i++) EnbPacket.Delete(&before[i]->Base);
        set = new EnbPacketTestFrame().Make<EnbManufactureSetPacket>(0x7F);
        Assert.Equal(0u, set->ManufactureId);
        EnbPacketTestFrame.Dirty(0xEE);
        EnbPacket.Delete(&set->Base);
        loot = new EnbPacketTestFrame().Make<EnbLootHulkPermissionPacket>(0x8C);
        Assert.Equal(0x00FFFFFFu, loot->HulkGameId);
        EnbPacket.Delete(&loot->Base);
    }

    [Theory]
    [InlineData(6, 6, 0)]
    [InlineData(0, 0, 0)]
    [InlineData(7, 6, 0)]
    [InlineData(-1, 0, 1)]
    public void AGadgetHasItsSizeAFunctionAndItsName(short said, int read, int refused)
    {
        var packet = new EnbPacketTestFrame().Short(said).Int(9).Chars("gadget").Make<EnbGadgetPacket>(0x67);
        Assert.Equal((9, "gadget"[..read], (short)read, true, read + 6, refused), (packet->Function, Text(packet->Name), packet->Size, packet->OwnsName, Size(packet), _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AGadgetsNameThatIsNotItsOwnStays()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Short(6).Int(9).Chars("gadget").Make<EnbGadgetPacket>(0x67);
        packet->OwnsName = false;
        byte* name = packet->Name;
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks + 1, heap->GetUsedBlocks());
        EnbRetailHeap.FreeMemory(name);
    }

    [Theory]
    [InlineData(5, "alarm", 4, 1, 0)]
    [InlineData(10, "alarm\u0004\0\0\0\u0001", null, null, 0)]     // the name takes the rest: what comes behind it is as the block had it
    [InlineData(11, "alarm\u0004\0\0\0\u0001", null, null, 0)]
    [InlineData(int.MaxValue, "alarm\u0004\0\0\0\u0001", null, null, 0)]
    [InlineData(-1, null, null, null, 1)]
    public void ASoundHasANameAChannelAndWhetherItWaits(int said, string? name, int? channel, int? queue, int refused)
    {
        var packet = new EnbPacketTestFrame().Int(said).Chars("alarm").Int(4).Byte(1).Make<EnbSoundPacket>(0x6A);
        int read = name?.Length ?? 0;
        Assert.Equal((read, read + 9, refused), (packet->SoundNameSize, Size(packet), _lines.Count));
        if (name == null) Assert.True(packet->SoundName == null);
        else
        {
            Assert.Equal(name, Encoded(packet->SoundName, read));
            Assert.Equal(0, packet->SoundName[read]);
        }
        Assert.Equal((channel ?? 0, (byte)(queue ?? 0)), (packet->Channel, packet->Queue));
        EnbPacket.Delete(&packet->Base);
    }

    private static string Encoded(byte* text, int count) => System.Text.Encoding.Latin1.GetString(text, count);

    [Fact]
    public void ASoundWithoutANameHasNone()
    {
        var packet = new EnbPacketTestFrame().Int(0, 4).Byte(1).Make<EnbSoundPacket>(0x6A);
        Assert.Equal((0, true, 4, (byte)1), (packet->SoundNameSize, packet->SoundName == null, packet->Channel, packet->Queue));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a pilot who can help")]
    [InlineData("a pilot who can help and has a name that is longer than the first room")]
    public void ARescueIsAText(string text)
    {
        var body = new EnbPacketTestFrame().Text(text);
        var packet = body.Make<EnbRescueConfirmationPacket>(0x91);
        Assert.Equal((text, body.Length), (packet->Text.ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x66)]
    [InlineData(0x67)]
    [InlineData(0x69)]
    [InlineData(0x6A)]
    [InlineData(0x6B)]
    [InlineData(0x7F)]
    [InlineData(0x8C)]
    [InlineData(0x91)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x67 => new EnbPacketTestFrame().Short(20).Int(1).Byte(new byte[20]),
            0x6A => new EnbPacketTestFrame().Int(40).Byte(new byte[40]).Int(1).Byte(1),
            0x91 => new EnbPacketTestFrame().Text("a pilot who can help and has a name that is longer than the first room"),
            _ => new EnbPacketTestFrame().Int(1, 2, 3),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
