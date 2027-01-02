using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.App;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using SDL;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The menu of multibox on the ported client, beside the earlier client's (EnbMultiboxMenu) and in the whole client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextMultiboxMenuTests : IDisposable
{
    private readonly NextModernMapTests _around = new();        // with the letters of the Modern UI
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-multibox-menu-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _around.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>Each switch, with the option it is, and each slider with its option and the number of its first place; (SdlApplication.MultiboxMenu.cs).</summary>
    private static readonly (string Key, string Option)[] s_switches =
    [
        ("panel", "ShowCharacterPanel"), ("presence", "CombinePresence"), ("invite", "InviteAfterLaunch"), ("target", "FollowLeaderTarget"), ("fire", "FollowLeaderFire"), ("dock", "FollowLeaderDock"), ("wormhole", "FollowLeaderWormhole"),
        ("harvest", "SharedHarvest"), ("reactor", "SharedReactor"), ("launch", "FollowLeaderLaunch"), ("inside", "FollowLeaderStation"), ("spawn", "SharedStationSpawn"),
    ];
    private static readonly (string Key, string Option, int First, int Count)[] s_sliders = [("shortcuts", "ShortcutButtons", 0, 13), ("formation", "AutoFormation", 0, 4), ("distance", "StationFollowDistance", 1, 30)];

    internal sealed class Characters : IEnbOwnCharacters
    {
        public static readonly string[] Names = ["Traders", "Hunters of the long name"];
        public readonly List<string> Told = [];
        public bool IsShown { get; set; } = true;
        public string Title { get; set; } = "My characters";
        public List<EnbOwnCharacterRow> All = [];
        public IReadOnlyList<EnbOwnCharacterRow> Rows => All;
        public int Version { get; set; }
        public IReadOnlyList<string> Groups { get; private set; } = [];
        public int Chosen { get; set; }
        public void Start(int row) => Told.Add("start " + row);
        public void Invite(int row) => Told.Add("invite " + row);
        public void Quit(int row) => Told.Add("quit " + row);
        public void Choose(int group) => Chosen = group;
        public void LookForGroups() => Groups = Names;
        public void Claim() => Told.Add("claim");
    }

    private sealed class OneScope : IEnbOwnScopes
    {
        public bool IsForAll;
        bool? IEnbOwnScopes.IsForAll(string section) => section == "multibox" ? IsForAll : null;
        void IEnbOwnScopes.SetForAll(string section, bool all) => IsForAll = section == "multibox" ? all : throw new ArgumentException(section);
    }

    private sealed class OneFocus : IEnbOwnFocus
    {
        public bool IsOn { get; private set; }
        public int NameSize { get; private set; } = 24;
        public bool HidesInterface { get; private set; }
        public bool IsHidden => false;
        public void SetHidesInterface(bool on) => HidesInterface = on;
        public void Set(bool on) => IsOn = on;
        public void SetNameSize(int size) => NameSize = size;
        public void ShowNameSize(int size) => NameSize = size;
        public void KeepSize() { }
    }

    private sealed class Keeper : IEnbNextChoicesKeeper
    {
        public EnbNextChoices Kept { get; set; } = new(new(), new(), new(true), false, false);
        public void Keep(EnbNextChoices now) => Kept = now;
    }

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly EnbOwnMultiboxMenu Menu;
        public readonly Keeper Kept = new();
        public readonly Characters Known = new();
        public Rect Button = new(300, 700, 24, 24);
        public bool IsModern;
        public readonly OneScope Scope = new();
        public readonly OneFocus Focus = new();
        public bool IsForAll { get => Scope.IsForAll; set => Scope.IsForAll = value; }

        public Both(Rig rig, double scale, bool modern)
        {
            Pair = new(rig, scale, NextModernMapTests.Sector);
            IsModern = modern;
            var (plain, inModern) = (new EnbQualityOfLifeOptions(), new EnbQualityOfLifeOptions(ModernUi: true));
            var options = new EnbNextOptions(Kept);
            var lines = new EnbModernChatStore();
            Menu = new(Pair.Desk, () => options, new()
            {
                Options = () => IsModern ? inModern : plain, Layout = null!, OpenLogFolder = null!, Scopes = Scope, Characters = Known, Focus = () => Focus, Scale = null!, Front = null!, Places = null!, Choices = null!, Markers = null!, Tracked = null!, Lines = lines, Music = null!, ChatTabs = null!, Title = null!, SetTitle = null!, Browser = null, OpenMusicFolder = null!, Stations = new NextRadioStations(), Radio = static () => throw new InvalidOperationException("no radio"), Connection = null!, Circles = null!, Setup = null!,
            });
            Pair.Point(new(1, 1));
        }

        public EnbMultiboxOptions Now => Kept.Kept.Multibox;

        public Rect At(int part, string key) => Menu.Hits.Single(h => h.Part == part && h.Index == Array.FindIndex(EnbOwnMultiboxMenu.Rows, r => r.Key == key)).Bounds;

        public void Dispose()
        {
            Menu.Close();
            Menu.Dispose();
            Pair.Dispose();
        }
    }

    private static void With(double scale, bool modern, Action<Both> body) => Rig.With(rig =>
    {
        using var both = new Both(rig, scale, modern);
        body(both);
    });

    private static string Say(Rect r) => $"{r.X:0.##} {r.Y:0.##} {r.Width:0.##} {r.Height:0.##}";

    // The same box in the same place, each switch and each part of a slider where the earlier client's is, and the same pictures.
    private static void Same(Both both, string what)
    {
        both.Pair.Pass();
        var menu = both.Menu;
        double by = 1.1 / both.Pair.Desk.Scale;
        NextFixed.Window(what, menu);
        NextFixed.Is(menu.IsOpen, menu.Bounds, by);

        if (both.IsModern)
        {
            var ours = menu.Elements.OfType<EnbInterfaceTextElement>().ToList();
            NextFixed.Is((what, ours.Count));
            foreach (var element in ours)
            {
                NextFixed.Is(element.Bounds, by);
            }

            return;
        }
        var here = menu.Elements.OfType<EnbOwnFrame>().ToList();
        NextFixed.Is((what, here.Count));
        for (int i = 0; i < here.Count; i++) NextFixed.Is(here[i].Bounds, by);
        var models = menu.Elements.OfType<EnbOwnModel>().ToList();
        NextFixed.Is((what, models.Count, models.Count));
        foreach (var model in models)
        {
            NextFixed.Is(model.Bounds, by, model.Lit);
            NextFixed.Is(model.Design);
        }
    }

    /// <summary>Beside the earlier client's: as it opens, with the mouse on a switch and on an arrow, with everything chosen, at each corner of the screen, on a large one and with a larger interface.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1.0, false)]
    [InlineData(1.0, true)]
    [InlineData(1.5, true)]
    public void ItLooksAsTodays(double scale, bool modern) => With(scale, modern, both =>
    {
        both.Button = new(300 / scale, 740 / scale, 24, 24);
        both.Menu.Toggle(() => both.Button);
        Same(both, "as it opens");
        both.Pair.Point(both.At(EnbOwnMultiboxMenu.Switch, "dock").Center);
        Same(both, "on a switch");
        both.Pair.Point(both.At(EnbOwnMultiboxMenu.Higher, "formation").Center);
        Same(both, "on an arrow");
        both.Pair.Point(both.At(EnbOwnMultiboxMenu.Track, "distance").Center);
        Same(both, "on a slider");
        both.IsForAll = true;
        both.Known.Chosen = 2;
        both.Kept.Kept = both.Kept.Kept with { Multibox = new(true, true, true, true, true, 12, false, 10, true, true, 3, true, true, 30, false, false, true, true, true) };
        Same(both, "the other way round");
        both.Pair.Point(new(both.Pair.Desk.Size.Width / 2, 1)); // on neither of them
        foreach (var at in (EnbUiPoint[])[new(0, 0), new(both.Pair.Desk.Size.Width - 24, both.Pair.Desk.Size.Height - 24)])
        {
            both.Button = new(at.X, at.Y, 24, 24);
            Same(both, "in a corner");
        }
    });

    /// <summary>In both looks each line says what it does, over its name and over its slider; one that needs no words says nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachLineSaysWhatItDoes(bool modern) => With(1, modern, both =>
    {
        both.Menu.Toggle(() => both.Button);
        both.Pair.Pass();
        foreach (var hit in both.Menu.Hits.Where(static h => h.Part >= EnbOwnMultiboxMenu.Switch).ToArray())
        {
            both.Pair.Point(hit.Part is EnbOwnMultiboxMenu.Switch or EnbOwnMultiboxMenu.Plain ? new(hit.Bounds.X + 30, hit.Bounds.Center.Y) : hit.Bounds.Center);
            Assert.Equal((hit.Part, hit.Index), both.Menu.Hover);
            Assert.Equal(EnbOptionAbouts.Multibox[EnbOwnMultiboxMenu.Rows[hit.Index].Key], both.Menu.Tip);
        }
    });

    /// <summary>Where the earlier client's does not fit over its button, in the original interface, the lines come closer together, each still with its own place; the button stays free.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsButtonStaysFree() => With(1, false, both =>
    {
        both.Button = new(300, 690, 24, 24);
        both.Menu.Toggle(() => both.Button);
        both.Pair.Pass();
        Assert.True(both.Menu.Bounds is { Y: >= 0, Bottom: <= 690 }, both.Menu.Bounds.ToString());
        var lines = both.Menu.Hits.Where(static h => h.Part is EnbOwnMultiboxMenu.Switch or EnbOwnMultiboxMenu.Plain).Select(static h => h.Bounds).OrderBy(static b => b.Y).ToArray();
        Assert.True(lines.Length > 15);
        for (int i = 0; i < lines.Length; i++) Assert.True(lines[i].Y >= both.Menu.Bounds.Y && lines[i].Bottom <= both.Menu.Bounds.Bottom && (i == 0 || lines[i].Y >= lines[i - 1].Bottom - .01), i.ToString());
    });

    /// <summary>What a press does, by itself: the earlier client's menu says the same key and value for a press at the same place; one that is held on a slider goes along with the mouse.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachPressIsTodays(bool modern) => With(1, modern, both =>
    {
        both.Menu.Toggle(() => both.Button);
        both.Pair.Pass();
        // One option is another one, and nothing else.
        void At(EnbUiPoint at, string option, object value)
        {
            both.Pair.Point(at);
            var expected = JsonSerializer.SerializeToNode(both.Now)!;
            expected[option] = JsonSerializer.SerializeToNode(value);
            int sounds = both.Pair.Sounds.Count;
            Assert.True(both.Pair.Put(1));
            Assert.Equal((option, expected.Deserialize<EnbMultiboxOptions>()), (option, both.Now));
            NextFixed.Is(both.Pair.Sounds.Count - sounds);
            Assert.True(both.Pair.Put(1, 0x1000));
            both.Pair.Pass();
            Assert.True(both.Menu.IsOpen);
        }

        void Press(EnbUiPoint at)
        {
            both.Pair.Point(at);
            Assert.True(both.Pair.Put(1) && both.Pair.Put(1, 0x1000));
            both.Pair.Pass();
        }

        foreach (var (key, option) in s_switches)
            for (int i = 0; i < 2; i++) At(both.At(EnbOwnMultiboxMenu.Switch, key).Center, option, !(bool)JsonSerializer.SerializeToNode(both.Now)![option]!);
        foreach (var (key, option, first, count) in s_sliders)
        {
            int Now() => (int)JsonSerializer.SerializeToNode(both.Now)![option]! - first;
            void By(int part, int by) => At(both.At(part, key).Center, option, Math.Clamp(Now() + by, 0, count - 1) + first);
            By(EnbOwnMultiboxMenu.Higher, 1);
            By(EnbOwnMultiboxMenu.Lower, -1);
            By(EnbOwnMultiboxMenu.Lower, -1);
            var track = both.At(EnbOwnMultiboxMenu.Track, key);
            foreach (double part in (double[])[.1, .43, .97])
            {
                Press(new(track.X + track.Width * part, track.Center.Y));
                NextFixed.Is(key, Now());
            }

            for (int i = 0; i < 3; i++) By(EnbOwnMultiboxMenu.Higher, 1); // at its end there is no more
        }

        // For whom, which group, and the panel of the characters.
        var was = both.Now;
        both.Known.Told.Clear();
        Press(both.At(EnbOwnMultiboxMenu.Higher, "scope").Center);
        Assert.True(both.IsForAll);
        Press(both.At(EnbOwnMultiboxMenu.Lower, "scope").Center);
        Assert.False(both.IsForAll);
        foreach (int chosen in (int[])[1, 2, 2])
        {
            Press(both.At(EnbOwnMultiboxMenu.Higher, "group").Center);
            Assert.Equal(chosen, both.Known.Chosen);
        }

        // Focus mode and the size of its names.
        foreach (bool on in (bool[])[true, false])
        {
            Press(both.At(EnbOwnMultiboxMenu.Switch, "focus").Center);
            Assert.Equal(on, both.Focus.IsOn);
        }

        foreach (bool on in (bool[])[true, false])
        {
            Press(both.At(EnbOwnMultiboxMenu.Switch, "focushides").Center);
            Assert.Equal(on, both.Focus.HidesInterface);
        }

        Press(both.At(EnbOwnMultiboxMenu.Higher, "focusname").Center);
        Assert.Equal(25, both.Focus.NameSize);
        var names = both.At(EnbOwnMultiboxMenu.Track, "focusname");
        foreach (var (x, size) in ((double, int)[])[(names.X + 1, 12), (names.Right - 1, 40)])
        {
            Press(new(x, names.Center.Y));
            Assert.Equal(size, both.Focus.NameSize);
        }

        Press(new(both.Menu.Bounds.X + 2, both.Menu.Bounds.Y + 2)); // on nothing
        Assert.Equal(was, both.Now);
        Assert.Empty(both.Known.Told);
        Press(both.At(EnbOwnMultiboxMenu.Switch, "panel").Center);
        Assert.Equal(["claim"], both.Known.Told);

        // Held on a slider: it goes with the mouse, beyond its ends too, and in silence.
        var way = both.At(EnbOwnMultiboxMenu.Track, "distance");
        both.Pair.Point(new(way.X + 3, way.Center.Y));
        both.Pair.Sounds.Clear();
        Assert.True(both.Pair.Put(1));
        Assert.Equal(1, both.Now.StationFollowDistance);
        foreach (var (x, distance) in ((double, int)[])[(way.Right + 50, 30), (way.X - 50, 1)])
        {
            both.Pair.Point(new(x, way.Bottom + 60));
            Assert.Equal(distance, both.Now.StationFollowDistance);
        }

        both.Pair.Point(new(way.Center.X, way.Center.Y));
        Assert.InRange(both.Now.StationFollowDistance, 14, 17);
        Assert.True(both.Pair.Put(1, 0x1000));
        Assert.Empty(both.Pair.Sounds);

        // The right button and the wheel are for nobody behind it, and do nothing.
        both.Pair.Point(both.At(EnbOwnMultiboxMenu.Switch, "dock").Center);
        var now = both.Now;
        Assert.True(both.Pair.Put(2) && both.Pair.Put(2, 0x1000) && both.Pair.Put(0x101));
        Assert.Equal(now, both.Now);
    });

    /// <summary>A press beside it closes it and goes on; on its button it only closes; Escape and another program in front close it; so do multibox switched off and a button that is gone. Opened a hundred times it leaves nothing, and a quiet frame makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItCloses() => With(1, true, both =>
    {
        const string opens = "SR_scifielectronic40.wav", shuts = "SR_scifielectronic42.wav";
        var (pair, menu) = (both.Pair, both.Menu);
        void Open()
        {
            pair.Sounds.Clear();
            menu.Toggle(() => both.Button);
            pair.Pass();
            Assert.True(menu.IsOpen);
            Assert.Equal([opens], pair.Sounds);
            pair.Sounds.Clear();
        }

        Open();
        menu.Toggle(() => both.Button);
        Assert.True(!menu.IsOpen && pair.Sounds.SequenceEqual([shuts]));
        Open();
        pair.Point(new(900, 60));
        Assert.False(pair.Put(1));
        Assert.True(!menu.IsOpen && pair.Sounds.Count == 0);
        pair.Put(1, 0x1000);
        Open();
        pair.Point(both.Button.Center);
        Assert.True(pair.Put(1));
        Assert.True(!menu.IsOpen && pair.Sounds.SequenceEqual([shuts]));
        pair.Put(1, 0x1000);
        Open();
        Assert.True(pair.Put(0x1B));
        Assert.True(!menu.IsOpen && pair.Sounds.SequenceEqual([shuts]));
        pair.Put(0x1B, 0x1000);
        Open();
        pair.Desk.LeftTheFront();
        Assert.False(menu.IsOpen);
        Open();
        ((IEnbOwnWindow)menu).Rests(true); // the client loads another sector
        Assert.False(menu.IsOpen);

        // The menu at the mouse and this one are both menus: a press beside both closes both.
        Open();
        pair.Desk.Menu.Show("Somebody", "Heading", [new("One", () => { })], new(700, 300));
        pair.Pass();
        pair.Point(new(900, 60));
        Assert.False(pair.Put(1));
        Assert.False(menu.IsOpen || pair.Desk.Menu.IsOpen);
        pair.Put(1, 0x1000);
        Open();
        pair.Desk.Menu.Show("Somebody", "Heading", [new("One", () => { })], new(700, 300), button: new Rect(890, 50, 20, 20));
        pair.Pass();
        Assert.True(pair.Put(1)); // on the button of the one at the mouse, which has the press; the other one closes all the same
        Assert.False(menu.IsOpen || pair.Desk.Menu.IsOpen);
        pair.Put(1, 0x1000);

        Open();
        both.Button = both.Button with { Width = 0 };
        menu.Step();
        Assert.False(menu.IsOpen);
        both.Button = both.Button with { Width = 24 };
        Open();
        both.Kept.Kept = both.Kept.Kept with { Multibox = new() };
        menu.Step();
        Assert.True(!menu.IsOpen && !menu.HasButton);
        menu.Toggle(() => both.Button);
        Assert.False(menu.IsOpen);
        both.Kept.Kept = both.Kept.Kept with { Multibox = new(true) };
        Assert.True(menu.HasButton);

        foreach (bool modern in (bool[])[true, false])
        {
            both.IsModern = modern;
            uint blocks = 0;
            for (int i = 0; i < 100; i++)
            {
                Open();
                menu.Toggle(() => both.Button);
                if (i == 10) blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            }

            Assert.Equal((modern, blocks), (modern, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
            Open();
            int layouts = menu.Layouts;
            EnbAllocations.None(100, () =>
            {
                menu.Step();
                ((IEnbOwnWindow)menu).Draw(null!);
            });
            Assert.Equal(layouts, menu.Layouts);
            menu.Toggle(() => both.Button);
        }

        var thumb = pair.Desk.Models.Thumb(16)!.Model;
        Assert.True(thumb.RefCount > 0);
        pair.Desk.Models.Release();
        Assert.Equal(0, thumb.RefCount);
    });

    /// <summary>In the client as the program makes it, with the mouse and the keys as Windows sends them, in both interfaces: every switch and every slider holds at once for the player's other clients, and is in his file; so is "Settings for", with the file for all.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EachHoldsAndIsInHisFile(bool modern) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: modern));
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.SetMode(0);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        var (own, menu, surface) = (client.Own, client.Own.Things!.Multibox, client.Surface);
        var button = new Rect(300, 700, 24, 24);
        menu.Toggle(() => button);
        Assert.False(menu.IsOpen || menu.HasButton); // it is off at first
        own.Options.Keep(own.Options.Kept with { Multibox = new(true) });
        menu.Toggle(() => button);
        Assert.True(menu.IsOpen);

        void Turns(int count = 3)
        {
            client.Until(() => surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
            int shown = surface.Presented;
            client.Until(() => surface.Presented >= shown + count, "the pictures behind it");
        }

        void Send(SDL_EventType type, EnbUiPoint at)
        {
            SDL_Event e = default;
            e.type = (uint)type;
            var (x, y) = ((float)(at.X * own.Things!.Desk.Scale), (float)(at.Y * own.Things.Desk.Scale));
            (surface.X, surface.Y) = (x, y);
            if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (x, y);
            else (e.button.button, e.button.down, e.button.x, e.button.y, e.button.clicks) = (1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, x, y, 1);
            surface.Events.Enqueue(e);
            Turns();
        }

        void Click(int part, string key)
        {
            var at = menu.Hits.Single(h => h.Part == part && h.Index == Array.FindIndex(EnbOwnMultiboxMenu.Rows, r => r.Key == key)).Bounds.Center;
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, at);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, at);
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, at);
        }

        Turns();
        string file = NextMultiboxFile.PathFor(client.Folder, client.Host.Server, "madeup", 14), forAll = Path.Combine(client.Folder, "all-characters", "multibox.json");
        JsonObject Written(string path) => JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        void Holds(string option, JsonNode? before, JsonNode? expected)
        {
            var live = JsonSerializer.SerializeToNode(own.Box!.Options)!.AsObject();
            Assert.Equal((option, expected!.ToJsonString()), (option, live[option]!.ToJsonString()));
            Assert.Equal((option, expected.ToJsonString()), (option, Written(file)[option]!.ToJsonString()));
            live[option] = before!.DeepClone();
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(new EnbMultiboxOptions(true)), live), option + " changed another one: " + live.ToJsonString());
        }

        var first = JsonSerializer.SerializeToNode(new EnbMultiboxOptions(true))!.AsObject();
        foreach (var (key, option) in s_switches)
        {
            Click(EnbOwnMultiboxMenu.Switch, key);
            Holds(option, first[option], !(bool)first[option]!);
            Click(EnbOwnMultiboxMenu.Switch, key);
            Holds(option, first[option], (bool)first[option]!);
        }

        foreach (var (key, option, _, _) in s_sliders)
        {
            Click(EnbOwnMultiboxMenu.Higher, key);
            Holds(option, first[option], (int)first[option]! + 1);
            Click(EnbOwnMultiboxMenu.Lower, key);
            Holds(option, first[option], (int)first[option]!);
        }

        // The names of focus mode are the window's own (its switch: EnbHostFocusTests).
        Click(EnbOwnMultiboxMenu.Higher, "focusname");
        Assert.Equal((25, 25), (own.Focus!.NameSize, client.Host.Window.Preferences.FocusNameSize));
        foreach (bool on in new[] { true, false })
        {
            Click(EnbOwnMultiboxMenu.Switch, "focushides");
            Assert.Equal((on, on), (own.Focus.HidesInterface, client.Host.Window.Preferences.FocusHidesInterface));
        }
        if (modern)
        {
            var all = own.Things!.Modern!;
            Assert.All([all.Loot.Others, all.Screen.Target.Others, all.Screen.Group.Others], others => Assert.Same(own.Box, others));
        }

        // One set for all his characters, and back.
        Assert.False(File.Exists(forAll));
        Click(EnbOwnMultiboxMenu.Switch, "dock");
        Click(EnbOwnMultiboxMenu.Higher, "scope");
        Assert.True(own.Things!.Multibox.IsOpen && SettingsScopes.Read(Path.Combine(client.Folder, "settings-scopes.json")) == new SettingsScopes(Multibox: true));
        Assert.True(JsonNode.DeepEquals(Written(file), Written(forAll)) && (bool)Written(forAll)["FollowLeaderDock"]!);
        Click(EnbOwnMultiboxMenu.Switch, "fire");
        client.Until(() => (bool)Written(forAll)["FollowLeaderFire"]!, "it goes to all");
        Click(EnbOwnMultiboxMenu.Lower, "scope");
        Assert.Equal(new SettingsScopes(), SettingsScopes.Read(Path.Combine(client.Folder, "settings-scopes.json")));
        Click(EnbOwnMultiboxMenu.Switch, "fire");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn()); // it looks once a second
        Assert.True((bool)Written(forAll)["FollowLeaderFire"]! && !(bool)Written(file)["FollowLeaderFire"]!);
        Click(EnbOwnMultiboxMenu.Higher, "scope"); // all have what he has, and not what stood there before
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(1.5);) Assert.True(client.Host.Turn());
        Assert.True(!(bool)Written(forAll)["FollowLeaderFire"]! && !(bool)Written(file)["FollowLeaderFire"]! && !own.Box!.Options.FollowLeaderFire);
        // What he chose and what could not be written yet is theirs too, at once; and he is told each time.
        bool Said(string words)
        {
            bool there = false;
            for (long i = own.Lines.First; i < own.Lines.End; i++) there |= own.Lines[i].Text.ToString().Contains(words, StringComparison.Ordinal);
            return there;
        }

        Assert.True(Said("Multibox settings are now the same for all your characters.") && Said("Multibox settings are now each character's own again."));
        Click(EnbOwnMultiboxMenu.Lower, "scope");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) // another program holds it, so it waits
            own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { SharedHarvest = !own.Options.Kept.Multibox.SharedHarvest } });
        Assert.NotEqual(own.Options.Kept.Multibox.SharedHarvest, (bool)Written(file)["SharedHarvest"]!);
        own.SetForAll(IEnbOwnScopes.Multibox, true);
        Assert.Equal(own.Options.Kept.Multibox.SharedHarvest, (bool)Written(forAll)["SharedHarvest"]!);
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { SharedHarvest = !own.Options.Kept.Multibox.SharedHarvest } });
        Turns();
        Click(EnbOwnMultiboxMenu.Lower, "scope");

        // Escape is the menu's own, and the client's window of the options does not open with it.
        foreach (var type in new[] { SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_EventType.SDL_EVENT_KEY_UP })
        {
            SDL_Event e = default;
            e.type = (uint)type;
            (e.key.scancode, e.key.key, e.key.down) = (SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE, type == SDL_EventType.SDL_EVENT_KEY_DOWN);
            surface.Events.Enqueue(e);
        }

        Turns();
        Assert.False(menu.IsOpen);
        Assert.Null((session.ChatPanel as EnbChatPanel)?.Page104);
        menu.Toggle(() => button);
        Turns();
        Assert.True(menu.IsOpen);
        surface.IsFront = false;
        Turns();
        Assert.False(menu.IsOpen);
        surface.IsFront = true;
        Turns();
        menu.Toggle(() => button);
        own.Options.Keep(own.Options.Kept with { Multibox = own.Options.Kept.Multibox with { Enabled = false } });
        Turns();
        Assert.False(menu.IsOpen);
        var words = (System.Collections.ICollection)typeof(EnbOwnMultiboxMenu).GetField("_words", Own)!.GetValue(menu)!;
        Assert.Equal(modern, words.Count == 0);
        client.Host.End();
        Assert.Empty(words);
        Assert.True((bool)Written(file)["FollowLeaderDock"]!);
    });

    /// <summary>The size of the names goes with the slider at once, and is kept once: when the button is let go, the menu closes, the loading map comes or the game ends.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSizeOfTheNamesIsKeptWhenItIsDone() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false));
        EnbOwnThingsTests.Enters(client).SetMode(0);
        var (own, menu, surface) = (client.Own, client.Own.Things!.Multibox, client.Surface);
        own.Options.Keep(own.Options.Kept with { Multibox = new(true) });
        var button = new Rect(300, 700, 24, 24);
        void Send(SDL_EventType type, EnbUiPoint at)
        {
            SDL_Event e = default;
            e.type = (uint)type;
            (surface.X, surface.Y) = ((float)(at.X * own.Things!.Desk.Scale), (float)(at.Y * own.Things.Desk.Scale));
            if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (surface.X, surface.Y);
            else (e.button.button, e.button.down, e.button.x, e.button.y, e.button.clicks) = (1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, surface.X, surface.Y, 1);
            surface.Events.Enqueue(e);
            client.Until(() => surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
            for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
        }

        int Kept() => client.Host.Window.Preferences.FocusNameSize;
        // The button stays down. What was kept before is kept yet.
        int Drag(double to)
        {
            if (!menu.IsOpen) menu.Toggle(() => button);
            for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
            int before = Kept();
            var track = menu.Hits.Single(h => h.Part == EnbOwnMultiboxMenu.Track && h.Index == Array.FindIndex(EnbOwnMultiboxMenu.Rows, r => r.Key == "focusname")).Bounds;
            EnbUiPoint At(double part) => new(track.X + track.Width * part, track.Center.Y);
            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, At(.5));
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, At(.5));
            var seen = new HashSet<int>();
            foreach (double part in new[] { .3, .6, to })
            {
                Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, At(part));
                seen.Add(own.Focus!.NameSize);
                Assert.Equal(before, Kept());
            }

            Assert.Equal(3, seen.Count);
            Assert.NotEqual(before, own.Focus!.NameSize);
            return own.Focus.NameSize;
        }

        int size = Drag(.9);
        Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(surface.X / own.Things!.Desk.Scale, surface.Y / own.Things.Desk.Scale));
        Assert.Equal(size, Kept());
        foreach (var (to, ends) in new (double, Action)[] { (.1, () => menu.Toggle(() => button)), (.8, () => ((IEnbOwnWindow)menu).Rests(true)) })
        {
            size = Drag(to);
            ends();
            Assert.False(menu.IsOpen);
            Assert.Equal(size, Kept());
            Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new(5, 5));
        }

        size = Drag(.15);
        client.Host.End();
        Assert.Equal(size, (int)JsonNode.Parse(File.ReadAllText(Path.Combine(client.Folder, "startup.json")))!["FocusNameSize"]!);
    });

    /// <summary>Every row of the earlier client's menu is here, in its order.</summary>
    [Fact]
    public void EveryRowOfTodaysIsHere()
    {
        string[] today = ["scope", "panel", "group", "focus", "focusname", "focushides", "presence", "invite", "target", "fire", "dock", "wormhole", "harvest", "reactor", "shortcuts", "formation", "launch", "inside", "spawn", "distance"];
        var here = EnbOwnMultiboxMenu.Rows.Where(static r => !r.IsHeading).Select(static r => r.Key).ToArray();
        Assert.Equal(today, here);
    }
}
