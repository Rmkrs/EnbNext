using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>What there is in a station, from the packet 0x52 on (sbase_info.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationInfoTests : EnbEffectPacketTestBase, IDisposable
{
    private readonly EnbReadFiles _read = new();

    public EnbStationInfoTests() => EnbReadFiles.Looks = EnbRetailIniDocument.Parse("[male_terran_warrior]\nSkeleton=bones\n");       // the looks begin with it

    void IDisposable.Dispose()
    {
        Dispose();
        _read.Dispose();
    }

    /// <summary>The view as far as it takes the packet: 006A0FD0.</summary>
    private sealed class Station : IEnbServerStation
    {
        public EnbStationInfo* Info1B4;
        public Action<nint>? Heard;
        public IEnbServerRoom? Room60 => null;
        public IEnbServerJobs? Jobs194 => null;
        public IEnbServerAvatarLooks? AvatarLooks19C => null;
        public IEnbServerShipLooks? ShipLooks1A0 => null;
        public void SetLounge(EnbLoungeNpcPacket* packet)
        {
            Info1B4 = EnbStationInfo.Create(packet);
            Heard?.Invoke((nint)packet);
        }

        public void End()
        {
            EnbStationInfo.Delete(Info1B4);
            Info1B4 = null;
        }
    }

    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static EnbPacketTestFrame Person(EnbPacketTestFrame body, int room, int slot, int number, int role, int kind, string name, string skeleton = "")
    {
        body.Int(room, slot, number, role, kind, name.Length).Chars(name);
        body.Text("First").Byte(new byte[14]).Text("Last").Byte(new byte[15]);
        body.Int(slot + 5).Byte(1, 0).Int(2, 1, 1, 1005).Byte(new byte[14]);
        for (int i = 0; i < 27; i++) body.Float(slot + i);
        body.Int(41, 42, 43, 44).Text(skeleton);
        for (int i = 0; i < 10; i++) body.Float(200 + i);
        return body;
    }

    private static string Flags(EnbStationRoomInfo* room) => string.Concat(Enumerable.Range(0, 9).Select(i => room->Has04[i] ? '1' : '0'));

    private Station Told(EnbPacketTestFrame body, Action<nint>? heard = null)
    {
        var station = new Station { Heard = heard };
        Client.ServerStation135C = station;
        Run(0x52, body);
        return station;
    }

    [Fact]
    public void TheRoomsOfAStationWithWhatIsInThem()
    {
        uint before = Blocks;
        var body = new EnbPacketTestFrame().Int(7, 5);
        int[] flags = [0x0C5, 0x10A, 0, 0x1FF, 0x7FFFFE00];
        for (int i = 0; i < 5; i++) body.Int(i, flags[i], 10 + i, 20 + i).Float(i, 0.5f, -i);
        body.Int(9);
        for (int i = 0; i < 8; i++) body.Int(2, i, i, 99);          // the bazaar, for the client the kind 3
        body.Int(0, 3, 9, 0);
        body.Int(12);
        for (int i = 0; i < 9; i++) Person(body, 3, 60 * i, 500 + i, i, i - 1, "trader " + i, "bones of " + i);
        Person(body, 1, 0, 1, -1, 3, "");
        Person(body, 4, 1, 2, 100, 4, "a player's friend, with a name longer than the first room of a text");
        Person(body, 0, 1, 3, 0, 0, "in the hangar");

        var station = Told(body, at =>
        {
            // The looks are those of the packet, byte for byte, in blocks of their own.
            var packet = (EnbLoungeNpcPacket*)at;
            var there = ((Station)Client.ServerStation135C!).Info1B4->FindRoom(2);
            for (int i = 0; i < 9; i++)
            {
                var npc = packet->Npcs.First + i;
                var person = there->FindPerson((uint)npc->Field04);
                Assert.True(new Span<byte>(npc->Avatar.Bytes + 8, 0xF4).SequenceEqual(new Span<byte>(person->Looks20.Bytes + 8, 0xF4)));
                Assert.True(npc->Avatar.Vt == person->Looks20.Vt);
            }
        });
        // The packet is gone; what it said is not.
        var info = station.Info1B4;
        Assert.Equal((7, 5, 53), (info->Field18, info->Rooms00.Count, info->Rooms00.Buckets));
        // The server's 2 is the client's 3, and the other way round.
        Assert.Equal(["0 101000110 10 20 0 0.5 0", "1 010100001 11 21 1 0.5 -1", "2 111111111 13 23 3 0.5 -3", "3 000000000 12 22 2 0.5 -2", "4 000000000 14 24 4 0.5 -4"], Enumerable.Range(0, 5).Select(kind =>
        {
            var room = info->FindRoom((uint)kind);
            return FormattableString.Invariant($"{room->Kind00} {Flags(room)} {room->Field10} {room->Field14} {room->Field18[0]} {room->Field18[1]} {(room->Field18[2] == 0 ? 0 : room->Field18[2])}");
        }));
        Assert.True(info->FindRoom(5) == null);

        var bazaar = info->FindRoom(3);
        Assert.Equal(8, bazaar->Places24.Count);
        for (uint i = 0; i < 8; i++) Assert.Equal((i, (int)i, 0), (bazaar->FindPlace(i)->Slot00, bazaar->FindPlace(i)->Kind04, bazaar->FindPlace(i)->Field08));
        Assert.True(bazaar->FindPlace(8) == null && bazaar->FindPlace(53) == null);         // 53 is in the bucket of 0
        Assert.Equal(9, info->FindRoom(0)->FindPlace(3)->Kind04);

        // The roles 0 to 7 are 2 to 9, all others 0; each has its booth. The last number is 0 to 3.
        var lounge = info->FindRoom(2);
        Assert.Equal(["500 2 0 0 trader 0 bones of 0", "501 3 0 1 trader 1 bones of 1", "502 4 1 2 trader 2 bones of 2", "503 5 2 3 trader 3 bones of 3", "504 6 3 4 trader 4 bones of 4", "505 7 0 5 trader 5 bones of 5",
            "506 8 0 6 trader 6 bones of 6", "507 9 0 7 trader 7 bones of 7", "508 0 0 -1 trader 8 bones of 8"], Enumerable.Range(0, 9).Select(i =>
        {
            var person = lounge->FindPerson((uint)(60 * i));
            Assert.Equal((uint)(60 * i), person->Slot00);
            return $"{person->Field04} {person->Role18} {person->Field1C} {person->Booth} {person->Name08} {person->Looks20.Text}";
        }));
        Assert.True(lounge->FindPerson(1) == null);
        Assert.Equal((0, 3, ""), (info->FindRoom(1)->FindPerson(0)->Role18, info->FindRoom(1)->FindPerson(0)->Field1C, info->FindRoom(1)->FindPerson(0)->Name08.ToString()));
        Assert.Equal("a player's friend, with a name longer than the first room of a text", info->FindRoom(4)->FindPerson(1)->Name08.ToString());
        Assert.Equal((2, 0), (info->FindRoom(0)->FindPerson(1)->Role18, info->FindRoom(0)->FindPerson(1)->Field1C));
        Assert.Empty(Lines);
        station.End();
        Assert.Equal(before, Blocks);
    }

    [Fact]
    public void WhatHasNoPlaceIsLeftOutAndSaid()
    {
        uint before = Blocks;
        var body = new EnbPacketTestFrame().Int(1, 4);
        body.Int(5, 0, 0, 0).Float(0, 0, 0);                                    // no such kind of room
        body.Int(-1, 0, 0, 0).Float(0, 0, 0);
        body.Int(1, 0, 1, 0).Float(0, 0, 0).Int(1, 0, 2, 0).Float(0, 0, 0);     // two of a kind: the second
        body.Int(6);
        body.Int(1, 0, 8, 0).Int(9, 0, 10, 0);                                  // no such kind of place, whatever the room
        body.Int(5, 0, 1, 0);                                                   // no such kind of room
        body.Int(4, 0, 1, 0);                                                   // a room the station does not have
        body.Int(1, 2, 3, 0).Int(1, 2, 4, 0);                                   // two at one slot: the first
        body.Int(4);
        Person(body, 7, 0, 0, 0, 0, "nowhere", "bones");
        Person(body, 3, 0, 0, 0, 0, "without a room", "bones");
        Person(body, 1, 2, 0, 0, 0, "the first", "bones");
        Person(body, 1, 2, 0, 0, 0, "the second", "bones");
        var station = Told(body);
        // At the end the rooms are asked for in the order of their numbers: the player's lounge (4) and the lounge (2) are there without anything.
        Assert.Equal([0x159, 0x159, 0x168, 0x168, 0x16B, 0x16E, 0xA6, 0x17B, 0x17E, 0xB2, 0xEB, 0xEB], Lines);
        var info = station.Info1B4;
        Assert.Equal((1, 2, 1, 1), (info->Rooms00.Count, info->FindRoom(1)->Field10, info->FindRoom(1)->Places24.Count, info->FindRoom(1)->People3C.Count));
        Assert.Equal((3, "the first"), (info->FindRoom(1)->FindPlace(2)->Kind04, info->FindRoom(1)->FindPerson(2)->Name08.ToString()));
        Assert.True(info->FindRoom(4) == null && info->FindRoom(2) == null);
        station.End();
        Assert.Equal(before, Blocks);

        // A station of which the server says nothing.
        Lines.Clear();
        station = Told(new EnbPacketTestFrame().Int(3, 0, 0, 0));
        Assert.Equal((3, 0), (station.Info1B4->Field18, station.Info1B4->Rooms00.Count));
        Assert.Empty(Lines);
        station.End();
        Assert.Equal(before, Blocks);
    }

    [Fact]
    public void AMapOfNumbersGrowsAsTheStlsDoes()
    {
        uint before = Blocks;
        EnbHeapIntHashMap<int> map = default;
        map.Construct(100);
        Assert.Equal((193, 0), (map.Buckets, map.Count));
        map.Destruct();
        map.Construct(0);
        Assert.Equal((53, true), (map.Buckets, map.First() == null));
        // The newest of a bucket is first; a number that is there is only found.
        foreach (uint key in new uint[] { 1, 54, 107, 0, uint.MaxValue }) *map.FindOrAdd(key) += (int)(key & 0xFF);
        *map.FindOrAdd(54) += 1000;
        Assert.Equal((5, 1054, 107), (map.Count, *map.Find(54), *map.Find(107)));
        Assert.True(map.Find(2) == null);
        List<uint> order = [];
        for (var node = map.First(); node != null; node = map.Next(node)) order.Add(node->Key);
        Assert.Equal([0u, 107, 54, 1, uint.MaxValue], order);       // 4294967295 % 53 = 41

        // With the 54th entry there are 97 buckets, and a bucket that is moved turns round.
        for (uint key = 200; map.Count < 53; key++) map.FindOrAdd(key);
        Assert.Equal(53, map.Buckets);
        map.FindOrAdd(1);
        Assert.Equal((97, 53), (map.Buckets, map.Count));
        order.Clear();
        for (var node = map.First(); node != null; node = map.Next(node)) order.Add(node->Key);
        Assert.Equal(53, order.Distinct().Count());
        Assert.Equal(order.OrderBy(k => k % 97), order);
        foreach (uint key in order) Assert.True(map.Find(key) != null);
        map.Destruct();
        map.Construct(0);
        foreach (uint key in new uint[] { 0, 97 * 53 }) map.FindOrAdd(key);      // in one bucket before and after
        for (uint key = 1; map.Count < 54; key++) map.FindOrAdd(key);
        Assert.Equal((97, 0u, 97u * 53), (map.Buckets, map.First()->Key, map.Next(map.First())->Key));
        map.Destruct();
        Assert.Equal(before, Blocks);
    }
}
