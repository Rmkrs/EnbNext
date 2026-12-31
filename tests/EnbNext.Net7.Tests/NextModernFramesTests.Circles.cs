using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The shortcuts of the player's other characters beside their rows.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    private sealed class Rings : IEnbNextCircles
    {
        public readonly List<string> Asked = [];
        public int Count { get; set; } = 3;
        public EnbRemoteShortcutMember[] Members { get; set; } = [];
        public void Bind(string key, int circle, int place)
        {
            Asked.Add($"bind {key} {circle} {place}");
            Members = [.. Members.Select(m => m.Key == key ? m with { Bindings = [.. m.Bindings.Select((b, i) => i == circle ? place : b)] } : m)];
        }
        public void Ask(uint avatar, int place) => Asked.Add($"ask {avatar} {place}");
    }

    private static EnbRemoteShortcut Shortcut(int slot, string? icon, bool usable = true, bool cooling = false, bool active = false, int ring = -1, float red = 1)
        => new(slot, "Thing " + slot, "About thing " + slot, icon, red, 1, 1, usable, cooling, active) { RangeFrame = ring };

    private readonly record struct Ring(string Kind, EnbUiRect Bounds, bool Lit, bool Dim, int Range, float Bright, EnbRgb? Fill);

    private static List<Ring> RingsHere(EnbOwnWindow window, bool group) => [.. window.Elements.SkipWhile(e => group && !IsCircle(e)).Where(e => !group || e is EnbOwnIcon || IsCircle(e) || e is EnbOwnModel { Art: var art } && s_ringArt.Contains(art.Design.Width)).Select(e => e switch
    {
        EnbOwnIcon icon => new Ring("picture", icon.Bounds, false, false, -1, icon.Brightness, icon.Fill),
        EnbOwnModel model => new("model", model.Bounds, model.Lit, model.Colour is not null, model.Range?.Picture ?? -1, 1, null),
        EnbOwnFrame frame => new("frame", frame.Bounds, false, false, -1, 1, null),
        _ => throw new InvalidOperationException(e.ToString()),
    })];

    private static readonly HashSet<double> s_ringArt = [];
    private static bool IsCircle(object e) => e is EnbOwnModel model && s_ringArt.Contains(model.Art.Design.Width);

    private static void CompareRings(Crew c, string what, bool moved = false)
    {
        if (moved)
        {
            c.Frame();
        }
        else c.Compare(what);
        foreach (var name in new[] { ("tsi01a_short", (string?)"BTTN_0_00"), ("itemon", null), ("if_targ", null), ("item_timer", null) }) s_ringArt.Add(c.Desk.Models[name.Item1, name.Item2]!.Design.Width);
        var choice = c.Group.Choice;
        List<Ring> here = [.. RingsHere(c.Group, true), .. choice.IsOpen ? RingsHere(choice, false) : []];
        NextFixed.Window(what, choice.IsOpen ? [c.Group, choice] : [c.Group]);
        NextFixed.Is(here.Count);
        c.Compared += here.Count;
        foreach (var hit in c.Group.Hits.Where(h => h.Part == EnbOwnGroup.Circle))
        {
            string key = $"remoteShortcut/slot/{c.Theirs.Member(hit.Index / 12).Id14}/{hit.Index % 12}";
            NextFixed.Is(key);
            NextFixed.Is(hit.Bounds);
            NextFixed.Is(key, hit.Tip);
        }
        if (choice.IsOpen)
        {
            foreach (var hit in choice.Hits)
            {
                NextFixed.Is(hit.Bounds);
                if (hit.Part == EnbOwnCircleChoice.Choice) NextFixed.Is(hit.Tip);
            }
        }
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheShortcutsOfTheOthersStandBesideTheirRows(double scale, int width, int height) => WithCrew(c =>
    {
        var rings = new Rings();
        c.Group.Circles = () => rings;
        void Show(string what, int count, params EnbRemoteShortcutMember[] members)
        {
            (rings.Count, rings.Members) = (count, members);
            c.Point(new(1, 1));
            c.Compare(what); // where the earlier client's rows are, which its circles go by
            CompareRings(c, what);
        }
        int[] none = [.. Enumerable.Repeat(-1, 12)];
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21), ("Bob", 22));
        c.Ship(20, 100, 200, .5f, 300);
        c.Ship(21, 100, 200, .5f, 300);
        var ann = new EnbRemoteShortcutMember(21, "a/1", "Ann", true, [Shortcut(4, "icon_red.tga"), Shortcut(0, "icon_blue.tga", red: .5f), Shortcut(7, null), Shortcut(9, "icon_green.tga", usable: false)], [0, 4, -1, 7, 9, 3, -1, -1, -1, -1, -1, 0]);
        var bob = new EnbRemoteShortcutMember(22, "b/2", "Bob", false, [Shortcut(1, "icon_grey.tga", active: true, cooling: true, ring: 0)], [1, .. none[1..]]) { Online = false };
        Show("none of his own", 3);
        foreach (int count in new[] { 0, 1, 3, 6, 7, 12, 40 }) Show("circles " + count, count, ann, bob);
        // Offline is only he whose client is gone; the other one is somewhere else, and as dark.
        string[] SaidOfBob() => [.. c.Group.Hits.Where(static h => h.Part == EnbOwnGroup.Circle && h.Index / 12 == 2).Select(static h => h.Tip!).Distinct()];
        Assert.Equal(["Bob: Offline"], SaidOfBob());
        (rings.Count, rings.Members) = (3, [ann, bob with { Online = true }]);
        c.Frame();
        Assert.Equal(["Bob: Not in this sector"], SaidOfBob());
        Assert.Contains(c.Group.Elements.OfType<EnbOwnModel>(), static m => m.Colour == EnbOwnModel.Dim);
        foreach (var one in new[] { Shortcut(4, "icon_red.tga", active: true), Shortcut(4, "icon_red.tga", cooling: true), Shortcut(4, "icon_red.tga", ring: 0), Shortcut(4, "icon_red.tga", ring: 15, active: true, cooling: true, usable: false) })
            Show("how it is " + one, 6, ann with { Slots = [one, Shortcut(0, "icon_blue.tga")] }, bob);
        Show("one who is no member", 3, ann with { Avatar = 77, Key = "x/7" });

        // A press asks for what lies there, when it can be used and he is here.
        Show("before the presses", 12, ann, bob);
        foreach (var (row, circle, asked) in new[] { (1, 0, "ask 21 0"), (1, 1, "ask 21 4"), (1, 2, ""), (1, 3, "ask 21 7"), (1, 4, ""), (1, 5, ""), (1, 11, "ask 21 0"), (2, 0, "") })
        {
            c.PointAt(EnbOwnGroup.Circle, row * 12 + circle);
            CompareRings(c, "the mouse on " + circle);
            rings.Asked.Clear();
            c.Pair.Stage.Put(1);
            c.Pair.Stage.Put(1, 0x1000);
            Assert.Equal(asked, string.Join(", ", rings.Asked));
        }

        // The right button asks what shall lie there.
        void Choose(int circle)
        {
            c.PointAt(EnbOwnGroup.Circle, 12 + circle);
            c.Pair.Stage.Put(2);
            c.Pair.Stage.Put(2, 0x1000);
            c.Frame(0);
            Assert.True(c.Group.Choice.IsOpen);
            var frame = c.Group.Choice.Elements.OfType<EnbOwnFrame>().Single();
            Assert.True(frame.Places[12].X - frame.Places[0].X > .6f, "its middle, which shines, is a band"); //
            c.Point(new(1, 1));
            CompareRings(c, "choose " + circle);
        }
        foreach (int entry in new[] { 0, 1, 4 })
        {
            Choose(2);
            c.Point(c.Group.Choice.Hits.Single(h => (h.Part, h.Index) == (EnbOwnCircleChoice.Choice, entry)).Bounds.Center);
            CompareRings(c, "the mouse on entry " + entry);
            rings.Asked.Clear();
            c.Pair.Stage.Put(1);
            c.Pair.Stage.Put(1, 0x1000);
            c.Frame(0);
            Assert.False(c.Group.Choice.IsOpen);
            NextFixed.Is(Assert.Single(rings.Asked));
            c.Point(new(1, 1));
            CompareRings(c, "it lies there");
        }
        // On its frame nothing happens; beside it: closed, and nothing else.
        rings.Asked.Clear();
        Choose(2);
        var panel = c.Group.Choice.Hits.Single(h => h.Part == EnbOwnCircleChoice.Panel).Bounds;
        c.Point(new(panel.X + 1, panel.Y + 1));
        c.Pair.Stage.Put(1);
        c.Pair.Stage.Put(1, 0x1000);
        c.Frame(0);
        Assert.True(c.Group.Choice.IsOpen);
        c.Point(new(1, 1));
        c.Pair.Stage.Put(1);
        c.Pair.Stage.Put(1, 0x1000);
        c.Frame(0);
        Assert.False(c.Group.Choice.IsOpen);
        Assert.Empty(rings.Asked);
        // He goes, or the circle does, while it is open.
        Choose(2);
        rings.Count = 2;
        c.Frame(0);
        Assert.False(c.Group.Choice.IsOpen);
        rings.Count = 12;
        c.Frame(0);
        Choose(2);
        rings.Members = [bob];
        c.Frame(0);
        Assert.False(c.Group.Choice.IsOpen);

        // Only the leader has them.
        c.Members(false, "", false, ("Dax", 20), ("Ann", 21));
        Show("not the leader", 3, ann);
        Assert.DoesNotContain(c.Group.Hits, h => h.Part == EnbOwnGroup.Circle);
        Assert.True(c.Compared > 1000);
    }, scale, width, height);

    /// <summary>A frame that the player put on the left of the screen has them on its right.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnTheLeftTheyStandOnTheRight() => WithCrew(c =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-circles-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, c.Desk.Size);
        var ann = new EnbRemoteShortcutMember(21, "a/1", "Ann", true, [Shortcut(4, "icon_red.tga")], [4, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]);
        var rings = new Rings { Members = [ann] };
        c.Group.Circles = () => rings;
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21));
        c.Ship(21, 100, 200, .5f, 300);
        c.Desk.Layout = layout;
        foreach (var placement in new[] { new EnbUiPlacement(-.7, 0, 1), new EnbUiPlacement(-.5, .1, 1.5), new EnbUiPlacement(.2, .2, .6) })
        {
            layout.Begin();
            layout.Create("Mine " + placement.Scale, false);
            layout.Set(EnbUiGroup.ModernGroup, placement);
            Assert.True(layout.Save(), layout.Error);
            c.Point(new(1, 1));
            CompareRings(c, "moved " + placement, true);
            var circle = c.Group.Hits.First(h => h.Part == EnbOwnGroup.Circle).Bounds;
            var row = placement.Apply(c.Group.Hits.First(h => h.Part == EnbOwnGroup.Member).Bounds, c.Desk.Size);
            Assert.Equal(row.Center.X < c.Desk.Size.Width / 2, circle.X > row.X);
            Assert.All(c.Group.Hits, h => Assert.Equal(h.Part == EnbOwnGroup.Circle ? EnbUiGroup.None : EnbUiGroup.ModernGroup, h.Group)); // they are not moved a second time
        }
        Directory.Delete(folder, true);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCirclesMakeNothingInAQuietFrame() => WithCrew(c =>
    {
        var rings = new Rings { Count = 12, Members = [new(21, "a/1", "Ann", true, [Shortcut(4, "icon_red.tga", active: true, ring: 0)], [4, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]), new(22, "b/2", "Bob", false, [], [])] };
        c.Group.Circles = () => rings;
        c.Members(true, "", false, ("Dax", 20), ("Ann", 21), ("Bob", 22));
        c.Frame();
        void Quiet()
        {
            c.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        void Look()
        {
            c.PointAt(EnbOwnGroup.Circle, 12);
            c.Pair.Stage.Put(2);
            c.Pair.Stage.Put(2, 0x1000);
            c.Frame(0);
            Assert.True(c.Group.Choice.IsOpen);
        }
        Look();
        for (int i = 0; i < 300; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        NextModernChatTests.NoFault();
        // Closed, neither of the two holds a picture any more.
        int Held() => new object[] { c.Group, c.Group.Choice }.Sum(w => ((System.Collections.IDictionary)typeof(EnbOwnCircleIcons).GetField("_known", Own)!.GetValue(w.GetType().GetField("_icons", Own)!.GetValue(w))!).Count);
        Assert.Equal(2, Held());
        c.Group.Close();
        Assert.Equal(0, Held());
        Assert.True(c.Group.Open());
        c.Frame(0);
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            c.Group.Close();
            Assert.False(c.Group.Choice.IsOpen);
            Assert.True(c.Group.Open());
            c.Frame(0);
            Look();
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });
}
