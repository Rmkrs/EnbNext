using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The button for a new marker on the sector map of the Modern UI beside the earlier client's (EnbNavigationMapUi.Modern). The markers themselves are in the scene of the map: NextMapMarkerTests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextModernMarkersTests
{
    private static readonly EnbQualityOfLifeOptions s_markers = new(MapMarkers: true);

    private static void With(Action<Pair, EnbWaypointBook> body, double scale = 1)
    {
        using var around = new NextModernMapTests();
        Rig.With(rig =>
        {
            using var pair = new Pair(rig, scale, NextModernMapTests.Sector);
            var todays = new EnbWaypointBook();
            pair.Play.Waypoints.Book.Load([], null);
            pair.Play.Waypoints.Show(pair.Desk);
            pair.Open();
            Take(pair, s_markers);
            body(pair, todays);
            pair.Play.Waypoints.Leave();
        });
    }

    private static void Take(Pair pair, EnbQualityOfLifeOptions options)
    {
        pair.Play.Waypoints.Take(options);
        Pass(pair);
    }

    private static void Pass(Pair pair)
    {
        pair.Play.Waypoints.Step();
        pair.Pass();
    }

    private static void Over(Pair pair, int part)
    {
        var at = pair.Map.Hits.Single(h => h.Part == part).Bounds.Center;
        if (pair.Desk.Pointer is var now && Math.Abs(now.X - at.X) < 1 && Math.Abs(now.Y - at.Y) < 1) at = new(at.X - 2, at.Y); // after a press the light comes back when the mouse moves
        pair.Point(at);
        Assert.Equal((part, 0), pair.Map.Hover);
    }

    /// <summary>It is there with the player's option alone, says what the next click does, and stays lit until then; a second press takes it back.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheButtonIsAsToday(double scale) => With((pair, todays) =>
    {
        var marks = pair.Play.Waypoints.Marks;
        bool There() => pair.Map.Hits.Any(h => h.Part == EnbOwnSectorMap.AddMarker);
        Assert.True(There());
        pair.Same("there");
        Take(pair, new());
        Assert.False(There());
        pair.Same("without the option");
        Take(pair, s_markers);
        Assert.True(There());
        Over(pair, EnbOwnSectorMap.AddMarker);
        pair.Same("over it");
        Assert.Equal(EnbNextMapMarks.AddTip, pair.Map.Tip);
        pair.Sounds.Clear();
        foreach (bool adds in new[] { true, false, true })
        {
            Over(pair, EnbOwnSectorMap.AddMarker);
            pair.Press();
            Pass(pair);
            NextFixed.Is(marks.IsAdding);
            Assert.Equal(["TextClick03.wav"], pair.Sounds);
            pair.Sounds.Clear();
            pair.Same("adds: " + adds);
        }

        // The mouse goes elsewhere: it stays lit, for it waits.
        Over(pair, EnbOwnSectorMap.Coordinates);
        pair.Same("the mouse elsewhere");
        // The click on the map places one, and asks for its name.
        pair.Point(pair.In(.62, .31));
        pair.Press();
        Pass(pair);
        NextFixed.Is(marks.IsAdding, marks.Edit.IsOpen);
        marks.Edit.Close();
        Pass(pair);
        Over(pair, EnbOwnSectorMap.AddMarker);
        pair.Same("placed");
        // The option goes off while it waits.
        pair.Press();
        Pass(pair);
        Take(pair, new());
        Take(pair, s_markers);
        NextFixed.Is(marks.IsAdding);
        pair.Same("off and on again");
    }, scale);

    /// <summary>What it says follows the markers, also when nobody presses it and the mouse lies still elsewhere.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItSaysWhatTheMarkersWaitFor() => With((pair, _) =>
    {
        // The pictures on it: the button itself, lit or not, and its words.
        List<ReadOnlyMemory<byte>> Button()
        {
            var bounds = pair.Map.Hits.Single(h => h.Part == EnbOwnSectorMap.AddMarker).Bounds;
            return [.. pair.Map.Elements.OfType<EnbInterfaceTextElement>().Where(t => bounds.Contains(t.Bounds.Center)).Select(t => new ReadOnlyMemory<byte>(System.Runtime.InteropServices.MemoryMarshal.AsBytes(t.Texture.Pixels.Span).ToArray()))];
        }

        static bool Same(List<ReadOnlyMemory<byte>> a, List<ReadOnlyMemory<byte>> b) => a.Count == b.Count && a.Zip(b).All(x => x.First.Span.SequenceEqual(x.Second.Span));
        var marks = pair.Play.Waypoints.Marks;
        for (int i = 0; i < 5; i++) Pass(pair);
        var asks = Button();
        marks.ToggleAdding();
        for (int i = 0; i < 2; i++) Pass(pair);
        Assert.True(marks.IsAdding);
        Assert.True(asks.Count > 1);
        Assert.False(Same(asks, Button()));
        marks.ToggleAdding();
        for (int i = 0; i < 2; i++) Pass(pair);
        Assert.True(Same(asks, Button()));
    });

    /// <summary>The names of the markers stand on the map at first, and where nothing was ever kept of them; without the tick only the one under the mouse has its name, with its note. The row is there with the markers alone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheirNamesHaveARow() => With((pair, _) =>
    {
        var book = pair.Play.Waypoints.Book;
        var at = pair.Pip.PlaceAt(new(.3f, .3f));
        book.Add(1, "Saturn", new(at, 0), "Made up", "a note");
        List<int> kept = [];
        pair.Map.ChoiceChanged = () => kept.Add(pair.Map.ShownNames);
        string Words(bool over)
        {
            pair.Point(pair.In(over ? .3 : .6, over ? .3 : .45));
            Pass(pair);
            return string.Join(", ", pair.Pip.OwnDrawing!.Texts.Select(static t => Rig.TextOf(t).TrimEnd()).Order(StringComparer.Ordinal));
        }

        bool There() => pair.Map.Hits.Any(static h => h.Part == EnbOwnSectorMap.MarkerNames);
        Assert.True(There());
        Assert.Equal("Made up", Words(false));
        Assert.Equal("Made up, a note", Words(true));
        Over(pair, EnbOwnSectorMap.MarkerNames);
        pair.Press();
        Assert.Equal([7 + 64], kept);
        Assert.Equal("", Words(false));
        Assert.Equal("Made up, a note", Words(true));
        // What was kept before there was such a row; and what is kept now.
        pair.Map.Restore(7, false, .59);
        Assert.Equal("Made up", Words(false));
        pair.Map.Restore(7 + 64, false, .59);
        Assert.Equal("", Words(false));
        Assert.Equal(7 + 64, pair.Map.ShownNames);
        // The original window has no such row: there they stand.
        pair.Maps.Leave();
        Assert.True(pair.Play.Waypoints.Marks.ShowsNames);
        pair.Maps.Follow();
        Assert.False(pair.Play.Waypoints.Marks.ShowsNames);
        Take(pair, new());
        Assert.False(There());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItRests() => With((pair, _) =>
    {
        for (int i = 0; i < 2; i++)
        {
            pair.Play.Waypoints.Marks.ToggleAdding();
            for (int n = 0; n < 30; n++) Quiet();
            EnbAllocations.None(300, Quiet);
        }

        void Quiet()
        {
            pair.Maps.Follow();
            EnbOwnInterface.Draw(null!);
        }
    });
}
