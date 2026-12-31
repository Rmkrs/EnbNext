using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The window that examines an item (ui_slot_info.cpp, ui_item_examination*.cpp), with the installed frames, styles and items.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbItemExaminationTests
{
    private sealed class View : EnbClientView;

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbItemsTestWorld, View> body) => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        var view = new View { Client4C = world };
        view.InitializeClientViewRenderResources();
        rig.Said.Clear();
        try { body(rig, world, view); }
        finally { view.ReleaseClientViewRenderResources(); }
        Assert.Null(EnbSlotInfoWindow.Active);
    });

    private static string TextOf(EnbDynamicElement element) => element switch
    {
        EnbDynamicText text => Encoding.Latin1.GetString(text.Text4C!.Text.Text),
        EnbDynamicLine line => string.Concat(Enumerable.Range(0, line.Count).Select(i => line.Elements[i] is { } part ? TextOf(part) + "|" : "")),
        EnbDynamicToggle toggle => "<" + toggle.State58 + ">",
        _ => "?",
    };

    private static string[] Lines(EnbDynamicLine lines) => [.. Enumerable.Range(0, lines.Count).Select(i => TextOf(lines.Elements[i]!))];

    private static void Weapon(EnbItemsTestWorld world, int slot, uint id = 70, string name = "Beam Mk 3")
    {
        var item = world.AddItem(id, 0xE, world.Icon1, name, 3, 1, 1, 100, 100);
        fixed (byte* p = "It burns.\0"u8) item.Text24.Assign(p);
        EnbItemInfo.ApplyDelta(item.Info5C, "5:120^6:3^2:1^3:1^4:9^9:12.5^19:3500"u8);
        EnbItemsTestWorld.Set(&world.Equipped(slot)->Item.ItemTemplateID, (int)id);
        EnbItemsTestWorld.Set(&world.Equipped(slot)->Item.Quality, 1.2f);
        EnbItemsTestWorld.Set(&world.Equipped(slot)->Item.Structure, 1f);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AWeaponIsExamined() => With((rig, world, view) =>
    {
        Weapon(world, 3);
        Weapon(world, 4, 71, "Other");
        EnbItemsTestWorld.Set(&world.Equipped(5)->Item.ItemTemplateID, -1);
        EnbItemsTestWorld.Set(&world.Equipped(3)->ItemState, (EnbItemState)0x2000);
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        data.Step();
        var window = new EnbItemExaminationWindow(world, data);
        Assert.Equal((data, false, false, 2), (window.DataB0, window.ClosesA8, window.ClosesA9, data.RefCount));
        Assert.Equal(-1, window.BackGadget!.Sort0C);
        Assert.Empty(rig.Said);

        Assert.True(window.Show(view, 3, true, true));
        Assert.Equal((true, 3), (window.Open7C, window.SlotAC));
        Assert.Same(window, EnbSlotInfoWindow.Active);
        Assert.Equal("Beam Mk 3", TextOf(window.TitleC4.Name68!));
        Assert.Equal(["Level 3 ", "Energy ", "Beam Weapon"], Lines(window.TitleC4.Line6C));
        Assert.Equal("It burns.", window.DescriptionD8.Text68);
        Assert.Equal(["Quality|120% | ||", "Damage|120 |units||", "Structure|100% | ||", "Energy Use|12.5 |units||", "Range|3.5K |units||"], Lines(window.AttributesCC.Lines78));
        Assert.Equal(["Not Tradable|", "Warriors Restricted|", "Requires |Combat| level |9|"], Lines(window.SpecialsD0.Lines78));
        Assert.Equal(["<1>|Auto Fire|"], Lines(window.OptionsD4.Lines7C));
        Assert.Equal(1, window.OptionsD4.Count);
        var icon = world.FindItem(70)!.GetIconTexture()!;
        Assert.Same(icon, EnbRenderObjFunctions.GetTexture(window.TitleC4.Icon64!.RenderObject08, 0));
        icon.ReleaseRef();
        Assert.Empty(rig.Said);

        // Each line has its gadget: a tooltip, and no name of the gadget with it.
        var first = (EnbItemExaminationLine)window.AttributesCC.Lines78.Elements[0]!;
        Assert.Equal((0u, true), (first.Gadget68!.Flags2C & 0x40, (first.Gadget68.Flags2C & 0x80) != 0));
        int gadgets = window.PartGadgets;
        // The close button and the mover; five attributes and three specials; the switch and its line.
        Assert.Equal(2 + 5 + 3 + 2, gadgets);
        var row = (EnbDynamicRow)first.Elements[1]!;
        // In front of the others: the close button; the mover right behind the back gadget's place.
        Assert.Equal((-1000, -2), (window.PartGadget(0)!.Sort0C, window.PartGadget(1)!.Sort0C));
        Assert.Equal("Close this window", Encoding.Latin1.GetString(EnbGadget.TextOf(window.PartGadget(0)!.Tooltip14)));
        // Where the parts stand: the level to the right of its room, the value in a room of 65, what is special low, the attributes left of it, the switch in a room of 24.
        const uint left = EnbDynamicElement.Left, right = EnbDynamicElement.Right, bottom = EnbDynamicElement.Bottom;
        Assert.Equal((true, false), (window.TitleC4.Line6C.Elements[0]!.Has(right), window.TitleC4.Line6C.Elements[0]!.Has(left)));
        Assert.Equal(65f, row.GetSize().X);
        Assert.True(((EnbDynamicLine)window.SpecialsD0.Lines78.Elements[0]!).Elements[0]!.Has(left | bottom));
        Assert.Equal(new Vector2(150f, 60f), window.DescriptionD8.Lines64!.GetSize());
        window.AttributesCC.GetBox30(out var attributes);
        window.SpecialsD0.GetBox30(out var specials);
        window.OptionsD4.GetBox30(out var options);
        Assert.True(attributes.Center.X + attributes.Extent.X <= specials.Center.X - specials.Extent.X + 1f, attributes.Center + " " + specials.Center);
        Assert.True(options.Center.Y < specials.Center.Y);
        var option = (EnbItemOptionLine)window.OptionsD4.Lines7C.Elements[0]!;
        Assert.Equal((24f, -2), (option.Toggle70!.GetSize().X, option.Gadget6C!.Sort0C));
        var isOn = EnbDynamicIcon.Make("if_check_on.tga", new Vector2(16f, 16f), 0)!;
        Assert.Same(EnbRenderObjFunctions.GetTexture(isOn.RenderObject08, 0), EnbRenderObjFunctions.GetTexture(option.Toggle70.RenderObject08, 0));
        isOn.ReleaseRef();
        // The option is held by the list and by its line.
        Assert.Equal(2, ((EnbItemOptionLine)window.OptionsD4.Lines7C.Elements[0]!).Option64->Counted.RefCount);
        // What the player does not meet has a style of its own, and what stands out one that is bold.
        string StyleOf(EnbDynamicColumn lines, int line, int part) => ((EnbDynamicText)((EnbDynamicLine)lines.Elements[line]!).Elements[part]!).Text4C!.Style.Name.Text.ToArray() is var n ? Encoding.Latin1.GetString(n).ToUpperInvariant() : "";
        Assert.Equal(("SPECIALS00_IEI00", "SPECIALS00_IEI00_UNUSABLE", "SPECIALS00_IEI00_BOLD_UNUSABLE"), (StyleOf(window.SpecialsD0.Lines78, 0, 0), StyleOf(window.SpecialsD0.Lines78, 1, 0), StyleOf(window.SpecialsD0.Lines78, 2, 1)));
        EnbItemsTestWorld.Set(&world.Rpg->CombatLevel, 9);
        window.Close();
        Assert.Equal((2, true, true), (window.PartGadgets, row.Freed, first.Freed));
        window.Show(view, 3, true, true);
        Assert.Equal(gadgets, window.PartGadgets);
        Assert.Equal(("SPECIALS00_IEI00", "SPECIALS00_IEI00_BOLD"), (StyleOf(window.SpecialsD0.Lines78, 2, 0), StyleOf(window.SpecialsD0.Lines78, 2, 1)));

        // The switch: the server is asked, and the list says when it did it.
        var toggle = ((EnbItemOptionLine)window.OptionsD4.Lines7C.Elements[0]!).Toggle70!;
        void Press()
        {
            int id = 0x457;
            while (toggle.Gadget6C != null && world.SentStates.Count == 0 && id < 0x500) window.OnAction(id++);
        }
        Press();
        Assert.Equal([((byte)2, (byte)3, 0x2000u, false)], world.SentStates);
        world.SentStates.Clear();
        Press();
        Assert.Equal([((byte)2, (byte)3, 0x2000u, true)], world.SentStates);

        // Another slot takes its place; the same one closes it.
        Assert.True(window.Show(view, 4, false, true));
        Assert.Equal((true, "Other", 5), (window.Open7C, TextOf(window.TitleC4.Name68!), window.AttributesCC.Lines78.Count));
        Assert.False(window.Show(view, 4, true, true));
        Assert.Equal((false, " ", 0, 0, 0, 0, 0, ""), (window.Open7C, TextOf(window.TitleC4.Name68!), window.TitleC4.Line6C.Count, window.AttributesCC.Lines78.Count, window.SpecialsD0.Lines78.Count, window.OptionsD4.Lines7C.Count, window.OptionsD4.Count,
            window.DescriptionD8.Text68));
        // Nothing there, and none.
        Assert.False(window.Show(view, 5, true, true) || window.Show(view, -1, true, true) || window.Open7C);
        // A kind of item with the number of no slot is none either.
        world.AddItem(uint.MaxValue - 1, 0xE, world.Icon1, "No slot", 3, 1, 1, 100, 100);
        EnbItemsTestWorld.Set(&world.Equipped(5)->Item.ItemTemplateID, -2);
        data.Step();
        Assert.False(window.Show(view, 5, true, true) || window.Open7C);
        // Put into it and not shown: the next item stands alone in it.
        Assert.True(window.Show(null, 3, false, true));
        Assert.True(window.Show(view, 4, true, true));
        Assert.Equal((5, 3, 1), (window.AttributesCC.Lines78.Count, window.SpecialsD0.Lines78.Count, window.OptionsD4.Lines7C.Count));
        Assert.True(window.OnAction(1));
        Assert.False(window.Open7C);
        Assert.Empty(rig.Said);

        // Two windows: one of them is open.
        var other = new EnbItemExaminationWindow(world, data);
        window.Show(view, 3, true, true);
        other.Show(view, 4, true, true);
        Assert.Equal((false, true), (window.Open7C, other.Open7C));
        Assert.Same(other, EnbSlotInfoWindow.Active);
        Assert.Empty(rig.Said);
        other.SetView(null, false); // which closes it
        other.Release();
        Assert.Null(EnbSlotInfoWindow.Active);
        window.SetView(null, false);
        window.Release();

        var lost = new EnbItemExaminationWindow(null, data);
        Assert.False(lost.Show(view, 3, true, true));
        Assert.Contains($"{0xEC}", rig.Said);
        lost.Release();
        lost = new EnbItemExaminationWindow(world, null);
        Assert.False(lost.Show(view, 3, true, true));
        lost.Release();
        Assert.Equal(1, data.RefCount);
        data.ReleaseRef();
        // The layout file is let go with the last of them.
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find(EnbInterfaceLayoutMap.LowerKey("FA_IEI00.INI\0"u8)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePartsByThemselves() => With((rig, world, view) =>
    {
        EnbInterfaceLayoutMap.Instance!.Load(rig.Files, "FA_IEI00.INI\0"u8);
        void One()
        {
            EnbHeapString text = default;
            fixed (byte* p = "What a fine thing this is, and how long it lasts.\0"u8) text.Construct(p);
            var description = new EnbItemExaminationDescription();
            description.Take(ref text);
            Assert.Equal("What a fine thing this is, and how long it lasts.", description.Text68);
            description.ReleaseRef();
            text.Destruct(); // they share its block
        }
        One();
        uint used = Used;
        One();
        Assert.Equal(used, Used);
        // The attributes are at least 120 by 40, also without any.
        var popup = new EnbPopupWindow(world, "ITEM_EXAMINATION_MAIN"u8, 8);
        var attributes = new EnbItemExaminationList(popup, false);
        var specials = new EnbItemExaminationList(popup, true);
        Vector2 a = attributes.Contents50!.GetSize(), b = specials.Contents50!.GetSize();
        Assert.True(a.X >= 120f && a.Y >= 40f && b.X < 120f && b.Y < 40f, a + " " + b);
        attributes.ReleaseRef();
        specials.ReleaseRef();
        // Without an option there is no frame.
        var options = new EnbItemExaminationOptions(popup);
        options.Build();
        Assert.Equal(0, options.Count);
        options.ReleaseRef();
        popup.Release();
        EnbInterfaceLayoutMap.Instance.Release(rig.Files, "FA_IEI00.INI\0"u8);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryStyleAndFrameTheCodeNamesIsInstalled() => With((rig, world, view) =>
    {
        var layouts = EnbInterfaceLayoutMap.Instance!;
        layouts.Load(rig.Files, "FA_IEI00.INI\0"u8);
        foreach (string style in (string[])["TITLE_IEI00", "SUBTITLE_TECH_LEVEL_IEI00", "SUBTITLE_DAMAGE_TYPE_IEI00", "SUBTITLE_TYPE_IEI00", "ATTRIBUTES_IEI00", "ATTRIBUTE00_IEI00", "ATTRIBUTE00_VAR_IEI00", "ATT00_UNIT_IEI00", "SPECIALS_IEI00", "SPECIALS00_IEI00",
            "SPECIALS00_IEI00_BOLD", "SPECIALS00_IEI00_UNUSABLE", "SPECIALS00_IEI00_BOLD_UNUSABLE", "OPTIONS_IEI00", "OPTION00_IEI00", "DETAILS00_IEI00"])
            Assert.True(EnbTextStyleManager.Instance!.FindStyle(Encoding.ASCII.GetBytes(style + "\0")) is not null, style);
        layouts.Release(rig.Files, "FA_IEI00.INI\0"u8);
        foreach (string frame in (string[])["ITEM_EXAMINATION_MAIN", "ITEM_EXAMINATION_ATTRIBUTES", "ITEM_EXAMINATION_SPECIALS", "ITEM_EXAMINATION_OPTIONS", "ITEM_EXAMINATION_DESCRIPTION"])
        {
            var data = EnbDynamicBackgroundData.Load(Encoding.ASCII.GetBytes(frame));
            Assert.True(data.Mesh20.Length != 0 && data.AnimX30.Length != 0 && data.AnimY40.Length != 0, frame);
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItStandsBesideTheMouseTowardsTheMiddle() => With((rig, world, view) =>
    {
        Weapon(world, 3);
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        data.Step();
        var window = new EnbItemExaminationWindow(world, data);
        foreach (var (x, y) in ((float, float)[])[(0.4f, 0.45f), (0.6f, 0.45f), (0.4f, 0.55f), (0.6f, 0.55f), (0.5f, 0.5f)])
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            Assert.True(window.Show(view, 3, true, false));
            var half = window.Window88.GetGivenSize() * 0.5f;
            Assert.True(half.X > 50f && half.Y > 50f && half.X < 320f && half.Y < 240f, half.ToString());
            float px = x * 640f - 320f, py = 240f - y * 480f;
            var place = window.GetMiddle();
            var expected = new Vector2(px < 0f ? px + half.X : px - half.X, py < 0f ? py + half.Y : py - half.Y);
            Assert.True((place - expected).Length() < 1f, (x, y) + ": " + place + " " + expected);
            window.Close();
            Assert.True(window.Show(view, 3, true, true));
            Assert.True(window.GetMiddle().Length() < 1f);
            window.Close();
        }
        Assert.Empty(rig.Said);
        window.SetView(null, false);
        window.Release();
        Assert.Equal(1, data.RefCount);
        data.ReleaseRef();
    });

    private sealed class Asked(IEnbInterfaceClient client) : EnbSlotInfoWindow(client, "ITEM_EXAMINATION_MAIN"u8, 0xB0)
    {
        public readonly List<int> Slots = [];
        protected override bool Fill()
        {
            Slots.Add(SlotAC);
            return true;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void NoSlotIsNotLookedAt() => With((rig, world, view) =>
    {
        var window = new Asked(world);
        Assert.False(window.Show(view, -1, true, true));
        Assert.True(window.Show(view, 0, true, true));
        Assert.Equal([0], window.Slots);
        window.SetView(null, false);
        window.Release();
        Assert.Empty(rig.Said);
    });

    /// <summary>More than sixteen are cut in two first, and then those with the same number do not stay as they were. The expected order is that of std::sort in the header of the MSVC 6 library, worked out apart from the port.</summary>
    [Fact]
    public void MoreThanSixteenAreCutAsInRetail()
    {
        int[] expected = [39, 33, 26, 20, 19, 13, 0, 6, 37, 30, 24, 23, 3, 4, 17, 10, 7, 8, 34, 1, 28, 27, 21, 14, 11, 25, 38, 12, 5, 31, 32, 18, 15, 16, 36, 35, 9, 29, 2, 22];
        EnbItemPropertyList list = default;
        list.Construct();
        for (int i = 0; i < expected.Length; i++)
        {
            var p = EnbItemProperty.Category((i * 7 + (i >> 2) * 3) % 5);
            p->Needed = i;
            list.Add(p);
            EnbItemProperty.Release(p);
        }
        list.Sort();
        var order = new int[expected.Length];
        for (int i = 0; i < order.Length; i++) order[i] = list[i]->Needed;
        list.Destruct();
        Assert.Equal(expected, order);
    }

    [Fact]
    public void ThePropertiesStandInTheirOrder()
    {
        var random = new Random(5);
        for (int count = 0; count < 120; count++)
        {
            EnbItemPropertyList list = default;
            list.Construct();
            for (int i = 0; i < count; i++)
            {
                var p = EnbItemProperty.Category(random.Next(12));
                p->Needed = i;
                list.Add(p);
                Assert.Equal(2, p->Counted.RefCount);
                EnbItemProperty.Release(p);
            }
            list.Sort();
            HashSet<int> seen = [];
            for (int i = 0; i < count; i++)
            {
                seen.Add(list[i]->Needed);
                if (i == 0) continue;
                Assert.True(list[i - 1]->Order08 <= list[i]->Order08);
                // Up to sixteen keep their order where the number is the same.
                if (count <= 16 && list[i - 1]->Order08 == list[i]->Order08) Assert.True(list[i - 1]->Needed < list[i]->Needed);
            }
            Assert.Equal(count, seen.Count);
            list.Destruct();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNamesOfWhatItIs() => With((rig, world, view) =>
    {
        // The same names as Next's own windows have.
        for (int category = 99; category < 213; category++)
        {
            string name = Encoding.ASCII.GetString(EnbItemExaminationTitle.NameOfCategory(category)[..^1]);
            string next = EnbNext.Presentation.EnbItemInformation.TypeName((uint)category);
            Assert.Equal((category, next == "Item" ? "" : next), (category, name));
            Assert.Equal((category, next == "Item" ? $"{0xD1}" : ""), (category, string.Join(' ', rig.Said)));
            rig.Said.Clear();
        }
        Assert.Equal(1, EnbItemExaminationTitle.NameOfCategory(-1).Length);
        Assert.Empty(rig.Said);
        Assert.Equal("Impact,Explosive,Plasma,Energy,EMP,Chemical,,,", string.Join(',', Enumerable.Range(0, 9).Select(i => Encoding.ASCII.GetString(EnbItemExaminationTitle.NameOfDamage(i)))));
        Assert.True(EnbItemExaminationTitle.NameOfDamage(-1).IsEmpty && EnbItemExaminationTitle.NameOfDamage(9).IsEmpty);
        Assert.Equal([$"{0x139}", $"{0x13A}"], rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsWithInstalledItemsLeaveNothingBehind() => With((rig, world, view) =>
    {
        var catalog = EnbItemPropertyBuilderTests.Installed();
        var ids = new uint[34];
        for (int i = 0; i < ids.Length; i++) ids[i] = EnbItemPropertyBuilderTests.Insert(world, catalog, i * (catalog.RecordCount / ids.Length)).Id00;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        EnbItemsTestWorld.Set(&world.Equipped(3)->Item.Quality, 1f);
        rig.Said.Clear();
        List<string> said = [];
        void Round(int i)
        {
            EnbItemsTestWorld.Set(&world.Equipped(3)->Item.ItemTemplateID, (int)ids[i % ids.Length]);
            data.Step();
            var window = new EnbItemExaminationWindow(world, data);
            Assert.True(window.Show(view, 3, true, i % 2 == 0));
            view.UpdateView();
            if (i % 3 == 0) window.Close();
            window.SetView(null, false);
            window.Release();
            // 0x10A: an effect with more numbers than its text has places.
            foreach (string line in rig.Said) if (line != "266") said.Add(ids[i % ids.Length] + ":" + line);
            rig.Said.Clear();
        }
        for (int i = 0; i < ids.Length; i++) Round(i);
        said.Clear();
        (uint, int, int, int, uint, uint, int) Now() => (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbSignalMap.Interface.Count, EnbSignalMap.Game.Count, view.Dispatcher04.Count);
        var before = Now();
        for (int i = 0; i < 102; i++) Round(i);
        Assert.Equal(before, Now());
        Assert.Empty(said);
        data.ReleaseRef();
    });
}
