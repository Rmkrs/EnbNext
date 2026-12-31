using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The hold (ui_pda_cargo.cpp) and the equipment (ui_pda_equip.cpp), with the installed models, texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCargoEquipWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly IEnbFileFactory? _writingBefore = EnbIniClass.WritingFiles;

    public EnbCargoEquipWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbIniClass.WritingFiles = _writingBefore;
    }

    private sealed class Windows : IEnbPlayerWindows
    {
        public readonly List<string> Calls = [];
        public void Toggle(int window) => Calls.Add("toggle " + window);
        public bool Open(int window) => false;
        public void ChooseInHold(bool on) { }
        public EnbInventoryWindow? Hold => null;
        public bool IsAnyOpen => false;
        public void Close(int window, bool bridge) => Calls.Add("close " + window + (bridge ? " bridge" : ""));
    }

    private sealed class ShipPip(IEnbInterfaceClient client) : EnbPipScene(client), IEnbShipEquipPip
    {
        public EnbRenderObjClass? Ship;
        public int Ships;
        public bool Gone;
        public void Turn(in System.Numerics.Vector2 mouse, bool first) { }
        public void Zoom(float way) { }
        public void SetShip(EnbRenderObjClass? ship) => (Ship, Ships) = (ship, Ships + 1);
        public override void Destroy()
        {
            Gone = true;
            base.Destroy();
        }
    }

    private sealed class Stats : IEnbShipStatsDisplay
    {
        public readonly List<string> Calls = [];
        public int Steps;
        public void Destroy() => Calls.Add("destroyed");
        public void Refresh(bool anew)
        {
            if (anew) Calls.Add("anew");
            else Steps++;
        }
        public void OnClick() => Calls.Add("click");
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 30);
        world.Gadgets1278 = view.Gadgets2C;
        world.OptionsManager = EnbOptionsManager.Load(9, default, new EnbControlKeysTests.Disk());
        world.PlayerWindows1284 = new Windows();
        rig.Said.Clear();
        body(rig, world, view);
        world.OptionsManager.Destroy();
    });

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static string Text(string name, EnbRenderObjClass model) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), model));
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    private static string NameOf(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.Name24));
    private static int[] Slots(EnbSlotWindow window) => [.. Enumerable.Range(0, window.GadgetCount).Select(i => window.GetGadget(i)!.GetSlot())];

    // What lies in the view for a window, front first.
    private static List<EnbGadget> GadgetsOf(EnbUiView view, EnbInterfaceWindow window)
    {
        var all = new List<EnbGadget>();
        for (var gadgets = new EnbGadgetIterator(view.Gadgets2C); gadgets.Current() is { } gadget; gadgets.Next()) if (gadget.Group08 == window.Key) all.Add(gadget);
        return all;
    }

    private static nuint Front(EnbUiView view) => new EnbGadgetIterator(view.Gadgets2C).Current()!.Group08;

    private static void SetMoney(EnbItemsTestWorld world, ulong value)
    {
        var money = &((EnbLocalPlayerAuxData*)world.Tree)->Money;
        money->Value = value;
        money->Property.Vt->FinalizeIncomingUpdate(&money->Property, &money->Property);
    }

    private static EnbCargoWindow Hold(EnbItemsTestWorld world, EnbUiView? view)
    {
        var window = new EnbCargoWindow(world, world.PlayerWindows1284);
        window.Load();
        if (view is not null) window.SetView(view, true);
        return window;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHoldHasItsPartsInTheInstalledModel() => With((rig, world, view) =>
    {
        var window = Hold(world, view);
        Assert.Empty(rig.Said);
        var model = window.ModelD4!;
        Assert.Equal((12, EnbInventoryWindowKind.PdaCargo, 1), (window.GadgetCount, window.KindBC, window.InventoryC0));
        string[] parts = ["BUTTON01", "BUTTON02", "BUTTON03", "BUTTON03", "EXIT"];
        uint[] events = [0x55, 0x55, 5, 0x50, 0x55];
        for (int i = 0; i < 5; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            var button = window.GetButton(i)!;
            Assert.NotNull(part);
            Assert.Same(part, button.Object30);
            Assert.Equal((events[i], 3u, window.GetGadget(0)!.Sort0C), (button.EventMask10, button.Looks60, button.Sort0C));
            Assert.NotEmpty(Tooltip(button));
            part.ReleaseRef();
        }
        // The text on the way to the vault goes with that button.
        Assert.Same(EnbAttachedTexts.Instance!.Get("Vault_inv\0"u8, model), window.GetButton(0)!.Text34);
        Assert.NotEqual(0, model.GetBoneIndex("filter"));
        Assert.Equal((true, 3, 4, window.GetGadget(0)!.Sort0C), (window.SliderF0!.Horizontal84, window.SliderF0.VisibleNotches134, window.SliderF0.SlotsPerNotch130, window.SliderF0.Sort0C));
        Assert.Same(model, window.SliderF0.Slider60);
        Assert.Same(window, window.SliderF0.Window128);
        // The list of the kinds is a menu in the layer of the window.
        var filter = window.FilterEC!;
        Assert.Same(window, filter.Local78);
        Assert.Equal((12, true, 0, "All", "Filter"), (filter.Count, filter.IsMenu114, filter.SelectedE0, Encoding.ASCII.GetString(window.KindFC), Rig.TextOf(filter.TitleD4.Text68)));
        Assert.Equal("Beams,Missile Launchers,Projectile Launchers,Ammo,Shields,Reactors,Engines,Devices,Components,Resources,Trade Goods", string.Join(",", Enumerable.Range(1, 11).Select(i => Encoding.ASCII.GetString(filter.GetText(i)[..^1]))));
        Assert.True(filter.Open7C);
        Assert.Same(view, filter.View48);
        // The background takes what nothing else takes; the window lies before its list.
        Assert.IsType<EnbWindowBackGadget>(GadgetsOf(view, window)[^1]);
        Assert.Same(model, ((EnbWindowBackGadget)GadgetsOf(view, window)[^1]).Object30);
        Assert.Equal(window.Key, Front(view));
        Close(window);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_pdainv.ini"));
        Assert.Empty(rig.Said);

        // Never loaded: reported when it is to open, and by its transaction for the view.
        window = new EnbCargoWindow(world, null);
        window.Open();
        Assert.Equal([$"{0xB8}"], rig.Said);
        window.Release();
        rig.Said.Clear();
        window = new EnbCargoWindow(null, null);
        window.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHoldOpensWithItsCreditsAndTheWayToTheVault() => With((rig, world, view) =>
    {
        var window = Hold(world, null);
        window.SetView(view, false);
        Assert.False(window.Open7C || window.FilterEC!.Open7C);
        world.Known();
        window.Open();
        Assert.True(window.Open7C && window.FilterEC!.Open7C);
        var model = window.ModelD4!;
        // No valid number yet: 0.
        Assert.Equal("Credits: 0", Text("Credits", model));
        Assert.Equal((false, true), (window.GetButton(0)!.IsEnabled(), window.GetButton(0)!.Object30!.IsHidden()));
        SetMoney(world, 1234567);
        Frame(rig, view);
        Assert.Equal("Credits: 1,234,567", Text("Credits", model));
        // Known: not written again.
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        EnbAttachedTexts.Instance!.SetText("Credits\0"u8, "?\0"u8, model, 0);
        Frame(rig, view);
        Assert.Equal("?", Text("Credits", model));
        window.Open(); // it is
        Assert.Equal("?", Text("Credits", model));
        window.Close();
        Assert.False(window.Open7C || window.FilterEC!.Open7C);
        // In the station the way to the vault is there.
        world.StationView = view;
        window.Open();
        Assert.Equal("Credits: 1,234,567", Text("Credits", model));
        Assert.Equal((true, false), (window.GetButton(0)!.IsEnabled(), window.GetButton(0)!.Object30!.IsHidden()));
        Assert.True(window.GetButton(4)!.IsEnabled());
        // It opens at the notch it was at; to the same view once more changes nothing.
        window.SliderF0!.HitTest(0f, 0f); // which counts the slots; nothing in them is new
        window.SliderF0.SetValue(2f, false);
        Assert.Equal((8, 8), (window.FirstA8, Slots(window)[0]));
        window.Close();
        window.SetView(view, true);
        Assert.False(window.Open7C);
        window.Open();
        Assert.Equal((2f, 8), (window.SliderF0.Value_D4, Slots(window)[0]));
        // Other slots than before, which show from the first one: at its notch all the same.
        window.Close();
        EnbItemsTestWorld.Set(&world.Cargo(29)->ItemTemplateID, -2);
        window.Open();
        Assert.Equal((2f, 8, 8), (window.SliderF0.Value_D4, window.FirstA8, Slots(window)[0]));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonsOfTheHold() => With((rig, world, view) =>
    {
        var windows = (Windows)world.PlayerWindows1284!;
        var window = Hold(world, view);
        s_sounds.Clear();
        foreach (int id in new[] { 0xD, 0xE, 0x11, 0x14 }) Assert.True(window.OnAction(id));
        Assert.Equal(["toggle 3", "toggle 1", "close 0 bridge"], windows.Calls);
        Assert.Equal(["Roll_Select02b.wav", "Roll_Select02b.wav", "Roll_Select02b.wav", "TextClick03.wav"], s_sounds);
        Assert.True(window.OnAction(0x12) && window.OnAction(1) && window.OnAction(0xFFF));
        Assert.Equal(4, s_sounds.Count);

        // Sorted: the next of three ways, or the same one the other way round.
        s_sounds.Clear();
        var options = world.OptionsManager!;
        Assert.Equal((0, false), (window.SortF4, window.ReverseF8));
        window.GetButton(2)!.StartFlash(false, view);
        window.GetButton(3)!.StartFlash(false, view);
        Assert.True(window.OnAction(0xF));
        Assert.Equal((false, true), (window.GetButton(2)!.Flash20.Present, window.GetButton(3)!.Flash20.Present));
        Assert.True(window.OnAction(0x10));
        Assert.False(window.GetButton(3)!.Flash20.Present);
        Assert.True(window.OnAction(0xF));
        Assert.Equal([(1, 1, 4, 8, false), (1, 1, 4, 8, true), (1, 10, 1, 8, true)], world.Sorts);
        Assert.Equal(["0 Sorting Cargo by name", "0 Reverse Sorting Cargo by name", $"0 Reverse Sorting Cargo by {TextOption(options, "Inv_Sort2_Name")}"], world.Chat);
        Assert.Equal((2, true), (options.GetInteger("Inv_Sort_Cargo"u8), options.GetBoolean("Inv_Sort_Cargo_Reverse"u8)));
        window.OnAction(0xF);
        Assert.Equal((0, (1, 5, 4, 1, true)), (window.SortF4, world.Sorts[^1]));
        Assert.Equal(4, s_sounds.Count);
        window.OnAction(0xF);
        window.OnAction(0x10);
        Assert.Equal((false, false), (window.ReverseF8, options.GetBoolean("Inv_Sort_Cargo_Reverse"u8)));
        window.OnAction(0x10);
        Close(window);
        // As in retail the way is not remembered, the direction is.
        window = Hold(world, view);
        Assert.Equal((1, 0, true), (options.GetInteger("Inv_Sort_Cargo"u8), window.SortF4, window.ReverseF8));
        Close(window);
        // Without options.
        world.OptionsManager = null;
        world.Sorts.Clear();
        window = new EnbCargoWindow(world, windows);
        window.Load();
        window.SetView(view, true);
        window.OnAction(0xF);
        Assert.Equal((0, 0), (world.Sorts.Count, window.SortF4));
        Close(window);
        world.OptionsManager = options;
        Assert.Empty(rig.Said);
    });

    private static string TextOption(EnbOptionsManager options, string name)
    {
        EnbHeapString text = default;
        text.Construct();
        options.GetString(Encoding.ASCII.GetBytes(name), ref text);
        string s = text.ToString();
        text.Destruct();
        return s;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AKindIsChosenAndTheOptionsKeepIt() => With((rig, world, view) =>
    {
        var disk = new EnbControlKeysTests.Disk();
        EnbIniClass.WritingFiles = disk;
        var window = Hold(world, view);
        string KindOf(int place) => ((EnbInventoryRender)window.GetGadget(place)!.Render64!).Kind44.ToString();
        Assert.Equal(("All", "All"), (KindOf(0), KindOf(11)));
        // An item of another kind is masked at once.
        world.AddItem(71, 0xE, world.Icon1, "Beam");
        EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, 71);
        Frame(rig, view);
        world.Known();
        bool Masked() => ((EnbInventoryRender)window.GetGadget(0)!.Render64!).Mask14!.GetContainer() is not null;
        Assert.False(Masked());
        var sort = new EnbLocalInterfaceSort(window);
        window.FilterEC!.Select(4); // which comes back as 0x15
        sort.Close();
        Assert.True(Masked());
        Assert.Equal(("Ammo", "Ammo", "Ammo"), (KindOf(0), KindOf(11), Encoding.ASCII.GetString(window.KindFC)));
        Assert.Equal("Ammo", TextOption(world.OptionsManager!, "Inv_Filter_Cargo"));
        // The list moves twice as fast as another one: the view steps it, and the window too.
        rig.Pass(20);
        sort = new EnbLocalInterfaceSort(window);
        window.FilterEC.OnAction(1);
        sort.Close();
        view.UpdateView();
        Assert.Equal(2f, MathF.Round(window.FilterEC.OutCC, 3));
        window.FilterEC.Shut();
        // Written when it closes, and read by the next one.
        Assert.Empty(disk.Files);
        window.Close();
        string file = Encoding.Latin1.GetString(Assert.Single(disk.Files).Value);
        Assert.Contains("Inv_Filter_Cargo", file);
        disk.Files.Clear();
        window.Close();
        Assert.Empty(disk.Files);
        Close(window);
        EnbIniClass.WritingFiles = null;
        window = Hold(world, view);
        Assert.Equal(("Ammo", 4), (KindOf(3), window.FilterEC!.SelectedE0));
        Close(window);
        Assert.Empty(rig.Said);

        // What can be done with the slots of any such window.
        window = Hold(world, view);
        Assert.Equal(4, window.FlagsB8);
        window.SetDrags(false);
        window.SetChooses(true);
        Assert.Equal((1, false, false), (window.FlagsB8, window.GetGadget(0)!.Tells68, window.GetGadget(11)!.Tells68));
        window.SetDrags(true);
        window.SetChooses(false);
        Assert.Equal((4, true, true), (window.FlagsB8, window.GetGadget(0)!.Tells68, window.GetGadget(11)!.Tells68));
        Close(window);
    });

    // ---- the equipment ----

    private static EnbAuxDataValue<EnbShipMount>* MountOf(EnbItemsTestWorld world, int i) => (EnbAuxDataValue<EnbShipMount>*)EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Begin[i];

    private static void SetMounts(EnbItemsTestWorld world, params int[] kinds)
    {
        // The window looks at the mounts when other slots of the ship can be used, one for each mount.
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&((EnbItemAuxData*)world.Equipped(i))->ItemTemplateID, i < kinds.Length ? -1 : -2);
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(MountOf(world, i), new EnbShipMount { Value0 = i < kinds.Length ? kinds[i] : 0, Value4 = 0, Value8 = 0 });
    }

    private static void SetFuture(EnbItemsTestWorld world, int weapons, int devices)
    {
        EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureWeapons, weapons);
        EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureDevices, devices);
    }

    private static void WithShip(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => With((rig, world, view) =>
    {
        using var jets = EnbTestJets.Make();
        var before = new EnbReadFiles();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        try
        {
            world.Ship!.SetRenderObj(rig.Assets.CreateRenderObj("TSI04A"), -1, 1f); // any model stands for the ship
            world.Ship.Text0D8.AssignManaged("Far Star");
            rig.Said.Clear();
            body(rig, world, view);
        }
        finally { before.Dispose(); }
    });

    private static EnbEquipmentWindow Equipment(EnbItemsTestWorld world, EnbUiView? view)
    {
        var window = new EnbEquipmentWindow(world);
        window.Load();
        if (view is not null) window.SetView(view, true);
        return window;
    }

    private static string Frames(EnbEquipmentWindow window) => string.Concat(Enumerable.Range(0, 15).Select(i => window.GetFrame(i) is not { } frame ? '.' : frame.IsHidden() ? '-' : window.GetGadget(i)!.GetSlot() == -1 ? 'o' : 'x'));

    [InstalledRetailFact(windowsOnly: true)]
    public void EachMountHasItsPlaceAndTheNextOnesAreShownEmpty() => WithShip((rig, world, view) =>
    {
        // A shield, an engine, a power, two weapons of other kinds, a device, none, a device.
        SetMounts(world, 4, 0x40, 0x80, 2, 0x4000, 1, 0, 0x20000);
        SetFuture(world, 4, 3);
        var window = Equipment(world, view);
        Assert.Empty(rig.Said);
        Assert.Equal((15, 2, EnbInventoryWindowKind.PdaEquip), (window.GadgetCount, window.InventoryC0, window.KindBC));
        Assert.Equal("xxoo--xxo---x..", Frames(window));
        Assert.Equal([3, 4, -1, -1, -1, -1, 5, 7, -1, -1, -1, -1, 0, 2, 1], Slots(window));
        Assert.Equal("WEAPON_SLOT_3 WEAPON_SLOT_4 WEAPON_SLOT_-1 SYSTEM_SLOT_5 SYSTEM_SLOT_7 SHIELD_SLOT POWER_SLOT ENGINE_SLOT",
            string.Join(" ", new[] { 0, 1, 5, 6, 7, 12, 13, 14 }.Select(i => NameOf(window.GetGadget(i)!)[..^2])));
        // An empty one that comes later: nothing in it, and it says so.
        var blank = rig.Assets.GetTexture("im_blank.tga", 0, 0, true)!;
        Assert.Same(blank, EnbRenderObjFunctions.GetTexture(window.GetGadget(3)!.Object30, 0));
        Assert.Same(blank, EnbRenderObjFunctions.GetTexture(window.GetGadget(8)!.Object30, 0));
        blank.ReleaseRef();
        Assert.False(window.GetGadget(3)!.Object30!.IsHidden() || window.GetGadget(8)!.Object30!.IsHidden());
        Assert.True(window.GetGadget(4)!.Object30!.IsHidden());
        string weapon = Tooltip(window.GetGadget(2)!), device = Tooltip(window.GetGadget(8)!);
        Assert.True(weapon.Length > 0 && device.Length > 0 && weapon != device && weapon == Tooltip(window.GetGadget(3)!));

        // Another ship: more than there are places.
        SetMounts(world, 2, 2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1);
        SetFuture(world, 7, 8);
        Frame(rig, view);
        Assert.Equal("xxxxxxxxxxxx-..", Frames(window));
        Assert.Equal([0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 11, 12, -1, -1, -1], Slots(window));
        Assert.Equal([$"{0x154}", $"{0x158}", $"{0x175}", $"{0x182}"], rig.Said);
        rig.Said.Clear();
        // Exactly full, and no more to come: a mount of each kind that is one for weapons.
        SetMounts(world, 2, 0x20, 0x4000, 0x8000, 0x10000, 2, 1, 1, 1, 1, 1, 1);
        SetFuture(world, 6, 6);
        Frame(rig, view);
        Assert.Equal("xxxxxxxxxxxx-..", Frames(window));
        Assert.Empty(rig.Said);
        // Numbers that are not there.
        EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureDevices.Property.State = 0;
        SetMounts(world, 2, 1);
        Frame(rig, view);
        Assert.Equal(("x-----x------..", $"{0x16F}"), (Frames(window), Assert.Single(rig.Said)));
        rig.Said.Clear();
        EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureWeapons.Property.State = 0;
        SetMounts(world, 2);
        Frame(rig, view);
        Assert.Equal(("x------------..", $"{0x16B}"), (Frames(window), Assert.Single(rig.Said)));
        rig.Said.Clear();
        // The mounts have not come yet: no place is taken.
        SetFuture(world, 0, 0);
        SetMounts(world, 2, 1);
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 0;
        Frame(rig, view);
        Assert.Equal("-------------..", Frames(window));
        // No ship to look at: no places.
        world.Ship!.SetRenderObj(null, -1, 1f);
        rig.Said.Clear();
        SetFuture(world, 0, 0);
        SetMounts(world, 2, 1);
        Frame(rig, view);
        Assert.Equal("-------------..", Frames(window));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheEquipmentHasItsPartsInTheInstalledModel() => WithShip((rig, world, view) =>
    {
        ShipPip? ship = null;
        var stats = new Stats();
        EnbRenderObjClass? told = null;
        world.MakeShip = () => ship = new ShipPip(world);
        world.MakeStats = model =>
        {
            told = model;
            return stats;
        };
        SetMounts(world, 2);
        SetFuture(world, 1, 0);
        var window = Equipment(world, view);
        Assert.Empty(rig.Said);
        var robj = window.ModelD0!;
        // The installed model has one frame for the shield, the power and the engine, "c00f"; client.exe asks for three.
        for (int i = 0; i < 15; i++) Assert.Equal(i < 13, window.GetFrame(i) is not null);
        Assert.Equal(["w00f", "w05f", "s00f", "s05f", "c00f"], new[] { 0, 5, 6, 11, 12 }.Select(i => window.GetFrame(i)!.GetName()!.Split('.')[^1].ToLowerInvariant()));
        foreach (string part in (string[])["exit", "ship"])
        {
            var found = robj.GetSubObjectByName(part);
            Assert.NotNull(found);
            found.ReleaseRef();
        }
        Assert.Null(robj.GetSubObjectByName("skills01")); // the field of the numbers is not in the installed model, so no click finds it
        Assert.Same(robj, told);
        Assert.Same(ship, window.ShipD4);
        Assert.Equal((0x55u, 3u, window.GetGadget(0)!.Sort0C + 1), (window.Exit150!.EventMask10, window.Exit150.Looks60, window.Exit150.Sort0C));
        Assert.NotEmpty(Tooltip(window.Exit150));
        // Opened: the numbers anew, the ship on its part, one level behind it, and its name.
        Assert.Equal(["anew"], stats.Calls);
        Assert.Same(view, ship!.View10);
        var place = robj.GetSubObjectByName("ship")!;
        Assert.Equal(((uint)place.GetStaticSortLevel() + 1, 2500f), (view.GetSortList()!.PipScenes.Find(ship.Scene08!)!.Value!.Level, view.GetSortList()!.PipScenes.Find(ship.Scene08!)!.Value!.PolyBudget));
        place.ReleaseRef();
        Assert.IsType<EnbWindowBackGadget>(GadgetsOf(view, window)[^1]);
        Assert.True(ship.Place14.Right1C - ship.Place14.Left14 > 50f);
        Assert.Equal("Far Star", Text("Ship_Name", robj));
        Frame(rig, view);
        Assert.Equal((1, 1), (stats.Steps, ship.Ships));
        Assert.Same(world.Ship!.RenderObject, ship.Ship);

        // The numbers, the button, the background.
        Assert.True(window.OnAction(0x10) && window.OnAction(0x11) && window.OnAction(0xFFF) && window.OnAction(3));
        Assert.Equal(["anew", "click"], stats.Calls);
        Assert.Equal(["close 1 bridge"], ((Windows)world.PlayerWindows1284!).Calls);
        window.Close();
        Assert.Null(ship.View10);
        window.Close();
        var hold = Hold(world, view);
        Assert.NotEqual(window.Key, Front(view));
        window.Open();
        Assert.Equal(window.Key, Front(view));
        Close(hold);
        Assert.Same(view, ship.View10);
        Assert.Equal(["anew", "click", "anew"], stats.Calls);
        Close(window);
        Assert.True(ship.Gone);
        Assert.Equal("destroyed", stats.Calls[^1]);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsi07a.ini"));
        Assert.Empty(rig.Said);

        // Never loaded.
        window = new EnbEquipmentWindow(world);
        window.Open();
        window.Close();
        Assert.False(window.OnAction(0x10));
        Assert.Equal([$"{0xDD}", $"{0x104}", $"{0x115}"], rig.Said);
        rig.Said.Clear();
        window.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfBothLeaveNothingBehindAndAFrameMakesNoGarbage() => WithShip((rig, world, view) =>
    {
        SetMounts(world, 4, 0x40, 0x80, 2, 2, 1, 1);
        SetFuture(world, 4, 4);
        world.MakeShip = () => new ShipPip(world);
        void Round(int i)
        {
            EnbInterfaceWindow window = i % 2 == 0 ? Hold(world, view) : Equipment(world, view);
            Frame(rig, view);
            if (i % 3 == 0) window.Close();
            Close(window);
        }
        // The name of the kind is shared with the options: the count before its characters says who has it.
        byte* kind = world.OptionsManager!.FindString("Inv_Filter_Cargo"u8)->Value.Ptr;
        byte shared = kind[-1];
        var first = Hold(world, view);
        Assert.Equal(shared + 1, kind[-1]);
        Close(first);
        Assert.Equal(shared, kind[-1]);
        for (int i = 0; i < 12; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount, EnbSignalMap.Interface.Count, view.Dispatcher04.Count);
        for (int i = 0; i < 100; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount, EnbSignalMap.Interface.Count, view.Dispatcher04.Count));

        var hold = Hold(world, view);
        var equipment = Equipment(world, view);
        world.Known();
        for (int i = 0; i < 5; i++) Frame(rig, view);
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        EnbAllocations.None(300, () => Frame(rig, view));
        // Money that changes, and another ship.
        ulong money = 1000;
        for (int i = 0; i < 4; i++)
        {
            SetMoney(world, money += 7);
            Frame(rig, view);
        }
        EnbAllocations.None(50, () =>
        {
            SetMoney(world, money += 7);
            Frame(rig, view);
        });
        Close(hold);
        Close(equipment);
        Assert.Empty(rig.Said);
    });
}
