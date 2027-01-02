using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>The kind of warp route on the panel of the sector's map, and the navs that are marked there to be avoided.</summary>
public sealed unsafe partial class NextWarpRouteTests
{
    private sealed class Keeper : IEnbNextChoicesKeeper
    {
        public EnbNextChoices Kept { get; private set; } = new(new(), new(), new(), false, false);
        public void Keep(EnbNextChoices now) => Kept = now;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false), InlineData(true)]
    public void TheKindIsChosenOnTheMap(bool keeps) => With(t =>
    {
        var keeper = new Keeper();
        if (keeps) t.Client.OwnOptions = new(keeper);
        t.Target(Gate);
        var plan = t.Client.OwnWarpPlan!;
        EnbUiRect Line() => t.Pair.Map.Hits.Last(static h => h.Part == EnbOwnSectorMap.WarpKind).Bounds;
        foreach (int kind in new[] { 1, 2, 3, 0 })
        {
            t.Pair.Click(EnbOwnSectorMap.WarpKind);
            Assert.Equal(["Default", "Direct", "Scenic", "Grand tour"], t.Pair.Desk.Menu.Entries.Select(static e => e.Label));
            t.Pair.Point(t.Pair.Desk.Menu.Entries.First(e => e.Label == EnbWarpPlanner.Names[kind]).Bounds.Center);
            Assert.Equal(EnbWarpPlanner.Abouts[kind], t.Pair.Desk.Menu.Told.Tip);
            t.Pair.Press();
            t.Frame();
            Assert.False(t.Pair.Desk.Menu.IsOpen);
            Assert.Equal((EnbWarpKind)kind, plan.Kind);
            Assert.Equal(keeps ? kind : 0, keeper.Kept.Quality.WarpRoute);
            Assert.EndsWith(EnbWarpPlanner.Abouts[kind], t.Pair.Map.Hits.Last(static h => h.Part == EnbOwnSectorMap.WarpKind).Tip);
            // The line on the map is that way at once.
            uint[] shown = [.. t.Radar.Shown3C.List.Ids.Entries];
            if (kind == 1) Assert.Equal([Gate], shown);
            if (kind == 3)
            {
                Assert.Equal(Gate, shown[^1]);
                Assert.Equal([Alpha, Beta], shown.Order().Where(static id => id is Alpha or Beta));
            }

            NextFixed.Window(EnbWarpPlanner.Names[kind], t.Pair.Map);
        }

        // The same place over both lists.
        var line = Line();
        t.Pair.Click(EnbOwnSectorMap.ShowRoutes);
        t.Frame();
        Assert.Equal(line, Line());
        t.Client.OwnOptions = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ARightClickWithCtrlAvoidsANav() => With(t =>
    {
        var avoided = t.Client.OwnWarpPlan!.Avoided;
        int Signs() => t.Pair.Pip.OwnDrawing!.Pictures.Count(static p => p.Image == EnbModernIcons.NoEntry());
        var eye = t.Pair.Pip.Eye68;
        t.Avoid(Beta);
        Assert.Equal(1, Signs());
        Assert.True(avoided.Has(1, t.Client.FindClientObjectByObjectId(Beta)!.GetPosition()));
        Assert.Equal(eye, t.Pair.Pip.Eye68); // the map has not gone there
        Assert.Empty(t.Points);
        // It is told of the one the mouse is on.
        Assert.Equal(["Ctrl+wheel: size (20k)", EnbOwnMapDrawing.AvoidedNav], t.Numbers);
        t.Pair.Point(t.Pair.In(.02, .02));
        Assert.Empty(t.Numbers);

        // His own way may go there, and its numbers are read beside the sign.
        t.Plan(Alpha, Beta);
        Assert.Equal(1, Signs());
        Assert.Contains("2", t.Numbers);
        t.Way.Clear();
        t.Avoid(Gate);
        Assert.Equal((2, 2), (Signs(), avoided.Navs.Count));
        t.Avoid(Beta);
        t.Avoid(Gate);
        Assert.Equal((0, 0), (Signs(), avoided.Navs.Count));

        // A ship is none, and without Ctrl the map has its middle there, as ever.
        t.Avoid(Glenn);
        Assert.Empty(avoided.Navs);
        t.Pair.Point(t.Pair.PlaceOf(Alpha));
        t.Pair.Press(right: true);
        t.Frame();
        Assert.Empty(avoided.Navs);

        // Of another sector: no sign here.
        avoided.Toggle(2, new(Beta, "", t.Client.FindClientObjectByObjectId(Beta)!.GetPosition()));
        t.Frame();
        Assert.Equal(0, Signs());
        EnbNext.RetailRender.Tests.EnbAllocations.None(50, () => t.Pair.Play.Step());
    });

    /// <summary>The same click on one of his markers, which lies where no nav is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMarkerIsAvoidedLikeANav() => With(t =>
    {
        var ways = t.Pair.Play.Waypoints;
        ways.Take(new(MapMarkers: true));
        var note = ways.Book.Add(1, "Here", new(2000, 17000, 0), "Well");
        t.Frame();
        EnbOwnMapDrawing Drawing() => t.Pair.Pip.OwnDrawing!;
        int Signs() => Drawing().Pictures.Count(static p => p.Image == EnbModernIcons.NoEntry());
        void Press(bool control)
        {
            var (pip, at) = (t.Pair.Pip, t.Pair.Pip.Place14);
            t.Pair.Point(t.Pair.In((note.Position.X * pip.Scale5C - pip.Eye68.X) / at.Width24 + .5, .5 - (note.Position.Y * pip.Scale5C - pip.Eye68.Y) / at.Height28));
            t.Control = control;
            t.Pair.Press(right: true);
            t.Control = false;
            t.Frame();
        }

        Press(true);
        Assert.True(ways.Book.Notes[0].Avoid);
        Assert.False(ways.Marks.Edit.IsOpen);
        Assert.Equal((1, 1), (Signs(), Drawing().CircleCount));
        Assert.Contains(EnbOwnMapDrawing.AvoidedMarker, t.Numbers);
        Assert.Contains("Ctrl+wheel: size (20k)", t.Numbers);

        // With Ctrl the wheel gives it another size, and the map stays; beside it the wheel is the map's.
        float zoom = t.Pair.Pip.Zoom58;
        int looks = 0;
        ways.Book.Look = () => looks++;
        void Wheel(ushort way)
        {
            t.Control = true;
            Assert.True(t.Pair.Put(way));
            t.Control = false;
            t.Frame();
        }

        Wheel(0x101);
        Wheel(0x101);
        Wheel(0x102);
        Assert.Equal((21000f, zoom), (ways.Book.Notes[0].AvoidSize, t.Pair.Pip.Zoom58));
        Assert.Contains("Ctrl+wheel: size (21k)", t.Numbers);
        Assert.Equal(3, looks); // what another client has changed is read before each
        ways.Book.Look = null;
        t.Avoid(Beta);
        Assert.Equal((2, 2), (Signs(), Drawing().CircleCount));
        Wheel(0x102);
        Assert.Equal((19000f, 21000f, zoom), (t.Client.OwnWarpPlan!.Avoided.Navs[0].Size, ways.Book.Notes[0].AvoidSize, t.Pair.Pip.Zoom58));
        t.Avoid(Beta);
        Wheel(0x101);
        Assert.NotEqual(zoom, t.Pair.Pip.Zoom58);
        t.Pair.Pip.Zoom(-.5f);
        t.Frame();

        // With the markers not shown it stands there all the same, and the mark can be taken off.
        var other = ways.Book.Add(1, "Here", new(-20000, -20000, 0), "Other");
        ways.Take(new());
        t.Frame();
        Assert.Equal([note.Id], ways.Marks.All.Select(static m => m.Id));
        Assert.Equal((1, 1), (Signs(), Drawing().CircleCount));
        Press(true);
        Assert.False(ways.Book.Notes[0].Avoid);
        Assert.Empty(ways.Marks.All);
        Assert.Equal((0, 0), (Signs(), Drawing().CircleCount));
        Assert.DoesNotContain(EnbOwnMapDrawing.AvoidedMarker, t.Numbers);
        ways.Book.Remove(other.Id);
        ways.Take(new(MapMarkers: true));
        t.Frame();

        // Without Ctrl it is changed, as ever, and keeps its mark.
        Press(true);
        Press(false);
        Assert.True(ways.Marks.Edit.IsOpen);
        ways.Marks.Edit.Save("Pirates", "", false);
        Assert.True(ways.Book.Notes[0] is { Avoid: true, Name: "Pirates" });
        ways.Book.Remove(note.Id);
        t.Frame();
        Assert.Equal((0, 0), (Signs(), Drawing().CircleCount));
    });
}
