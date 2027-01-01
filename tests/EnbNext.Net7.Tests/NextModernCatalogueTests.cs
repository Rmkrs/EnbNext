using System.Reflection;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernInventoryTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>The catalogue of all items in the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernItems), both over the installed file of the items. That both know the same items is NextCatalogueTests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernCatalogueTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private readonly NextModernInventoryTests _globals = new();

    public void Dispose()
    {
        _globals.Dispose();
    }

    /// <summary>Both windows over the ship of the other tests.</summary>
    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly EnbNextCatalogue All;
        public readonly EnbOwnCatalogueWindow Here;
        public readonly List<string> Wiki = [], Database = [];

        public Both(Pair pair)
        {
            Pair = pair;
            All = new(pair.World);
            Here = new(pair.Desk, pair.World, () => All) { OpenWiki = Wiki.Add, OpenDatabase = Database.Add };
        }

        public void Dispose()
        {
            Here.Leave();
            All.Dispose();
        }

        public void Frame()
        {
            Here.Follow();
            Pair.Frame();
        }

        /// <summary>Both are opened; the earlier client's reads its items beside the game.</summary>
        public void Open(bool reads = true)
        {
            Assert.True(Here.Toggle());
            while (reads && !All.IsReady) All.Step(1000);
            Frame();
            Frame();
        }

        public void Same(string what)
        {
            // Which items there are is the business of the server.
            if (!All.IsReady) NextFixed.Window(what, Here);
            else Assert.True(Here.Elements.Any(), what);
        }

        public bool Has(int part, int index) => Here.Hits.Any(h => (h.Part, h.Index) == (part, index));

        public void Over(int part, int index = 0)
        {
            var bounds = Here.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
            var at = part == EnbOwnWindow.ScrollTrack ? new(bounds.Center.X, bounds.Bottom - 2) : bounds.Center;
            // After a press the light comes back when the mouse moves.
            if (Math.Abs(Pair.Pointer.X - at.X) < .5 && Math.Abs(Pair.Pointer.Y - at.Y) < .5) at = new(at.X - 1, at.Y);
            Pair.Point(at);
            Frame();
            Assert.Equal((part, index), Here.Hover);
        }

        public void Click(int part, int index = 0, byte button = 1)
        {
            Over(part, index);
            Pair.Press(button);
            Frame();
            Pair.Release();
            Frame();
        }

        public void Turn(int by)
        {
            Pair.Wheel(by, "");
            Frame();
        }

        public void SameSounds(string what)
        {
            NextFixed.Is((what, Pair.Sounds.ToArray()));
            Pair.Sounds.Clear();
        }

        /// <summary>Types into the line of both.</summary>
        public void Type(string words)
        {
            foreach (char letter in words)
            {
                Assert.True(Pair.Put(char.ToUpperInvariant(letter)));
                Frame();
            }
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, scale);
        using var both = new Both(pair);
        rig.Said.Clear();
        body(both);
        // Many items name more numbers than their text shows (0x10A), as in retail (NextCatalogueTests).
        Assert.DoesNotContain(rig.Said, s => s != "266");
    });

    /// <summary>Place for place: before it is read, all of it, the mouse on each place, the levels, the ways to sort, each kind, words to look for, and what is found by none.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void ItIsAsToday(double scale) => With(both =>
    {
        both.Open();
        both.SameSounds("opened");
        both.Same("opened");
        foreach (var (part, index) in both.Here.Hits.Select(h => (h.Part, h.Index)).Where(h => h.Part is not (EnbOwnWindow.Body or EnbOwnPage.ListPart)).ToArray())
        {
            both.Over(part, index);
            both.Same($"over {part}/{index}");
        }

        both.Click(EnbOwnCatalogueWindow.Row, 3);
        both.Same("a row chosen");
        both.Pair.Point(new(1, 1));
        both.Frame();
        both.Same("chosen, the mouse away");
        both.Over(EnbOwnCatalogueWindow.Row, 5);
        both.Same("one chosen, the mouse on another");
        both.Over(EnbOwnCatalogueWindow.Level, 2);
        both.Same("the chosen one again");
        both.SameSounds("chosen");
        foreach (int level in new[] { 9, 1, 9, 5 })
        {
            both.Click(EnbOwnCatalogueWindow.Level, level);
            both.Same("level " + level);
        }

        foreach (int part in new[] { EnbOwnCatalogueWindow.ByLevel, EnbOwnCatalogueWindow.ByLevel, EnbOwnCatalogueWindow.ByName, EnbOwnCatalogueWindow.ByName })
        {
            both.Click(part);
            both.Same("sorted by " + part);
        }

        both.SameSounds("levels and ways to sort");
        for (int kind = EnbItemInformation.Filters.Length - 1; kind >= 0; kind--)
        {
            both.Click(EnbOwnCatalogueWindow.KindButton);
            both.Same("the kinds");
            both.Over(EnbOwnCatalogueWindow.Kind, kind);
            both.Same("over a kind");
            both.Click(EnbOwnCatalogueWindow.Kind, kind);
            both.Same("kind " + kind);
        }

        both.SameSounds("kinds");
        both.Click(EnbOwnWindow.Line);
        both.Same("typing");
        both.Type("laser beam");
        Assert.InRange(both.Here.Found.Count, 2, both.All.Count / 2);
        both.Same("laser beam");
        both.Type("zzz");
        Assert.Empty(both.Here.Found);
        both.Same("nothing");
    }, scale);

    /// <summary>The wheel over the list and over the card, the thumbs; another card begins at its top, and another search at its first item.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheListAndTheCardScroll() => With(both =>
    {
        both.Open();
        both.Over(EnbOwnCatalogueWindow.Row, 1);
        int seen = both.Here.Hits.Count(h => h.Part == EnbOwnCatalogueWindow.Row);
        foreach (int by in new[] { -1, -1, -2, 1, 5 })
        {
            both.Turn(by);
            both.Same("the wheel " + by);
        }

        // Still long enough to stay where it was, and yet it begins at the first.
        both.Turn(-3);
        Assert.True(both.Here.First > 0);
        both.Click(EnbOwnWindow.Line);
        both.Type("e");
        Assert.True(both.Here.Found.Count > 1000);
        Assert.Equal(0, both.Here.First);
        both.Over(EnbOwnWindow.ScrollThumb, 0);
        var thumb = both.Pair.Desk.Pointer;
        both.Pair.Press(1);
        both.Pair.Point(new(thumb.X, both.Pair.Desk.Size.Height - 1));
        both.Frame();
        both.Pair.Release();
        both.Frame();
        both.Over(EnbOwnCatalogueWindow.Row, 1);
        for (int i = 0; i < 3; i++) both.Turn(-1); // no further than to the last
        Assert.Equal((both.Here.Found.Count, seen), (both.Here.First + seen, both.Here.Hits.Count(h => h.Part == EnbOwnCatalogueWindow.Row)));

        // The one whose card is the highest of those that have the longest names of things to say.
        var facts = new EnbOwnItemFacts();
        int tall = Enumerable.Range(0, both.All.Count).MaxBy(i => both.All.Read(both.All.Item(i)!, facts).Description.Length);
        both.Click(EnbOwnWindow.Line);
        both.Here.Search.Editor.Text = "";
        both.Type(both.All.Name(tall).ToLowerInvariant());
        Assert.InRange(both.Here.Found.Count, 1, 40);
        Assert.Equal(0, both.Here.First);
        int row = both.Here.Found.ToList().FindIndex(i => both.All.Name(i) == both.All.Name(tall));
        both.Click(EnbOwnCatalogueWindow.Row, row);
        both.Same("a long one");
        Assert.True(both.Has(EnbOwnWindow.ScrollThumb, 1));
        both.Over(EnbOwnCatalogueWindow.Card);
        foreach (int by in new[] { -1, -9, -90, 1 })
        {
            both.Turn(by);
            both.Same("the card " + by);
        }

        both.Over(EnbOwnWindow.ScrollThumb, 1);
        both.Same("on the thumb of the card");

        // In the smallest window less of it is seen: three lines with each turn.
        var corner = both.Here.Hits.Single(static h => h.Part == EnbOwnWindow.Grip).Bounds.Center;
        both.Pair.Point(corner);
        both.Frame();
        both.Pair.Press(1);
        both.Pair.Point(new(both.Here.Bounds.X + 5, both.Here.Bounds.Y + 5));
        both.Frame();
        both.Pair.Release();
        both.Pair.Point(new(1, 1));
        both.Frame();
        both.Pair.Point(both.Here.Hits.Single(static h => h.Part == EnbOwnCatalogueWindow.Card).Bounds.Center);
        both.Frame();
        both.Pair.Wheel(100, "mitems/card");
        both.Frame();
        EnbOwnWindow.Bar Bar() => both.Here.Bars.Single(static b => b.Id == 1);
        Assert.True(Bar() is { First: 0, Total: > 6 }, Bar().ToString());
        both.Pair.Wheel(-1, "mitems/card");
        both.Frame();
        Assert.Equal(3, Bar().First);
        // Another card that is as high begins at its top.
        both.Click(EnbOwnWindow.Line);
        both.Here.Search.Editor.Text = "";
        both.Type("e");
        int high = both.Here.Hits.Where(static h => h.Part == EnbOwnCatalogueWindow.Row).Select(static h => h.Index).ToArray().First(n =>
        {
            both.Over(EnbOwnCatalogueWindow.Row, n);
            return both.All.Name(both.Here.ShownIndex) != both.All.Name(tall) && both.Here.Bars.Any(static b => b is { Id: 1, Total: > 4 });
        });
        both.Pair.Point(both.Here.Hits.Single(static h => h.Part == EnbOwnCatalogueWindow.Card).Bounds.Center);
        both.Frame();
        both.Pair.Wheel(-1, "mitems/card");
        both.Frame();
        Assert.Equal(3, Bar().First);
        both.Over(EnbOwnCatalogueWindow.Row, high);
        Assert.Equal(0, Bar().First);
    });

    /// <summary>What is worn of its kind stands beside the window; what is put on or taken off changes the card.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItComparesWithWhatIsWorn() => With(both =>
    {
        both.Open();
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&both.Pair.World.Equipped(i)->Item.ItemTemplateID, -1);
        int beam = Enumerable.Range(0, both.All.Count).First(i => both.All.Type(i) == "Beam Weapon" && both.All.Level(i) == 3);
        both.Click(EnbOwnWindow.Line);
        both.Type(new string([.. both.All.Name(beam).ToLowerInvariant().Where(static c => c is >= 'a' and <= 'z' or ' ')]));
        both.Click(EnbOwnCatalogueWindow.Row, both.Here.Found.ToList().IndexOf(beam));
        Assert.Empty(both.Here.ShownCard!.Compare);
        var elements = both.Here.Elements.Count();
        // Another of the same kind, as the packet of the server brings it.
        both.Pair.World.AddItem(300, 0xE, both.Pair.World.Icon1, "Worn Beam", 2, 100, 0, 1, 100);
        EnbItemsTestWorld.Set(&both.Pair.World.Equipped(3)->Item.ItemTemplateID, 300);
        both.Frame();
        Assert.Contains("Worn Beam", Assert.Single(both.Here.ShownCard!.Compare).Title);
        Assert.True(both.Here.Elements.Count() > elements);
        EnbItemsTestWorld.Set(&both.Pair.World.Equipped(3)->Item.ItemTemplateID, -1);
        both.Frame();
        Assert.Empty(both.Here.ShownCard!.Compare);
    });

    /// <summary>Its keys: Escape clears the line and ends the typing, Enter keeps it; then Escape closes the window. The right button chooses nothing. The page of the wiki is that of the one that was clicked.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsKeysAndItsButtons() => With(both =>
    {
        both.Open();
        Assert.False(both.Has(EnbOwnCatalogueWindow.Wiki, 0));
        both.Click(EnbOwnCatalogueWindow.Row, 2, 2);
        Assert.False(both.Has(EnbOwnCatalogueWindow.Wiki, 0));
        both.Click(EnbOwnCatalogueWindow.Row, 2);
        both.Over(EnbOwnCatalogueWindow.Row, 4);
        // The earlier client's would ask the site for it; only this one is pressed.
        both.Over(EnbOwnCatalogueWindow.Wiki);
        both.Pair.Put(1);
        both.Pair.Put(1, 0x1000);
        Assert.Equal([both.All.Name(both.Here.Found[2]).Trim()], both.Wiki);
        both.Over(EnbOwnCatalogueWindow.Database);
        both.Pair.Put(1);
        both.Pair.Put(1, 0x1000);
        Assert.Equal([both.All.Name(both.Here.Found[2])], both.Database);
        both.Click(EnbOwnWindow.Line);
        both.Type("ore");
        int found = both.Here.Found.Count;
        Assert.True(both.Pair.Put(0xD));
        both.Frame();
        Assert.Equal(("ore", found, true), (both.Here.Search.Text, both.Here.Found.Count, both.Pair.Desk.Typing is null));
        both.Click(EnbOwnWindow.Line);
        Assert.True(both.Pair.Put(0x1B));
        both.Frame();
        Assert.Equal(("", both.All.Count, true, true), (both.Here.Search.Text, both.Here.Found.Count, both.Pair.Desk.Typing is null, both.Here.IsOpen));
        Assert.True(both.Pair.Put(0x1B));
        both.Frame();
        Assert.False(both.Here.IsOpen);
        for (int i = 0; i < 3; i++) both.Frame();
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>A press beside the line ends the typing, one beside the kinds closes them; another kind begins at its first item; the thumb takes the list along; and a row that has another item when the button goes up is not chosen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatAPressBesideDoes() => With(both =>
    {
        both.Open();
        both.Click(EnbOwnWindow.Line);
        both.Type("e");
        Assert.Same(both.Here.Search, both.Pair.Desk.Typing);
        both.Click(EnbOwnCatalogueWindow.Level, 9);
        Assert.Null(both.Pair.Desk.Typing);
        Assert.Equal("e", both.Here.Search.Text);
        both.Click(EnbOwnCatalogueWindow.KindButton);
        Assert.True(both.Has(EnbOwnCatalogueWindow.Kind, 1));
        both.Click(EnbOwnCatalogueWindow.Level, 9);
        Assert.False(both.Has(EnbOwnCatalogueWindow.Kind, 1));

        both.Over(EnbOwnCatalogueWindow.Row, 1);
        both.Turn(-3);
        Assert.True(both.Here.First > 0);
        both.Click(EnbOwnCatalogueWindow.KindButton);
        both.Click(EnbOwnCatalogueWindow.Kind, 1);
        Assert.True(both.Here.Found.Count > 100);
        Assert.Equal(0, both.Here.First);

        both.Over(EnbOwnWindow.ScrollThumb, 0);
        var at = both.Pair.Desk.Pointer;
        both.Pair.Press(1);
        both.Pair.Point(new(at.X, at.Y + 60));
        both.Frame();
        both.Pair.Release();
        both.Frame();
        Assert.True(both.Here.First > 0);

        both.Over(EnbOwnCatalogueWindow.Row, 2);
        at = both.Pair.Desk.Pointer;
        int pressed = both.Here.Found[both.Here.First + 2];
        both.Pair.Press(1);
        both.Pair.Wheel(-1, "mitems/list");
        both.Frame();
        both.Pair.Point(new(at.X + 1, at.Y));
        both.Frame();
        Assert.NotEqual(pressed, both.Here.Found[both.Here.First + 2]);
        both.Pair.Release();
        both.Frame();
        Assert.False(both.Has(EnbOwnCatalogueWindow.Wiki, 0)); // the button of the one that is chosen

        // Large letters find the same.
        both.Here.Search.Editor.Text = "";
        both.Click(EnbOwnWindow.Line);
        both.Type("laser");
        int found = both.Here.Found.Count;
        Assert.True(found > 0);
        both.Here.Search.Editor.Text = "LASER";
        for (int i = 0; i < 2; i++) both.Click(EnbOwnCatalogueWindow.Level, 9); // both are laid out again
        Assert.Equal(("LASER", found), (both.Here.Search.Text, both.Here.Found.Count));
    });

    /// <summary>It waits for its items, says so when there are none, and is not laid out again while it shows the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItWaitsAndRests() => With(both =>
    {
        both.Open(reads: false);
        Assert.False(both.All.IsReady);
        both.Same("being read");
        while (!both.All.IsReady) both.All.Step(1000);
        both.Frame();
        both.Frame();
        both.Same("read");
        both.Click(EnbOwnCatalogueWindow.Row, 3);
        for (int i = 0; i < 60; i++) Quiet();
        EnbAllocations.None(300, Quiet);

        void Quiet()
        {
            both.Here.Follow();
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItOpensClean() => With(both =>
    {
        both.Open();
        both.Click(EnbOwnWindow.Line);
        both.Type("ore");
        both.Click(EnbOwnCatalogueWindow.Row, 1);
        Assert.True(both.Has(EnbOwnCatalogueWindow.Wiki, 0));
        Assert.False(both.Here.Toggle());
        both.Frame();
        both.Pair.Point(new(1, 1));
        both.Open();
        Assert.Equal(("", both.All.Count, false), (both.Here.Search.Text, both.Here.Found.Count, both.Has(EnbOwnCatalogueWindow.Wiki, 0)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeftOfIt() => With(both =>
    {
        (uint, int, int) before = default;
        both.Open();
        var icon = both.All.Item(both.Here.Found[0])!.GetIconTexture()!;
        both.Here.Toggle();
        for (int round = 0; round < 14; round++)
        {
            Assert.True(both.Here.Toggle());
            both.Frame();
            both.Frame();
            both.Click(EnbOwnCatalogueWindow.Row, round % 3);
            Assert.NotNull(both.Here.ShownCard);
            Assert.False(both.Here.Toggle());
            both.Frame();
            both.Pair.Point(new(1, 1));
            both.Frame();
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, icon.RefCount);
            if (round == 3) before = now;
            else if (round > 3) Assert.Equal(before, now);
        }

        // The picture of the card goes with the window.
        int free = icon.RefCount;
        Assert.True(both.Here.Toggle());
        both.Frame();
        both.Frame();
        both.Click(EnbOwnCatalogueWindow.Row, 0);
        both.Frame();
        Assert.True(icon.RefCount > free);
        Assert.False(both.Here.Toggle());
        Assert.Equal(free, icon.RefCount);
        icon.ReleaseRef();
    });
}
