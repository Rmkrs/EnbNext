using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How trade, the lounge, the search for members, talk trees, hull upgrades and verbs are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationPacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];

    public EnbStationPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("[male_terran_warrior]\nSkeleton=a_male_skeleton_of_forty_characters_long\n");
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static List<int> Numbers(EnbHeapIntSet* set)
    {
        var numbers = new List<int>();
        for (var node = set->First; node != set->Head; node = EnbHeapIntSet.Next(node)) numbers.Add(node->Key);
        return numbers;
    }

    [Fact]
    public void TheShortOnesAreReadInTheirOrder()
    {
        var trade = new EnbPacketTestFrame().Int(77).Byte(3).Make<EnbTradePacket>(0x1F);
        Assert.Equal((77, (byte)3, 5), (trade->PartnerId, trade->Type, Size(trade)));
        EnbPacket.Delete(&trade->Base);
        var action = new EnbPacketTestFrame().Int(-2).Make<EnbTalkTreeActionPacket>(0x56);
        Assert.Equal((-2, 4), (action->Action, Size(action)));
        EnbPacket.Delete(&action->Base);
        var hull = new EnbPacketTestFrame().Int(8, 9).Make<EnbHullUpgradePacket>(0x59);
        Assert.Equal((8, 9, 8), (hull->ShipId, hull->HullUpgradeLevel, Size(hull)));
        EnbPacket.Delete(&hull->Base);
        Assert.Empty(_lines);
    }

    // An NPC whose every field holds a number of its own.
    private static EnbPacketTestFrame Npc(EnbPacketTestFrame body, int first, string text, string skeleton, int size = -1)
    {
        body.Int(first, first + 1, first + 2, first + 3, first + 4, size < 0 ? text.Length : size).Chars(text);
        body.Text("First").Byte(new byte[14]).Text("Last").Byte(new byte[15]);
        body.Int(first + 5).Byte(1, 0).Int(2, 1, 1, 1005).Byte(new byte[14]);
        for (int i = 0; i < 27; i++) body.Float(first + i);
        body.Int(41, 42, 43, 44).Text(skeleton);
        for (int i = 0; i < 10; i++) body.Float(200 + i);
        return body;
    }

    private static EnbPacketTestFrame Lounge()
    {
        var body = new EnbPacketTestFrame().Int(5, 2, 11, 12, 13, 14).Float(1, 2, 3).Int(21, 22, 23, 24).Float(4, 5, 6);
        body.Int(3);
        for (int i = 0; i < 3; i++) body.Int(100 * i + 1, 100 * i + 2, 100 * i + 3, 100 * i + 4);
        return Npc(Npc(body.Int(2), 1000, "a waitress with a long, long, long story", ""), 2000, "", "another skeleton, longer than the first room");
    }

    [Fact]
    public void ALoungeIsANumberAndThreeLists()
    {
        var body = Lounge();
        var packet = body.Make<EnbLoungeNpcPacket>(0x52);
        Assert.Equal((5, 2, 3, 2, body.Length), (packet->Field0C, packet->List10.Count, packet->List20.Count, packet->Npcs.Count, Size(packet)));
        var second = packet->List10.First[1];
        Assert.Equal((11, 21, 22, 23, 24, 4f, 5f, 6f), (packet->List10.First->Field00, second.Field00, second.Field04, second.Field08, second.Field0C, second.Field10[0], second.Field10[1], second.Field10[2]));
        var third = packet->List20.First[2];
        Assert.Equal((1, 201, 202, 203, 204), (packet->List20.First->Field00, third.Field00, third.Field04, third.Field08, third.Field0C));
        var npc = packet->Npcs.First;
        Assert.Equal((1000, 1001, 1002, 1003, 1004, "a waitress with a long, long, long story", 40, ""),
            (npc->Field00, npc->Field04, npc->Field08, npc->Field0C, npc->Field10, npc->Text14.ToString(), npc->TextSize, npc->Avatar.Text.ToString()));
        npc++;
        Assert.Equal((2000, 2004, "", 0, "another skeleton, longer than the first room", 2005, 2000f, 209f),
            (npc->Field00, npc->Field10, npc->Text14.ToString(), npc->TextSize, npc->Avatar.Text.ToString(), *(int*)(npc->Avatar.Bytes + 8), *(float*)(npc->Avatar.Bytes + 0x30), *(float*)(npc->Avatar.Bytes + 0xD0)));
        Assert.True(packet->List10.End == packet->List10.Last && packet->List20.End == packet->List20.Last && packet->Npcs.End == packet->Npcs.Last);
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(14, 0, 0, 14, 0, 0)]        // thirteen of the first list go into the frame and a part of one more
    [InlineData(-1, 0, 0, 0, 0, 0)]
    [InlineData(0x10000000, 0, 0, 14, 0, 0)] // times 0x1C it is small again
    [InlineData(2, 4, 0, 2, 4, 0)]
    [InlineData(2, 0x10000000, 0, 2, 20, 0)]
    [InlineData(2, 3, 1, 2, 3, 1)]          // an NPC takes 0x109 bytes at the least, and there is one less
    [InlineData(2, 3, 9, 2, 3, 1)]
    [InlineData(2, 3, int.MinValue, 2, 3, 0)]
    public void OfACountTheFrameDoesNotHoldWhatIsThereIsRead(int first, int second, int third, int read1, int read2, int read3)
    {
        var body = new EnbPacketTestFrame().Int(5, first).Byte(new byte[0x38]).Int(second).Byte(new byte[0x30]).Int(third).Byte(new byte[0x108]);
        if (first == 2 && second == 4) body = new EnbPacketTestFrame().Int(5, first).Byte(new byte[0x38]).Int(second).Byte(new byte[0x3F]);
        var packet = body.Make<EnbLoungeNpcPacket>(0x52);
        Assert.Equal((read1, read2, read3), (packet->List10.Count, packet->List20.Count, packet->Npcs.Count));
        Assert.Equal(first < 0 || third < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x133, 0x133, 0x133, 0)]
    [InlineData(0x134, 0x134, 0, 1)]        // retail writes over its return address
    [InlineData(0x10, 0x2000, 0, 1)]
    [InlineData(0x10, -5, 0, 1)]
    public void ATextRetailHasNoRoomForIsRefused(int written, int said, int read, int refused)
    {
        var body = new EnbPacketTestFrame().Int(5, 0, 0, 1);
        body.Int(1, 2, 3, 4, 5, said).Chars(new string('t', written)).Byte(new byte[0xF1]);
        var packet = body.Make<EnbLoungeNpcPacket>(0x52);
        var npc = packet->Npcs.First;
        Assert.Equal((1, 5, read, new string('t', read)), (packet->Npcs.Count, npc->Field10, npc->TextSize, npc->Text14.ToString()));
        Assert.Equal(refused, _lines.Count(line => line == 0x4B));
        // Without the rest of the frame the looks are the defaults.
        Assert.Equal(refused == 1 ? 1f : 0f, *(float*)(npc->Avatar.Bytes + 0x38));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0xF1, 1)]                // with its five numbers and the size of the text 0x109 bytes
    [InlineData(0xF0, 1)]
    [InlineData(0xF2, 2)]
    public void SomebodyWithoutATextTakes109BytesAtTheLeast(int looks, int read)
    {
        var packet = new EnbPacketTestFrame().Int(5, 0, 0, 7).Int(1, 2, 3, 4, 5, 0).Byte(new byte[looks]).Make<EnbLoungeNpcPacket>(0x52);
        Assert.Equal((read, 0), (packet->Npcs.Count, _lines.Count(line => line == 0x4B)));
        Assert.Equal(5, packet->Npcs.First->Field10);
        EnbPacket.Delete(&packet->Base);
    }

    /// <summary>The people end where the frame ends, though more of the smallest size would go into it.</summary>
    [Fact]
    public void NobodyIsMadeBehindTheLast()
    {
        var body = new EnbPacketTestFrame().Int(5, 0, 0, 9).Int(1, 2, 3, 4, 5, 0x130).Chars(new string('t', 0x130)).Byte(new byte[0xF1]);
        var packet = body.Make<EnbLoungeNpcPacket>(0x52);
        Assert.Equal((1, 0x130, 0), (packet->Npcs.Count, packet->Npcs.First->TextSize, _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void WhatAShortLoungeLeavesOutIsZeroAndTheDefaultLooks()
    {
        // The count is held by the frame, but the text takes the bytes of the second NPC.
        var body = new EnbPacketTestFrame().Int(5, 0, 0, 2).Int(1, 2, 3, 4, 5, 0x100).Byte(new byte[0x100]).Byte(new byte[0xF1 + 0x18]);
        var packet = body.Make<EnbLoungeNpcPacket>(0x52);
        var npc = packet->Npcs.First + 1;
        Assert.Equal((2, 0, 0, 0), (packet->Npcs.Count, npc->Field00, npc->TextSize, (int)npc->Text14.Length));
        Assert.Equal((0f, 1f), (*(float*)(packet->Npcs.First->Avatar.Bytes + 0x38), *(float*)(npc->Avatar.Bytes + 0x38)));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame Members(int count, int said)
    {
        var body = new EnbPacketTestFrame().Int(said);
        for (int i = 0; i < count; i++) body.Net(10 * i + 1, 10 * i + 2, 10 * i + 3, 10 * i + 4);
        return body;
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 3, 3)]
    [InlineData(3, 2, 2)]
    [InlineData(3, 4, 3)]
    [InlineData(3, -1, 0)]
    [InlineData(3, 0x10000000, 3)]
    public void PlayersAreFourNumbersEachInTheOrderOfTheFrame(int there, int said, int read)
    {
        var packet = Members(there, said).Make<EnbFindMemberPacket>(0x53);
        Assert.Equal((read, read, 4 + 0x10 * read, said < 0 ? 1 : 0), (packet->NumPlayers, packet->Count, Size(packet), _lines.Count));
        int i = 0;
        var before = packet->Head;
        for (var node = packet->Head->Next; node != packet->Head; before = node, node = node->Next, i++)
        {
            Assert.True(node->Previous == before);
            Assert.Equal((10u * (uint)i + 1, 10u * (uint)i + 2, 10u * (uint)i + 3, 10u * (uint)i + 4), (node->Member->Field00, node->Member->Field04, node->Member->Field08, node->Member->Field0C));
        }
        Assert.Equal(read, i);
        Assert.True(packet->Head->Previous == before);
        _lines.Clear();
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    /// <summary>A player the frame has only a part of: what is not there is 0, whatever the heap held.</summary>
    [Fact]
    public void APlayerThatIsCutOffHasNothingOfTheHeap()
    {
        var packet = Members(2, 9).Make<EnbFindMemberPacket>(0x53, 4 + 0x10 + 8);
        var last = packet->Head->Previous->Member;
        Assert.Equal((2, 11u, 12u, 0u, 0u), (packet->Count, last->Field00, last->Field04, last->Field08, last->Field0C));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ACountOfPlayersThatIsNotTheListsIsReportedAtTheEnd()
    {
        var packet = Members(2, 2).Make<EnbFindMemberPacket>(0x53);
        packet->NumPlayers = 1;
        EnbPacket.Delete(&packet->Base);
        Assert.Equal([0x27], _lines);
    }

    private static EnbPacketTestFrame Talk(byte said) => new EnbPacketTestFrame().Text("Hello, pilot. What can I do for you today?").Text("hello.mp3").Byte(said)
        .Int(7).Text("Nothing").Int(8).Text("").Int(9).Text("An answer that is longer than the first room");

    [Fact]
    public void ATalkTreeIsTwoTextsAndTheAnswers()
    {
        var body = Talk(3);
        var packet = body.Make<EnbTalkTreePacket>(0x54);
        Assert.Equal(("Hello, pilot. What can I do for you today?", "hello.mp3", 3, body.Length), (packet->NpcSay.ToString(), packet->NpcSoundFileName.ToString(), packet->Responses.Count, Size(packet)));
        var response = packet->Responses.First;
        Assert.Equal((7, "Nothing", 8, "", 9, "An answer that is longer than the first room"),
            (response->Action, response->Text.ToString(), response[1].Action, response[1].Text.ToString(), response[2].Action, response[2].Text.ToString()));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2, 2, 0)]
    [InlineData(0x80, 0, 0)]        // the count is signed: retail reads none
    [InlineData(0xFF, 0, 0)]
    [InlineData(0x7F, 3, 0)]
    public void ACountOfAnswersIsASignedByte(byte said, int read, int refused)
    {
        var packet = Talk(said).Make<EnbTalkTreePacket>(0x54);
        Assert.Equal((read, refused), (packet->Responses.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(3, 15, 3)]
    [InlineData(4, 19, 4)]          // the last has no text any more
    [InlineData(9, 20, 4)]
    public void AnAnswerTakesFiveBytesAtTheLeast(byte said, int there, int read)
    {
        var packet = new EnbPacketTestFrame().Byte(0, 0, said).Byte(new byte[there]).Make<EnbTalkTreePacket>(0x54);
        Assert.Equal((read, 0), (packet->Responses.Count, _lines.Count(static line => line == 0x4B)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void VerbsAreASetInTheOrderOfTheirNumbers()
    {
        var body = new EnbPacketTestFrame().Net(77, 6).Int(5, -3, 9, 5, 1, -3);
        var packet = body.Make<EnbVerbListPacket>(0x5B);
        Assert.Equal((77u, 4, 24), (packet->GameId, packet->Verbs.Count, Size(packet)));
        Assert.Equal([-3, 1, 5, 9], Numbers(&packet->Verbs));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(77, 7).Int(5, -3, 9, 5, 1, -3).Make<EnbVerbListPacket>(0x5B);
        Assert.Equal((77u, 4, 24, 0), (packet->GameId, packet->Verbs.Count, Size(packet), _lines.Count));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(77, -1).Int(5).Make<EnbVerbListPacket>(0x5B);
        Assert.Equal((0, 1), (packet->Verbs.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbVerbListPacket>(0x5B);
        Assert.Equal((0u, 0), (packet->GameId, packet->Verbs.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnUpdateOfVerbsHasThoseThatGoFirst()
    {
        var body = new EnbPacketTestFrame().Net(77, 2).Int(8, 4).Net(3).Int(3, 2, 1);
        var packet = body.Make<EnbVerbUpdatePacket>(0x5C);
        Assert.Equal((77u, body.Length), (packet->GameId, Size(packet)));
        Assert.Equal([4, 8], Numbers(&packet->Drops));
        Assert.Equal([1, 2, 3], Numbers(&packet->Adds));
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbVerbUpdatePacket>(0x5C, 16);
        Assert.Equal((2, 0, 0), (packet->Drops.Count, packet->Adds.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ASetHoldsWhatASortedSetHoldsAndStaysLevel()
    {
        var random = new Random(251);
        for (int round = 0; round < 60; round++)
        {
            EnbHeapIntSet set = default, other = default;
            set.Construct();
            other.Construct();              // the nil node is one for both
            var expected = new SortedSet<int>();
            int count = random.Next(200), range = round % 3 == 0 ? 40 : int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                int number = round % 5 == 0 ? i : round % 5 == 1 ? -i : random.Next(-(range / 2), range / 2);
                Assert.Equal(expected.Add(number), set.Insert(number));
            }
            Assert.Equal(expected.Count, set.Count);
            Assert.Equal(expected, Numbers(&set));
            if (count > 0)
            {
                Blacks(set.Head->Parent, false);
                Assert.Equal((expected.Min, expected.Max), (set.Head->Left->Key, set.Head->Right->Key));
            }
            other.Destruct();
            Assert.Equal(expected, Numbers(&set));
            set.Destruct();
        }
    }

    // No red node under a red one, and as many black ones on every way down.
    private static int Blacks(EnbHeapIntSetNode* node, bool underRed)
    {
        if (node->Left == null) return 1;       // the nil node
        Assert.False(underRed && node->Colour == 0);
        int left = Blacks(node->Left, node->Colour == 0);
        Assert.Equal(left, Blacks(node->Right, node->Colour == 0));
        return left + node->Colour;
    }

    [Theory]
    [InlineData(0x1F)]
    [InlineData(0x52)]
    [InlineData(0x53)]
    [InlineData(0x54)]
    [InlineData(0x56)]
    [InlineData(0x59)]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x52 => Lounge(),
            0x53 => Members(4, 4),
            0x54 => Talk(3),
            0x5B => new EnbPacketTestFrame().Net(77, 6).Int(5, -3, 9, 5, 1, -3),
            0x5C => new EnbPacketTestFrame().Net(77, 2).Int(8, 4).Net(3).Int(3, 2, 1),
            _ => new EnbPacketTestFrame().Int(1, 2, 3),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
