using System.Globalization;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernInventoryTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>What an item, a skill and an ability is, in the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernDetails, .ModernCards): the same item gives the same card and the same window, the same clicks the same requests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernDetailsTests : IDisposable
{
    private readonly NextModernInventoryTests _globals = new();
    public void Dispose() => _globals.Dispose();

    /// <summary>A kind of item with fields and effects, for both clients.</summary>
    private sealed class Rich(int id, string name, int type, int subcategory, int level)
    {
        private readonly EnbPacketTestFrame _fields = new();
        private readonly List<(string Text, string Tooltip)> _effects = [];
        private byte _count;
        public string Description = "", Maker = "";
        public int Flags;

        public Rich Number(int field, int value)
        {
            _fields.Int(field).Int(value);
            return Say(field, value.ToString(CultureInfo.InvariantCulture));
        }

        public Rich Real(int field, float value)
        {
            _fields.Int(field).Float(value);
            return Say(field, value.ToString(CultureInfo.InvariantCulture));
        }

        public Rich Text(int field, string value)
        {
            _fields.Int(field).Shared(value);
            return Say(field, value);
        }

        private Rich Say(int field, string value)
        {
            _count++;
            return this;
        }

        public Rich Does(string text, string tooltip)
        {
            _effects.Add((text, tooltip));
            return this;
        }

        public Rich In(Pair pair)
        {
            var effects = new EnbPacketTestFrame().Net(_effects.Count);
            foreach (var (text, tooltip) in _effects) effects.Append(new EnbPacketTestFrame().Shared("n").Shared(text).Shared(tooltip).Net(0).NetFloat().Net(0).NetFloat().Int(0, 0));
            if (_effects.Count != 0) effects.Net(0).NetFloat(0f).Net(0, 0);
            effects.Net(0); // none of what it does on the ship
            EnbItemPropertyBuilderTests.Insert(pair.World, new EnbPacketTestFrame().Net(id).Int(1, subcategory, type).Byte(_count).Append(_fields).Append(effects).NetShort(0, (short)pair.World.Icon1, (short)level).Net(5, 100, 0).Int(Flags).Shared(name).Shared(Description).Shared(Maker)
                .Make<EnbItemBasePacket>(0x25));
            return this;
        }

        public int Id => id;
    }

    private static readonly string s_long = string.Join(' ', Enumerable.Repeat("A long tale of who made it and why, and of all who had it before.", 12));

    private static Rich[] Kinds(Pair pair) =>
    [
        new Rich(200, "Laser of Dawn", 14, 100, 5) { Description = "It burns.", Flags = 1 | 4 }.Number(5, 120).Real(9, 14.5f).Number(0x13, 2500).Real(0x15, 6.3f).Does("Enhance Beam (Equip)", "+30.5 Beam Damage when equipped.").In(pair),
        new Rich(201, "Laser of Dusk", 14, 100, 4) { Description = s_long, Maker = "Infiniti Corp" }.Number(2, 1).Number(5, 100).Real(9, 12).Number(0x13, 2000).Does("Enhance Beam (Equip)", "+19.5 Beam Damage when equipped.").Does("Haste", "+3 Speed.").In(pair),
        new Rich(202, "Nothing much", 13, 201, 1).In(pair),
        new Rich(203, "Shield with a name that is much too long for the place it has in any window of the game", 2, 122, 9) { Maker = "Someone" }.Number(4, 50).Number(0x18, 900).Real(0x1A, 7.5f).In(pair),
        new Rich(204, "Old laser", 14, 100, 1) { Description = "Rust.\n\n" + s_long }.Text(1, "Coils").Number(5, 100).Number(0x16, 3).In(pair),
        new Rich(205, "Override", 18, 141, 2).Number(0x23, 5).Real(0x24, 1.5f).Real(0x25, .12f).Does("Shines", "").In(pair),
    ];

    private static void With(Action<Pair, Rich[]> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, scale);
        var kinds = Kinds(pair);
        _ = EnbSkillAbilities.Count; // read now: the installed file has abilities of no skill, which is reported as in retail
        rig.Said.Clear();
        body(pair, kinds);
        Assert.Empty(rig.Said);
    });

    private static void SameCard(string what, EnbTooltipCard? here) => NextFixed.Shown(what, here is null ? [] : NextFixed.Card(here));

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void AnItemIsWhatItIsToday(double scale) => With((pair, kinds) =>
    {
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&pair.World.Equipped(i)->Item.ItemTemplateID, -1);
        foreach (var (slot, kind) in new[] { (3, 1), (5, 4), (9, 3) })
        {
            EnbItemsTestWorld.Set(&pair.World.Equipped(slot)->Item.ItemTemplateID, kinds[kind].Id);
            EnbItemsTestWorld.Set(&pair.World.Equipped(slot)->Item.Quality, -1f);
            EnbItemsTestWorld.Set(&pair.World.Equipped(slot)->Item.Structure, -1f);
        }
        for (int i = 0; i < kinds.Length; i++) pair.PutScene(i, kinds[i].Id, i % 2 == 0 ? .8f : -1, i % 2 == 0 ? 1.2f : -1, 1234, 7.3f);
        pair.PutScene(7);
        pair.Equip();
        pair.Open();
        int compared = 0;
        for (int i = 0; i < kinds.Length; i++)
        {
            string what = "item " + i;
            pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, i));
            pair.Compare(what);
            var here = pair.Here.CardNow;
            SameCard(what, here);
            Assert.Same(here, pair.Here.CardNow);
            // Both compare with the same code, so its numbers stand here: 30.5 against 19.5, and what only the other one does.
            if (i == 0) Assert.Equal(["Enhance Beam (Equip)  +11", "Haste  -3"], here!.Sections.First(s => s.Heading == "Instead of Laser of Dusk").Lines.Select(l => l.Text).Where(l => l.StartsWith("Enhance") || l.StartsWith("Haste")));
            compared += here!.Compare.Length;
            // Its icon and its ring are textures of the client's.
            foreach (var picture in new[] { here.Icon, here.IconFrame }) if (picture is not null) Assert.NotNull(pair.Desk.Cards.Pictures.Of(new EnbNext.Rendering.EnbInterfaceTextElement(picture, new(0, 0, 1, 1))));

            // The right click: the window, and each place of it under the mouse.
            pair.Press(2);
            pair.Release();
            pair.Compare(what + " examined");
            foreach (var (part, index) in pair.Desk.Details.Hits.Select(h => (h.Part, h.Index)).ToArray())
            {
                pair.PointAt(pair.Desk.Details, part, index);
                pair.Compare($"{what} on {part}/{index}");
            }
            // The same item once more closes it.
            pair.Point(new(1, 1));
            pair.CloseDetails();
        }
        Assert.Equal(7, compared); // each laser beside the two on the ship, the shield beside the one

        // One is taken off the ship while the mouse rests: the card is another one.
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        Assert.Equal(2, pair.Here.CardNow!.Compare.Length);
        var off = &pair.World.Equipped(5)->Item;
        EnbItemsTestWorld.Set(&off->ItemTemplateID, -1);
        off->Price.Property.Vt->FinalizeIncomingUpdate(&off->Price.Property, &off->Price.Property);
        pair.Equip();
        pair.Frame();
        Assert.Single(pair.Here.CardNow!.Compare);
        SameCard("one off the ship", pair.Here.CardNow);
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void AnEmptySlotHasNoCard() => With((pair, kinds) =>
    {
        pair.PutScene(0, kinds[0].Id);
        pair.PutScene(1);
        pair.Open();
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, 1));
        Assert.Null(pair.Here.CardNow);
        Assert.StartsWith("Empty Slot", pair.Here.Tip);
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        Assert.Equal("Laser of Dawn", pair.Here.CardNow!.Title);
        // A line under all of it, for the windows that say what a click does.
        var hold = pair.Windows.Cargo9C!.Items;
        Assert.Equal("Click to fire.", pair.Desk.Cards.Item(hold.Items54.FindItem(0, false)!, hold, 0, null, "Click to fire.").Footer);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowIsMovedScrolledAndClosed() => With((pair, kinds) =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki")); // the pages of the browser have a folder there
        pair.PutScene(0, kinds[1].Id);
        pair.PutScene(1, kinds[4].Id);
        pair.PutScene(2);
        pair.Open();
        var details = pair.Desk.Details;
        void Examine(int index)
        {
            pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot, index));
            pair.Press(2);
            pair.Release();
        }

        Examine(0);
        pair.Compare("examined");
        // By its head, also beyond the edge and back.
        pair.PointAt(details, EnbOwnDetails.Head_, 0);
        pair.Press(1);
        foreach (var way in new[] { (-60, -90), (-2000, -2000), (-690, -490) })
        {
            pair.Point(new(700 + way.Item1, 500 + way.Item2));
            pair.Compare("moved " + way);
        }
        pair.Release();
        pair.Compare("let go");
        // Not by the rest of it.
        pair.PointAt(details, EnbOwnDetails.Description, 0);
        pair.Press(1);
        pair.Point(new(pair.Pointer.X + 20, pair.Pointer.Y + 5));
        pair.Compare("held by its description");
        pair.Release();
        // The long tale, by the wheel.
        pair.PointAt(details, EnbOwnDetails.Description, 0);
        foreach (int by in new[] { -1, -1, -1, 1, -1 })
        {
            pair.Wheel(by, "mdetail/description");
            pair.Compare("wheel " + by);
        }
        for (int i = 0; i < 40; i++) pair.Wheel(-1, "mdetail/description");
        pair.Compare("the end of it");
        // The same once more closes it, and opens it where it was left; another item: from its beginning; each at the mouse.
        Examine(0);
        Assert.False(details.IsOpen);
        pair.Compare("closed");
        Examine(0);
        pair.Compare("the same again");
        pair.PointAt(details, EnbOwnDetails.Head_, 0);
        pair.Press(1);
        pair.Point(new(10, 10));
        pair.Release();
        Examine(1);
        Assert.Equal(1, details.Shown.Slot);
        pair.Compare("another one");
        // An empty slot has nothing to show.
        details.Show(pair.Windows.Cargo9C!.Items, 2, new(5, 5));
        Assert.Equal(1, details.Shown.Slot);
        // The page of the item in the wiki.
        string? page = null;
        details.Wiki = name => page = name;
        pair.PointAt(details, EnbOwnDetails.WikiButton, 0);
        pair.Press(2);
        pair.Release();
        Assert.Null(page);
        pair.Press(1);
        pair.Release();
        Assert.NotNull(page);
        string? entry = null;
        details.Database = name => entry = name;
        pair.PointAt(details, EnbOwnDetails.DatabaseButton, 0);
        pair.Press(2);
        pair.Release();
        Assert.Null(entry);
        pair.Press(1);
        pair.Release();
        Assert.Equal(page, entry);
        // It stays when the hold closes, and goes when something else lies there.
        pair.Windows.OnAction(8);
        pair.Frame();
        Assert.True(details.IsOpen && !pair.Here.IsOpen);
        pair.PutScene(details.Shown.Slot, kinds[2].Id);
        pair.Frame();
        Assert.False(details.IsOpen);
        // Escape, and the cross.
        pair.Windows.OnAction(8);
        pair.Frame();
        Examine(1);
        Assert.True(details.IsOpen && pair.Put(0x1B));
        Assert.True(!details.IsOpen && pair.Here.IsOpen);
        Examine(1);
        pair.PointAt(details, EnbOwnWindow.CloseButton, 0);
        pair.Press(1);
        pair.Release();
        pair.Frame();
        Assert.False(details.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWeaponOnTheShipFiresByItself() => With((pair, kinds) =>
    {
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&pair.World.Equipped(i)->Item.ItemTemplateID, -1);
        EnbItemsTestWorld.Set(&pair.World.Equipped(3)->Item.ItemTemplateID, kinds[1].Id);
        pair.PutScene(0);
        pair.Open();
        var details = pair.Desk.Details;
        // The client's own window of the equipment examines it, and Next's shows it.
        var equipment = pair.Windows.Equipment98!;
        pair.Windows.Open(EnbPlayerWindows.Equipment);
        equipment.Info9C!.Show(pair.View, 3, true, false);
        Assert.True(equipment.Info9C.Open7C);
        pair.Frame();
        Assert.True(details.IsOpen && !equipment.Info9C.Open7C);
        Assert.Equal((equipment.Items, 3), details.Shown);
        EnbNext.Assets.EnbTextureImage Tick() => details.Elements.OfType<EnbNext.Rendering.EnbInterfaceTextElement>().Last(e => e.Texture.Width == e.Texture.Height && e.Texture.Width == 16 * Math.Max(.75, 768 / 1080.0)).Texture;
        var off = Tick();
        pair.World.SentStates.Clear();
        pair.PointAt(details, EnbOwnDetails.AutoFire, 0);
        off = Tick();
        pair.Press(1);
        pair.Release();
        Assert.Equal([((byte)2, (byte)3, 0x2000u, true)], pair.World.SentStates);
        pair.Point(new(pair.Pointer.X + 1, pair.Pointer.Y));
        Assert.NotSame(off, Tick()); // at once
        // The server agrees; then the next click takes it away.
        EnbItemsTestWorld.Set(&pair.World.Equipped(3)->ItemState, (EnbItemState)0x2000);
        pair.Frame();
        Assert.NotSame(off, Tick());
        pair.Press(1);
        pair.Release();
        Assert.Equal(((byte)2, (byte)3, 0x2000u, false), pair.World.SentStates[^1]);
        pair.Point(new(pair.Pointer.X - 1, pair.Pointer.Y));
        Assert.Same(off, Tick());
        // It stops by itself: so does the tick.
        EnbItemsTestWorld.Set(&pair.World.Equipped(3)->ItemState, default);
        pair.Frame();
        EnbItemsTestWorld.Set(&pair.World.Equipped(3)->ItemState, (EnbItemState)0x2000);
        pair.Frame();
        Assert.NotSame(off, Tick());
        // Something else lies there: the window is gone.
        EnbItemsTestWorld.Set(&pair.World.Equipped(3)->Item.ItemTemplateID, -1);
        pair.Frame();
        Assert.False(details.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillAndAnAbilityAreWhatTheyAreToday() => With((pair, kinds) =>
    {
        uint kind = EnbSkillNames.KindOf(0, 0);
        for (int number = 0; number < EnbSkillNames.Count; number++)
        {
            SameCard("skill " + number, pair.Desk.Cards.Skill(number, 0, kind, false, "Click for details."));
            SameCard("skill " + number + " at 2", pair.Desk.Cards.Skill(number, 2, kind, false));
            SameCard("skill " + number + " of another", pair.Desk.Cards.Skill(number, 2, kind, true));
        }

        for (int skill = 0; skill < EnbSkillNames.Count; skill++)
            foreach (var ability in EnbSkillAbilities.OfSkill(skill).Abilities) SameCard("ability " + ability.Id10, pair.Desk.Cards.Ability(ability.Id10, 0, kind, false));
        Assert.True(EnbSkillNames.Count > 30 && EnbSkillAbilities.Count > 50);
        Assert.StartsWith("Level 2 of ", pair.Desk.Cards.Skill(0, 2, kind, false).Subtitle);
        Assert.StartsWith("You have already", pair.Desk.Cards.Skill(0, 2, kind, true).Sections[2].Text);
        Assert.Null(pair.Desk.Cards.Ability(-1, 0, kind, false));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With((pair, kinds) =>
    {
        pair.PutScene(0, kinds[1].Id);
        pair.Open();
        EnbClientStart.Options!.FindFloat("Interface_Tooltip_Delay"u8)->Value = 0;
        var icon = pair.World.FindItem((uint)kinds[1].Id)!.GetIconTexture()!;
        icon.ReleaseRef();
        int references = icon.RefCount;
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
            pair.Press(2);
            pair.Release();
            pair.Point(new(pair.Pointer.X, pair.Pointer.Y + 1));
            Assert.True(pair.Desk.Details.IsOpen);
            if (i == 0)
            {
                void Quiet()
                {
                    pair.Desk.Step();
                    EnbOwnInterface.Draw(pair.View);
                }
                for (int k = 0; k < 300; k++) Quiet();
                EnbAllocations.None(300, Quiet);
                NextModernChatTests.NoFault();
            }
            pair.CloseDetails();
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        // The tooltip is there with the client's own icon on it.
        pair.Point(pair.Middle(EnbOwnItemWindow.ItemSlot));
        pair.Frame();
        var card = pair.Here.CardNow!;
        Assert.Equal("Laser of Dusk", card.Title);
        Assert.Contains(pair.Desk.Tooltip.Shown!.Value.Lines, l => ReferenceEquals(l.Texture, card.Icon));
        Assert.Same(icon, pair.Desk.Cards.Pictures.Of(pair.Desk.Tooltip.Shown.Value.Lines.First(l => ReferenceEquals(l.Texture, card.Icon)))!.Texture);
        pair.Windows.OnAction(8);
        pair.Frame();
        Assert.Null(pair.Here.CardNow);
        Assert.Equal(references - 1, icon.RefCount); // the one of the slot, which was open then
    });
}
