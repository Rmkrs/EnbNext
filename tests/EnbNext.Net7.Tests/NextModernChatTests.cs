using System.Reflection;
using System.Text;
using System.Text.Json;
using EnbNext.Assets;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Panels = EnbNext.Net7.Tests.EnbChatPanelTests;
using Rect = EnbNext.Presentation.EnbUiRect;

namespace EnbNext.Net7.Tests;

/// <summary>The Modern UI's chat on the ported client beside the earlier client's (EnbChatUi.Modern*): the same lines, tabs and files give the same elements and places, and the same clicks and drags the same tabs, windows and files.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernChatTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-chat-" + Guid.NewGuid().ToString("N"));
    private readonly IEnbModernTextRenderer? _font = EnbModernText.Renderer;
    private readonly bool _rail = EnbModernMeasures.EdgeRailHidden;
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private static readonly SdlModernTextRenderer s_font = new();
    private static Exception? s_fault;

    public NextModernChatTests()
    {
        Directory.CreateDirectory(_folder);
        EnbModernText.Renderer = s_font;
        EnbOwnInterface.Failed = (_, fault) => s_fault = fault;
        s_fault = null;
        EnbModernMeasures.EdgeRailHidden = false;
        EnbInputHandlers.Host = new NextModernWindowsTests.Host();
    }

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        EnbOwnInterface.Failed = null;
        EnbModernText.Renderer = _font;
        EnbModernMeasures.EdgeRailHidden = _rail;
        EnbInputHandlers.Host = _host;
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        Directory.Delete(_folder, true);
    }

    internal sealed class Mouse : EnbMouseHandler
    {
        public float X, Y;
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
        public override void SetPosition(float x, float y) { }
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    internal sealed class Stage : IDisposable
    {
        public readonly Panels.Stage Panel;
        public readonly EnbOwnDesk Desk;
        public readonly EnbModernChatStore Store = new();
        public readonly EnbOwnChat Chat;
        public readonly Mouse Mouse = new();
        public uint Now = 1000;

        public Stage(EnbInstalledInterfaceRig rig, string path, double scale)
        {
            Panel = new(rig, "General", "Market", "Broadcast", "Local");
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now };
            EnbTestChatColours.Defaults.CopyTo(Panel.Client.ChatColours13CC.AsSpan());
            Store.SetCharacter(555, "Me");
            Store.Clock = static () => new(2026, 3, 7, 12, 0, 0);
            Store.StartSession();
            Chat = new(Desk, Store, Panel.Client) { Character = () => 555, TabsPath = _ => path };
        }

        public void Dispose()
        {
            Chat.Dispose();
            Desk.Dispose();
            Store.Dispose();
            Panel.Dispose();
        }

        public void Hear(Line line) => Store.Add(line.Type, line.Text, line.RoutingIdentity, line.RoutingIdentity is not null, line.Channel, line.Channel is not null);
        public void Point(EnbUiPoint at) => (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
        public EnbUiPoint Pointer => Desk.Pointer;
        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NoFault();
            return taken;
        }

        public IEnumerable<EnbInterfaceTextElement> Elements => Chat.Windows.SelectMany(w => w.Elements).Cast<EnbInterfaceTextElement>();
        public string Say() => string.Join("; ", Chat.Tabs.Select(t => $"{t.Name} {t.Window} {t.Filter.AllChannels} {string.Join(',', t.Filter.Channels)} {string.Concat(Enumerable.Range(0, 14).Select(k => t.Filter.Kinds >> k & 1))} {t.Filter.Scroll}"));
    }

    private void Frame()
    {
        EnbOwnInterface.Draw(null!);
        NoFault();
    }

    internal static void NoFault()
    {
        if (s_fault is { } fault) throw new InvalidOperationException("a window failed: " + fault, fault);
    }

    private static readonly string[] s_words = ["ore", "a", "trade", "sector", "Glenn", "anyone", "for", "the", "station", "gjpqy", "shield", "é", "warp", "level", "raid", "wonderfully", "ok"];

    /// <summary>A line of the chat, as the client has it.</summary>
    internal sealed record Line(byte Type, string Text, string? RoutingIdentity = null, string? DisplayIdentity = null, string? Channel = null);

    private static Line Some(Random random)
    {
        string text = string.Join(' ', Enumerable.Range(0, 1 + random.Next(random.Next(4) == 0 ? 60 : 9)).Select(_ => s_words[random.Next(s_words.Length)]));
        return random.Next(9) switch
        {
            0 => new(10, "[General] Ann: " + text, RoutingIdentity: "Ann", DisplayIdentity: "Ann", Channel: "General"),
            1 => new(12, "[Market] Bob: " + text, RoutingIdentity: "Bob", DisplayIdentity: "Bob", Channel: "Market"),
            2 => new(3, "Dax (private): " + text, RoutingIdentity: "Dax", DisplayIdentity: "Dax"),
            3 => new(20, "You hit for " + random.Next(99)),
            4 => new(0, "You looted " + text),
            5 => new(17, text + "\r\n"),
            6 => new(8, "[Guild] Eva: " + text, RoutingIdentity: "Eva", DisplayIdentity: "Eva"),
            7 => new(6, text),
            _ => new(2, "Fay: " + text, RoutingIdentity: "Fay", DisplayIdentity: "Fay"),
        };
    }

    private static string? IdOf(int window, int part, int index) => part switch
    {
        EnbOwnWindow.Nothing => null, EnbOwnChatWindow.Lines => $"mchat/{window}/history", EnbOwnChatWindow.TabsRow => $"mchat/{window}/bar", EnbOwnChatWindow.Tab => $"mchat/{window}/tab/{index}", EnbOwnChatWindow.Earlier => $"mchat/{window}/left",
        EnbOwnChatWindow.Later => $"mchat/{window}/right", EnbOwnChatWindow.New => $"mchat/{window}/add", EnbOwnChatWindow.Emote => $"mchat/{window}/emote", EnbOwnChatWindow.Link => $"mchat/{window}/link/{index}", EnbOwnChatWindow.Destination => "destination",
        EnbOwnChatWindow.Input or EnbOwnWindow.Line => "editor", EnbOwnChatWindow.Sizing => $"mchat/{window}/resize", EnbOwnChatWindow.Incoming => "incomingMessage", EnbOwnWindow.ScrollTrack => $"mchat/{window}/scroll/scrolltrack",
        EnbOwnWindow.ScrollThumb => $"mchat/{window}/scroll/scrollthumb", _ => "?" + part,
    };

    /// <summary>Both show the same, element by element, and the mouse finds the same.</summary>
    private static int Same(Stage stage, string what)
    {
        NextFixed.Is(stage.Say());
        NextFixed.Is(stage.Chat.Windows.Count);
        var here = stage.Elements.ToList();
        NextFixed.Window(what, stage.Chat.Windows);
        int found = 0;
        for (int w = 0; w < stage.Chat.Windows.Count; w++)
            foreach (var hit in stage.Chat.Windows[w].Hits)
            {
                string id = IdOf(w, hit.Part, hit.Index)!;
                NextFixed.Is(id);
                NextFixed.Is(hit.Bounds);
                found++;
            }
        return here.Count;
    }

    private static string Kept(string path) => File.Exists(path) ? JsonSerializer.Serialize(JsonDocument.Parse(File.ReadAllText(path)).RootElement) : "";

    private static IEnumerable<(string Path, EnbModernMenuItem Item)> Leaves(IReadOnlyList<EnbModernMenuItem> items, string before = "")
    {
        foreach (var item in items)
        {
            if (item.Children is { Count: > 0 } children) foreach (var leaf in Leaves(children, before + item.Label + "/")) yield return leaf;
            else yield return (before + item.Label, item);
        }
    }

    /// <summary>The loading map stands: the chat is not laid out or drawn, but it goes on; a tab that was held is let go where it was.</summary>
    [InstalledRetailFact]
    public void WhileTheClientLoadsTheChatRests() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "rests.json"), 1);
        stage.Chat.Open();
        Frame();
        Frame();
        var window = stage.Chat.Windows[0];
        string before = stage.Say();
        var tab = window.Row[1].Bounds;
        stage.Point(tab.Center);
        Frame();
        Assert.Equal((EnbOwnChatWindow.Tab, 1), window.Hover);
        Assert.True(stage.Put(1));
        stage.Point(new(tab.Center.X, tab.Center.Y + 300));
        Frame();
        Assert.True(stage.Chat.IsDragging);
        Assert.Equal(10, stage.Chat.FadeLevel);
        int layouts = window.Layouts;
        var waiting = new EnbInitializationView();
        void Rest()
        {
            EnbOwnInterface.Draw(waiting);
            NoFault();
        }

        Rest();
        Assert.False(stage.Chat.IsDragging);
        Assert.Equal((null, default, default), (stage.Desk.Holder, window.Held, window.Hover));
        stage.Hear(new(17, "somebody speaks"));
        for (int i = 0; i < 40; i++)
        {
            stage.Now += 1000;
            Rest();
        }

        Assert.Equal((0, layouts), (stage.Chat.FadeLevel, window.Layouts));
        Assert.False(stage.Put(1));
        Assert.True(stage.Put(1, 0x1000)); // of the first press
        Assert.False(EnbOwnInterface.HasMouse);
        Assert.True(window.IsOpen);
        Frame();
        Assert.True(window.Layouts > layouts);
        Assert.Equal(before, stage.Say());
    });

    /// <summary>A long game by lot, played on both: lines, the wheel, clicks, drags, the menu of a tab, the options.</summary>
    [InstalledRetailTheory]
    [InlineData(1, 1024, 768, 3, 200)]
    [InlineData(1.25, 1280, 960, 4, 600)]
    [InlineData(1, 800, 600, 5, 200)]
    public void TheSameGameGivesTheSameWindows(double scale, int width, int height, int seed, int steps) => EnbInstalledInterfaceRig.With(rig =>
    {
        string one = Path.Combine(_folder, "today.json"), other = Path.Combine(_folder, "here.json");
        using var stage = new Stage(rig, other, scale);
        for (int i = 0; i < 24; i++) NextFixed.Is(Of(((IEnbInterfaceClient)stage.Panel.Client).GetChatColour(i)));
        // The options of this stage have the channels of the group and of the guild off: the earlier client's has them off too.
        foreach (int kind in new[] { 4, 8 })
        {
            Assert.True(stage.Panel.Panel.Log13C!.IsOff(kind));
        }
        stage.Chat.Open();
        var random = new Random(seed);
        var did = new Dictionary<string, int>();
        int compared = 0, most = 0;
        for (int step = 0; step < steps; step++)
        {
            string what = $"step {step}: ";
            switch (random.Next(12))
            {
                case 0 or 1 or 2:
                    for (int n = random.Next(1, 6); n > 0; n--)
                    {
                        var line = Some(random);
                        stage.Hear(line);
                    }
                    what += "lines";
                    break;
                case 3:
                {
                    // The wheel, at a place on a window.
                    var at = Somewhere(stage, random);
                    string? id = (stage.Desk.WindowAt(at) as EnbOwnChatWindow)?.Hits.Any(h => h.Bounds.Contains(at)) == true ? "a window" : null;
                    double by = random.Next(2) == 0 ? 1 : -1;
                    stage.Point(at);
                    Assert.Equal(id is not null, stage.Put((ushort)(by > 0 ? 0x101 : 0x102)));
                    what += "wheel on " + id;
                    break;
                }
                case 4 or 5 or 6 or 7 or 8:
                {
                    // A press, and perhaps a drag.
                    var from = Somewhere(stage, random);
                    stage.Point(from);
                    from = stage.Pointer;
                    Frame();
                    var on = stage.Desk.WindowAt(from) as EnbOwnChatWindow;
                    string? id = on is null ? null : IdOf(stage.Chat.Windows.IndexOf(on), on.Hover.Part, on.Hover.Index);
                    if (id is null) break;
                    compared += Same(stage, what + "mouse on " + id);
                    if (id.EndsWith("/emote", StringComparison.Ordinal)) break;
                    Assert.True(stage.Put(1));
                    string kind = new string([.. id.Where(c => !char.IsDigit(c))]);
                    if (random.Next(2) == 0)
                    {
                        kind += " dragged";
                        for (int n = random.Next(1, 4); n > 0; n--)
                        {
                            var to = random.Next(3) == 0 ? new EnbUiPoint(random.NextDouble() * stage.Desk.Size.Width, random.NextDouble() * stage.Desk.Size.Height) : random.Next(2) == 0 ? Somewhere(stage, random) : new EnbUiPoint(from.X + random.Next(-9, 9), from.Y + random.Next(-9, 9));
                            stage.Point(to);
                            to = stage.Pointer;
                            Frame(); // the window hears of it
                            Frame(); // and those that lie under it follow
                            compared += Same(stage, what + $"{id} dragged to {to}");
                        }
                    }
                    Assert.True(stage.Put(1, 0x1000));
                    did[kind] = did.GetValueOrDefault(kind) + 1;
                    what += kind;
                    break;
                }
                case 9:
                {
                    // The menu of a tab: the same entries, and what one of them does.
                    var window = stage.Chat.Windows[random.Next(stage.Chat.Windows.Count)];
                    if (window.Row.Count == 0) break;
                    var (tab, bounds) = window.Row[random.Next(window.Row.Count)];
                    stage.Point(bounds.Center);
                    if (stage.Desk.WindowAt(stage.Pointer) != window) break;
                    Frame();
                    string id = IdOf(stage.Chat.Windows.IndexOf(window), window.Hover.Part, window.Hover.Index) ?? "";
                    if (!id.Contains("/tab/", StringComparison.Ordinal)) break;
                    Assert.True(stage.Put(2));
                    Assert.True(stage.Put(2, 0x1000));
                    Assert.Equal(("mchat/tab", true), (stage.Desk.Menu.Owner, stage.Desk.Menu.IsOpen));
                    stage.Desk.Menu.Close();
                    var here = Leaves(stage.Chat.MenuOf(tab)).ToList();
                    NextFixed.Is(here.Select(l => (l.Path, l.Item.Checked)));
                    int n = random.Next(here.Count);
                    // The windows of the settings are another chunk's; the name is typed in a test of its own.
                    if (here[n].Path == "Rename" || here[n].Path.StartsWith("Chat settings", StringComparison.Ordinal) || here[n].Path == "Restore default tabs" && random.Next(4) != 0) break;
                    here[n].Item.Run!();
                    string entry = here[n].Path.Contains('/') ? here[n].Path[..here[n].Path.IndexOf('/')] : here[n].Path;
                    did[entry] = did.GetValueOrDefault(entry) + 1;
                    what += here[n].Path;
                    break;
                }
                case 10:
                    if (random.Next(3) == 0) stage.Chat.Times = !stage.Chat.Times;
                    else if (random.Next(2) == 0) stage.Chat.TextSize = 10 + random.Next(8);
                    else
                    {
                        bool through = !stage.Chat.PassThrough;
                        stage.Chat.PassesThrough = () => through;
                    }
                    break;
                default:
                    stage.Now += (uint)random.Next(4000); // the tabs fade
                    break;
            }
            // Off every window, so that no light hides a difference.
            stage.Point(new(stage.Desk.Size.Width - 1, 1));
            Frame();
            if (stage.Desk.WindowAt(stage.Pointer) is null) compared += Same(stage, what);
            else { } // what is laid out has been seen
            NextFixed.Is(Kept(other));
            most = Math.Max(most, stage.Chat.Windows.Count);
            foreach (string file in new[] { one, other }) if (stage.Chat.Tabs.Count > 14 && File.Exists(file)) File.Delete(file);
            if (stage.Chat.Tabs.Count > 14)
            {
                stage.Chat.Reload();
            }
        }
        string all = string.Join(", ", did.OrderBy(d => d.Key).Select(d => d.Key + " " + d.Value));
        Assert.True(compared > steps * 25 && most >= 3 && did.Count >= (steps < 600 ? 10 : 16), $"{compared} {most} {all}");
    }, width, height);

    private static EnbRgb Of(System.Numerics.Vector3 colour) => new(colour.X, colour.Y, colour.Z);

    private static EnbUiPoint Somewhere(Stage stage, Random random)
    {
        var window = stage.Chat.Windows[random.Next(stage.Chat.Windows.Count)];
        if (window.Hits.Count == 0) return new(1, 1);
        var hit = window.Hits[random.Next(window.Hits.Count)].Bounds;
        return new(hit.X + hit.Width * (.1 + .8 * random.NextDouble()), hit.Y + hit.Height * (.1 + .8 * random.NextDouble()));
    }

    [InstalledRetailFact]
    public void ScrolledBackTheOldestLineStopsAtTheTop() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        for (int i = 0; i < 60; i++) stage.Hear(new(2, "line " + i));
        stage.Chat.Open();
        Frame();
        var window = stage.Chat.Windows[0];
        int rows = window.View.Rows.Length;
        Assert.InRange(rows, 5, 40);
        stage.Point(window.Hits.First(h => h.Part == EnbOwnChatWindow.Lines).Bounds.Center);
        for (int i = 0; i < 50; i++)
        {
            Assert.True(stage.Put(0x101));
            Frame();
            Assert.Equal(rows, window.View.Rows.Length);
        }
        Assert.Equal("line 0", window.View.TextOf(in window.View.Rows[0]).ToString());
        Assert.Equal(60 - rows, window.Active!.Filter.Scroll);
        // One step forward moves it at once.
        stage.Put(0x102);
        Frame();
        Assert.Equal("line 3", window.View.TextOf(in window.View.Rows[0]).ToString());
        // A window that has room for all has nothing to scroll.
        window.Size = new(300, 2000);
        window.Dirty();
        stage.Chat.TextSize = 6;
        Frame();
        Assert.Equal((60, 0), (window.View.Rows.Length, window.Active!.Filter.Scroll));
        Assert.Empty(window.Bars);
    });

    /// <summary>The typed line is that of the ported chat: the same text, caret, colour and place as the earlier client's own.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheTypedLineIsShownAsToday(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        string one = Path.Combine(_folder, "today.json");
        using var stage = new Stage(rig, Path.Combine(_folder, "here.json"), scale);
        var panel = stage.Panel.Panel;
        stage.Chat.Open();
        Frame();
        Assert.False(stage.Chat.IsTyping);
        var input = panel.Input140!;
        input.Open(false);
        void Shown(string what)
        {
            stage.Point(new(stage.Desk.Size.Width - 1, 1));
            Frame();
            Same(stage, what);
        }

        Assert.True(panel.SelectChannel(0));
        Shown("empty");
        Assert.True(panel.SelectChannel(1));
        Shown("local");
        fixed (byte* name = "mine\0"u8) panel.SelectPlayer(name);
        Shown("to a player");
        panel.SetPrivateChannel("mine"u8);
        Assert.True(panel.SelectChannel(4));
        Shown("a private channel");
        // Letters, the caret in them, and a text that is wider than the window.
        var random = new Random(11);
        byte* letters = stackalloc byte[4];
        for (int i = 0; i < 160; i++)
        {
            (ushort Key, char Letter) press = random.Next(12) switch { 0 => (0x25, '\0'), 1 => (0x24, '\0'), 2 => (0x23, '\0'), 3 => (0x27, '\0'), 4 => (0x08, '\0'), 5 => (0x2E, '\0'), _ => ('A', 'x') };
            if (press.Letter != 0)
            {
                (letters[0], letters[1], letters[2], letters[3]) = ((byte)('a' + random.Next(26)), (byte)' ', (byte)'w', 0);
                input.Text30->InsertText(letters);
            }
            else
            {
                input.Text30->Key(new EnbInputEvent { Key = press.Key });
            }
            Shown($"key {i} {press}");
        }
        // The button before it: the next place, the chat's own way.
        Assert.True(panel.SelectChannel(0));
        Frame();
        var dest = stage.Chat.Windows[0].Hits.Single(h => h.Part == EnbOwnChatWindow.Destination).Bounds.Center;
        string before = Encoding.ASCII.GetString(panel.Place);
        stage.Point(dest);
        Assert.True(stage.Put(1) && stage.Put(1, 0x1000));
        Assert.Equal(("Broadcast\0", "Local\0"), (before, Encoding.ASCII.GetString(panel.Place)));
        Assert.Contains("TextClick03.wav", stage.Panel.Sounds);
        // The button of the client's own window does the same.
        panel.Window138!.OnAction(1);
        Assert.Equal("General\0", Encoding.ASCII.GetString(panel.Place));
        input.SetActive(false);
        Frame();
        Assert.False(stage.Chat.IsTyping);
        Assert.DoesNotContain(stage.Chat.Windows[0].Hits, h => h.Part is EnbOwnChatWindow.Input or EnbOwnChatWindow.Destination);
        // It comes and goes with the player's typing alone, although nothing else is another than the last time.
        for (int i = 0; i < 2; i++)
        {
            Frame();
            Frame();
            input.Open(false);
            Assert.True(panel.SelectChannel(0));
            Frame();
            Assert.Contains(stage.Chat.Windows[0].Hits, h => h.Part == EnbOwnChatWindow.Input);
            Frame();
            Frame();
            input.SetActive(false);
            Frame();
            Assert.DoesNotContain(stage.Chat.Windows[0].Hits, h => h.Part == EnbOwnChatWindow.Input);
        }

        // The client's own windows are not shown as long as this chat is there.
        Assert.True(EnbOwnInterface.Replaces(panel.Key) && EnbOwnInterface.Replaces(panel.Window138!.Key));
        Assert.False(EnbOwnInterface.Replaces(panel.Key + 1000));
        stage.Chat.Close();
        Assert.False(EnbOwnInterface.Replaces(panel.Key));
    }, 1280, 960);

    [InstalledRetailFact]
    public void ATabGetsAnotherName() => EnbInstalledInterfaceRig.With(rig =>
    {
        string path = Path.Combine(_folder, "tabs.json");
        using var stage = new Stage(rig, path, 1);
        stage.Chat.Open();
        Frame();
        void Rename(int tab) => Leaves(stage.Chat.MenuOf(stage.Chat.Tabs[tab])).Single(l => l.Path == "Rename").Item.Run!();
        Rename(1);
        Assert.True(stage.Chat.IsTyping);
        Frame();
        Assert.Contains(stage.Chat.Windows[0].Hits, h => h.Part == EnbOwnWindow.Line);
        stage.Chat.Rename.Editor.Text = "  Friends  ";
        Assert.True(stage.Put(0xD));
        Assert.Equal(("Friends", false), (stage.Chat.Tabs[1].Name, stage.Chat.IsTyping));
        Assert.Contains("Friends", File.ReadAllText(path));
        Assert.Null(stage.Desk.Typing);
        stage.Put(0xD, 0x1000);
        // Escape leaves the old one, an empty one is none, and so is one the player turned away from.
        Rename(1);
        stage.Chat.Rename.Editor.Text = "No";
        Assert.True(stage.Put(0x1B));
        stage.Put(0x1B, 0x1000);
        Assert.Equal(("Friends", false), (stage.Chat.Tabs[1].Name, stage.Chat.IsTyping));
        Rename(1);
        stage.Chat.Rename.Editor.Text = "   ";
        stage.Put(0xD);
        stage.Put(0xD, 0x1000);
        Rename(1);
        stage.Chat.Rename.Editor.Text = "No";
        stage.Point(new(stage.Desk.Size.Width - 2, 2));
        Assert.False(stage.Put(1));
        Frame();
        Assert.Equal(("Friends", false), (stage.Chat.Tabs[1].Name, stage.Chat.IsTyping));
        Assert.Null(stage.Desk.Typing);
        // The tab went while its name was typed.
        Rename(1);
        stage.Chat.Rename.Editor.Text = "Gone";
        Leaves(stage.Chat.MenuOf(stage.Chat.Tabs[1])).Single(l => l.Path == "Delete tab").Item.Run!();
        stage.Put(0xD);
        Assert.Equal(["General", "Combat", "System"], stage.Chat.Tabs.Select(t => t.Name));
    });

    [InstalledRetailFact]
    public void TheMenusDoWhatThoseOfTheChatDo() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        stage.Chat.Open();
        Frame();
        // In space: what a ship can do, as the ported menu has it.
        var emote = stage.Chat.Windows[0].Hits.Single(h => h.Part == EnbOwnChatWindow.Emote).Bounds.Center;
        stage.Point(emote);
        Assert.True(stage.Put(1) && stage.Put(1, 0x1000));
        Assert.Equal("mchat/emote", stage.Desk.Menu.Owner);
        Frame();
        Assert.Equal(stage.Panel.Texts(4), stage.Desk.Menu.Entries.Select(e => e.Label));
        stage.Panel.Client.Asked.Clear();
        Frame();
        var dive = stage.Desk.Menu.Entries.Single(e => e.Label == "Dive").Bounds.Center;
        stage.Point(dive);
        Assert.True(stage.Put(1) && stage.Put(1, 0x1000));
        Assert.Equal(["/dive"], stage.Panel.Client.Asked);
        // The settings open what the client's own menu opens.
        foreach (string setting in new[] { "Set Channels", "Set Messages", "Ignore List", "Private Channel" })
        {
            stage.Panel.Panel.ClosePage();
            int pages = stage.Panel.Panel.Pages.Count;
            Leaves(stage.Chat.MenuOf(stage.Chat.Tabs[0])).Single(l => l.Path == "Chat settings/" + setting).Item.Run!();
            stage.Panel.Frame();
            string mine = stage.Panel.Panel.Pages[pages].Name;
            stage.Panel.Panel.ClosePage();
            stage.Panel.Choose(0, setting);
            stage.Panel.Frame();
            Assert.Equal(mine, stage.Panel.Panel.Pages[pages + 1].Name);
        }
    });

    /// <summary>What a game by lot seldom meets: the channels of a tab, one after the other, and a first window that is left without a tab.</summary>
    [InstalledRetailFact]
    public void TheMenuOfATabChangesItAsToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        string one = Path.Combine(_folder, "today.json"), other = Path.Combine(_folder, "here.json");
        using var stage = new Stage(rig, other, 1);
        stage.Chat.Open();
        stage.Point(new(stage.Desk.Size.Width - 1, 1));
        void Both(int tab, string path)
        {
                var here = Leaves(stage.Chat.MenuOf(stage.Chat.Tabs[tab])).Single(l => l.Path == path).Item;
            NextFixed.Is(here.Checked);
            here.Run!();
            Frame();
            Same(stage, path);
            NextFixed.Is(Kept(other));
        }

        foreach (string path in new[] { "Channels/Market", "Channels/Terran", "Channels/Market", "Channels/All channels", "Channels/All channels", "Channels/Market", "Channels/General", "Channels/Market", "Message types/Combat", "Message types/Say (in character)" }) Both(0, path);
        // The first window goes when its last tab does, and the next one is the first then.
        Both(0, "Move to a new window");
        Both(0, "Move to a new window");
        Assert.Equal(3, stage.Chat.Windows.Count);
        Both(0, "Delete tab");
        Both(0, "Delete tab");
        Assert.Equal(["Social", "General"], stage.Chat.Tabs.Select(t => t.Name).OrderDescending());
        Assert.Equal((2, 2), (stage.Chat.Windows.Count, stage.Chat.Windows.Count(w => w.IsOpen)));
        Both(1, "Move to the first window");
        Assert.Single(stage.Chat.Windows);
        Both(0, "Restore default tabs");
        // At the right edge the new window stands to the left of the one the tab was in.
        void Stand(double x, double width)
        {
            stage.Chat.Windows[0].Position = new(x, .4);
            stage.Chat.Windows[0].Size = new(width, 120);
            stage.Chat.Changed();
            Frame();
            Same(stage, $"at {x}");
        }

        Stand(.6, 200);
        Both(1, "Move to a new window");
        Assert.InRange(stage.Chat.Windows[1].Bounds.X, 50, 500);
        Both(0, "Restore default tabs");
        // A row of tabs that is longer than its window is scrolled with the wheel beside the tabs, and stops at its ends.
        for (int i = 0; i < 4; i++) Both(0, "New tab");
        Stand(.1, 260);
        var row = stage.Chat.Windows[0];
        int first = -1, moved = 0;
        for (int i = 0; i < 24; i++)
        {
            double x = row.TabRow.X;
            while (x < row.TabRow.Right && row.Hits.Last(h => h.Bounds.Contains(new(x, row.TabRow.Center.Y))).Part != EnbOwnChatWindow.TabsRow) x += .5;
            Assert.True(x < row.TabRow.Right, "no room beside the tabs");
            stage.Point(new(x, row.TabRow.Center.Y));
            int by = i < 12 ? -1 : 1;
            Assert.True(stage.Put((ushort)(by > 0 ? 0x101 : 0x102)));
            stage.Point(new(stage.Desk.Size.Width - 1, 1));
            Frame();
            Same(stage, $"wheel {i}");
            int now = stage.Chat.Tabs.IndexOf(row.Row[0].Tab);
            if (now != first) moved++;
            first = now;
        }
        Assert.Equal(0, first);
        Assert.True(moved > 4, $"{moved}");
        // A name that is wider than its window is made shorter, and never ends with room before the dots.
        int shortened = 0;
        stage.Chat.Windows[0].Size = new(EnbOwnChatWindow.LeastWidth, 120);
        foreach (string name in new[] { "Wide words WWWWW", "W W W W W W W W", "Tab" })
            for (double size = 10; size < 30; size++)
            {
                stage.Chat.Tabs[0].Name = name;
                stage.Chat.TextSize = size;
                Frame();
                Same(stage, $"{name} {size}");
                if (stage.Chat.Windows[0].Row[0].Bounds.Width < stage.Chat.Measure(name)) shortened++;
            }
        Assert.InRange(shortened, 5, 55);
    });

    [InstalledRetailFact]
    public void WhatTheServerOffersIsTakenWithAClick() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        stage.Chat.Open();
        Frame();
        Assert.DoesNotContain(stage.Chat.Windows[0].Hits, h => h.Part == EnbOwnChatWindow.Incoming);
        int elements = stage.Elements.Count();
        stage.Panel.Panel.Ask(true, " Welcome to the sector \0"u8);
        Frame();
        Assert.Equal("Welcome to the sector", stage.Chat.Offer);
        Assert.Equal(elements + 3, stage.Elements.Count());
        var hit = stage.Chat.Windows[0].Hits.Single(h => h.Part == EnbOwnChatWindow.Incoming).Bounds;
        Assert.True(hit.Bottom < stage.Chat.Windows[0].TabRow.Y);
        stage.Panel.Client.Asked.Clear();
        stage.Point(hit.Center);
        Assert.True(stage.Put(1) && stage.Put(1, 0x1000));
        Assert.Equal(["yes"], stage.Panel.Client.Asked);
        // At the top of the screen it stands under the window.
        stage.Chat.Windows[0].Position = new(0, 0);
        stage.Chat.Windows[0].Dirty();
        Frame();
        Assert.True(stage.Chat.Windows[0].Hits.Single(h => h.Part == EnbOwnChatWindow.Incoming).Bounds.Y > stage.Chat.Windows[0].Bounds.Bottom);
        stage.Panel.Panel.Ask(false, default);
        Frame();
        Assert.Null(stage.Chat.Offer);
        Assert.Equal(elements, stage.Elements.Count());
        // One without a word is told all the same.
        for (int i = 0; i < 2; i++)
        {
            stage.Panel.Panel.Ask(true, "\0"u8);
            Frame();
            Assert.Equal("Incoming message", stage.Chat.Offer);
            stage.Panel.Panel.Ask(false, default);
            Frame();
            Assert.Null(stage.Chat.Offer);
        }
    });

    [InstalledRetailFact]
    public void ALineCanBeALinkOnce() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "here.json"), 1);
        const string Offer = "Click here to send the report to the developer, with everything that he needs to know about it, and only that, whenever you like";
        int ran = 0;
        stage.Chat.Open();
        foreach (var line in new Line[] { new(5, "before"), new(5, "The game was slow. " + Offer), new(5, "after") })
        {
            stage.Hear(line);
        }
        stage.Chat.AddLink(Offer, () => ran++);
        stage.Point(new(stage.Desk.Size.Width - 1, 1));
        Frame();
        Same(stage, "a link");
        var links = stage.Chat.Windows[0].Hits.Where(h => h.Part == EnbOwnChatWindow.Link).ToList();
        Assert.True(links.Count > 1, "it takes more than one row");
        stage.Point(links[1].Bounds.Center);
        Frame();
        Same(stage, "the mouse on it"); // all its rows have the light
        Assert.True(stage.Put(1) && stage.Put(1, 0x1000));
        Frame();
        Assert.Equal(1, ran);
        Assert.DoesNotContain(stage.Chat.Windows[0].Hits, h => h.Part == EnbOwnChatWindow.Link);
    });

    [InstalledRetailTheory]
    [InlineData("{\"Tabs\":[{\"Name\":\"General\",\"Types\":[0,1,2]},{\"Name\":\"Social\",\"Types\":[3,4]}],\"Active\":1}")]
    [InlineData("{\"Tabs\":[],\"Active\":3}")]
    [InlineData("not json")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"],\"Window\":0},{\"Name\":\"C\",\"Kinds\":[\"Say\",\"Nothing\",\"99\"],\"Window\":2},{\"Name\":\"A name that is too long\",\"Kinds\":[\"Combat\"],\"Window\":0}],\"Active\":0,\"Windows\":[{\"Active\":1},null,{\"Active\":0,\"X\":0.5,\"Y\":0.1,\"Width\":300,\"Height\":150}]}")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"]},{\"Name\":\"\",\"Kinds\":[\"Say\"],\"Channels\":[\"Market\"]}],\"Active\":1,\"DialogX\":0.25,\"DialogY\":7}")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"],\"Window\":99}],\"Active\":9,\"Windows\":[{\"Active\":4,\"X\":-3,\"Y\":0.5,\"Width\":1,\"Height\":99999}]}")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"]},{\"Name\":\"B\",\"Kinds\":[\"Say\"],\"Window\":1}],\"Active\":9,\"Windows\":[{\"Active\":4,\"X\":-3,\"Y\":0.5,\"Width\":1,\"Height\":99999},{\"Active\":-2,\"X\":0.2,\"Y\":5,\"Width\":300,\"Height\":1}]}")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"],\"Window\":-5}],\"Active\":0}")]
    [InlineData("{\"Tabs\":[{\"Name\":\"A\",\"Kinds\":[\"Say\"]},{\"Name\":\"B\",\"Kinds\":[\"Say\"],\"Window\":15},{\"Name\":\"C\",\"Kinds\":[\"Say\"],\"Window\":99}],\"Active\":0}")]
    public void AFileOfTodayIsReadAndWrittenAsToday(string content) => EnbInstalledInterfaceRig.With(rig =>
    {
        string one = Path.Combine(_folder, "today.json"), other = Path.Combine(_folder, "here.json");
        File.WriteAllText(one, content);
        File.WriteAllText(other, content);
        using var stage = new Stage(rig, other, 1);
        stage.Chat.Open();
        stage.Point(new(stage.Desk.Size.Width - 1, stage.Desk.Size.Height - 1));
        Frame();
        Same(stage, content);
        stage.Chat.Save();
        NextFixed.Is(Kept(other));
        Assert.Null(stage.Chat.Error);
    });

    /// <summary>What can be wrong in a file of Next's own that is JSON all the same: what is whole of it is read, and the windows open. The file stays as it is.</summary>
    [InstalledRetailFact]
    public void ADamagedFileStopsNoWindow() => EnbInstalledInterfaceRig.With(rig =>
    {
        const string Four = "General Social Combat System", Good = "{\"Name\":\"A\",\"Kinds\":[\"Say\"]}";
        (string Content, string Tabs)[] files =
        [
            ("", Four), ("null", Four), ("[]", Four), ("7", Four), ("{}", Four), ("{\"Tabs\":null}", Four), ("{\"Tabs\":[]}", Four), ("{\"Tabs\":7}", Four), ("{\"Tabs\":[" + Good, Four),
            ("{\"Tabs\":[null]}", Four), ("{\"Tabs\":[null,null],\"Active\":1,\"Windows\":[null]}", Four),
            ("{\"Tabs\":[{}]}", Four), ("{\"Tabs\":[{\"Kinds\":[\"Say\"]}]}", Four), ("{\"Tabs\":[{\"Name\":null,\"Kinds\":[\"Say\"]}]}", Four), ("{\"Tabs\":[{\"Name\":\"B\",\"Kinds\":null}]}", Four),
            ("{\"Tabs\":[null," + Good + ",{\"Kinds\":[\"Say\"]},{\"Name\":\"B\",\"Kinds\":[]},{\"Name\":\"C\"}],\"Active\":4}", "A B"),
            ("{\"Tabs\":[" + Good + ",null,{\"Name\":\"B\",\"Kinds\":[null,\"\",\"Say\",\"-1\",\"31\"],\"Channels\":[null,\"Market\"],\"Window\":1}],\"Active\":-7,\"Windows\":[null,{\"Active\":3}]}", "A B"),
            ("{\"Tabs\":[" + Good + "],\"DialogX\":1e999,\"DialogY\":-1e999,\"Windows\":[{\"Active\":0,\"X\":1e999,\"Y\":0,\"Width\":-1e999,\"Height\":1}]}", "A"),
            ("{\"Tabs\":[" + Good + "],\"DialogX\":0.5,\"Windows\":[{},{},{}]}", "A"),
        ];
        string path = Path.Combine(_folder, "tabs.json");
        foreach (var (content, wanted) in files)
        {
            File.WriteAllText(path, content);
            using var stage = new Stage(rig, path, 1);
            for (int i = 0; i < 24; i++) stage.Hear(new((byte)i, "line " + i, Channel: i == 10 ? "Market" : null));
            stage.Chat.Open();
            for (int i = 0; i < 3; i++) Frame();
            Assert.True(wanted == string.Join(' ', stage.Chat.Tabs.Select(t => t.Name)), content + " gives " + stage.Say());
            Assert.All(stage.Chat.Windows, w => Assert.True(w.IsOpen && w.Active is not null && w.Bounds is { Width: > 0, Height: > 0 } b && double.IsFinite(b.X + b.Y), content));
            Assert.True(content == File.ReadAllText(path), content + " was written over");
            if (wanted == "A" && content.Contains("1e999")) Assert.True(stage.Chat.Windows[0] is { Position: null, Size: null });
            if (wanted != "A B" || !content.Contains("-1")) continue;
            // Only what there is: no kind before the first or behind the last, no channel without a name.
            Assert.Equal((1u << (int)EnbModernChatKind.Say, "Market"), (stage.Chat.Tabs[1].Filter.Kinds, string.Join('|', stage.Chat.Tabs[1].Filter.Channels)));
        }

        // The layouts: one that is damaged moves nothing.
        string layouts = Path.Combine(_folder, "layouts.json");
        string id = Guid.NewGuid().ToString();
        string Profile(string rest) => "{\"Version\":1,\"Selected\":\"" + id + "\",\"Profiles\":[{\"Id\":\"" + id + "\",\"Name\":\"Mine\"" + rest + "}]}";
        string[] damaged =
        [
            "", "null", "[]", "{\"Version\":1,\"Profiles\":null}", "{\"Version\":1,\"Profiles\":[null]}", "{\"Version\":1,\"Selected\":\"" + id + "\",\"Profiles\":[],\"Options\":[null]}", "{\"Version\":1,\"Profiles\":[],\"Options\":null}",
            Profile(",\"Docked\":null"), Profile(",\"Space\":null"), Profile(",\"Space\":{\"ModernInventory\":null}"), Profile(",\"Space\":{\"Nobody\":{\"X\":0,\"Y\":0,\"Scale\":1}}"),
            Profile(",\"Space\":{\"ModernInventory\":{}}"), Profile(",\"Space\":{\"ModernInventory\":{\"X\":1e999,\"Y\":0,\"Scale\":1}}"), Profile(",\"Space\":{\"ModernInventory\":{\"X\":0,\"Y\":0,\"Scale\":0}}"),
        ];
        foreach (string content in damaged)
        {
            File.WriteAllText(layouts, content);
            using var stage = new Stage(rig, "", 1);
            stage.Desk.Layout = new EnbUiLayoutProfiles(layouts);
            Assert.True(stage.Desk.Layout.Placement(EnbUiGroup.ModernInventory).IsIdentity, content);
            stage.Chat.Open();
            Frame();
            Assert.True(stage.Chat.Windows[0].IsOpen, content);
            Assert.Equal(content, File.ReadAllText(layouts));
        }
    });

    [InstalledRetailFact]
    public void AnotherCharacterHasOtherTabsAndALoginSeesAll() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, "", 1);
        uint? who = 1;
        stage.Store.KeepHistory = true; // so the lines stay when somebody logs in
        stage.Chat.Character = () => who;
        stage.Chat.TabsPath = id => Path.Combine(_folder, id + ".json");
        stage.Chat.Open();
        Frame();
        stage.Chat.NewTab(0);
        Assert.Equal(5, stage.Chat.Tabs.Count);
        stage.Chat.Windows[0].Position = new(.5, .5);
        who = 2;
        Frame();
        Assert.Null(stage.Chat.Windows[0].Position);
        Assert.Equal((4, 1), (stage.Chat.Tabs.Count, stage.Chat.Windows.Count(w => w.IsOpen)));
        who = 1;
        Frame();
        Frame();
        Assert.Equal(5, stage.Chat.Tabs.Count);
        // A line on another tab is new, until a login.
        stage.Hear(new(20, "You hit for 3"));
        Frame();
        Assert.True(stage.Store.HasUnread(stage.Chat.Tabs[2].Filter));
        stage.Store.StartSession();
        Frame();
        Assert.False(stage.Store.HasUnread(stage.Chat.Tabs[2].Filter));
        // Read again: written by another client.
        File.WriteAllText(Path.Combine(_folder, "1.json"), "{\"Tabs\":[{\"Name\":\"Only\",\"Kinds\":[\"Say\"]}],\"Active\":0}");
        stage.Chat.Reload();
        Frame();
        Assert.Equal(["Only"], stage.Chat.Tabs.Select(t => t.Name));
        // Somebody holds it when it is to be read: the chat has the tabs of the beginning, and what is changed then goes over nothing; his own are back as soon as they can be read.
        string his = Path.Combine(_folder, "1.json");
        byte[] before = File.ReadAllBytes(his);
        using (File.Open(his, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            stage.Chat.Reload();
            Frame();
            Assert.Equal(4, stage.Chat.Tabs.Count);
            stage.Chat.NewTab(0);
            stage.Now += 1500;
            Frame();
            Assert.Equal(5, stage.Chat.Tabs.Count);
        }

        Assert.Equal(before, File.ReadAllBytes(his));
        stage.Chat.NewTab(0); // it is free again, and nobody has read it yet
        Assert.Equal(before, File.ReadAllBytes(his));
        stage.Now += 1500;
        Frame();
        Frame();
        Assert.Equal(["Only"], stage.Chat.Tabs.Select(t => t.Name));
        Assert.All(stage.Chat.Windows, static w => Assert.True(w.IsOpen));
        stage.Chat.NewTab(0);
        Assert.NotEqual(before, File.ReadAllBytes(his));

        // A folder that is a file cannot be written to: told, and the chat goes on.
        File.WriteAllText(Path.Combine(_folder, "file"), "");
        stage.Chat.TabsPath = _ => Path.Combine(_folder, "file", "tabs.json");
        stage.Chat.NewTab(0);
        Assert.StartsWith("Could not save chat tabs: ", stage.Chat.Error);
        Frame();
    });

    /// <summary>Another client writes the file of the tabs just when it is read: nothing is written over it, and a moment later they are there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TabsThatCannotBeReadForAMomentAreNotLost() => EnbInstalledInterfaceRig.With(rig =>
    {
        string path = Path.Combine(_folder, "held.json"), content = "{\"Tabs\":[{\"Name\":\"Mine\",\"Kinds\":[\"Say\"]}],\"Active\":0}";
        File.WriteAllText(path, content);
        using var stage = new Stage(rig, path, 1);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            stage.Chat.Open();
            Frame();
            Assert.Equal("General", stage.Chat.Tabs[0].Name);
            stage.Now += 5000;
            Frame();
            stage.Chat.NewTab(0);
            Assert.StartsWith("Could not save chat tabs: ", stage.Chat.Error);
        }
        // It can be read again, but nobody has yet: still nothing is written.
        stage.Chat.Save();
        Assert.Equal(content, File.ReadAllText(path));
        stage.Now += 999;
        Frame();
        Assert.Equal("General", stage.Chat.Tabs[0].Name);
        stage.Now += 1;
        Frame();
        Assert.Equal(["Mine"], stage.Chat.Tabs.Select(t => t.Name));
        stage.Chat.NewTab(0);
        Assert.Contains("Mine", File.ReadAllText(path));
        Assert.NotEqual(content, File.ReadAllText(path));
        // What is no file of tabs is written over.
        File.WriteAllText(path, "nothing");
        stage.Chat.Reload();
        stage.Chat.NewTab(0);
        Assert.Contains("General", File.ReadAllText(path));
    });

    [InstalledRetailFact]
    public void ItStandsClearOfThePlayersFrame() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "here.json"), 1);
        stage.Chat.Open();
        foreach (var (frame, cluster) in new[] { (new Rect(200, 600, 200, 60), 330d), (new Rect(200, 690, 200, 60), 330d), (new Rect(200, 500, 200, 60), 120d), (new Rect(900, 600, 100, 60), 330d) })
            foreach (bool rail in new[] { true, false })
            {
                EnbModernMeasures.EdgeRailHidden = rail;
                stage.Chat.Client.OwnLabels = new() { HidesStrip = rail };
                stage.Chat.Clearance = () => (frame, cluster, false);
                Frame();
                NextFixed.Is(stage.Chat.FirstPlace);
                Same(stage, $"{frame} {cluster}");
                // The bar of actions has the room under the frame: it stands over the frame when it would reach that.
                stage.Chat.Clearance = () => (frame, cluster, true);
                var over = stage.Chat.FirstPlace;
                Assert.True(over is { Width: >= 240, Height: > 100 } && over.Intersect(frame) is not { Width: > 0, Height: > 0 } && over.Y > 0, $"{frame} {over}");
                Assert.True(frame.X > 500 || over.Bottom < frame.Y, $"{frame} {over}");
            }
    });

    [InstalledRetailFact]
    public void QuietFramesMakeNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        var random = new Random(8);
        for (int i = 0; i < 300; i++) stage.Hear(Some(random));
        stage.Chat.Open();
        Frame();
        Leaves(stage.Chat.MenuOf(stage.Chat.Tabs[1])).Single(l => l.Path == "Move to a new window").Item.Run!();
        stage.Chat.Tabs[0].Filter.Channels.Add("Nobody");
        stage.Chat.Times = true;
        stage.Panel.Panel.Input140!.Open(false);
        stage.Panel.Panel.Ask(true, "Welcome\0"u8);
        for (int i = 0; i < 5; i++) Frame();
        Assert.Equal(2, stage.Chat.Windows.Count);
        EnbAllocations.None(300, () => EnbOwnInterface.Draw(null!));
        // The caret moves, the tabs fade and come back, the player scrolls.
        fixed (byte* text = "some words\0"u8) stage.Panel.Panel.Input140!.Text30->InsertText(text);
        int n = 0;
        void Moves()
        {
            stage.Panel.Panel.Input140!.Text30->Key(new EnbInputEvent { Key = (ushort)(n % 2 == 0 ? 0x25 : 0x27) });
            stage.Chat.Tabs[0].Filter.Scroll = n++ % 2;
            stage.Chat.Changed();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 8; i++) Moves();
        EnbAllocations.None(300, Moves);
        stage.Panel.Panel.Input140!.SetActive(false);
        stage.Point(new(stage.Desk.Size.Width - 1, 1));
        void Fades()
        {
            stage.Now += 40;
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 200; i++) Fades();
        Assert.Equal(0, stage.Chat.FadeLevel);
        stage.Chat.Touch();
        Frame();
        Assert.Equal(10, stage.Chat.FadeLevel);
        EnbAllocations.None(300, Fades);
        Assert.Equal(0, stage.Chat.FadeLevel);
        Frame();
    });

    [InstalledRetailFact]
    public void AHundredTimesLeaveNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig, Path.Combine(_folder, "tabs.json"), 1);
        for (int i = 0; i < 20; i++) stage.Hear(new(2, "line " + i));
        (long, int, int) Now() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSurfaceClass.LiveOfThread, stage.Desk.Surface.Textures);
        (long, int, int) first = default;
        for (int i = 0; i < 101; i++)
        {
            var chat = new EnbOwnChat(stage.Desk, stage.Store, stage.Panel.Client);
            chat.Open();
            Frame();
            Leaves(chat.MenuOf(chat.Tabs[1])).Single(l => l.Path == "Move to a new window").Item.Run!();
            Frame();
            Assert.Equal(2, chat.Windows.Count);
            chat.Close();
            Assert.False(EnbOwnInterface.HasMouse);
            chat.Open();
            Frame();
            var windows = chat.Windows.ToArray();
            chat.Dispose();
            Assert.DoesNotContain(windows, w => w.IsOpen);
            stage.Now += EnbOwnSurface.KeptFor + 1;
            rig.Pass(EnbOwnSurface.KeptFor + 1);
            stage.Desk.Surface.Begin(stage.Desk.Size, 1);
            stage.Desk.Surface.End();
            rig.Assets.Dx8!.SetTexture(0, null);
            if (i == 0) first = Now();
        }
        Assert.Equal(first, Now());
    });
}
