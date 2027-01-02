using System.Reflection;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The hold of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernInventory): the same items give the same frames, slots, texts, places and tooltips, the same clicks and drags the same moves, sorts and sounds.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernInventoryTests : IDisposable
{
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private static readonly List<string> s_heard = [];

    public NextModernInventoryTests()
    {
        s_heard.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_heard.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    /// <summary>A kind of item as both clients know it.</summary>
    private sealed record Kind(int Id, string Name, int Type, int Level, bool Icon, int Flags = 0, int Category = 1, int Subcategory = 2, int Needs = 0);

    private static readonly Kind[] s_kinds =
    [
        new(70, "Coolant", 0xD, 2, true, 0x80, 80), new(71, "Fine Silk", 0xD, 0, true, 0x88), new(72, "Beam Lens", 0xD, 7, true), new(73, "Red Beam", 0xE, 20, true), new(74, "Rack", 0xF, 1, false),
        new(75, "Gun", 0x10, 3, true), new(76, "Shell", 0xA, 3, true), new(77, "Shield", 2, 4, true), new(78, "Reactor", 7, 5, true), new(79, "Engine", 6, 6, true), new(80, "Cloak", 0xB, 8, true),
        new(81, "Focus", 0x12, 1, true), new(82, "Odd thing", 0, 9, true), new(83, "Nameless", -1, 2, true), new(84, "Ore", 0xD, 3, true, 0x80, -1, -1), new(85, "Great Beam", 0xE, 9, true, Needs: 50),
    ];

    private readonly record struct Shown(string Kind, Rect Bounds, float Brightness, EnbInterfaceTextElement? Text)
    {
        public bool IsModel => Text is null && !Kind.StartsWith("icon", StringComparison.Ordinal);
        public override string ToString() => FormattableString.Invariant($"{Kind} {Bounds.X:F3},{Bounds.Y:F3} {Bounds.Width:F3}x{Bounds.Height:F3} light {Brightness} {Text?.Texture.Width}x{Text?.Texture.Height} {Text?.Fill}");
    }

    private sealed class Question : IEnbQuestion
    {
        public bool Open7C { get; set; }
        private string _name = "";
        public ReadOnlySpan<byte> Name18C => Encoding.ASCII.GetBytes(_name);
        public void Ask(ReadOnlySpan<byte> name) => (Open7C, _name) = (true, Encoding.ASCII.GetString(name));
        public int TakeAnswer(ReadOnlySpan<byte> name) => 0;
        public void Close() => Open7C = false;
    }

    /// <summary>The world under the windows, as <see cref="EnbSpaceGadget"/> is in a sector: a gadget over the whole screen, on which an item is thrown away.</summary>
    private sealed class Space() : EnbRectGadget(0, 0, 640, 480, 0xFF)
    {
        public override int Slot18() => 1;
    }

    /// <summary>Both clients with the same ship.</summary>
    internal sealed class Pair : IDisposable
    {
        public readonly Rig Rig;
        public readonly EnbItemsTestWorld World;
        public readonly EnbUiView View;
        public readonly EnbPlayerWindows Windows;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnInventory Here;
        public readonly NextModernChatTests.Mouse Mouse = new();
        public readonly List<string> Asked = [], Sounds = [];
        private readonly double _scale;
        private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
        private readonly Space _space = new();

        public Pair(Rig rig, EnbItemsTestWorld world, EnbUiView view, double scale = 1)
        {
            (Rig, World, View, _scale) = (rig, world, view, scale);
            s_heard.Clear(); // of another test
            world.AddItem(uint.MaxValue, 0, -1, "Null Item");
            foreach (var kind in s_kinds) Add(kind);
            world.Gadgets1278 = new EnbGadgetListManager();
            _space.AddToList(world.Gadgets1278, 0);
            world.Question34 = new Question();
            world.OptionsManager = EnbOptionsManager.Load(9, default, new EnbControlKeysTests.Disk());
            for (int i = 0; i < 40; i++) Put(i, -2, 0);
            EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureWeapons, 0);
            EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureDevices, 0);
            Windows = new EnbPlayerWindows(world) { Apart = true };
            world.PlayerWindows1284 = Windows;
            Windows.Load();
            Windows.SetView(view, true);
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Sound = Sounds.Add };
            Here = new(Desk, () => Windows.Cargo9C);
            Desk.Followers.Add(Here);
        }


        private void Add(Kind kind)
        {
            if (kind.Needs == 0) World.AddItem((uint)kind.Id, kind.Type, kind.Icon ? World.Icon1 : -1, kind.Name, kind.Level, 100, kind.Flags, kind.Category, kind.Subcategory);
            else
                EnbItemPropertyBuilderTests.Insert(World, new EnbPacketTestFrame().Net(kind.Id).Int(kind.Category, kind.Subcategory, kind.Type).Byte(1).Append(new EnbPacketTestFrame().Int(4).Int(kind.Needs)).Append(new EnbPacketTestFrame().Net(0, 0))
                    .NetShort(0, (short)World.Icon1, (short)kind.Level).Net(5, 100, 0).Int(kind.Flags).Shared(kind.Name).Shared("").Shared("").Make<EnbItemBasePacket>(0x25));
        }

        public void Dispose()
        {
            Desk.Dispose();
            Windows.SetView(null, false);
            Windows.Release();
            World.PlayerWindows1284 = null;
            World.OptionsManager!.Destroy();
            _space.RemoveFromList(World.Gadgets1278);
            EnbGadget.Destroy(_space);
            World.Gadgets1278!.Destroy();
            World.Gadgets1278 = null;
            EnbInputHandlers.Mouse = _mouse;
        }

        // ---- the ship

        /// <summary>A slot of the hold in both: -2 it is none, -1 it is empty.</summary>
        public void Put(int slot, int id, int count, float structure = -1, float quality = -1, ulong price = 0, float cost = 0)
        {
            var item = World.Cargo(slot);
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
            EnbItemsTestWorld.Set(&item->Structure, structure);
            EnbItemsTestWorld.Set(&item->Quality, quality);
            EnbItemsTestWorld.Set(&item->AveCost, cost);
            item->Price.Value = price;
            item->Price.Property.Vt->FinalizeIncomingUpdate(&item->Price.Property, &item->Price.Property);
        }

        /// <summary>An item as the other tests make it, or an empty slot.</summary>
        public void PutScene(int slot, int id = -1, float structure = -1, float quality = -1, ulong price = 0, float cost = 0)
        {
            var here = World.Cargo(slot);
            EnbItemsTestWorld.Set(&here->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&here->StackCount, id < 0 ? 0 : 1);
            EnbItemsTestWorld.Set(&here->Structure, structure);
            EnbItemsTestWorld.Set(&here->Quality, quality);
            EnbItemsTestWorld.Set(&here->AveCost, cost);
            here->Price.Value = price;
            here->Price.Property.Vt->FinalizeIncomingUpdate(&here->Price.Property, &here->Price.Property);
        }

        public void Equip()
        {
        }

        public void Wheel(int by, string id)
        {
            Put((ushort)(by > 0 ? 0x101 : 0x102));
            Frame();
        }

        public void PointAt(EnbOwnWindow window, int part, int index) => Point(window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center);

        public void CloseDetails()
        {
            Desk.Details.Close();
            Frame();
        }

        private static string DetailId(int part, int index) => part switch
        {
            EnbOwnWindow.Body => "detailFrame",
            EnbOwnWindow.CloseButton => "detailClose",
            EnbOwnWindow.ScrollTrack => "mdetail/description/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mdetail/description/scrollThumb",
            EnbOwnDetails.Head_ => "detailDrag",
            EnbOwnDetails.Attribute => "attribute/" + index,
            EnbOwnDetails.Special => "special/" + index,
            EnbOwnDetails.Description => "mdetail/description",
            EnbOwnDetails.WikiButton => "mwiki/item",
            EnbOwnDetails.DatabaseButton => "mdatabase/item",
            EnbOwnDetails.AutoFire => "auto",
            _ => $"?{part}/{index}",
        };

        public void Rich(ulong credits, int debt)
        {
            var player = (EnbLocalPlayerAuxData*)World.Tree;
            player->Money.Value = credits;
            player->Money.Property.Vt->FinalizeIncomingUpdate(&player->Money.Property, &player->Money.Property);
            EnbItemsTestWorld.Set(&player->XPDebt, debt);
        }

        public void Learn(int combat)
        {
            EnbItemsTestWorld.Set(&World.Rpg->CombatLevel, combat);
        }

        public void Frame()
        {
            Rig.Pass(20);
            View.UpdateView();
            Desk.Step();
            EnbOwnInterface.Draw(View);
            NextModernChatTests.NoFault();
            // What came with an update is known at the end of the frame.
            World.Known();
            World.Tree->Property.Vt->NormalizeUpdatedState(&World.Tree->Property);
        }

        /// <summary>The client opens its hold by its key, and the earlier client's is opened.</summary>
        public void Open()
        {
            Assert.True(Windows.OnAction(8));
            Frame();
            Assert.True(Here.IsOpen);
            Asked.Clear();
            Sounds.Clear();
            s_heard.Clear();
        }

        // ---- how both look

        public static string Id(int part, int index) => part switch
        {
            EnbOwnWindow.Nothing => "",
            EnbOwnWindow.Body => "minv/frame",
            EnbOwnWindow.CloseButton => "minv/close",
            EnbOwnWindow.Line => "minv/search",
            EnbOwnItemWindow.ItemSlot => "minv/slot/" + index,
            EnbOwnInventory.KindButton => "minv/filter",
            EnbOwnInventory.SortButton => "minv/sort",
            EnbOwnStock.ViewButton => "minv/view",
            EnbOwnInventory.KindList => "minv/filterFrame",
            EnbOwnInventory.Kind => "minv/filter/" + index,
            _ => $"?{part}/{index}",
        };

        private List<Shown> LookHere()
        {
            var all = new List<Shown>();
            foreach (EnbOwnWindow window in new EnbOwnWindow[] { Here, Desk.Details, Desk.Dragged })
                if (window.IsOpen)
                    foreach (object one in window.Elements)
                        all.Add(one switch
                        {
                            EnbOwnFrame frame => new(frame.Kind.ToString(), frame.Bounds, 1, null),
                            EnbOwnModel model => new(ReferenceEquals(model.Art, Desk.Models["tsi04a", "FRAME00"]) ? "FRAME00" : ReferenceEquals(model.Art, Desk.Models["item_noskill"]) && model.Runs ? "NOAMMO" /* the name of its only mesh */ : "?", model.Bounds, model.Colour is { } dark ? dark.X : model.Lit ? 2 : 1, null),
                            EnbOwnIcon icon => new(icon.Texture!.Name.ToLowerInvariant() is var name && name.StartsWith("icon_", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(name) : "icon", icon.Bounds, icon.Brightness, null),
                            EnbInterfaceTextElement text => new("text", text.Bounds, text.Brightness, text),
                            _ => new("??", default, 0, null),
                        });
            return all;
        }

        /// <summary>Both show the same, find the same places and say the same about the one under the mouse.</summary>
        public void Compare(string what)
        {
            var details = Desk.Details;
            string hover = details.IsOpen && details.Hover.Part != EnbOwnWindow.Nothing ? DetailId(details.Hover.Part, details.Hover.Index) : Id(Here.Hover.Part, Here.Hover.Index);
            var here = LookHere();
            NextFixed.Window(what, details.IsOpen ? [Here, details] : [Here]);
            foreach (var hit in Here.Hits)
            {
                NextFixed.Is(Id(hit.Part, hit.Index));
                NextFixed.Is(hit.Bounds);
            }
            if (details.IsOpen)
                foreach (var hit in details.Hits)
                {
                    NextFixed.Is(DetailId(hit.Part, hit.Index));
                    NextFixed.Is(hit.Bounds);
                }
            if (hover.Length != 0)
            {
                NextFixed.Is((Desk.Hovered!.Tip ?? ""));
            }
        }
        private byte _button;

        public EnbUiPoint Pointer => Desk.Pointer;

        public void Point(EnbUiPoint at)
        {
            (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Frame();
            Frame(); // what goes with the mouse is drawn from the next one on
        }

        public void Press(byte button, ushort flags = 0)
        {
            Put(button, flags);
            _button = button;
            Frame();
        }

        public void Release()
        {
            Put(_button, 0x1000);
            _button = 0;
            Frame();
        }

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        /// <summary>What both have asked the server and the player, and what was heard.</summary>
        public void SameDeeds(string what)
        {
            // How many, and whether to throw it away, is asked by the client's own question here and by the earlier client's there: the same question, then both are taken back.
            var way = Windows.Cargo9C!.TransactionC4!;
            string? asks = way.State00 == 1 ? "how many of " + way.Quantity08!.Most44 : World.Question34!.Open7C ? "throw away" : null;
            NextFixed.Is(asks);
            way.Cancel();
            World.Question34!.Close();
            NextFixed.Is(Desk.Details.IsOpen);
            CloseDetails();
            foreach (var m in World.SentMoves) Asked.Add($"{m.From}/{m.FromSlot} to {m.To}/{m.ToSlot} x{m.Count}");
            foreach (var s in World.Sorts) Asked.Add("sorted " + s.Reverse);
            foreach (string s in World.Chat) Asked.Add("said " + s);
            World.SentMoves.Clear();
            World.Sorts.Clear();
            World.Chat.Clear();
            NextFixed.Is(what, Asked.Order(StringComparer.Ordinal).ToArray());
            var heard = Sounds.Concat(s_heard).Order(StringComparer.Ordinal);
            NextFixed.Is((object)heard.ToArray());
            foreach (var list in (List<string>[])[Asked, Sounds, s_heard]) list.Clear();
        }

        public EnbUiPoint Middle(int part, int index = 0) => Here.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center;
    }

    private static void With(Action<Pair> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, scale);
        rig.Said.Clear();
        body(pair);
        // As in retail: an item without an icon (74), a category that has no name.
        Assert.Empty(rig.Said.Except(["28", "56", "167", "209"]));
    });

    private static void Fill(Pair pair, int slots, int seed)
    {
        var random = new Random(seed);
        for (int i = 0; i < slots; i++)
        {
            bool some = i < s_kinds.Length || random.Next(3) != 0;
            pair.Put(i, some ? s_kinds[i % s_kinds.Length].Id : -1, some ? 1 + random.Next(3) * random.Next(90) : 0, random.Next(2) == 0 ? -1 : random.Next(101) / 100f, random.Next(101) / 100f, (ulong)random.Next(3) * 12345, random.Next(2) * 7.3f);
        }
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 4, 0UL, 0)]
    [InlineData(1, 28, 1234567UL, 0)]
    [InlineData(1.25, 40, 9999999999UL, 123456)]
    [InlineData(1.5, 17, 5UL, 7)]
    public void TheHoldLooksAsTodays(double scale, int slots, ulong credits, int debt) => With(pair =>
    {
        Fill(pair, slots, slots);
        pair.Rich(credits, debt);
        pair.Open();
        pair.Compare("opened");
        foreach (var (part, index) in pair.Here.Hits.Select(h => (h.Part, h.Index)).ToArray())
        {
            pair.Point(pair.Middle(part, index));
            pair.Compare("on " + Pair.Id(part, index));
        }
        // Full, and one item less.
        for (int i = 0; i < slots; i++) pair.Put(i, 70, 1);
        pair.Frame();
        pair.Compare("full");
        pair.Put(1, -1, 0);
        pair.Frame();
        pair.Compare("one less");
        // The kinds, then words to look for.
        for (int kind = 0; kind < 12; kind++)
        {
            Fill(pair, slots, 5 + kind);
            pair.Point(pair.Middle(EnbOwnInventory.KindButton));
            pair.Press(1);
            pair.Release();
            pair.Compare("the kinds");
            pair.Point(pair.Middle(EnbOwnInventory.Kind, kind));
            pair.Compare("on a kind");
            pair.Press(1);
            pair.Release();
            pair.SameDeeds("kind " + kind);
            pair.Compare("kind " + kind);
            Assert.Equal(EnbItemInformation.Filters[kind], Encoding.ASCII.GetString(pair.Windows.Cargo9C!.KindFC));
        }
        pair.Windows.Cargo9C!.FilterEC!.Select(0);
        pair.Point(pair.Middle(EnbOwnWindow.Line));
        pair.Press(1);
        pair.Release();
        pair.Frame();
        pair.Compare("typing");
        foreach (char letter in "BEAM")
        {
            pair.Put(letter);
            pair.Frame();
            pair.Compare("typed " + pair.Here.SearchText);
        }
        Assert.Equal("beam", pair.Here.SearchText);
        Assert.True(pair.Put(0xD));
        pair.Frame();
        pair.Compare("Enter keeps it");
    }, scale);

    /// <summary>The release of the button an item is dragged with is lost: it is let go all the same, where the mouse is, and no window has the mouse any more.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnItemWhoseReleaseIsLostIsLetGo() => With(pair =>
    {
        var (state, keyboard) = (EnbInputHandlers.State, EnbInputHandlers.Keyboard);
        var keys = new EnbSymbolChatTests.Buttons();
        (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (new(), keys);
        try
        {
            Fill(pair, 20, 1);
            pair.Open();
            var gadgets = new EnbGadgetListManager();
            void Frame()
            {
                EnbGadget.RunInput(gadgets);
                pair.Frame();
            }

            foreach (bool emptied in new[] { true, false })
            {
                pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 0));
                EnbInputHandlers.GetMousePosition(out float x, out float y);
                var e = new EnbInputEvent { Key = 1, X = x, Y = y };
                keys.Down = 1;
                EnbInputHandlers.PutEvent(ref e);
                Frame();
                pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 1));
                Frame();
                Assert.True(pair.Desk.Dragged.IsOpen && pair.Desk.Holder == pair.Here);
                keys.Down = 0;
                e.Flags = 0x1000;
                EnbInputHandlers.PutEvent(ref e);
                if (emptied) EnbInputHandlers.Flush();
                else EnbInputHandlers.State.Read = EnbInputHandlers.State.Write;
                Frame();
                Assert.False(pair.Desk.Dragged.IsOpen);
                Assert.Null(pair.Desk.Holder);
            }
        }
        finally { (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (state!, keyboard!); }
    });

    /// <summary>The cross in the line of the hold: all items are there again, the keys go on into the line, and nothing of the hold was pressed, among the icons and as a list.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCrossInTheSearchShowsAllAgain(bool list) => With(pair =>
    {
        Fill(pair, 20, 1);
        pair.Open();
        pair.Here.Restore((list, EnbOwnStock.ByName, false));
        pair.Frame();
        string Places() => string.Join(" ", pair.Here.Hits.Where(static h => h.Part == EnbOwnItemWindow.ItemSlot).Select(static h => h.Index + "@" + h.Bounds));
        string all = Places();
        pair.Point(pair.Middle(EnbOwnWindow.Line));
        pair.Press(1);
        pair.Release();
        foreach (char key in "QXZ") pair.Put(key);
        pair.Frame();
        Assert.Equal("qxz", pair.Here.SearchText);
        pair.Point(pair.Middle(EnbOwnWindow.ClearLine));
        pair.Press(1);
        Assert.False(pair.Desk.Dragged.IsOpen);
        pair.Release();
        pair.Frame();
        Assert.Equal(("", true, all), (pair.Here.SearchText, pair.Desk.Typing is not null, Places()));
        Assert.DoesNotContain(pair.Here.Hits, static h => h.Part == EnbOwnWindow.ClearLine);
        Assert.Empty(pair.World.SentMoves);
        Assert.Equal((0, false), (pair.Windows.Cargo9C!.TransactionC4!.State00, pair.Desk.Details.IsOpen));
        pair.Put('B');
        Assert.Equal("b", pair.Here.SearchText);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EscapeClearsTheSearchThenShutsTheKindsThenTheHold() => With(pair =>
    {
        Fill(pair, 20, 1);
        pair.Open();
        pair.Point(pair.Middle(EnbOwnWindow.Line));
        pair.Press(2);
        pair.Release();
        Assert.Null(pair.Desk.Typing); // only the left button
        pair.Press(1);
        pair.Release();
        Assert.NotNull(pair.Desk.Typing);
        pair.Put('X');
        Assert.Equal("x", pair.Here.SearchText);
        Assert.True(pair.Put(0x1B));
        Assert.Equal(("", true), (pair.Here.SearchText, pair.Desk.Typing is null));
        pair.Point(pair.Middle(EnbOwnInventory.KindButton));
        pair.Press(1);
        pair.Release();
        Assert.True(pair.Here.KindsOpen);
        Assert.True(pair.Put(0x1B));
        Assert.Equal((false, true), (pair.Here.KindsOpen, pair.Here.IsOpen));
        Assert.True(pair.Put(0x1B));
        Assert.False(pair.Here.IsOpen || pair.Windows.Cargo9C!.Open7C);
        Assert.False(pair.Put(0x1B));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksAndDragsDoTheSame() => With(pair =>
    {
        Fill(pair, 30, 3);
        pair.Rich(100, 5);
        pair.Open();
        var random = new Random(295);
        int moved = 0, asked = 0;
        for (int step = 0; step < 300; step++)
        {
            string what = "step " + step;
            // An update of the server now and then, also while something is held.
            if (random.Next(6) == 0)
            {
                int slot = random.Next(30);
                if (random.Next(4) == 0) pair.Put(slot, -1, 0);
                else pair.Put(slot, s_kinds[random.Next(s_kinds.Length)].Id, 1 + random.Next(40));
                pair.Frame();
            }
            if (random.Next(40) == 0) pair.Learn(random.Next(2) * 60);
            pair.World.IsStationShown = random.Next(2) == 0;
            var hits = pair.Here.Hits.Where(h => h.Part is not (EnbOwnWindow.CloseButton or EnbOwnWindow.Gear or EnbOwnWindow.Line or EnbOwnStock.ViewButton)).ToArray();
            var from = random.Next(4) != 0 ? hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ElementAt(random.Next(30)) : hits[random.Next(hits.Length)];
            pair.Point(new(from.Bounds.X + from.Bounds.Width * (.1 + random.NextDouble() * .8), from.Bounds.Y + from.Bounds.Height * (.1 + random.NextDouble() * .8)));
            pair.Compare(what + " there");
            byte button = (byte)(random.Next(4) == 0 ? 2 : 1);
            ushort flags = (ushort)(random.Next(4) switch { 0 => 0x100, 1 => 0x200, _ => 0 });
            pair.Press(button, flags);
            pair.Frame();
            pair.Compare(what + " pressed");
            if (from.Part == EnbOwnItemWindow.ItemSlot && random.Next(3) != 0)
            {
                pair.Point(new(pair.Pointer.X + random.Next(-3, 4), pair.Pointer.Y + random.Next(-3, 4)));
                pair.Compare(what + " moved a little");
                if (random.Next(5) == 0)
                {
                    int slot = random.Next(2) == 0 ? random.Next(30) : from.Index;
                    pair.Put(slot, s_kinds[random.Next(s_kinds.Length)].Id, 1 + random.Next(40));
                    pair.Frame();
                }
                var to = random.Next(4) switch { 0 => new EnbUiPoint(random.Next(40), random.Next(40)), _ => pair.Middle(EnbOwnItemWindow.ItemSlot, random.Next(30)) };
                pair.Point(to);
                pair.Compare(what + " dragged");
                moved++;
            }
            pair.Release();
            if (pair.Windows.Cargo9C!.TransactionC4!.State00 != 0) asked++;
            pair.SameDeeds(what);
            pair.Frame();
            pair.Compare(what + " let go");
        }
        Assert.False(((EnbItemsTestWorld.Pointer)pair.World.Mouse!).Hidden);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensIt() => With(pair =>
    {
        Fill(pair, 30, 3);
        var hold = pair.Windows.Cargo9C!;
        pair.Frame();
        Assert.False(pair.Here.IsOpen);
        s_heard.Clear();
        // By its key, by its button, by the server's word (ChooseInHold); each opens and closes it.
        foreach (int id in new[] { 8, 3 })
        {
            pair.World.Triggers.Clear();
            Assert.True(pair.Windows.OnAction(id));
            pair.Frame();
            Assert.True(pair.Here.IsOpen && hold.Open7C);
            Assert.True(EnbOwnInterface.Replaces(hold.Key)); // the client's own is not seen
            Assert.True(pair.Windows.OnAction(id));
            pair.Frame();
            Assert.False(pair.Here.IsOpen || hold.Open7C || EnbOwnInterface.Replaces(hold.Key));
            Assert.Equal([0, 1], pair.World.Triggers);
        }
        Assert.Equal(Enumerable.Repeat("TextClick03.wav", 4), s_heard);
        pair.Windows.ChooseInHold(true);
        pair.Frame();
        Assert.True(pair.Here.IsOpen);
        // The cross closes the client's too.
        pair.Point(pair.Middle(EnbOwnWindow.CloseButton));
        pair.Press(2);
        pair.Release();
        Assert.True(pair.Here.IsOpen); // not with the right button
        pair.Sounds.Clear();
        s_heard.Clear();
        pair.Press(1);
        pair.Release();
        Assert.False(pair.Here.IsOpen || hold.Open7C);
        Assert.Equal(["TextClick01.wav"], pair.Sounds.Concat(s_heard));

        // The hold, the equipment and the vault stand each by itself.
        pair.World.IsStationShown = true;
        foreach (int id in new[] { 7, 8, 9 }) Assert.True(pair.Windows.OnAction(id));
        Assert.True(hold.Open7C && pair.Windows.Equipment98!.Open7C && pair.Windows.VaultA0!.Open7C);
        Assert.True(pair.Windows.OnAction(8));
        Assert.True(!hold.Open7C && pair.Windows.Equipment98.Open7C && pair.Windows.VaultA0.Open7C);
        Assert.True(pair.Windows.OnAction(7) && pair.Windows.OnAction(9));
        Assert.False(pair.Windows.Equipment98.Open7C || pair.Windows.VaultA0.Open7C);
        pair.World.IsStationShown = false;
        Assert.True(pair.Windows.OnAction(9));
        Assert.True(pair.Windows.VaultA0.Open7C); // to be looked at
        Assert.True(pair.Windows.OnAction(9));
        Assert.False(pair.Windows.VaultA0.Open7C);
        // As in retail: the hold with the equipment beside it, and closed with it.
        pair.Windows.Apart = false;
        s_heard.Clear();
        pair.Windows.OnAction(8);
        Assert.Equal(["SR_scifielectronic40.wav"], s_heard);
        pair.Frame();
        pair.Windows.Open(EnbPlayerWindows.Equipment);
        pair.Frame();
        Assert.True(hold.Open7C && pair.Windows.Equipment98.Open7C);
        pair.Windows.OnAction(8);
        Assert.False(hold.Open7C || pair.Windows.Equipment98.Open7C);
    });

    /// <summary>A window of Next's with the hold and the vault in it, three slots of each.</summary>
    private sealed class Both(EnbOwnDesk desk, EnbPlayerWindows windows) : EnbOwnItemWindow(desk)
    {
        public override string Name => "Both";
        protected override bool Stands => true;
        protected override void CloseTheirs() { }
        protected override int Inventories => 2;
        /// <summary>The two have changed their places.</summary>
        public bool Turned;
        protected override EnbInventoryWindow? InventoryOf(int which) => which == 0 != Turned ? windows.Cargo9C is { Open7C: true } hold ? hold : null : windows.VaultA0 is { Open7C: true } vault ? vault : null;
        protected override bool HasChanged() => LookAtItems();
        public ReadOnlySpan<EnbOwnItem> Of(int which) => ItemsOf(which);
        protected override void Click(int part, int index, bool right) => ClickedItem(index, right);
        protected override void Build()
        {
            Frame(EnbOwnFrameKind.Window, Bounds = new(100, 500, 400, 200), Body);
            for (int which = 0; which < 2; which++) for (int i = 0; i < 3; i++) Slot(Nth(which, i), new(110 + 60 * i, 510 + 60 * which, 50, 50), false, empty: which == 1 ? "Nothing kept here" : null);
        }
    }

    /// <summary>One window can have the items of several of the client's: each slot shows, tells, examines, moves and takes what lies in its own, though the places have the same numbers; and one of them can go, or let nothing be moved, by itself.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowCanHaveTheItemsOfSeveral() => With(pair =>
    {
        var secure = &((EnbLocalPlayerAuxData*)pair.World.Tree)->SecureInventory;
        void Keep(int slot, int id, int count)
        {
            EnbItemsTestWorld.Set(&((EnbItemAuxData*)secure->Begin[slot])->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&((EnbItemAuxData*)secure->Begin[slot])->StackCount, count);
        }

        (int, int)[] hold = [(70, 1), (72, 5), (-1, 0)], kept = [(73, 1), (-1, 0), (76, 7)];
        for (int i = 0; i < 3; i++)
        {
            pair.Put(i, hold[i].Item1, hold[i].Item2);
            Keep(i, kept[i].Item1, kept[i].Item2);
        }
        pair.World.IsStationShown = true;
        Assert.True(pair.Windows.OnAction(8) && pair.Windows.OnAction(9));
        pair.Windows.Apart = false; // the hold's own window of Next's is not of this test
        pair.Desk.Followers.Clear();
        pair.Here.Leave();
        var both = new Both(pair.Desk, pair.Windows);
        both.Follow();
        pair.Frame();
        for (int i = 0; i < 3; i++) Assert.Equal((hold[i], kept[i]), ((both.Of(0)[i].Id, both.Of(0)[i].Count), (both.Of(1)[i].Id, both.Of(1)[i].Count)));
        Assert.Equal((0, 0), (both.Of(2).Length, both.Of(-1).Length));
        Assert.Equal((pair.Windows.Cargo9C, pair.Windows.VaultA0), ((EnbInventoryWindow?)both.Of(0)[1].Owner, (EnbInventoryWindow?)both.Of(1)[1].Owner));

        EnbUiPoint On(int which, int place) => new(135 + 60 * place, 535 + 60 * which);
        void To(EnbUiPoint at)
        {
            (pair.Mouse.X, pair.Mouse.Y) = ((float)(at.X / pair.Desk.Size.Width), (float)(at.Y / pair.Desk.Size.Height));
            pair.Frame();
            pair.Frame();
        }

        string About(int which, int place)
        {
            To(On(which, place));
            return both.CardNow?.Title ?? both.Tip ?? "";
        }

        Assert.Equal(("Coolant", "Red Beam", "Shell", "Nothing kept here"), (About(0, 0), About(1, 0), About(1, 2), About(1, 1)));
        Assert.StartsWith("Empty", About(0, 2), StringComparison.Ordinal);

        bool lifted = false;
        string Moved(EnbUiPoint from, EnbUiPoint to)
        {
            To(from);
            pair.Put(1, 0x100);
            To(new(from.X + 9, from.Y));
            lifted = pair.Desk.Dragged.IsOpen;
            To(to);
            pair.Put(1, 0x1000);
            pair.Frame();
            string moves = string.Join(" ; ", pair.World.SentMoves.Select(m => $"{m.From}/{m.FromSlot} to {m.To}/{m.ToSlot} x{m.Count}"));
            pair.World.SentMoves.Clear();
            return moves;
        }

        Assert.Equal("1/1 to 3/1 x5", Moved(On(0, 1), On(1, 1)));
        Assert.Equal("3/2 to 1/2 x7", Moved(On(1, 2), On(0, 2)));
        Assert.Equal("3/0 to 3/1 x1", Moved(On(1, 0), On(1, 1)));

        // While it is held only that one is dark, and not the slot of the same number of the other.
        To(On(1, 0));
        pair.Put(1);
        To(new(On(1, 0).X + 9, On(1, 0).Y));
        var dark = Assert.Single(both.Elements.OfType<EnbOwnIcon>(), static i => i.Brightness == .35f);
        Assert.True(dark.Bounds.Contains(On(1, 0)));
        pair.Put(1, 0x1000);
        pair.Frame();

        // The right button examines it.
        To(On(1, 0));
        pair.Put(2);
        pair.Put(2, 0x1000);
        pair.Frame();
        Assert.True(pair.Desk.Details.IsOpen && pair.Desk.Details.Shown.Data == pair.Windows.VaultA0!.Data98);
        pair.Desk.Details.Close();
        // With Shift it is all moved over, by its own window.
        To(On(1, 2));
        pair.Put(2, 0x100);
        pair.Put(2, 0x1100);
        pair.Frame();
        Assert.Equal((3, 2, 1, 7), pair.World.SentMoves.Select(m => (m.From, m.FromSlot, m.To, m.Count)).Single());
        pair.World.SentMoves.Clear();
        pair.World.Chat.Clear();

        // The client lets nothing of the vault be moved: neither out of it nor into it; the hold goes on.
        pair.Windows.VaultA0!.SetDrags(false);
        Assert.Equal(("", false), (Moved(On(1, 0), On(0, 2)), lifted));
        Assert.Equal(("", true), (Moved(On(0, 1), On(1, 1)), lifted));
        Assert.Equal("1/1 to 1/2 x5", Moved(On(0, 1), On(0, 2)));
        pair.Windows.VaultA0.SetDrags(true);
        Assert.Equal("3/0 to 1/2 x1", Moved(On(1, 0), On(0, 2)));

        // It is so only after the item was taken: it stays where it was.
        To(On(1, 0));
        pair.Put(1, 0x100);
        To(new(On(1, 0).X + 9, On(1, 0).Y));
        Assert.True(pair.Desk.Dragged.IsOpen);
        pair.Windows.VaultA0.SetDrags(false);
        To(On(0, 2));
        pair.Put(1, 0x1000);
        pair.Frame();
        Assert.Empty(pair.World.SentMoves);
        pair.Windows.VaultA0.SetDrags(true);
        // Another window has its items there when the button goes up, and in the same slot as many of the same kind.
        Keep(1, 72, 5);
        To(On(0, 1));
        pair.Put(2);
        both.Turned = true;
        pair.Frame();
        pair.Put(2, 0x1000);
        pair.Frame();
        Assert.False(pair.Desk.Details.IsOpen);
        both.Turned = false;
        pair.Frame();

        // One of the two goes: the other stays.
        pair.Windows.Apart = true;
        Assert.True(pair.Windows.OnAction(9));
        pair.Frame();
        Assert.Equal((0, 3), (both.Of(1).Length, both.Of(0).Length > 3 ? 3 : both.Of(0).Length));
        Assert.Equal("", Moved(On(1, 0), On(0, 2)));
        both.Leave();
        pair.World.IsStationShown = false;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatChangesUnderTheHandIsNotMoved() => With(pair =>
    {
        pair.Put(0, 73, 4, price: 5);
        pair.Put(1, -1, 0);
        pair.Put(2, 76, 9);
        pair.Open();
        // Another price of the same item, while the mouse rests on it.
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        Assert.Contains("Price 5\n", pair.Here.Tip);
        pair.Put(0, 73, 4, price: 1234);
        pair.Frame();
        Assert.Contains("Price 1,234\n", pair.Here.Tip);
        void Drag(EnbUiPoint to, Action? meanwhile = null)
        {
            pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
            pair.Press(1, 0x100);
            pair.Point(new(3, 3));
            Assert.True(pair.Desk.Dragged.IsOpen);
            meanwhile?.Invoke();
            pair.Frame();
            pair.Point(to);
            pair.Release();
            Assert.False(pair.Desk.Dragged.IsOpen);
        }

        // One less than was taken, or something else: it stays.
        Drag(pair.Middle(EnbOwnItemWindow.ItemSlot, 1), () => pair.Put(0, 73, 3));
        Drag(pair.Middle(EnbOwnItemWindow.ItemSlot, 1), () => pair.Put(0, 75, 3));
        // Beside the slots, on the window: nothing.
        Drag(new(pair.Here.Bounds.X + 5, pair.Here.Bounds.Y + 5));
        Assert.Empty(pair.World.SentMoves);
        Assert.False(pair.World.Question34!.Open7C || pair.Windows.Cargo9C!.TransactionC4!.State00 != 0);
        Drag(pair.Middle(EnbOwnItemWindow.ItemSlot, 1));
        Assert.Equal([(1, 0, 1, 1, 3)], pair.World.SentMoves);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKindsOpenWithTheLeftButtonAndCloseWithAClickBeside() => With(pair =>
    {
        pair.Put(0, 73, 4);
        pair.Open();
        pair.Point(pair.Middle(EnbOwnInventory.KindButton));
        pair.Press(2);
        pair.Release();
        Assert.False(pair.Here.KindsOpen);
        pair.Press(1);
        pair.Release();
        Assert.True(pair.Here.KindsOpen);
        // With Ctrl, but nobody to sell it to: a click as every other.
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        pair.Press(1, 0x200);
        pair.Release();
        Assert.False(pair.Here.KindsOpen);
        Assert.Empty(pair.World.SentMoves);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OneIsExaminedBoughtAndSoldAsInTheClient() => With(pair =>
    {
        pair.Put(0, 73, 4);
        pair.Put(1, -1, 0);
        pair.Open();
        pair.World.Triggers.Clear();
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        pair.Press(2);
        pair.Release();
        var info = pair.Desk.Details;
        Assert.True(info.IsOpen);
        Assert.Equal((pair.Windows.Cargo9C!.Items, 0), info.Shown);
        Assert.Equal([0xE], pair.World.Triggers);
        pair.Press(2);
        pair.Release();
        Assert.False(info.IsOpen); // the same once more
        // An empty slot has nothing to examine.
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 1));
        pair.Press(2);
        pair.Release();
        Assert.False(info.IsOpen);
        // With the vendor there: Shift sells all, Ctrl one; a click alone says which one is meant.
        int chosen = -1;
        pair.Here.ToSell = () => pair.World.IsVendorOpen1298 ? chosen : null;
        pair.Here.ChosenToSell = slot => chosen = slot;
        pair.World.SentMoves.Clear();
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        pair.Press(1);
        pair.Release();
        Assert.Equal(-1, chosen);
        pair.World.IsVendorOpen1298 = true;
        foreach (ushort flags in new ushort[] { 0x100, 0x200, 0 })
        {
            pair.Press(1, flags);
            pair.Release();
        }
        Assert.Equal([(1, 0, 4, 0, 4), (1, 0, 4, 0, 1)], pair.World.SentMoves);
        Assert.Equal(["0 Selling stack of 4 Red Beam.", "0 Selling Red Beam."], pair.World.Chat);
        Assert.Equal(0, chosen);
        pair.Frame();
        // Red round the one that is meant.
        Assert.Equal(4, pair.Here.Elements.OfType<EnbInterfaceTextElement>().Count(e => e.Fill == new EnbRgb(1, 0, 0)));
    });

    /// <summary>What is gone is not kept: the places behind a list that got shorter, what was pressed, what went with the mouse, and all of it when the window closes.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsGoneIsNotKept() => With(pair =>
    {
        object? Of(object of, Type type, string name) => type.GetField(name, Own)!.GetValue(of);
        int Kept() => ((Array)Of(pair.Here, typeof(EnbOwnItemWindow), "_lots")!).Cast<object>().Sum(lot => ((EnbOwnItem[]?)lot.GetType().GetField("Items")!.GetValue(lot) ?? []).Count(i => i.Owner is not null || i.Item is not null || i.Icon is not null));
        EnbOwnItem Pressed() => (EnbOwnItem)Of(pair.Here, typeof(EnbOwnItemWindow), "_pressed")!;
        EnbOwnItem Dragged() => (EnbOwnItem)Of(pair.Desk.Dragged, typeof(EnbOwnItemDrag), "_item")!;
        Fill(pair, 40, 3);
        pair.Open();
        Assert.Equal(40, Kept());
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 3));
        pair.Press(1);
        Assert.NotNull(Pressed().Owner);
        pair.Point(new(5, 5));
        Assert.NotNull(Dragged().Owner);
        pair.Release();
        pair.Frame();
        Assert.True(Pressed() is { Owner: null, Item: null, Icon: null } && Dragged() is { Owner: null, Item: null, Icon: null });
        // The words "beam" leave the client's list as it is; its own way to look for a kind makes it shorter.
        pair.Windows.Cargo9C!.FilterEC!.Select(3);
        pair.Frame();
        int count = ((EnbInventoryData)pair.Windows.Cargo9C.Data98!).GetSlotCount();
        Assert.Equal(count, Kept());
        pair.Windows.OnAction(8);
        pair.Frame();
        Assert.False(pair.Here.IsOpen);
        Assert.Equal(0, Kept());
        pair.Windows.OnAction(8);
        pair.Frame();
        Assert.True(pair.Here.IsOpen && Kept() == ((EnbInventoryData)pair.Windows.Cargo9C.Data98!).GetSlotCount());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(pair =>
    {
        Fill(pair, 40, 3);
        pair.Rich(1000, 7);
        pair.Open();
        pair.Windows.Cargo9C!.Info9C!.Close();
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 3));
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
        }
        for (int i = 0; i < 300; i++) Quiet();
        int layouts = pair.Here.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, pair.Here.Layouts);
        NextModernChatTests.NoFault();
        // With an item at the mouse too.
        pair.Press(1);
        pair.Point(new(5, 5));
        Assert.True(pair.Desk.Dragged.IsOpen);
        for (int i = 0; i < 300; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        // Closed while it is dragged: the mouse has its picture again, and nothing is moved.
        pair.World.SentMoves.Clear();
        Assert.True(((EnbItemsTestWorld.Pointer)pair.World.Mouse!).Hidden);
        pair.Windows.OnAction(8);
        pair.Frame();
        Assert.False(pair.Desk.Dragged.IsOpen || pair.Here.IsOpen || ((EnbItemsTestWorld.Pointer)pair.World.Mouse).Hidden);
        pair.Release();
        Assert.Empty(pair.World.SentMoves);

        uint heap = 0;
        var icon = pair.World.FindItem(70)!.GetIconTexture()!;
        icon.ReleaseRef();
        int references = icon.RefCount;
        for (int i = 0; i < 100; i++)
        {
            pair.Windows.OnAction(8);
            pair.Frame();
            Assert.True(pair.Here.IsOpen);
            pair.Windows.OnAction(8);
            pair.Frame();
            Assert.False(pair.Here.IsOpen);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.Equal(references, icon.RefCount);
    });
}
