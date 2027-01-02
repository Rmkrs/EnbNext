using System.Reflection;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernInventoryTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>The music player in the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernMusic), each over a player of its own (EnbMusicPlayer) in the same state. Nothing is played.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernMusicTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private readonly NextModernInventoryTests _globals = new();
    public void Dispose() => _globals.Dispose();

    private static EnbRetailMusicTheme Theme(int id, int race, string type, int sector, params string[] files) => new(id, race, type, 0, sector, 0, files.Select(f => new EnbRetailMusicComponent(f, 10, 10)).ToArray());

    private static readonly EnbRetailMusicCatalog s_music = new([
        Theme(0, 0, "Wander", -1, "TerranWander01-1.mp3", "TerranWander01-2.mp3", "TerranWander02.mp3"), Theme(1, 0, "Combat", -1, "TerranCombat01.mp3"), Theme(2, 1, "Wander", -1, "JenquaiWander01.mp3", "JenquaiWander02.mp3", "JenquaiWander03.mp3"),
        Theme(3, 1, "Planet", -1, "JenquaiPlanet01.mp3"), Theme(4, 2, "Combat", -1, "ProgenCombat03-1.mp3", "ProgenCombat03-2.mp3"), Theme(5, 8, "Starbase", -1, "StationHall.mp3"), Theme(6, 8, "Wander", 4520, "Carpenter.mp3"),
        Theme(7, 8, "Wander", 4521, "APieceWithANameThatIsSoVeryLongThatItNeverFitsIntoTheRowOfTheListNorIntoTheLineAboveIt.mp3"), Theme(8, 8, "Planet", -1, "null.wav")], 20, 60);
    private static readonly EnbRetailMusicTheme[] s_mine = [Theme(-1, 8, "Wander", -1, @"C:\Music\Mine.mp3"), Theme(-2, 8, "Combat", -1, @"C:\Music\Combat\Fight.wav"), Theme(-3, 8, "Planet", -1, @"C:\Music\Planet\Calm.mp3")];

    private sealed class Both : IDisposable
    {
        public readonly Pair Pair;
        public readonly EnbOwnMusicWindow Here;
        public readonly EnbMusicPlayer Mine = new() { Folder = @"C:\Music" };
        public readonly List<string> Deeds = [];
        public uint Now = 1000;
        public bool HasMusic = true;
        public int Compared;

        public Both(Pair pair)
        {
            Pair = pair;
            pair.Desk.Clock = () => Now;
            Here = new(pair.Desk, pair.World, () => HasMusic ? Mine : null) { ChoiceChanged = () => Deeds.Add("changed"), OpenFolder = f => Deeds.Add("folder " + f) };
        }

        public void Dispose() => Here.Leave();

        /// <summary>The same for both players, as the music makes it known.</summary>
        public void Tell(Action<EnbMusicPlayer> what)
        {
            what(Mine);
            Now += 251; // it looks a few times a second
            Frame();
            Frame();
        }

        public void Frame()
        {
            Here.Follow();
            Pair.Frame();
        }

        public void Open()
        {
            Assert.True(Here.Toggle());
            Frame();
            Frame();
        }

        // The list as both draw it: a heading, or a piece by its number.
        private static List<int> Rows(IReadOnlyList<EnbMusicTrack> library)
        {
            var rows = new List<int>();
            for (int i = 0; i < library.Count; i++)
            {
                if (i == 0 || library[i].Group != library[i - 1].Group) rows.Add(-1);
                rows.Add(i);
            }
            return rows;
        }

        public string? IdOf(EnbOwnWindow window, int part, int index) => part switch
        {
            EnbOwnWindow.Nothing => null,
            EnbOwnWindow.Body => "mmusic/frame",
            EnbOwnWindow.CloseButton => "mmusic/close",
            EnbOwnPage.ListPart => "mmusic/list",
            EnbOwnWindow.ScrollTrack => "mmusic/list/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mmusic/list/scrollThumb",
            EnbOwnMusicWindow.Seek => "mmusic/seek",
            EnbOwnMusicWindow.Before => "mmusic/prev",
            EnbOwnMusicWindow.Play => "mmusic/play",
            EnbOwnMusicWindow.After => "mmusic/next",
            EnbOwnMusicWindow.Combat => "mmusic/combat",
            EnbOwnMusicWindow.Race => "mmusic/race/" + index,
            EnbOwnMusicWindow.Mine => "mmusic/own",
            EnbOwnMusicWindow.Folder => "mmusic/folder",
            EnbOwnMusicWindow.Again => "mmusic/rescan",
            EnbOwnMusicWindow.Row => "mmusic/row/" + Rows(Mine.Library)[Here.First + index],
            _ => $"?{part}/{index}",
        };

        public void Same(string what) => Compared += NextModernSame.Compare(Pair.Desk, [Here], what);

        public void Over(int part, int index = 0)
        {
            var bounds = Here.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
            var at = part == EnbOwnWindow.ScrollTrack ? new(bounds.Center.X, bounds.Bottom - 2) : bounds.Center;
            // After a press the light comes back when the mouse moves.
            if (Math.Abs(Pair.Pointer.X - at.X) < .5 && Math.Abs(Pair.Pointer.Y - at.Y) < .5) at = new(at.X - 1, at.Y);
            Pair.Point(at);
            Frame();
            Assert.Equal((part, index), Here.Hover);
        }

        public void Click(int part, int index = 0, byte button = 1)
        {
            Over(part, index);
            Pair.Press(button);
            Frame();
            Pair.Release();
            Frame();
        }

        private static string Asked(EnbMusicPlayer p) => $"paused {p.Paused}, step {p.Step}, chosen {p.Chosen?.Name}, to {p.Seek:F6}, again {p.RescanRequested}, combat {p.CombatMusic}, races {p.Races}";

        /// <summary>Both players were asked for the same, and the same was heard; then the music has done it.</summary>
        public string SameDeeds(string what)
        {
            string asked = Asked(Mine);
                        string all = asked + ", " + string.Join(", ", Deeds) + ", " + string.Join(", ", Pair.Sounds);
            NextFixed.Is(what, all);
            foreach (var list in new[] { Deeds, Pair.Sounds }) list.Clear();
            foreach (var player in new[] { Mine }) (player.Step, player.Chosen, player.Seek, player.RescanRequested) = (0, null, null, false);
            return all;
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, scale);
        using var both = new Both(pair);
        rig.Said.Clear();
        body(both);
        Assert.Empty(rig.Said);
    });

    private static readonly IReadOnlyList<EnbMusicTrack> s_all = EnbMusicPlayer.BuildLibrary(s_music, s_mine), s_theirs = EnbMusicPlayer.BuildLibrary(s_music, []);

    /// <summary>Place for place: without music, with each kind of it, while it plays, stands and waits, with the mouse on each place, with a folder that has none, one, three, and one that cannot be read.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void ItIsAsToday(double scale) => With(both =>
    {
        both.Open();
        Assert.Equal("paused False, step 0, chosen , to , again True, combat True, races 0, , SR_scifielectronic40.wav", both.SameDeeds("opened"));
        both.Same("no music yet");
        both.Tell(p => (p.Library, p.OwnRace) = (s_theirs, scale == 1 ? 1 : 3)); // 3: none of them is his, so the columns stand in their places; moved ones fall between two pixels at that scale
        both.Same("the list is there");
        foreach (string category in new[] { "Wander", "Combat", "Planet", "Starbase" })
        {
            both.Tell(p => p.Category = category);
            both.Same(category + ", nothing plays");
        }

        both.Tell(p => p.Paused = true);
        both.Same("stopped, nothing plays");
        both.Tell(p => (p.Paused, p.Category, p.Library, p.OwnCount) = (false, "Wander", s_all, 3));
        both.Same("with the player's own");
        both.Tell(p => p.OwnCount = 1);
        both.Same("one of his own");
        both.Tell(p => p.FolderError = "It cannot be read because of a reason that is told with very many words");
        both.Same("no folder");
        both.Tell(p => p.FolderError = null);
        foreach (int piece in new[] { 0, 4, 9, 11, 12, 14 })
        {
            both.Tell(p => (p.Current, p.Position, p.Duration) = (s_all[piece], piece * 7.4, piece == 9 ? 0 : 100.9));
            both.Same("plays " + s_all[piece].Name);
        }

        both.Tell(p => (p.Current, p.Duration) = (s_all[1], 754.2));
        foreach (var (part, index) in both.Here.Hits.Select(h => (h.Part, h.Index)).Where(h => h.Part is not (EnbOwnWindow.Body or EnbOwnPage.ListPart)).ToArray())
        {
            both.Over(part, index);
            both.Same($"over {part}/{index}");
        }

        foreach (double at in new[] { 0, .4, 1.2, 60, 300, 754.1, 900 })
        {
            both.Tell(p => p.Position = at);
            both.Same("at " + at);
        }

        Assert.True(both.Compared > 2500, both.Compared + " compared");
    }, scale);

    /// <summary>The three races beside each other: the whole text of each has room before the box of the next one, whichever is his, at every scale. (Today "Jenquai (yours)" does not.)</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(.5)]
    [InlineData(.75)]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    [InlineData(3)]
    public void EachRaceHasTheRoomOfItsText(double scale) => With(both =>
    {
        both.Open();
        var desk = both.Pair.Desk;
        for (int own = -1; own < 3; own++)
        {
            int his = own;
            both.Tell(p => p.OwnRace = his);
            var frame = both.Here.Hits.Single(static h => h.Part == EnbOwnWindow.Body).Bounds;
            var combat = both.Here.Hits.Single(static h => h.Part == EnbOwnMusicWindow.Combat).Bounds;
            double u = desk.Unit, end = frame.X + (combat.X - frame.X) + Math.Round(90 * u);
            for (int race = 0; race < 3; race++)
            {
                var place = both.Here.Hits.Single(h => (h.Part, h.Index) == (EnbOwnMusicWindow.Race, race)).Bounds;
                double text = desk.Font!.Measure(EnbMusicPlayer.RaceNames[race] + (race == own ? " (yours)" : ""), (float)(14 * u * scale)) / scale;
                Assert.True(place.X >= end - .001, $"{own}: {race} begins at {place.X}, before {end}");
                Assert.True(place.Width >= Math.Round(16 * u) + 8 * u + text + 4 * u - .001, $"{own}: {race} has {place.Width}, its text {text}");
                end = place.Right;
            }

            Assert.True(end <= combat.Right + .001, $"{own}: the last one ends at {end}, the line at {combat.Right}");
        }
    }, scale);

    /// <summary>The same clicks ask the player for the same: each button, the bar where the mouse is, the choices, the races until only one is left, the folder, a piece; the right button nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksDoTheSame() => With(both =>
    {
        both.Open();
        both.Tell(p => (p.Library, p.OwnRace, p.Category, p.Current, p.Position, p.Duration, p.OwnCount) = (s_all, 2, "Wander", s_all[0], 12, 200, 3));
        both.SameDeeds("opened");
        Assert.StartsWith("paused True", Do(EnbOwnMusicWindow.Play));
        Assert.StartsWith("paused False", Do(EnbOwnMusicWindow.Play));
        Assert.Contains("step -1", Do(EnbOwnMusicWindow.Before));
        Assert.Contains("step 1", Do(EnbOwnMusicWindow.After));
        Assert.Contains("combat False, races 0, changed", Do(EnbOwnMusicWindow.Combat));
        Assert.Contains("combat True", Do(EnbOwnMusicWindow.Combat));
        foreach (int race in new[] { 0, 2, 0, 1, 0, 2, 1 }) Do(EnbOwnMusicWindow.Race, race);
        Assert.Contains(@"folder C:\Music", Do(EnbOwnMusicWindow.Folder));
        Assert.Contains("again True", Do(EnbOwnMusicWindow.Again));
        var bar = both.Here.Hits.Single(h => h.Part == EnbOwnMusicWindow.Seek).Bounds;
        foreach (double part in new[] { .001, .25, .8, .999 })
        {
            both.Pair.Point(new(bar.X + bar.Width * part, bar.Center.Y));
            both.Pair.Press(1);
            both.Pair.Release();
            Assert.DoesNotContain("to ,", both.SameDeeds("the bar at " + part));
        }

        foreach (int row in both.Here.Hits.Where(h => h.Part == EnbOwnMusicWindow.Row).Select(h => h.Index).ToArray()) Assert.DoesNotContain("chosen ,", Do(EnbOwnMusicWindow.Row, row));
        foreach (int part in new[] { EnbOwnMusicWindow.Play, EnbOwnMusicWindow.Seek, EnbOwnMusicWindow.Combat, EnbOwnMusicWindow.Folder })
        {
            both.Click(part, 0, 2);
            Assert.EndsWith("races 0, , ", both.SameDeeds("the right button on " + part));
        }

        // Without a piece the bar goes nowhere.
        both.Tell(p => p.Current = null);
        Assert.Contains("to ,", Do(EnbOwnMusicWindow.Seek));
        both.Click(EnbOwnWindow.CloseButton);
        NextFixed.Is(both.Here.IsOpen);
        both.SameDeeds("closed");

        string Do(int part, int index = 0)
        {
            both.Click(part, index);
            string asked = both.SameDeeds($"{part}/{index}");
            both.Tell(static _ => { });
            both.Same($"after {part}/{index}");
            return asked;
        }
    });

    /// <summary>The bar of the piece plays from where the mouse is on it, also when Edit mode has moved the window and made it larger.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBarIsPressedWhereverTheWindowIsPut() => With(both =>
    {
        both.Open();
        both.Tell(p => (p.Library, p.Category, p.Current, p.Position, p.Duration) = (s_all, "Wander", s_all[0], 12, 200));
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-music-" + Guid.NewGuid().ToString("N"));
        try
        {
            EnbUiPlacement place = new(-.5, .1, 1.3);
            NextModernSame.Put(both.Pair.Desk, folder, EnbUiGroup.ModernMusic, place);
            both.Frame();
            var bar = both.Here.Hits.Single(static h => h.Part == EnbOwnMusicWindow.Seek).Bounds;
            foreach (double part in new[] { .25, .8 })
            {
                both.Pair.Point(place.Apply(new EnbUiPoint(bar.X + bar.Width * part, bar.Center.Y), both.Pair.Desk.Size));
                both.Pair.Press(1);
                both.Pair.Release();
                Assert.Equal(200 * part, both.Mine.Seek!.Value, 0);
            }
        }
        finally { Directory.Delete(folder, true); }
    });

    /// <summary>The wheel; a piece that another list has put under the hand when the button goes up is not played.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsListScrolls() => With(both =>
    {
        both.Open();
        var many = Enumerable.Range(0, 60).SelectMany(i => s_all.Take(3).Select(t => t with { Theme = t.Theme with { Id = 100 + i }, Name = $"{t.Name} of {i}", Group = "Group " + i / 7 })).ToArray();
        both.Tell(p => (p.Library, p.OwnRace, p.Category) = (many, 0, "Wander"));
        both.Same("many");
        both.Over(EnbOwnMusicWindow.Row, 3);
        foreach (int by in new[] { -1, -1, -1, 1, -1 })
        {
            both.Pair.Wheel(by, both.IdOf(both.Here, both.Here.Hover.Part, both.Here.Hover.Index)!);
            both.Frame();
            both.Same("the wheel " + by);
        }

        Assert.Equal(9, both.Here.First);
        both.SameDeeds("the wheel");
        both.Over(EnbOwnMusicWindow.Row, 5);
        both.Pair.Put(1);
        both.Tell(p => p.Library = s_all);
        both.Pair.Put(1, 0x1000);
        Assert.Null(both.Mine.Chosen);

        // To its end and no further; there are the pieces of one sector alone and those that do not play now, which say so.
        both.Pair.Release();
        both.Over(EnbOwnMusicWindow.Row, 2);
        both.Pair.Wheel(-100000, both.IdOf(both.Here, both.Here.Hover.Part, both.Here.Hover.Index)!);
        both.Frame();
        both.Same("the end of the list");
        Assert.True(both.Here.First > 0);
        foreach (int row in both.Here.Hits.Where(h => h.Part == EnbOwnMusicWindow.Row).Select(h => h.Index).ToArray())
        {
            both.Over(EnbOwnMusicWindow.Row, row);
            both.Same("over " + row + " at the end");
        }
    });

    /// <summary>Without music there is no window; when it goes the window goes and does not come back. Escape closes it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesWithTheMusic() => With(both =>
    {
        both.HasMusic = false;
        Assert.False(both.Here.Toggle());
        Assert.Empty(both.Pair.Sounds);
        both.HasMusic = true;
        both.Frame();
        Assert.False(both.Here.IsOpen);
        Assert.True(both.Here.Toggle());
        both.Frame();
        both.HasMusic = false;
        both.Frame();
        Assert.False(both.Here.IsOpen);
        both.HasMusic = true;
        both.Frame();
        Assert.False(both.Here.IsOpen);
        Assert.True(both.Here.Toggle());
        both.Frame();
        both.Over(EnbOwnMusicWindow.Combat);
        both.Pair.Put(0x1B);
        both.Frame();
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>It rests while the same second is played, also with the mouse on it, and shows another state no later than a quarter of a second after.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItRestsAndNothingIsLeft() => With(both =>
    {
        both.Open();
        both.Tell(p => (p.Library, p.OwnRace, p.Category, p.Current, p.Position, p.Duration) = (s_all, 0, "Wander", s_all[0], 12, 200));
        for (int i = 0; i < 60; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        var shown = both.Here.Elements.ToArray();
        both.Mine.Position = 13;
        both.Here.Follow();
        Assert.Equal(shown, both.Here.Elements.ToArray()); // not yet
        both.Now += 251;
        Quiet();
        Quiet();
        both.Same("a second on");

        (uint, int) before = default;
        both.Here.Toggle();
        for (int round = 0; round < 14; round++)
        {
            Assert.True(both.Here.Toggle());
            both.Frame();
            both.Over(EnbOwnMusicWindow.Row, 1);
            Assert.False(both.Here.Toggle());
            both.Frame();
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 2) before = now;
            else if (round > 2) Assert.Equal(before, now);
        }

        void Quiet()
        {
            both.Now += 16;
            both.Here.Follow();
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }
    });

    /// <summary>The time goes on in each frame; it is looked at four times a second.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItLooksAFewTimesASecond() => With(both =>
    {
        both.Open();
        both.Tell(static p => (p.Library, p.Category, p.Current, p.Position, p.Duration) = (s_all, "Wander", s_all[1], 10, 200));
        int before = both.Here.Layouts;
        for (int i = 1; i <= 240; i += 10)
        {
            both.Now += 10;
            both.Mine.Position = 10 + i;
            both.Here.Follow();
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        Assert.Equal(before, both.Here.Layouts);
        both.Now += 20;
        both.Here.Follow();
        EnbOwnInterface.Draw(both.Pair.View);
        Assert.True(both.Here.Layouts > before);
    });
}
