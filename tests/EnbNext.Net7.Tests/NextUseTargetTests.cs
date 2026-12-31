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
}
