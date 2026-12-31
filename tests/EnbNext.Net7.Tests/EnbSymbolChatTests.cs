using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>Who is ignored (ui_playeropt.cpp) and the menu of the signs (ui_symbolchat.cpp), with their installed models and texts. The chat makes the first (its own menu, <see cref="EnbChatPanel.MakePage"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSymbolChatTests
{
    /// <summary>The buttons of the mouse as the keyboard tells them.</summary>
    internal sealed class Buttons : EnbKeyboardHandler
    {
        public int Down;
        public override bool Query(int key, int withModifiers) => key == Down;
    }

    /// <summary>A list of names as a packet has it.</summary>
    internal ref struct Names
    {
        public EnbHeapVector<EnbHeapString> List;

        public Names(params string[] names)
        {
            List.Construct();
            foreach (var name in names)
            {
                EnbHeapString text = default;
                text.Construct();
                text.AssignManaged(name);
                List.Append(&text);
            }
        }

        public void Dispose() => List.Destruct(&Free);
        private static void Free(EnbHeapString* text) => text->Destruct();
    }

    internal static void With(string name, Action<nint> to)
    {
        EnbHeapString text = default;
        text.Construct();
        text.AssignManaged(name);
        to((nint)(&text));
        text.Destruct();
    }

    internal static void PutMouseOn(EnbGadget? gadget)
    {
        var box = gadget is null ? new EnbAABoxClass { Center = new(-319f, 239f, 0f) } : ((EnbRenderObjectGadget)gadget).Object30!.GetBoundingBox();
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
    }

    /// <summary>The player opens it from the chat's menu.</summary>
    private static EnbIgnoredWindow OpenIgnored(Stage s)
    {
        s.Panel.Real = true;
        s.Choose(0, "Ignore List");
        return Assert.IsType<EnbIgnoredWindow>(s.Panel.PageF8);
    }

    private static string[] Rows(EnbNamesPanel window)
    {
        var rows = new string[7];
        for (int i = 0; i < 7; i++) rows[i] = Rig.TextOf(window.RowTexts[i]!) + (window.RowGadgets[i]!.IsEnabled() ? "" : "-");
        return rows;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_ignored_are_a_sorted_list() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Client.Asked.Clear();
        var window = OpenIgnored(s);
        IEnbServerIgnored ignored = window;
        Assert.Same(ignored, ((IEnbServerChat)s.Panel).IgnoredD8);
        Assert.Empty(rig.Said); // every part, text, tooltip and bone is in tsi27a, fa_tsi27a.ini and the texts
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal(["23 -|-|"], s.Client.Asked);
        Assert.True(window.Open7C);
        foreach (var button in window.ButtonsCC) Assert.NotNull(button);
        foreach (var row in window.RowGadgets) Assert.Equal(0x400u, row!.Flags2C & 0x400);
        Assert.Equal((true, true, false, true), (window.ButtonsCC[0]!.IsEnabled(), window.ButtonsCC[1]!.IsEnabled(), window.ButtonsCC[2]!.IsEnabled(), window.ButtonsCC[3]!.IsEnabled()));
        Assert.Equal((0, 0, -1), (window.Entries, window.FirstA4, window.SelectedA8));
        Assert.All(Rows(window), static row => Assert.Equal("", row.Trim())); // all of them can be pressed (retail)

        using (var names = new Names("Dax", "bob", "Ann", "Zoe", "Dax2", "Cid", "Eva", "Fay", "Gus")) ignored.ShowList(&names.List);
        Assert.Equal(["Ann", "Cid", "Dax", "Dax2", "Eva", "Fay", "Gus"], Rows(window)); // the capitals first
        Assert.Equal((9, 9f, 7f, 2f), (window.Entries, window.SliderA0!.Count_C0, window.SliderA0.Seen_C8, window.SliderA0.Largest_C4));
        window.SliderA0.SetValue(1f, false);
        s.Frame();
        Assert.Equal(["Ann", "Cid", "Dax", "Dax2", "Eva", "Fay", "Gus"], Rows(window)); // the panel does not step its page: the view does
        Step(window);
        Assert.Equal(["Cid", "Dax", "Dax2", "Eva", "Fay", "Gus", "Zoe"], Rows(window));

        window.RowTexts[0]!.SetTextWidgetText("mine\0"u8, 0);
        Step(window);
        Assert.Equal("mine", Rows(window)[0]); // the rows are only written anew when they change
        window.RowTexts[0]!.SetTextWidgetText("Cid\0"u8, 0);

        // A press on a row chooses it, wherever the slider goes after that.
        s.Sounds.Clear();
        Assert.True(window.OnAction(6 + 1));
        Assert.Equal((2, true, "fontclick.wav"), (window.SelectedA8, window.ButtonsCC[2]!.IsEnabled(), string.Join(" ", s.Sounds)));
        PutMouseOn(null);
        Step(window);
        Assert.Equal([false, true, false, false, false, false, false], Lit(window));
        window.SliderA0.SetValue(2f, false);
        PutMouseOn(window.RowGadgets[4]);
        Step(window);
        Assert.Equal([true, false, false, false, true, false, false], Lit(window));
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        Assert.True(window.OnAction(3));
        Assert.Equal(["11 @Dax -|-|"], s.Client.Asked);
        Assert.Equal(["Roll_Select02b.wav"], s.Sounds);

        // What the server says comes into the list, and nobody is chosen any more.
        With("Dax", name => ignored.Remove((EnbHeapString*)name));
        Assert.Equal((8, -1, false), (window.Entries, window.SelectedA8, window.ButtonsCC[2]!.IsEnabled()));
        Assert.Equal(["Cid", "Dax2", "Eva", "Fay", "Gus", "Zoe", "bob"], Rows(window)); // the slider stays as near as it can
        With("dax2", name => ignored.Remove((EnbHeapString*)name)); // to the letter
        Assert.Equal(8, window.Entries);
        With("Abe", name => ignored.Add((EnbHeapString*)name));
        With("Abe", name => ignored.Add((EnbHeapString*)name));
        Assert.Equal((10, "Abe", "Abe", "Ann"), (window.Entries, window.Entry(0)->ToString(), window.Entry(1)->ToString(), window.Entry(2)->ToString()));
        With("Abe", name => ignored.Remove((EnbHeapString*)name));
        Assert.Equal((9, "Abe", "Ann"), (window.Entries, window.Entry(0)->ToString(), window.Entry(1)->ToString())); // one of both

        // A short list: the empty rows can be pressed, and nothing comes of it.
        using (var names = new Names("Ann", "Dax")) ignored.ShowList(&names.List);
        Assert.Equal(["Ann", "Dax", "", "", "", "", ""], Rows(window).Select(static row => row.Trim()));
        Assert.False(window.ButtonsCC[2]!.IsEnabled());
        Assert.True(window.OnAction(6 + 2));
        Assert.Equal((-1, false), (window.SelectedA8, window.ButtonsCC[2]!.IsEnabled()));
        Assert.Empty(rig.Said);
        s.Client.Asked.Clear();
        window.OnAction(3); // nobody
        Assert.Equal(["395"], rig.Said);
        Assert.Empty(s.Client.Asked);
        window.OnAction(6 + 1);
        window.OnAction(3);
        Assert.Equal(["11 @Dax -|-|"], s.Client.Asked);
        rig.Said.Clear();
        With("Dax", name => ignored.Remove((EnbHeapString*)name));
        Assert.Equal(["Ann", "-"], [Rows(window)[0], Rows(window)[1].Trim()]);

        // Shut, it is empty; the chat takes it away in its next frame.
        Assert.False(window.OnAction(5));
        Assert.False(window.OnAction(13));
        Assert.True(window.OnAction(1));
        Assert.Equal((false, 0), (window.Open7C, window.Entries));
        s.Frame();
        Assert.Equal((null, 0), (s.Panel.PageF8, window.Count3C));
        Assert.Empty(rig.Said);
    });

    private static bool[] Lit(EnbNamesPanel window)
    {
        var lit = new bool[7];
        for (int i = 0; i < 7; i++) lit[i] = window.RowTexts[i]!.Field44C != 0;
        return lit;
    }

    // As the view steps it: the sort list on its layer.
    internal static void Step(EnbInterfaceWindow window)
    {
        var sort = new EnbLocalInterfaceSort(window);
        window.Step();
        sort.Close();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void One_more_is_typed_or_is_the_target() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var window = OpenIgnored(s);
        var entry = window.EntryAC!;
        Assert.Equal((false, true, "Ignore Player"), (entry.Open7C, entry.AsNameCD, Rig.TextOf(EnbAttachedTexts.Instance!.Get("TITLE01\0"u8, entry.Mesh84.Model1C))));
        s.Client.Asked.Clear();
        void Type(string name)
        {
            Assert.True(window.OnAction(2));
            Assert.True(entry.Open7C);
            Step(window);
            Assert.True(entry.Open7C); // as long as nothing is said
            entry.SetText(Encoding.ASCII.GetBytes(name + "\0"));
        }
        Type("Dax");
        entry.OnAction(3);
        Step(window);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 3; i++)
        {
            Type("Dax");
            entry.OnAction(3);
            Step(window);
        }
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        s.Client.Asked.Clear();
        Type("megan");
        Step(entry); // written as a name
        Assert.True(entry.OnAction(3));
        Step(window);
        Assert.False(entry.Open7C);
        Assert.Equal(["10 @Megan -|-|"], s.Client.Asked);
        Type("Dax");
        entry.OnAction(1); // no
        Step(window);
        Type("");
        entry.OnAction(3);
        Step(window);
        Assert.Equal((false, 1), (entry.Open7C, s.Client.Asked.Count));

        // The target: only a player, and only in space.
        s.Client.Asked.Clear();
        s.Add(9, 1);
        var other = s.Add(20, 1);
        var thing = s.Add(30, 2);
        SetName(other, "Rem");
        void See(EnbClientGameObject? target, bool can)
        {
            s.Cockpit.ShownTarget = target;
            Step(window);
            Assert.Equal(can, window.ButtonsCC[3]!.IsEnabled());
            Assert.True(window.OnAction(4));
        }
        See(null, false);
        See(thing, false);
        Assert.Empty(s.Client.Asked);
        See(other, true);
        Assert.Equal(["10 @Rem -|-|"], s.Client.Asked);
        s.Dock(true);
        See(other, false);
        s.Dock(false);
        Assert.Single(s.Client.Asked);
        s.Cockpit.ShownTarget = null;
        rig.Said.Clear();

        // The chat goes into another view with its line open: that is shut.
        window.OnAction(2);
        window.SetView(null, false);
        Assert.Equal((false, false, null, null), (window.Open7C, entry.Open7C, window.View48, entry.View48));
        window.SetView(s.View, true);
        Assert.Equal((true, false, s.View), (window.Open7C, entry.Open7C, entry.View48));
        window.SetView(s.View, true);
        Assert.Empty(rig.Said);
    });

    internal static void SetName(EnbClientGameObject obj, string name)
    {
        var tree = (EnbShipAuxData*)obj.AuxDataTree;
        fixed (byte* text = Encoding.ASCII.GetBytes(name + "\0"))
        {
            EnbRuntimeHeap.Free(tree->Owner.Value);
            tree->Owner.Value = EnbRuntimeHeap.StrDup(text);
        }
        tree->Owner.Property.State = 1;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_the_ignored_leave_nothing_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Panel.Real = true;
        s.Choose(0, "Ignore List");
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var window = (EnbIgnoredWindow)s.Panel.PageF8!;
        IEnbServerIgnored ignored = window;
        using (var names = new Names("Dax", "bob", "Ann", "Zoe", "Dax2", "Cid", "Eva", "Fay", "Gus")) ignored.ShowList(&names.List);
        window.OnAction(7);
        for (int i = 0; i < 20; i++) Step(window);
        EnbAllocations.None(300, () => Step(window));
        // A name that comes and one that goes: nothing on the managed heap, and the same blocks.
        void Change() => With("Dax3", name =>
        {
            ignored.Add((EnbHeapString*)name);
            Step(window);
            ignored.Remove((EnbHeapString*)name);
            Step(window);
        });
        for (int i = 0; i < 20; i++) Change();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbHeapString one = default;
        one.Construct();
        one.AssignManaged("Dax3");
        var text = &one;
        EnbAllocations.None(100, () =>
        {
            ignored.Add(text);
            Step(window);
            ignored.Remove(text);
            Step(window);
        });
        one.Destruct();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (uint, int, int, int, int, int) before = default;
        long made = 0;
        for (int i = 0; i < 130; i++)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            window = OpenIgnored(s);
            made = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.True(window.Open7C);
            using (var names = new Names("Dax", "bob")) ((IEnbServerIgnored)window).ShowList(&names.List);
            Assert.Equal(2, window.Entries);
            window.OnAction(6);
            if (i % 3 == 0) window.OnAction(2);
            Step(window);
            if (i % 2 == 0) window.OnAction(1);
            s.Panel.ClosePage();
            Assert.Equal(0, window.Count3C);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count, EnbManagedHandles.Live,
                EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.InRange(made, 1, 300_000); // one window of the player's own click
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_signs_are_those_of_the_file() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var keys = new Buttons();
        EnbInputHandlers.Keyboard = keys;
        var menu = new EnbSymbolChatMenu(s.Client);
        menu.SetView(s.View, false);
        Assert.Equal((0, 1, -1), (menu.Count, menu.Gadgets64.Count, menu.Back98.Sort0C)); // its back takes the mouse from what lies behind it
        menu.Fill();
        // symbolchatdef.ini as it is installed.
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(rig.Files, "symbolchatdef.ini"));
        List<(string Text, string Asset, bool Context)> signs = [];
        foreach (var part in new[] { "GENERIC", "TEAM", "CONTEXT" })
            for (int i = 0; ini.FindSection(Encoding.ASCII.GetBytes($"{part}_INFO_{i}")) is { } section; i++)
                signs.Add((Value(section, "SymbolString"), Value(section, "SymbolAsset"), part == "CONTEXT"));
        Assert.True(signs.Count > 5 && signs.Any(static x => x.Context) && signs.Any(static x => !x.Context));
        Assert.Equal((signs.Count, signs.Count + 1), (menu.Count, menu.Gadgets64.Count));
        Assert.Equal(signs.Select(static x => x.Text), Enumerable.Range(0, menu.Count).Select(i => Rig.TextOf(menu.GetText(i))));
        foreach (var sign in signs)
        {
            var model = rig.Assets.CreateRenderObj(sign.Asset);
            Assert.NotNull(model); // what the group shows
            model.ReleaseRef();
        }

        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        s.Sounds.Clear();
        menu.Open();
        Assert.Equal((true, "fontclick.wav"), (menu.Open7C, string.Join(" ", s.Sounds)));
        var middle = menu.Window88.GetMiddle();
        Assert.InRange(Math.Abs(middle.X) + Math.Abs(middle.Y), 0f, 1f);
        menu.Fill(); // not while it is open
        Assert.True(menu.Open7C && menu.GetGadget(0).IsEnabled());

        // The parts stand below each other, each sign in its own row.
        float below = float.MaxValue;
        for (int i = 0; i < menu.Count; i++)
        {
            float y = menu.GetText(i).GetBoundingBox().Center.Y;
            Assert.True(y < below, i + " " + y);
            below = y;
        }

        // A press on a sign goes to the sign, not to what lies behind it.
        Span<byte> asset = stackalloc byte[0x40];
        bool context = false;
        for (int i = 0; i < menu.Count; i++)
        {
            ((EnbDynamicObjectGadget)menu.GetGadget(i)).Dynamic64!.GetBox30(out var box);
            float x = (box.Center.X + 320f) / 640f, y = (240f - box.Center.Y) / 480f;
            Assert.Same(menu.GetGadget(i), FirstUnder(s.View, x, y));
            Assert.True(Press(s.View, menu.GetGadget(i)));
            context = !signs[i].Context;
            Assert.Equal(i + 1, menu.TakeChosen(asset, ref context));
            Assert.Equal((signs[i].Asset, signs[i].Context), (Encoding.ASCII.GetString(asset[..asset.IndexOf((byte)0)]), context));
        }
        asset[0] = 77;
        Assert.Equal((0, 77), (menu.TakeChosen(asset, ref context), asset[0]));
        Assert.False(menu.OnAction(0));
        menu.OnAction(1);
        Assert.Equal((1, 3, 0), (menu.TakeChosen(asset[..4], ref context), asset.IndexOf((byte)0), menu.TakeChosen(asset, ref context)));

        menu.OnAction(1); // a name that is as long as the room for it
        Assert.Equal((1, signs[0].Asset.Length - 1), (menu.TakeChosen(asset[..signs[0].Asset.Length], ref context), asset.IndexOf((byte)0)));

        // It goes with a press beside it, with either button, and what was chosen is forgotten.
        foreach (int button in new[] { 1, 2 })
        {
            menu.Open();
            menu.OnAction(2);
            keys.Down = button;
            Step(menu);
            Assert.True(menu.Open7C); // the mouse is on it
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.01f, 0.01f);
            keys.Down = 0;
            Step(menu);
            Assert.True(menu.Open7C);
            keys.Down = button;
            Step(menu);
            Assert.Equal((false, 0), (menu.Open7C, menu.TakeChosen(asset, ref context)));
            keys.Down = 0;
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.5f, 0.5f);
        }
        menu.Open();
        menu.OnAction(3);
        menu.SetView(s.View, false);
        Assert.True(menu.Open7C);
        for (int i = 0; i < 10; i++) Step(menu);
        EnbAllocations.None(300, () => Step(menu));
        menu.Close();
        menu.Open();
        Assert.Equal(0, menu.TakeChosen(asset, ref context));
        menu.SetView(null, false);
        menu.Release();
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        (uint, int) before = default;
        for (int i = 0; i < 130; i++)
        {
            menu = new EnbSymbolChatMenu(s.Client);
            menu.SetView(s.View, false);
            menu.Fill();
            uint filled = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            menu.Fill(); // the signs before are gone, from the list and from the parts
            Assert.Equal((signs.Count, signs.Count + 1, filled), (menu.Count, menu.Gadgets64.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
            menu.Open();
            Assert.True(menu.Open7C);
            if (i % 2 == 0) menu.Close();
            menu.SetView(null, false);
            menu.Release();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count);
            if (i == 29) before = now;
            else if (i > 29) Assert.Equal(before, now);
        }
        Assert.Empty(rig.Said);

        // Without its file it is empty, and that is logged.
        var files = EnbClientGameObject.Files;
        EnbClientGameObject.Files = new None();
        menu = new EnbSymbolChatMenu(s.Client);
        menu.Fill();
        Assert.Equal((0, 1), (menu.Count, rig.Said.Count(static line => line.StartsWith("152"))));
        EnbClientGameObject.Files = files;
        menu.Release();
    });

    /// <summary>The menu of the signs and that of who can be answered: a press beside them closes them and goes no further, also when it is heard behind the step of the menu; Escape closes them. A menu of the chat goes with Escape too, and lets a press on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_press_beside_a_small_menu_is_for_it_alone() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var (state, keyboard) = (EnbInputHandlers.State, EnbInputHandlers.Keyboard);
        var keys = new Buttons();
        (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (new(), keys);
        try
        {
            void Queue(ushort key, ushort flags = 0)
            {
                EnbInputHandlers.GetMousePosition(out float x, out float y);
                var e = new EnbInputEvent { Key = key, Flags = flags, X = x, Y = y };
                EnbInputHandlers.PutEvent(ref e);
            }
            int Heard() => EnbGadget.RunInput(s.View.Gadgets2C!).Key;
            void At(float x, float y) => EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);

            var signs = new EnbSymbolChatMenu(s.Client);
            signs.SetView(s.View, false);
            signs.Fill();
            foreach (var name in new[] { "V", "W" }) With(name, text => s.Panel.HeardFrom((byte*)((EnbHeapString*)text)->CStr()));
            (EnbInterfaceWindow Window, Action Open, Action Step)[] menus =
                [(signs, signs.Open, () => Step(signs)), (s.Panel.Reply1E8!, () => s.Panel.OpenReplyMenu(true), () => s.Frame())];
            foreach (var (menu, open, step) in menus)
            {
                foreach (ushort button in new ushort[] { 1, 2 })
                {
                    At(0.5f, 0.5f);
                    open();
                    step();
                    Assert.True(menu.Open7C);
                    At(0.01f, 0.01f);
                    // Another key is before it in the queue: the menu's step sees the button before the press is heard.
                    Queue('Z');
                    Queue(button);
                    keys.Down = button;
                    Assert.Equal('Z', Heard());
                    step();
                    Assert.True(menu.Open7C);
                    Assert.Equal(0, Heard());
                    Assert.False(menu.Open7C);
                    step();
                    keys.Down = 0;
                    Queue(button, 0x1000);
                    Assert.Equal(0, Heard());
                    Queue(button);
                    Assert.NotEqual(0, Heard()); // its key, or the number of the gadget that took it
                    Queue(button, 0x1000);
                    Assert.NotEqual(0, Heard());
                }

                At(0.5f, 0.5f);
                open();
                Queue(0x1B);
                Queue(0x1B);
                Assert.Equal(0, Heard());
                Assert.False(menu.Open7C);
                Queue(0x1B, 0x1000);
                Assert.Equal(0, Heard());
                Queue(0x1B);
                Queue(0x1B, 0x1000);
                Assert.Equal(0x1B, Heard());
                Assert.Equal(0x1B, Heard());
            }

            At(0.01f, 0.01f);
            var box = s.Panel.MenusC0[0]!;
            box.OnAction(1);
            for (int i = 0; i < 100 && box.StateC8 != EnbComboBox.Way.Open; i++)
            {
                rig.Pass(20);
                box.Step();
            }

            Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
            Queue(1);
            Queue(1, 0x1000);
            Assert.True(Heard() != 0 && Heard() != 0);
            Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
            Queue(0x1B);
            Assert.Equal(0, Heard());
            Assert.Equal(EnbComboBox.Way.Shuts, box.StateC8);
            Queue(0x1B, 0x1000);
            Assert.Equal(0, Heard());
            for (int i = 0; i < 100 && box.StateC8 != EnbComboBox.Way.Shut; i++)
            {
                rig.Pass(20);
                box.Step();
            }

            Queue(0x1B);
            Queue(0x1B, 0x1000);
            Assert.Equal((0x1B, 0x1B), (Heard(), Heard()));
            signs.SetView(null, false);
            signs.Release();
        }
        finally { (EnbInputHandlers.State, EnbInputHandlers.Keyboard) = (state!, keyboard!); }
    });

    /// <summary>The tooltips of the gadgets in the view that the installed tooltip.ini does not have ("ToolTip [..]:.. not found!", as retail shows them).</summary>
    internal static string[] MissingTooltips(EnbUiView view)
    {
        List<string> missing = [];
        var at = new EnbGadgetIterator(view.Gadgets2C);
        for (; at.Current() is { } gadget; at.Next())
            if (gadget.Tooltip14 != null && Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.Tooltip14)) is var text && text.EndsWith("not found!") && !missing.Contains(text)) missing.Add(text);
        return [.. missing];
    }

    /// <summary>The gadget tells that it was used, and the view gives it to the window that has it.</summary>
    internal static bool Press(EnbUiView view, EnbGadget gadget)
    {
        var e = new EnbInputEvent { Key = (ushort)gadget.GetNumber() };
        return view.Dispatcher04.Dispatch(in e);
    }

    /// <summary>Who gets a press there: the first gadget of the view's list that says it is on it.</summary>
    internal static EnbGadget? FirstUnder(EnbUiView view, float x, float y)
    {
        var at = new EnbGadgetIterator(view.Gadgets2C);
        for (; at.Current() is { } gadget; at.Next())
            if (gadget.IsEnabled() && gadget.HitTest(x, y)) return gadget;
        return null;
    }

    private sealed class None : EnbNext.RetailRender.IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    private static string Value(EnbIniSection section, string entry)
    {
        return Encoding.Latin1.GetString(EnbIniClass.FindEntry(section, Encoding.ASCII.GetBytes(entry))!.Value.Value);
    }
}
