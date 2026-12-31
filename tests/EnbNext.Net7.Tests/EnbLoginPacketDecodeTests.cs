using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How what the login task gets is read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginPacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbLoginPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("");
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Fact]
    public void TheAnswersAreANumberEach()
    {
        var version = new EnbPacketTestFrame().Int(3).Make<EnbVersionResponsePacket>(0x01);
        Assert.Equal((3, 4), (version->Status, Size(version)));
        EnbPacket.Delete(&version->Base);
        var referrer = new EnbPacketTestFrame().NetShort(0x1234).Make<EnbSetReferrerResponsePacket>(0x78);
        Assert.Equal(((ushort)0x1234, 2), (referrer->Result, Size(referrer)));
        EnbPacket.Delete(&referrer->Base);
        Assert.Empty(_lines);
    }

    internal static EnbPacketTestFrame Ticket() => new EnbPacketTestFrame().Net(5, 10, 11, 12, 13, 14, 15, 20, 21, 22, 23, 24).Int(1, 2, 3, 4, 5);

    [Fact]
    public void ATicketIsANumberAndWhatASectorsServerWantsToSee()
    {
        var body = Ticket();
        var packet = body.Make<EnbGlobalTicketPacket>(0x6F);
        ref var join = ref packet->Join;
        Assert.Equal((5u, 10u, 11u, 12u, 15u, body.Length, false), (packet->Field0C, join.Field04, join.Field08, join.Field0C, join.Sector, Size(packet), join.NoTicket));
        Assert.Equal((20u, 24u, 1u, 5u), (packet->Join.Fields1C[0], packet->Join.Fields1C[4], packet->Join.Ticket[0], packet->Join.Ticket[4]));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbGlobalTicketPacket>(0x6F, 4);
        Assert.Equal((5u, 0u, true), (packet->Field0C, packet->Join.Sector, packet->Join.NoTicket));
        EnbPacket.Delete(&packet->Base);
    }

    // Five avatars and their looks, every number its own.
    private static EnbPacketTestFrame Avatars()
    {
        var body = new EnbPacketTestFrame();
        for (int n = 1; n <= 5; n++)
        {
            int k = n * 1000;
            body.Net(k, k + 1, k + 2, k + 3).Int(k + 4, 0, 0, k + 5).Net(k + 6, k + 7, k + 8, k + 9, k + 10).Byte(Enumerable.Range(0, 0x51).Select(i => (byte)(i + n)).ToArray());
            body.Text("First").Byte(new byte[14]).Text("Last").Byte(new byte[15]).Int(k + 11).Byte(1, 0).Int(2, 1, 1, 1005).Byte(new byte[14]);
            for (int i = 0; i < 27; i++) body.Float(k + i);
            body.Int(41, 42, 43, 44).Text(n == 3 ? "a skeleton with a name longer than the first room" : "");
            for (int i = 0; i < 10; i++) body.Float(200 + i);
        }
        return body;
    }

    private static EnbPacketTestFrame Server(EnbPacketTestFrame body, int first)
        => body.Chars(("server " + first).PadRight(0x40, '\0')).Int(first, first + 1).Short((short)(first + 2)).Int(first + 3, first + 4).Short((short)(first + 5));

    internal static EnbPacketTestFrame List(int said, int servers)
    {
        var body = Avatars().Net(said);
        for (int i = 0; i < servers; i++) Server(body, 100 * (i + 1));
        return body;
    }

    [Fact]
    public void TheListIsFiveAvatarsAndTheServers()
    {
        var body = List(3, 3);
        var packet = body.Make<EnbGlobalAvatarListPacket>(0x70);
        for (int n = 1; n <= 5; n++)
        {
            uint k = (uint)n * 1000;
            var info = packet->Infos + n - 1;
            Assert.Equal((k, k + 1, k + 2, k + 3, (ulong)(k + 4) << 32, (ulong)(k + 5), k + 6, k + 10),
                (info->Field08, info->Field0C, info->Field10, info->Field14, info->Field18, info->Field20, info->Fields28[0], info->Fields28[4]));
            Assert.Equal((n, 0x50 + n), (info->Bytes3C[0], info->Bytes3C[0x50]));
            var looks = packet->Avatars + n - 1;
            Assert.Equal(((int)k + 11, k + 26f, 209f, n == 3 ? "a skeleton with a name longer than the first room" : ""),
                (*(int*)(looks->Bytes + 8), *(float*)(looks->Bytes + 0x98), *(float*)(looks->Bytes + 0xD0), looks->Text.ToString()));
        }
        Assert.Equal((3, body.Length), (packet->ServerCount, Size(packet)));
        int first = 100;
        var before = packet->Head;
        for (var node = packet->Head->Next; node != packet->Head; before = node, node = node->Next, first += 100)
        {
            var server = &node->Server;
            Assert.True(node->Previous == before && server->Vt == EnbGlobalServerInfo.Table);
            Assert.Equal(("server " + first).PadRight(0x40, '\0'), Encoding.Latin1.GetString(server->Name, 0x40));
            Assert.Equal((0, first, first + 1, first + 2, first + 3, first + 4, first + 5),
                (server->Name[0x40], server->Field48, server->Field4C, server->Field50, server->Field54, server->Field58, server->Field5C));
        }
        Assert.Equal(400, first);
        Assert.True(packet->Head->Previous == before);
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 2, 0)]
    [InlineData(-1, 0, 1)]
    [InlineData(0x30C30C31, 2, 0)]  // times 0x54 it is small again
    [InlineData(0x10002, 2, 0)]     // in 16 bits it is 2
    public void OfServersTheFrameDoesNotHoldThoseThatAreThereAreRead(int said, int read, int refused)
    {
        var packet = List(said, 2).Make<EnbGlobalAvatarListPacket>(0x70);
        Assert.Equal((read, refused, read == 0), (packet->ServerCount, _lines.Count, packet->Head->Next == packet->Head));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAvatarTheFrameDoesNotHaveIsNothingAndTheDefaultLooks()
    {
        var packet = List(3, 3).Make<EnbGlobalAvatarListPacket>(0x70, 0);
        for (int i = 0; i < 5; i++)
        {
            var info = packet->Infos + i;
            Assert.Equal((0u, 0u, 0u, 0ul, 0ul, 0u, 0, 0), (info->Field0C, info->Field10, info->Field14, info->Field18, info->Field20, info->Fields28[4], info->Bytes3C[0], info->Bytes3C[1]));
            Assert.Equal((0, 1f), (*(int*)(packet->Avatars[i].Bytes + 8), *(float*)(packet->Avatars[i].Bytes + 0x38)));
        }
        Assert.Equal(0, packet->ServerCount);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AServerThatIsNotReadYetHasOneNumber()
    {
        EnbGlobalServerInfo server;
        EnbGlobalServerInfo.Construct(&server);
        Assert.Equal((0, 0, 1), (server.Field54, server.Field58, server.Field5C));
    }

    [Fact]
    public void AnErrorIsTwoNumbersAndAText()
    {
        var body = new EnbPacketTestFrame().Net(1, 2).Text("The server says no, and it says why at some length");
        var packet = body.Make<EnbGlobalErrorPacket>(0x75);
        Assert.Equal((1u, 2u, "The server says no, and it says why at some length", body.Length), (packet->Field0C, packet->Field10, packet->Text.ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbGlobalErrorPacket>(0x75, 4);
        Assert.Equal((1u, 0u), (packet->Field0C, packet->Field10));
        EnbPacket.Delete(&packet->Base);
    }

    internal static EnbPacketTestFrame Login()
    {
        var body = new EnbPacketTestFrame().Shared("t1").Shared("the second text, longer than the first room").Int(7, 8);
        for (int i = 3; i <= 9; i++) body.Shared("t" + i);
        return body.Net(10).NetShort(11).Net(12, 13);
    }

    [Fact]
    public void ALoginIsNineTextsAndFiveNumbers()
    {
        var body = Login();
        var packet = body.Make<EnbGlobalLoginPacket>(0x76);
        Assert.Equal(("t1", "the second text, longer than the first room", (7ul << 32) + 8, "t3", "t4", "t5"),
            (packet->Text10.ToString(), packet->Text20.ToString(), packet->Field30, packet->Text38.ToString(), packet->Text48.ToString(), packet->Text58.ToString()));
        Assert.Equal(("t6", "t7", "t8", "t9"), (packet->Text68.ToString(), packet->Text78.ToString(), packet->Text88.ToString(), packet->Text98.ToString()));
        Assert.Equal((10u, (ushort)11, 12u, 13u, body.Length), (packet->FieldA8, packet->FieldB0, packet->FieldB4, packet->FieldB8, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbGlobalLoginPacket>(0x76);
        Assert.Equal((0ul, 0u), (packet->Field30, packet->FieldB8));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0x01)]
    [InlineData(0x6F)]
    [InlineData(0x70)]
    [InlineData(0x75)]
    [InlineData(0x76)]
    [InlineData(0x78)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x6F => Ticket(),
            0x70 => List(3, 3),
            0x75 => new EnbPacketTestFrame().Net(1, 2).Text("The server says no, and it says why at some length"),
            0x76 => Login(),
            _ => new EnbPacketTestFrame().Int(1, 2),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
