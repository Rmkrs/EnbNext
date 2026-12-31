using System.Numerics;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The ship comes in, the player goes through the doors, the server hears where he is, nobody stands in him, and the camera stays in the room.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationDoorTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly EnbIniClass _effects = EnbEffectFactory.EffectDefinitionIni;

    // The installed effects, not those a test before this one has left.
    public EnbStationDoorTests() => EnbEffectFactory.EffectDefinitionIni = default;

    public void Dispose()
    {
        EnbEffectFactory.EffectDefinitionIni.Dispose();
        EnbEffectFactory.EffectDefinitionIni = _effects;
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static EnbStationRoom Arrive(Rig rig, Visitor client, int room, Who[]? people = null, bool ship = false, bool towed = false)
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        if (ship)
        {
            var own = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(own);
            own.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, own.BaseId, 1f);
        }

        Dock(client);
        TellAll(client, 0, [], [], people ?? []);
        client.Countdown = 0;
        client.AsksForTow13C1 = towed;
        Run(client, rig, 1);
        if (room != 0) Enter(rig, client, room);
        client.Places.Clear();
        return client.Room;
    }

    private static Vector3 At(EnbClientAvatarObject person) => new(person.F330[3], person.F330[7], person.F330[11]);

    private static void Put(EnbStationRoom room, Vector3 at)
    {
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (at.X, at.Y, at.Z);
        room.PutPlayer(in place);
    }

    /// <summary>He docks: with the fourth frame the ship is on its place and the hangar moves; at its end he stands there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheShipComesIn() => With((rig, client) =>
    {
        var hangar = Arrive(rig, client, 0, ship: true);
        Assert.True(hangar.Byte1FD);
        for (int i = hangar.Countdown1AC; i > 1; i--) Run(client, rig, 1);
        Assert.Equal((true, 1), (hangar.Byte1FD, hangar.Countdown1AC));
        Assert.Null(hangar.Ship184!.PeekScene());
        Run(client, rig, 1);
        Assert.Equal((false, true, 0), (hangar.Byte1FD, hangar.Byte200, hangar.Countdown1AC));
        Assert.Same(client.View.Scene70, hangar.Ship184.PeekScene());
        hangar.StepShip();         // the hangar has moved on since
        var bone = hangar.Mesh84.Model1C!.GetBoneTransform("ship");
        Assert.Equal((bone.M14, bone.M24, bone.M34), (hangar.Ship184.Transform.M14, hangar.Ship184.Transform.M24, hangar.Ship184.Transform.M34));
        Assert.Equal("TSD01A.TSD01A-IN", hangar.Mesh84.HAnimCombo2C!.GetAnim(0)?.GetName()?.ToUpperInvariant());
        Assert.Null(hangar.Carrier190);
        client.Places.Clear();
        for (int i = 0; i < 3000 && hangar.Byte200; i++) Run(client, rig, 1);
        Assert.False(hangar.Byte200);
        Assert.Same(client.View.Scene70, hangar.PlayerCC!.Person04!.PeekScene());
        Assert.Equal((0, 0x40 | hangar.PlayerCC.Person04.F2F4), (client.Places[0].Room, client.Places[0].Doing));
        // When his beam is over he is there like everybody.
        for (int i = 0; i < 1000 && hangar.PlayerCC.Person04.F380 != 0; i++) Run(client, rig, 1);
        Run(client, rig, 1);
        Assert.Equal(0, hangar.DoingD0);
        Assert.Equal(0, client.Places[^1].Doing & 0x40);
    });

    /// <summary>One who was towed comes in a light; it goes with the room.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeWasTowed() => With((rig, client) =>
    {
        var hangar = Arrive(rig, client, 0, ship: true, towed: true);
        while (hangar.Countdown1AC > 0) Run(client, rig, 1);
        Assert.False(client.AsksForTow13C1);
        var light = rig.Assets.GetHAnim("tsd01a.tsd01a-tele");
        Assert.Equal(light?.GetName(), hangar.Mesh84.HAnimCombo2C!.GetAnim(0)?.GetName());
        light?.ReleaseRef();
        var carrier = hangar.Carrier190!;
        Assert.Same(hangar.Ship184, carrier.RenderObject);
        Assert.Equal(hangar.Ship184!.GetBoundingSphere().Radius, carrier.Radius);
        Assert.Same(carrier, client.FindClientObjectByObjectId(carrier.ObjectId));
        var bone = hangar.Mesh84.Model1C!.GetBoneTransform("ship");
        Assert.Equal(new Vector3(bone.M14, bone.M24, bone.M34), carrier.GetPosition());
        Assert.NotEqual(0u, hangar.Tow220);
        var effect = client.FindLiveEffectById(hangar.Tow220);
        Assert.NotNull(effect);
        uint id = hangar.Tow220, own = carrier.ObjectId, lasts = effect.Duration;
        Enter(rig, client, 1);
        Assert.NotEqual(lasts, effect.Duration);            // it has its end now
        Assert.Equal(0u, hangar.Tow220);
        for (int i = 0; i < 2000 && client.FindLiveEffectById(id) is not null; i++) Run(client, rig, 1);        // at the end of its turn
        Assert.Null(client.FindLiveEffectById(id));
        Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
        Assert.Null(hangar.Carrier190);
        Assert.Null(client.FindClientObjectByObjectId(own));
    });

    /// <summary>He goes through a door: the server hears it, and the next room has him in the same place beside its door, walking.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThroughADoor() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1);
        var door = deck.Mesh84.Model1C!.GetBoneTransform("cam_door_lf_out");
        Put(deck, new Vector3(door.M14 + 6f, door.M24, door.M34));
        client.Places.Clear();
        client.Changes.Clear();
        deck.StepDoorsNow();
        Assert.Empty(client.Changes);
        Put(deck, new Vector3(door.M14 + 0.5f, door.M24 - 0.4f, door.M34));
        client.Places.Clear();
        (deck.Key214, deck.Key216, deck.Byte1B3) = (true, true, true);
        Run(client, rig, 1);
        Assert.Equal([(3, 1)], client.Changes);
        Assert.Contains(client.Places, x => (x.Room, x.Doing) == (1, 4 | deck.PlayerCC!.Person04!.F2F4));
        Assert.Equal((true, false, true, false, true), client.View.Walk1EC);
        Assert.True((new Vector3(0.45f, -0.36f, 0f) - client.View.Offset1E0).Length() < 0.5f, client.View.Offset1E0.ToString());
        Assert.True(deck.Byte21C && !deck.Key214 && !deck.Key216 && !deck.Byte1B3);
        // From here on the server hears of him in the other room alone.
        client.Places.Clear();
        deck.SendPlaceNow();
        Assert.Empty(client.Places);
        Run(client, rig, 2);
        Assert.Equal(3, client.Room.RoomAC);
        Assert.True(client.Room.Byte1B3 && client.Room.Key214, $"{client.Room.Byte1FC} {client.Room.Byte1FD} {client.Room.Byte1B3} {client.Room.Key214} {client.Room.Byte21C} {client.Room.PlayerCC!.Person04!.F380} {client.Room.PlayerCC.Person04.Way318.Count} {client.View.HasPanel} {client.View.Walk1EC} {client.Changes.Count} {client.Room.Placed1EC}");
        Enter(rig, client, 1);
        Assert.False(deck.Byte21C);
    });

    /// <summary>Whoever docked stood at (0, 0, 0), below the end of the pier and outside its railing, for the bone was asked for by a name no model has. The name comes from the installed client.exe here (00B8B4B0): in every hangar each of the
    /// places is a bone, he stands on one of them, on a floor, and by the keys alone he walks in through the door.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 0)]
    [InlineData(0, 0x40)]
    [InlineData(0, 0x80)]
    [InlineData(1, 0)]
    [InlineData(1, 0x40)]
    [InlineData(1, 0x80)]
    [InlineData(2, 0)]
    [InlineData(2, 0x40)]
    [InlineData(2, 0x80)]
    [InlineData(3, 0)]
    [InlineData(3, 0x40)]
    [InlineData(3, 0x80)]
    public void WhoDocksStandsOnThePierAndWalksIn(int whose, int look) => With((rig, client) =>
    {
        byte[] image = File.ReadAllBytes(EnbOneRetailHostTests.ClientExecutable);
        const int start = 0x00B8B4B0 - 0x400000;
        string name = System.Text.Encoding.ASCII.GetString(image, start, Array.IndexOf(image, (byte)0, start) - start);
        Assert.EndsWith("%02d", name);
        EnbGameRandom.Bdbb84.Seed = 1;
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        var own = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(own);
        own.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, own.BaseId, 1f);
        Dock(client);
        TellAll(client, whose, [look, look, look, look], [], []);
        client.Countdown = 0;
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        Run(client, rig, 1);
        var room = client.Room;
        for (int i = 0; i < 60 && !room.Byte200; i++) Run(client, rig, 1);      // his ship comes in
        Assert.Equal((0, true), (room.RoomAC, room.Byte200));
        var model = room.ExtraBC ?? room.Mesh84.Model1C!;
        string[] places = [.. Enumerable.Range(0, room.ExtraBC is null ? 5 : 0x12).Select(i => name.Replace("%02d", i.ToString("00")))];
        Assert.All(places, bone => Assert.True(model.GetBoneIndex(bone) != 0, $"{model.GetName()} has no {bone}"));
        for (int i = 0; i < 6000 && room.Byte200; i++) Run(client, rig, 1);
        Assert.False(room.Byte200);
        var person = room.PlayerCC!.Person04!;
        var at = At(person);
        Assert.Contains(places, bone => model.GetBoneTransform(bone) is var m && Vector2.Distance(new(m.M14, m.M24), new(at.X, at.Y)) < 0.01f);
        // Under each place there is a floor; the first three in the hangar of the stations of none of the three have no floor in the data, and he stands as high there as on the others. (Its second look has them.)
        var floors = places.Where(bone => model.GetBoneTransform(bone) is var m && room.IsInTheWay(new(m.M14, m.M24, m.M34 + person.F234 + 1f), new Vector3(0f, 0f, -50f), 0.5f, 4, out _)).ToArray();
        Assert.Equal(whose == 3 && look != 0x40 ? places[3..] : places, floors);
        if (floors.Any(bone => model.GetBoneTransform(bone) is var m && m.M14 == at.X && m.M24 == at.Y)) Assert.True(room.IsInTheWay(at + Vector3.UnitZ, new Vector3(0f, 0f, -3f), 0.5f, 4, out _), $"no floor under {at}");

        for (int i = 0; i < 6000 && (room.Byte1FC || person.F380 != 0 || person.Way318.Count != 0); i++) Run(client, rig, 1);
        WalksIn();
        if (floors.Length == places.Length) return;
        foreach (string bone in places)
        {
            var place = model.GetBoneTransform(bone);
            Enter(rig, client, 0);
            (room, person) = (client.Room, client.Room.PlayerCC!.Person04!);
            room.PutPlayer(in place);
            at = At(person);
            WalksIn();
        }

        // Along the way that the map of the room has to the door: turned to it, and forward; when he is held up, aside by lot.
        void WalksIn()
        {
            void Hold(int id, bool down) => Assert.True(room.OnAction(down ? id : id + 1));
            var door = room.Mesh84.Model1C!.GetBoneTransform("cam_door_fd_out");
            var shape = EnbStationRoom.ReadShape(client.View, 0)!;
            var grid = EnbStationNavigation.Build(shape.Surfaces, shape.Level);
            var way = grid.FindPath(new(at.X, at.Y), new(door.M14, door.M24), 3f, [], closest: true);
            Assert.True(way is { Length: > 0 } || !floors.Any(bone => model.GetBoneTransform(bone) is var m && Vector2.Distance(new(m.M14, m.M24), new(at.X, at.Y)) < 0.01f), $"no way from {at}");
            var lot = new Random(5);
            var last = At(person);
            double other = 0;
            for (int i = 0, aside = 0; i < 12000 && client.Room.RoomAC == 0 && !room.Byte1FD; i++)
            {
                var here = At(person);
                if (i % 30 == 29)
                {
                    if (aside <= 0 && (here - last).Length() < 0.5f) (aside, other) = (lot.Next(10, 40), lot.NextDouble() * Math.Tau);
                    last = here;
                }

                int near = way is null or { Length: 0 } ? 0 : Enumerable.Range(0, way.Length).MinBy(k => Vector2.DistanceSquared(way[k], new(here.X, here.Y)));
                var aim = way is not null && near + 6 < way.Length ? way[near + 6] : new Vector2(door.M14, door.M24);
                double to = aside-- > 0 ? other : Math.Atan2(aim.Y - here.Y, aim.X - here.X);
                double turn = Math.IEEERemainder(to - Math.Atan2(person.F330[4], person.F330[0]), Math.Tau);
                Hold(0x23, turn > 0.1);          // Turn Left
                Hold(0x25, turn < -0.1);         // Turn Right
                Hold(0x21, Math.Abs(turn) < 0.6); // Move Forward
                Run(client, rig, 1);
            }

            for (int i = 0; i < 600 && client.Room.RoomAC == 0; i++) Run(client, rig, 1);
            Assert.True(client.Room.RoomAC == 1, $"from {at} he came to {At(person)}, the door is at ({door.M14}, {door.M24}, {door.M34})");
        }
    });

    /// <summary>In the stations of all four kinds he walks through every door, from more than one side, and can walk on behind it: where he stands there says how he came to the door before (0063FCB0). (12 looks of the rooms, 60 ways through each door by lot: nowhere stuck.)</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ThroughEveryDoor(int whose) => With((rig, client) =>
    {
        (int Room, string Bone, int To)[] ways = [(0, "cam_door_fd_out", 1), (1, "cam_door_lf_out", 3), (1, "cam_door_bk_out", 0), (1, "cam_door_rt_out", 2), (2, "cam_door_lf_out", 1), (3, "cam_door_rt_out", 1)];
        var lot = new Random(5);
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, whose, [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        Enter(rig, client, 1);
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);

        void Free()
        {
            bool Moved() => client.Room is { Byte1FC: false, Byte1FD: false, Byte1FE: false, Byte1FF: false, Byte200: false, Byte201: false } room && room.PlayerCC?.Person04 is { F380: 0 } person && person.Way318.Count == 0;
            for (int i = 0; i < 6000 && !Moved(); i++) Run(client, rig, 1);        // the hangar lets his ship in first
            Assert.True(Moved());
        }

        void Step(double heading)
        {
            float[] at = client.Room.PlayerCC!.Person04!.F330;
            float c = (float)Math.Cos(heading), s = (float)Math.Sin(heading);
            (at[0], at[1], at[4], at[5]) = (c, -s, s, c);
            client.Room.Key214 = true;
            Run(client, rig, 1);
        }

        foreach (var way in ways)
            for (int side = -1; side <= 1; side++)
            {
                // By lot he can also get to another door, or not round what is in the way: then once more.
                for (int tries = 0; tries < 12 && (tries == 0 || client.Room.RoomAC != way.To); tries++)
                {
                    client.View.Offset1E0 = default;
                    Enter(rig, client, way.Room == 1 ? 0 : 1);
                    Enter(rig, client, way.Room);
                    Free();
                    var door = client.Room.Mesh84.Model1C!.GetBoneTransform(way.Bone);
                    var to = new Vector3(door.M14, door.M24, door.M34) + (way.Bone.Contains("_fd_") || way.Bone.Contains("_bk_") ? Vector3.UnitY : Vector3.UnitX) * 3f * side;
                    Vector3 last = At(client.Room.PlayerCC!.Person04!);
                    double other = 0;
                    for (int i = 0, aside = 0; i < 3000 && client.Room.RoomAC == way.Room; i++)
                    {
                        var at = At(client.Room.PlayerCC!.Person04!);
                        if (i % 20 == 19)
                        {
                            // Something is in the way: round it by lot.
                            if (aside <= 0 && (at - last).Length() < 0.5f) (aside, other) = (lot.Next(20, 120), lot.NextDouble() * Math.Tau);
                            last = at;
                        }

                        Step(aside-- > 0 ? other : Math.Atan2(to.Y - at.Y, to.X - at.X));
                    }
                }

                Assert.True(client.Room.RoomAC == way.To, $"{way} {side}: {client.Room.RoomAC}");
                Run(client, rig, 2);
                Free();
                var from = At(client.Room.PlayerCC!.Person04!);
                float far = 0f;
                for (int i = 0; i < 320 && far < 1.5f && client.Room.RoomAC == way.To; i++)
                {
                    Step(i / 40 * Math.PI / 4);
                    far = Math.Max(far, client.Room.RoomAC == way.To ? (At(client.Room.PlayerCC!.Person04!) - from).Length() : 99f);
                }

                Assert.True(far >= 1.5f, $"{way} {side}: he stands still at {from}, beside the door by {client.View.Offset1E0}");
                client.Room.StandStill();
            }
    });

    /// <summary>After every change of room, also one no door leads to, he is in the scene, in the room that is shown; without a door he stands at the first one, wherever he stood before.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HeIsThereInEveryRoom(int whose) => With((rig, client) =>
    {
        string[] first = ["cam_door_fd_in", "cam_door_fd_in", "cam_door_lf_in", "cam_door_rt_in"];
        var doors = new Dictionary<(int, int), string> { [(0, 1)] = "cam_door_bk_in", [(1, 0)] = "cam_door_fd_in", [(1, 2)] = "cam_door_lf_in", [(1, 3)] = "cam_door_rt_in", [(2, 1)] = "cam_door_rt_in", [(3, 1)] = "cam_door_lf_in" };
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, whose, [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        for (int i = 0; i < 6000 && client.Room is not { Byte1FD: false, Byte200: false }; i++) Run(client, rig, 1);
        for (int from = 0; from < 4; from++)
            for (int to = 0; to < 4; to++)
            {
                if (from == to) continue;
                Enter(rig, client, from);
                client.View.Offset1E0 = new Vector3(2f, 1f, 0f);
                Enter(rig, client, to);
                var person = client.Room.PlayerCC!.Person04!;
                Assert.Equal(to, client.Room.RoomAC);
                Assert.True(ReferenceEquals(client.View.Scene70, person.PeekScene()), from + " to " + to);
                bool door = doors.TryGetValue((from, to), out string? name);
                var bone = client.Room.Mesh84.Model1C!.GetBoneTransform(name ?? first[to]);
                var beside = new Vector2(person.F330[3] - bone.M14, person.F330[7] - bone.M24);
                Assert.True(door ? (beside - new Vector2(2f, 1f)).Length() < 1f : beside.Length() < 0.01f, from + " to " + to + ": " + beside);
            }
    });

    /// <summary>While he moves the server hears where he is twice in a second, and at once when he begins.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhereHeIs() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1);
        var person = deck.PlayerCC!.Person04!;
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        Run(client, rig, 30);
        client.Places.Clear();
        Run(client, rig, 30);
        Assert.Empty(client.Places);
        deck.Key216 = true;        // he turns
        Run(client, rig, 2);
        var told = Assert.Single(client.Places);
        Assert.Equal((1, person.F2F4), (told.Room, told.Doing));
        uint before = rig.Now;
        float heading = 0f;
        while (client.Places.Count < 5)
        {
            heading = (float)Math.Atan2(person.F330[4], person.F330[0]);        // it is told before he moves on
            Run(client, rig, 1);
        }

        Assert.InRange((int)(rig.Now - before), 1900, 2300);
        Assert.Equal(At(person), client.Places[^1].Place);
        Assert.Equal(heading, client.Places[^1].Heading);
        person.SetRuns(true);
        client.Places.Clear();
        deck.SendPlaceNow();
        Assert.Equal(1, client.Places[0].Doing);
    });

    /// <summary>00641FA0 raw: the squares are added in one order for the room and in another for the other players; near a whole number that is another place in the list.</summary>
    [Fact]
    public void InWhichOrder()
    {
        int found = 0;
        for (int i = 0; i < 400000; i++)
        {
            // Lengths near a whole number: only there a last bit makes another place.
            var way = Vector3.Normalize(new Vector3(1f + i * 0.0137f % 5f, 1f + i * 0.0311f % 7f, 1f + i * 0.0073f % 3f));
            var d = way * (5 + i % 40);
            float xx = d.X * d.X, yy = d.Y * d.Y, zz = d.Z * d.Z, ofRoom = xx + zz, ofOthers = zz + yy;
            int room = (int)MathF.Sqrt(ofRoom + yy), others = (int)MathF.Sqrt(ofOthers + xx);
            if (room == others) continue;
            found++;
            Assert.Equal((room, others), (EnbStationRoom.SortOf(d, false), EnbStationRoom.SortOf(d, true)));
        }

        Assert.NotEqual(0, found);
        Assert.Equal((1, 999), (EnbStationRoom.SortOf(default, false), EnbStationRoom.SortOf(new Vector3(5000f), true)));
    }

    /// <summary>What is nearer to him is pressed first; and nobody is nearer than five.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NearAndFar() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1, [.. Enumerable.Range(0, 14).Select(i => new Who(1, i, 8, 0, "somebody", "A", "B"))]);
        var one = deck.People13C.First(x => x?.Person04 is not null)!;
        var where = one.Person04!.Transform;
        Put(deck, new Vector3(where.M14 + 3f, where.M24, where.M34));
        deck.SortByDistance();
        Assert.Equal(3, one.Gadget14!.Sort0C);
        for (int i = 0; i < 4; i++)
        {
            if (deck.Doors118[i] is not { } door) continue;
            var at = door.Object30!.Transform;
            Assert.Equal(Math.Clamp((int)(new Vector3(at.M14, at.M24, at.M34) - At(deck.PlayerCC!.Person04!)).Length(), 1, 999), door.Sort0C);
        }

        foreach (var other in deck.People13C.Where(x => x is not null && x != one)) other!.Person04!.SetPosition(new Vector3(1000f, 1000f, 0f));
        deck.PlayerCC!.Person04!.F330[11] = where.M34;
        deck.PlayerCC.Person04.SetPosition(new Vector3(where.M14 + 3f, where.M24, where.M34));
        deck.KeepApartNow();
        var now = At(deck.PlayerCC!.Person04!);
        Assert.True(MathF.Abs((now - new Vector3(where.M14, where.M24, where.M34)).Length() - 5f) < 0.001f, now.ToString());
        Assert.True(now.X > where.M14 + 3f);
        // In the middle of him: there is no direction, and he stays.
        Put(deck, new Vector3(where.M14, where.M24, where.M34));
        deck.PlayerCC.Person04!.F330[11] = where.M34;         // not where the floor has him
        deck.PlayerCC.Person04.SetPosition(new Vector3(where.M14, where.M24, where.M34));
        foreach (var other in deck.People13C.Where(x => x is not null && x != one)) other!.Person04!.SetPosition(new Vector3(1000f, 1000f, 0f));
        deck.KeepApartNow();
        Assert.Equal(new Vector3(where.M14, where.M24, where.M34), At(deck.PlayerCC.Person04));
    });

    /// <summary>A wall between him and the camera brings it nearer, half the way with each frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraStaysInTheRoom() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1);
        var person = deck.PlayerCC!.Person04!;
        person.F2F5 = 1;
        var from = At(person) + new Vector3(0f, 0f, person.F234 + 2f);
        // As far as there is a wall, whichever way that is.
        var way = Enumerable.Range(0, 16).Select(i => new Vector3(MathF.Cos(i * MathF.PI / 8f), MathF.Sin(i * MathF.PI / 8f), 0f) * 300f).First(x => deck.IsWallBetween(from, from + x));
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (from.X + way.X, from.Y + way.Y, from.Z);
        var before = deck.Camera1BC;
        var one = deck.KeepCameraNow(place);
        EnbMatrix3D now = default;
        for (int i = 0; i < 40; i++) now = deck.KeepCameraNow(place);
        var at = new Vector3(now.M14, now.M24, now.M34);
        Assert.True((at - from).Length() < 290f && (at - from).Length() > 0.1f, $"{from} {at}");
        Assert.False(deck.IsWallBetween(from, at));
        Assert.True((new Vector3(one.M14 - before.M14, one.M24 - before.M24, one.M34 - before.M34) * 2f - (at - new Vector3(before.M14, before.M24, before.M34))).Length() < 0.01f, $"{one} {before}");
        Assert.True((Vector3.Normalize(at - from) - Vector3.Normalize(way)).Length() < 0.01f);
        // With nothing between it is where it belongs, at once.
        (place.M14, place.M24) = (from.X + 0.01f, from.Y);
        Assert.Equal(place, deck.KeepCameraNow(place));
        Assert.Equal(place, deck.Camera1BC);
    });

    /// <summary>"/starbase reset".</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSafeSpot() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1);
        var bone = deck.Mesh84.Model1C!.GetBoneTransform("safe_spot");
        ((EnbNext.Engine.Packets.IEnbServerRoom)deck).GoToSafeSpot00640150();
        var person = deck.PlayerCC!.Person04!;
        Assert.Equal(new Vector3(bone.M14, bone.M24, bone.M34), At(person));
        Assert.Equal(At(person), Assert.Single(client.Places).Place);
        // It is turned about the upright axis alone.
        var f = person.F330;
        Assert.True(MathF.Abs(f[0] * f[0] + f[4] * f[4] - (bone.M11 * bone.M11 + bone.M21 * bone.M21)) < 0.001f);
        Assert.Equal((bone.M31, bone.M32, bone.M33), (f[8], f[9], f[10]));
        Assert.NotEqual((bone.M11, bone.M21), (f[0], f[4]));
    });

    /// <summary>A frame in which he walks, and one in which he stands, make nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameMakesNothing() => With((rig, client) =>
    {
        var deck = Arrive(rig, client, 1);
        client.Quiet = true;
        Run(client, rig, 4000);         // until he has done each of the things he does while he stands
        EnbAllocations.None(100, () => Run(client, rig, 1));
        deck.Key216 = true;
        Run(client, rig, 300);
        EnbAllocations.None(100, () => { deck.Key216 = true; Run(client, rig, 1); });
    });
}
