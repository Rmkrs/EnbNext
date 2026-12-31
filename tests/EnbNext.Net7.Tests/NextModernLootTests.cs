using System.Reflection;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What is in a wreck or is mined, "Loot all", what another client of the player mines, and how many of a pile are moved, of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernLoot, .ModernRemoteHarvest, .ModernQuestions).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe partial class NextModernLootTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernLootTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
    }

    private const uint Wreck = 50, Rock = 51;

    private static readonly (int Id, int Type, string Name, int Level, int Flags)[] s_things =
    [
        (570, 0xD, "Raw Ore", 0, 0x80), (571, 0xE, "Beam", 2, 0), (572, 0xA, "Rounds", 1, 0), (573, 2, "Shield", 4, 0), (574, 6, "Engine", 5, 0),
    ];

    /// <summary>The player's other clients.</summary>
    private sealed class Others : IEnbOwnFarHarvests
    {
        public readonly List<string> Asked = [];
        public EnbOwnFarHarvest? Open { get; set; }
        public void Take(EnbOwnFarHarvest harvest, int slot) => Asked.Add($"harvestItem {harvest.Target} {slot} {harvest.Pilot}");
        public void Close(EnbOwnFarHarvest harvest) => Asked.Add($"harvestClose {harvest.Target} 0 {harvest.Pilot}");
        public EnbOwnFarPilot[] At(uint target) => [];
        public void Prospect(EnbOwnFarPilot pilot, uint target) => throw new InvalidOperationException();
        public int? ReactorOf(uint avatar) => null;
    }

    /// <summary>What the cockpit does when the button of its window is pressed.</summary>
    private sealed class Cockpit(Both both) : IEnbCockpitItemsOwner
    {
        public void OnItemsButton(EnbCockpitItemsWindow window) => both.Here.Add($"close {(window == both.Harvest ? Rock : Wreck)}");
    }

    private sealed class Both : IDisposable
    {
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbCockpitItemsWindow Hulk, Harvest;
        public readonly EnbOwnLoot Loot;
        public readonly EnbOwnHowMany HowMany;
        public readonly Others Others = new();
        public readonly List<string> Here = [];
        private readonly EnbClientGameObject _wreck, _rock;
        public EnbClientGameObject WreckHere => _wreck;
        public EnbClientGameObject RockHere => _rock;
        public int Compared;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            var world = pair.World;
            foreach (var t in s_things) world.AddItem((uint)t.Id, t.Type, world.Icon1, t.Name, t.Level, 100, t.Flags);
            _wreck = new(world.World, 0x19, Wreck);
            _rock = new(world.World, 0x26, Rock);
            for (int i = 0; i < 40; i++)
            {
                Set(false, i, i < 24 ? -1 : -2, 0);
                Set(true, i, i < 12 ? -1 : -2, 0);
            }
            var cockpit = new Cockpit(this);
            Hulk = Make(cockpit, EnbInventoryWindowKind.HulkCargo);
            Harvest = Make(cockpit, EnbInventoryWindowKind.HarvestCargo);
            Loot = new(pair.Desk, () => Harvest.Open7C ? new(Harvest, _rock, true, true) : Hulk.Open7C ? new(Hulk, _wreck, false, true) : new(null, null, false, true), id => id == Rock ? _rock : null, pair.Here) { Others = Others };
            HowMany = new(pair.Desk, () => pair.Windows.Cargo9C is { TransactionC4.State00: 1 } cargo ? cargo : null);
            pair.Desk.Followers.Add(Loot);
            pair.Desk.Followers.Add(HowMany);
        }

        private EnbCockpitItemsWindow Make(IEnbCockpitItemsOwner owner, EnbInventoryWindowKind kind)
        {
            var window = new EnbCockpitItemsWindow(owner, Pair.World, kind);
            window.Load();
            window.SetView(Pair.View, false);
            return window;
        }

        public void Dispose()
        {
            foreach (EnbOwnPage window in new EnbOwnPage[] { Loot, HowMany })
            {
                window.Leave();
                Pair.Desk.Followers.Remove(window);
            }
            foreach (var window in new[] { Hulk, Harvest })
            {
                window.SetView(null, false);
                window.Release();
            }
        }

        private EnbItemAuxData* Item(bool mined, int slot) => (EnbItemAuxData*)(mined ? ((EnbHarvestableAuxData*)_rock.AuxDataTree)->HarvestableResources.Begin[slot] : ((EnbHulkAuxData*)_wreck.AuxDataTree)->Cargo.Begin[slot]);

        /// <summary>What is in a slot of the wreck or of the asteroid, in both.</summary>
        public void Set(bool mined, int slot, int id, int count)
        {
            var item = Item(mined, slot);
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
            EnbItemsTestWorld.Set(&item->Structure, -1f);
            EnbItemsTestWorld.Set(&item->Quality, -1f);
        }

        public void Fill(bool mined, int seed, int count)
        {
            var random = new Random(seed);
            for (int i = 0; i < (mined ? 12 : 24); i++) Set(mined, i, i < count ? s_things[random.Next(s_things.Length)].Id : -1, i < count ? 1 + random.Next(2) * random.Next(90) : 0);
        }

        /// <summary>One is taken out: the server moves the rest up.</summary>
        public void TakeFirst(bool mined)
        {
            var items = Enumerable.Range(0, mined ? 12 : 24).Select(i => (Id: Item(mined, i)->ItemTemplateID.Value, Count: Item(mined, i)->StackCount.Value)).Where(static i => i.Id >= 0).ToArray();
            for (int i = 0; i < items.Length; i++)
                if (i + 1 < items.Length) Set(mined, i, items[i + 1].Id, items[i + 1].Count);
                else Set(mined, i, -1, 0);
        }

        public void Named(string name)
        {
            NextOwnWorld.Set(&((EnbHulkAuxData*)_wreck.AuxDataTree)->Name, name);
            NextOwnWorld.Set(&((EnbHarvestableAuxData*)_rock.AuxDataTree)->Name, name);
        }

        public void Frames(int count = 3)
        {
            for (int i = 0; i < count; i++)
            {
                Pair.Frame();
                _wreck.NormalizeAuxData();
                _rock.NormalizeAuxData();
            }
        }

        public void Opens(bool mined)
        {
            Pair.World.Target = mined ? _rock : _wreck;
            (mined ? Harvest : Hulk).Open();
            Frames();
            Assert.True(Loot.IsOpen);
            Forget();
        }

        public void Closes()
        {
            foreach (var window in new[] { Hulk, Harvest }) if (window.Open7C) window.Close();
            Frames();
        }

        public void Forget()
        {
            foreach (var list in (List<string>[])[Here, Others.Asked, Pair.Asked, Pair.Sounds, s_sounds]) list.Clear();
            Pair.World.SentMoves.Clear();
        }

        public void Compare(string what) => Compared += NextModernSame.Compare(Pair.Desk, [.. new EnbOwnWindow[] { Loot, HowMany }.Where(w => w.IsOpen)], what);

        public void CompareAll(string what)
        {
            Compare(what);
            foreach (var hit in Loot.Hits.ToArray())
            {
                Pair.Point(new(1, 1));
                Pair.Point(hit.Bounds.Center);
                Compare($"{what}, mouse on {hit.Part}/{hit.Index}");
            }
            Pair.Point(new(1, 1));
        }

        public void Click(int part, int index = 0, byte button = 1, ushort flags = 0)
        {
            Pair.PointAt(Loot, part, index);
            Pair.Press(button, flags);
            Pair.Release();
            Frames();
        }

        /// <summary>What was asked for, in both.</summary>
        public void SameDeeds(string what)
        {
            var here = Here.Concat(Others.Asked).Concat(Moves()).ToList();
            NextFixed.Is(what, here);
            NextFixed.Is((object)Pair.Sounds.Concat(s_sounds).ToArray());
            Forget();
        }

        public IEnumerable<string> Moves()
        {
            foreach (var m in Pair.World.SentMoves)
            {
                Assert.Equal((0, -1, -1), (m.To, m.ToSlot, m.Count));
                yield return $"take {m.From}/{m.FromSlot} of {(m.From == 6 ? Wreck : Rock)}";
            }
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        var icon = world.FindItem(70)!.GetIconTexture()!;
        string name = icon.Name.ToString();
        icon.ReleaseRef();
        for (int i = 0; i < 28; i++) pair.Put(i, i % 3 == 0 ? 70 + i % 4 : -1, i % 3 == 0 ? 1 + i : 0);
        rig.Said.Clear();
        using (var both = new Both(pair)) body(both);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, "Red Dragon Raider")]
    [InlineData(1.25, "A wreck whose name is far too long for a window of four columns, however wide it may be made")]
    [InlineData(1.5, "")]
    public void WhatIsFoundLooksAsTodays(double scale, string name) => With(both =>
    {
        both.Named(name);
        foreach (bool mined in new[] { false, true })
            foreach (bool all in new[] { false, true })
            {
                both.Loot.OffersAll = all;
                both.Fill(mined, 3, 10);
                both.Opens(mined);
                string what = $"{(mined ? "mined" : "a wreck")}, all {all}";
                both.CompareAll(what);
                // The rows stay as they were while it gets less, and there come more with more.
                for (int left = 9; left >= 0; left -= 3)
                {
                    both.Fill(mined, left, left);
                    both.Frames();
                    both.Compare($"{what}, {left} left");
                }
                both.CompareAll(what + ", nothing left");
                both.Set(mined, 3, 573, 1);
                both.Set(mined, 7, 572, 88);
                both.Frames();
                both.CompareAll(what + ", empty slots between");
                both.Closes();
                Assert.False(both.Loot.IsOpen);
                both.Compare(what + ", closed");
                both.Fill(mined, 1, 2);
                both.Opens(mined);
                both.Compare(what + ", another one");
                both.Fill(mined, 4, mined ? 12 : 15);
                both.Frames();
                both.Compare(what + ", more than at first");
                both.Closes();
            }

        // One takes the place of the other without a frame between them: it has its own rows.
        both.Fill(false, 3, 10);
        both.Fill(true, 1, 2);
        both.Opens(false);
        both.Opens(true);
        both.Compare("what is mined over a wreck");
        both.Closes();
        Assert.True(both.Compared > 500, both.Compared.ToString());
    }, scale);

    private static void Shares(Both both, string pilot, int count)
        => both.Others.Open = new(pilot, Rock, [.. Enumerable.Range(0, count).Select(i => (Slot: i * 2, It: s_things[i % s_things.Length], Count: 1 + i * 7)).Select(i => new EnbOwnFarItem(i.Slot, i.It.Id, i.It.Name, 1, 2, i.It.Type, i.It.Level, both.Pair.World.Icon1, i.Count))]);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void WhatAnotherClientMinesLooksAndDoesAsToday(double scale) => With(both =>
    {
        both.Named("Glowing asteroid of which there is much to be told");
        both.Pair.Open();
        both.Loot.OffersAll = true; // there is no such button here
        foreach (int count in new[] { 3, 7, 0 })
        {
            Shares(both, "Ann", count);
            both.Frames();
            Assert.True(both.Loot.IsOpen);
            both.CompareAll($"{count} things");
        }
        Shares(both, "Bo", 6);
        both.Frames();
        both.Forget();
        for (int i = 0; i < 6; i++)
        {
            both.Click(EnbOwnLoot.Far, i);
            both.SameDeeds("thing " + i);
        }
        both.Click(EnbOwnWindow.CloseButton);
        both.SameDeeds("the cross");
        Assert.True(both.Loot.IsOpen); // until he has closed it
        // What this client has itself goes before it.
        both.Fill(false, 2, 3);
        both.Opens(false);
        both.Compare("a wreck of his own");
        Assert.Contains(both.Loot.Hits, h => h.Part == EnbOwnItemWindow.ItemSlot);
        both.Closes();
        both.Compare("the other one's again");
        both.Others.Open = null;
        both.Frames();
        Assert.False(both.Loot.IsOpen);
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickTakesItAndTheCrossClosesIt() => With(both =>
    {
        both.Named("Wreck");
        int taken = 0;
        foreach (bool mined in new[] { false, true })
        {
            both.Fill(mined, 5, 9);
            both.Set(mined, 4, -1, 0);
            both.Opens(mined);
            Assert.True(EnbOwnInterface.Replaces((mined ? both.Harvest : both.Hulk).Key));
            foreach (var hit in both.Loot.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray())
                foreach (ushort flags in new ushort[] { 0, 0x100, 0x200 })
                {
                    both.Click(hit.Part, hit.Index, 1, flags);
                    taken += both.Pair.World.SentMoves.Count;
                    both.SameDeeds($"mined {mined}, slot {hit.Index}, {flags:X}");
                }
            // The right button examines it, and takes nothing.
            both.Click(EnbOwnItemWindow.ItemSlot, 1, 2);
            Assert.Empty(both.Pair.World.SentMoves);
            Assert.True(both.Pair.Desk.Details.IsOpen);
            both.Pair.CloseDetails();
            both.Forget();
            // Something else lies there when the button is let go.
            both.Pair.PointAt(both.Loot, EnbOwnItemWindow.ItemSlot, 0);
            both.Pair.Press(1, 0);
            both.Set(mined, 0, 574, 3);
            both.Frames(1);
            both.Pair.Release();
            both.Frames();
            Assert.Empty(both.Pair.World.SentMoves);
            both.Forget();
            both.Click(EnbOwnWindow.CloseButton);
            both.SameDeeds("the cross");
            both.Closes();
        }
        Assert.Equal(48, taken);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AllIsTakenOneAfterTheOther() => With(both =>
    {
        uint now = 1000;
        both.Pair.Desk.Clock = () => now;
        both.Loot.OffersAll = true;
        both.Fill(false, 5, 3);
        both.Opens(false);
        var sent = both.Pair.World.SentMoves;
        var button = both.Loot;
        bool Can() => button.Hits.Any(h => h.Part == EnbOwnLoot.All) && !Runs();
        bool Runs() => ((EnbNextLootAll)typeof(EnbOwnLoot).GetField("_all", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(button)!).IsRunning;
        void After(uint passed)
        {
            now += passed;
            both.Frames(1);
        }

        bool Dim() => button.Elements.OfType<EnbInterfaceTextElement>().First(e => e.Bounds == button.Hits.First(h => h.Part == EnbOwnLoot.All).Bounds).Opacity < 1f;
        Assert.False(Dim());
        both.Click(EnbOwnLoot.All);
        Assert.Equal((1, 6, 0, true), (sent.Count, sent[0].From, sent[0].FromSlot, Runs()));
        Assert.True(Dim());
        // The server takes it out; the beam carries it for a while; it lies in the hold; a pause; the next one.
        After(1900);
        both.TakeFirst(false);
        After(50);
        After(14900);
        Assert.Equal((1, true), (sent.Count, Runs()));
        both.Pair.Put(1, 70, 4);
        After(0);
        After(240);
        Assert.Single(sent);
        ((EnbNextLootAll)typeof(EnbOwnLoot).GetField("_all", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(button)!).Begin(both.Hulk, Wreck, now); // the button is off; whoever else calls it begins nothing anew
        Assert.Single(sent);
        After(10);
        Assert.Equal((2, 0), (sent.Count, sent[1].FromSlot));
        both.TakeFirst(false);
        After(10);
        both.Pair.Put(2, 71, 4);
        After(10);
        After(250);
        Assert.Equal(3, sent.Count);
        both.TakeFirst(false);
        After(10);
        Assert.Equal((3, false), (sent.Count, Runs()));

        void Again(int things)
        {
            both.Fill(false, 7, things);
            both.Frames();
            sent.Clear();
            Assert.True(Can());
            both.Click(EnbOwnLoot.All);
            Assert.Equal((1, true), (sent.Count, Runs()));
        }

        // The server does nothing for two seconds.
        Again(4);
        After(1999);
        Assert.True(Runs());
        After(1);
        Assert.Equal((1, false), (sent.Count, Runs()));
        // It never comes into the hold, which is full.
        Again(4);
        both.TakeFirst(false);
        After(10);
        After(14999);
        Assert.True(Runs());
        After(1);
        Assert.Equal((1, false), (sent.Count, Runs()));
        // It comes to a pile of its kind in the hold; or takes the place of something else with as many.
        Again(4);
        foreach (var (kind, count, sends) in new[] { (71, 5, 2), (70, 5, 3) })
        {
            both.TakeFirst(false);
            After(10);
            both.Pair.Put(2, kind, count);
            After(10);
            After(250);
            Assert.Equal((sends, true), (sent.Count, Runs()));
        }

        // Another window comes before this one: what is mined, with less in it, but not nothing.
        both.Fill(true, 1, 1);
        both.Opens(true);
        After(10);
        Assert.False(Runs());
        both.Closes();
        both.Opens(false);
        Assert.False(Dim());
        // The window closes.
        Again(4);
        both.Closes();
        Assert.False(Runs());
        both.Opens(false);
        After(3000);
        Assert.Empty(sent);
        // An empty slot before the first thing.
        both.Fill(false, 7, 0);
        both.Set(false, 5, 571, 1);
        both.Frames();
        both.Click(EnbOwnLoot.All);
        Assert.Equal((1, 5), (sent.Count, sent[0].FromSlot));
        both.Closes();
        both.Forget();
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void HowManyIsAskedAsToday(double scale) => With(both =>
    {
        var pair = both.Pair;
        pair.Open();
        pair.Put(0, 70, 1234);
        both.Frames();
        // From the pile in the first slot to the second one, which is empty, in both.
        void Ask()
        {
            pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, 0);
            pair.Press(1, 0);
            pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, 1);
            pair.Release();
            both.Frames();
            NextFixed.Is(both.HowMany.IsOpen);
            pair.World.SentMoves.Clear();
        }

        void Same(int? moved, string what)
        {
            both.Frames();
            Assert.False(both.HowMany.IsOpen, what);
            Assert.Equal(moved is { } n ? [n] : [], pair.World.SentMoves.Select(m => m.Count));
        }

        EnbUiRect Track() => both.HowMany.Hits.Single(h => h.Part == EnbOwnHowMany.Track).Bounds;
        void To(double part)
        {
            var t = Track();
            pair.Point(new(t.X + t.Width * part, t.Center.Y));
            both.Frames(1);
        }

        void Key(ushort key)
        {
            Assert.True(pair.Put(key));
            both.Frames(1);
        }

        Ask();
        both.Compare("asked");
        foreach (double part in new[] { .4567, 0, 1.01, -1, .123, 1.4, .9012 })
        {
            To(part);
            both.Compare("the mouse at " + part);
        }
        To(.2503);
        pair.Press(1, 0);
        pair.Release();
        Same(308, "a click");
        Ask();
        foreach (char c in "99") Key(c);
        both.Compare("typed");
        To(.5003);
        both.Compare("typed goes before the mouse");
        foreach (char c in "99") Key(c);
        both.Compare("too many");
        Key(EnbInventoryKeys.Back);
        both.Compare("less");
        foreach (char c in "99") Key(EnbInventoryKeys.Back);
        both.Compare("nothing typed any more");
        Key('7');
        Key(EnbInventoryKeys.Enter);
        Same(7, "Enter");
        Ask();
        To(.5003);
        Key(EnbInventoryKeys.Escape);
        Same(null, "Escape");
        Ask();
        pair.Press(2, 0);
        pair.Release();
        both.Frames();
        Assert.False(both.HowMany.IsOpen);
        Assert.Empty(pair.World.SentMoves);
        // The Modern UI goes while it is asked: the client's own bar is seen.
        Ask();
        var bar = pair.Windows.Cargo9C!.TransactionC4!.Quantity08!;
        Assert.False(bar.Frame5C!.IsInScene() || bar.Number50!.IsInScene());
        both.HowMany.Leave();
        Assert.True(bar.Frame5C.IsInScene() && bar.Number50.IsInScene() && !bar.Done40);
        pair.Windows.Cargo9C.TransactionC4.Cancel();
        both.Forget();
    }, scale);

    /// <summary>Asked at the left edge of the screen it is all on it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HowManyStaysOnTheScreen() => With(both =>
    {
        var pair = both.Pair;
        pair.Open();
        pair.Put(0, 70, 1234);
        both.Frames();
        var from = new EnbUiPoint(pair.Here.Bounds.X + 3, pair.Here.Bounds.Y + 3);
        pair.Point(from);
        Assert.Equal(EnbOwnWindow.Body, pair.Here.Hover.Part);
        pair.Put(1);
        pair.Point(new(from.X / 2, from.Y));
        pair.Point(new(3, from.Y));
        pair.Put(1, 0x1000);
        both.Frames();
        pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, 0);
        pair.Put(1);
        pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, 1);
        double mouse = pair.Desk.Pointer.X;
        pair.Put(1, 0x1000);
        both.Frames();
        Assert.True(both.HowMany.IsOpen && mouse < both.HowMany.Bounds.Width / 2 && both.HowMany.Bounds.X == 0, $"{mouse} {both.HowMany.Bounds}");
        pair.Put(EnbInventoryKeys.Escape);
        both.Frames();
        both.Forget();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        both.Named("Wreck");
        both.Loot.OffersAll = true;
        both.Fill(false, 5, 9);
        var pair = both.Pair;
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
        }

        void None(string what)
        {
            for (int i = 0; i < 300; i++) Quiet();
            int layouts = both.Loot.Layouts;
            EnbAllocations.None(300, Quiet);
            Assert.True(layouts == both.Loot.Layouts, what);
        }

        both.Opens(false);
        pair.PointAt(both.Loot, EnbOwnItemWindow.ItemSlot, 0);
        both.Frames();
        None("a wreck");
        both.Closes();
        Shares(both, "Ann", 5);
        both.Frames();
        None("another client's");
        both.Others.Open = null;
        both.Frames();
        uint heap = 0;
        int references = 0;
        var icon = pair.World.FindItem(570)!.GetIconTexture()!;
        for (int i = 0; i < 60; i++)
        {
            both.Opens(false);
            both.Closes();
            Shares(both, "Ann", 5);
            both.Frames();
            both.Others.Open = null;
            both.Frames();
            Assert.False(both.Loot.IsOpen);
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal((heap, references), (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount));
        icon.ReleaseRef();
    });
}
