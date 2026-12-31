using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The rooms of a station (ui_starbase.cpp), made by the view of a whole client from the server's packet 0x52 on, with the installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationRoomTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    /// <summary>The client of the game with the view and the rooms of the game; it notes what the server is told of the windows.</summary>
    internal sealed class Visitor : Guest, IEnbInterfaceClient
    {
        public readonly List<int> Triggers = [];
        public readonly List<bool> Tells = [];
        public readonly List<(int Kind, string Text)> Heard = [];
        void IEnbInterfaceClient.OpenTell00744E70(bool reply) => Tells.Add(reply);
        public override void AddChatMessage(int kind, byte* text, bool plain)
        {
            Heard.Add((kind, Encoding.Latin1.GetString(new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text)))));
            base.AddChatMessage(kind, text, plain);
        }

        public readonly List<(int Room, float Heading, Vector3 Place, int Doing)> Places = new(1000);
        public readonly List<(int To, int From)> Changes = [];
        public bool Quiet;
        void IEnbInterfaceClient.SendStationPlace(int room, float heading, Vector3 place, int doing)
        {
            if (!Quiet) Places.Add((room, heading, place, doing));
        }

        void IEnbInterfaceClient.SendRoomChange(int to, int from) => Changes.Add((to, from));
        void IEnbInterfaceClient.SendUiTrigger(int what) => Triggers.Add(what);
        bool IEnbInterfaceClient.IsStateCurrent() => true;       // it has no task here
        protected override EnbStationView NewStationView(int station) => new(this, station);
        public EnbStationView View => (EnbStationView)CockpitView135C!;
        public EnbStationRoom Room => (EnbStationRoom)View.Shown60!;
    }

    internal static void With(Action<Rig, Visitor> body) => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new Visitor());
        client.IsLoading = false;
        client.SetMode(0);
        Run(client, rig, 2);
        rig.Said.Clear();
        body(rig, client);
        EnbSClientSequenceTests.End(client);
    });

    internal static void Run(EnbSClient client, Rig rig, int frames) => EnbSClientSequenceTests.Run(client, rig, frames);

    internal readonly record struct Who(int Room, int Slot, int Role, int Kind, string Name, string First, string Last);

    /// <summary>0x52, with the places and the people in the rooms.</summary>
    internal static void TellAll(EnbSClient client, int whose, int[] flags, (int Room, int Slot, int Kind)[] places, Who[] people, int rooms = 5)
    {
        var body = new EnbPacketTestFrame().Int(whose, rooms);
        for (int i = 0; i < rooms; i++) body.Int(i, i < flags.Length ? flags[i] : 0, BitConverter.SingleToInt32Bits(50f), BitConverter.SingleToInt32Bits(900f)).Float(0.25f, 0.5f, 0.75f);
        body.Int(places.Length);
        foreach (var (room, slot, kind) in places) body.Int(room, slot, kind, 99);
        body.Int(people.Length);
        var looks = EnbClientAvatarData.CreateDefault(2, 0, 0);
        foreach (var who in people)
        {
            body.Int(who.Room, who.Slot, 500 + who.Slot, who.Role, who.Kind, who.Name.Length).Chars(who.Name);
            body.Byte(Name(who.First)).Byte(Name(who.Last)).Byte(looks.Bytes[0x08..0x0E]).Byte(looks.Bytes[0x10..0x2E]).Byte(looks.Bytes[0x30..0xAC]).Text(Encoding.Latin1.GetString(looks.Text ?? [])).Byte(looks.Bytes[0xAC..0xD4]);
        }

        Packet(client, 0x52, body);

        static byte[] Name(string name)
        {
            byte[] place = new byte[EnbClientAvatarData.NameSize];
            Encoding.Latin1.GetBytes(name).CopyTo(place, 0);
            return place;
        }
    }

    internal static string Text(EnbInterfaceTextElementRenderObj? text) => Encoding.Latin1.GetString(text!.Text.Text).TrimEnd('\0');
    private static EnbRenderObjClass Model(EnbStationRoom room) => room.Mesh84.Model1C!;

    // What hangs on a bone, by the names.
    private static string[] On(EnbRenderObjClass model, string bone)
    {
        int index = model.GetBoneIndex(bone);
        Assert.NotEqual(0, index);
        var names = new List<string>();
        for (int i = 0; i < model.GetNumSubObjectsOnBone(index); i++)
        {
            var part = model.GetSubObjectOnBone(i, index)!;
            string name = part.GetName()!.ToLowerInvariant();
            if (!name.Contains('.') && !char.IsDigit(name[0])) names.Add(name);     // not the parts of the model itself
            part.ReleaseRef();
        }

        return [.. names];
    }

    private static int FindSlot(EnbRenderObjClass model, string format, int from = 0)
    {
        for (int i = from; i < 14; i++)
            if (model.GetBoneIndex(string.Format(System.Globalization.CultureInfo.InvariantCulture, format, i)) != 0) return i;
        return -1;
    }

    internal static void Enter(Rig rig, Visitor client, int room)
    {
        client.View.ChangeRoom(room);
        Run(client, rig, 1);
        Assert.Equal((room, room), (client.View.Shown50, client.Room.RoomAC));
    }

    /// <summary>The main deck of a station of the Jenquai: who belongs there stands on his bone, hidden texts say who he is, a trader has his booth, the black market is a booth alone; a terminal has its picture; a door leads to each room there is, with its sign, and is a wall
    /// where there is none. All of it goes with the room.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachThingIsWhereTheModelHasItsBone() => With((rig, client) =>
    {
        Dock(client);
        // Which bones there are says the model.
        var deck = rig.Assets.CreateRenderObj("jbar01_h")!;
        int first = FindSlot(deck, "avatar{0:00}"), second = FindSlot(deck, "avatar{0:00}", first + 1), third = FindSlot(deck, "avatar{0:00}", second + 1), place = FindSlot(deck, "terminal{0:00}");
        Assert.True(first >= 0 && second > first && third > second && place is >= 0 and < 4, $"{first} {second} {third} {place}");
        int none = Enumerable.Range(0, 14).FirstOrDefault(i => deck.GetBoneIndex($"avatar{i:00}") == 0, -1);
        deck.ReleaseRef();
        Who[] people = [new(1, first, 8, 0, "Barkeeper", "Moe", "Tender"), new(1, second, 3, 0, "Trader", "Ann", ""), new(1, third, 7, 0, "Smuggler", "X", ""), .. none < 0 ? Array.Empty<Who>() : [new(1, none, 8, 0, "Nobody", "No", "Body")]];
        // No lounge: four rooms, 0, 1 and 2, with the lounge of the players left out.
        TellAll(client, 1, [0, 0x0C, 0x80, 0], [(1, place, 3)], people);
        Run(client, rig, 1);
        Enter(rig, client, 1);
        var room = client.Room;
        var model = Model(room);
        Assert.Equal(("JBAR01_H", 0x224u), (model.GetName()!.ToUpperInvariant(), 0x224u));
        Assert.True((model.Bits & EnbRenderObjBits.NoLodPrepare) != 0);
        Assert.Same(client.View.Scene70, model.PeekScene());

        // The people.
        var barkeeper = room.People13C[first]!;
        var person = barkeeper.Person04!;
        var bone = model.GetBoneTransform($"avatar{first:00}");
        Assert.Equal((bone.M11, bone.M12, bone.M13, bone.M14, bone.M34), (person.F330[0], person.F330[1], person.F330[2], person.F330[3], person.F330[11]));
        Assert.Equal((bone.M21, bone.M22, bone.M23, bone.M24), (person.F330[4], person.F330[5], person.F330[6], person.F330[7]));
        Assert.Equal((bone.M31, bone.M32, bone.M33), (person.F330[8], person.F330[9], person.F330[10]));
        Assert.Equal(1, person.F204);
        Assert.Same(client.View.Scene70, person.PeekScene());
        Assert.NotEqual(0, client.View.Scene70!.Environments.Count);         // each of them has a light of his own
        Assert.Equal(("Moe Tender", "Barkeeper", true, true), (Text(barkeeper.Name0C), Text(barkeeper.Guild10), barkeeper.Name0C!.IsHidden(), barkeeper.Guild10!.IsHidden()));
        Assert.Same(person.F2BC, barkeeper.Gadget14!.Object30);
        Assert.Same(client.View.Scene70, barkeeper.Gadget14.Layer38.Scene1C);
        Assert.Equal(0x400u, barkeeper.Gadget14.Flags2C & 0x400);

        var trader = room.People13C[second]!;
        Assert.Equal(("Ann", "Trader"), (Text(trader.Name0C), Text(trader.Guild10)));
        Assert.Equal(["vb_consumable"], On(model, $"avatar{second:00}"));
        Assert.Empty(On(model, $"avatar{first:00}"));
        var smuggler = room.People13C[third]!;
        Assert.Null(smuggler.Person04);
        Assert.Equal(["vb_blackmkt"], On(model, $"avatar{third:00}"));
        Assert.Equal("vb_blackmkt", smuggler.Gadget14!.Object30!.GetName(), ignoreCase: true);
        if (none >= 0) Assert.Null(room.People13C[none]);
        Assert.Equal(3, room.People13C.Count(x => x is not null));

        // The terminal for jobs.
        Assert.Equal(["j_monitor", "ico_jobs"], On(model, $"terminal{place:00}"));
        Assert.Equal(1, room.Terminals108.Count(x => x is not null));
        Assert.Same(room.Terminals108[place], room.TerminalsF8[place]!.Object30);
        Assert.Same(room.Layer88.Scene1C, room.TerminalsF8[place]!.Layer38.Scene1C);

        // The doors: left the lounge, behind the hangar, to the right the bazaar with its flag 7. In front there never was one.
        Assert.Equal(["jbar08_h"], On(model, "door_forward"));
        Assert.Equal(["jbar06", "sn_npclounge"], On(model, "door_left"));
        Assert.Equal(["jbar06", "sn_hangar"], On(model, "door_back"));
        Assert.Equal(["jbar06", "sn_const"], On(model, "door_right"));
        Assert.Null(room.Doors118[0]);
        for (int i = 1; i < 4; i++)
        {
            Assert.Same(room.Doors128[i], room.Doors118[i]!.Object30);
            Assert.False(room.Doors118[i]!.IsEnabled());        // until somebody stands before it
        }

        // The bar and the tables, by the flags 2 and 3.
        int tables = 0;
        while (model.GetBoneIndex($"table{tables:00}") != 0) Assert.Contains("jbar07", On(model, $"table{tables++:00}"));
        Assert.Equal(model.GetBoneIndex("bar") != 0, model.GetBoneIndex("bar") != 0 && On(model, "bar").Contains("jbar05"));
        Assert.Equal(1 + 1 + 3 + 1 + tables, room.Parts194.Count);
        Assert.All(room.Parts194, part => Assert.False(part.IsHidden()));
        Assert.Equal(["419", "419", "368"], rig.Said);       // the player has no ship (00728330), for each room; a booth has no name (00633180)
    });

    /// <summary>Open and closed: what there is of it on the screen; and what the server hears.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARoomIsOpenedAndClosed() => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        Assert.Empty(client.Triggers);
        TellAll(client, 0, [0x100, 0x40, 0, 4], [(0, 0, 0), (0, 1, 5)], [new(0, 0, 8, 0, "Guard", "Bob", ""), new(1, 0, 8, 0, "", "Eve", "")]);
        client.Countdown = 0;
        Run(client, rig, 1);
        var view = client.View;
        var hangar = client.Room;
        Assert.Equal([0x1F], client.Triggers);
        Assert.Equal((true, 4), (hangar.Byte1FD, hangar.Countdown1AC));      // he has just docked
        Assert.Equal((-1, -1, -1), (hangar.ChosenC0, hangar.SpeakerC4, hangar.FieldC8));
        Assert.Equal((1000, false), (hangar.FloorB8!.Sort0C, EnbMeshModelClass.PriGradientFix));
        Assert.Equal(1 + 2 + hangar.People13C.Count(x => x is not null) + hangar.Doors118.Count(x => x is not null), hangar.Gadgets64.Count);
        Assert.Equal("textra_hangar", hangar.ExtraBC!.GetName(), ignoreCase: true);
        Assert.Same(Model(hangar), hangar.ExtraBC.GetContainer());
        Assert.True(view.Scene70!.GetFogEnable());
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), view.Scene70.GetFogColor());
        Assert.False(view.AnimationIsOver(1));
        // The terminals of the hangar hang on the wall.
        Assert.Equal(["t_wall_term", "ico_refinery"], On(hangar.ExtraBC, "wallterm00"));
        Assert.Equal(["t_wall_term", "ico_ship_con"], On(hangar.ExtraBC, "wallterm01"));
        // The camera stands where the bone is, with the third person.
        var player = hangar.PlayerCC!;
        Assert.Equal(("Jenna", "", -1), (Text(player.Name0C), Text(player.Guild10), player.Rank34));
        static Vector3 Rgb(Vector4 colour) => new(colour.X, colour.Y, colour.Z);
        Assert.Equal((new Vector3(0.33f, 0.33f, 0.99f), new Vector3(0.33f, 0.33f, 0.99f)), (Rgb(player.Name0C!.Colour494), Rgb(player.Name0C.Colour4A4)));
        Assert.Same(client.FindAvatar(9), player.Person04);
        Assert.Equal(client.Options!.GetBoolean("Starbase_Third_Person_Mode"u8), player.Person04!.F2F5 != 0);
        Assert.Equal(2, ((EnbInterfaceMouse)client.Mouse!).Picture0C);
        Assert.All(hangar.Moving1A0, part => Assert.Same(Model(hangar), part.GetContainer()));
        var guard = hangar.People13C[0];

        // To the main deck, in its second look.
        client.Triggers.Clear();
        Enter(rig, client, 1);
        var deck = client.Room;
        Assert.Equal([0x20, 0x25], client.Triggers);
        Assert.False(hangar.Open7C);
        Assert.Null(Model(hangar).PeekScene());
        Assert.All(hangar.Moving1A0, part => Assert.Null(part.GetContainer()));
        Assert.All(hangar.Parts194, part => Assert.True(part.IsHidden()));
        if (guard is not null) Assert.Equal((null, null, null), (guard.Name0C, guard.Guild10, guard.Person04!.PeekScene()));
        Assert.True(player.Name0C.IsHidden());
        Assert.Equal((0, 1), (player.Person04.F230, player.Person04.F36C));       // it is the same person who came in there
        Assert.True(!view.Scene70.GetFogEnable() && view.AnimationIsOver(1));
        Assert.Equal((false, 0), (deck.Byte1FD, deck.Countdown1AC));
        Assert.Null(deck.ExtraBC is null ? null : deck.ExtraBC.PeekScene() == view.Scene70 ? null : deck.ExtraBC);

        Assert.Same(view.Layer80.Scene1C, deck.Layer88.Scene1C);
        deck.SetView(view, false);
        Assert.Same(view.Layer80.Scene1C, deck.Layer88.Scene1C);

        // A window opens over it: nothing can be pressed.
        ((EnbInterfaceMouse)client.Mouse!).SetPicture00515120(0x12);
        deck.Leave();
        Assert.Equal(2, ((EnbInterfaceMouse)client.Mouse!).Picture0C);
        Assert.True(deck.Byte1FD && deck.People13C.All(x => x?.Gadget14?.IsEnabled() != true) && deck.TerminalsF8.All(x => x?.IsEnabled() != true));
        Assert.All(new[] { hangar.TerminalsF8[0]!, hangar.TerminalsF8[1]! }, x => x.SetEnabled(true));
        hangar.Leave();
        Assert.True(!hangar.TerminalsF8[0]!.IsEnabled() && !hangar.TerminalsF8[1]!.IsEnabled());
        // And back: the same room.
        client.Triggers.Clear();
        Enter(rig, client, 0);
        Assert.Same(hangar, client.Room);
        Assert.Equal([0x26, 0x1F], client.Triggers);
        Assert.All(hangar.Parts194, part => Assert.False(part.IsHidden()));
        Assert.All(hangar.Moving1A0, part => Assert.Same(Model(hangar), part.GetContainer()));
        ((EnbInterfaceMouse)client.Mouse!).SetPicture00515120(0x12);
        Enter(rig, client, 2);
        Assert.NotEqual(0x12, ((EnbInterfaceMouse)client.Mouse!).Picture0C);
        Assert.False(client.Room.InfoB4->Has04[2]);     // the third room is the bazaar and the fourth the lounge; in between, in the data, their kinds are 3 and 2
        Enter(rig, client, 3);
        Assert.True(client.Room.InfoB4->Has04[2]);
        Assert.Equal([0x26, 0x1F, 0x20, 0x23, 0x24, 0x21], client.Triggers);
        // The station goes, and with it the room on the screen: it says once more that it closes, as in retail.
        client.Triggers.Clear();
        client.CloseStation(false, 5, 0);
        Assert.Equal([0x22, 0x20, 0x26, 0x22, 0x24], client.Triggers);
    });

    /// <summary>What moves in a room ("..._1md" and on) is in it while it is open, and plays round and round; each look of a room has its own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatMovesInARoom() => With((rig, client) =>
    {
        bool Is(string name)
        {
            var found = rig.Assets.CreateRenderObj(name);
            found?.ReleaseRef();
            return found is not null;
        }

        List<string> all = [];
        int looks = 0;
        for (int whose = 0; whose < 4; whose++)
            for (int look = 1; look <= 3; look++)
            {
                Dock(client);
                int flags = look switch { 3 => 0xC0, 2 => 0x40, _ => 0 };
                TellAll(client, whose, [flags, flags, flags, flags], [], []);
                Run(client, rig, 1);
                for (int room = 0; room < 4; room++)
                {
                    string name = EnbStationView.ModelOf(room, whose) + (look == 1 ? "" : look.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    int count = 0;
                    while (Is($"{name}_{count + 1}md")) count++;
                    if (count != 0) (looks, _) = (looks | 1 << look, 0);
                    if (count != 0) all.Add($"{name}:{count}");
                    if (client.View.Shown50 != room) Enter(rig, client, room);
                    var parts = client.Room.Moving1A0;
                    Assert.Equal((name, count), (name, parts.Count));
                    for (int i = 0; i < count; i++)
                    {
                        Assert.Equal($"{name}_{i + 1}md", parts[i].GetName(), ignoreCase: true);
                        Assert.Same(Model(client.Room), parts[i].GetContainer());
                        Assert.Equal(Is($"{name}_{i + 1}md"), parts[i].PeekAnimation() is not null);
                    }
                }

                Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
                Run(client, rig, 1);
            }

        Assert.True(all.Count > 0 && (looks & 0b1010) != 0, string.Join(' ', all));
    });

    /// <summary>The bones of the people in all the rooms there are: whoever has none is left out, the others stand as high as it, with a shadow; their gadgets are behind the windows and have the layer of the room, a booth's is not behind.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoStandsThere() => With((rig, client) =>
    {
        int high = 0;
        for (int whose = 0; whose < 4; whose++)
        {
            Dock(client);
            TellAll(client, whose, [], [], [.. Enumerable.Range(1, 3).SelectMany(r => Enumerable.Range(0, 14).Select(i => new Who(r, i, i == 0 ? 7 : 8, 0, "Host", "Moe", "")))]);
            Run(client, rig, 1);
            for (int r = 1; r < 4; r++)
            {
                Enter(rig, client, r);
                var room = client.Room;
                var model = Model(room);
                for (int i = 0; i < 14; i++)
                {
                    if (model.GetBoneIndex($"avatar{i:00}") == 0)
                    {
                        Assert.Null(room.People13C[i]);
                        continue;
                    }

                    var occupant = room.People13C[i]!;
                    Assert.Same(client.View.Scene70, occupant.Gadget14!.Layer38.Scene1C);
                    Assert.Equal(i == 0 ? 0u : 0x2000u, occupant.Gadget14.Flags2C & 0x2000);
                    if (i == 0) continue;
                    float z = model.GetBoneTransform($"avatar{i:00}").M34;
                    if (z != 0f) high++;
                    Assert.Equal(z, occupant.Person04!.F330[11]);
                    Assert.NotNull(occupant.Person04.F2C4);
                }
            }

            Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
            Run(client, rig, 1);
        }

        Assert.NotEqual(0, high);         // and in the installed rooms nobody is without a bone
    });

    /// <summary>What stands of the player's own guild: his ship says it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisGuild() => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        client.SetShipObjectId(9);
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        Set(&data->GuildName, "Traders");
        Set(&data->GuildRankName, "Officer");
        data->GuildRank.Value = (EnbGuildRank)3;
        data->SameGuildTagColor.Value = new() { X = 0.25f, Y = 0.5f, Z = 0.75f };
        data->OtherGuildTagColor.Value = new() { X = 0.25f, Y = 0.5f, Z = 0.75f };
        Dock(client);
        TellAll(client, 0, [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        Enter(rig, client, 1);
        var player = client.Room.PlayerCC!;
        EnbHeapString tag = default;
        tag.Construct();
        ship.GetGuildTag(ref tag);
        string expected = Encoding.Latin1.GetString(tag.Span);
        tag.Destruct();
        var colour = new Vector3(9f);
        bool has = ship.GetGuildTagColour(ref colour);
        Assert.NotEqual("", expected);
        Assert.Equal((expected, 3), (Text(player.Guild10), player.Rank34));
        Assert.True(has && colour != default, colour.ToString());
        Assert.Equal(colour, new Vector3(player.Guild10!.Colour494.X, player.Guild10.Colour494.Y, player.Guild10.Colour494.Z));

        // The room closes: he is as he was before he came.
        var who = player.Person04!;
        (who.F230, who.F36C) = (0, 1);
        client.Room.Close();
        Assert.Equal((1, 0), ((int)who.F230, (int)who.F36C));
        Assert.Null(who.PeekScene());

        static void Set(EnbAuxDataString* text, string to)
        {
            EnbRuntimeHeap.Free(text->Value);
            fixed (byte* p = Encoding.Latin1.GetBytes(to + "\0")) text->Value = EnbRuntimeHeap.StrDup(p);
        }
    });

    /// <summary>With the room goes what moved in it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WithTheRoomTheyGo() => With((rig, client) =>
    {
        int seen = 0;
        for (int whose = 0; whose < 4 && seen == 0; whose++)
        {
            Dock(client);
            TellAll(client, whose, [0x40, 0x40, 0x40, 0x40], [], []);
            Run(client, rig, 1);
            for (int r = 0; r < 4; r++)
            {
                if (client.View.Shown50 != r) Enter(rig, client, r);
                if (client.Room.Moving1A0.Count == 0) continue;
                seen++;
                var part = client.Room.Moving1A0[0];
                part.AddRef();
                var moves = part.PeekAnimation();
                int holds = moves?.RefCount ?? 0;
                Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
                Run(client, rig, 1);
                Assert.Equal(1, part.RefCount);
                Assert.Equal((2, 0), (holds, moves!.RefCount));          // the part and the asset manager, which lets go of what nobody uses
                part.ReleaseRef();
                return;
            }

            Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
            Run(client, rig, 1);
        }

        Assert.NotEqual(0, seen);
    });

    /// <summary>The player's ship: a gadget as large as its place, and it stands in the hangar when he comes back to it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisShipIsInTheHangar() => With((rig, client) =>
    {
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        var robj = rig.Assets.CreateRenderObj("tsd01a_1md") ?? rig.Assets.CreateRenderObj("jbar06")!;
        ship.SetRenderObj(robj, ship.BaseId, 1f);
        Dock(client);
        TellAll(client, 0, [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        var hangar = client.Room;
        Assert.Same(ship.RenderObject, hangar.Ship184);
        Assert.Equal("ship_extents00", hangar.Ship180!.Object30!.GetName()!.Split('.')[^1], ignoreCase: true);
        Assert.Null(hangar.Ship184!.PeekScene());           // it comes in later
        AtBone(client, hangar, "camera_3rd");
        // Its gadget is a little smaller than the place in the model.
        var extra = rig.Assets.CreateRenderObj("textra_hangar")!;
        var whole = extra.GetSubObjectByName("ship_extents00")!;
        EnbSphereClass as0 = default, as1 = default;
        whole.GetObjectSphere(ref as0);
        hangar.Ship180.Object30.GetObjectSphere(ref as1);
        Assert.Equal(as0.Radius * 0.6f, as1.Radius, 0.01f);
        whole.ReleaseRef();
        extra.ReleaseRef();
        Enter(rig, client, 1);
        Assert.Null(client.Room.Ship184);
        client.View.PutCameraAtBone("cam_door_bk_in");      // the bones the view asks for are those of this room
        AtBone(client, client.Room, "cam_door_bk_in");
        client.Room.Leave();
    });

    private static void AtBone(Visitor client, EnbStationRoom room, string bone)
    {
        var (at, camera) = (Model(room).GetBoneTransform(bone), client.View.Camera6C!.Transform);
        Assert.NotEqual(0, Model(room).GetBoneIndex(bone));
        Assert.Equal((at.M14, at.M24, at.M34), (camera.M14, camera.M24, camera.M34));
    }

    /// <summary>What the server has not told of is empty; a second packet does not take the ground from under the room.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARoomNobodyToldOf() => With((rig, client) =>
    {
        Dock(client);
        TellAll(client, 5, [], [(0, 0, 0)], [], rooms: 1);
        Run(client, rig, 1);
        var hangar = client.Room;
        Assert.Equal(["tsd07b"], On(Model(hangar), "door_forward"));      // a wall
        Assert.Null(hangar.Doors118[0]);
        TellAll(client, 5, [], [], [], rooms: 1);
        Assert.True(hangar.InfoB4 == client.View.Info1B4->FindRoom(0));
        Enter(rig, client, 3);
        var lounge = client.Room;
        Assert.True(lounge.InfoB4 == null);
        Assert.True(lounge.People13C.All(x => x is null) && lounge.Terminals108.All(x => x is null) && lounge.Parts194.Count == 0);
        Assert.Equal(["nbar08"], On(Model(lounge), "door_forward"));
    });

    /// <summary>The floor (006B6050) takes no key and no click from others; the window has them by its number.</summary>
    [Fact]
    public void TheFloor()
    {
        var floor = new EnbStationFloorGadget();
        Assert.True(floor.HitTest(0f, 0f) && floor.HitTest(1f, 1f));
        EnbInputEvent e = default;
        Assert.True(floor.OnEvent(ref e, 0f, 0f, 0x81));
        Assert.False(floor.OnEvent(ref e, 0f, 0f, 0x100));
        EnbGadget.Destroy(floor);
    }

    /// <summary>A hundred stations leave nothing, and a frame in a room makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        (int, int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread,
            EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, int, uint, int, uint) before = default;
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        EnbSoundDelayedRelease.Release(null, 0);
        EnbSoundDelayedRelease.Stop(10000);     // a buffer of a sound is let go two seconds of the real clock later: from here on at once
        var places = Enumerable.Range(0, 4).SelectMany(room => Enumerable.Range(0, 4).Select(slot => (room, slot, slot + 2))).ToArray();
        var people = Enumerable.Range(0, 4).SelectMany(room => Enumerable.Range(0, 3).Select(slot => new Who(room, slot, slot + 5, 0, "somebody", "A", "B"))).ToArray();
        for (int i = 0; i < 100; i++)
        {
            Dock(client);
            TellAll(client, i % 3, [0x18C, 0x4C, 0x8C, 0x0C], places, people);
            Run(client, rig, 3);
            client.View.ChangeRoom(i % 4);
            Run(client, rig, 5);
            Assert.True(client.Room.Open7C);
            if (i is 1 or 2) Run(client, rig, 60);
            if (i is 1 or 2) EnbAllocations.None(200, () => Run(client, rig, 1));
            client.View.ChangeRoom(0);
            Run(client, rig, 2);
            Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
            Assert.Null(client.CockpitView135C);
            Run(client, rig, 5);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            rig.Assets.FreeAssets();
            if (i == 24) before = Now();
            if (i > 24 && i % 12 == 0) Assert.Equal((i, before), (i, Now()));
        }
    });
}
