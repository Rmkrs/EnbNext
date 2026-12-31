using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the guilds' packets and the two lists for a game master are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGuildPacketDecodeTests : IDisposable
{
    private const string Long = "a name that is longer than the first room of a text";
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbGuildPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Fact]
    public void AnInvitationAndANewNameAreTwoTextsEach()
    {
        var body = new EnbPacketTestFrame().Shared("Somebody").Shared(Long);
        var invite = body.Make<EnbGuildRecruitConfirmPacket>(0xC8);
        Assert.Equal(("Somebody", Long, body.Length), (invite->InviterName.ToString(), invite->GuildName.ToString(), Size(invite)));
        EnbPacket.Delete(&invite->Base);
        var rename = body.Make<EnbGuildRenameConfirmPacket>(0xD8);
        Assert.Equal(("Somebody", Long, body.Length), (rename->OldGuildName.ToString(), rename->NewGuildName.ToString(), Size(rename)));
        EnbPacket.Delete(&rename->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AMessageIsItsTypeAndTwoTextsAndTheSimpleOneHasOne()
    {
        var body = new EnbPacketTestFrame().Int(9).Shared(Long).Shared("Guild");
        var message = body.Make<EnbGuildMessagePacket>(0xD0);
        Assert.Equal((9, Long, "Guild", body.Length), (message->MessageType, message->OtherName.ToString(), message->GuildName.ToString(), Size(message)));
        EnbPacket.Delete(&message->Base);
        body = new EnbPacketTestFrame().Int(-1).Shared("what");
        var simple = body.Make<EnbGuildSimplePacket>(0xCC);
        Assert.Equal((-1, "what", body.Length), (simple->Type, simple->OptionalParam.ToString(), Size(simple)));
        EnbPacket.Delete(&simple->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void PermissionsAreFourNumbersInNetworkOrder()
    {
        var packet = new EnbPacketTestFrame().Net(1, 2, 3, 4).Make<EnbGuildPermissionsPacket>(0xD2);
        Assert.Equal((1u, 2u, 3u, 4u, 16), (packet->Field0C, packet->Field10, packet->Field14, packet->Field18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Net(1, 2).Make<EnbGuildPermissionsPacket>(0xD2);
        Assert.Equal((2u, 0u), (packet->Field10, packet->Field14));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Ranks(int said) => new EnbPacketTestFrame().Net(said).Text("Leader").Net(10).Text("").Net(20).Text(Long).Net(30);

    [Fact]
    public void ARankIsANameAndANumber()
    {
        var body = Ranks(3);
        var packet = body.Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal((3, body.Length), (packet->Ranks.Count, Size(packet)));
        var rank = packet->Ranks.First;
        Assert.Equal((10u, "Leader", 20u, "", 30u, Long), (rank->Rank, rank->Name.ToString(), rank[1].Rank, rank[1].Name.ToString(), rank[2].Rank, rank[2].Name.ToString()));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(3, 0, 3, 0)]
    [InlineData(4, 4, 4, 0)]        // 19 bytes: the last has only a part of its number
    [InlineData(4, 0, 3, 0)]
    [InlineData(-1, 0, 0, 1)]
    [InlineData(0x40000000, 0, 3, 0)]
    public void OfRanksThatTheFrameDoesNotHoldThoseThatAreThereAreRead(int said, int behind, int read, int refused)
    {
        var packet = new EnbPacketTestFrame().Net(said).Byte(new byte[15 + behind]).Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal((read, refused), (packet->Ranks.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    /// <summary>The entries end where the frame ends, though more of the smallest size would go into it.</summary>
    [Fact]
    public void NothingIsMadeBehindTheLastEntry()
    {
        var ranks = new EnbPacketTestFrame().Net(9).Text(Long).Net(1).Text(Long).Net(2).Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal([(Long, 1u), (Long, 2u)], Ranks(ranks));
        EnbPacket.Delete(&ranks->Base);
        var texts = new EnbPacketTestFrame().Net(77, 9).Text("one").Text("two").Make<EnbGameMasterTextsPacket>(0xEA);
        Assert.Equal((2, "two"), (texts->Texts.Count, texts->Texts.First[1].ToString()));
        EnbPacket.Delete(&texts->Base);
        Assert.Empty(_lines);
    }

    private static (string, uint)[] Ranks(EnbGuildRankNamesPacket* packet)
    {
        var ranks = new (string, uint)[packet->Ranks.Count];
        for (int i = 0; i < ranks.Length; i++) ranks[i] = (packet->Ranks.First[i].Name.ToString(), packet->Ranks.First[i].Rank);
        return ranks;
    }

    /// <summary>The server's form: a 2-byte length and no 0. With one byte more or less it is not of that form, and is read as retail reads it.</summary>
    [Fact]
    public void TheServersNamesHaveALengthAndNo0()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var server = new EnbPacketTestFrame().Net(3).Shared("Recruit").Net(1).Shared("").Net(2).Shared(Long).Net(3);
        var packet = server.Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal([("Recruit", 1u), ("", 2u), (Long, 3u)], Ranks(packet));
        EnbPacket.Delete(&packet->Base);
        packet = server.Make<EnbGuildRankNamesPacket>(0xD3, server.Length - 1);
        Assert.Equal("\a", Ranks(packet)[0].Item1);
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Append(server).Byte(0).Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal("\a", Ranks(packet)[0].Item1);
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(3).Text("Recruit").Net(1).Text("").Net(2).Text(Long).Net(3).Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal([("Recruit", 1u), ("", 2u), (Long, 3u)], Ranks(packet));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }

    /// <summary>A body can be of both forms to its last byte. Here the first name is one character, which is the length 3 of the other form, and
    /// the fourth and fifth of the second name are the length 257. It is read as the server's.</summary>
    [Fact]
    public void ABodyOfBothFormsIsTheServers()
    {
        string rest = new('r', 256);
        var packet = new EnbPacketTestFrame().Net(2).Text("\x03").Net(0x61626364).Text("efg\x01\x01" + rest).Net(8).Make<EnbGuildRankNamesPacket>(0xD3);
        Assert.Equal([("abc", 0x64656667u), (rest, 8u)], Ranks(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0xEA)]
    [InlineData(0xEB)]
    public void AGameMastersListIsANumberAndTexts(short opcode)
    {
        var body = new EnbPacketTestFrame().Net(77, 3).Text("one").Text("").Text(Long);
        var packet = body.Make<EnbGameMasterTextsPacket>(opcode);
        Assert.True(packet->Base.Vt == (opcode == 0xEA ? EnbGameMasterTextsPacket.InventoryTable : EnbGameMasterTextsPacket.MissionLogTable));
        Assert.Equal((77u, 3, "one", "", Long, body.Length),
            (packet->Field0C, packet->Texts.Count, packet->Texts.First->ToString(), packet->Texts.First[1].ToString(), packet->Texts.First[2].ToString(), Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(77, 3).Byte(0, 0, 0).Make<EnbGameMasterTextsPacket>(opcode);
        Assert.Equal((3, 0), (packet->Texts.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
        foreach (int said in new[] { 4, -1, int.MaxValue })
        {
            packet = new EnbPacketTestFrame().Net(77, said).Byte(0, 0, 0).Make<EnbGameMasterTextsPacket>(opcode);
            Assert.Equal(said < 0 ? (77u, 0, 8) : (77u, 3, 11), (packet->Field0C, packet->Texts.Count, Size(packet)));
            EnbPacket.Delete(&packet->Base);
        }
        Assert.Equal([0x4B], _lines);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbGameMasterTextsPacket>(opcode);
        Assert.Equal((0u, 0), (packet->Field0C, packet->Texts.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0xC8)]
    [InlineData(0xCC)]
    [InlineData(0xD0)]
    [InlineData(0xD2)]
    [InlineData(0xD3)]
    [InlineData(0xD8)]
    [InlineData(0xEA)]
    [InlineData(0xEB)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0xC8 or 0xD8 => new EnbPacketTestFrame().Shared(Long).Shared(Long),
            0xCC or 0xD0 => new EnbPacketTestFrame().Int(1).Shared(Long).Shared(Long),
            0xD3 => Ranks(3),
            0xEA or 0xEB => new EnbPacketTestFrame().Net(77, 3).Text("one").Text("").Text(Long),
            _ => new EnbPacketTestFrame().Int(1, 2, 3, 4),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
