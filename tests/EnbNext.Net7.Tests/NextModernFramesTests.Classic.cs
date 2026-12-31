using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

// What NextClassicGroupTests asks, with the group and the earlier client that are made here.
public sealed unsafe partial class NextModernFramesTests
{
    private const string Slots = "remoteShortcut/slot/";

    private static EnbOwnClassicCircles ClassicOf(Crew c)
    {
        // The window of the group that the client itself has.
        c.Client.MainView1354!.Interface1D8 = c.Theirs;
        c.Group.Close();
        var classic = new EnbOwnClassicCircles(c.Desk, c.Client);
        Assert.True(classic.Open());
        return classic;
    }

    private static void EndClassic(Crew c, EnbOwnClassicCircles classic)
    {
        classic.Close();
        c.Client.MainView1354!.Interface1D8 = null;
    }

    // Each circle stands where the earlier client's stands, and says the same.
    private static int CompareClassic(Crew c, EnbOwnClassicCircles classic, string what)
    {
        c.Frame();
        foreach (var hit in classic.Hits)
        {
            string key = $"{Slots}{c.Theirs.Member(hit.Index / 12).Id14}/{hit.Index % 12}";
            NextFixed.Is(key);
            NextFixed.Is(hit.Bounds);
            NextFixed.Is(key, hit.Tip);
        }
        return classic.Hits.Count;
    }

    internal static void TheClassicCirclesAreAsToday(double scale, int width, int height) => WithCrew(c =>
    {
        var classic = ClassicOf(c);
        var rings = new Rings();
        classic.Circles = () => rings;
        int Show(string what, int count, params EnbRemoteShortcutMember[] members)
        {
            (rings.Count, rings.Members) = (count, members);
            c.Point(new(1, 1));
            return CompareClassic(c, classic, what);
        }
        int[] none = [.. Enumerable.Repeat(-1, 12)];
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21), ("Bob", 22), ("Cid", 23), ("Eva", 24));
        var ann = new EnbRemoteShortcutMember(21, "a/1", "Ann", true, [Shortcut(4, "icon_red.tga"), Shortcut(0, "icon_blue.tga"), Shortcut(7, null), Shortcut(9, "icon_green.tga", usable: false)], [0, 4, -1, 7, 9, 3, -1, -1, -1, -1, -1, 0]);
        var bob = new EnbRemoteShortcutMember(22, "b/2", "Bob", false, [Shortcut(1, "icon_grey.tga")], [1, .. none[1..]]) { Online = false };
        var eva = new EnbRemoteShortcutMember(24, "e/3", "Eva", true, [], none);
        Assert.Equal(0, Show("none of his own", 3));
        foreach (int count in new[] { 0, 1, 3, 6, 7, 12, 40 }) Assert.Equal(3 * Math.Min(count, 12), Show("circles " + count, count, ann, bob, eva));
        (rings.Count, rings.Members) = (3, [ann, bob with { Online = true }, eva]);
        c.Frame();
        Assert.Contains(classic.Hits, static h => h.Tip == "Bob: Not in this sector");
        Assert.Equal(3, Show("one who is no member", 3, ann with { Avatar = 77, Key = "x/7" }, eva));

        // A press asks for what lies there, when it can be used and he is here.
        Show("before the presses", 12, ann, bob, eva);
        foreach (var (row, circle, asked) in new[] { (1, 0, "ask 21 0"), (1, 1, "ask 21 4"), (1, 2, ""), (1, 3, "ask 21 7"), (1, 4, ""), (1, 5, ""), (1, 11, "ask 21 0"), (2, 0, ""), (4, 0, "") })
        {
            c.Point(classic.Hits.Single(h => h.Index == row * 12 + circle).Bounds.Center);
            Assert.Equal((EnbOwnGroup.Circle, row * 12 + circle), (classic.Hover.Part, classic.Hover.Index));
            Assert.Equal(row != 2, classic.Elements.OfType<EnbOwnModel>().Any(static m => m.Lit)); // who is away does not light up
            rings.Asked.Clear();
            c.Pair.Stage.Put(1);
            c.Pair.Stage.Put(1, 0x1000);
            Assert.Equal(asked, string.Join(", ", rings.Asked));
        }

        // The right button asks what shall lie there.
        void Choose()
        {
            c.Point(classic.Hits.Single(static h => h.Index == 14).Bounds.Center);
            c.Pair.Stage.Put(2);
            c.Pair.Stage.Put(2, 0x1000);
            c.Frame(0);
            Assert.True(classic.Choice.IsOpen);
        }
        rings.Asked.Clear();
        Choose();
        c.Point(classic.Choice.Hits.Single(static h => (h.Part, h.Index) == (EnbOwnCircleChoice.Choice, 2)).Bounds.Center);
        c.Pair.Stage.Put(1);
        c.Pair.Stage.Put(1, 0x1000);
        c.Frame(0);
        Assert.Equal(["bind a/1 2 4"], rings.Asked);
        Assert.False(classic.Choice.IsOpen);
        c.Point(new(1, 1));
        CompareClassic(c, classic, "it lies there");
        Assert.Equal("About thing 4", classic.Hits.Single(static h => h.Index == 14).Tip);

        // They go with the rows, and what was asked goes with them: no leader, the window closed, a station, no group.
        void Gone(string what, Action go, Action back)
        {
            Choose();
            go();
            c.Frame(0);
            Assert.True(classic.Hits.Count == 0 && !classic.Elements.Any() && !classic.Choice.IsOpen, what);
            back();
            c.Frame(0);
            Assert.True(classic.Hits.Count == 36, what + ", and back");
        }
        (string, uint)[] all = [("Dax", 20), ("Ann", 21), ("Bob", 22), ("Cid", 23), ("Eva", 24)];
        Gone("another one leads", () => c.Members(false, "", false, all), () => c.Members(true, "", false, all));
        Gone("the window is closed", c.Theirs.Close, () => c.Theirs.Open());
        Gone("in a station", () => c.Theirs.WithoutButtonsF1 = true, () => c.Theirs.WithoutButtonsF1 = false);
        Gone("nobody has shortcuts to show", () => classic.Circles = () => null, () => classic.Circles = () => rings);

        // Somebody before them leaves: the rows are others then.
        c.Members(true, "", false, ("Ann", 21), ("Eva", 24));
        c.Point(new(1, 1));
        Assert.Equal(24, CompareClassic(c, classic, "two are left"));
        EndClassic(c, classic);
    }, scale, width, height);

    internal static void TheClassicCirclesMakeNothingInAQuietFrame() => WithCrew(c =>
    {
        var classic = ClassicOf(c);
        var rings = new Rings { Count = 12, Members = [new(21, "a/1", "Ann", true, [Shortcut(4, "icon_red.tga", active: true, ring: 0)], [4, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]), new(22, "b/2", "Bob", false, [], [])] };
        classic.Circles = () => rings;
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21), ("Bob", 22));
        c.Frame();
        Assert.Equal(24, classic.Hits.Count);
        void Quiet()
        {
            c.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        int laid = classic.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(laid, classic.Layouts);
        // Closed, it holds no picture any more.
        classic.Close();
        object icons = typeof(EnbOwnClassicCircles).GetField("_icons", Own)!.GetValue(classic)!;
        Assert.Empty((System.Collections.IDictionary)typeof(EnbOwnCircleIcons).GetField("_known", Own)!.GetValue(icons)!);
        EndClassic(c, classic);
    });
}
