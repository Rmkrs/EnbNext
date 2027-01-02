using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>"My routes" in the panel of the sector's map: a route is saved, put on the map again, named anew and deleted there.</summary>
public sealed unsafe partial class NextWarpRouteTests
{
    private const uint Other = 23;
    private static EnbOwnSectorMap.EnbOwnSavedList List(Table t) => t.Pair.Map.Saved;
    private static EnbRouteBook Book(Table t) => t.Pair.Play.SavedRoutes.Book;
    private static bool Has(Table t, int part) => t.Pair.Map.Hits.Any(h => h.Part == part);

    private static void At(Table t, uint gate)
    {
        NextOwnWorld.Place(t.Client.GetShipObject()!, t.Client.FindClientObjectByObjectId(gate)!.GetPosition());
        t.Frame();
    }

    private static void Name(Table t, string name, bool enter = true)
    {
        List(t).NameLine.Editor.Text = name;
        t.Pair.Put((ushort)(enter ? EnbInventoryKeys.Enter : EnbInventoryKeys.Escape));
        t.Frame();
    }

    private static EnbSavedRoute Keep(Table t, string name, params uint[] ids)
    {
        var route = t.Pair.Play.SavedRoutes.Make(1, ids, name)!;
        Book(t).Add(route);
        t.Frame();
        return route;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlannedRouteIsSaved() => With(t =>
    {
        Assert.True(Has(t, EnbOwnSectorMap.Kind));
        At(t, Other);
        t.Plan(Alpha, Beta, Gate);

        // Who plans one sees the list, and both buttons.
        Assert.Equal((true, true, true, false), (List(t).IsShown, Has(t, EnbOwnSectorMap.SaveWarp), t.HasButton, Has(t, EnbOwnSectorMap.Kind)));
        NextFixed.Window("planned", t.Pair.Map);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        Assert.True(List(t).Asks);
        Assert.Contains("Io", List(t).NameLine.Text);
        Assert.Contains("Aragoth", List(t).NameLine.Text);
        NextFixed.Window("its name", t.Pair.Map);
        Name(t, "Nothing", enter: false);
        Assert.False(List(t).Asks);
        Assert.Empty(Book(t).Routes);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        Name(t, "Around");
        var route = Assert.Single(Book(t).Routes);
        Assert.Equal(("Around", 1u, Other, Gate), (route.Name, route.Sector, route.From!.Id, route.To!.Id));
        Assert.Equal([Alpha, Beta, Gate], route.Points.Select(static p => p.Id));
        Assert.Equal([Alpha, Beta, Gate], t.Points);

        // As it stands it is saved; with one point more it is another.
        Assert.Equal((false, true, true), (Has(t, EnbOwnSectorMap.SaveWarp), t.HasButton, Has(t, EnbOwnSectorMap.SavedRoute)));
        NextFixed.Window("saved", t.Pair.Map);
        t.Click(Alpha, true);
        Assert.True(Has(t, EnbOwnSectorMap.SaveWarp));

        t.Pair.Click(EnbOwnSectorMap.ShowNames);
        t.Frame();
        Assert.Equal((false, true, false), (List(t).IsShown, Has(t, EnbOwnSectorMap.Kind), Has(t, EnbOwnSectorMap.SavedRoute)));
    });

    /// <summary>A nav that comes or goes while the name is asked for is in what is saved, or is not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatStandsOnTheMapIsSaved() => With(t =>
    {
        At(t, Other);
        t.Plan(Alpha, Beta);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        t.Click(Gate, true);
        Name(t, "With the gate");
        var route = Assert.Single(Book(t).Routes);
        Assert.Equal(("With the gate", Gate), (route.Name, route.To!.Id));
        Assert.Equal([Alpha, Beta, Gate], route.Points.Select(static p => p.Id));
        Assert.False(Has(t, EnbOwnSectorMap.SaveWarp));

        // Nothing is planned any more: what it was when the button was pressed.
        t.Plan(Beta, Gate);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        t.Click(Alpha, false);
        Assert.Empty(t.Points);
        Name(t, "Short");
        Assert.Equal([Beta, Gate], Book(t).Routes[^1].Points.Select(static p => p.Id));

        // Another saved route comes on the map: nothing is asked any more, and Enter saves nothing.
        t.Plan(Beta, Alpha);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        t.Pair.Click(EnbOwnSectorMap.SavedRoute);
        t.Frame();
        Assert.False(List(t).Asks);
        Name(t, "Twice");
        Assert.Equal(2, Book(t).Routes.Count);
    });

