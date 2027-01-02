using System.Reflection;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The vault of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernVault), with the hold beside it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernVaultTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernVaultTests()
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

    private static readonly (int Id, int Type, string Name, int Level, int Flags)[] s_things =
    [
        (270, 0xD, "Vault Ore", 0, 0x80), (271, 0xE, "Zeta Beam", 2, 0), (272, 0xE, "Alpha beam", 9, 0), (273, 0xA, "Rounds", 1, 0), (274, 0xB, "Cloak", 3, 0), (275, 2, "Shield", 4, 0), (276, 6, "Engine", 5, 0), (277, 0xD, "Silk", 1, 0x88), (278, 0x12, "Focus", 7, 0),
    ];

    internal sealed class Both : IDisposable
    {
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbOwnVault Vault;
        public int Compared;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            foreach (var t in s_things) pair.World.AddItem((uint)t.Id, t.Type, pair.World.Icon1, t.Name, t.Level, 100, t.Flags);
            for (int i = 0; i < Slots; i++) Set(i, -2, 0);
            Vault = new(pair.Desk, () => pair.Windows, pair.Here);
            pair.Desk.Followers.Add(Vault);
            Station(true);
        }

        public static int Slots => 96;
        public EnbVaultWindow Theirs => Pair.Windows.VaultA0!;

        public void Dispose()
        {
            Vault.Leave();
            Pair.Desk.Followers.Remove(Vault);
        }

        public void Station(bool on)
        {
            Pair.World.IsStationShown = on;
        }

        /// <summary>A slot of the vault in both, -1 empty, -2 none.</summary>
        public void Set(int slot, int id, int count)
        {
            var item = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)Pair.World.Tree)->SecureInventory.Begin[slot];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
            EnbItemsTestWorld.Set(&item->Structure, -1f);
            EnbItemsTestWorld.Set(&item->Quality, -1f);
        }

        public void Frames(int count = 4)
        {
            for (int i = 0; i < count; i++) Pair.Frame();
        }

        /// <summary>The key of the client, and the earlier client's button.</summary>
        public void Toggle()
        {
            Assert.True(Pair.Windows.OnAction(9));
            Frames();
        }

        public void Open(bool heard = false)
        {
            Toggle();
            NextFixed.Is(Vault.IsOpen && Pair.Here.IsOpen);
            if (heard) return;
            Pair.Sounds.Clear();
            s_sounds.Clear();
        }

        public string? IdOf(EnbOwnWindow window, int part, int index) => window != Vault ? NextModernInventoryTests.Pair.Id(part, index) : part switch
        {
            EnbOwnWindow.Body => "mvault/frame",
            EnbOwnWindow.CloseButton => "mvault/close",
            EnbOwnWindow.ScrollTrack => "mvault/rows/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mvault/rows/scrollThumb",
            EnbOwnWindow.Line => "mvault/search",
            EnbOwnItemWindow.ItemSlot => "mvault/slot/" + index,
            EnbOwnVault.KindButton => "mvault/filter",
            EnbOwnVault.SortButton => "mvault/sort",
            EnbOwnStock.ViewButton => "mvault/view",
            EnbOwnVault.KindList => "mvault/filterFrame",
            EnbOwnVault.Kind => "mvault/filter/" + index,
            EnbOwnVault.Ground => "mvault/grid",
            _ => $"?{part}/{index}",
        };

        public void Compare(string what)
        {
            // The one that was used last lies on top, on both sides; what goes with the mouse over all.
            var order = (List<EnbOwnWindow>)typeof(EnbOwnDesk).GetField("_order", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Pair.Desk)!;
            Compared += NextModernSame.Compare(Pair.Desk, [.. order.Where(w => w.IsOpen && (w == Vault || w == Pair.Here)), .. Pair.Desk.Dragged.IsOpen ? [Pair.Desk.Dragged] : Array.Empty<EnbOwnWindow>()], what);
        }

        public void Point(int part, int index = 0) => Pair.PointAt(Vault, part, index);

        public void Click(int part, int index = 0, byte button = 1, ushort flags = 0)
        {
            Point(part, index);
            Pair.Press(button, flags);
            Pair.Release();
            Frames();
        }

        public void SameDeeds(string what)
        {
            // Of what goes out of the vault its own window asks how many, or whether to throw it away.
            var way = Theirs.TransactionC4!;
            if (way.State00 == 1)
            {
                NextFixed.Is(way.Quantity08!.Most44);
            }
            bool throws = Pair.World.Question34!.Open7C;
            if (way.State00 != 0 && !throws) way.Cancel();
            Pair.Sounds.AddRange(s_sounds);
            s_sounds.Clear();
            Pair.SameDeeds(what);
            way.Cancel();
        }
    }

    internal static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        rig.Said.Clear();
        var icon = world.FindItem(70)!.GetIconTexture()!;
        string name = icon.Name.ToString();
        icon.ReleaseRef();
        using (var both = new Both(pair)) body(both);
        Assert.Empty(rig.Said);
    });

    private static void Fill(Both both, int seed, int slots)
    {
        var random = new Random(seed);
        for (int i = 0; i < slots; i++) both.Set(i, random.Next(4) == 0 ? -1 : s_things[random.Next(s_things.Length)].Id, 1 + random.Next(2) * random.Next(90));
        for (int i = 0; i < 28; i++) both.Pair.Put(i, i % 3 == 0 ? 70 + i % 4 : -1, i % 3 == 0 ? 1 + i : 0);
        both.Pair.Rich(5, 0);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 36)]
    [InlineData(1, 2, 96)]
    [InlineData(1.25, 3, 72)]
    [InlineData(1, 4, 5)]
    public void TheVaultLooksAsTodays(double scale, int seed, int slots) => With(both =>
    {
        Fill(both, seed, slots);
        both.Open();
        both.Compare("opened");
        foreach (var (part, index) in both.Vault.Hits.Select(h => (h.Part, h.Index)).ToArray())
        {
            both.Point(part, index);
            both.Compare("mouse on " + both.IdOf(both.Vault, part, index));
        }
        // The kinds; the hold has its own.
        for (int kind = 11; kind >= 0; kind--)
        {
            both.Click(EnbOwnVault.KindButton);
            Assert.True(both.Vault.KindsOpen);
            both.Compare("the kinds");
            both.Point(EnbOwnVault.Kind, kind);
            both.Compare("on kind " + kind);
            both.Click(EnbOwnVault.Kind, kind);
            both.SameDeeds("kind " + kind);
            both.Compare("kind " + kind);
        }
        // The line to search in.
        both.Click(EnbOwnWindow.Line);
        both.Compare("typing");
        foreach (char letter in "BEAM")
        {
            Assert.True(both.Pair.Put(letter));
            both.Frames(1);
            both.Compare("typed " + both.Vault.SearchText);
        }
        Assert.Equal("beam", both.Vault.SearchText);
        Assert.True(both.Pair.Put(0xD));
        both.Frames(1);
        both.Compare("Enter keeps it");
        // All full.
        for (int i = 0; i < slots; i++) both.Set(i, 271, 1);
        both.Frames();
        both.Compare("full");
        Assert.True(both.Compared > 1000, both.Compared.ToString());
    }, scale);

    /// <summary>Of 96 slots 59 had their numbers and no picture. Here 96 kinds of items, each with a picture of its own; of every second one the server tells only when the vault is open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachItemHasItsPictureAlsoWhenTheServerTellsOfItLater() => With(both =>
    {
        const int First = 300, Slots = 96;
        var (world, vault) = (both.Pair.World, both.Vault);
        List<int> icons = [];
        using (var ini = new EnbIniClass())
        {
            ini.LoadFile(EnbClientGameObject.Files!, "basset.ini");
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; icons.Count < Slots && i < 20000; i++)
                if (ini.FindEntry(System.Text.Encoding.ASCII.GetBytes("BASE-" + i), "Icon"u8) is { } entry && files.Add(System.Text.Encoding.Latin1.GetString(entry.Value))) icons.Add(i);
        }

        Assert.Equal(Slots, icons.Count);
        void Tell(int from)
        {
            for (int i = from; i < Slots; i += 2) world.AddItem((uint)(First + i), 0xD, icons[i], "Thing " + i, 1, 100);
        }

        Tell(0);
        for (int i = 0; i < Slots; i++)
        {
            both.Set(i, -1, 0);
            var item = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin[i];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, First + i);
            EnbItemsTestWorld.Set(&item->StackCount, 2 + i);
        }

        both.Open();
        var different = new HashSet<EnbTextureClass>(ReferenceEqualityComparer.Instance);
        int Look(int from)
        {
            var seen = new HashSet<int>();
            for (int rows = 0; rows < 60 && seen.Count < Slots; rows++)
            {
                foreach (var hit in vault.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray())
                {
                    if (!seen.Add(hit.Index)) continue;
                    var icons = vault.Elements.OfType<EnbOwnIcon>().Where(i => hit.Bounds.Contains(i.Bounds.Center)).ToArray();
                    if (hit.Index % 2 > from)
                    {
                        Assert.Empty(icons); // nobody has told of it
                        continue;
                    }

                    // The ring of its kind, and its own picture over it.
                    var texture = world.FindItem((uint)(First + hit.Index))!.GetIconTexture()!;
                    texture.ReleaseRef();
                    Assert.True(icons.Length == 2 && ReferenceEquals(icons[1].Texture, texture) && icons[1] is { Opacity: 1, Brightness: 1 }, $"slot {hit.Index}: {string.Join(" ", icons.Select(static i => i.Texture?.Name.ToString()))}, wanted {texture.Name}");
                    Assert.NotEqual("BLANK.TGA", texture.Name.ToString(), StringComparer.OrdinalIgnoreCase);
                    different.Add(texture);
                }

                both.Pair.PointAt(vault, EnbOwnVault.SortButton, 0);
                Assert.True(both.Pair.Put(0x102));
                both.Frames(2);
            }

            for (int rows = 0; rows < 60; rows++) both.Pair.Put(0x101);
            both.Frames(2);
            return seen.Count;
        }

        Assert.Equal(Slots, Look(0));
        Tell(1);
        both.Frames(2);
        Assert.Equal(Slots, Look(1));
        Assert.Equal(Slots, different.Count);
        both.Pair.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWheelAndTheBarShowTheOtherRows() => With(both =>
    {
        Fill(both, 7, 96);
        both.Open();
        int FirstSlot() => both.Vault.Hits.First(h => h.Part == EnbOwnItemWindow.ItemSlot).Index;
        foreach (int part in new[] { EnbOwnItemWindow.ItemSlot, EnbOwnWindow.Body, EnbOwnVault.SortButton, EnbOwnVault.KindButton })
            foreach (int by in new[] { -1, -1, 1, -1 })
            {
                both.Point(part, part == EnbOwnItemWindow.ItemSlot ? FirstSlot() : 0);
                both.Pair.Wheel(by, both.IdOf(both.Vault, part, part == EnbOwnItemWindow.ItemSlot ? FirstSlot() : 0)!);
                both.Compare($"the wheel {by} on {part}");
            }
        Assert.True(FirstSlot() > 0);
        both.Click(EnbOwnWindow.ScrollTrack);
        both.Compare("the track");
        // Either button turns the page, up again.
        for (int i = 0; i < 40; i++) both.Pair.Wheel(1, "mvault/frame");
        both.Compare("the first rows");
        int top = FirstSlot();
        both.Click(EnbOwnWindow.ScrollTrack, button: 2);
        Assert.True(FirstSlot() > top);
        both.Compare("the track with the right button");
        for (int i = 0; i < 40; i++) both.Pair.Wheel(-1, "mvault/frame");
        both.Compare("the last rows");
        Assert.Contains(both.Vault.Hits, h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, 95));
        // With fewer slots it goes back; opened again it begins at the top.
        for (int i = 50; i < 96; i++) both.Set(i, -2, 0);
        both.Frames();
        both.Compare("fewer slots");
        both.Toggle();
        both.Toggle();
        Assert.Equal(0, FirstSlot());
        both.Compare("opened again");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksAndDragsDoTheSame() => With(both =>
    {
        Fill(both, 8, 60);
        both.Open();
        var pair = both.Pair;
        var random = new Random(298);
        int moved = 0, sent = 0, asked = 0;
        for (int step = 0; step < 250; step++)
        {
            string what = "step " + step;
            // The server, now and then.
            if (random.Next(6) == 0) both.Set(random.Next(60), random.Next(4) == 0 ? -1 : s_things[random.Next(s_things.Length)].Id, 1 + random.Next(50));
            both.Frames(1);
            bool vault = random.Next(4) != 0;
            EnbOwnWindow from = vault ? both.Vault : pair.Here;
            var hits = from.Hits.Where(h => h.Part is EnbOwnItemWindow.ItemSlot || vault && random.Next(4) == 0 && h.Part is EnbOwnVault.SortButton or EnbOwnVault.KindButton or EnbOwnVault.Kind or EnbOwnVault.KindList or EnbOwnVault.Ground or EnbOwnWindow.Body).ToArray();
            if (!vault) hits = [.. hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot)];
            // What lies under the list of the kinds is not reached.
            var hit = hits[random.Next(hits.Length)];
            pair.Point(hit.Bounds.Center);
            var reached = pair.Desk.Hovered is { } over ? (over, over.Hover.Part, over.Hover.Index) : default;
            both.Compare(what + " there");
            byte button = (byte)(random.Next(4) == 0 ? 2 : 1);
            ushort flags = (ushort)(random.Next(4) switch { 0 => 0x100, 1 => 0x200, _ => 0 });
            pair.Press(button, flags);
            pair.Frame();
            both.Compare(what + " pressed");
            if (reached.Part == EnbOwnItemWindow.ItemSlot && random.Next(3) != 0)
            {
                EnbOwnWindow to = random.Next(2) == 0 ? both.Vault : pair.Here;
                var slots = to.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray();
                pair.Point(random.Next(6) == 0 ? new EnbUiPoint(3, 3) : slots[random.Next(slots.Length)].Bounds.Center);
                both.Compare(what + " dragged");
                moved++;
            }
            pair.Release();
            both.Frames(1);
            if (both.Theirs.TransactionC4!.State00 != 0 || pair.Windows.Cargo9C!.TransactionC4!.State00 != 0) asked++;
            sent += pair.World.SentMoves.Count;
            both.SameDeeds($"{what} on {(reached.over is null ? "nothing" : both.IdOf(reached.over, reached.Part, reached.Index))}, {button} {flags:X}");
            both.Frames(1);
            both.Compare(what + " let go");
        }
        Assert.True(moved > 60 && asked > 10 && sent > 10, $"{moved} {asked} {sent}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRightButtonTurnsTheSortRoundAndDoesNothingElse() => With(both =>
    {
        Fill(both, 3, 36);
        both.Open();
        foreach (byte button in new byte[] { 1, 2, 2, 1 })
        {
            both.Click(EnbOwnVault.SortButton, 0, button);
            Assert.Single(both.Pair.World.Sorts);
            both.SameDeeds("the sort, button " + button);
            both.Compare("the sort, button " + button);
        }

        both.Click(EnbOwnVault.KindButton, 0, 2);
        Assert.False(both.Vault.KindsOpen);
        both.SameDeeds("the kinds, right");
        both.Compare("the kinds, right");
        // The frame of the list is no choice.
        both.Click(EnbOwnVault.KindButton);
        var frame = both.Vault.Hits.Last(h => h.Part == EnbOwnVault.KindList).Bounds;
        both.Pair.Point(new(frame.Center.X, frame.Y + 2));
        both.Pair.Press(1);
        both.Pair.Release();
        both.Frames();
        Assert.True(both.Vault.KindsOpen);
        both.SameDeeds("the frame of the list");
        both.Compare("the frame of the list");
        // Anywhere else in the window closes it.
        both.Pair.Point(new(both.Vault.Bounds.Center.X, both.Vault.Bounds.Y + 12));
        both.Pair.Press(1);
        both.Pair.Release();
        both.Frames();
        Assert.False(both.Vault.KindsOpen);
        both.Compare("beside the list");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensItWithTheHoldBesideIt() => With(both =>
    {
        var pair = both.Pair;
        Fill(both, 9, 36);
        both.Open(true);
        Assert.Equal((IEnumerable<string>)["TextClick03.wav"], pair.Sounds.Concat(s_sounds));
        Assert.True(EnbOwnInterface.Replaces(both.Theirs.Key));
        Assert.True(both.Vault.Bounds.Right < pair.Here.Bounds.X);
        // Closed by its key: the hold closes with it.
        both.Toggle();
        Assert.False(both.Vault.IsOpen || both.Theirs.Open7C || pair.Here.IsOpen || pair.Windows.Cargo9C!.Open7C || EnbOwnInterface.Replaces(both.Theirs.Key));
        // The hold was open before: it stays, by the cross too, which the right button does not press.
        Assert.True(pair.Windows.OnAction(8));
        both.Frames();
        Assert.True(pair.Windows.OnAction(9));
        both.Frames();
        both.Click(EnbOwnWindow.CloseButton, 0, 2);
        Assert.True(both.Vault.IsOpen);
        pair.Sounds.Clear();
        s_sounds.Clear();
        both.Click(EnbOwnWindow.CloseButton);
        Assert.Equal((IEnumerable<string>)["TextClick01.wav"], pair.Sounds.Concat(s_sounds));
        Assert.True(!both.Vault.IsOpen && !both.Theirs.Open7C && pair.Here.IsOpen);
        // Escape: the line, the kinds, the vault.
        Assert.True(pair.Windows.OnAction(9));
        both.Frames();
        both.Click(EnbOwnWindow.Line);
        pair.Put('X');
        Assert.Equal("x", both.Vault.SearchText);
        Assert.True(pair.Put(0x1B));
        Assert.Equal((true, ""), (pair.Desk.Typing is null, both.Vault.SearchText));
        both.Click(EnbOwnVault.KindButton);
        Assert.True(pair.Put(0x1B));
        Assert.True(!both.Vault.KindsOpen && both.Vault.IsOpen);
        Assert.True(pair.Put(0x1B));
        both.Frames();
        Assert.True(!both.Vault.IsOpen && pair.Here.IsOpen);
        // The hold closes: it stays where it is.
        Assert.True(pair.Windows.OnAction(9));
        both.Frames();
        var beside = both.Vault.Bounds;
        Assert.True(pair.Windows.OnAction(8));
        both.Frames();
        Assert.True(both.Vault.IsOpen && !pair.Here.IsOpen);
        Assert.Equal(beside, both.Vault.Bounds);
        // The list of the kinds is not open any more the next time.
        both.Click(EnbOwnVault.KindButton);
        Assert.True(both.Vault.KindsOpen);
        for (int i = 0; i < 2; i++)
        {
            Assert.True(pair.Windows.OnAction(9));
            both.Frames();
        }
        Assert.True(both.Vault.IsOpen && !both.Vault.KindsOpen);
        Assert.True(pair.Windows.OnAction(8));
        both.Frames();
        // Out of the station it is closed.
        both.Station(false);
        pair.Windows.CloseAll();
        both.Frames();
        Assert.False(both.Vault.IsOpen);
        // In space it is opened to be looked at, without the hold, and the server hears nothing of it.
        pair.World.Triggers.Clear();
        both.Toggle();
        Assert.True(both.Vault.IsOpen && !pair.Here.IsOpen);
        Assert.DoesNotContain(both.Vault.Hits, static h => h.Part == EnbOwnVault.SortButton);
        both.Toggle();
        Assert.False(both.Vault.IsOpen);
        Assert.Empty(pair.World.Triggers);
        // One that was opened in the station ends for the server too when the station is left first.
        both.Station(true);
        both.Toggle();
        both.Station(false);
        both.Frames();
        pair.Windows.Close(EnbPlayerWindows.Vault, true);
        Assert.Equal(1, pair.World.Triggers.Count(static t => t == 0x12));
        // What was looked at in space is the client's own vault as ever afterwards.
        both.Toggle();
        Assert.False(both.Theirs.IsDragged);
        both.Toggle();
        both.Station(true);
        Assert.True(both.Theirs.IsDragged);
        for (int i = 0; i < 12; i++) Assert.True(both.Theirs.GetGadget(i)!.Tells68);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        Fill(both, 6, 60);
        both.Open();
        var pair = both.Pair;
        both.Point(EnbOwnItemWindow.ItemSlot, Enumerable.Range(0, 20).First(i => ((EnbInventoryData)both.Theirs.Data98!).Items54.GetItemId(both.Theirs.Data98!.GetKey(i)) > 0));
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Vault.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Vault.Layouts);
        NextModernChatTests.NoFault();
        uint heap = 0;
        var icon = pair.World.FindItem(270)!.GetIconTexture()!;
        int references = 0;
        for (int i = 0; i < 100; i++)
        {
            Assert.True(pair.Windows.OnAction(9));
            for (int n = 0; n < 5; n++) pair.Frame();
            Assert.False(both.Vault.IsOpen || pair.Here.IsOpen);
            Assert.True(pair.Windows.OnAction(9));
            for (int n = 0; n < 5; n++) pair.Frame();
            Assert.True(both.Vault.IsOpen && both.Vault.Elements.OfType<EnbOwnIcon>().Any());
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal((heap, references), (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount));
        icon.ReleaseRef();
    });
}
