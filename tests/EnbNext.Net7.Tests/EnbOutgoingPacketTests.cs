using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the client sends, byte for byte as it goes to the connection.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class EnbOutgoingPacketTests : IDisposable
{
    private static readonly List<string> s_sent = [];
    private static bool s_countOnly;
    private static int s_count;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
    private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
    private readonly EnbSClient _client;

    public EnbOutgoingPacketTests()
    {
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        s_sent.Clear();
        s_countOnly = false;
        _vt->Base.SendPacket = &Send;
        _connection->Base.Base.Vt = &_vt->Base;
        _client = new() { FrameTime = 1000, PlayerObjectId = 0x01020304, ShipObjectId = 0x31323334, StartId1138 = 0x11121314, Connection1124 = _connection };
    }

    public void Dispose()
    {
        _client.Destroy();
        NativeMemory.Free(_connection);
        NativeMemory.Free(_vt);
        EnbClientGameObject.Files = _savedFiles;
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        s_count++;
        if (!s_countOnly)
        {
            Assert.True(packet->Connection == null);
            Assert.Equal((envelope->Buffer.Length + 4, envelope->Buffer.Length), (envelope->Size, envelope->Buffer.Capacity));
            s_sent.Add($"{envelope->Opcode:X2} {Convert.ToHexString(new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length))}");
        }
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    private static string[] Sent()
    {
        string[] sent = [.. s_sent];
        s_sent.Clear();
        return sent;
    }

    private IEnbInterfaceClient Client => _client;

    // In space the vault, the third inventory, is only looked at.
    private void InAStation() => _client.ActiveView1350 = _client.CockpitView135C = new EnbPacketTestClient.Cockpit();

    [Fact]
    public void TheShipIsSteered()
    {
        Client.SendTurn(-1f);
        Client.SendTilt(0.5f);
        Client.SendMove(0xC);
        Client.SendMove(4);
        Assert.Equal(["12 04030201000080BF", "13 040302010000003F", "14 040302010C", "14 0403020104"], Sent());
    }

    [Fact]
    public void AShipOutOfOrderCallsForHelp()
    {
        Client.SendRescueDetailsRequest();
        Client.SendDistressBeacon(true);
        Client.SendDistressBeacon(false);
        Assert.False(_client.AsksForTow13C1);
        Client.SendRescueRequest(false);                                        // by a command
        Assert.False(_client.AsksForTow13C1);
        Client.SendRescueRequest(true);
        Assert.True(_client.AsksForTow13C1);
        Assert.Equal(["8D 01020304", "8E 0102030401", "8E 0102030400", "8F 01020304", "8F 01020304"], Sent());
    }

    [Fact]
    public void TheHoldOfAWreckIsAskedForWithTheIdOfTheStart()
    {
        Client.SendLootRequest();
        Assert.Equal(["51 1413121100000000"], Sent());
    }

    [Fact]
    public void TheWarpSaysItsWay()
    {
        Client.SendWarp();                                                      // no main view
        var view = _client.MainView1354 = new EnbMainView();
        try
        {
            Client.SendWarp();                                                  // no radar
            Assert.Empty(Sent());
            var radar = new EnbRadarSystem(_client);
            view.Radar80 = radar;
            Client.SendWarp();
            foreach (uint id in new uint[] { 0xA1A2A3A4, 7, 0xFFFFFFFF }) radar.Warp40.List.Ids.Append(id);
            radar.Warp40.List.Current = 1;
            uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            Client.SendWarp();
            Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            Assert.Equal(["9B 141312110000", "9B 141312110300A4A3A2A107000000FFFFFFFF"], Sent());
            Assert.Equal(3, radar.Warp40.List.Ids.Count);                       // the packet had its own
            view.Radar80 = null;
            radar.Destroy();
        }
        finally { _client.MainView1354 = null; }
    }

    private static byte* Text(Span<byte> room, string text)
    {
        room[Encoding.ASCII.GetBytes(text, room)] = 0;
        return (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref room[0]);
    }

    [Fact]
    public void ALineIsSaid()
    {
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32];
        Client.SendLine(Text(a, "Hi"), 3, null);
        Client.SendLine(Text(a, "Hi"), 0x105, Text(b, "Bo"));
        Client.SendLine(Text(a, ""), 0, Text(b, ""));
        Assert.Equal(["33 04030201030300486900" + "0000", "33 04030201050300486900" + "0300426F00", "33 04030201000100000100" + "00"], Sent());
    }

    [Fact]
    public void TheChatServerIsAsked()
    {
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32];
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        Client.SendChatRequest(6, null, Text(a, "Market"), Text(b, " "));
        Client.SendChatRequest(8, Text(a, "Bo"), null, null);
        Client.SendChatRequest(0x1D, null, null, null);
        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Assert.Equal(["A3 14131211" + "06000000" + "0000" + "06004D61726B6574" + "010020" + "00000000", "A3 14131211" + "08000000" + "0200426F" + "0000" + "0000" + "00000000", "A3 14131211" + "1D000000" + "000000000000" + "00000000"], Sent());
    }

    [Fact]
    public void AnActionIsAnswered()
    {
        _client.SendActionAnswer(0x21222324, true);
        _client.SendActionAnswer(5, false);
        Assert.Equal(["C0 010203042122232400000001", "C0 010203040000000500000000"], Sent());
    }

    [Fact]
    public void AnEmoteGoesOutAsTheEntriesOfThePerson()
    {
        var saved = new EnbReadFiles();
        EnbReadFiles.Looks = EnbNext.Assets.EnbRetailIniDocument.Parse("");
        try
        {
            var person = new EnbClientAvatarObject(EnbClientAvatarData.Create(0, null), 0, 0, null);
            Span<byte> a = stackalloc byte[32];
            person.FE8.Clear();
            Client.PlayEmote00781760(person, Text(a, "/breathe1"));                      // no NLP: what the stream has
            Assert.Equal(["5E 04030201" + "01" + "0000" + "0000"], Sent());
            person.Nlp = new EnbPlayerNlp { Personality = EnbPacketTestClient.Breathes() };
            Client.PlayEmote00781760(person, Text(a, "/breathe1 yes"));
            string entries = Convert.ToHexString(new ReadOnlySpan<byte>(person.FE8.Data(), person.FE8.Length()));
            Assert.True(entries.Length > 8 && entries.Contains(Convert.ToHexString("yes"u8)), entries);
            Assert.Equal(["5E 04030201" + "01" + Convert.ToHexString(BitConverter.GetBytes((short)person.FE8.Length())) + entries + "0000"], Sent());
            Assert.EndsWith("08000000", entries);                                       // the end (type 8)
            string once = entries;
            Client.PlayEmote00781760(person, Text(a, "/breathe1 yes"));                  // the stream begins anew
            Assert.Equal(once, Convert.ToHexString(new ReadOnlySpan<byte>(person.FE8.Data(), person.FE8.Length())));
        }
        finally { saved.Dispose(); }
    }

    [Fact]
    public void ATextGoesOutBehindTheEntries()
    {
        Span<byte> a = stackalloc byte[32], b = stackalloc byte[32];
        EnbPersonSaysPacket packet;
        EnbPersonSaysPacket.Construct(&packet, 5, Text(a, "xy"), 2, 0, Text(b, "Hi"));
        _client.SendPacket(&packet.Base);
        Assert.Equal(["5E 05000000" + "00" + "0200" + "7879" + "0300" + "486900"], Sent());
    }

    private sealed class Shown : EnbSClient
    {
        public void Tell() => SendViewNew();
    }

    [Fact]
    public void ThePlayerActs()
    {
        Client.SendPlayerAction(0x11, 0x21222324, -2);
        Client.SendPlayerAction(0x80, 0, 1);                                    // the constructor takes a signed byte
        Client.SendVerbRequest(0x21222324, 2);
        Span<byte> a = stackalloc byte[32];
        Client.SendGadgetControl(0x10, Text(a, "exit"));
        Client.SendGadgetControl(1, Text(a, ""));
        Assert.Equal(["2C 04030201" + "11000000" + "24232221" + "FEFFFFFF", "2C 04030201" + "80FFFFFF" + "00000000" + "01000000", "5A 01020304" + "21222324" + "02000000",
            "68 0500" + "10000000" + "6578697400" + "04030201", "68 0100" + "01000000" + "00" + "04030201"], Sent());
    }

    [Fact]
    public void ItemsAreMovedSortedAndUsed()
    {
        InAStation();
        Client.SendInventoryTransaction(1, 2, 3, 4, 5);
        Client.SendInventorySort(1, 2, 3, 4, true);
        Client.SendInventorySort(1, -1, 0, 0, false);
        Client.SendItemState(2, 7, 0x40000000, true);
        Client.SendItemState(3, 8, 1, false);
        Client.SendUseItem(4, 5);
        Assert.Equal(["27 31323334" + "00000001" + "00000002" + "00000003" + "00000004" + "00000005", "28 01020304" + "00000001" + "00000002" + "00000003" + "00000004" + "01",
            "28 01020304" + "00000001" + "FFFFFFFF" + "00000000" + "00000000" + "00", "29 34333231" + "00000040" + "01" + "02" + "07", "29 34333231" + "01000000" + "00" + "03" + "08", "5D 34333231" + "04" + "05"], Sent());
    }

    [Fact]
    public void TheStationHearsOfThePlayer()
    {
        _client.SendStationAction(0, 0x21222324);
        Client.SendStationAction(0xB, 0);                                       // the interface's member is the same one
        Assert.Equal(["4E 14131211" + "24232221" + "00", "4E 14131211" + "00000000" + "0B"], Sent());
        var ship = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(ship);
        for (int i = 0; i < 0x1A; i++) ship->Name[i] = (byte)(i + 1);
        (ship->Race, ship->Profession, ship->Hull, ship->Wing, ship->Field44) = (1, 2, 3, 4, 5);
        for (int i = 0; i < 8; i++) (ship->Parts[i].Field18, ship->Parts[i].Field1C) = ((byte)(0x10 + i), 0x20 + i);
        Client.SendShipLooks(ship);
        string sent = Assert.Single(Sent());
        Assert.Equal("82 " + "01000000" + "02000000" + "03000000" + "04000000" + "05000000" + Convert.ToHexString(Enumerable.Range(1, 0x1A).Select(static i => (byte)i).ToArray()) + "0000803F0000803F0000803F", sent[..(3 + 2 * 0x3A)]);
        Assert.Equal((3 + 2 * (EnbShipData.WireSize + 4), "11121314"), (sent.Length, sent[^8..]));
        // What is written is what 0x81 reads: the same ship.
        var body = Convert.FromHexString(sent[3..^8]);
        var again = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(again);
        fixed (byte* bytes = body)
        {
            EnbByteBuffer from = default;
            from.ConstructView(bytes, body.Length, 0x400, false);
            EnbShipData.Table->Read(again, &from);
        }
        for (int i = 0; i < 8; i++)
            Assert.Equal((ship->Parts[i].Colour[0], ship->Parts[i].Colour[2], (byte)(0x10 + i), 0x20 + i), (again->Parts[i].Colour[0], again->Parts[i].Colour[2], again->Parts[i].Field18, again->Parts[i].Field1C));
        EnbRetailHeap.FreeMemory(again);
        EnbRetailHeap.FreeMemory(ship);
    }

    [Fact]
    public void WhatIsDoneWithAWindowIsToldWhenTheServerWantsToHearIt()
    {
        Client.SendUiTrigger(0xB);                                              // no tree
        _client.LocalPlayer.Initialize(9);
        try
        {
            var wanted = &((EnbLocalPlayerAuxData*)_client.LocalPlayer.Player)->ClientSendUITriggers;
            wanted->Value = 1;
            Client.SendUiTrigger(0xB);                                          // not said by the server
            wanted->Property.State = 1;
            wanted->Value = 0;
            Client.SendUiTrigger(0xB);
            wanted->Value = -1;
            Client.SendUiTrigger(0xB);
            Assert.Empty(Sent());
            wanted->Value = 1;
            Client.SendUiTrigger(0xB);
            Assert.Equal(["65 040302010B000000"], Sent());
        }
        finally { _client.LocalPlayer.Destroy(); }
    }

    [Fact]
    public void ANewViewIsTold()
    {
        var client = new Shown { StartId1138 = 7, Connection1124 = _connection };
        client.Tell();
        client.Destroy();
        Assert.Equal(["A3 07000000" + "1E000000" + "000000000000" + "00000000"], Sent());
    }

    [Fact]
    public void SendingMakesNothingForTheCollector()
    {
        s_countOnly = true;
        var looks = Looks("sk");
        void All()
        {
            Client.SendTurn(1f);
            Client.SendTilt(1f);
            Client.SendMove(8);
            Client.SendLootRequest();
            Client.SendRescueDetailsRequest();
            Client.SendDistressBeacon(true);
            Client.SendRescueRequest(true);
            _client.SendActionAnswer(1, true);
            Client.SendPlayerAction(1, 2, 3);
            Client.SendVerbRequest(1, 2);
            Client.SendInventoryTransaction(1, 2, 3, 4, 5);
            Client.SendInventorySort(1, 2, 3, 4, true);
            Client.SendItemState(1, 2, 3, true);
            Client.SendUseItem(1, 2);
            Client.SendStationAction(1, 2);
            fixed (byte* text = "a line\0"u8)
            {
                Client.SendLine(text, 1, text);
                Client.SendGadgetControl(1, text);
                Client.SendChatRequest(6, text, text, text);
                Client.SendGuildLeaderAnswer(text, true);
                Client.SendGuildAction(2, text);
                Client.SendMasterList(true, 1, text, false);
                Client.SendPlayerActionByName(1, text, 2);
                Client.SendPetition(1, text, text, null);
            }
            Client.SendGuildRecruitAnswer(true);
            Client.SendGuildRanksRequest();
            Client.SendBonusPoints(1);
            Client.SendManufacturingMode(1);
            Client.SendManufactureAction(2);
            Client.SendRefineryItem(3);
            Client.SendManufacturingCategory(4);
            Client.SendManufactureItem(5);
            Client.SendTechLevelFilter(true, 6);
            Client.SendMissionForfeit(7);
            Client.SendMissionDismissal(8);
            Client.SendTargetsTarget(1);
            Client.SendGroupRequest(1, 2);
            Client.SendOption(1, true);
            Client.SendTalkAction(1);
            Client.SendTrainSkill(1);
            Client.SendAbility(1);
            Client.SendAvatarLooks(looks);
            Client.SendStationPlace(1, 2f, default, 3);
            Client.SendRoomChange(1, 2);
            Client.SendShipEmote(1);
            Client.LogOff0074BB50(0);
        }
        InAStation();
        All();
        s_count = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++) All();
        Assert.Equal((2250, 0), (s_count, GC.GetAllocatedBytesForCurrentThread() - before));
    }
}