    /// <summary>While a route is flown, and when none of its navs is known, a saved one cannot go on the map: it is dim, and a click does nothing and makes no sound.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCannotGoOnTheMapIsDim() => With(t =>
    {
        int Clicks() => t.Pair.Sounds.Count(static s => s == "TextClick03.wav");
        void Nothing(string what)
        {
            uint[] points = t.Points;
            int clicks = Clicks();
            NextFixed.Window(what, t.Pair.Map);
            t.Pair.Click(EnbOwnSectorMap.SavedRoute);
            t.Frame();
            Assert.Equal(clicks, Clicks());
            t.Pair.Click(EnbOwnSectorMap.SavedRoute, 0, right: true);
            t.Pair.Point(t.Pair.Desk.Menu.Entries.First(static e => e.Label == "Put on the map").Bounds.Center);
            t.Pair.Press();
            t.Pair.Desk.Menu.Close();
            t.Frame();
            Assert.Equal(points, t.Points);
            Assert.EndsWith("Right-click for more.", t.Pair.Map.Hits.First(static h => h.Part == EnbOwnSectorMap.SavedRoute).Tip);
        }

        At(t, Other);
        Keep(t, "Around", Alpha, Beta);
        t.Plan(Beta, Alpha);
        t.Target(Alpha);
        Assert.True(t.Press());
        t.State(2);
        Nothing("flown");
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        t.Frame();
        t.Pair.Click(EnbOwnSectorMap.SavedRoute);
        t.Frame();
        Assert.Equal([Alpha, Beta], t.Points);
        Assert.Equal(1, Clicks());

        foreach (uint id in new[] { Alpha, Beta }) t.Client.RemoveGameObject(id)?.Destroy();
        t.Pair.Now += 2000;
        t.Way.Clear();
        t.Frame();
        Nothing("not known");
    });

    /// <summary>After the arrival nothing of it is on the map, and it can be saved all the same, until it is or another one begins.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFlownRouteIsOffered() => With(t =>
    {
        void Fly()
        {
            At(t, Other);
            t.Plan(Alpha, Beta);
            t.Target(Beta);
            Assert.True(t.Press());
            t.State(2);
            t.Radar.PassWarpPoint(1);
            t.Radar.PassWarpPoint(uint.MaxValue);
            t.State(0);
            t.Frame();
        }

        Fly();
        Assert.Equal((0, true, false), (t.Way.Count, Has(t, EnbOwnSectorMap.SaveWarp), t.HasButton));
        NextFixed.Window("flown", t.Pair.Map);
        t.Click(Gate, false);
        Assert.True(Has(t, EnbOwnSectorMap.SaveWarp));
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        Name(t, "");
        var route = Assert.Single(Book(t).Routes);
        Assert.True(route.Name.Length > 0); // the proposed one
        Assert.Equal([Alpha, Beta], route.Points.Select(static p => p.Id));
        Assert.Equal(Other, route.From!.Id);
        Assert.False(Has(t, EnbOwnSectorMap.SaveWarp));
        Assert.Empty(t.Way.Whole);

        // One that was saved before it was flown is not offered again.
        At(t, Other);
        t.Plan(Alpha, Beta);
        t.Pair.Click(EnbOwnSectorMap.SaveWarp);
        t.Frame();
        Name(t, "Before");
        t.Target(Beta);
        Assert.True(t.Press());
        t.State(2);
        t.Radar.PassWarpPoint(1);
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        t.Frame();
        Assert.Equal((2, 0, false), (Book(t).Routes.Count, t.Way.Count, Has(t, EnbOwnSectorMap.SaveWarp)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASavedRouteIsUsed() => With(t =>
    {
        void Choose(string label)
        {
            t.Pair.Click(EnbOwnSectorMap.SavedRoute, 0, right: true);
            Assert.Equal(["Put on the map", "Rename", "Delete"], t.Pair.Desk.Menu.Entries.Select(static e => e.Label));
            t.Pair.Point(t.Pair.Desk.Menu.Entries.First(e => e.Label == label).Bounds.Center);
            t.Pair.Press();
            t.Frame();
        }

        int looks = 0;
        Book(t).Look = () => looks++;
        At(t, Other);
        Keep(t, "Around", Alpha, Beta, Gate);
        t.Pair.Click(EnbOwnSectorMap.ShowRoutes);
        t.Frame();
        Assert.Equal(1, looks); // what another client has saved since
        t.Pair.Click(EnbOwnSectorMap.SavedRoute);
        t.Frame();
        Assert.Equal([Alpha, Beta, Gate], t.Points);
        Assert.Equal((false, true), (Has(t, EnbOwnSectorMap.SaveWarp), t.HasButton));

        // The option is on at first and goes to the autopilot.
        foreach (bool on in new[] { true, false })
        {
            t.Pair.Play.Take(new EnbQualityOfLifeOptions() with { PreferSavedRoutes = on });
            Assert.Equal(on, t.Pair.Play.Autopilot.PrefersSavedRoutes);
        }

        Assert.True(new EnbQualityOfLifeOptions().PreferSavedRoutes);

        // From its other end it is turned round.
        At(t, Gate);
        t.Pair.Click(EnbOwnSectorMap.SavedRoute);
        t.Frame();
        Assert.Equal([Beta, Alpha, Other], t.Points);

        Choose("Rename");
        Assert.Equal("Around", List(t).NameLine.Text);
        Name(t, "The long way");
        Assert.Equal("The long way", Assert.Single(Book(t).Routes).Name);

        // A nav that this character does not know is said before the click and left out by it.
        At(t, Other);
        t.Client.RemoveGameObject(Beta)?.Destroy();
        t.Pair.Now += 2000;
        t.Frame();
        NextFixed.Window("one is not known", t.Pair.Map);
        t.Pair.Click(EnbOwnSectorMap.SavedRoute);
        t.Frame();
        Assert.Equal([Alpha, Gate], t.Points);

        Choose("Delete");
        Assert.Empty(Book(t).Routes);
        Assert.False(Has(t, EnbOwnSectorMap.SavedRoute));
        Assert.Equal([Alpha, Gate], t.Points); // what is planned stays
        Assert.True(Has(t, EnbOwnSectorMap.SaveWarp)); // and is no saved one any more
        NextFixed.Window("none", t.Pair.Map);
    });

    /// <summary>However high the map is and at each scale of the interface: under a long list stands all that belongs there, over the help, and the list has what is left.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(768, 1.0), InlineData(1080, 1.0), InlineData(1080, 1.25), InlineData(1080, 1.5), InlineData(1440, 1.25), InlineData(1440, 2.0), InlineData(2160, 2.0)]
    public void UnderALongListIsRoom(int lines, double scale) => With(t =>
    {
        // As on a screen of so many lines.
        t.Pair.Desk.Scale = t.Pair.Desk.Dx8.DisplayHeight * scale / lines;
        t.Pair.Desk.Factor = scale;
        double pixel = 1 / t.Pair.Desk.Scale;
        var size = typeof(EnbOwnWindow).GetProperty("KeptSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        At(t, Other);
        for (int i = 0; i < 40; i++) Keep(t, "Route " + i, Alpha, Gate);
        t.Pair.Click(EnbOwnSectorMap.ShowRoutes);
        t.Frame();
        int heights = 0;
        void Look(string what, params int[] parts)
        {
            double last = 0;
            for (int part = 300; part <= 1000; part += 7)
            {
                size.SetValue(t.Pair.Map, new EnbUiPoint(.5, part / 1000.0));
                t.Pair.Pass(1);
                var (map, u) = (t.Pair.Map, t.Pair.Desk.Unit);
                if (map.Bounds.Height != last) heights++;
                last = map.Bounds.Height;
                string at = what + " " + part;
                bool Is(EnbOwnWindow.Hit h, int part) => h.Part == part && (part != EnbOwnWindow.Line || h.Bounds == List(t).NameLine.Bounds);
                foreach (int button in parts) Assert.True(map.Hits.Any(h => Is(h, button)), at + ": " + button);
                double help = map.Bounds.Bottom - Math.Round(10 * u) - 4 * Math.Round(16 * u);
                var under = map.Hits.Where(h => parts.Any(p => Is(h, p))).ToArray();
                double end = under.Max(static h => h.Bounds.Bottom) + (parts[^1] == EnbOwnWindow.Line ? Math.Round(18 * u) : 0); // the line has a word below it
                var rows = map.Hits.Where(static h => h.Part == EnbOwnSectorMap.SavedRoute).ToArray();
                Assert.True(end <= help + pixel && rows.Length > 2 && rows.Max(static h => h.Bounds.Bottom) <= under.Min(static h => h.Bounds.Y) + .01, at);
                // No row more would go in.
                Assert.True(help - end < rows[0].Bounds.Height + 2 * pixel || rows.Length == 40, at + ": " + (help - end));
            }
        }

        t.Plan(Alpha, Beta);
        Look("planned", EnbOwnSectorMap.SaveWarp, EnbOwnSectorMap.ClearWarp);
        List(t).Save();
        Look("its name", EnbOwnWindow.Line, EnbOwnSectorMap.ClearWarp);
        List(t).Ask(false);
        t.Way.Keep(Book(t).Routes[0].Id);
        Look("a saved one", EnbOwnSectorMap.ClearWarp);
        t.Target(Beta);
        Assert.True(t.Press());
        t.State(2);
        Look("flown now", EnbOwnSectorMap.ClearWarp);
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        t.Plan(Alpha);
        t.Target(Alpha);
        Assert.True(t.Press());
        t.State(2);
        t.Radar.PassWarpPoint(uint.MaxValue);
        t.State(0);
        t.Frame();
        Look("flown", EnbOwnSectorMap.SaveWarp);
        List(t).Save();
        Look("the name of a flown one", EnbOwnWindow.Line);
        Assert.True(heights > 40, heights.ToString());
    });

    /// <summary>A way out and back has one name, not the same twice.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OutAndBackIsAround() => With(t =>
    {
        At(t, Gate);
        string Of(params uint[] ids) => t.Pair.Play.SavedRoutes.Make(1, ids, null, t.Pair.Play.SavedRoutes.PointOfHere())!.Name;
        Assert.Equal("Around Aragoth", Of(Alpha, Beta, Gate));
        Assert.Equal("Aragoth - Io", Of(Alpha, Beta, Other));
    });

    /// <summary>However low the map is made, all of its panel is there with "Names"; only the help gives way.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(600, 1.0), InlineData(768, 1.0), InlineData(1080, 1.0), InlineData(1080, 2.0), InlineData(1440, 1.25), InlineData(2160, 1.5), InlineData(2160, 2.0)]
    public void ALowMapHasAllOfItsPanel(int lines, double scale) => With(t =>
    {
        t.Pair.Desk.Scale = t.Pair.Desk.Dx8.DisplayHeight * scale / lines;
        t.Pair.Desk.Factor = scale;
        t.Pair.Maps.PlansRoutes = true;
        t.Pair.Play.Waypoints.Take(new(MapMarkers: true));
        t.Pair.Play.Waypoints.Step();
        var size = typeof(EnbOwnWindow).GetProperty("KeptSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        string[] help = (string[])typeof(EnbOwnMap).GetProperty("Help", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(t.Pair.Map)!;
        double pixel = 1 / t.Pair.Desk.Scale;
        List<int> counts = [];
        for (int part = 300; part <= 1000; part += 5)
        {
            size.SetValue(t.Pair.Map, new EnbUiPoint(.01, part / 1000.0));
            t.Pair.Pass(1);
            var map = t.Pair.Map;
            Assert.Contains(map.Hits, static h => h.Part == EnbOwnSectorMap.AddMarker);
            Assert.Contains(map.Hits, static h => h.Part == EnbOwnMap.Wiki);
            var button = Assert.Single(map.Hits, static h => h.Part == EnbOwnSectorMap.ToGalaxy).Bounds;
            double u = t.Pair.Desk.Unit;
            int count = (int)typeof(EnbOwnMap).GetMethod("HelpIn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(map, [map.Bounds.Height / u])!;
            counts.Add(count);
            Assert.True(button.Bottom <= map.Bounds.Bottom - Math.Round(10 * u) - count * Math.Round(16 * u) + pixel, part.ToString());
            Assert.True(button.Bottom <= map.Hits.Last(static h => h.Part == EnbOwnMap.Sizing).Bounds.Y + pixel, part.ToString());
            Assert.True(map.Bounds.Height <= t.Pair.Desk.Size.Height);
        }

        Assert.Equal(counts.Order(), counts);
        Assert.Equal(0, counts[0]);
        if (scale < 2) Assert.Equal(help.Length, counts[^1]);

        // As it opens at first it has all of it where the screen has the room.
        size.SetValue(t.Pair.Map, null);
        t.Pair.Pass(1);
        Assert.True(scale == 2 || t.Pair.Map.Bounds.Height / t.Pair.Desk.Unit >= 498 + 16 * help.Length - 1);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ManyRoutesAreScrolled() => With(t =>
    {
        At(t, Other);
        for (int i = 0; i < 40; i++) Keep(t, "Route " + i, Alpha, Gate);
        // A name that is too long for its row is whole in the tooltip.
        string name = "From the gate past both navs and then slowly round the moon";
        Keep(t, name, Alpha, Gate);
        string TipOf(int route) => t.Pair.Map.Hits.First(h => h.Part == EnbOwnSectorMap.SavedRoute && h.Index == route).Tip!;
        t.Pair.Click(EnbOwnSectorMap.ShowRoutes);
        List(t).Scroll(1000);
        t.Frame();
        Assert.StartsWith(name + "\n", TipOf(40));
        Assert.DoesNotContain("Route 39", TipOf(39));
        Assert.EndsWith("Click to put it on the map, right-click for more.", TipOf(39));
        Book(t).Remove(Book(t).Routes[^1].Id);
        List(t).Scroll(0);
        var other = t.Pair.Play.SavedRoutes.Make(1, [Alpha, Gate], "Elsewhere")! with { Sector = 2 };
        Book(t).Add(other);
        t.Pair.Click(EnbOwnSectorMap.ShowRoutes);
        t.Frame();
        Assert.Equal(40, List(t).Listed.Count);
        int[] Seen() => [.. t.Pair.Map.Hits.Where(static h => h.Part == EnbOwnSectorMap.SavedRoute).Select(static h => h.Index).Order()];
        int many = Seen().Length;
        Assert.InRange(many, 3, 39);
        NextFixed.Window("many", t.Pair.Map);
        List(t).Scroll(1000);
        t.Frame();
        Assert.Equal((40 - many, 39), (Seen()[0], Seen()[^1]));
        EnbNext.RetailRender.Tests.EnbAllocations.None(50, () =>
        {
            t.Pair.Now += 1001;
            t.Pair.Maps.Follow();
        });
    });
}
