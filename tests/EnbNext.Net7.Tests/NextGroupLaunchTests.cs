using System.Reflection;
using EnbNext.App;
using EnbNext.Client.Models;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;
using Known = EnbNext.Net7.Tests.NextMultiboxMenuTests.Characters;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>"My characters" on the ported client: the panel beside the earlier client's (EnbGroupLaunchPanel), who stands in it, which client shows it, who is invited, and a saved group taken up in the game.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextGroupLaunchTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const uint Me = NextOwnWorld.Player, Ann = 21, Bo = 22;
    private readonly NextModernMapTests _around = new();        // with the letters of the Modern UI
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-group-launch-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        _around.Dispose();
        Directory.Delete(_root, true);
    }

    // ---- the panel

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly EnbOwnMyCharacters Panel;
        public readonly Known Known = new();
        public readonly List<string> Said = [];
        public readonly List<(string? Heading, EnbModernMenuItem[] Entries)> Menus = [];
        public readonly bool IsModern;

        public Both(Rig rig, double scale, bool modern)
        {
            (Pair, IsModern) = (new(rig, scale, NextModernMapTests.Sector), modern);
            Panel = new(Pair.Desk, Known, () => IsModern);
            Pair.Point(new(1, 1));
        }

        public void Show(params EnbOwnCharacterRow[] rows)
        {
            Known.All = [.. rows];
            Known.Version++;
        }

        public void Frame()
        {
            Panel.Step();
            Pair.Pass();
        }

        public void Click(EnbUiPoint at, bool right = false)
        {
            Pair.Point(at);
            Frame();
            ushort key = right ? (ushort)2 : (ushort)1;
            Pair.Put(key);
            Pair.Put(key, 0x1000);
            Frame();
        }

        public void Dispose()
        {
            Panel.Close();
            Panel.Dispose();
            Pair.Dispose();
        }
    }

    private static void With(double scale, bool modern, Action<Both> body) => Rig.With(rig =>
    {
        using var both = new Both(rig, scale, modern);
        body(both);
    });

    private static bool Near(Rect a, Rect b, double by) => Math.Abs(a.X - b.X) < by && Math.Abs(a.Y - b.Y) < by && Math.Abs(a.Right - b.Right) < by && Math.Abs(a.Bottom - b.Bottom) < by;

    private static string Say(Rect r) => $"{r.X:0.##} {r.Y:0.##} {r.Width:0.##} {r.Height:0.##}";

    private static Rect? HitOf(Both both, int part, int index)
    {
        foreach (var hit in both.Panel.Hits) if ((hit.Part, hit.Index) == (part, index)) return hit.Bounds;
        return null;
    }

    private static void Same(Both both, string what)
    {
        both.Frame();
        Assert.True(both.Panel.IsOpen, what);
        NextFixed.Window(what, both.Panel);
    }

    private static readonly EnbOwnCharacterRow[] s_rows =
    [
        new("Jenna", "Online", "", "Luna\nIn space - Group leader"), new("Ann of the very long name", "Starting"), new("Bo", "Offline", "Client exited.", "", CanStart: true), new("Cy", "Failed", "No password.", "", CanStart: true),
        new("Di", "Waiting"), new("Ed", "Online", "", "Mars\nDocked - Not grouped", CanInvite: true, CanQuit: true),
    ];

    /// <summary>Its place, its rows, the buttons, the light, folded and not, in both looks.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1.0, false)]
    [InlineData(1.0, true)]
    [InlineData(1.5, true)]
    public void ItLooksAsTodays(double scale, bool modern) => With(scale, modern, both =>
    {
        both.Known.IsShown = false;
        both.Show(s_rows);
        both.Frame();
        Assert.False(both.Panel.IsOpen);
        both.Known.IsShown = true;
        Same(both, "all");
        for (int i = 0; i < s_rows.Length; i++)
        {
            both.Pair.Point(HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Center);
            Same(both, "on row " + i);
            Assert.Equal(i switch { 0 => "Jenna: Online\nLuna\nIn space - Group leader", 2 => "Bo: Offline", 3 => "Cy: Failed\nNo password.", 5 => "Ed: Online\nMars\nDocked - Not grouped", _ => s_rows[i].Name + ": " + s_rows[i].State }, both.Panel.Tip);
        }

        if (!modern)
        {
            // The colours of the five ways he can stand.
            var colours = Enumerable.Range(0, 6).Select(i => both.Panel.Elements.OfType<EnbOwnIcon>().First(w => HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Contains(w.Clip!.Value.Center)).Fill).ToArray();
            Assert.Equal((colours[0], colours[2]), (colours[5], colours[3]));
            Assert.Equal(4, colours.Distinct().Count());
            foreach (var hit in both.Panel.Hits.Where(static h => h.Part is EnbOwnMyCharacters.InviteOne or EnbOwnMyCharacters.InviteAll or EnbOwnMyCharacters.Fold).ToArray())
            {
                both.Pair.Point(hit.Bounds.Center);
                Same(both, "on a button " + hit.Part + " " + hit.Index);
                Assert.Equal(hit.Part switch { EnbOwnMyCharacters.InviteAll => "Invite all", EnbOwnMyCharacters.InviteOne => "Invite " + s_rows[hit.Index].Name, _ => null }, both.Panel.Tip);
            }

            for (int i = 0; i < 2; i++)
            {
                both.Click(HitOf(both, EnbOwnMyCharacters.Fold, 0)!.Value.Center);
                Assert.Equal(i == 0, both.Panel.IsFolded);
                both.Pair.Point(new(1, 1)); // a press takes the light away until the mouse moves
                Same(both, "folded " + i);
            }
        }

        // Some go, and the group has another name.
        both.Known.Title = "A group with a name that is longer than any of its members";
        both.Show(s_rows[..3]);
        both.Pair.Point(new(1, 1));
        Same(both, "fewer");
        both.Known.IsShown = false;
        both.Frame();
        Assert.False(both.Panel.IsOpen);
        EnbAllocations.None(200, () => both.Panel.Step());
    });

    /// <summary>The buttons and "Launch" on the right button in the client's own look: what the earlier client's says for the same click.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachClickIsTodays() => With(1, false, both =>
    {
        both.Show(s_rows);
        Same(both, "all");
        void Told(string what, params string[] expected)
        {
            Assert.Equal((what, string.Join(",", expected)), (what, string.Join(",", both.Known.Told)));
            both.Known.Told.Clear();
        }

        for (int i = 0; i < s_rows.Length; i++)
        {
            both.Click(HitOf(both, EnbOwnMyCharacters.InviteOne, i)!.Value.Center);
            Told("invite " + i, i == 5 ? ["invite 5"] : []);
            both.Click(HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Center);
            Told("row " + i);

            // The menu, and the click on it; then once more and beside it.
            for (int beside = 0; beside < 2; beside++)
            {
                both.Click(HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Center, right: true);
                var launch = HitOf(both, EnbOwnMyCharacters.Launch, 0)!.Value.Center;
                both.Pair.Point(launch);
                Same(both, "menu " + i);
                both.Click(beside == 0 ? launch : new(launch.X + 200, launch.Y));
                Told("launch " + i, s_rows[i].CanStart && beside == 0 ? ["start " + i] : []);
                Assert.Null(HitOf(both, EnbOwnMyCharacters.Launch, 0));
            }

            both.Click(HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Center, right: true);
            both.Click(HitOf(both, EnbOwnMyCharacters.Leave, 0)!.Value.Center);
            Told("quit " + i, s_rows[i].CanQuit ? ["quit " + i] : []);
        }

        both.Click(HitOf(both, EnbOwnMyCharacters.InviteAll, 0)!.Value.Center);
        Told("all", "invite -1");

        // The one the menu is about goes while it is open.
        both.Click(HitOf(both, EnbOwnMyCharacters.Row, 5)!.Value.Center, right: true);
        both.Show(s_rows[..5]);
        both.Frame();
        Assert.Null(HitOf(both, EnbOwnMyCharacters.Launch, 0));

        // Another one comes in above him, and he is meant all the same.
        both.Show(s_rows);
        both.Frame();
        both.Click(HitOf(both, EnbOwnMyCharacters.Row, 5)!.Value.Center, right: true);
        both.Show([new("Abe", "Online", CanQuit: true), .. s_rows]);
        both.Frame();
        both.Known.Told.Clear();
        both.Click(HitOf(both, EnbOwnMyCharacters.Leave, 0)!.Value.Center);
        Told("quit the same one", "quit 6");
    });

    /// <summary>The Modern UI: the menus on the right button have the earlier client's entries, each does its thing, and for whom it was opened; the title moves the panel.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenusOfTheModernOne() => With(1, true, both =>
    {
        both.Show(s_rows);
        Same(both, "all");
        var menu = both.Pair.Desk.Menu;

        // Opens both at that place, and presses that entry here.
        void Choose(EnbUiPoint at, int entry, params string[] expected)
        {
            both.Pair.Point(at);
            both.Frame();
            both.Pair.Put(2);
            both.Pair.Put(2, 0x1000);
            both.Frame();
            Assert.Equal((true, "Characters"), (menu.IsOpen, menu.Owner));
            var shown = menu.Entries.ToArray();
            NextFixed.Is(shown.Select(static e => e.Label));
            both.Known.Told.Clear();
            both.Pair.Point(shown[entry].Bounds.Center);
            both.Pair.Put(1);
            both.Pair.Put(1, 0x1000);
            both.Frame();
            Assert.Equal(expected, both.Known.Told);
            if (menu.IsOpen) menu.Close();
        }

        for (int i = 0; i < s_rows.Length; i++)
        {
            var at = HitOf(both, EnbOwnMyCharacters.Row, i)!.Value.Center;
            Choose(at, 0, s_rows[i].CanStart ? ["start " + i] : []);
            Choose(at, 1, s_rows[i].CanInvite ? ["invite " + i] : []);
            Choose(at, 2, s_rows[i].CanQuit ? ["quit " + i] : []);
        }

        // Ed is in another place and somewhere else by the time he is asked, and the next time he is gone.
        foreach (bool gone in (bool[])[false, true])
        {
            both.Show(s_rows);
            both.Frame();
            both.Pair.Point(HitOf(both, EnbOwnMyCharacters.Row, 5)!.Value.Center);
            both.Frame();
            both.Pair.Put(2);
            both.Pair.Put(2, 0x1000);
            both.Frame();
            var ask = menu.Entries.Single(static e => e.Label == "Invite to group").Bounds.Center;
            both.Show(gone ? [s_rows[0]] : [s_rows[0], s_rows[5] with { Details = "Luna" }]);
            both.Known.Told.Clear();
            both.Pair.Point(ask);
            both.Pair.Put(1);
            both.Pair.Put(1, 0x1000);
            both.Frame();
            Assert.Equal(gone ? [] : ["invite 1"], both.Known.Told);
        }

        both.Show(s_rows);
        both.Pair.Point(new(1, 1));
        both.Frame();
        var title = new EnbUiPoint(both.Panel.Bounds.X + 10, both.Panel.Bounds.Y + 10);
        Choose(title, 0, "invite -1");
        Choose(title, 1);
        Assert.True(both.Panel.IsFolded);
        Same(both, "folded");
        Choose(title, 1);
        both.Pair.Point(new(1, 1));
        Same(both, "not folded");

        // It has no cross, so its gear is seen only while the mouse is on it or what the gear opened is there.
        Assert.Null(HitOf(both, EnbOwnWindow.Gear, 0));
        both.Pair.Point(HitOf(both, EnbOwnMyCharacters.Row, 2)!.Value.Center);
        both.Frame();
        var gear = HitOf(both, EnbOwnWindow.Gear, 0)!.Value;
        both.Pair.Point(gear.Center);
        both.Frame();
        both.Pair.Put(1);
        both.Frame();
        both.Pair.Put(1, 0x1000);
        both.Frame();
        Assert.Equal(["Background", "Use for all windows"], menu.Entries.Select(static e => e.Label));
        var track = menu.TrackOf("Background")!.Value;
        both.Pair.Point(new(track.X + track.Width / 4, track.Center.Y));
        both.Pair.Put(1);
        both.Frame();
        Same(both, "a quarter");
        Assert.Equal((.25, .25f), (both.Pair.Desk.Grounds.Of("Characters"), both.Panel.Elements.OfType<EnbOwnFrame>().First().Opacity));
        both.Pair.Point(new(track.X - 50, track.Center.Y));
        both.Pair.Put(1, 0x1000);
        menu.Close();
        both.Pair.Point(new(1, 1));
        Same(both, "no ground");
        Assert.Null(HitOf(both, EnbOwnWindow.Gear, 0));
        both.Pair.Desk.Grounds.Restore(null);
        both.Panel.Dirty();

        // Dragged by its title, with the earlier client's.
        both.Pair.Point(title);
        both.Frame();
        both.Pair.Put(1);
        both.Pair.Point(new(title.X + 210, title.Y - 40));
        both.Frame();
        both.Pair.Put(1, 0x1000);
        Same(both, "moved");
        Assert.True(both.Pair.Kept.At.ContainsKey("Characters"));
    });

    // ---- who stands in it

    private sealed class Launcher : INextGroupLaunch
    {
        public GroupLaunchSession? Launch { get; set; }
        public (Guid Group, Guid Member)? Launched { get; set; }
        public readonly List<int> Started = [];
        public string? Why;

        public void StartOther(int index)
        {
            Started.Add(index);
            Launch!.Begin(index);
        }

        public string? Adopt(SavedLoginGroup group, SavedGroupMember own)
        {
            if (Why is not null) return Why;
            Launch = new(group with { Members = [own, .. group.Members.Where(m => m.Id != own.Id)] });
            Launch.Report(0, "Online");
            Launched = (group.Id, own.Id);
            return null;
        }
    }

    private static SavedLoginGroup Group(string name, params string[] members) => new(Guid.NewGuid(), name, "Sunrise", [.. members.Select(static m => new SavedGroupMember(Guid.NewGuid(), Guid.NewGuid(), m))]);

    /// <summary>The three clients of <see cref="Table"/> (Jenna, who leads, Ann and Bo), each with its characters.</summary>
    private sealed class Room : IDisposable
    {
        public readonly Table Table = new();
        public readonly NextCharacters[] All;
        public readonly Launcher[] Launchers = [new(), new(), new()];
        public readonly List<string> Said = [], Sounds = [];
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public Room(string root, params SavedLoginGroup[] saved)
        {
            string path = Path.Combine(root, "groups.json");
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(saved));
            All = [.. Launchers.Select(l => new NextCharacters(path, Said.Add, Said.Add, Sounds.Add) { Launcher = l })];
            for (int i = 0; i < 3; i++)
            {
                All[i].Take(Table.Seats[i].Box);
                Table.Seats[i].World.TakeSent();
            }
        }

        /// <summary>Nobody is in a group yet.</summary>
        public unsafe void Alone()
        {
            foreach (var seat in Table.Seats)
            {
                seat.Group(false, 0);
                seat.World.Group->Object.Property.State = 0;
            }
        }

        public void Until(Func<bool> there, string what)
        {
            while (!there())
            {
                Assert.True(_clock.Elapsed < TimeSpan.FromSeconds(120), what + ": " + string.Join(" / ", All.Select(static c => c.IsShown + " " + c.Title + " " + string.Join(",", c.Rows))));
                Table.Step(100);
                foreach (var one in All) one.Step();
                Thread.Sleep(5);
            }
        }

        public void For(double seconds)
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            Until(() => since.Elapsed.TotalSeconds > seconds, "time");
        }

        public void Dispose() => Table.Dispose();
    }

    private static string Invitation(Seat from, uint to)
    {
        from.World.TakeSent();
        ((IEnbInterfaceClient)from.World.Client).SendPlayerAction(0xA, to, 0); // as the menu of a person does it
        return Assert.Single(from.World.TakeSent());
    }

    private static void End(NextMultibox box)
    {
        box.Bus!.DisposeAsync().AsTask().Wait();
        box.Bus = null;
    }

    private static string States(NextCharacters its) => string.Join(" ", its.Rows.Select(static r => r.Name + ":" + r.State));

    /// <summary>Nobody started anybody: one of the clients shows all of them, with where they are; the one where the player chose it last; and none when he does not want it.</summary>
    [Fact]
    public void OneClientShowsThem()
    {
        using var room = new Room(_root);
        room.Until(() => room.All.Count(static c => c.IsShown) == 1 && room.All.Single(static c => c.IsShown).Rows.Count == 3, "nobody chose");
        int first = Array.FindIndex(room.All, static c => c.IsShown);
        Assert.Equal(room.Table.Seats.Select(static s => s.Box.Instance).Min(), room.Table.Seats[first].Box.Instance);
        string own = room.Table.Seats[first].Box.Pilot.Name;
        Assert.Equal((own, "My characters", 0), (room.All[first].Rows[0].Name, room.All[first].Title, room.All[first].Chosen));
        Assert.Equal(new[] { "Ann", "Bo", "Jenna" }.Where(n => n != own), room.All[first].Rows.Skip(1).Select(static r => r.Name));
        Assert.All(room.All[first].Rows, static r => Assert.True(r is { State: "Online", CanStart: false, CanInvite: false })); // they are in the group already

        // He chooses it with Bo, and then with Ann; Bo goes into a station.
        room.All[2].Claim();
        room.Until(() => room.All.Select(static c => c.IsShown).SequenceEqual([false, false, true]), "Bo's");
        Assert.Equal("Beta\nIn space - Group leader", room.All[2].Rows.Single(static r => r.Name == "Jenna").Details);
        Assert.Equal("Beta\nIn space - In your group", room.All[2].Rows.Single(static r => r.Name == "Ann").Details);
        room.All[1].Claim();
        room.Table.Seats[2].Station(21);
        room.Until(() => room.All.Select(static c => c.IsShown).SequenceEqual([false, true, false]) && room.All[1].Rows.Single(static r => r.Name == "Bo").Details == "Beta\nDocked - In your group", "Ann's");
        int version = room.All[1].Version;
        room.For(2.5);
        Assert.Equal(version, room.All[1].Version);
        var options = room.Table.Seats[1].Box.Options;
        room.Table.Seats[1].Box.Options = options with { ShowCharacterPanel = false };
        room.Until(() => !room.All[1].IsShown, "not wanted");
        room.For(1.5);
        Assert.DoesNotContain(room.All, static c => c.IsShown);
        room.Table.Seats[1].Box.Options = options;
        room.Until(() => room.All[1].IsShown, "wanted again");

        // One of his on another server is none of these.
        using var far = new Seat("Far", 12, "Sunset");
        far.Box.Options = new(true);
        far.Box.Bus = new(room.Table.Folder, far.Box.Capture()!);
        room.Until(() => room.Table.Seats[1].Box.Bus!.Peers.Length == 3, "one far away");
        room.For(2.2);
        Assert.Equal(["Ann", "Bo", "Jenna"], room.All[1].Rows.Select(static r => r.Name));
        End(far.Box);
        room.All[1].Take(null);
        Assert.False(room.All[1].IsShown);
        Assert.Empty(room.Sounds);
    }

    /// <summary>Which client shows it, over thousands of made-up tables: as SdlApplication.RefreshMultiboxPanel.</summary>
    [Fact]
    public void WhoShowsItIsTodays()
    {
        var random = new Random(3041);
        int shown = 0;
        for (int round = 0; round < 5000; round++)
        {
            var peers = new MultiboxState[random.Next(5)];
            Guid[] ids = [.. Enumerable.Range(0, peers.Length + 1).Select(static _ => Guid.NewGuid())];
            for (int i = 0; i < peers.Length; i++)
                peers[i] = new(random.Next(20) == 0 ? ids[^1] : ids[i], random.Next(5) == 0 ? "Other" : "Sunrise", default, 1, "P" + i, 1, null, random.Next(5) == 0, false, [], "", null, false) { PanelClaim = random.Next(3) > 0 ? 0 : random.Next(1, 4) };
            long mine = random.Next(3) > 0 ? 0 : random.Next(1, 4);
            bool isHost = random.Next(4) == 0, isMember = random.Next(3) == 0;

            long claim = long.MinValue;
            int count = 0;
            bool anyHost = false, allAfter = true, claimAfter = true;
            foreach (var p in peers)
            {
                if (p.Server != "Sunrise") continue;
                count++;
                if (p.PanelClaim > claim) claim = p.PanelClaim;
                anyHost |= p.Host;
                allAfter &= p.Instance.CompareTo(ids[^1]) > 0;
            }

            if (count == 0) claim = 0;
            if (mine == claim && peers.Any(p => p.Server == "Sunrise" && p.PanelClaim == claim && p.Instance.CompareTo(ids[^1]) <= 0)) claimAfter = false;
            bool today = mine != 0 || claim != 0 ? mine > claim || mine == claim && claimAfter : isHost || !isMember && !anyHost && allAfter;
            Assert.Equal((round, today), (round, NextCharacters.Owns(ids[^1], "Sunrise", mine, isHost, isMember, peers)));
            if (today) shown++;
        }

        Assert.InRange(shown, 500, 4500);
    }

    /// <summary>The client that started the others: how the launch stands, "Launch" for one that is gone; when all are there they are invited once, and one that was started again when he is back.</summary>
    [Fact]
    public void ALaunchAndItsInvitations()
    {
        var group = Group("Traders", "Jenna", "Ann", "Bo");
        using var room = new Room(_root, group);
        foreach (var seat in room.Table.Seats) seat.Box.Options = new(true, InviteAfterLaunch: true);
        room.Alone();
        var (leader, his) = (room.Table.Leader, room.All[0]);
        string[] invited = [Invitation(leader, Ann), Invitation(leader, Bo)];
        var launch = new GroupLaunchSession(group);
        room.Launchers[0].Launch = launch;
        for (int i = 0; i < 3; i++) room.Launchers[i].Launched = (group.Id, group.Members[i].Id);
        foreach (int i in (int[])[1, 2]) room.All[i].Take(room.Table.Seats[i].Box);
        launch.Begin(0);
        launch.Begin(1);
        launch.Report(0, "Online");
        room.Until(() => his.IsShown && States(his) == "Jenna:Online Ann:Starting Bo:Waiting", "begins");
        Assert.Equal(("Traders", 0), (his.Title, his.Chosen));
        his.LookForGroups();
        Assert.Equal((1, "Traders"), (his.Chosen, Assert.Single(his.Groups)));
        launch.Report(1, "Online");
        launch.Begin(2);
        launch.Report(2, "Failed", "No password.");
        room.Until(() => his.Rows[2] is { State: "Failed", Error: "No password.", CanStart: true }, "one fails");
        Assert.False(his.Rows[1].CanStart);
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent()); // not all are there
        Assert.DoesNotContain(room.All[1..], static c => c.IsShown);

        his.Start(1);
        Assert.Empty(room.Launchers[0].Started);
        his.Start(2);
        Assert.Equal([2], room.Launchers[0].Started);
        Assert.False(launch.Paused);
        room.Until(() => his.Rows[2].State == "Starting", "he starts");
        launch.Report(2, "Online");
        room.Until(() => leader.World.Sent.Count == 2, "they are invited");
        Assert.Equal(invited.Order(), leader.World.TakeSent().Order());
        Assert.Equal(["SR_scifielectronic40.wav", "SR_scifielectronic40.wav"], room.Sounds);
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent()); // once
        Assert.Equal([false, true, true], his.Rows.Select(static r => r.CanInvite));

        // By hand: one, and all.
        his.Invite(0);
        Assert.Empty(leader.World.TakeSent());
        his.Invite(2);
        Assert.Equal([invited[1]], leader.World.TakeSent());
        his.Invite(-1);
        Assert.Equal(invited, leader.World.TakeSent());

        // Ann comes into the group; one who does not lead it invites nobody.
        leader.Group(true, 0, Ann);
        room.Until(() => !his.Rows[1].CanInvite && his.Rows[2].CanInvite, "Ann is in it");
        his.Invite(-1);
        Assert.Equal([invited[1]], leader.World.TakeSent());

        // Bo's client ends, is started again and is another one then.
        var bo = room.Table.Seats[2];
        End(bo.Box);
        launch.Report(2, "Offline", "Client exited.");
        room.Until(() => his.Rows[2] is { State: "Offline", CanStart: true, CanInvite: false }, "Bo is gone");
        launch.Begin(2);
        launch.Report(2, "Online");
        room.For(1.5);
        Assert.Empty(leader.World.TakeSent());
        var again = new NextMultibox(bo.World.Client, bo.Box.Pilot, Guid.NewGuid()) { Options = bo.Box.Options };
        room.All[2].Take(again);
        room.All[2].Step();
        again.Bus = new(room.Table.Folder, again.Capture()!);
        room.Until(() => leader.World.Sent.Count > 0, "Bo is invited again");
        Assert.Equal([invited[1]], leader.World.TakeSent());
        End(again);
        room.Until(() => his.Rows[2] is { CanInvite: false }, "Bo is gone again");

        leader.Group(false, 0, Ann);
        Assert.False(leader.Box.Invite(Bo) || leader.Box.Invite(Me) || leader.Box.Invite(0));
        leader.Group(true, 0, Ann);
        Assert.False(leader.Box.Invite(Ann));
        Assert.Empty(leader.World.TakeSent());

        // Another group is chosen, none: the panel shows who is there, and the launch goes on.
        his.Choose(0);
        room.Until(() => his.Title == "My characters" && States(his) == "Jenna:Online Ann:Online", "none");
        Assert.Equal((0, null), (his.Chosen, leader.Box.LaunchGroup));
        his.Choose(1);
        launch.Report(1, "Offline");
        room.Until(() => his.Title == "Traders" && his.Rows[1] is { State: "Offline", CanStart: true }, "again");
        his.Choose(7);
        Assert.Equal(1, his.Chosen);
    }

    /// <summary>The launch says that all are in the game, and one of them cannot be seen by this client yet: nobody is asked before he can. And one that comes back while another player leads is asked when this client leads again.</summary>
    [Fact]
    public void NobodyIsAskedTooEarly()
    {
        var group = Group("Traders", "Jenna", "Ann", "Bo");
        using var room = new Room(_root, group);
        foreach (var seat in room.Table.Seats) seat.Box.Options = new(true, InviteAfterLaunch: true);
        room.Alone();
        var (leader, bo) = (room.Table.Leader, room.Table.Seats[2]);
        string[] invited = [Invitation(leader, Ann), Invitation(leader, Bo)];
        NextMultibox Again()
        {
            var box = new NextMultibox(bo.World.Client, bo.Box.Pilot, Guid.NewGuid()) { Options = bo.Box.Options };
            room.All[2].Take(box);
            room.All[2].Step();
            box.Bus = new(room.Table.Folder, box.Capture()!);
            return box;
        }

        End(bo.Box);
        var launch = new GroupLaunchSession(group);
        for (int i = 0; i < 3; i++) launch.Report(i, "Online");
        room.Launchers[0].Launch = launch;
        for (int i = 0; i < 3; i++) room.Launchers[i].Launched = (group.Id, group.Members[i].Id);
        room.All[1].Take(room.Table.Seats[1].Box);
        room.Until(() => leader.Box.Bus!.Peers is [{ LaunchGroup: not null }], "Ann alone");
        room.For(2.2);
        Assert.Empty(leader.World.TakeSent());
        var his = Again();
        room.Until(() => leader.World.Sent.Count == 2, "both");
        Assert.Equal(invited.Order(), leader.World.TakeSent().Order());

        End(his);
        leader.Group(false, 0, Ann);
        his = Again();
        room.Until(() => leader.Box.Bus!.Peers.Any(p => p.Instance == his.Instance), "Bo is back");
        room.For(2.2);
        Assert.Empty(leader.World.TakeSent());
        Assert.All(room.All[0].Rows, static r => Assert.False(r.CanInvite));
        leader.Group(true, 0, Ann);
        room.Until(() => leader.World.Sent.Count > 0, "Bo is asked again");
        Assert.Equal([invited[1]], leader.World.TakeSent());
        End(his);
    }

    /// <summary>All are in the game while the leader is between two sectors: he asks when he is in the world again, and each when he is there too. Once: who has been in the group or was asked is not asked again.</summary>
    [Fact]
    public void WhoIsOnHisWayIsAskedBehindIt()
    {
        var group = Group("Traders", "Jenna", "Ann", "Bo");
        using var room = new Room(_root, group);
        foreach (var seat in room.Table.Seats) seat.Box.Options = new(true, InviteAfterLaunch: true);
        room.Alone();
        var (leader, bo) = (room.Table.Leader, room.Table.Seats[2]);
        string asked = Invitation(leader, Bo);
        leader.Group(true, 0, Ann);
        leader.World.Client.IsLoading = bo.World.Client.IsLoading = true;
        var launch = new GroupLaunchSession(group);
        for (int i = 0; i < 3; i++) launch.Report(i, "Online");
        room.Launchers[0].Launch = launch;
        for (int i = 0; i < 3; i++) room.Launchers[i].Launched = (group.Id, group.Members[i].Id);
        foreach (int i in (int[])[1, 2]) room.All[i].Take(room.Table.Seats[i].Box);
        room.Until(() => leader.Box.Bus!.Peers.Count(p => p.LaunchGroup == group.Id) == 2 && leader.Box.Bus.Peers.Any(static p => p is { Name: "Bo", Context: null, StationContext: null }), "both are seen");
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent());
        leader.World.Client.IsLoading = false;
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent()); // Bo is on his way, and Ann is in it
        bo.World.Client.IsLoading = false;
        room.Until(() => leader.World.Sent.Count > 0, "Bo is asked");
        Assert.Equal([asked], leader.World.TakeSent());
        leader.Group(true, 0);
        room.Until(() => room.All[0].Rows.Count == 3 && room.All[0].Rows[1].CanInvite, "Ann has left");
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent());
    }

    /// <summary>With multibox switched off there is still the launch: who is there and who is not, and "Launch".</summary>
    [Fact]
    public void ALaunchWithoutMultibox()
    {
        var group = Group("Traders", "Jenna", "Ann");
        using var room = new Room(_root, group);
        var his = room.All[0];
        room.Table.Leader.Box.Options = new(false);
        room.For(1.5);
        Assert.False(his.IsShown);
        room.Launchers[0].Launch = new GroupLaunchSession(group);
        room.Launchers[0].Launch!.Report(1, "Offline");
        room.Until(() => his.IsShown, "shown");
        Assert.Equal(("Traders", "Jenna:Waiting Ann:Offline"), (his.Title, States(his)));
        Assert.All(his.Rows, static r => Assert.Equal((false, ""), (r.CanInvite, r.Details)));
        his.Start(0); // that is he himself
        his.Start(1);
        Assert.Equal([1], room.Launchers[0].Started);
        room.Table.Leader.Box.Options = new(false, ShowCharacterPanel: false);
        room.Until(() => !his.IsShown, "not wanted");
    }

    /// <summary>One who logged in by himself chooses a saved group: its people as they are, and "Launch" takes the group up as his own launch; those that play already are only shown, and all are invited.</summary>
    [Fact]
    public void AGroupIsTakenUpInTheGame()
    {
        var group = Group("Hunters", "Ann", "jenna", "Cy");
        using var room = new Room(_root, group, Group("Others", "Zed", "Yan") with { Server = "Sunset" }, Group("Traders", "Bo", "Cy"));
        foreach (var seat in room.Table.Seats) seat.Box.Options = new(true, InviteAfterLaunch: true);
        room.Alone();
        var (leader, his, launcher) = (room.Table.Leader, room.All[0], room.Launchers[0]);
        string ann = Invitation(leader, Ann);
        his.LookForGroups();
        Assert.Equal(["Hunters", "Traders"], his.Groups);
        his.Choose(1);
        room.Until(() => his.IsShown && States(his) == "Ann:Online jenna:Online Cy:Offline Bo:Online", "chosen");
        Assert.Equal(("Hunters", 1, group.Id), (his.Title, his.Chosen, leader.Box.LaunchGroup));
        Assert.Equal([false, false, true, false], his.Rows.Select(static r => r.CanStart));
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent()); // choosing starts and invites nobody
        Assert.Empty(launcher.Started);

        // It cannot be: he is told why, and nothing has changed.
        launcher.Why = "Save the game password first.";
        his.Start(2);
        Assert.Equal(("Group launch: Save the game password first.", "SR_scifielectronic42.wav", null), (Assert.Single(room.Said), Assert.Single(room.Sounds), launcher.Launch));
        launcher.Why = null;
        his.Start(2);
        var launch = launcher.Launch!;
        Assert.Equal(["jenna", "Ann", "Cy"], launch.Members.Select(static m => m.Definition.Character));
        Assert.Equal([2], launcher.Started);
        Assert.Equal(["Online", "Online", "Starting"], launch.Members.Select(static m => m.State));
        room.Until(() => States(his) == "jenna:Online Ann:Online Cy:Starting Bo:Online", "taken up");
        room.Until(() => leader.World.Sent.Count > 0, "Ann is invited");
        Assert.Equal([ann], leader.World.TakeSent());
        room.For(2.5);
        Assert.Empty(leader.World.TakeSent());
        Assert.Equal("Starting", his.Rows[2].State); // whom this client starts is on his way, though nobody sees him yet

        // Ann ends her game: her row says it, though this client never started hers.
        End(room.Table.Seats[1].Box);
        room.Until(() => his.Rows[1] is { Name: "Ann", State: "Offline", CanStart: true }, "she is gone");

        // He is not in that one, so he cannot start its people.
        room.Sounds.Clear();
        room.Said.Clear();
        his.Choose(2);
        room.Until(() => his.Title == "Traders", "the other one");
        Assert.Equal("Jenna:Online Bo:Online Cy:Offline", States(his));
        his.Start(2);
        Assert.Equal(("Group launch: Jenna is not in Traders, so this client cannot launch its members.", "SR_scifielectronic42.wav"), (Assert.Single(room.Said), Assert.Single(room.Sounds)));
        Assert.Same(launch, launcher.Launch);
    }

    /// <summary>A client that was started for a member of a group knows the group by its number, and a file that cannot be read leaves what was known.</summary>
    [Fact]
    public void AMemberKnowsHisGroup()
    {
        var group = Group("Traders", "Jenna", "Ann");
        using var room = new Room(_root, group);
        var hers = room.All[1];
        room.Launchers[1].Launched = (group.Id, group.Members[1].Id);
        hers.Take(room.Table.Seats[1].Box);
        hers.Claim();
        room.Until(() => hers.IsShown && hers.Title == "Traders" && States(hers) == "Jenna:Online Ann:Online Bo:Online", "her group");
        hers.LookForGroups();
        using (File.Open(Path.Combine(_root, "groups.json"), FileMode.Open, FileAccess.Read, FileShare.None)) hers.LookForGroups();
        Assert.Single(room.Said);
        Assert.Equal(("Traders", 1), (Assert.Single(hers.Groups), hers.Chosen));
        // Its name was changed meanwhile: her next session has the new one.
        File.WriteAllText(Path.Combine(_root, "groups.json"), System.Text.Json.JsonSerializer.Serialize(new[] { group with { Name = "Haulers" } }));
        hers.Take(room.Table.Seats[1].Box);
        room.Until(() => hers.Title == "Haulers", "the new name");
        room.Launchers[1].Launched = null; // she logs in by herself now
        hers.Take(room.Table.Seats[1].Box);
        room.Until(() => hers.Title == "My characters", "alone");
    }
}
