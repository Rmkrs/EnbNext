using System.Reflection;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Names = EnbNext.Net7.Tests.EnbSymbolChatTests.Names;

namespace EnbNext.Net7.Tests;

/// <summary>Friends, guild and group finder of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernFriends, ModernGuild, ModernGroupFinder): the same state gives the same frames, elements and places, the same clicks ask the server the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernSocialTests : IDisposable
{
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-social-" + Guid.NewGuid().ToString("N"));

    public NextModernSocialTests()
    {
        Directory.CreateDirectory(_folder);
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
    }

    public void Dispose()
    {
        _globals.Dispose();
        EnbOwnWords.Forget();
        Directory.Delete(_folder, true);
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private static void Frame()
    {
        EnbOwnInterface.Draw(null!);
        NextModernChatTests.NoFault();
    }

    /// <summary>The client's frame, with its windows that are open, and then Next's.</summary>
    internal static void Pass(NextModernChatTests.Stage stage)
    {
        stage.Panel.Frame();
        if (stage.Panel.Panel.PageF8 is { Open7C: true } page)
        {
            EnbSymbolChatTests.Step(page);
            EnbInterfaceWindow?[] more = page switch
            {
                EnbFriendsWindow friends => [friends.EntryB0], EnbGuildWindow guild => [guild.TextsBC, guild.LongC0, guild.ShortC4], EnbGroupFinderWindow finder => [finder.FoundA8], _ => [],
            };
            foreach (var one in more) if (one is { Open7C: true }) EnbSymbolChatTests.Step(one);
            if (page.Open7C) EnbSymbolChatTests.Step(page); // it hears of what they say
        }
        stage.Panel.Frame();
        Frame();
        Frame(); // a window that was opened by another one is drawn from the next frame on
    }

    private static readonly string[] s_guild = ["", "", "Recruit", "Remove", "Promote", "Demote", "Disband", "Tag", "Message", "Public", "Private", "Leave", "Contributions", "Stats"];

    private static string? IdOf(EnbOwnWindow window, int part, int index)
    {
        string name = window switch { EnbOwnFriends => "friends", EnbOwnFinder => "finder", EnbOwnFound => "finderList", EnbOwnLog => "mlog", _ => "guild" };
        string? own = (window, part) switch
        {
            (_, EnbOwnWindow.Nothing) => null,
            (EnbOwnGuildTexts, EnbOwnWindow.CloseButton) => "DisplayClose",
            (EnbOwnGuildTexts, EnbOwnWindow.ScrollTrack) => "displayText/scrollTrack",
            (EnbOwnGuildTexts, EnbOwnWindow.ScrollThumb) => "displayText/scrollThumb",
            (EnbOwnLog, EnbOwnWindow.CloseButton) => "close",
            (EnbOwnLog, EnbOwnWindow.ScrollTrack) => "body/scrollTrack",
            (EnbOwnLog, EnbOwnWindow.ScrollThumb) => "body/scrollThumb",
            (EnbOwnLog, EnbOwnLog.Press) => index switch { EnbCaptainsLogWindow.PreviousId => "previous", EnbCaptainsLogWindow.NextId => "next", _ => "date" },
            (EnbOwnLog, EnbOwnLog.Number) => "page",
            (EnbOwnLog, EnbOwnLog.Writing) => "body",
            (_, EnbOwnWindow.Body) => "frame",
            (_, EnbOwnWindow.CloseButton) => "Close",
            (_, EnbOwnPage.ListPart) => "List",
            (_, EnbOwnWindow.ScrollTrack) => "List/scrollTrack",
            (_, EnbOwnWindow.ScrollThumb) => "List/scrollThumb",
            (EnbOwnGuildTexts, _) => "Display",
            (EnbOwnFriends, EnbOwnFriends.Row) => "Row/" + index,
            (EnbOwnFriends, EnbOwnFriends.Press) => index switch { EnbFriendsWindow.Add => "Add", EnbFriendsWindow.Remove => "Remove", EnbFriendsWindow.AddTarget => "AddTarget", EnbFriendsWindow.AddGroup => "AddGroup", _ => "Message" },
            (EnbOwnFriends, EnbOwnFriends.Column) => index == EnbFriendsWindow.ByName ? "Name" : "Location",
            (EnbOwnFriends, EnbOwnFriends.Seen) => index == EnbFriendsWindow.EveryoneId ? "Unrestricted" : "Restricted",
            (EnbOwnFriends, EnbOwnFriends.Field) => "Input",
            (EnbOwnFriends, EnbOwnFriends.EntryPress) => index == 3 ? "Submit" : "Cancel",
            (EnbOwnGuild, EnbOwnGuild.Row) => "Member/" + index,
            (EnbOwnGuild, EnbOwnGuild.Press) => s_guild[index],
            (EnbOwnGuild, EnbOwnGuild.Field) => "Input",
            (EnbOwnGuild, EnbOwnGuild.EntryPress) => index == 3 ? "Submit" : "Cancel",
            (EnbOwnGuild or EnbOwnGuildQuestion, EnbOwnGuild.Answer) => index == 0 ? "Accept" : "Reject",
            (EnbOwnGuildQuestion, _) => index == 1 ? "ModalBlock" : "Question",
            (EnbOwnFinder, EnbOwnFinder.Press) => index switch { EnbGroupFinderWindow.Look => "Looking", EnbGroupFinderWindow.Find => "Find", EnbGroupFinderWindow.Leave => "Leave", _ => "Disband" },
            (EnbOwnFinder, EnbOwnFinder.Rule) => "Option/" + index switch { EnbGroupFinderWindow.InvitesId => 1, EnbGroupFinderWindow.SplitId => 3, EnbGroupFinderWindow.LootingId => 4, _ => 5 },
            (EnbOwnFound, EnbOwnFound.Back) => "frame",
            (EnbOwnFound, EnbOwnFound.Person) => "Row/" + index,
            (EnbOwnFound, EnbOwnFound.Column) => "Sort/" + (index switch { EnbFoundPlayersWindow.ByName => 0, EnbFoundPlayersWindow.ByKind => 1, _ => 2 }),
            _ => "?" + part,
        };
        return own is null ? null : name + "/" + own;
    }

    /// <summary>Both clients side by side.</summary>
    internal sealed class Pair : IDisposable
    {
        public readonly NextModernChatTests.Stage Stage;
        public int Compared;

        public Pair(EnbInstalledInterfaceRig rig, string folder, double scale)
        {
            Stage = new(rig, Path.Combine(folder, "here.json"), scale);
            Stage.Panel.Panel.Real = true;
            Stage.Panel.Add(9, 1);
            Stage.Panel.SetGuild(-1);
            EnbGroupWindowTests.SetGroup(Client, false, -1, "");
            Stage.Chat.Open();
            Pass(Stage);
            Asked.Clear(); // what the chat asks at first
        }

        public void Dispose()
        {
            Stage.Dispose();
        }

        public EnbOwnSocial Social => Stage.Chat.Social;
        public EnbChatPanel Panel => Stage.Panel.Panel;
        public EnbSClient Client => Stage.Panel.Client;
        public T Page<T>() where T : EnbChatPanelBase => Assert.IsType<T>(Panel.PageF8);
        public List<string> Asked => Stage.Panel.Client.Asked;

        /// <summary>Next's windows that are open, the one in front last.</summary>
        public EnbOwnWindow[] Windows => [.. ((EnbOwnWindow[])[Social.Friends, Social.Guild, Social.Finder, Social.Guild.Texts, Social.Finder.Found, Social.Guild.Question, Social.Log]).Where(w => w.IsOpen)];

        private static string[] Prefixes => ["friends/", "guild/", "finder/", "finderList/", "mlog/"];

        public void Compare(string what)
        {
            var windows = Windows;
            Assert.True(windows.Length > 0, what);
            var hover = windows.FirstOrDefault(w => w.Hover.Part != EnbOwnWindow.Nothing);
            string? over = hover is null ? null : IdOf(hover, hover.Hover.Part, hover.Hover.Index);
            var ownFrames = windows.SelectMany(w => w.Elements).OfType<EnbOwnFrame>().ToList();
            NextFixed.Window(what, windows);
            NextFixed.Is(ownFrames.Count);
            var here = windows.SelectMany(w => w.Elements).OfType<EnbInterfaceTextElement>().ToList();
            NextFixed.Is(here.Count);
            foreach (var window in windows)
                foreach (var hit in window.Hits)
                {
                    string name = IdOf(window, hit.Part, hit.Index)!;
                    NextFixed.Is(name);
                    NextFixed.Is(hit.Bounds);
                    if (hit.Tip is { } tip) NextFixed.Is(name, name, (name, tip));
                }
            Compared += here.Count;
        }

        public void SameRequests(string what)
        {
            NextFixed.Is((object)Asked);
            Asked.Clear();
        }

        /// <summary>The mouse goes there; both find the same place.</summary>
        public string? Point(EnbUiPoint at)
        {
            Stage.Point(at);
            Pass(Stage);
            var hover = Windows.FirstOrDefault(w => w.Hover.Part != EnbOwnWindow.Nothing);
            string? id = hover is null ? null : IdOf(hover, hover.Hover.Part, hover.Hover.Index);
            return id;
        }

        public void Click(string id, bool right = false)
        {
            ushort key = (ushort)(right ? 2 : 1);
            Assert.True(Stage.Put(key));
            Assert.True(Stage.Put(key, 0x1000));
            Pass(Stage);
        }

        /// <summary>A click on that place of a window, wherever it lies.</summary>
        public void On(EnbOwnWindow window, int part, int index = 0, bool right = false)
        {
            var hit = window.Hits.Single(h => h.Part == part && h.Index == index);
            Point(new(1, 1)); // after a press the light comes back when the mouse moves
            string? id = Point(hit.Bounds.Center);
            Assert.True(IdOf(window, part, index) == id, $"{IdOf(window, part, index)} at {hit.Bounds} in {window.Bounds}: there is {id}; now {window.Hits.FirstOrDefault(h => h.Part == part && h.Index == index)}");
            Click(id!, right);
        }

        /// <summary>The mouse on each place, one after the other.</summary>
        public void Everywhere(string what)
        {
            Point(new(1, 1));
            Compare(what);
            foreach (var window in Windows)
                foreach (var hit in window.Hits.ToArray())
                {
                    Point(new(hit.Bounds.X + 3, hit.Bounds.Y + 3));
                    Compare($"{what}, mouse on {IdOf(window, hit.Part, hit.Index)}");
                }
        }

        /// <summary>The bar and the wheel, on both.</summary>
        public void Wheel(EnbOwnWindow window, int part, int index, string page, int by)
        {
            var hit = window.Hits.First(h => h.Part == part && h.Index == index);
            Point(new(1, 1)); // the light comes back when the mouse moves
            Point(hit.Bounds.Center);
            Assert.True(Stage.Put((ushort)(by > 0 ? 0x101 : 0x102)));
            Pass(Stage);
        }

        public void Type(string text, string input)
        {
            foreach (char letter in text) Assert.True(Stage.Put(char.ToUpperInvariant(letter), (ushort)(char.IsUpper(letter) ? 0x100 : 0))); // with shift
            Pass(Stage);
        }
    }

    private static readonly string[] s_people = ["Ann", "Bob", "Cid", "Dax", "Eva", "Fay", "Gus", "Hal", "Ida", "Jon", "Kim", "Leo", "Max", "Ned", "Oda", "Pia", "Quin", "Rex", "Sue", "Tom", "Una", "Vic", "Wilhelmina", "Xerxes", "Zoe"];
    private static readonly string[] s_places = ["Mars", "Jove", "offline", "Aral", "The Longest Name of a Sector there Ever Was in the Whole of the Galaxy", "Earth Station", "offline"];

    // ---- friends

    private static void Friends(Pair both, params (string Name, string Place)[] friends)
    {
        using var names = new Names([.. friends.Select(static f => f.Name)]);
        using var places = new Names([.. friends.Select(static f => f.Place)]);
        ((IEnbServerFriends)both.Page<EnbFriendsWindow>()).ShowList(&names.List, &places.List);
        Pass(both.Stage);
    }

    private static (string, string)[] Some(Random random, int most) => [.. s_people.OrderBy(_ => random.Next()).Take(random.Next(most + 1)).Select(name => (name, s_places[random.Next(s_places.Length)]))];

    private static void OpenFriends(Pair both)
    {
        both.Panel.Choose("Friends List"u8); // the menu of the ported chat
        Pass(both.Stage);
        while (both.Asked.Count > 1 && both.Asked[^1] == both.Asked[^2]) both.Asked.RemoveAt(both.Asked.Count - 1); // retail asks once more in its first frame
    }

    [InstalledRetailTheory]
    [InlineData(1, 1, 120)]
    [InlineData(1.25, 2, 120)]
    public void TheFriendsAreAsToday(double scale, int seed, int steps) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var random = new Random(seed);
        OpenFriends(both);
        both.SameRequests("opened");
        both.Everywhere("nobody");
        Friends(both, ("Zoe", "Jove"), ("Ann", "offline"), ("Dax", "Mars"), ("Cid", "Jove"), ("Eva", "Aral"));
        both.Everywhere("five");
        var window = both.Social.Friends;
        for (int step = 0; step < steps; step++)
        {
            string what = $"step {step}: ";
            switch (random.Next(8))
            {
                case 0:
                    Friends(both, Some(random, 25));
                    what += "list";
                    break;
                case 1:
                    int column = random.Next(2) == 0 ? EnbFriendsWindow.ByName : EnbFriendsWindow.ByPlace;
                    both.On(window, EnbOwnFriends.Column, column);
                    what += "sorted";
                    break;
                case 2 or 3 when window.Hits.Any(h => h.Part == EnbOwnFriends.Row):
                    both.Wheel(window, EnbOwnFriends.Row, window.Hits.First(h => h.Part == EnbOwnFriends.Row).Index, "_friendsPage", random.Next(3) == 0 ? 1 : -1);
                    what += "wheel";
                    break;
                case 4:
                    both.On(window, EnbOwnFriends.Seen, random.Next(2) == 0 ? EnbFriendsWindow.EveryoneId : EnbFriendsWindow.FriendsOnlyId);
                    what += "seen";
                    break;
                case 5:
                    rig.Said.Clear();
                    both.On(window, EnbOwnFriends.Press, random.Next(2) == 0 ? EnbFriendsWindow.Remove : EnbFriendsWindow.AddTarget);
                    Assert.Empty(rig.Said); // one that is dim is not pressed
                    what += "button";
                    break;
                default:
                    var rows = window.Hits.Where(h => h.Part == EnbOwnFriends.Row).ToArray();
                    if (rows.Length == 0) continue;
                    both.Stage.Now += 1000;
                    both.On(window, EnbOwnFriends.Row, rows[random.Next(rows.Length)].Index);
                    what += "row";
                    break;
            }
            both.SameRequests(what);
            both.Compare(what);
        }
        Assert.True(both.Compared > 2000);
    });

    /// <summary>The wheel and a click may come in one frame: the row that was seen is chosen.</summary>
    [InstalledRetailFact]
    public void TheWheelAndAClickInOneFrame() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        OpenFriends(both);
        Friends(both, [.. s_people.Select(static name => (name, "Mars"))]);
        var (window, page) = (both.Social.Friends, both.Page<EnbFriendsWindow>());
        foreach (ushort wheel in new ushort[] { 0x101, 0x102 })
            foreach (bool last in new[] { false, true })
            {
                var rows = window.Hits.Where(static h => h.Part == EnbOwnFriends.Row).ToArray();
                var row = last ? rows[^1] : rows[0];
                both.Stage.Point(row.Bounds.Center);
                both.Stage.Now += 1000;
                both.Stage.Put(wheel);
                both.Stage.Put(1);
                both.Stage.Put(1, 0x1000);
                Assert.Equal((wheel, last, row.Index), (wheel, last, page.SelectedA8));
                Pass(both.Stage);
            }
        NextModernChatTests.NoFault();
    });

    [InstalledRetailFact]
    public void AFriendIsAddedAndWrittenTo() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        OpenFriends(both);
        both.SameRequests("opened");
        var (window, page) = (both.Social.Friends, both.Page<EnbFriendsWindow>());
        Friends(both, ("Dax", "Mars"), ("Ann", "offline"));

        // One is typed.
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Add);
        Assert.True(page.EntryB0!.Open7C && EnbOwnInterface.Replaces(page.EntryB0.Key));
        both.Everywhere("types");
        foreach (var hit in window.Hits.Where(h => h.Part is EnbOwnFriends.Row or EnbOwnFriends.Press or EnbOwnFriends.Column or EnbOwnFriends.Seen).ToArray()) both.On(window, hit.Part, hit.Index);
        both.SameRequests("nothing else is done before the name is there");
        both.Type("Megan", "_friendInput");
        both.Compare("typed");
        // Without a background the box is still seen.
        both.Stage.Desk.Grounds.Set("Friends", 0);
        window.Dirty();
        Pass(both.Stage);
        var box = window.Hits.Single(static h => h.Part == EnbOwnFriends.Field).Bounds;
        Assert.Equal(.35f, window.Elements.OfType<EnbOwnFrame>().Single(f => f.Bounds == box).Opacity);
        both.Stage.Desk.Grounds.Restore(null);
        window.Dirty();
        Pass(both.Stage);
        // Shift alone is no key to the line.
        Assert.False(EnbOwnTheirLine.Key(page.EntryB0.LineAC!, new EnbInputEvent { Key = 0x10 }));
        both.On(window, EnbOwnFriends.EntryPress, 1);
        both.Compare("cancel");
        both.SameRequests("cancel");
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Add);
        both.Type("Megan", "_friendInput");
        both.On(window, EnbOwnFriends.EntryPress, 3);
        both.Compare("add");
        Assert.Equal(["8 @Megan -|-|"], both.Asked);
        both.SameRequests("add");
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Add);
        both.Type("Rem", "_friendInput");
        Assert.True(both.Stage.Put(0xD)); // Enter
        Pass(both.Stage);
        Assert.Equal(["8 @Rem -|-|"], both.Asked);
        both.SameRequests("enter");
        both.Compare("enter");
        void Row(int row, uint later)
        {
            both.Stage.Now += later;
            both.On(window, EnbOwnFriends.Row, row);
        }
        Row(0, 2000);
        Row(0, 499);
        Assert.Equal(["tell True"], both.Asked);
        both.SameRequests("twice");
        Row(0, 499); // the third click begins anew
        both.SameRequests("three times");
        Row(0, 500);
        both.SameRequests("slowly");
        Row(1, 400);
        Row(0, 10);
        both.SameRequests("two");
        Assert.Equal(0, page.SelectedA8); // he is only chosen
        Row(1, 2000);
        Row(0, 10);
        Row(0, 10); // each row counts its own clicks
        Assert.Equal(["tell True"], both.Asked);
        both.SameRequests("one of two, twice");
        Row(1, 2000);
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Write);
        Assert.Equal(["COMPUTER: Friend not online.|17"], both.Stage.Panel.Lines(1));
        both.SameRequests("one who is away");
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Remove);
        Assert.Equal(["9 @Ann -|-|"], both.Asked);
        both.SameRequests("remove");

        // Opened anew: the click before that is none any more.
        Row(0, 2000);
        both.Panel.ClosePage();
        both.Panel.Choose("Friends List"u8);
        Pass(both.Stage);
        page = both.Page<EnbFriendsWindow>();
        Friends(both, ("Dax", "Mars"), ("Ann", "offline"));
        both.Asked.Clear();
        both.On(window, EnbOwnFriends.Row, 0);
        both.Stage.Now += 10;
        both.On(window, EnbOwnFriends.Row, 0);
        Assert.Equal(["tell True"], both.Asked);
        both.Asked.Clear();

        // The target and the group.
        var other = both.Stage.Panel.Add(20, 1);
        EnbSymbolChatTests.SetName(other, "Rem");
        both.Stage.Panel.Cockpit.ShownTarget = other;
        EnbGroupWindowTests.SetGroup(both.Client, false, -1, "", ("Una", 21, -1), ("Vic", 22, -1));
        EnbGroupWindowTests.EndPacket(both.Client);
        Pass(both.Stage);
        both.Everywhere("target and group");
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.AddTarget);
        Assert.Equal(["8 @Rem -|-|"], both.Asked);
        both.SameRequests("target");
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.AddGroup);
        Assert.Equal(["8 @Una -|-|", "8 @Vic -|-|"], both.Asked);
        both.SameRequests("group");
        both.Stage.Panel.Cockpit.ShownTarget = null;

        // The right button does nothing, and the cross closes the client's too.
        both.On(window, EnbOwnFriends.Press, EnbFriendsWindow.Add, right: true);
        Assert.False(page.EntryB0!.Open7C);
        both.On(window, EnbOwnWindow.CloseButton);
        Assert.True(!window.IsOpen && !page.Open7C && both.Panel.PageF8 is null);
    });

    // ---- the guild

    private static void Members(Pair both, params string[] lines)
    {
        using var list = new Names(lines);
        ((IEnbServerGuild)both.Page<EnbGuildWindow>()).ShowMembers(&list.List);
        Pass(both.Stage);
    }

    private static void Texts(Pair both, params string[] lines)
    {
        using var list = new Names(lines);
        ((IEnbServerGuild)both.Page<EnbGuildWindow>()).ShowTexts(&list.List);
        Pass(both.Stage);
    }

    private static void Allow(Pair both, uint mask, uint promote, uint remove, uint demote)
    {
        ((IEnbServerGuild)both.Page<EnbGuildWindow>()).SetPermissions(mask, promote, remove, demote);
        Pass(both.Stage);
    }

    private static void Ranks(Pair both, params string[] names)
    {
        EnbGuildWindowTests.Ranks(both.Page<EnbGuildWindow>(), names);
        Pass(both.Stage);
    }

    private static void OpenGuild(Pair both, int rank)
    {
        both.Stage.Panel.SetGuild(rank);
        both.Panel.Choose("Guild Info"u8);
        Pass(both.Stage);
    }

    private static readonly string[] s_ranks = ["Recruit", "Member", "Officer", "Leader"];

    /// <summary>Whoever is online is somewhere: at the place the server says, or "Online" (his own line had none).</summary>
    [Fact]
    public void AMemberIsAlwaysSomewhere()
        => Assert.Equal([("Leader", "Online", false), ("Officer", "Earth", false), ("Member", "Offline", true), ("", "Online", false)],
            new[] { "\"Leader\"", " \"Officer\" Earth ", "\"Member\" (offline)", "" }.Select(EnbOwnGuild.StatusOf));

    [InstalledRetailTheory]
    [InlineData(1, 1, 120)]
    [InlineData(1.25, 2, 120)]
    public void TheGuildIsAsToday(double scale, int seed, int steps) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var random = new Random(seed);
        OpenGuild(both, 3);
        both.SameRequests("opened");
        both.Everywhere("nobody");
        Allow(both, 0xFFF, 9, 9, 0);
        Members(both, "Zoe \"Leader\" Jove");
        both.On(both.Social.Guild, EnbOwnGuild.Row, 0);
        both.Compare("chosen, and no rank has a name yet");
        Ranks(both, s_ranks);
        Members(both, "Zoe \"Leader\" Jove", "Ann \"Recruit\" (offline)", "Dax \"Officer\" Mars (offline)", "\"Two Words\" \"Member\" Aral", "Cid");
        both.Everywhere("five");
        var window = both.Social.Guild;
        for (int step = 0; step < steps; step++)
        {
            string what = $"step {step}: ";
            var rows = window.Hits.Where(h => h.Part == EnbOwnGuild.Row).ToArray();
            switch (random.Next(8))
            {
                case 0:
                    Members(both, [.. Some(random, 25).Select(m => $"{m.Item1} \"{(random.Next(6) == 0 ? "Stranger" : s_ranks[random.Next(4)])}\" {(m.Item2 == "offline" ? "(offline)" : m.Item2)}")]);
                    what += "list";
                    break;
                case 1:
                    Allow(both, (uint)random.Next(0x1000), (uint)random.Next(5), (uint)random.Next(5), (uint)random.Next(5));
                    what += "may";
                    break;
                case 2 or 3 when rows.Length > 0:
                    both.Wheel(window, EnbOwnGuild.Row, rows[0].Index, "_guildPage", random.Next(3) == 0 ? 1 : -1);
                    what += "wheel";
                    break;
                case 4 or 5:
                    int id = new[] { 3, 4, 5, 6, 9, 10, 11, 12 }[random.Next(8)];
                    both.On(window, EnbOwnGuild.Press, id);
                    what += "button " + id;
                    break;
                default:
                    if (rows.Length == 0) continue;
                    both.On(window, EnbOwnGuild.Row, rows[random.Next(rows.Length)].Index);
                    what += "row";
                    break;
            }
            both.SameRequests(what);
            both.Compare(what);
        }
        Assert.True(both.Compared > 2000);
    });

    [InstalledRetailFact]
    public void WhatIsTypedAndToldInTheGuildIsAsToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        OpenGuild(both, 3);
        Ranks(both, s_ranks);
        Allow(both, 0xFFF, 9, 9, 0);
        Members(both, "Zoe \"Leader\" Jove", "Ann \"Recruit\" Mars");
        both.SameRequests("opened");
        var (window, page) = (both.Social.Guild, both.Page<EnbGuildWindow>());
        both.On(window, EnbOwnGuild.Row, 0);
        foreach (var (id, line) in new[] { (EnbGuildWindow.Recruit, "/gc recruit Dax"), (EnbGuildWindow.Tag, "/gc tag Ann \"Dax\""), (EnbGuildWindow.Message, "/gc message Dax"), (EnbGuildWindow.ShowStats, "/gc stats Dax") })
        {
            both.On(window, EnbOwnGuild.Press, id);
            both.Everywhere("types " + id);
            Assert.True(EnbOwnInterface.Replaces((page.ShortC4 is { Open7C: true } name ? name : page.LongC0!).Key));
            foreach (var hit in window.Hits.Where(h => h.Part is EnbOwnGuild.Row or EnbOwnGuild.Press).Take(5).ToArray()) both.On(window, hit.Part, hit.Index);
            both.Type("Dax", "_guildInput");
            both.Compare("typed " + id);
            if (id == EnbGuildWindow.Message)
            {
                // The cursor goes back a letter. (In the line for a name it is at the end again in the next frame, as in retail.)
                Assert.True(both.Stage.Put(0x25));
                Pass(both.Stage);
                both.Compare("a letter back");
            }
            both.On(window, EnbOwnGuild.EntryPress, 1);
            both.Compare("cancel " + id);
            both.SameRequests("cancel " + id);
            both.On(window, EnbOwnGuild.Press, id);
            both.Type("Dax", "_guildInput");
            both.On(window, EnbOwnGuild.EntryPress, 3);
            Assert.Equal([$"line {line} 3"], both.Asked);
            both.SameRequests("confirm " + id);
            both.Compare("confirm " + id);
        }

        // What the server tells.
        Texts(both, "one", "two and a little more", "three");
        Assert.True(both.Social.Guild.Texts.IsOpen && EnbOwnInterface.Replaces(page.TextsBC!.Key));
        both.Compare("three lines");
        Texts(both, [.. Enumerable.Range(0, 40).Select(i => "line " + i + new string('w', i * 3))]);
        both.Compare("many lines");
        for (int i = 0; i < 8; i++)
        {
            both.Wheel(both.Social.Guild.Texts, EnbOwnGuildTexts.Back, 0, "_guildDisplayPage", i == 5 ? 1 : -3 / 3);
            both.Compare("wheel " + i);
        }
        both.On(both.Social.Guild.Texts, EnbOwnWindow.CloseButton);
        Assert.False(both.Social.Guild.Texts.IsOpen || page.TextsBC!.Open7C);
        both.Compare("closed");
        both.SameRequests("closed");

        // Escape closes the window, and the client's.
        Assert.True(both.Stage.Put(0x1B));
        Pass(both.Stage);
        Assert.True(!window.IsOpen && !page.Open7C && both.Panel.PageF8 is null);
    });

    [InstalledRetailFact]
    public void ANewGuildIsAsToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Stage.Panel.SetGuild(-1);
        both.Panel.Choose("Guild Info"u8);
        Pass(both.Stage);
        both.Everywhere("no guild");
        both.SameRequests("opened");
        both.Type("The New", "_guildInput");
        both.Compare("typed");
        both.On(both.Social.Guild, EnbOwnGuild.EntryPress, 3);
        Assert.Equal(["line /gc create The New 3"], both.Asked);
        Assert.True(both.Panel.PageF8 is null && !both.Social.Guild.IsOpen);
    });

    /// <summary>A question of the server about a guild: in the guild's window, and in its own without it.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void AQuestionAboutTheGuildIsAsToday(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        // The window of the view that is shown.
        var question = Assert.IsType<EnbQuestionWindow>(both.Stage.Panel.View.Object34);
        both.Client.MainView1354!.Object34 = question;
        try
        {
            void Ask(string kind, string text)
            {
                ((IEnbViewQuestion)question).Ask(Encoding.ASCII.GetBytes(kind + "\0"), Encoding.ASCII.GetBytes(text + "\0"), 0x140);
                Pass(both.Stage);
            }
            // The answer is held while another question comes: nobody has said yes to that one.
            void Held(EnbOwnWindow window)
            {
                both.Point(new(1, 1));
                both.Point(window.Hits.Single(h => h.Part == EnbOwnGuild.Answer && h.Index == 0).Bounds.Center);
                both.Stage.Put(1);
                question.Close();
                Ask("GUILD_LEAVE_CONFIRM", "Are you sure you want to leave the guild?");
                both.Stage.Put(1, 0x1000);
                Pass(both.Stage);
                Assert.Equal(0, question.TakeAnswer("GUILD_LEAVE_CONFIRM"u8));
            }

            string invites = "Ann is inviting you to join The Longest Name of a Guild there is. Do you accept?";
            Ask("GUILD_RECRUIT_CONFIRM", invites);
            Assert.True(both.Social.Guild.Question.IsOpen && EnbOwnInterface.Replaces(question.Key));
            both.Everywhere("alone");
            both.On(both.Social.Guild.Question, EnbOwnGuild.Answer, 0);
            Assert.Equal(1, question.TakeAnswer("GUILD_RECRUIT_CONFIRM"u8));
            question.Close();
            // A question about something else stays the client's own.
            ((IEnbViewQuestion)question).Ask("OK\0"u8, "Something else\0"u8, 0x140);
            Pass(both.Stage);
            Assert.True(question.Open7C && !both.Social.Guild.Question.IsOpen && !EnbOwnInterface.Replaces(question.Key));
            question.Close();
            Ask("GUILD_RECRUIT_CONFIRM", invites);
            question.Close();
            Ask("GUILD_LEAVE_CONFIRM", "Are you sure you want to leave the guild?");
            both.Compare("another one");
            Held(both.Social.Guild.Question);
            OpenGuild(both, 3);
            both.SameRequests("opened");
            Members(both, "Ann \"Recruit\" Mars");
            both.Everywhere("in the window");
            Assert.False(both.Social.Guild.Question.IsOpen);
            both.On(both.Social.Guild, EnbOwnGuild.Row, 0);
            both.Compare("nothing else is done before the answer");
            both.On(both.Social.Guild, EnbOwnGuild.Answer, 1);
            Assert.Equal(2, question.TakeAnswer("GUILD_LEAVE_CONFIRM"u8));
            // It goes, and another one comes, while the window is open.
            question.Close();
            Pass(both.Stage);
            both.Compare("no question any more");
            Ask("GUILD_RECRUIT_CONFIRM", invites);
            both.Compare("a question into the open window");
            Held(both.Social.Guild);
        }
        finally
        {
            both.Client.MainView1354!.Object34 = null;
        }
    });

    // ---- the group finder

    private static void Rules(Pair both, params bool[] on)
    {
        var group = &((EnbLocalPlayerAuxData*)both.Client.LocalPlayer.Player)->GroupInfo;
        byte One(int i) => on[i] ? (byte)1 : (byte)0;
        (group->LookingForGroup.Value, group->AllowGroupInvite.Value, group->ForceAutoSplit.Value, group->RestrictedLootingRights.Value, group->AutoReleaseLootingRestrictions.Value) = (One(0), One(1), One(2), One(3), One(4));
        group->Object.Property.State = 2;
        Pass(both.Stage);
        EnbGroupWindowTests.EndPacket(both.Client);
    }

    private static void Found(Pair both, params (uint Id, uint Level, uint Race, uint Profession, string Name)[] players)
    {
        EnbGroupFinderWindowTests.Found(both.Page<EnbGroupFinderWindow>().FoundA8!, [.. players.Select(static p => (p.Id, p.Level, p.Race, p.Profession))]);
        Pass(both.Stage);
    }

    [InstalledRetailTheory]
    [InlineData(1, 1)]
    [InlineData(1.25, 2)]
    public void TheGroupFinderIsAsToday(double scale, int seed) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, scale);
        var random = new Random(seed);
        both.Client.Targeting12A4 = new EnbTargeting(both.Client);
        for (int i = 0; i < s_people.Length; i++) EnbSymbolChatTests.SetName(both.Stage.Panel.Add((uint)(100 + i), 1), s_people[i]);
        rig.Said.Clear();
        both.Panel.Choose("Find / Leave"u8);
        Rules(both, false, false, false, false, false);
        both.SameRequests("opened");
        both.Everywhere("alone");
        var (window, page) = (both.Social.Finder, both.Page<EnbGroupFinderWindow>());
        foreach (var (leads, members) in new[] { (true, new[] { "Una", "Vic" }), (false, new[] { "Una" }), (false, System.Array.Empty<string>()) })
        {
            EnbGroupWindowTests.SetGroup(both.Client, leads, -1, "", [.. members.Select((name, i) => (name, (uint)(20 + i), -1))]);
            Rules(both, false, false, false, false, false);
            both.Everywhere($"leads {leads}, with {members.Length}");
            foreach (var hit in window.Hits.Where(h => h.Part is EnbOwnFinder.Rule || h.Part == EnbOwnFinder.Press && h.Index != EnbGroupFinderWindow.Find).ToArray())
            {
                both.On(window, hit.Part, hit.Index);
                both.SameRequests($"{hit.Part} {hit.Index}");
                both.Compare($"{hit.Part} {hit.Index}");
                both.On(window, hit.Part, hit.Index);
                both.SameRequests($"{hit.Part} {hit.Index} again");
            }
            for (int i = 0; i < 5; i++)
            {
                Rules(both, [.. Enumerable.Range(0, 5).Select(n => n == i)]);
                both.Compare("rule " + i);
            }
            Rules(both, false, false, false, false, false);
        }

        // Who looks for one too.
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        Assert.Equal(["action 16 9 0"], both.Asked);
        both.SameRequests("find");
        var found = both.Social.Finder.Found;
        Assert.True(found.IsOpen && EnbOwnInterface.Replaces(page.FoundA8!.Key));
        both.Everywhere("nobody yet");
        for (int step = 0; step < 60; step++)
        {
            string what = $"step {step}: ";
            var rows = found.Hits.Where(h => h.Part == EnbOwnFound.Person).ToArray();
            switch (random.Next(5))
            {
                case 0:
                    Found(both, [.. Enumerable.Range(0, s_people.Length).OrderBy(_ => random.Next()).Take(random.Next(26)).Select(i => ((uint)(100 + i), (uint)random.Next(1, 12) * 5, (uint)random.Next(3), (uint)random.Next(3), s_people[i]))]);
                    what += "list";
                    break;
                case 1:
                    both.On(found, EnbOwnFound.Column, new[] { EnbFoundPlayersWindow.ByName, EnbFoundPlayersWindow.ByKind, EnbFoundPlayersWindow.ByLevel }[random.Next(3)]);
                    what += "sorted";
                    break;
                case 2 or 3 when rows.Length > 0:
                    both.Wheel(found, EnbOwnFound.Person, rows[0].Index, "_finderScroll", random.Next(3) == 0 ? 1 : -1);
                    what += "wheel";
                    break;
                default:
                    if (rows.Length == 0) continue;
                    var row = rows[random.Next(rows.Length)];
                    both.On(found, EnbOwnFound.Person, row.Index);
                    Assert.True(both.Client.Targeting12A4!.IsPending10);
                    NextFixed.Is(page.FoundA8!.PlayerAt(row.Index)->Id0C);
                    both.Asked.Clear();
                    what += "target";
                    break;
            }
            both.SameRequests(what);
            both.Compare(what);
        }

        var at = window.Bounds;
        both.Stage.Point(new(at.X + 30, at.Bottom - 3));
        Frame();
        both.Stage.Put(1);
        both.Stage.Point(new(at.X - 70, at.Bottom + 27));
        Frame();
        both.Stage.Put(1, 0x1000);
        both.Point(new(1, 1));
        both.Compare("moved");
        // A list anew is sorted by the level again.
        both.On(found, EnbOwnFound.Column, EnbFoundPlayersWindow.ByName);
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        both.SameRequests("the list anew");
        both.Compare("the list anew");
        both.On(found, EnbOwnWindow.CloseButton);
        Assert.True(!found.IsOpen && !page.FoundA8!.Open7C && window.IsOpen);
        both.Compare("the list is closed");
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        both.SameRequests("open and closed");
        // A row of the client's own window, moved on by two: the third one, who is not in the sector.
        both.On(window, EnbOwnFinder.Press, EnbGroupFinderWindow.Find);
        EnbGroupFinderWindowTests.Found(page.FoundA8, [.. Enumerable.Range(0, 10).Select(static i => (i == 2 ? 999u : (uint)(100 + i), (uint)(i + 1), 0u, 0u))]);
        page.FoundA8.SliderA0!.SetValue(2f, false);
        EnbSymbolChatTests.Step(page.FoundA8);
        rig.Said.Clear();
        page.FoundA8.OnAction(EnbFoundPlayersWindow.FirstRowId);
        Assert.Equal(["361"], rig.Said);
        rig.Said.Clear();
        Pass(both.Stage);
        both.On(window, EnbOwnWindow.CloseButton);
        Assert.True(!window.IsOpen && both.Panel.PageF8 is null);
        both.Client.Targeting12A4 = null;
    });

    // ---- all of them

    /// <summary>The player moves a window; it stands there again, and its companion goes with it. Without the Modern UI the client's own is seen again.</summary>
    [InstalledRetailFact]
    public void AWindowIsMovedAndGoesWithTheModernUi() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        OpenGuild(both, 3);
        Texts(both, "one");
        var (window, texts, page) = (both.Social.Guild, both.Social.Guild.Texts, both.Page<EnbGuildWindow>());
        var was = window.Bounds;
        both.Stage.Point(new(was.X + 30, was.Bottom - 3));
        Frame();
        both.Stage.Put(1);
        both.Stage.Point(new(was.X - 170, was.Bottom + 57));
        Frame();
        both.Stage.Put(1, 0x1000);
        Frame();
        Frame();
        Assert.Equal((was.X - 200, was.Y + 60), (window.Bounds.X, window.Bounds.Y));
        Assert.Equal(window.Bounds.Right + 4 * both.Stage.Desk.Unit, texts.Bounds.X, 1.0);
        both.Point(new(1, 1));
        both.Compare("moved");
        both.Stage.Chat.Close();
        Assert.True(!window.IsOpen && !texts.IsOpen && page.Open7C && page.TextsBC!.Open7C && !EnbOwnInterface.Replaces(page.Key));
        both.Stage.Chat.Open();
        Pass(both.Stage);
        Assert.True(window.IsOpen && texts.IsOpen);
        both.Stage.Chat.Dispose();
        Assert.True(!window.IsOpen && !texts.IsOpen && page.Open7C && page.TextsBC.Open7C);
    });

    /// <summary>The cross is held while the client puts a new window in the place of that one: the new one stays.</summary>
    internal static void HeldThroughANewPage(Pair both, string name, EnbOwnWindow window)
    {
        both.Panel.Choose(Encoding.ASCII.GetBytes(name));
        Pass(both.Stage);
        both.Stage.Point(new(1, 1));
        Pass(both.Stage);
        both.Stage.Point(window.Hits.Single(static h => h.Part == EnbOwnWindow.CloseButton).Bounds.Center);
        Pass(both.Stage);
        var before = both.Panel.PageF8;
        both.Stage.Put(1);
        both.Panel.ClosePage();
        both.Panel.Choose(Encoding.ASCII.GetBytes(name));
        Pass(both.Stage);
        both.Stage.Put(1, 0x1000);
        Pass(both.Stage);
        Assert.True(window.IsOpen && both.Panel.PageF8 is { Open7C: true } now && now != before, name);
        both.Panel.ClosePage();
        Pass(both.Stage);
        Assert.False(window.IsOpen);
    }

    [InstalledRetailFact]
    public void ANewPageEndsAPress() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        both.Stage.Panel.SetGuild(3);
        HeldThroughANewPage(both, "Friends List", both.Social.Friends);
        HeldThroughANewPage(both, "Guild Info", both.Social.Guild);
        HeldThroughANewPage(both, "Find / Leave", both.Social.Finder);
    });

    private void All(Pair both, Action<string> each)
    {
        both.Stage.Panel.SetGuild(3);
        both.Panel.Choose("Friends List"u8);
        Pass(both.Stage);
        using (var names = new Names(s_people))
        using (var places = new Names([.. s_people.Select((_, i) => s_places[i % s_places.Length])]))
            ((IEnbServerFriends)both.Page<EnbFriendsWindow>()).ShowList(&names.List, &places.List);
        both.Page<EnbFriendsWindow>().OnAction(EnbFriendsWindow.Add);
        Pass(both.Stage);
        each("friends");
        both.Panel.ClosePage();
        both.Panel.Choose("Guild Info"u8);
        Pass(both.Stage);
        using (var lines = new Names([.. s_people.Select(static name => name + " \"Officer\" Jove")]))
        {
            ((IEnbServerGuild)both.Page<EnbGuildWindow>()).ShowMembers(&lines.List);
            ((IEnbServerGuild)both.Page<EnbGuildWindow>()).ShowTexts(&lines.List);
        }
        both.Page<EnbGuildWindow>().OnAction(EnbGuildWindow.Recruit);
        Pass(both.Stage);
        each("guild");
        both.Panel.ClosePage();
        both.Panel.Choose("Find / Leave"u8);
        Pass(both.Stage);
        both.Page<EnbGroupFinderWindow>().OnAction(EnbGroupFinderWindow.Find);
        EnbGroupFinderWindowTests.Found(both.Page<EnbGroupFinderWindow>().FoundA8!, [.. s_people.Select(static (_, i) => ((uint)(100 + i), 5u, 1u, 1u))]);
        Pass(both.Stage);
        each("finder");
        both.Panel.ClosePage();
        Pass(both.Stage);
    }

    [InstalledRetailFact]
    public void AQuietFrameMakesNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        for (int i = 0; i < s_people.Length; i++) EnbSymbolChatTests.SetName(both.Stage.Panel.Add((uint)(100 + i), 1), s_people[i]);
        int seen = 0;
        All(both, what =>
        {
            Assert.True(both.Windows.Length == (what == "friends" ? 1 : 2), what);
            for (int i = 0; i < 40; i++) Frame();
            EnbAllocations.None(300, () => { both.Social.Follow(); EnbOwnInterface.Draw(null!); });
            NextModernChatTests.NoFault();
            seen++;
        });
        Assert.Equal(3, seen);
    });

    [InstalledRetailFact]
    public void AHundredTimesLeaveNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var both = new Pair(rig, _folder, 1);
        (long, int, int) Now() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSurfaceClass.LiveOfThread, both.Stage.Desk.Surface.Textures);
        (long, int, int) first = default;
        for (int i = 0; i < 103; i++)
        {
            All(both, _ => { });
            Assert.Empty(both.Windows);
            both.Asked.Clear();
            both.Stage.Now += EnbOwnSurface.KeptFor + 1;
            rig.Pass(EnbOwnSurface.KeptFor + 1);
            both.Stage.Desk.Surface.Begin(both.Stage.Desk.Size, 1);
            both.Stage.Desk.Surface.End();
            rig.Assets.Dx8!.SetTexture(0, null);
            if (i == 2) first = Now();
        }
        Assert.Equal(first, Now());
    });
}
