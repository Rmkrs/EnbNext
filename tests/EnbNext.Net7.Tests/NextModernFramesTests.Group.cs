using System.Reflection;
using System.Text;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The others of the group on the ported client beside the earlier client's: the same members give the same rows, bars, signs, texts, menus and requests; and the questions about a group.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    /// <summary>Hears whom the player takes as the target.</summary>
    public class Aims : DispatchProxy
    {
        internal List<string> At = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? with)
        {
            if (method!.Name == "Targeted") At.Add("aims at " + with![0]);
            return method.ReturnType == typeof(bool) ? false : null;
        }
    }

    private sealed class Crew : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-group-" + Guid.NewGuid().ToString("N"));
        private readonly double _scale;
        public readonly NextModernSocialTests.Pair Pair;
        public readonly EnbGroupWindow Theirs;
        public readonly EnbOwnGroup Group;
        public readonly EnbOwnQuestion Question;
        public int Compared;


        public Crew(Rig rig, double scale, bool station = false)
        {
            _scale = scale;
            Directory.CreateDirectory(_folder);
            EnbPlayerRelationship.Forget();
            EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini"); // as the client has them from its start; who is made the target is asked for them
            Pair = new(rig, _folder, scale);
            Client.MainView1354!.Object34 = Pair.Stage.Panel.View.Object34;
            Client.Targeting12A4 = new EnbTargeting(Client);
            var aims = DispatchProxy.Create<IEnbOwnDeeds, Aims>();
            ((Aims)(object)aims).At = Pair.Asked;
            Client.OwnDeeds = aims;
            Theirs = new EnbGroupWindow(Pair.Stage.Panel.Client) { WithoutButtonsF1 = station };
            Theirs.Load();
            Theirs.SetView(Pair.Stage.Panel.View, false);
            Theirs.Open();
            Group = new(Desk, () => Client, () => Theirs);
            Question = new(Desk, () => Client.ShownQuestion, () => Client.IsGroupLeader());
            Assert.True(Group.Open());
            Rig = rig;
        }

        public readonly Rig Rig;
        public EnbSClient Client => Pair.Client;
        public EnbOwnDesk Desk => Pair.Stage.Desk;

        public void Dispose()
        {
            Question.Leave();
            Theirs.SetView(null, false);
            Theirs.Release();
            Client.MainView1354!.Object34 = null;
            Pair.Dispose();
            EnbPlayerRelationship.Forget();
            Directory.Delete(_folder, true);
        }

        public void Members(bool leads, string formation, bool flies, params (string Name, uint Id)[] members)
        {
            EnbGroupWindowTests.SetGroup(Client, leads, flies ? 0 : -1, formation, [.. members.Select(m => (m.Name, m.Id, -1))]);
            Frame(0);
            EnbGroupWindowTests.EndPacket(Client);
        }

        /// <summary>His ship is in the sector.</summary>
        public EnbClientGameObject Ship(uint id, float hull, float hullMost, float shield, float shieldMost)
        {
            var obj = Client.FindClientObjectByObjectId(id) ?? Pair.Stage.Panel.Add(id, 1);
            Vitals(obj, hull, hullMost, shield, shieldMost);
            return obj;
        }

        public void Gone(uint id)
        {
            Client.RemoveGameObject(id);
        }

        public void Frame(uint passed = 20)
        {
            Rig.Pass(passed);
            Client.FrameTime += passed;
            Pair.Stage.Now += passed;
            EnbSymbolChatTests.Step(Theirs);
            Question.Follow();
            Desk.Step();
            EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        public void Sign(int member, string? sign, bool target = false)
        {
            if (sign is null) return;
            byte* name = stackalloc byte[0x40];
            Theirs.Member(member).Name04.Span.CopyTo(new Span<byte>(name, 0x3F));
            fixed (byte* text = Encoding.ASCII.GetBytes(sign + "\0")) Theirs.ShowSign(text, name, target ? 1 : 0);
        }

        private static readonly Dictionary<string, int> s_parts = new() { ["member"] = EnbOwnGroup.Member, ["symbol"] = EnbOwnGroup.Sign, ["hull"] = EnbOwnGroup.Hull, ["shield"] = EnbOwnGroup.Shield, ["formation"] = EnbOwnGroup.Formation };

        public void Compare(string what, uint passed = 20)
        {
            Frame(passed);
            NextFixed.Window(what, Group);
            Compared += Group.Elements.Count();
        }

        private static string KeyOf(int part, int index) => part == EnbOwnGroup.Formation ? "group/formation" : $"group/{s_parts.First(p => p.Value == part).Key}/{index}";

        public void Point(EnbUiPoint at)
        {
            Pair.Stage.Point(at);
            Frame(0);
            Frame(0);
        }

        public void PointAt(int part, int index) => Point(Group.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center);

        public void Click(ushort button)
        {
            Pair.Stage.Put(button);
            Pair.Stage.Put(button, 0x1000);
            Frame(0);
        }

        public IReadOnlyList<EnbModernMenuItem> Menu
        {
            get
            {
                object menu = typeof(EnbOwnMenu).GetField("_menu", Own)!.GetValue(Desk.Menu)!;
                return (IReadOnlyList<EnbModernMenuItem>)typeof(EnbModernMenu).GetField("items", Own)!.GetValue(menu)!;
            }
        }
    }

    private static void WithCrew(Action<Crew> body, double scale = 1, int width = 1024, int height = 768, bool station = false) => Rig.With(rig =>
    {
        using var crew = new Crew(rig, scale, station);
        rig.Said.Clear();
        body(crew);
        Assert.Empty(rig.Said);
    }, width, height);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1, 640, 480)]
    [InlineData(1.25, 1600, 900)]
    [InlineData(1.5, 2560, 1440)]
    public void TheGroupIsAsToday(double scale, int width, int height) => WithCrew(c =>
    {
        c.Compare("nobody");
        Assert.Empty(c.Group.Elements);
        c.Members(false, "", false, ("Dax", 20));
        c.Compare("one who is not there");
        c.Ship(20, 100, 200, .5f, 300);
        c.Compare("his ship");
        c.Ship(20, 50, 200, .25f, 300);
        for (int i = 0; i < 12; i++) c.Compare("he is hit " + i, 100);
        c.Ship(20, 180, 200, .9f, 300);
        c.Compare("and mended");
        c.Ship(20, 0, 0, 0, 0);
        c.Compare("without hull and shield");
        c.Members(true, "", false, ("Dax", 20), ("Annabel of the very long name Mmm", 21), ("Bob", 22), ("Cid", 23), ("Eva", 24));
        c.Ship(20, 100, 200, .5f, 300);
        c.Ship(22, 1, 200, 1, 300);
        c.Compare("five");
        foreach (var (part, index) in new[] { (EnbOwnGroup.Member, 0), (EnbOwnGroup.Hull, 0), (EnbOwnGroup.Shield, 0), (EnbOwnGroup.Hull, 1), (EnbOwnGroup.Shield, 2), (EnbOwnGroup.Hull, 4) })
        {
            if (part == EnbOwnGroup.Member)
            {
                var row = c.Group.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
                c.Point(new(row.Center.X, row.Y + 6));
                Assert.Equal((part, index), (c.Group.Hover.Part, c.Group.Hover.Index));
                Assert.Null(c.Group.Tip);
            }
            else
            {
                c.PointAt(part, index);
                Assert.Equal((part, index), (c.Group.Hover.Part, c.Group.Hover.Index));
                Assert.NotEmpty(c.Group.Tip!);
            }
            c.Compare($"the mouse on {part} of {index}");
        }
        c.Point(new(1, 1));

        // The numbers follow while the mouse stands there.
        c.PointAt(EnbOwnGroup.Hull, 0);
        string full = c.Group.Tip!;
        c.Ship(20, 70, 200, .5f, 300);
        c.Compare("hit under the mouse");
        Assert.NotEqual(full, c.Group.Tip);
        c.Point(new(1, 1));
        for (int i = 0; i < 15; i++) c.Compare("the bars come to rest", 1000);

        // Who asks for help lights up, off and on, for fifteen seconds.
        c.Theirs.OfferPlayer(21);
        var looks = new HashSet<int>();
        for (int i = 0; i < 400 && looks.Count < 2; i++)
        {
            c.Compare("he asks for help " + i, 100);
            looks.Add(c.Group.Elements.Count());
        }
        Assert.Equal(2, looks.Count);
        for (int i = 0; i < 16; i++) c.Frame(1000);
        c.Compare("and no more");

        // What one of them says with a sign.
        c.Sign(0, "G_TARGET", true);
        c.Sign(2, "G_HELP");
        c.Compare("signs");
        Assert.Equal(1, c.Group.Hits.Count(h => h.Part == EnbOwnGroup.Sign));
        // They move from when they came, and from the beginning when the same one comes again.
        uint[] Since() => [.. c.Group.Elements.OfType<EnbOwnModel>().Where(m => m.Runs && m.Since != 0).Select(m => m.Since)];
        uint came = c.Pair.Stage.Now;
        Assert.Equal([came, came], Since());
        c.Frame(1000);
        Assert.Equal([came, came], Since());
        c.Sign(0, "G_TARGET", true);
        c.Frame();
        Assert.Equal([c.Pair.Stage.Now, came], Since());
        c.PointAt(EnbOwnGroup.Sign, 0);
        c.Compare("on the sign");
        c.Point(new(1, 1));
        for (int i = 0; i < 6; i++) c.Frame(1000);
        c.Sign(0, null);
        c.Sign(2, null);
        c.Compare("they are gone");

        c.Theirs.StartLooking();
        c.Compare("a formation");
        c.PointAt(EnbOwnGroup.Formation, 0);
        c.Compare("the mouse on it");
        c.Point(new(1, 1));
        for (int i = 0; i < 16; i++) c.Frame(1000);
        c.Compare("no more");

        c.Gone(20);
        c.Compare("one is gone");
        c.Members(false, "", false, ("Bob", 22), ("Eva", 24));
        c.Compare("two");
        c.Members(false, "", false);
        c.Compare("nobody again");
        Assert.Empty(c.Group.Elements);
        Assert.True(c.Compared > 1000);
    }, scale, width, height);

    /// <summary>One of them docks and the player stays outside: his bars are empty at once, in the client's own window (00595530, 005DC390) and in Next's, and full at once when he is back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoLeavesTheSectorHasEmptyBarsAtOnce() => WithCrew(c =>
    {
        c.Members(false, "", false, ("Dax", 20));
        c.Frame();
        float[] Bars() => [.. c.Group.Elements.OfType<EnbOwnModel>().Select(m => m.Filled!.Value)];
        Assert.Equal([0f, 0f, 0f, 0f], Bars());
        c.Ship(20, 200, 200, 1f, 300);
        c.Frame();
        c.Frame();
        Assert.Equal([1f, 1f, 1f, 1f], Bars());
        c.Gone(20);
        c.Frame();
        Assert.Equal([0f, 0f, 0f, 0f], Bars());
        var gauges = c.Theirs.Member(0).Gauges2C!;
        Assert.Null(gauges.Target04);
        Assert.Equal((0f, 0f, 0f, 0f), (gauges.Hull24.Value68, gauges.Hull24.Shown70, gauges.Shield20.Value68, gauges.Shield20.Shown70));
        c.Ship(20, 200, 200, 1f, 300);
        c.Frame();
        Assert.Equal([1f, 1f, 1f, 1f], Bars());
    });

    /// <summary>The reactor of his own is known wherever they are, and yet it is empty with the hull and the shield when one is in another sector, and back with them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheReactorGoesWithTheOtherBars() => WithCrew(c =>
    {
        c.Group.Others = new Far { Reactor = 80 };
        c.Members(false, "", false, ("Dax", 20));
        c.Ship(20, 200, 200, 1f, 300);
        c.Frame();
        c.Frame();
        float[] Bars() => [.. c.Group.Elements.OfType<EnbOwnModel>().Select(m => m.Filled!.Value)];
        Assert.Equal([1f, 1f, 1f, 1f, .8f, .8f], Bars());
        c.Gone(20);
        c.Frame();
        Assert.Equal([0f, 0f, 0f, 0f, 0f, 0f], Bars());
        c.PointAt(EnbOwnGroup.Reactor, 0);
        Assert.Equal("Reactor: 0%", c.Group.Tip);
        c.Ship(20, 200, 200, 1f, 300);
        c.Frame();
        Assert.Equal([1f, 1f, 1f, 1f, .8f, .8f], Bars());
    });

    /// <summary>One of the player's own who shares his reactor has it before the hull; the hull keeps its length.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisOwnHaveTheirReactorToo() => WithCrew(c =>
    {
        c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
        c.Ship(20, 200, 200, 1f, 300);
        c.Frame();
        c.Frame();
        EnbUiRect[] Of(int index) => [.. c.Group.Hits.Where(h => h.Index == index && h.Part is EnbOwnGroup.Reactor or EnbOwnGroup.Hull or EnbOwnGroup.Shield).Where(h => h.Index == index).OrderBy(h => h.Bounds.X).Select(h => h.Bounds)];
        var (before, hers) = (Of(0), Of(1));
        int models = c.Group.Elements.OfType<EnbOwnModel>().Count();
        var hull = c.Group.Elements.OfType<EnbOwnModel>().First().Bounds;
        var far = new Far { Reactor = 50 };
        c.Group.Others = far;
        c.Compare("with a reactor");
        var now = Of(0);
        Assert.Equal((2, 3), (before.Length, now.Length));
        Assert.Equal(hers, Of(1));
        Assert.Equal((before[0].X, before[1].Right), (now[0].X, now[2].Right), (a, b) => Math.Abs(a.Item1 - b.Item1) < .01 && Math.Abs(a.Item2 - b.Item2) < .01);
        Assert.True(Math.Abs(now[0].Right - now[1].X) < .01 && Math.Abs(now[1].Right - now[2].X) < .01);
        var first = c.Group.Elements.OfType<EnbOwnModel>().Where(m => m.Filled == .5f).ToArray();
        Assert.Equal(2, first.Length);
        Assert.Equal(models + 2, c.Group.Elements.OfType<EnbOwnModel>().Count());
        Assert.Contains(c.Group.Elements.OfType<EnbOwnModel>(), m => Math.Abs(m.Bounds.Width - hull.Width) < .01 && m.Bounds.X > hull.X + 1);
        c.PointAt(EnbOwnGroup.Reactor, 0);
        Assert.Equal("Reactor: 50%", c.Group.Tip);
        far.Reactor = 7;
        c.Frame();
        Assert.Equal("Reactor: 7%", c.Group.Tip);
        c.Pair.Asked.Clear();
        c.Click(1);
        Assert.Equal(["aims at 20"], c.Pair.Asked);
        void Quiet()
        {
            c.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        far.Reactor = null;
        c.Frame();
        Assert.Equal(before, Of(0));
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheNamesStandBesideTheBars(double scale, int width, int height) => WithCrew(c =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-beside-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, c.Desk.Size);
        layout.Begin();
        layout.Create("Mine", false);
        layout.SetOption(EnbOwnGroup.NameBeside, true);
        Assert.True(layout.Save(), layout.Error);
        c.Members(false, "", false, ("Dax", 20), ("Annabel of the very long name Mmm", 21));
        c.Ship(20, 100, 200, .5f, 300);
        c.Compare("as it is made");
        c.Desk.Layout = layout;
        c.Compare("beside");
        c.Sign(0, "G_TARGET", true);
        c.Sign(1, "G_TARGET", true);
        c.Compare("with signs");
        c.Theirs.StartLooking();
        c.Compare("a formation");
        Directory.Delete(folder, true);
    }, scale, width, height);

    /// <summary>A group the player has put somewhere stands still as others join it, with each scale of the interface.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void AGroupStandsStillAsOthersJoin(double scale) => WithCrew(c =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-joins-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        (c.Desk.Factor, c.Desk.Layout) = (scale, layout);
        layout.SetContext(false, c.Desk.Size, scale);
        layout.Begin();
        layout.Create("Mine", false);
        layout.Set(EnbUiGroup.ModernGroup, new(-.3, -.1, 1));
        Assert.True(layout.Save(), layout.Error);
        EnbUiPoint? corner = null;
        for (int count = 1; count <= 5; count++)
        {
            c.Members(false, "", false, [.. Enumerable.Range(0, count).Select(static i => ("Member" + i, (uint)(20 + i)))]);
            c.Frame();
            var rows = c.Group.Hits.Where(static h => h.Part == EnbOwnGroup.Member).Select(h => layout.Apply(EnbUiGroup.ModernGroup, h.Bounds)).ToList();
            Assert.Equal(count, rows.Count);
            corner ??= rows[0].BottomRight;
            Assert.Equal(corner.Value, rows[0].BottomRight);
        }

        Directory.Delete(folder, true);
    }, scale, 1920, 1080);

    /// <summary>Whom the client knows is shown by his first name.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhomTheClientKnowsHasHisFirstName()
    {
        using var before = new EnbChatPanelTests(); // what the world of the persons sets
        EnbCharacterViewTests.With(rig =>
        {
            using var c = new Crew(rig, 1);
            c.Pair.Stage.Panel.Person(20, "Daxter");
            c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
            c.Compare("one whom it knows");
            c.Point(new(c.Group.Hits.Last(h => (h.Part, h.Index) == (EnbOwnGroup.Member, 0)).Bounds.X + 12, c.Group.Hits.Last(h => (h.Part, h.Index) == (EnbOwnGroup.Member, 0)).Bounds.Y + 6));
            c.Click(2);
            Assert.Equal("Daxter", typeof(EnbModernMenu).GetField("title", Own)!.GetValue(typeof(EnbOwnMenu).GetField("_menu", Own)!.GetValue(c.Desk.Menu)!));
        });
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void InAStationOnlyTheNamesAreShown(double scale, int width, int height) => WithCrew(c =>
    {
        c.Members(true, "", false, ("Dax", 20), ("Annabel of the very long name that goes on and on Mmm", 21));
        c.Theirs.Refill(true);
        c.Compare("in the station");
        Assert.Equal(2, c.Group.Hits.Count());
        c.PointAt(EnbOwnGroup.Member, 1);
        c.Compare("the mouse on one");
        var heard = new List<string>();
        var sound = c.Desk.Sound;
        c.Desk.Sound = heard.Add;
        c.Click(1);
        c.Desk.Sound = sound;
        Assert.Empty(c.Pair.Asked);
        Assert.Empty(heard);
        Menus(c, true);
        c.Members(false, "", false, ("Dax", 20));
        c.Theirs.Refill(true);
        c.Compare("one");
        Menus(c, true);
    }, scale, width, height, true);

    // The menu of each of them, beside the earlier client's, and all that can be chosen in it.
    private static void Menus(Crew c, bool station = false)
    {
        c.Point(new(1, 1));
        c.Compare("the menus of " + c.Theirs.Count);
        for (int i = 0; i < c.Theirs.Count; i++)
        {
            void Open()
            {
                var row = c.Group.Hits.Last(h => (h.Part, h.Index) == (EnbOwnGroup.Member, i)).Bounds;
                c.Point(new(row.X + 12, row.Y + 6));
                c.Click(2);
                Assert.True(c.Desk.Menu.IsOpen);
            }
            Open();
            var items = c.Menu;
            NextFixed.Is(items.Select(e => (e.Label, e.Enabled, e.Section)));
            if (station) Assert.Equal(c.Client.IsGroupLeader() ? 3 : 2, items.Count);
            for (int e = 0; e < items.Count; e++)
            {
                if (!items[e].Enabled) continue;
                c.Desk.Menu.Close();
                Open();
                c.Pair.Asked.Clear();
                var bounds = c.Desk.Menu.Entries.ElementAt(e).Bounds;
                c.Point(bounds.Center);
                c.Click(1);
                Assert.False(c.Desk.Menu.IsOpen);
                if (items[e].Label is "Leave group" or "Disband group")
                {
                    var question = c.Client.ShownQuestion!;
                    Assert.Equal((true, "GROUP_LEAVE"), (question.Open7C, Encoding.ASCII.GetString(question.Name18C)));
                    question.Close();
                    c.Frame();
                    continue;
                }
                    if (items[e].Label == "Target" && c.Pair.Asked.Count == 0)
                {
                    // Who is not in the sector is no target, as in retail.
                    Assert.Null(c.Client.FindClientObjectByObjectId(c.Theirs.Member(i).Id14));
                    continue;
                }
                Assert.Single(c.Pair.Asked);
                NextFixed.Is((items[e].Label, c.Pair.Asked[0]));
            }
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCanBeDoneWithTheGroup() => WithCrew(c =>
    {
        Set(&Ship(c.Client.FindClientObjectByObjectId(9)!)->Owner, "Captain Me");
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21));
        c.Ship(20, 100, 200, .5f, 300);
        c.Frame();
        Menus(c);
        c.Members(true, "Block", true, ("Dax", 20));
        c.Frame();
        Menus(c);
        foreach (var (formation, flies) in new[] { ("", false), ("Block", false), ("Block", true) })
        {
            c.Members(false, formation, flies, ("Dax", 20));
            c.Frame();
            Menus(c);
        }

        // One whom the server does not know yet can be thrown out only.
        c.Members(true, "", false, ("Zoe", 0));
        c.Frame();
        Menus(c);

        // A click on the row, on a bar and on the sign.
        c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
        c.Ship(21, 1, 1, 1, 1);
        c.Frame();
        c.Compare("both");
        foreach (var part in new[] { EnbOwnGroup.Member, EnbOwnGroup.Hull, EnbOwnGroup.Shield })
        {
            c.Pair.Asked.Clear();
            if (part == EnbOwnGroup.Member) c.Point(new(c.Group.Hits.Last(h => (h.Part, h.Index) == (part, 1)).Bounds.X + 12, c.Group.Hits.Last(h => (h.Part, h.Index) == (part, 1)).Bounds.Y + 6));
            else c.PointAt(part, 1);
            c.Click(1);
            Assert.Equal(["aims at 21"], c.Pair.Asked);
        }
        // The first has left, and the server's list begins with another one than the window's: it is he who was clicked.
        c.Members(false, "", false, ("Bob", 22), ("Ann", 21));
        c.Point(new(1, 1));
        Assert.Equal([21u, 22u], [c.Theirs.Member(0).Id14, c.Theirs.Member(1).Id14]);
        c.Pair.Asked.Clear();
        c.PointAt(EnbOwnGroup.Hull, 0);
        c.Click(1);
        Assert.Equal(["aims at 21"], c.Pair.Asked);
        c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
        c.Members(false, "", false, ("Dax", 20));
        c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
        c.Pair.Asked.Clear();
        c.Sign(0, "G_TARGET", true);
        c.Point(new(1, 1)); // a press takes the light away until the mouse moves
        c.Compare("a sign");
        c.PointAt(EnbOwnGroup.Sign, 0);
        EnbGadget.EventFlags = 0x50; // what the last press of the client left
        c.Click(1);
        Assert.Equal(0x50u, EnbGadget.EventFlags);
        Assert.Equal(["target of 20"], c.Pair.Asked);

        // The line of the formation opens the menu too.
        c.Point(new(1, 1));
        c.Members(false, "Block", false, ("Dax", 20));
        c.Theirs.StartLooking();
        c.Compare("a formation");
        c.PointAt(EnbOwnGroup.Formation, 0);
        c.Click(1);
        c.Point(new(1, 1));
        Assert.Contains(c.Menu, e => e.Label == "Form up" && e.Enabled);

        // He goes while his menu is open, and another one stands in his row.
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21));
        c.Desk.Menu.Close();
        c.Frame();
        c.Point(new(c.Group.Hits.Last(h => (h.Part, h.Index) == (EnbOwnGroup.Member, 0)).Bounds.X + 12, c.Group.Hits.Last(h => (h.Part, h.Index) == (EnbOwnGroup.Member, 0)).Bounds.Y + 6));
        c.Click(2);
        var remove = c.Menu.Single(e => e.Label == "Remove from group");
        c.Members(true, "", false, ("Ann", 21));
        c.Pair.Asked.Clear();
        remove.Run!();
        Assert.Empty(c.Pair.Asked);
        c.Members(true, "", false, ("Ann", 21), ("Dax", 20));
        remove.Run!();
        Assert.Equal(["action 15 20 0"], c.Pair.Asked);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheQuestionsAboutAGroupAreAsToday(double scale, int width, int height) => WithCrew(c =>
    {
        var question = c.Client.ShownQuestion!;
        void Same(string what)
        {
            c.Frame();
            c.Frame();
            Assert.True(c.Question.IsOpen && EnbOwnInterface.Replaces(question.Key), what);
            NextFixed.Is(c.Question.Elements.OfType<EnbOwnFrame>().Select(f => f.Bounds));
            var here = c.Question.Elements.OfType<EnbInterfaceTextElement>().ToList();
            NextFixed.Is(here.Count);
            for (int i = 0; i < here.Count; i++)
                NextFixed.Is(here[i].Bounds, here[i].Texture, here[i].Fill, here[i].Opacity);
            for (int i = 0; i < 2; i++) NextFixed.Is(Id(i), c.Question.Hits.Single(h => (h.Part, h.Index) == (EnbOwnQuestion.Answer, i)).Bounds);
            c.Compared += here.Count;
        }
        bool invites = true;
        string Id(int answer) => "group/" + (invites ? answer == 0 ? "Accept" : "Reject" : answer == 0 ? "Leave" : "CancelLeave");
        void Answer(int answer)
        {
            var bounds = c.Question.Hits.Single(h => (h.Part, h.Index) == (EnbOwnQuestion.Answer, answer)).Bounds;
            c.Pair.Stage.Point(bounds.Center);
            c.Frame();
            Same("the mouse on " + answer);
            c.Pair.Asked.Clear();
            c.Pair.Stage.Put(1);
            c.Pair.Stage.Put(1, 0x1000);
            c.Frame();
            c.Frame();
            Assert.False(question.Open7C || c.Question.IsOpen);
            NextFixed.Is((object)c.Pair.Asked);
            c.Pair.Stage.Point(new(1, 1));
            c.Frame();
        }
        foreach (int answer in new[] { 0, 1 })
        {
            string text = "Dax invites you to join a group with a text that is long enough to need more than one line of the window.";
            question.Ask("GROUP_INVITE\0"u8, false, Encoding.ASCII.GetBytes(text + "\0"), 0x140, false, false);
            Same("invited");
            // Nothing behind it is pressed.
            c.Pair.Stage.Point(new(3, 3));
            c.Frame();
            Assert.True(c.Pair.Stage.Put(1));
            Assert.True(question.Open7C);
            c.Pair.Stage.Put(1, 0x1000);
            Answer(answer);
        }
        invites = false;
        foreach (var (leads, answer) in new[] { (true, 0), (false, 0), (false, 1), (true, 1) })
        {
            c.Members(leads, "", false, ("Dax", 20));
            c.Theirs.OnAction(EnbGroupWindow.LeaveId);
            Same("leave, " + leads);
            Answer(answer);
        }

        // The answer is held while another question comes: nobody has said yes to that one.
        question.Ask("GROUP_INVITE\0"u8, false, "Dax\0"u8, 0x140, false, false);
        c.Frame();
        c.Frame();
        c.Pair.Stage.Point(c.Question.Hits.Single(h => (h.Part, h.Index) == (EnbOwnQuestion.Answer, 0)).Bounds.Center);
        c.Frame();
        c.Pair.Asked.Clear();
        int lines = c.Question.Elements.OfType<EnbInterfaceTextElement>().Count();
        c.Pair.Stage.Put(1);
        question.Close();
        question.Ask("GROUP_INVITE\0"u8, false, "Bob invites you to join a group with a text that is long enough to need more than one line of the window.\0"u8, 0x140, false, false);
        c.Pair.Stage.Put(1, 0x1000);
        c.Frame();
        Assert.True(question.Open7C);
        Assert.Empty(c.Pair.Asked);
        Assert.True(c.Question.Elements.OfType<EnbInterfaceTextElement>().Count() > lines); // and it says the other one
        c.Frame();
        c.Frame();
        question.Close();
        question.Ask("GROUP_INVITE\0"u8, false, "Dax\0"u8, 0x140, false, false); // between two frames, with no press
        c.Frame();
        Assert.Equal(lines, c.Question.Elements.OfType<EnbInterfaceTextElement>().Count());
        question.Close();
    }, scale, width, height);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupMakesNothingInAQuietFrame() => WithCrew(c =>
    {
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21));
        var dax = c.Ship(20, 100, 200, .5f, 300);
        c.Frame();
        c.PointAt(EnbOwnGroup.Hull, 0);
        void Quiet()
        {
            c.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        int laid = c.Group.Layouts;
        EnbAllocations.None(300, Quiet);
        NextModernChatTests.NoFault();
        Assert.Equal(laid, c.Group.Layouts);
        // Nor does one in which a bar moves or one asks for help.
        float shield = .5f;
        c.Theirs.OfferPlayer(20);
        void Moves()
        {
            Ship(dax)->ShieldPercent.LastValue = shield = shield > .9f ? .1f : shield + .001f;
            c.Pair.Stage.Now += 20;
            Quiet();
        }
        for (int i = 0; i < 900; i++) Moves();
        EnbAllocations.None(300, Moves);
        Assert.True(c.Group.Layouts > laid + 1000);
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            c.Group.Close();
            Assert.True(c.Group.Open());
            c.Frame(0);
            Assert.NotEmpty(c.Group.Elements);
            c.PointAt(EnbOwnGroup.Member, 1);
            c.Click(2);
            c.Desk.Menu.Close();
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });
}
