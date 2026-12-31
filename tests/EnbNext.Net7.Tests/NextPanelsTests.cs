using System.Numerics;
using System.Reflection;
using EnbNext.App;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The tracker of missions on the ported client beside the earlier client's (EnbMissionTracker), its button in the client's window of the missions, and all of Next's panels at once.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextPanelsTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly EnbQualityOfLifeOptions s_on = new(MissionTracker: true, WaypointArrow: true, MapMarkers: true, MapSectorShading: true);
    private readonly NextModernMapTests _around = new();
    public void Dispose() => _around.Dispose();

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly EnbOwnMissionTracker Window;
        public EnbSClient Client => Pair.World.Client;
        public EnbNextMissions Missions => Pair.Play.Missions;
        public List<int> Tracked => Missions.Book.Of(555, true)!;

        public Both(Rig rig)
        {
            Pair = new(rig, 1, NextModernMapTests.Sector);
            Plays(555);
            if (Client.LocalPlayer.Player == null) Client.LocalPlayer.Initialize(9);
            Window = Missions.Show(Pair.Desk);
            Pair.Play.Waypoints.Show(Pair.Desk);
            Take(s_on);
            Pair.Point(new(1, 1));
        }

        // As the client keeps the number of the server and of Next's file.
        public void Plays(uint character) => Client.AvatarId = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(character);

        public void Take(EnbQualityOfLifeOptions options)
        {
            Pair.Play.Take(options);
        }

        public static EnbAuxDataObject* List(EnbSClient client) => &((EnbLocalPlayerAuxData*)client.LocalPlayer.Player)->Missions;
        public EnbMissionAuxData* At(int place) => (EnbMissionAuxData*)List(Client)->Begin[place];

        /// <summary>A mission as the server tells it.</summary>
        public EnbMissionAuxData* Give(int place, int id, string name, int began, params string[] steps)
        {
            List(Client)->Property.State = 1;
            var mission = At(place);
            NextOwnWorld.Set(&mission->ID, id);
            NextOwnWorld.Set(&mission->Name, name);
            NextOwnWorld.Set(&mission->StartTime, began);
            NextOwnWorld.Set(&mission->Stage, 1);
            NextOwnWorld.Set(&mission->StageCount, steps.Length);
            NextOwnWorld.Set(&mission->IsTimed, (byte)0);
            NextOwnWorld.Set(&mission->IsComplete, (byte)0);
            for (int i = 0; i < steps.Length; i++) NextOwnWorld.Set(&((EnbMissionStageAuxData*)mission->Stages.Begin[i])->Text, steps[i]);
            return mission;
        }

        public void Frame()
        {
            Pair.Play.Step();
            Pair.Pass();
        }

        public void Move(EnbUiPoint at)
        {
            Pair.Point(at);
            Frame();
        }

        public void Click(EnbUiPoint at, bool right = false)
        {
            Move(at);
            ushort key = right ? (ushort)2 : (ushort)1;
            Assert.True(Pair.Put(key));
            Pair.Put(key, 0x1000);
            Frame();
        }

        public void Dispose()
        {
            Pair.Play.Leave();
            Client.LocalPlayer.Destroy();
            Pair.Dispose();
        }
    }

    private static void With(Action<Both> body) => Rig.With(rig =>
    {
        using var both = new Both(rig);
        body(both);
    });

    private static void Same(Both both, string what)
    {
        both.Frame();
        NextFixed.Is(both.Window.IsOpen, both.Window.Bounds);
        var ours = both.Window.Hits.Where(h => h.Part == EnbOwnMissionTracker.Mission).ToList();
        NextFixed.Window(what, both.Window);
        NextFixed.Is(ours.Select(h => h.Index));
        var words = both.Window.Elements.OfType<EnbOwnIcon>().ToList();
        NextFixed.Is(words.Count);
        Assert.Equal(both.Missions.HasBackground ? 1 : 0, both.Window.Elements.OfType<EnbInterfaceTextElement>().Count());
    }

    /// <summary>Its place, its lines, the light, a drag, the clicks, with and without its back, in both looks.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItLooksAsTodays() => With(both =>
    {
        var opened = new List<int>();
        both.Missions.Opened = opened.Add;
        both.Give(0, 500, "The first one", 10, "Fly to <b>Luna</b> and look for the captain of the freighter who has not been heard of since the last convoy left the station a week ago, as they say.", "Then come back.");
        var timed = both.Give(3, 501, "One with a name that is much too long to stand in one line beside its time", 30, "Short.");
        both.Give(1, 502, "Not followed", 20, "Nothing");
        NextOwnWorld.Set(&timed->IsTimed, (byte)1);
        timed->ExpirationTime.Value = both.Client.FrameTime + 125_500;
        both.Frame();
        Assert.False(both.Window.IsOpen);
        both.Tracked.AddRange([500, 501, 777]);
        Same(both, "two");
        Assert.Equal([(500, "The first one", ""), (501, "One with a name that is much too long to stand in one line beside its time", "0:02")], both.Missions.Entries.Select(e => (e.Id, e.Name, e.Timer)));
        Assert.StartsWith("(1/2) Fly to Luna and look", both.Missions.Entries[0].Step);
        foreach (int id in new[] { 501, 500 })
        {
            both.Move(both.Window.Hits.Single(h => h.Index == id && h.Part == EnbOwnMissionTracker.Mission).Bounds.Center);
            Assert.Equal((EnbOwnMissionTracker.Mission, id), both.Window.Hover);
            Same(both, "light");
        }

        Assert.StartsWith("The first one\n\n(1/2) Fly to Luna", both.Window.Tip);
        Assert.EndsWith("\n\nLeft-click: point the waypoint arrow at it\nRight-click: stop tracking\nDrag: move the tracker", both.Window.Tip);

        // Dragged; a small shake is a click.
        var from = both.Window.Bounds.Center;
        both.Move(from);
        both.Pair.Put(1);
        both.Move(new(from.X - 200, from.Y + 50));
        both.Pair.Put(1, 0x1000);
        both.Move(new(1, 1));
        Same(both, "moved");
        Assert.True(both.Pair.Kept.At.ContainsKey("MissionTracker"));
        both.Take(s_on with { MissionTrackerBackground = false, ModernUi = true });
        both.Move(new(2, 1));
        Same(both, "without its back");
        both.Click(both.Window.Hits.Single(h => h.Index == 501).Bounds.Center);
        Assert.Equal([501], opened);
        both.Move(new(both.Window.Bounds.Center.X, both.Window.Hits.Single(h => h.Index == 501).Bounds.Center.Y + 1));
        Assert.EndsWith("Left-click: show its details\nRight-click: stop tracking\nDrag: move the tracker", both.Window.Tip);
        both.Click(both.Window.Hits.Single(h => h.Index == 501).Bounds.Center, right: true);
        Assert.Equal([500, 777], both.Tracked);
        both.Move(new(1, 1));
        Same(both, "one");
        both.Take(s_on with { MissionTracker = false });
        both.Frame();
        Assert.False(both.Window.IsOpen);
    });

    /// <summary>What is said of a mission: its step and how long there is, as the client's own window says it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatItSays() => With(both =>
    {
        var mission = both.Give(0, 500, "One", 10, "First.", "Second.");
        both.Tracked.Add(500);
        string Now()
        {
            both.Frame();
            return both.Missions.Entries.Count == 0 ? "nothing" : both.Missions.Entries[0].Step + "|" + both.Missions.Entries[0].Timer;
        }

        Assert.Equal("(1/2) First.|", Now());
        NextOwnWorld.Set(&mission->Stage, 2);
        Assert.Equal("(2/2) Second.|", Now());
        NextOwnWorld.Set(&mission->Stage, 25);
        Assert.Equal("(25/2) |", Now());
        NextOwnWorld.Set(&mission->Stage, 1);
        NextOwnWorld.Set(&mission->StageCount, 0);
        Assert.Equal("(1) First.|", Now());
        uint time = both.Client.FrameTime;
        NextOwnWorld.Set(&mission->IsTimed, (byte)1);
        mission->ExpirationTime.Value = time + 3_600_000;
        Assert.Equal("(1) First.|1:00", Now());
        var stage = (EnbMissionStageAuxData*)mission->Stages.Begin[0];
        NextOwnWorld.Set(&stage->IsTimed, (byte)1);
        foreach (var (left, said) in new[] { (59_999, "59 secs"), (60_000, "0:01"), (119_999, "0:01"), (3_660_000, "1:01"), (999, "0 secs"), (0, ""), (-5, "") })
        {
            mission->StageExpirationTime.Value = time + left;
            Assert.Equal("(1) First.|" + said, Now());
        }

        // Another sector: while it loads it stands still, and in a station it is there only when the player wants it so.
        both.Client.IsLoading = true;
        NextOwnWorld.Set(&mission->StageCount, 9);
        Assert.Equal("(1) First.|", Now());
        Assert.False(both.Window.IsOpen);
        NextOwnWorld.Set(&mission->StageCount, 0);
        both.Client.IsLoading = false;
        Assert.Equal("(1) First.|", Now());
        Assert.True(both.Window.IsOpen);
        var station = new Station();
        (both.Client.CockpitView135C, both.Client.ActiveView1350) = (station, station);
        Assert.True(both.Client.IsInAvatarPresentation);
        Assert.Equal("nothing", Now());
        both.Take(s_on with { MissionTrackerStations = true });
        Assert.Equal("(1) First.|", Now());
        both.Client.CockpitView135C = null;
        both.Client.ActiveView1350 = both.Client.MainView1354;
    });

    private sealed class Station : IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    /// <summary>What is over or gone leaves the list; what is new comes, when he wants it so, but not what he had when he came; each character has his own; all of it is kept.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhichAreFollowed() => With(both =>
    {
        int kept = 0;
        both.Missions.Book.Changed = () => kept++;
        both.Take(s_on with { MissionTrackerAutoTrack = true });
        both.Give(0, 500, "Had", 10, "A");
        both.Frame();
        Assert.Empty(both.Missions.Entries);
        both.Give(1, 501, "New", 20, "B");
        both.Give(2, 502, "Newer", 30, "C");
        both.Frame();
        Assert.Equal([501, 502], both.Tracked.Order());
        Assert.Equal(1, kept);
        both.Missions.Toggle(500);
        both.Frame();
        Assert.True(both.Missions.IsTracked(500));
        Assert.Equal(3, both.Missions.Entries.Count);
        NextOwnWorld.Set(&both.At(1)->IsComplete, (byte)1);
        both.Frame();
        Assert.False(both.Missions.IsTracked(501));
        NextOwnWorld.Set(&both.At(2)->Name, "");             // he gave it up
        both.Frame();
        Assert.Equal([500], both.Tracked);
        Assert.Equal(4, kept);

        // One that goes on is not new, nor is any without the option.
        var again = both.Give(3, 503, "Goes on", 40, "D", "E");
        NextOwnWorld.Set(&again->Stage, 2);
        both.Frame();
        both.Take(s_on);
        both.Give(4, 504, "Not asked for", 50, "F");
        both.Frame();
        Assert.Equal([500], both.Tracked);

        // The list is not there for a moment, and all are still followed.
        Both.List(both.Client)->Property.State = 0;
        both.Frame();
        Assert.Equal([500], both.Tracked);
        Assert.Empty(both.Missions.Entries);
        Both.List(both.Client)->Property.State = 1;
        both.Take(s_on with { MissionTrackerAutoTrack = true });
        both.Plays(556);
        both.Frame();
        Assert.Empty(both.Missions.Entries); // he had them when he came
        both.Missions.Toggle(504);
        both.Frame();
        Assert.Equal([504], both.Missions.Entries.Select(e => e.Id));

        // The third comes without any, and then gets one that the second has too.
        foreach (int place in (int[])[0, 1, 2, 3, 4]) NextOwnWorld.Set(&both.At(place)->Name, "");
        both.Plays(557);
        both.Frame();
        both.Give(0, 504, "His first", 60, "G");
        both.Frame();
        Assert.Equal([504], both.Missions.Entries.Select(e => e.Id));
        both.Take(s_on);
        both.Give(0, 500, "Had", 10, "A");
        both.Plays(555);
        both.Frame();
        Assert.Equal([500], both.Missions.Entries.Select(e => e.Id));

        string folder = Path.Combine(Path.GetTempPath(), "enbnext-tracked-" + Guid.NewGuid().ToString("N"));
        try
        {
            var log = new List<string>();
            var (mine, others) = (new NextTrackerFile(folder, log.Add), new NextTrackerFile(folder, log.Add));
            mine.Book.Of(555, true)!.Add(500);
            mine.Book.Changed!();
            others.Book.Of(556, true)!.AddRange([1, 2]);        // another client of his
            others.Book.Changed!();
            var read = System.Text.Json.JsonSerializer.Deserialize<Dictionary<uint, List<int>>>(File.ReadAllText(Path.Combine(folder, "mission-tracker.json")))!; // as it is read
            Assert.Equal([500], read[555]);
            Assert.Equal([1, 2], read[556]);
            Assert.Equal([1, 2], new NextTrackerFile(folder, log.Add).Book.Of(556)!);
            Assert.Empty(log);
        }
        finally { Directory.Delete(folder, true); }
    });

    /// <summary>A mission he had before and takes again is new, by the word of the client's own lines: after the list was empty, and when it begins again at once. One that is only told again is not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneThatIsTakenAgainIsNew() => With(both =>
    {
        both.Take(s_on with { MissionTrackerAutoTrack = true });
        both.Client.OwnMissions = both.Missions;
        var lines = new EnbLineDisplay(both.Client);
        void Told(byte before = 0)
        {
            var mission = both.Give(0, 500, "Job", 10, "A");
            mission->HasGivenNewMissionMessage.Value = before;
            Both.List(both.Client)->Property.State = mission->Stage.Property.State = 2;
            lines.Step();
            Both.List(both.Client)->Property.State = mission->Stage.Property.State = 1;
            both.Frame();
        }

        void Over()
        {
            NextOwnWorld.Set(&both.At(0)->IsComplete, (byte)1);
            both.Frame();
            Assert.Empty(both.Tracked);
        }

        Told();
        Assert.Empty(both.Tracked); // he had it when he came
        Over();
        NextOwnWorld.Set(&both.At(0)->Name, "");
        both.Frame();
        Told();
        Assert.Equal([500], both.Tracked);
        Over();
        Told();
        Assert.Equal([500], both.Tracked);
        both.Missions.Toggle(500);
        Told(1);
        Assert.Empty(both.Tracked);
        lines.Release();
    });

    /// <summary>The arrow goes to what the step names, the longest such name; else it is said that there is none.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickPointsTheArrow() => With(both =>
    {
        both.Pair.Add(new(70, 0, 300, 400, "Bastion"));
        both.Pair.Add(new(71, 0, 500, 600, "Xavier Bastion"));
        both.Pair.Add(new(72, 0, 700, 800, "Xavier"));
        both.Pair.Add(new(73, 1, 900, 100, "Xavier Bastion Pilot"));
        both.Give(0, 500, "Look", 10, "Go to the xavier bastion pilot's friend.");
        both.Give(1, 501, "Lost", 20, "Go to Nowhere at all.");
        both.Tracked.AddRange([500, 501]);
        both.Frame();
        both.Missions.Click(500);
        var active = both.Pair.Play.Waypoints.Book.Active!;
        Assert.Equal((1u, "Xavier Bastion", new Vector3(500, 600, 0)), (active.Sector, active.Label, active.Position));
        both.Missions.Click(501);
        Assert.Same(active, both.Pair.Play.Waypoints.Book.Active);
        Assert.Equal("No target for \"Lost\" found in this sector.", both.Pair.World.Client.Lines[^1]);
        int lines = both.Pair.World.Client.Lines.Count;
        both.Take(s_on with { WaypointArrow = false });
        both.Missions.Click(501);
        Assert.Equal(lines, both.Pair.World.Client.Lines.Count);
    });

    /// <summary>The button in the client's own window: only with Next's own beside the client, for a mission that goes on; nothing of it stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsWindowHasTheButton() => With(both =>
    {
        var client = both.Client;
        both.Give(0, 500, "One", 10, "First.");
        NextOwnWorld.Set(&both.Give(1, 501, "Over", 5, "Second.")->IsComplete, (byte)1);
        both.Frame();
        var window = new EnbMissionWindow(client);
        window.Load();
        window.SetView(both.Pair.World.View, false);
        client.OwnMissions = null;
        window.Open();
        Assert.Null(window.OwnTrack);
        Assert.False(window.OnAction(EnbMissionWindow.ActionOwnTrack));
        window.Close();
        client.OwnMissions = both.Missions;
        window.Open();
        window.Step();
        var button = window.OwnTrack!;
        Assert.True(!button.IsEnabled() && window.OwnWord!.IsHidden() && button.Object30!.IsHidden());
        Assert.False(window.OnAction(EnbMissionWindow.ActionOwnTrack));
        window.OnAction(1);
        window.Step();
        Assert.True(button.IsEnabled() && !window.OwnWord.IsHidden() && !button.Object30!.IsHidden());
        Assert.Equal("Track", Rig.TextOf(window.OwnWord));
        both.Pair.World.Sounds.Clear();
        // By events of the input: a click beside it, then on it and let go beside it.
        var pointer = EnbInputHandlers.Mouse;
        var at = button.Object30!.GetBoundingBox().Center;
        bool pressed = false;
        foreach (var (x, y, let) in new[] { (at.X, at.Y - 60f, false), (at.X, at.Y - 60f, true), (at.X, at.Y, false), (at.X, at.Y - 60f, true) })
        {
            var e = new EnbInputEvent { Key = 1, Flags = (ushort)(let ? 0x1000 : 0), X = (x + 320f) / 640f, Y = (240f - y) / 480f };
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(e.X, e.Y);
            EnbInputHandlers.PutEvent(ref e);
            var heard = EnbGadget.RunInput(both.Pair.World.View.Gadgets2C!);
            both.Pair.World.View.Dispatcher04.Dispatch(ref heard);
            Assert.Same(!let && y == at.Y ? button : null, EnbGadget.StickyLeft);
            Assert.Equal(y == at.Y || pressed ? [500] : [], both.Tracked); // at the press, as every button of retail
            pressed |= y == at.Y;
        }

        EnbInputHandlers.Mouse = pointer;
        window.Step();
        Assert.Equal([500], both.Tracked);
        Assert.Equal("Untrack", Rig.TextOf(window.OwnWord));
        Assert.Single(both.Pair.World.Sounds);

        // Below what gives it up, at the other side, and the word is in its middle.
        var (face, like, frame) = (button.Object30!.GetBoundingBox(), window.GiveUpE8!.Object30!.GetBoundingBox(), window.PanelAC!.GetSubObjectByName("NEW_FRAME01")!);
        var pane = frame.GetBoundingBox();
        frame.ReleaseRef();
        Assert.True(face.Center.X < like.Center.X && face.Center.Y < like.Center.Y && MathF.Abs(face.Extent.X - like.Extent.X) < .1f);
        Assert.InRange(face.Center.X - face.Extent.X, pane.Center.X - pane.Extent.X + 9, pane.Center.X - pane.Extent.X + 11);
        Assert.InRange(face.Center.Y - face.Extent.Y, pane.Center.Y - pane.Extent.Y + 9, pane.Center.Y - pane.Extent.Y + 11);
        var word = default(EnbAABoxClass);
        window.OwnWord.GetObjectBox(ref word);
        Assert.InRange(window.OwnWord.Transform.M14 + word.Center.X - face.Center.X, -1.1f, 1.1f);
        EnbAllocations.None(50, window.Step);
        window.OnAction(2);             // it is over
        window.Step();
        Assert.False(button.IsEnabled());
        window.OnAction(1);
        both.Take(s_on with { MissionTracker = false });
        window.Step();
        Assert.False(button.IsEnabled() || window.OnAction(EnbMissionWindow.ActionOwnTrack));
        both.Take(s_on);
        var (part, letters) = (button.Object30, window.OwnWord);
        window.Close();
        window.SetView(null, false);
        window.Release();
        Assert.True(part.Freed && letters.Freed);

        // One is chosen before the window had a frame.
        window = new EnbMissionWindow(client);
        window.Load();
        window.SetView(both.Pair.World.View, false);
        window.Open();
        window.OnAction(1);
        window.Step();
        Assert.True(window.OwnTrack!.IsEnabled() && !window.OwnTrack.Object30!.IsHidden());
        window.Close();
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>All of Next's panels on one client, in both looks: each is there and drawn, a quiet frame makes nothing, and nothing of them stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllAtOnce() => Rig.With(rig =>
    {
        (int Blocks, int Handles) Used() => ((int)EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
        // The world of the test keeps something of its own each time: that much, and nothing more.
        var (before, bare) = (Used(), 0);
        for (int round = 0; round < 3; round++)
        {
            using (new Pair(rig, 1, NextModernMapTests.Sector)) { }
            var now = Used();
            (bare, before) = (now.Blocks - before.Blocks, now);
        }

        for (int round = 0; round < 8; round++)
        {
            using (var both = new Both(rig))
            {
                var play = both.Pair.Play;
                play.Damage.Show(both.Pair.Desk);
                play.Damage.Options = new(ShowDamageMeter: true, EnableDamageMeter: true);
                both.Take(s_on with { ModernUi = round % 2 == 1 });
                play.Waypoints.Book.SetActive(new(1, "Saturn", new(3000, 2000, 100), "There"));
                both.Give(0, 500, "One", 10, "First.");
                both.Tracked.Add(500);
                play.Catalogue.Begin();
                both.Pair.World.Window.Open();
                both.Frame();       // the dialog ends with the sector: it is opened when the client knows this one
                play.Waypoints.Marks.Edit.Open(1, "Saturn", default, null, "Here", false);
                for (int i = 0; i < 5; i++) both.Frame();
                EnbOwnWindow[] windows = [play.Waypoints.Show(both.Pair.Desk), play.Damage.Show(both.Pair.Desk), both.Window, play.Waypoints.Dialog!];
                Assert.All(windows, w => Assert.True(w.IsOpen && w.Elements.Any(), w.Name));
                Assert.NotEmpty(both.Pair.Pip.OwnDrawing!.Pictures);
                while (!play.Catalogue.IsReady) play.Step();
                for (int i = 0; i < 40; i++)
                {
                    play.Step();
                    EnbOwnInterface.Draw(null!);
                }

                EnbAllocations.None(100, () =>
                {
                    play.Step();
                    EnbOwnInterface.Draw(null!);
                });
                play.Leave();
                Assert.All(windows, w => Assert.False(w.IsOpen, w.Name));
            }

            var now = Used();
            if (round > 3) Assert.Equal((before.Blocks + bare, before.Handles), now);
            before = now;
        }
    });
}
