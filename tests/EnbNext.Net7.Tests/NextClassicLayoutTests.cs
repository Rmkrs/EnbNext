using System.Numerics;
using System.Reflection;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using SDL;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of retail's interface where the profile of the player has them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClassicLayoutTests : IDisposable
{
    private readonly EnbOptionPagesTests _around = new();
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-classic-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _around.Dispose();
        Directory.Delete(_root, true);
        var left = EnbUiLayeredSortList.Placed;
        EnbUiLayeredSortList.Placed = null;
        Assert.Null(left);
    }

    private EnbUiLayoutProfiles Profile(params (EnbUiGroup Part, EnbUiPlacement At)[] places)
    {
        var layout = new EnbUiLayoutProfiles(Path.Combine(_root, Guid.NewGuid().ToString("N") + ".json"));
        layout.SetContext(false, new(640, 480));
        layout.Begin();
        layout.Create("Mine", false);
        foreach (var (part, at) in places) layout.Set(part, at);
        Assert.True(layout.Save(), layout.Error);
        return layout;
    }

    // Asks the camera of a window that is being drawn about each piece: whether the port leaves it out (EnbMeshClass.Render, EnbInterfaceElementRenderObj), and where it comes to lie on the screen (0 to 1, down).
    private sealed class Judge(Vector2 min, Vector2 max) : EnbRenderObjClass
    {
        public readonly List<EnbAABoxClass> Pieces = [];
        public readonly List<(bool Out, Vector2 From, Vector2 To)> Said = [];

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            Said.Clear();
            rinfo.Camera.UpdateProjection();
            rinfo.Camera.GetProjectionBounds(out var low, out var high);
            foreach (var box in Pieces)
            {
                Vector2 Of(float x, float y)
                {
                    var plane = min + new Vector2((x + 320f) / 640f, (y + 240f) / 480f) * (max - min);
                    return new((plane.X - low.X) / (high.X - low.X), (high.Y - plane.Y) / (high.Y - low.Y));
                }

                var (c, e) = (box.Center, box.Extent);
                Said.Add((rinfo.Camera.Frustum.TestBox(box) == 1, Of(c.X - e.X, c.Y + e.Y), Of(c.X + e.X, c.Y - e.Y)));
            }
        }

        public override void GetObjectBox(ref EnbAABoxClass box) => (box.Center, box.Extent) = (default, new Vector3(1f, 1f, 0f));
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>Each piece of each window of the original interface, larger and smaller, at each edge and in each corner: what the player saw before is drawn there too, whole or cut by the edge of the screen alone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingOfAWindowIsLostAtTheEdge() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var session = NextTypingTests.Enters(client, false);
        var view = session.MainView1354!;
        view.Camera20!.GetProjectionBounds(out var min, out var max);
        var list = view.GetSortList()!;
        var windows = (EnbPlayerWindows)session.Player1284!;
        HashSet<EnbUiGroup> done = [];
        int asked = 0;
        LookAtAll();
        foreach (int which in (int[])[EnbPlayerWindows.Cargo, EnbPlayerWindows.Equipment, EnbPlayerWindows.Character, EnbPlayerWindows.Map])
        {
            Assert.True(windows.Open(which));
            client.Until(() => windows.IsOpen(which), "window " + which);
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented > shown + 40, "it stands still");
            LookAtAll();
            windows.CloseAll();
            client.Until(() => !windows.IsAnyOpen, "closed");
        }

        Assert.Superset(new HashSet<EnbUiGroup> { EnbUiGroup.Cockpit, EnbUiGroup.Scanner, EnbUiGroup.Chat, EnbUiGroup.Cargo, EnbUiGroup.Equipment, EnbUiGroup.Character, EnbUiGroup.Map }, done);
        Assert.True(asked > 10000, asked + " of " + string.Join(" ", done));

        static void Add(EnbRenderObjClass robj, Judge to)
        {
            if (robj is EnbMeshClass or EnbInterfaceElementRenderObj) to.Pieces.Add(robj.GetBoundingBox());
            for (int i = 0; i < robj.GetNumSubObjects(); i++)
                if (robj.GetSubObject(i) is { } piece)
                {
                    Add(piece, to);
                    piece.ReleaseRef();
                }
        }

        // The parts that are there now and were not before.
        void LookAtAll()
        {
            Dictionary<EnbUiGroup, (EnbInterfaceWindow Window, Judge Judge)> parts = [];
            list.RenderObjMap.Visit((robj, layer) =>
            {
                if (layer?.Interface is not EnbInterfaceWindow window || EnbOwnClassicLayout.PartOf(window) is var part && (part == EnbUiGroup.None || done.Contains(part))) return;
                if (!parts.TryGetValue(part, out var of)) parts[part] = of = (window, new(min, max));
                Add(robj, of.Judge);
            });
            void Draw()
            {
                foreach (var (window, judge) in parts.Values)
                {
                    judge.Said.Clear();
                    list.UiMap.Find(window)!.Value!.Add(judge, 5);
                }

                view.Render(true);
            }

            Draw();
            var before = parts.ToDictionary(static p => p.Key, static p => p.Value.Judge.Said.ToArray());
            foreach (var part in parts.Keys.Where(p => before[p].All(static s => s.Out)).ToArray()) parts.Remove(part);
            foreach (double scale in (double[])[.5, 1, 1.1, 1.3, 1.5, 2])
                foreach (double x in (double[])[0, .5, 1])
                    foreach (double y in (double[])[0, .5, 1])
                    {
                        // Each part with its own edge at that edge of the screen.
                        var classic = new EnbOwnClassicLayout(Profile([.. parts.Select(p =>
                        {
                            var seen = before[p.Key].Where(static s => !s.Out).ToArray();
                            double left = Math.Max(0, seen.Min(static s => s.From.X)), right = Math.Min(1, seen.Max(static s => s.To.X)), top = Math.Max(0, seen.Min(static s => s.From.Y)), bottom = Math.Min(1, seen.Max(static s => s.To.Y));
                            return (p.Key, new EnbUiPlacement(x * (1 - (right - left) * scale) - left * scale, y * (1 - (bottom - top) * scale) - top * scale, scale));
                        })]));
                        classic.Step();
                        Draw();
                        foreach (var (part, (_, judge)) in parts)
                            for (int i = 0; i < judge.Pieces.Count; i++)
                            {
                                var (was, now) = (before[part][i], judge.Said[i]);
                                bool isThere = now.To.X > 0 && now.From.X < 1 && now.To.Y > 0 && now.From.Y < 1;
                                if (was.Out || !isThere) continue;
                                asked++;
                                Assert.False(now.Out, $"{part} at {scale:p0}, {x} {y}: piece {i} from {now.From} to {now.To} is left out");
                            }

                        classic.Leave();
                    }

            done.UnionWith(parts.Keys);
        }
    });

    // Tells where a point of the interface's plane comes to lie on the screen (0 to 1, down) while it is drawn.
    private sealed class Probe(Vector3 at, (Vector2 Min, Vector2 Max) whole) : EnbRenderObjClass
    {
        public Vector2? Seen;

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            rinfo.Camera.GetProjectionBounds(out var min, out var max);
            var plane = whole.Min + new Vector2((at.X + 320f) / 640f, (at.Y + 240f) / 480f) * (whole.Max - whole.Min); // the camera stands before the middle, and the whole plane is the screen
            Seen = new((plane.X - min.X) / (max.X - min.X), (max.Y - plane.Y) / (max.Y - min.Y));
        }

        public override void GetObjectBox(ref EnbAABoxClass box) => (box.Center, box.Extent) = (default, new Vector3(1f, 1f, 0f));
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    private static Vector2 Drawn(Stage s, EnbInterfaceWindow window, Vector3 at)
    {
        s.View.Camera20!.GetProjectionBounds(out var min, out var max);
        var probe = new Probe(at, (min, max));
        s.View.UpdateView();
        s.View.GetSortList()!.UiMap.Find(window)!.Value!.Add(probe, 5);
        s.View.Render(true);
        return Assert.NotNull(probe.Seen);
    }

    private static void Near(EnbUiPoint expected, Vector2 there, string what) => Assert.True(Math.Abs(expected.X - there.X) < 1e-4 && Math.Abs(expected.Y - there.Y) < 1e-4, $"{what}: {expected}, there {there}");

    /// <summary>A window with a place is drawn there, as the earlier client's formula has it (EnbUiPlacement.Apply), and has the mouse there and not where retail has it; the others and one without a place stay; the camera is as before, and so is everything when the profile is gone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWindowIsSeenAndPressedWhereItWasPut() => With(s =>
    {
        var mouse = new NextModernChatTests.Mouse();
        EnbInputHandlers.Mouse = mouse;
        s.Client.Mouse = new EnbInterfaceMouse(s.Client); // the frame of the window has the mouse where the button was
        var page = Page<EnbOptionSliderWindow>(s, 5);
        var ok = (EnbRenderObjectGadget)page.Button(EnbOptionSliderWindow.Ok)!;
        var center = ok.Object30!.GetBoundingBox().Center;
        EnbUiPoint retail = new((center.X + 320) / 640, (240 - center.Y) / 480);
        bool Under(EnbUiPoint at)
        {
            (mouse.X, mouse.Y) = ((float)at.X, (float)at.Y);
            EnbGadget.RunInput(s.View.Gadgets2C!);
            return s.View.Gadgets2C!.UnderMouse3C.AsSpan().Contains(ok);
        }

        s.View.Camera20!.GetProjectionBounds(out var min, out var max);
        Near(retail, Drawn(s, page, center), "without a profile");
        Assert.True(Under(retail));
        Assert.Null(EnbUiLayeredSortList.Placed);
        foreach (var at in (EnbUiPlacement[])[new(.1, -.2, 1.5), new(-.05, .1, .5), new(.2, 0, 1)])
        {
            var classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Options, at)));
            classic.Step();
            var there = at.Apply(retail, new(1, 1));
            Near(there, Drawn(s, page, center), at.ToString());
            Near(retail, Drawn(s, s.Panel, center), "the chat stays");
            Assert.True(Under(there), at.ToString());
            Assert.False(Under(retail), at.ToString());
            s.View.Camera20.GetProjectionBounds(out var low, out var high);
            Assert.Equal((min, max), (low, high));
            EnbOwnClassicLayout.GetMouse(page, out float x, out float y);
            Near(at.Inverse(retail, new(1, 1)), new(x, y), "the mouse");
            EnbOwnClassicLayout.GetMouse(s.Panel, out x, out y);
            Near(retail, new(x, y), "the mouse for the chat");
            EnbAllocations.None(50, () =>
            {
                classic.Step();
                EnbGadget.RunInput(s.View.Gadgets2C!);
            });
            classic.Leave();
            Assert.Null(EnbUiLayeredSortList.Placed);
            Near(retail, Drawn(s, page, center), "gone");
            Assert.True(Under(retail));
        }
    });

    private sealed class Held : EnbKeyboardHandler
    {
        public int Key;
        public override bool Query(int key, int withModifiers) => key == Key;
    }

    /// <summary>A list that is open shuts with a button held beside it, and not with one held on its text where that is now.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AListIsOpenWhereItWasPut() => With(s =>
    {
        var (mouse, keys, before) = (new NextModernChatTests.Mouse(), new Held(), EnbInputHandlers.Keyboard);
        (EnbInputHandlers.Mouse, EnbInputHandlers.Keyboard) = (mouse, keys);
        try
        {
            var menu = ((EnbChatPanel)s.Panel).MenusC0[2]!;
            EnbUiPlacement at = new(.2, .15, 1.25);
            var classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Chat, at)));
            classic.Step();
            var center = ((EnbRenderObjectGadget)menu.TitleD4).Object30!.GetBoundingBox().Center;
            EnbUiPoint retail = new((center.X + 320) / 640, (240 - center.Y) / 480), here = at.Apply(retail, new(1, 1));
            void Opens()
            {
                keys.Key = 0;
                menu.OnAction(1);
                for (int i = 0; i < 300 && menu.StateC8 != EnbComboBox.Way.Open; i++)
                {
                    s.Client.FrameTime += 16;
                    menu.Step();
                }

                Assert.Equal(EnbComboBox.Way.Open, menu.StateC8);
                keys.Key = 1;
            }

            Opens();
            (mouse.X, mouse.Y) = ((float)here.X, (float)here.Y);
            menu.Step();
            Assert.Equal(EnbComboBox.Way.Open, menu.StateC8);
            (mouse.X, mouse.Y) = ((float)retail.X, (float)retail.Y);
            menu.Step();
            Assert.Equal(EnbComboBox.Way.Shuts, menu.StateC8);
            classic.Leave();
        }
        finally { EnbInputHandlers.Keyboard = before; }
    });

    private sealed class Inner : EnbSimpleSceneClass
    {
        public (Vector2 From, Vector2 To, Vector2 Min, Vector2 Max)? Seen;

        public override void CustomizedRender(ref EnbRenderInfoClass rinfo, EnbDX8Wrapper dx8)
        {
            rinfo.Camera.GetProjectionBounds(out var min, out var max);
            Seen = (rinfo.Camera.ViewportMin, rinfo.Camera.ViewportMax, min, max);
        }
    }

    /// <summary>The scenes in a window (a face, a ship, the map) go with it, each with its part of the screen; what lies beyond the edge is cut off, of the picture as of the screen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheScenesInItGoWithIt() => With(s =>
    {
        var page = Page<EnbOptionSliderWindow>(s, 5);
        var (scene, camera) = (new Inner(), new EnbCameraClass { ViewportMin = new(.2f, .5f), ViewportMax = new(.4f, .6f) });
        camera.SetProjectionBounds(new(-1f, -2f), new(1f, 2f));
        var sort = new EnbLocalInterfaceSort(page);
        Assert.True(((EnbClientUiView)s.View.View1C!).AddPipScene(scene, camera, 0f, 5));
        sort.Close();
        void Is(Vector2 from, Vector2 to, Vector2 min, Vector2 max, string what)
        {
            scene.Seen = null;
            s.View.UpdateView();
            s.View.Render(true);
            var seen = Assert.NotNull(scene.Seen);
            Assert.True((seen.From - from).Length() + (seen.To - to).Length() + (seen.Min - min).Length() + (seen.Max - max).Length() < 1e-4f, $"{what}: {seen}");
            camera.GetProjectionBounds(out var low, out var high);
            Assert.Equal((new Vector2(.2f, .5f), new Vector2(.4f, .6f), new Vector2(-1f, -2f), new Vector2(1f, 2f)), (camera.ViewportMin, camera.ViewportMax, low, high));
        }

        Is(new(.2f, .5f), new(.4f, .6f), new(-1f, -2f), new(1f, 2f), "without a profile");
        var classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Options, new(.1, -.2, 1.5))));
        classic.Step();
        Is(new(.4f, .55f), new(.7f, .7f), new(-1f, -2f), new(1f, 2f), "larger");
        classic.Leave();
        Is(new(.2f, .5f), new(.4f, .6f), new(-1f, -2f), new(1f, 2f), "gone");
        classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Options, new(.7, -.55, 1))));
        classic.Step();
        Is(new(.9f, 0f), new(1f, .05f), new(-1f, -2f), new(0f, 0f), "half of it beyond the right edge and the upper one");
        classic.Leave();
        classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Options, new(-.3, .45, 1))));
        classic.Step();
        Is(new(0f, .95f), new(.1f, 1f), new(0f, 0f), new(1f, 2f), "half of it beyond the left edge and the lower one");
        classic.Leave();
        classic = new EnbOwnClassicLayout(Profile((EnbUiGroup.Options, new(1, 0, 1))));
        classic.Step();
        scene.Seen = null;
        s.View.UpdateView();
        s.View.Render(true);
        Assert.Null(scene.Seen);
        classic.Leave();
        ((EnbClientUiView)s.View.View1C!).RemovePipScene(scene);
    });

    /// <summary>What is no part of the layout, each with the reason. A window that is in neither list is red here.</summary>
    private static readonly Dictionary<string, string> s_none = new()
    {
        ["EnbAvatarCustomiseInterface"] = "the whole screen", ["EnbAvatarInterface"] = "the whole screen", ["EnbClassInterface"] = "the whole screen", ["EnbEndScreen"] = "the whole screen", ["EnbLoginInterface"] = "the login", ["EnbNextLoginInterface"] = "the login",
        ["EnbNextComposeWindow"] = "the login", ["EnbNextImportWindow"] = "the login", ["EnbShardInterface"] = "the login", ["EnbShipCreationInterface"] = "the whole screen", ["EnbHotKeyWindow"] = "keys alone", ["EnbNextKeyWindow"] = "keys alone", ["EnbStartMenu"] = "the start",
        ["EnbAvatarPurchaseInterface"] = "the whole screen, a terminal", ["EnbShipPurchaseInterface"] = "the whole screen, a terminal", ["EnbStationRoom"] = "the room itself",
        ["EnbQuestionWindow"] = "a question in the middle", ["EnbPopupWindow"] = "at the mouse", ["EnbAvatarDialog"] = "a question in the middle", ["EnbTextEntryWindow"] = "a question in the middle", ["EnbStationPlayerMenu"] = "at the mouse", ["EnbSymbolChatMenu"] = "at the mouse",
        ["EnbChatReplyMenu"] = "at the mouse", ["EnbComboBox"] = "with the window it belongs to", ["EnbLineDisplay"] = "over the whole screen", ["EnbFrameRateWindow"] = "a line of the developers", ["EnbNetworkStatisticsWindow"] = "a line of the developers", ["EnbDebrisWindow"] = "dust before the ship",
        ["EnbAnalyzeWindow"] = "a terminal", ["EnbJobWindow"] = "a terminal", ["EnbManufacturingWindow"] = "a terminal", ["EnbRefineryWindow"] = "a terminal", ["EnbSkillTrainingWindow"] = "a terminal", ["EnbStationNewsWindow"] = "a terminal", ["EnbTalkWindow"] = "a talk",
        ["EnbSkillPage"] = "with the character's", ["EnbSkillWindow"] = "with the character's", ["EnbPlayerSheetWindow"] = "with the character's", ["EnbMissionWindow"] = "with the character's", ["EnbFactionWindow"] = "with the character's", ["EnbFactionPanelWindow"] = "with the character's",
        ["EnbSkillInfoWindow"] = "at the mouse", ["EnbItemExaminationWindow"] = "at the mouse", ["EnbPartsInventoryWindow"] = "with the terminal it belongs to", ["EnbSpaceTalkWindow"] = "a talk", ["EnbVendorWindow"] = "a terminal",
        ["EnbPlayerTradeWindow"] = "a trade, which today's has in the middle too", ["EnbPlayerWindows"] = "nothing to see: it holds the others",
    };

    /// <summary>Every window there is has its part, or stands in the list; every part of the earlier client's editor for the classic interface has a window.</summary>
    [Fact]
    public void EveryWindowHasItsPart()
    {
        var local = typeof(EnbInterfaceWindow).GetField(nameof(EnbInterfaceWindow.Local78))!;
        List<string> without = [];
        HashSet<EnbUiGroup> parts = [];
        foreach (var type in typeof(EnbInterfaceWindow).Assembly.GetTypes().Where(static t => t.IsSubclassOf(typeof(EnbInterfaceWindow)) && !t.IsAbstract))
        {
            var window = (EnbInterfaceWindow)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            GC.SuppressFinalize(window);
            local.SetValue(window, window);
            var part = EnbOwnClassicLayout.PartOf(window);
            if (part == EnbUiGroup.None) without.Add(type.Name);
            else
            {
                parts.Add(part);
                Assert.False(s_none.ContainsKey(type.Name), type.Name + " is in the list and has a part");
            }
        }

        Assert.True(s_none.Keys.ToHashSet().SetEquals(without), $"neither: {string.Join(" ", without.Except(s_none.Keys))}; not there: {string.Join(" ", s_none.Keys.Except(without))}");
        var editor = typeof(EnbUiLayoutEditor);
        foreach (string list in (string[])["DockedSpace", "RetailSpace"])
            foreach (var part in (EnbUiGroup[])editor.GetField(list, BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!)
                Assert.True(parts.Contains(part) || part is EnbUiGroup.Multibox or EnbUiGroup.DamageMeter or EnbUiGroup.Utility, part.ToString()); // Next's own
    }

    /// <summary>In the whole client, with Next's file and the mouse as Windows sends it: the chat stands where the profile has it and its menu opens there, not where it was; in a station it has the other place of the profile.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InTheWholeClient() => EnbHostLoopTests.Alone(server =>
    {
        EnbUiPlacement space = new(.2, .15, 1.25), station = new(.1, -.05, .75);
        using var client = new Whole(_root, server, before: client =>
        {
            var today = new EnbUiLayoutProfiles(Path.Combine(client.Folder, "ui-layouts.json"));
            today.Begin();
            today.Create("Mine", false);
            today.Set(EnbUiGroup.Chat, space);
            today.SetContext(true, new(1024, 768));
            today.Set(EnbUiGroup.Chat, station);
            Assert.True(today.Save(), today.Error);
            Directory.CreateDirectory(Path.Combine(client.Folder, "all-characters"));
            File.WriteAllText(Path.Combine(client.Folder, "settings-scopes.json"), "{\"Navigation\":true}");
            File.WriteAllText(Path.Combine(client.Folder, "all-characters", "navigation.json"), "{\"LayoutProfile\":\"" + today.Selected!.Id + "\"}");
        });
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.SetMode(0);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        var (surface, chat) = (client.Surface, (EnbChatPanel)session.ChatPanel!);
        Assert.NotNull(EnbUiLayeredSortList.Placed);
        void Click(EnbUiPoint at)
        {
            var (x, y) = ((float)(at.X * surface.PixelWidth), (float)(at.Y * surface.PixelHeight));
            (surface.X, surface.Y) = (x, y);
            foreach (var type in new[] { SDL_EventType.SDL_EVENT_MOUSE_MOTION, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP })
            {
                SDL_Event e = default;
                e.type = (uint)type;
                if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (x, y);
                else (e.button.button, e.button.down, e.button.x, e.button.y, e.button.clicks) = (1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, x, y, 1);
                surface.Events.Enqueue(e);
                client.Until(() => surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
                int shown = surface.Presented;
                client.Until(() => surface.Presented >= shown + 3, "the pictures behind it");
            }
        }

        const int Options = 2; // the third of its menus
        var button = ((EnbRenderObjectGadget)chat.MenusC0[Options]!.TitleD4).Object30!.GetBoundingBox().Center;
        EnbUiPoint retail = new((button.X + 320) / 640, (240 - button.Y) / 480), here = space.Apply(retail, new(1, 1));
        Assert.False(chat.MenusC0[Options]!.IsMenu114 && chat.MenusC0[Options]!.StateC8 == EnbComboBox.Way.Open);
        Click(retail);
        Assert.NotEqual(EnbComboBox.Way.Open, chat.MenusC0[Options]!.StateC8);
        Click(here);
        client.Until(() => chat.MenusC0[Options]!.StateC8 == EnbComboBox.Way.Open, "its menu");
        client.Host.End();
    });
}
