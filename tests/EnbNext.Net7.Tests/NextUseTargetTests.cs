using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>"Use target", with the key as Windows sends it into the whole client: the server hears what it hears from the click, once for each press.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextUseTargetTests : IDisposable
{
    private const uint Id = 80;
    private readonly NextHideInterfaceTests _around = new();
    public void Dispose() => _around.Dispose();

    private sealed class Others : IEnbOwnFarHarvests
    {
        public readonly List<string> Asked = [];
        public uint Verb = EnbVerbs.Prospect;
        public EnbOwnFarHarvest? Open { get; set; }
        public void Take(EnbOwnFarHarvest harvest, int slot) => Asked.Add("take " + slot);
        public void Close(EnbOwnFarHarvest harvest) => Asked.Add("close");
        private EnbOwnFarPilot[]? _all;
        public EnbOwnFarPilot[] At(uint target) => _all is { } all && all[1].Verb == Verb ? all : _all = [new(Guid.NewGuid(), "Ann", 0, 1, []), new(Guid.NewGuid(), "Ben", Verb, 1, [])];
        public void Prospect(EnbOwnFarPilot pilot, uint target) => Asked.Add("prospect " + pilot.Name + " " + target);
        public int? ReactorOf(uint avatar) => null;
    }

    private sealed class Hands(NextHideInterfaceTests.Play play)
    {
        public readonly EnbCockpitWindow Cockpit = (EnbCockpitWindow)play.Session.MainView1354!.Interface1D0!;

        // What the player does (0x2C), the corpse he wants to see into (0x51), an item that goes (0x27).
        public string[] Heard()
        {
            play.Turns(3);
            Thread.Sleep(60);
            var all = new List<string>();
            while (play.Server.Seen.TryTake(out var one)) if (one.Opcode is 0x2C or 0x51 or 0x27) all.Add(one.Opcode.ToString("X2") + " " + Convert.ToHexString(one.Body));
            return [.. all];
        }

        public string[] Press()
        {
            Heard();
            play.Key(SDL_Scancode.SDL_SCANCODE_COMMA, ',', true);
            play.Key(SDL_Scancode.SDL_SCANCODE_COMMA, ',', true, repeat: true);
            play.Key(SDL_Scancode.SDL_SCANCODE_COMMA, ',', true, repeat: true);
            play.Key(SDL_Scancode.SDL_SCANCODE_COMMA, ',', false);
            return Heard();
        }

        public EnbClientGameObject Target(byte type, uint id, params uint[] verbs)
        {
            var obj = play.Session.FindClientObjectByObjectId(id);
            if (obj is null) play.Session.AddGameObject(obj = EnbClientGameObject.Create(play.Session, type, id));
            Verbs(obj, verbs);
            return obj;
        }

        public void Verbs(EnbClientGameObject obj, params uint[] verbs)
        {
            Cockpit.ScannerD4!.SetTarget(null);
            Cockpit.ScannerD4.SetTarget(obj);
            EnbSClientChatLineTests.Packet(play.Session, 0x5B, new EnbPacketTestFrame().Net((int)obj.ObjectId, verbs.Length).Int([.. verbs.Select(static v => unchecked((int)v))]));
            play.Turns(3);
        }

        public string[] Click(uint verb)
        {
            Heard();
            Assert.True(Cockpit.ScannerD4!.Verbs19C!.OnAction((int)verb));
            return Heard();
        }
    }

    // The slots the server was asked for.
    private static int[] Slots(string[] heard) => [.. heard.Select(static h =>
    {
        Assert.StartsWith("27 ", h);
        return Convert.ToInt32(h.Substring(3 + 16, 8), 16);
    })];

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void OnePressIsOneClick(bool modern) => _around.In(new(ModernUi: modern), play =>
    {
        var hands = new Hands(play);
        var cockpit = hands.Cockpit;
        Assert.Empty(hands.Press()); // no target

        // A corpse and an asteroid: the button, then the first item, one with each press, and nothing when there is none.
        foreach (var (type, id, verb) in new (byte, uint, uint)[] { (0x19, 50, EnbVerbs.Loot), (0x26, 51, EnbVerbs.Prospect) })
        {
            bool mined = verb == EnbVerbs.Prospect;
            var obj = hands.Target(type, id, EnbVerbs.Scan, verb, EnbVerbs.Follow);
            var click = Assert.Single(hands.Click(verb));
            Assert.Equal([click], hands.Press());
            HiddenItDoesNothing();
            void Put(int slot, int item)
            {
                var place = (EnbItemAuxData*)(mined ? ((EnbHarvestableAuxData*)obj.AuxDataTree)->HarvestableResources.Begin[slot] : ((EnbHulkAuxData*)obj.AuxDataTree)->Cargo.Begin[slot]);
                EnbItemsTestWorld.Set(&place->ItemTemplateID, item);
            }

            for (int i = 0; i < 4; i++) Put(i, i is 1 or 2 ? 570 + i : -1);
            if (mined) cockpit.ShowHarvest(true);
            else cockpit.AllowLoot(obj);
            play.Turns(3);
            Assert.Equal([1], Slots(hands.Press()));
            Assert.Equal([1], Slots(hands.Press())); // it is there yet
            HiddenItDoesNothing();
            Put(1, -1);
            play.Turns(3);
            Assert.Equal([2], Slots(hands.Press()));
            Put(2, -1);
            play.Turns(3);
            Assert.Empty(hands.Press());
            Assert.True((mined ? cockpit.HarvestCC : cockpit.HulkC8)!.Open7C);
            if (mined) cockpit.ShowHarvest(false);
            else cockpit.LootTarget();
            play.Turns(3);
        }

        // A dim one, and what is none of these, do nothing and say nothing.
        var place = hands.Target(11, Id, EnbVerbs.Gate | 2);
        Assert.Empty(hands.Press());
        hands.Verbs(place, EnbVerbs.Scan, EnbVerbs.Trade, EnbVerbs.Group, EnbVerbs.Tractor, EnbVerbs.Register);
        Assert.Empty(hands.Press());
        hands.Verbs(place, EnbVerbs.Trade, EnbVerbs.Follow, EnbVerbs.Message, EnbVerbs.Jumpstart);
        Assert.Empty(hands.Press());

        // While he types it is a comma.
        hands.Verbs(place, EnbVerbs.Dock);
        play.Key(SDL_Scancode.SDL_SCANCODE_RETURN, 13, true);
        play.Key(SDL_Scancode.SDL_SCANCODE_RETURN, 13, false);
        Assert.True(((EnbChatPanel)play.Session.ChatPanel!).Input140 is { Active3C: true });
        Assert.Empty(hands.Press());
        play.Escape();

        foreach (uint verb in new[] { EnbVerbs.Dock, EnbVerbs.Gate })
        {
            hands.Verbs(place, EnbVerbs.Scan, verb);
            Assert.Equal([Assert.Single(hands.Click(verb))], hands.Press());
            HiddenItDoesNothing();
        }

        // Without a click before it: the way down sends more by itself.
        hands.Verbs(place, EnbVerbs.Scan, EnbVerbs.Land);
        HiddenItDoesNothing();
        Assert.Single(hands.Press(), static h => h.StartsWith("2C 090000001D00000050", StringComparison.Ordinal));

        void HiddenItDoesNothing()
        {
            play.Hidden.Toggle();
            Assert.Empty(hands.Press());
            Assert.True(play.Hidden.IsHidden);
            play.Hidden.Toggle();
        }
    });

    /// <summary>The Modern UI has the buttons and the window of his other clients too; the original interface has neither.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherOfHisMines(bool modern) => _around.In(new(ModernUi: modern), play =>
    {
        var hands = new Hands(play);
        var others = new Others();
        play.Things.Harvests = others;
        var rock = hands.Target(0x26, 51, EnbVerbs.Scan);
        Assert.Empty(hands.Press());
        Assert.Equal(modern ? ["prospect Ben 51"] : [], others.Asked);
        others.Asked.Clear();
        others.Verb = EnbVerbs.Prospect | 2;
        Assert.Empty(hands.Press());
        Assert.Empty(others.Asked);
        others.Verb = EnbVerbs.Prospect;
        hands.Verbs(rock, EnbVerbs.Prospect | 2); // his own is dim: then theirs is not there
        Assert.Empty(hands.Press());
        Assert.Empty(others.Asked);
        others.Open = new("Ben", 51, [new(3, 570, "Ore", 1, 2, 0xD, 1, -1, 4), new(5, 571, "Ore", 1, 2, 0xD, 1, -1, 4)]);
        play.Turns(3);
        Assert.Empty(hands.Press());
        Assert.Equal(modern ? ["take 3"] : [], others.Asked);
        others.Open = null;
    });

    // Several that can mine; they stand there in the order that the client of the one that leads gives them.
    private sealed class Crew : IEnbOwnFarHarvests
    {
        public readonly List<string> Asked = [];
        public EnbOwnFarPilot[] Pilots = [];
        public bool Held;
        public EnbOwnFarHarvest? Open { get; set; }
        public void Take(EnbOwnFarHarvest harvest, int slot) => Asked.Add(harvest.Pilot + " takes " + slot);
        public void Close(EnbOwnFarHarvest harvest)
        {
            Asked.Add(harvest.Pilot + " closes");
            (Open, Held) = (null, true);
        }

        public bool IsHeld(uint target) => Held;
        public EnbOwnFarPilot[] At(uint target) => Pilots;
        public void Prospect(EnbOwnFarPilot pilot, uint target) => Asked.Add(pilot.Name + " begins");
        public void ProspectAgain(EnbOwnFarPilot pilot, uint target) => Asked.Add(pilot.Name + " begins again");
        public int? ReactorOf(uint avatar) => null;

        public string Said()
        {
            string all = string.Join(", ", Asked);
            Asked.Clear();
            return all;
        }
    }

    private static EnbOwnFarPilot Pilot(string name, bool? hasRoom = true, uint verb = EnbVerbs.Prospect) => new(Guid.NewGuid(), name, verb, 1, [], hasRoom);

    // Two slots of the hold can be used, and both are full, or one is free.
    private static void Hold(NextHideInterfaceTests.Play play, bool isFull)
    {
        var cargo = &EnbItemsTestWorld.InventoryOf(play.Session.GetShipObject()!)->Cargo;
        cargo->Property.State = 1;
        for (int i = 0; i < cargo->End - cargo->Begin; i++)
        {
            var item = (EnbItemAuxData*)cargo->Begin[i];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, i == 0 ? 900 : i == 1 && !isFull ? -1 : i == 1 ? 901 : -2);
            EnbItemsTestWorld.Set(&item->StackCount, i < 2 ? 1 : 0);
        }
    }

    /// <summary>Of several that can mine the best with room in its hold does it. When it is full in the middle the next one goes on, but only when the server has closed the window before it, for so long the asteroid is that one's alone; refused, it is asked once more, and
    /// nobody else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBestWithRoomMinesAndTheNextGoesOn() => _around.In(new(ModernUi: true), play =>
    {
        var hands = new Hands(play);
        var crew = new Crew();
        play.Things.Harvests = crew;
        var rock = hands.Target(0x26, 51, EnbVerbs.Scan);
        EnbOwnFarPilot ann = Pilot("Ann"), ben = Pilot("Ben"), cid = Pilot("Cid", verb: EnbVerbs.Prospect | 3), dee = Pilot("Dee", false);
        void After(uint time)
        {
            uint from = play.Session.FrameTime;
            while (play.Session.FrameTime - from < time)
            {
                play.Turns(1);
                Thread.Sleep(5);
            }
        }

        void Presses(string asked)
        {
            Assert.Empty(hands.Press());
            Assert.Equal(asked, crew.Said());
        }

        // Out of range, then the best; the full one last, and only when there is no other.
        crew.Pilots = [cid, ann, ben, dee];
        Presses("Ann begins");
        // Another has the asteroid and the server refuses: no one else is sent there.
        Presses("Ann begins");
        crew.Pilots = [cid, dee];
        Presses("Dee begins");
        crew.Pilots = [cid];
        Presses("");

        // What fits before what does not.
        EnbOwnFarItem small = new(5, 571, "Ore", 1, 2, 0xD, 1, -1, 4), large = new(3, 570, "Ore", 1, 2, 0xD, 1, -1, 4, false);
        crew.Pilots = [ann, ben, dee];
        crew.Open = new("Ann", 51, [large, small]);
        Presses("Ann takes 5");

        // Full in the middle. The next one begins when the server has closed the window.
        crew.Pilots = [ben, ann with { HasRoom = false }, dee];
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann closes");
        After(EnbNextUseTarget.Pause * 3);
        Presses("");
        crew.Held = false;
        After(EnbNextUseTarget.Pause + 100);
        Assert.Equal("Ben begins", crew.Said());
        crew.Open = new("Ben", 51, [small]);
        After(EnbNextUseTarget.Again + 200);
        Assert.Equal("", crew.Said());
        Presses("Ben takes 5");

        // It was too early for the server: once more, and no more.
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann closes");
        crew.Held = false;
        After(EnbNextUseTarget.Pause + 100);
        Assert.Equal("Ben begins", crew.Said());
        After(EnbNextUseTarget.Again + 100);
        Assert.Equal("Ben begins again", crew.Said());
        After(EnbNextUseTarget.Again * 2);
        Assert.Equal("", crew.Said());

        // The server does not close it, or the player looks at something else: nobody begins.
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann closes");
        After(EnbNextUseTarget.Longest + 100);
        crew.Held = false;
        After(EnbNextUseTarget.Pause * 3);
        Assert.Equal("", crew.Said());
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann closes");
        hands.Target(0x26, 52, EnbVerbs.Scan);
        crew.Held = false;
        After(EnbNextUseTarget.Pause * 3);
        Assert.Equal("", crew.Said());
        hands.Target(0x26, 51, EnbVerbs.Scan);

        // Nobody has room: the window stays, and the server says why not.
        crew.Pilots = [ann with { HasRoom = false }, dee];
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann takes 3");
        crew.Open = null;

        // This client goes first while it has room, and comes in when another is full.
        crew.Pilots = [ann, ben];
        Hold(play, false);
        hands.Verbs(rock, EnbVerbs.Scan, EnbVerbs.Prospect);
        string own = Assert.Single(hands.Press());
        Assert.StartsWith("2C ", own);
        Assert.Equal("", crew.Said());
        crew.Pilots = [ann with { HasRoom = false }];
        crew.Open = new("Ann", 51, [large]);
        Presses("Ann closes");
        crew.Held = false;
        hands.Heard();
        After(EnbNextUseTarget.Pause + 100);
        Assert.Equal([own], hands.Heard());
        After(EnbNextUseTarget.Again + 100);
        Assert.Equal([own], hands.Heard()); // once more, as the window has not come
        Assert.Equal("", crew.Said());

        // Full from the beginning, and in the middle of its own window.
        crew.Pilots = [ann, ben];
        Hold(play, true);
        var ore = (EnbItemAuxData*)((EnbHarvestableAuxData*)rock.AuxDataTree)->HarvestableResources.Begin[2];
        EnbItemsTestWorld.Set(&ore->ItemTemplateID, 570);
        EnbItemsTestWorld.Set(&ore->StackCount, 4);
        Presses("Ann begins");
        hands.Cockpit.ShowHarvest(true);
        play.Turns(3);
        Assert.Equal([own], hands.Press());
        Assert.Equal("", crew.Said());
        After(EnbNextUseTarget.Pause * 3);
        Assert.True(hands.Cockpit.HarvestCC!.Open7C);
        Assert.Equal("", crew.Said());
        hands.Cockpit.ShowHarvest(false);
        After(EnbNextUseTarget.Pause + 100);
        Assert.Equal("Ann begins", crew.Said());
        crew.Open = new("Ann", 51, [small]);
        play.Turns(3);

        // Nobody else: its own window stays too.
        crew.Open = null;
        crew.Pilots = [dee];
        hands.Cockpit.ShowHarvest(true);
        play.Turns(3);
        Assert.Equal([2], Slots(hands.Press()));
        hands.Cockpit.ShowHarvest(false);
        play.Turns(3);
        Assert.Equal([own], hands.Press());
        Assert.Equal("", crew.Said());
    });
}
