using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The window with slots (ui_slot_data.cpp), what draws a slot of it (006A90A0) and what examines one (00630280), on the installed model of the hold.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSlotWindowTests
{
    internal sealed class View : EnbClientView;

    internal sealed class Shortcuts(string section, List<string> log) : IEnbSlotShortcuts
    {
        public readonly string Section = section;
        public void Destroy() => log.Add("destroyed");
        public void Attach(EnbInterfaceWindow? bar) => log.Add(bar is null ? "no bar" : "bar");
        public void Detach() => log.Add("out");
        public void AddAndSave(int slot, EnbShortcutGadget place) => log.Add("save " + slot);
        public void AddAndSave(int slot, EnbShortcutGadget place, EnbSkillRender like) => log.Add($"save {slot} {like.Ability34}");
    }

    /// <summary>The hold on the model TSI04A: twelve slots, three in a row.</summary>
    internal sealed class Window(EnbItemsTestWorld world, EnbInventoryWindowKind kind = EnbInventoryWindowKind.PdaCargo, bool skills = false) : EnbSlotWindow(world, 0xBC)
    {
        public EnbRenderObjClass? Model;
        public int ContentsNew, SlotsNew, Action;
        public bool MayExamine = true, Anew;

        public override EnbInventoryWindowKind ItemsKind90 => kind;
        public override bool HasSkills94 => skills;
        protected override EnbSlotDataBase MakeData88() => skills ? new EnbSkillData(Client40) : new EnbInventoryData(EnbInventoryKind.Cargo, Client40);
        protected override ReadOnlySpan<byte> ShortcutSectionA8 => "TEST_CARGO"u8;
        protected override bool CanExamineA0(EnbSlotGadget gadget) => MayExamine;
        protected override void GetSlotName(ref EnbHeapString text, int slot, int place)
        {
            byte* letters = stackalloc byte[] { (byte)'S', (byte)('A' + place), (byte)(slot == -1 ? '-' : 'a' + slot), 0 };
            text.Assign(letters);
        }
        protected override void StepSlotsB8(bool anew)
        {
            Anew = anew;
            base.StepSlotsB8(anew);
        }
        public override bool OnAction(int id)
        {
            Action = id;
            return base.OnAction(id);
        }
        public void UseOnly(int slots) => VisibleAC = slots;
        protected override void OnContentsChangedD0()
        {
            ContentsNew++;
            base.OnContentsChangedD0();
        }
        protected override void OnSlotsChangedCC()
        {
            SlotsNew++;
            base.OnSlotsChangedCC();
        }

        public void LoadModel()
        {
            Load();
            Model = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI04A")!;
            Objects58.Add(Model, Scene44);
            Assert.True(AddSlots(Model, "TSI04A.C%02d", 12));
        }

        protected override void Destruct()
        {
            base.Destruct();
            Model?.ReleaseRef();
            Model = null;
        }

        public void Choose(int slot)
        {
            SelectedB4 = slot;
            ShowSelectedC8();
        }
        public void HideEmpty(bool on) => FlagsB8 = (byte)(on ? FlagsB8 | HidesEmpty : FlagsB8 & ~HidesEmpty);
        public void MakeBar() => MakeShortcuts();
        public void Forget() => RemoveSlotsBC();
        public void Back(EnbRenderObjClass? robj) => AddBackground(robj, 0xFFF);
        public string[] Names => [.. Enumerable.Range(0, GadgetCount).Select(i => Encoding.Latin1.GetString(EnbGadget.TextOf(GetGadget(i)!.Name24)))];
        public int[] Slots => [.. Enumerable.Range(0, GadgetCount).Select(i => GetGadget(i)!.GetSlot())];
        public string Hidden => string.Concat(Enumerable.Range(0, GadgetCount).Select(i => GetGadget(i)!.Object30!.IsHidden() ? '-' : GetGadget(i)!.IsEnabled() ? 'x' : 'o'));
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    internal static void With(Action<Rig, EnbItemsTestWorld, View> body) => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        world.Mouse = new EnbItemsTestWorld.Pointer();
        var view = new View { Client4C = world };
        view.InitializeClientViewRenderResources();
        world.View1350 = view;
        rig.Said.Clear();
        try { body(rig, world, view); }
        finally { view.ReleaseClientViewRenderResources(); }
        Assert.Null(EnbSlotInfoWindow.Active);
    });

    /// <summary>So many slots of the hold can be used; every third is empty.</summary>
    internal static void Fill(EnbItemsTestWorld world, int slots)
    {
        if (world.FindItem(70) is null)
        {
            world.AddItem(70, 0, world.Icon1, "Coolant", 2, 25, 0, 100, 100);
            world.AddItem(uint.MaxValue, 0, -1, "Null Item");
        }
        for (int i = 0; i < 40; i++)
        {
            EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, i >= slots ? -2 : i % 3 == 2 ? -1 : 70);
            EnbItemsTestWorld.Set(&world.Cargo(i)->StackCount, i + 1);
        }
    }

    // A model of parts keeps no level of its own.
    private static int LevelOf(EnbRenderObjClass robj)
    {
        if (robj.GetNumSubObjects() == 0) return robj.GetStaticSortLevel();
        var part = robj.GetSubObject(0)!;
        int level = part.GetStaticSortLevel();
        part.ReleaseRef();
        return level;
    }

    private static void StepIn(EnbInterfaceWindow window)
    {
        var sort = new EnbLocalInterfaceSort(window);
        window.Step();
        sort.Close();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItShowsTheSlotsOfItsList() => With((rig, world, view) =>
    {
        Fill(world, 8);
        var window = new Window(world);
        Assert.Equal((0, 0, -1, -1, (byte)8, 1), (window.FirstA8, window.VisibleAC, window.SortB0, window.SelectedB4, window.FlagsB8, window.Count3C));
        window.LoadModel();
        Assert.Empty(rig.Said);
        Assert.Equal((12, 12, 0), (window.GadgetCount, window.VisibleAC, window.FirstA8));
        Assert.All(window.Slots, slot => Assert.Equal(-1, slot));
        Assert.Equal((-1, 12), (window.GetGadget(3)!.Sort0C, window.Gadgets64.Count));
        Assert.IsType<EnbInventoryRender>(window.GetGadget(0)!.Render64);
        Assert.Equal(1, ((EnbInventoryRender)window.GetGadget(0)!.Render64!).RefCount);
        Assert.IsType<EnbItemExaminationWindow>(window.Info9C);
        Assert.True(window.OnAction(3));

        // Already when it comes into a view, before it opens.
        window.SetView(view, false);
        Assert.Equal((false, 8, 7), (window.Open7C, window.Data98!.GetSlotCount(), window.Slots[7]));
        // In a view it reads its list; a slot behind the last one is hidden and off, an empty one is there.
        window.SetView(view, true);
        Assert.Equal((true, 8), (window.Open7C, window.Data98!.GetSlotCount()));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, -1, -1, -1, -1], window.Slots);
        Assert.Equal("xxxxxxxx----", window.Hidden);
        Assert.Equal(["SAa_0", "SBb_0", "SCc_0", "SDd_0", "SEe_0", "SFf_0", "SGg_0", "SHh_0", "SI-_0", "SJ-_0", "SK-_0", "SL-_0"], window.Names);
        Assert.Equal("4", Rig.TextOf(((EnbInventoryRender)window.GetGadget(3)!.Render64!).Count30!));
        // The icon stands on the slots of this window alone.
        var fresh = rig.Assets.CreateRenderObj("TSI04A")!;
        var freshPart = fresh.GetSubObjectByName("TSI04A.C00")!;
        Assert.NotSame(EnbRenderObjFunctions.GetTexture(freshPart, 0), EnbRenderObjFunctions.GetTexture(window.GetGadget(0)!.Object30, 0));
        freshPart.ReleaseRef();
        fresh.ReleaseRef();
        Assert.Empty(rig.Said);

        // A window that shows its empty places.
        window.HideEmpty(false);
        window.Data98.Refresh();
        Assert.Equal("xxxxxxxx----", window.Hidden); // what is hidden already stays so
        window.HideEmpty(true);
        Assert.False(window.GetGadget(8)!.IsEnabled());
        // The event of a slot's gadget is its place, from 1 on.
        var pressed = new EnbInputEvent { Key = (ushort)window.GetGadget(4)!.GetNumber() };
        Assert.True(view.Dispatcher04.Dispatch(in pressed));
        Assert.Equal(5, window.Action);
        // Only some of them are used.
        window.UseOnly(5);
        window.Data98.Refresh();
        Assert.Equal(("xxxxx-------", -1), (window.Hidden, window.Slots[5]));
        window.UseOnly(12);
        window.Data98.Refresh();
        Assert.Equal("xxxxxxxx----", window.Hidden);

        // Contents that change, and slots that come: once each, by its step, open and closed.
        world.Known();
        (window.ContentsNew, window.SlotsNew) = (0, 0);
        StepIn(window);
        Assert.Equal((0, 0), (window.ContentsNew, window.SlotsNew));
        EnbItemsTestWorld.Set(&world.Cargo(3)->StackCount, 21);
        StepIn(window);
        Assert.False(window.Anew);
        Assert.Equal((1, 0, "21"), (window.ContentsNew, window.SlotsNew, Rig.TextOf(((EnbInventoryRender)window.GetGadget(3)!.Render64!).Count30!)));
        world.Known();
        EnbItemsTestWorld.Set(&world.Cargo(8)->ItemTemplateID, 70);
        window.StepClosed();
        Assert.Equal((1, 1, "xxxxxxxxx---"), (window.ContentsNew, window.SlotsNew, window.Hidden));
        world.Known();

        // The event of another list is not for it; one of no kind is nothing.
        var other = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        other.Step();
        Assert.Equal((1, 1), (window.ContentsNew, window.SlotsNew));
        other.ReleaseRef();

        // What came while it was closed is there when it opens, without a step.
        window.Close();
        EnbItemsTestWorld.Set(&world.Cargo(9)->ItemTemplateID, 70);
        window.Open();
        Assert.Equal((10, "xxxxxxxxxx--"), (window.Data98.GetSlotCount(), window.Hidden));

        // No slots any more, and made again.
        window.Close();
        Assert.False(window.Open7C);
        window.Forget();
        Assert.Equal((0, 0, 12), (window.GadgetCount, window.Gadgets64.Count, window.VisibleAC));
        Assert.True(window.AddSlots(window.Model!, "TSI04A.C%02d", 2));
        Assert.Equal((2, 2), (window.GadgetCount, window.VisibleAC));
        Assert.Equal([0, 1], window.Slots);
        // One slot on an object, with its own choice of the list.
        var part = window.Model!.GetSubObjectByName("TSI04A.C05")!;
        Assert.Equal(6, window.AddSlot(part, 6)!.GetSlot());
        part.ReleaseRef();
        Assert.Empty(rig.Said);

        // Without sense.
        Assert.False(window.AddSlots(window.Model, "TSI04A.X%02d", 2));
        Assert.Null(window.AddSlot(null, null));
        window.Back(null);
        Assert.Equal([$"{0x2F9}", $"{0x2BD}", $"{0x336}"], rig.Said);
        rig.Said.Clear();
        int gadgets = window.Gadgets64.Count;
        window.Back(null);
        Assert.Equal(gadgets, window.Gadgets64.Count);
        rig.Said.Clear();
        window.Back(window.Model);
        Assert.Equal(gadgets + 1, window.Gadgets64.Count);
        // It lets go of its light.
        var light = window.SelectedA4!;
        light.AddRef();
        window.SetView(null, false);
        window.Release();
        Assert.Equal(1, light.RefCount);
        light.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowCanShowItsEmptyPlaces() => With((rig, world, view) =>
    {
        Fill(world, 8);
        var window = new Window(world);
        window.HideEmpty(false);
        window.LoadModel();
        window.SetView(view, true);
        Assert.Equal("xxxxxxxxoooo", window.Hidden);
        window.SetView(null, false);
        window.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void MoreSlotsThanTheWindowHasAreShownByNotches() => With((rig, world, view) =>
    {
        Fill(world, 30);
        var window = new Window(world);
        window.LoadModel();
        window.SetView(view, true);
        Assert.Equal((30, 11), (window.Data98!.GetSlotCount(), window.Slots[^1]));
        Assert.False(window.SetPageByNotch(0, 3));
        Assert.True(window.SetPageByNotch(1, 3));
        Assert.Equal((3, 3, 14), (window.FirstA8, window.Slots[0], window.Slots[^1]));
        Assert.False(window.SetPageByNotch(1, 3));
        Assert.True(window.SetPageByNotch(6, 3));
        Assert.Equal((18, 29), (window.Slots[0], window.Slots[^1]));
        Assert.Equal("xxxxxxxxxxxx", window.Hidden);
        // As in retail one more than there is, when the notches come out even.
        Assert.True(window.SetPageByNotch(99, 3));
        Assert.Equal((21, 21, 29, -1), (window.FirstA8, window.Slots[0], window.Slots[8], window.Slots[9]));
        Assert.True(window.SetPageByNotch(0, 3));
        Assert.Equal(0, window.FirstA8);
        // 29 fill the last notch but one place.
        EnbItemsTestWorld.Set(&world.Cargo(29)->ItemTemplateID, -2);
        window.Data98.Refresh();
        Assert.True(window.SetPageByNotch(99, 3));
        Assert.Equal((18, 28, -1), (window.FirstA8, window.Slots[10], window.Slots[11]));
        EnbItemsTestWorld.Set(&world.Cargo(29)->ItemTemplateID, -1);
        window.Data98.Refresh();
        // New slots on the window: from the first one on.
        window.SetPageByNotch(1, 3);
        window.Close();
        window.Forget();
        Assert.Equal(3, window.FirstA8);
        Assert.True(window.AddSlots(window.Model!, "TSI04A.C%02d", 12));
        Assert.Equal((0, 0), (window.FirstA8, window.Slots[0]));
        window.Open();
        // Other slots: from the first one on again.
        window.SetPageByNotch(2, 3);
        world.Known();
        EnbItemsTestWorld.Set(&world.Cargo(30)->ItemTemplateID, 70);
        StepIn(window);
        Assert.Equal((0, 0), (window.FirstA8, window.Slots[0]));
        Assert.Empty(rig.Said);

        Assert.False(window.SetPageByNotch(1, 0) || window.SetPageByNotch(1, 5));
        Assert.Equal([$"{0x1C4}", $"{0x1C5}"], rig.Said);
        rig.Said.Clear();
        // As in retail: all are on the window, and yet another notch is asked for.
        Fill(world, 9);
        window.Data98.Refresh();
        Assert.False(window.SetPageByNotch(1, 3));
        Assert.Equal((-1, 0), (window.FirstA8, window.Slots[0]));
        Assert.True(window.SetPageByNotch(0, 12) || window.FirstA8 == -1);
        window.Data98.Refresh();
        Assert.Equal(0, window.FirstA8);
        window.SetView(null, false);
        window.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheChosenSlotHasALightAndOneIsExamined() => With((rig, world, view) =>
    {
        Fill(world, 30);
        var window = new Window(world);
        window.LoadModel();
        window.SetView(view, true);
        var light = window.SelectedA4!;
        Assert.Null(light.PeekScene());
        light.SetHidden(true);
        // Whatever layer is the current one, the light goes into the window's.
        var layers = view.GetSortList()!;
        object other = new();
        layers.PushInterface(other);
        layers.SetCurrentInterface(other);
        window.Choose(4);
        Assert.Same(other, layers.Current!.Interface);
        Assert.Same(window, layers.RenderObjMap.Find(light)!.Value!.Interface);
        layers.PopInterface(other);
        layers.SetCurrentInterface(null);
        var slot = window.GetGadget(4)!;
        Assert.Equal(LevelOf(slot.Object30!) - 3, LevelOf(light));
        Assert.NotNull(light.PeekScene());
        var at = slot.GetTransform();
        Assert.Equal((at.M14, at.M24, -1f, at.M11, at.M22, false), (light.Transform.M14, light.Transform.M24, light.Transform.M34, light.Transform.M11, light.Transform.M22, light.IsHidden()));
        Assert.True(at.M14 != 0f || at.M24 != 0f);
        // It goes with the slot, and away when that is not on the window; a slot that is not there has none.
        window.SetPageByNotch(1, 3);
        Assert.Equal(window.GetGadget(1)!.GetTransform().M14, light.Transform.M14);
        window.SetPageByNotch(2, 3);
        Assert.Null(light.PeekScene());
        window.SetPageByNotch(0, 3);
        Assert.NotNull(light.PeekScene());
        window.Choose(12);
        Assert.Null(light.PeekScene());
        window.Choose(99);
        Assert.Null(light.PeekScene());
        window.Choose(4);

        // The right button let go examines it, and the server is told; nothing else does.
        var listener = (IEnbSlotListener)window;
        var up = new EnbInputEvent { Key = 2, Flags = 0x1000 };
        var down = new EnbInputEvent { Key = 2 };
        listener.OnSlotEvent(slot, ref up, 4);
        listener.OnSlotEvent(slot, ref down, 0x10);
        window.MayExamine = false;
        listener.OnSlotEvent(slot, ref up, 0x40);
        Assert.Equal((false, 0), (window.Info9C!.Open7C, world.Triggers.Count));
        window.MayExamine = true;
        listener.OnSlotEvent(slot, ref up, 0x40);
        Assert.Empty(rig.Said);
        Assert.Equal((true, 4), (window.Info9C.Open7C, window.Info9C.SlotAC));
        Assert.Same(view, window.Info9C.View48);
        // Beside the mouse, which is in the corner of the screen.
        Assert.True(window.Info9C.GetMiddle() is { X: < -10f, Y: > 10f }, window.Info9C.GetMiddle().ToString());
        Assert.Equal([0xE], world.Triggers);

        // Pressed for a drag, too: all of it ends when the window closes.
        window.DragA0!.Begin(4, 1, false);
        window.Close();
        Assert.Equal((false, EnbMouseDrag.Inactive, -1), (window.Info9C.Open7C, window.DragA0.State10, window.SelectedB4));
        Assert.Null(light.PeekScene());
        // The examination does not go along into another view.
        window.Open();
        listener.OnSlotEvent(slot, ref up, 0x40);
        Assert.True(window.Info9C.Open7C);
        var second = new View { Client4C = world };
        second.InitializeClientViewRenderResources();
        rig.Said.Clear();
        window.SetView(second, false);
        Assert.Equal((false, null, false), (window.Info9C.Open7C, window.Info9C.View48, window.Open7C));
        window.SetView(null, false);
        window.Release();
        second.ReleaseClientViewRenderResources();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsShortcutsGoIntoTheBarOfTheMainView() => With((rig, world, view) =>
    {
        Fill(world, 8);
        List<string> log = [];
        world.MakeShortcuts = section => new Shortcuts(section, log);
        var other = new View { Client4C = world };
        other.InitializeClientViewRenderResources();
        rig.Said.Clear();
        world.MainView = view;
        var window = new Window(world);
        window.LoadModel();
        window.MakeBar();
        var made = window.Shortcuts84;
        Assert.Equal("TEST_CARGO", ((Shortcuts)made!).Section);
        window.MakeBar();
        Assert.Equal([$"{0xAC}"], rig.Said);
        Assert.Same(made, window.Shortcuts84);
        rig.Said.Clear();
        window.SetView(other, true);
        Assert.Equal(["out"], log);
        window.SetView(view, false);
        Assert.Equal(["out", "out", "no bar"], log);
        var bar = new Window(world);
        world.Bar = bar;
        window.SetView(null, false);
        window.SetView(view, false);
        Assert.Equal(["out", "out", "no bar", "out", "out", "bar"], log);
        // The same view once more: only opened.
        window.SetView(view, true);
        Assert.Equal((6, true), (log.Count, window.Open7C));
        window.SetView(null, false);
        Assert.Equal((7, "out"), (log.Count, log[^1]));
        window.Release();
        Assert.Equal((8, "destroyed"), (log.Count, log[^1]));
        Assert.Empty(rig.Said);
        // One that was never loaded can go too. An open window gets no shortcuts without a word.
        world.Bar = null;
        bar.LoadModel();
        bar.SetView(view, true);
        bar.MakeBar();
        Assert.Equal([$"{0xAD}"], rig.Said);
        rig.Said.Clear();
        bar.SetView(null, false);
        bar.Release();
        new Window(world).Release();
        other.ReleaseClientViewRenderResources();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EachKindOfWindowDrawsItsSlotsInItsOwnWay() => With((rig, world, view) =>
    {
        Fill(world, 8);
        string Made(int where, EnbInventoryWindowKind kind)
        {
            var window = new Window(world, kind);
            window.Load();
            rig.Said.Clear();
            var render = EnbSlotRenders.Make(where, window, null);
            string name = render?.GetType().Name ?? "-";
            Assert.Equal(render is null ? [$"{0x1FC}"] : [], rig.Said);
            Assert.True(render is null || render.Data08 == window.Data98);
            render?.ReleaseRef();
            rig.Said.Clear();
            window.Release();
            return name;
        }

        const string plain = nameof(EnbInventoryRender), lab = nameof(EnbManufacturingSlotRender);
        for (var kind = EnbInventoryWindowKind.ShipCargo; kind <= EnbInventoryWindowKind.RewardSlot; kind++)
        {
            string drawn = kind is EnbInventoryWindowKind.ManufactureDisplay or EnbInventoryWindowKind.ManufactureSlot ? lab : plain;
            Assert.Equal(kind == EnbInventoryWindowKind.VendorTrade ? nameof(EnbInventoryTradeRender) : drawn, Made(EnbSlotRenders.InWindow, kind));
            Assert.Equal(drawn, Made(EnbSlotRenders.Dragged, kind));
            Assert.Equal((int)kind switch { 0 or 10 => nameof(EnbInventoryTotalRender), 1 or 11 => nameof(EnbInventoryActionRender), _ => "-" }, Made(EnbSlotRenders.InShortcutBar, kind));
        }
        Assert.Equal("-", Made(3, EnbInventoryWindowKind.ShipCargo));
        Assert.Null(EnbSlotRenders.Make(EnbSlotRenders.InWindow, null, null));
        Assert.Equal([$"{0x1C0}"], rig.Said);
        rig.Said.Clear();

        // A mesh that is part of nothing has no place for what draws it.
        var hold = new Window(world);
        hold.Load();
        var alone = rig.Assets.CreateRenderObj("inv_blank01")!;
        rig.Said.Clear();
        Assert.Null(EnbSlotRenders.Make(EnbSlotRenders.InWindow, hold, alone));
        Assert.Equal([$"{0x83}"], rig.Said);
        rig.Said.Clear();
        Assert.Equal(1, alone.RefCount);
        alone.ReleaseRef();
        hold.Release();

        // A window that shows neither items nor skills: nothing draws them (0x1FC, then the drag without one, 0x40).
        var nothing = new Window(world, EnbInventoryWindowKind.None);
        nothing.Load();
        Assert.Equal([$"{0x1FC}", $"{0x40}"], rig.Said);
        rig.Said.Clear();
        Assert.Null(nothing.AddSlot(view.Scene24 is null ? null : nothing.SelectedA4, null));
        Assert.Equal([$"{0x1FC}", $"{0x2C0}"], rig.Said);
        rig.Said.Clear();
        nothing.Release();

        // A window of skills: they are drawn alike everywhere; its list is not read anew when it opens.
        var skills = new Window(world, EnbInventoryWindowKind.None, true);
        skills.Load();
        Assert.IsType<EnbSkillInfoWindow>(skills.Info9C);
        Assert.Empty(rig.Said);
        foreach (int where in (int[])[EnbSlotRenders.InWindow, EnbSlotRenders.InShortcutBar, EnbSlotRenders.Dragged])
        {
            var drawn = Assert.IsType<EnbSkillRender>(EnbSlotRenders.Make(where, skills, null));
            Assert.Same(skills.Data98, drawn.Data08);
            drawn.ReleaseRef();
        }
        Assert.Null(EnbSlotRenders.Make(3, skills, null));
        Assert.Equal([$"{0x1FC}"], rig.Said);
        rig.Said.Clear();
        skills.SetView(view, false);
        skills.SlotsNew = 0;
        skills.SetView(view, true);
        Assert.Equal((true, 0), (skills.Open7C, skills.SlotsNew));
        skills.SetView(null, false);
        skills.Release();
        Assert.Empty(rig.Said);

        Assert.Equal(("a07b", "a7", "a07", "a", "x-12%"), (EnbSlotRenders.PartName("a%02db", 7), EnbSlotRenders.PartName("a%d", 7), EnbSlotRenders.PartName("a%02d", 7), EnbSlotRenders.PartName("a", 7), EnbSlotRenders.PartName("x-%d%", 12)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsLeaveNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, view) =>
    {
        Fill(world, 30);
        void Round(int i)
        {
            var window = new Window(world);
            window.LoadModel();
            window.SetView(view, true);
            window.Choose(i % 12);
            if (i % 2 == 0) window.Close();
            window.SetView(null, false);
            window.Release();
        }
        for (int i = 0; i < 6; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 100; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));

        var open = new Window(world);
        open.LoadModel();
        open.SetView(view, true);
        world.Known();
        StepIn(open);
        EnbAllocations.None(300, () => StepIn(open));
        // Another notch, and a number that changes.
        uint notch = 0;
        for (int i = 0; i < 4; i++) open.SetPageByNotch(notch ^= 1, 3);
        EnbAllocations.None(50, () => open.SetPageByNotch(notch ^= 1, 3));
        open.SetView(null, false);
        open.Release();
        Assert.Empty(rig.Said);
    });

    /// <summary>In play nobody takes the reports: what the client says about an item it shows costs a test for null.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AThousandReportsMakeNoGarbage() => With((rig, world, view) =>
    {
        var manager = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = null;
        try
        {
            EnbAllocations.None(1000, () =>
            {
                EnbRetailReport.ReportAssertionFailure(0x00BA94A8, 0x00BA9490, 0x10A);
                EnbRetailReport.ReportFailIfTriggered(0x00B8A4E8, 0x00B8A4F4, 0x95);
            });
        }
        finally { EnbRetailReport.DiagnosticManager = manager; }
        Assert.Empty(rig.Said);
    });
}
