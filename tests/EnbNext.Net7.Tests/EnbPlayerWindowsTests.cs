using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The player's windows (pdaint.cpp), with the installed models of the buttons and of each window, the installed keys and the bridge.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPlayerWindowsTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbPlayerWindowsTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, mode) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name) + " " + mode);
            return mode == 0 ? new Sound() : null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private sealed class Sound : IEnbRslSound
    {
        public void SetTransform(in EnbMatrix3D transform) { }
        public void Slot6C(int value) { }
        public void Slot70() { }
        public void SlotA0(int value) { }
        public void SlotA4(int value) { }
        public void SlotAC(int value) { }
        public bool IsPlaying() => false;
        public void SlotE4(uint once) { }
        public void AddRef() { }
        public void SetPan(float pan) => s_sounds[^1] += " pan " + pan;
        public void Play(bool handle) => s_sounds[^1] += " play " + handle;
        public void Release() => s_sounds[^1] += " gone";
    }

    private const string Opens = "SR_scifielectronic40.wav 0 pan 0.5 play True gone", Shuts = "SR_scifielectronic42.wav 0 pan 0.5 play True gone";

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => name == "Camera_Bridge";
        public float GetFloat(string name) => 0f;
    }

    private sealed class Chat : IEnbChatPanel
    {
        public bool HasMenu;
        public readonly List<string> Calls = [];
        public bool ShutMenu()
        {
            if (!HasMenu) return false;
            HasMenu = false;
            Calls.Add("shut");
            return true;
        }
        public void OpenMenu(int menu) => Calls.Add("menu " + menu);
        public uint Target118 => 0;
        public float? LowerEdge138 => null;
        public void SetTarget(uint id, bool isPlayer) { }
        public void RebuildDestinations() { }
        public void NextDestination(bool back) { }
        public bool SelectLastChannel() => false;
        public bool SelectChannel(int channel) => false;
        public void SelectPlayer(byte* name) { }
        public void OpenReplyMenu(bool on) { }
    }

    private sealed class Pages(IEnbInterfaceClient client) : EnbInterfaceWindow(client, 0xD8), IEnbCharacterWindow
    {
        public int Page;
        public bool Loaded;
        public override void Load() => Loaded = true;
        public bool Shows(int page) => Page == page;
        public void ShowPage(int page) => Page = page;
    }

    private sealed class Bars : IEnbExperienceBars
    {
        public EnbClientGameObject? Object04 { get; private set; }
        public int Sets, Steps;
        public bool Gone;
        public void SetObject(EnbClientGameObject? player) => (Object04, Sets) = (player, Sets + 1);
        public void Step() => Steps++;
        public void Destroy() => Gone = true;
    }

    private sealed class Bar : IEnbSlotShortcuts
    {
        public readonly List<string> Calls = [];
        public void Destroy() => Calls.Add("gone");
        public void Attach(EnbInterfaceWindow? bar) => Calls.Add("attach");
        public void Detach() => Calls.Add("detach");
        public void AddAndSave(int slot, EnbShortcutGadget place) { }
        public void AddAndSave(int slot, EnbShortcutGadget place, EnbSkillRender like) { }
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    internal static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 30);
        EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureWeapons, 0);
        EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(world.Ship!)->FutureDevices, 0);
        var assets = new EnbReadFiles();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        world.Gadgets1278 = view.Gadgets2C;
        world.OptionsManager = EnbOptionsManager.Load(9, default, new EnbControlKeysTests.Disk());
        world.Bridge128C = new EnbClientBridge(world, new Options(), rig.Files);
        world.Bridge128C.Name0C = "t_i_bridge"; // as with a Terran (0053B7A0), but without the person
        world.Bridge128C.Mesh8!.Load("t_i_bridge", 1);
        var keys = EnbChatGadget.Keys;
        EnbControlKeysManager.Add(world, rig.Files);
        EnbChatGadget.Keys = EnbControlKeysManager.Instance;
        rig.Said.Clear();
        try { body(rig, world, view); }
        finally
        {
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = keys;
            world.PlayerWindows1284 = null;
            world.Bridge128C.Destroy();
            world.Bridge128C = null;
            world.OptionsManager.Destroy();
            assets.Dispose();
        }
    });

    internal static EnbPlayerWindows Make(EnbItemsTestWorld world, EnbUiView? view)
    {
        var windows = new EnbPlayerWindows(world);
        world.PlayerWindows1284 = windows;
        windows.Load();
        if (view is not null) windows.SetView(view, true);
        return windows;
    }

    internal static void End(EnbPlayerWindows windows)
    {
        windows.SetView(null, false);
        windows.Release();
    }

    internal static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    // Which are open, by their numbers; w: one waits.
    private static string Open(EnbPlayerWindows windows) => string.Concat(Enumerable.Range(0, 5).Where(windows.IsOpen)) + (windows.Waiting is null ? "" : "w");

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsButtonsAreInTheInstalledModelAndAllWindowsAreLoadedAtOnce() => With((rig, world, view) =>
    {
        var made = new Dictionary<string, Bar>();
        world.MakeShortcuts = section => made[section] = new Bar();
        world.MainView = view;
        Pages? character = null;
        Bars bars = new();
        world.MakeCharacter = () => character = new Pages(world);
        Pages? light = null;
        world.MakeLight = () => light = new Pages(world);
        world.MakeBars = () => bars;
        var windows = Make(world, null);
        Assert.Empty(rig.Said);
        var model = windows.Model94!;
        string[] parts = ["MAP_BUT", "CHARACTER_BUT", "SHIP_BUT", "OPTIONS_BUT"];
        for (int i = 0; i < 4; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            Assert.NotNull(part);
            Assert.Same(part, windows.GetButton(i)!.Object30);
            Assert.Equal((0x55u, 3u), (windows.GetButton(i)!.EventMask10, windows.GetButton(i)!.Looks60));
            Assert.NotEmpty(Encoding.Latin1.GetString(EnbGadget.TextOf(windows.GetButton(i)!.GetTooltip())));
            part.ReleaseRef();
        }
        // Loaded, and none open: the equipment and the hold have their part of the shortcut bar.
        Assert.Equal((15, 12, 36, true), (windows.Equipment98!.GadgetCount, windows.Cargo9C!.GadgetCount, windows.VaultA0!.GadgetCount, character!.Loaded));
        Assert.True(((Pages)windows.ConnectionB8!).Loaded);
        Assert.Equal(["PDA_CARGO", "PDA_EQUIP"], made.Keys.Order());
        Assert.Empty(made["PDA_EQUIP"].Calls);
        windows.SetView(view, true);
        Assert.Equal("", Open(windows));
        Assert.Equal(["detach", "attach"], made["PDA_EQUIP"].Calls);
        Assert.Equal(["detach", "attach"], made["PDA_CARGO"].Calls);
        Assert.All(new EnbInterfaceWindow?[] { windows.Equipment98, windows.Cargo9C, windows.VaultA0, character, windows.ConnectionB8 }, w => Assert.Same(view, w!.View48));
        world.Player = world.Ship;
        Frame(rig, view);
        Frame(rig, view);
        Assert.Equal((world.Ship, 1, 2), (bars.Object04, bars.Sets, bars.Steps));
        // The model is in the picture, and the background is behind the buttons.
        Assert.Same(view.GetScene(), model.PeekScene());
        EnbGadget? last = null;
        for (var all = new EnbGadgetIterator(view.Gadgets2C); all.Current() is { } gadget; all.Next()) if (gadget.Group08 == windows.Key) last = gadget;
        Assert.Same(model, Assert.IsType<EnbWindowBackGadget>(last).Object30);
        // The same view once more: nothing.
        windows.SetWorks(false);
        windows.SetView(view, true);
        Assert.False(windows.Open7C);
        windows.Step();
        Assert.Equal(2, bars.Steps); // closed it does nothing
        windows.SetWorks(true);
        Assert.True(windows.Open7C);
        windows.Close();
        windows.SetWorks(true); // it works already
        Assert.False(windows.Open7C);
        End(windows);
        Assert.Equal((0, 0), (character.Count3C, light!.Count3C));
        Assert.True(bars.Gone);
        Assert.Equal("gone", made["PDA_EQUIP"].Calls[^1]);
        Assert.Empty(rig.Said);
        world.Player = null;
        world.MainView = null;
    });

    /// <summary>The bridge is shown, but its model is not there: retail falls when the camera is to turn (005B8EE0 reads its list, which is none); here it says what is missing, and the window opens as without the bridge.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowOpensOverABridgeWithoutAModel() => With((rig, world, view) =>
    {
        var bridge = world.Bridge128C!;
        bridge.Mesh8!.Load(null, 0);
        bridge.Held14 = new EnbSimpleSceneClass();
        var windows = Make(world, view);
        rig.Said.Clear();
        Assert.True(windows.OnAction(3));
        Assert.Equal((1, 1), (bridge.CameraIndex18, bridge.CameraIndex1C));
        Assert.Equal([$"{0x1CE}"], rig.Said);
        Frame(rig, view);
        Assert.Equal("0", Open(windows));
        rig.Said.Clear();
        windows.Close(EnbPlayerWindows.Cargo, true);
        Assert.Equal((0, 0, "", $"{0x1CE}"), (bridge.CameraIndex18, bridge.CameraIndex1C, Open(windows), string.Join(",", rig.Said)));
        rig.Said.Clear();
        windows.Release();
        world.PlayerWindows1284 = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHoldOpensWhenTheBridgeHasTurnedAndTheOtherBesideIt() => With((rig, world, view) =>
    {
        Pages? character = null;
        world.MakeCharacter = () => character = new Pages(world);
        var chat = new Chat { HasMenu = true };
        world.ChatPanel127C = chat;
        var bridge = world.Bridge128C!;
        var windows = Make(world, view);
        world.Triggers.Clear();
        s_sounds.Clear();
        bridge.Held14 = new EnbSimpleSceneClass(); // it is shown: turning takes its time
        Assert.True(windows.OnAction(3));
        Assert.Equal(("w", true, (1, 0)), (Open(windows), windows.IsAnyOpen, (bridge.CameraIndex18, bridge.CameraIndex1C)));
        Assert.Equal([0], world.Triggers);
        Assert.Equal([Opens], s_sounds);
        Assert.Equal(["shut"], chat.Calls);
        Assert.Same(windows.Cargo9C, windows.Waiting);
        for (int i = 0; i < 3; i++) Frame(rig, view);
        Assert.Equal("w", Open(windows));
        // While it turns nothing else opens.
        Assert.False(windows.Open(EnbPlayerWindows.Map) || windows.Open(EnbPlayerWindows.Equipment));
        bridge.CameraIndex1C = 1;
        Frame(rig, view);
        Assert.Equal("0", Open(windows));
        // It is open.
        Assert.False(windows.Open(EnbPlayerWindows.Cargo));
        Assert.Equal("0", Open(windows));
        // The equipment beside it: at once, without the bridge.
        world.Triggers.Clear();
        s_sounds.Clear();
        windows.OnAction(7);
        Assert.Equal(("0w", 1), (Open(windows), bridge.CameraIndex18));
        Frame(rig, view);
        Assert.Equal("01", Open(windows));
        // The vault takes its place; only in a station.
        windows.OnAction(9);
        Assert.Equal(("01", 1), (Open(windows), s_sounds.Count));
        world.IsStationShown = true;
        windows.OnAction(9);
        Frame(rig, view);
        Assert.Equal("03", Open(windows));
        Assert.Equal([0xF, 0x10, 0x11], world.Triggers);
        Assert.Equal([Shuts, Shuts], s_sounds);
        // The key again: both close, and the bridge turns home.
        world.Triggers.Clear();
        windows.OnAction(9);
        Assert.Equal(("", (0, 1)), (Open(windows), (bridge.CameraIndex18, bridge.CameraIndex1C)));
        Assert.Equal([1, 0x12], world.Triggers);
        bridge.CameraIndex1C = 0;
        // From nothing: the hold first, then what the key is for.
        foreach (var (key, both) in new[] { (7, "01"), (9, "03") })
        {
            windows.OnAction(key);
            Assert.Equal("w", Open(windows));
            bridge.CameraIndex1C = 1;
            Frame(rig, view);
            Assert.Equal("0w", Open(windows));
            Frame(rig, view);
            Assert.Equal(both, Open(windows));
            windows.OnAction(key);
            Assert.Equal("", Open(windows));
            bridge.CameraIndex1C = 0;
        }
        // The button of the ship closes all three.
        windows.OnAction(8);
        bridge.CameraIndex1C = 1;
        Frame(rig, view);
        windows.OnAction(7);
        Frame(rig, view);
        s_sounds.Clear();
        windows.OnAction(3);
        Assert.Equal(("", 0), (Open(windows), bridge.CameraIndex18));
        Assert.Equal([Shuts], s_sounds);
        bridge.CameraIndex1C = 0;
        // Beside the hold only as long as that is open: the next time it comes alone.
        windows.OnAction(8);
        bridge.CameraIndex1C = 1;
        Frame(rig, view);
        Frame(rig, view);
        Assert.Equal("0", Open(windows));
        // Each of the two closes alone and leaves the bridge as it is; the hold takes both with it, and the bridge only when it is told so.
        foreach (int beside in new[] { EnbPlayerWindows.Equipment, EnbPlayerWindows.Vault })
        {
            windows.Open(beside);
            Frame(rig, view);
            Assert.Equal("0" + beside, Open(windows));
            windows.Close(beside, true);
            Assert.Equal(("0", 1), (Open(windows), bridge.CameraIndex18));
            windows.Open(beside);
            Frame(rig, view);
            windows.Close(EnbPlayerWindows.Cargo, false);
            Assert.Equal(("", 1), (Open(windows), bridge.CameraIndex18));
            bridge.CameraIndex18 = bridge.CameraIndex1C = 0;
            windows.Open(EnbPlayerWindows.Cargo);
            bridge.CameraIndex1C = 1;
            Frame(rig, view);
        }
        windows.CloseAll();
        bridge.CameraIndex1C = 0;
        // Another view while something is to come beside the hold: it does not come.
        windows.OnAction(7);
        windows.SetView(null, false);
        bridge.CameraIndex18 = bridge.CameraIndex1C = 1;
        windows.SetView(view, true);
        Frame(rig, view);
        Frame(rig, view);
        Assert.Equal("0", Open(windows));
        windows.CloseAll();
        bridge.Held14.ReleaseRef();
        bridge.Held14 = null;
        End(windows);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCharacterTheOptionsAndTheConnection() => With((rig, world, view) =>
    {
        Pages? character = null, light = null;
        world.MakeCharacter = () => character = new Pages(world);
        world.MakeLight = () => light = new Pages(world);
        var chat = new Chat();
        world.ChatPanel127C = chat;
        var windows = Make(world, view);
        var bridge = world.Bridge128C!; // not shown: it turns at once
        world.Triggers.Clear();
        s_sounds.Clear();
        windows.OnAction(2);
        Frame(rig, view);
        Assert.Equal(("2", 2), (Open(windows), bridge.CameraIndex18));
        // The missions are another page of it.
        windows.OnAction(0xB);
        Assert.Equal(("2", 1), (Open(windows), character!.Page));
        windows.OnAction(0xA);
        Assert.Equal(("2", 0), (Open(windows), character.Page));
        windows.OnAction(0xA);
        Assert.Equal(("", 0), (Open(windows), bridge.CameraIndex18));
        windows.OnAction(0xB);
        Frame(rig, view);
        Assert.Equal(("2", 1), (Open(windows), character.Page));
        // The hold in its place.
        windows.OnAction(8);
        Assert.Equal("w", Open(windows));
        Frame(rig, view);
        Assert.Equal(("0", 1), (Open(windows), bridge.CameraIndex18));
        windows.OnAction(2);
        Frame(rig, view);
        windows.OnAction(2);
        Assert.Equal("", Open(windows));
        Assert.Equal([2, 3, 2, 3, 0, 1, 2, 3], world.Triggers);
        Assert.Equal([Opens, Shuts, Shuts, Shuts, Shuts, Opens, Opens, Shuts], s_sounds);

        // What the key wanted beside the hold does not come beside something else.
        windows.OnAction(7);
        windows.OnAction(2);
        for (int i = 0; i < 3; i++) Frame(rig, view);
        Assert.Equal("2", Open(windows));
        // A button that opens shuts the menu of the options.
        windows.OnAction(2);
        chat.HasMenu = true;
        chat.Calls.Clear();
        windows.OnAction(2);
        Assert.Equal(["shut"], chat.Calls);
        windows.CloseAll();
        // The equipment without a hold goes with all the others too.
        windows.Open(EnbPlayerWindows.Equipment);
        Frame(rig, view);
        Assert.Equal("1", Open(windows));
        windows.CloseAll();
        Assert.Equal("", Open(windows));

        // The options: the chat has them; open already they close.
        s_sounds.Clear();
        chat.Calls.Clear();
        windows.OnAction(4);
        chat.HasMenu = true;
        windows.OnAction(4);
        Assert.Equal(["menu 1", "shut"], chat.Calls);
        windows.OnAction(6);
        Assert.True(light!.Open7C);
        windows.OnAction(6);
        Assert.False(light.Open7C);
        Assert.Equal([Shuts, Shuts, Shuts, Shuts], s_sounds);
        // Numbers it does not know; and off nothing works.
        Assert.False(windows.OnAction(5) || windows.OnAction(0xE) || windows.OnAction(0));
        windows.Toggle(EnbPlayerWindows.Character);
        Frame(rig, view);
        Assert.Equal("2", Open(windows));
        windows.Toggle(EnbPlayerWindows.Character);
        Assert.Equal("", Open(windows));
        windows.Toggle(EnbPlayerWindows.Character);
        Frame(rig, view);
        windows.SetWorks(false);
        windows.SetWorks(false);
        Assert.Equal(("", false, true), (Open(windows), windows.Open7C, windows.OnAction(5)));
        windows.SetWorks(true);
        Assert.Equal(4, s_sounds.Count);
        Assert.Empty(rig.Said);
        // No such window.
        Assert.False(windows.IsOpen(5) || windows.Open(-1));
        Assert.Equal([$"{0x20D}", $"{0x20D}"], rig.Said);
        rig.Said.Clear();
        End(windows);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AVendorChoosesInTheHoldAndAllThatIsOwnedIsCounted() => With((rig, world, view) =>
    {
        var windows = Make(world, view);
        Assert.Same(windows.Cargo9C, windows.Hold);
        Assert.Null(((IEnbPlayerWindows)windows).OpenHold);
        windows.ChooseInHold(true);
        Frame(rig, view);
        Assert.Equal(("0", 5), (Open(windows), windows.Cargo9C!.FlagsB8));
        Assert.Same(windows.Cargo9C, ((IEnbPlayerWindows)windows).OpenHold);
        windows.ChooseInHold(false);
        Assert.Equal(("", 4, false), (Open(windows), windows.Cargo9C.FlagsB8, windows.IsAnyOpen));
        // In the hold (20 slots with 1, 2, 4, 5 ... of them), in the vault and on the ship.
        windows.Cargo9C.Count(70, out int items, out int slots);
        Assert.Equal(20, slots);
        windows.CountOwned(70, out int all, out int allSlots);
        Assert.Equal((items, slots), (all, allSlots));
        var kept = (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin[3];
        EnbItemsTestWorld.Set(&kept->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&kept->StackCount, 11);
        EnbItemsTestWorld.Set(&((EnbItemAuxData*)world.Equipped(1))->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&((EnbItemAuxData*)world.Equipped(1))->StackCount, 1);
        windows.CountOwned(70, out all, out allSlots);
        Assert.Equal((items + 12, slots + 2), (all, allSlots));
        windows.CountOwned(71, out all, out allSlots);
        Assert.Equal((0, 0), (all, allSlots));
        // All of them away.
        windows.Open(EnbPlayerWindows.Cargo);
        Frame(rig, view);
        windows.Open(EnbPlayerWindows.Vault);
        Frame(rig, view);
        Assert.Equal("03", Open(windows));
        world.Triggers.Clear();
        windows.CloseAll();
        Assert.Equal("", Open(windows));
        Assert.Equal([0x12, 1], world.Triggers);
        End(windows);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMapAndTheInstalledKeys() => Rig.With(rig =>
    {
        EnbGadget.NextNumber = 0xFFF0; // behind 0xFFFF the numbers must not come to the keys pressed here
        using var world = new EnbStarMapInterfaceTests.World(rig, EnbStarMapPipTests.Options(), false);
        var before = world.Client.Player1284;
        var windows = new EnbPlayerWindows(world.Client);
        world.Client.Player1284 = windows;
        windows.Load();
        windows.SetView(world.View, true);
        Assert.Same(windows, ((IEnbInterfaceClient)world.Client).PlayerWindows1284);
        // Each of the eight names is in the installed control_keys.ini.
        Assert.True(windows.Keys4C.Count >= 8, "only " + windows.Keys4C.Count);
        // The ship of this world has nothing mounted that the server told of.
        Assert.Equal([$"{0x68}", $"{0x16B}"], rig.Said);
        rig.Said.Clear();
        var map = windows.StarMapA8!;
        world.Client.Triggers.Clear();
        void Frame()
        {
            var sort = new EnbLocalInterfaceSort(windows);
            rig.Pass(20);
            windows.Step();
            sort.Close();
        }
        bool Act(int id)
        {
            var sort = new EnbLocalInterfaceSort(windows);
            bool used = windows.OnAction(id);
            sort.Close();
            return used;
        }
        Assert.True(Act(1));
        Frame();
        Assert.Equal((true, true), (map.Open7C, map.Shows(0)));
        Act(0xD);
        Assert.Equal((true, true), (map.Open7C, map.Shows(1)));
        // The button itself, as a click of the player gives it.
        var click = new EnbInputEvent { Key = (ushort)windows.GetButton(0)!.GetNumber() };
        Assert.True(world.View.Dispatcher04.Dispatch(in click));
        Assert.False(map.Open7C);
        world.View.Dispatcher04.Dispatch(in click);
        Frame();
        Assert.True(map.Open7C);
        world.Client.Triggers.RemoveRange(1, 2);
        Act(0xC);
        Assert.True(map.Open7C && map.Shows(0));
        Act(0xC);
        Assert.False(map.Open7C);
        Act(0xD);
        Frame();
        Assert.True(map.Open7C && map.Shows(1));
        Act(1);
        Assert.False(map.Open7C);
        Assert.Equal([0x13, 0x14, 0x13, 0x14], world.Client.Triggers);
        // Each key as the player has it, through the client's key manager and the view.
        void Press(string name)
        {
            var found = new List<EnbInputEvent>();
            foreach (ref var mapping in EnbControlKeysManager.Find(world.Client)!.Keys)
            {
                if (Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) != name) continue;
                foreach (var key in new[] { mapping.First, mapping.Second }) if (key.Key != 0) found.Add(new EnbInputEvent { Key = key.Key, Flags = key.Flags });
            }
            Assert.True(found.Count > 0, "no key for " + name);
            var pressed = found[0];
            Assert.True(world.View.Dispatcher04.Dispatch(in pressed), name + " goes nowhere");
        }
        foreach (var (name, open) in new[] { ("Nav Map", "4"), ("Galaxy Map", "4"), ("Cargo", "0"), ("Equipment", "01"), ("Character", "2"), ("Missions", "2") })
        {
            Press(name);
            for (int i = 0; i < 3; i++) Frame();
            Assert.Equal((name, open), (name, Open(windows)));
            if (open == "4") Assert.True(map.Shows(name == "Nav Map" ? 0 : 1));
            if (open == "2")
            {
                Assert.True(Assert.IsType<EnbCharacterWindow>(windows.CharacterA4).Shows(name == "Character" ? 0 : 1));
                rig.Said.Clear(); // the server has told nothing of him here
            }
            Press(name);
            Assert.Equal((name, ""), (name, Open(windows)));
        }
        // The vault is for a station; the light of the connection is no window of these.
        foreach (string name in new[] { "Vault", "Toggle Ping" })
        {
            Press(name);
            for (int i = 0; i < 3; i++) Frame();
            Assert.Equal((name, ""), (name, Open(windows)));
        }
        Assert.All(rig.Said, line => Assert.Contains(line, new[] { $"{0x68}", $"{0x16B}" }));
        rig.Said.Clear();
        // The sclient closes them when its view changes.
        Act(1);
        Frame();
        ((IEnbSClientInterface)world.Client).ClearViewPanels();
        Assert.False(windows.IsAnyOpen);
        ((IEnbInterfaceClient)world.Client).CountOwned(1, out int items, out int slots);
        Assert.Equal((0, 0), (items, slots));
        windows.SetView(null, false);
        Assert.Equal(0, windows.Keys4C.Count);
        windows.Release();
        Assert.Equal(0, map.Count3C);
        world.Client.Player1284 = before;
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheyLeaveNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, view) =>
    {
        void Round(int i)
        {
            var windows = Make(world, view);
            windows.OnAction(i % 2 == 0 ? 7 : 8);
            Frame(rig, view);
            Frame(rig, view);
            if (i % 3 == 0) windows.OnAction(7);
            End(windows);
            world.Triggers.Clear();
            s_sounds.Clear();
        }
        // Freed while the hold waits and the equipment is to come beside it: both go.
        var waiting = Make(world, view);
        waiting.OnAction(7);
        var (hold, equipment) = (waiting.Cargo9C!, waiting.Equipment98!);
        Assert.Same(hold, waiting.Waiting);
        End(waiting);
        Assert.Equal((0, 0), (hold.Count3C, equipment.Count3C));
        for (int i = 0; i < 12; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 24; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));
        var open = Make(world, view);
        open.OnAction(7);
        world.Ship!.NormalizeAuxData();
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        for (int i = 0; i < 8; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        End(open);
        Assert.Empty(rig.Said);
    });
}
