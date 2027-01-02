using System.Numerics;
using System.Reflection;
using EnbNext.RetailMath;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernMapTests.Pair;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The markers of the player, his waypoint and the dark beyond the sector on the ported star map beside the earlier client's (EnbNavigationMapUi.Notes, .Shade and EnbMapNoteEditor), in the client's own window and in that of the Modern UI.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextMapMarkerTests
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly EnbQualityOfLifeOptions s_all = new(WaypointArrow: true, MapMarkers: true, MapSectorShading: true);
    private static readonly EnbMapNote[] s_notes =
    [
        new(Guid.Parse("11111111-0000-0000-0000-000000000001"), 1, "Saturn", new(10000, 20000, 0), "Ore field", "much of it"), new(Guid.Parse("11111111-0000-0000-0000-000000000002"), 1, "Saturn", new(-30000, -15000, 900), "Wreck", ""),
        new(Guid.Parse("11111111-0000-0000-0000-000000000003"), 2, "Aragoth", new(1, 2, 3), "Elsewhere", ""), new(Guid.Parse("11111111-0000-0000-0000-000000000004"), 1, "Saturn", new(45000, -25000, 0), "Trader", "comes at night"),
    ];

    private sealed class Both(Pair pair)
    {
        public readonly Pair Pair = pair;
        public readonly EnbWaypointBook Todays = new();
        public EnbNextWaypoints Mine => Pair.Play.Waypoints;
        public EnbNextMapMarks Marks => Mine.Marks;

        public void Take(EnbQualityOfLifeOptions options)
        {
            Mine.Take(options);
            Frame();
        }

        public void Frame()
        {
            Mine.Step();
            Pair.Pass();
        }

        private EnbUiPoint OnScreen(float x, float y) => Pair.In((x - Pair.Pip.Eye68.X) / Pair.Pip.Place14.Width24 + .5, .5 - (y - Pair.Pip.Eye68.Y) / Pair.Pip.Place14.Height28);
        private Rect OnScreen(Rect design) => new(design.X * Pair.Desk.Size.Width / 640, design.Y * Pair.Desk.Size.Height / 480, design.Width * Pair.Desk.Size.Width / 640, design.Height * Pair.Desk.Size.Height / 480);

        /// <summary>Where a marker is on the screen.</summary>
        public EnbUiPoint PlaceOf(Vector3 at) => OnScreen(at.X * Pair.Pip.Scale5C, at.Y * Pair.Pip.Scale5C);

        public int Compared;

        /// <summary>The same marks in the same pictures at the same places, the same words over and below them, the same dark.</summary>
        public void Same(string what)
        {
            Frame();
            var drawing = Pair.Pip.OwnDrawing!;
            List<object?> lines = [.. drawing.Pictures.Select(p => (object?)("picture", MiddleOf(p), p.Transform.M11 * Pair.Desk.Size.Width / 640, p.Transform.M22 * Pair.Desk.Size.Height / 480)),
                .. drawing.Texts.Select(t => (object?)("text", Rig.TextOf(t), BoxOf(t))), .. drawing.Bands.Select(b => (object?)("dark", OnScreen(b.Transform.M14, b.Transform.M24), OnScreen(b.Transform.M14 + b.Transform.M11, b.Transform.M24 - b.Transform.M22)))];
            NextFixed.Shown(what, lines);
            Compared += lines.Count;
        }

        private static double Distance(EnbUiPoint a, EnbUiPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        private EnbUiPoint MiddleOf(EnbOwnMapPicture picture) => OnScreen(picture.Transform.M14, picture.Transform.M24);

        private Rect BoxOf(EnbInterfaceTextElementRenderObj text)
        {
            var box = default(EnbAABoxClass);
            text.GetObjectBox(ref box);
            text.ValidateTransform();
            float x = text.Transform.M14 + box.Center.X, y = text.Transform.M24 + box.Center.Y;
            EnbUiPoint a = OnScreen(x - box.Extent.X, y + box.Extent.Y), b = OnScreen(x + box.Extent.X, y - box.Extent.Y);
            return new(a.X, a.Y, b.X - a.X, b.Y - a.Y);
        }

        /// <summary>The same notes, the same waypoint, the same dialog.</summary>
        public void SameBook(string what)
        {
            Frame();
            NextFixed.Is((what, Mine.Book.Notes.Select(n => $"{n.Sector} {n.SectorName} {n.Name}: {n.Note}").Order(), Mine.Book.Active is { } a ? $"{a.Sector} {a.Label} {(a.NoteId is null ? "pin" : "note")}" : "-", Marks.IsAdding, Marks.Edit.IsOpen));
            if (Marks.Edit.IsOpen) NextFixed.Is((what, Marks.Edit.Sector, Marks.Edit.SectorName, Marks.Edit.FromWaypoint, Marks.Edit.Known is null, Mine.Dialog!.NameLine.Text, Mine.Dialog.NoteLine.Text), (MathF.Round(Marks.Edit.Position.X), MathF.Round(Marks.Edit.Position.Y)));
        }

        /// <summary>The mouse is at that place of the map, and a button goes down and up there, in both.</summary>
        public void Click(EnbUiPoint at, bool right = false)
        {
            Pair.Point(at);
            Pair.Press(right);
            Mine.Step();
        }

        public void ToggleAdding()
        {
            Marks.ToggleAdding();
        }
    }

    private static void With(Action<Both> body, double scale = 1)
    {
        using var around = new NextModernMapTests();
        Rig.With(rig =>
        {
            using var pair = new Pair(rig, scale, NextModernMapTests.Sector);
            var both = new Both(pair);
            var client = pair.World.Client;
            (client.SectorXMin, client.SectorYMin, client.SectorXMax, client.SectorYMax) = (-40000, -30000, 42000, 28000);
            both.Mine.Book.Load(s_notes, null);
            both.Todays.Load(s_notes, null);
            both.Mine.Show(pair.Desk);
            pair.Open();
            both.Take(s_all);
            body(both);
            both.Mine.Leave();
        });
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheMarksAreWhereTheyAreToday(double scale) => With(both =>
    {
        both.Same("opened");
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.SetActive(new(1, "Saturn", new(-12000, 21000, 0), "over there"));
        both.Same("a waypoint");
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.SetActive(new(1, "Saturn", new(-12000, 21000, 0), ""));
        both.Pair.Point(both.PlaceOf(new(-12000, 21000, 0)));
        both.Same("over the waypoint");
        both.Take(s_all with { WaypointArrow = false });
        both.Same("a waypoint without the arrow");
        both.Take(s_all);
        both.Same("and with it again");
        Assert.Equal(EnbNextMapMarks.Pin, both.Marks.Hovered);
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.Activate(book.Notes.Find(n => n.Name == "Ore field")!);
        both.Same("a marker is the waypoint");
        foreach (var note in s_notes.Where(n => n.Sector == 1))
        {
            both.Pair.Point(both.PlaceOf(note.Position));
            Assert.Equal(note.Id, both.Marks.Hovered);
            both.Same("over " + note.Name);
        }

        both.ToggleAdding();
        both.Same("adding");
        both.ToggleAdding();
        both.Pair.Drag(true, both.Pair.In(.5, .5), both.Pair.In(.5, .56), both.Pair.In(.5, .62), both.Pair.In(.5, .7));
        both.Same("nearer");
        both.Pair.Drag(false, both.Pair.In(.5, .5), both.Pair.In(.55, .5), both.Pair.In(.8, .3));
        both.Same("dragged");
        foreach (var options in new[] { s_all with { WaypointArrow = false }, s_all with { MapMarkers = false }, s_all with { MapSectorShading = false }, new(), s_all })
        {
            both.Take(options);
            both.Same(options.ToString());
        }

        Assert.True(both.Compared > 80, both.Compared.ToString());
    }, scale);

    /// <summary>Near and far from the middle of the sector no name loses a letter that has room in the picture, and none stands out of it (they were cut where a screen of 640 x 480 round the middle ends).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNamesAreWholeWhereverOneLooks() => With(both =>
    {
        var pip = both.Pair.Pip;
        both.ToggleAdding();
        pip.FollowShip(false);
        int whole = 0, cut = 0;
        float farthest = 0;
        for (int near = 0; near < 5; near++)
        {
            foreach (var note in s_notes.Where(static n => n.Sector == 1))
                foreach (float beside in new[] { 0f, .45f })
                {
                    pip.MoveTo(new(note.Position.X + beside * pip.Place14.Width24 / pip.Scale5C, note.Position.Y));
                    both.Frame();
                    farthest = Math.Max(farthest, Math.Max(Math.Abs(pip.Eye68.X), Math.Abs(pip.Eye68.Y)));
                    var texts = pip.OwnDrawing!.Texts.ToArray();
                    Assert.Contains(texts, static t => Rig.TextOf(t).TrimEnd() == EnbNextMapMarks.Hint);
                    if (Math.Abs(note.Position.X * pip.Scale5C - pip.Eye68.X) < pip.Place14.Width24 / 2 && Math.Abs(note.Position.Y * pip.Scale5C - pip.Eye68.Y) < pip.Place14.Height28 / 2) Assert.Contains(texts, t => Rig.TextOf(t).TrimEnd() == note.Name);
                    foreach (var text in texts)
                    {
                        var (left, top, right, bottom) = (pip.Eye68.X - pip.Place14.Width24 / 2, pip.Eye68.Y + pip.Place14.Height28 / 2, pip.Eye68.X + pip.Place14.Width24 / 2, pip.Eye68.Y - pip.Place14.Height28 / 2);
                        var here = Drawn(text);
                        var (a, b, c, d) = (text.Field430, text.Field438, text.Field434, text.Field43C);
                        text.SetScreenBounds(-100000, 100000, 100000, -100000);
                        var all = Drawn(text)!.Value;
                        string what = $"{near} {note.Name} {beside}: '{Rig.TextOf(text)}' {here} of {all} in {left} {top} {right} {bottom}";
                        if (all.Left > left + 1 && all.Right < right - 1 && all.Top < top - 1 && all.Bottom > bottom + 1)
                        {
                            Assert.True(here == all, what);
                            whole++;
                        }
                        else if (here is { } part)
                        {
                            Assert.True(part.Left > left - 2 && part.Right < right + 2 && part.Top < top + 2 && part.Bottom > bottom - 2, what);
                            cut++;
                        }

                        text.SetScreenBounds(a, b, c, d);
                    }
                }

            pip.Zoom(.5f);
        }

        // It looked where they were cut before, and at some that do not have room.
        Assert.True(farthest > 700 && whole > 60 && cut > 2, $"{farthest} {whole} {cut}, {pip.Zoom58} {pip.Scale5C} {pip.Followed60} {pip.Least74} {pip.Most7C}");

        static (float Left, float Top, float Right, float Bottom)? Drawn(EnbInterfaceTextElementRenderObj text)
        {
            text.BuildText();
            if (text.FieldE0 == 0) return null;
            var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
            foreach (var p in text.Model!.Positions.AsSpan(0, text.FieldE0)) (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
            var at = text.Transform;
            return (at.M14 + low.X, at.M24 + high.Y, at.M14 + high.X, at.M24 + low.Y);
        }
    });

    /// <summary>What a click does to the markers, the waypoint and the dialog, and what is left to the map.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickDoesWhatItDoesToday() => With(both =>
    {
        EnbUiPoint ore = both.PlaceOf(s_notes[0].Position), wreck = both.PlaceOf(s_notes[1].Position), free = both.Pair.In(.62, .31);
        both.SameBook("opened");
        both.Click(ore);
        both.SameBook("the arrow to it");
        Assert.Equal(s_notes[0].Id, both.Mine.Book.Active!.NoteId);
        both.Click(wreck);
        both.SameBook("to another");
        both.Click(wreck);
        both.SameBook("to none");
        Assert.Null(both.Mine.Book.Active);
        both.Click(free);
        both.SameBook("beside them");
        both.Click(new(ore.X + 12, ore.Y));
        both.SameBook("just beside one");
        Assert.Null(both.Mine.Book.Active);
        // Of two the nearer one, whichever came first.
        var near = both.Pair.In(.62, .62);
        float unit = 1 / both.Pair.Pip.Scale5C;
        var at = both.Pair.Pip.PlaceAt(new(.62f, .62f));
        EnbMapNote left = new(Guid.Parse("22222222-0000-0000-0000-000000000001"), 1, "Saturn", new(at.X - 2 * unit, at.Y, 0), "Left", ""), right = new(Guid.Parse("22222222-0000-0000-0000-000000000002"), 1, "Saturn", new(at.X + 2 * unit, at.Y, 0), "Right", "");
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.Load([.. book.Notes, left, right], null);
        both.Frame();
        foreach (var (note, by) in new[] { (left, -2), (right, 2) })
        {
            both.Click(new(near.X + by, near.Y));
            both.SameBook("the nearer one: " + note.Name);
            Assert.Equal(note.Id, both.Mine.Book.Active!.NoteId);
        }

        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.Load(s_notes, null);
        both.Frame();
        // A new one.
        both.ToggleAdding();
        both.SameBook("adding");
        Assert.True(both.Marks.IsAdding);
        both.Click(free);
        both.SameBook("a new one");
        Assert.Equal("New map marker", both.Marks.Edit.Caption);
        Write(both, "Here", "a line");
        both.SameBook("written");
        Commit(both, false);
        both.SameBook("kept");
        Assert.Contains(both.Mine.Book.Notes, n => n is { Name: "Here", Note: "a line", Sector: 1, SectorName: "Saturn" });
        // The right button changes one, and so does any while one is to be placed.
        both.Click(ore, true);
        both.SameBook("the right button");
        Assert.Equal(("Edit map marker", "Ore field"), (both.Marks.Edit.Caption, both.Mine.Dialog!.NameLine.Text));
        Write(both, "Gold field", "");
        Commit(both, true);
        both.SameBook("changed, and the arrow to it");
        Assert.Equal("Gold field", both.Mine.Book.Active!.Label);
        both.ToggleAdding();
        both.Click(wreck);
        both.SameBook("placed on one");
        both.Marks.Edit.Delete();
        both.SameBook("deleted");
        Assert.DoesNotContain(both.Mine.Book.Notes, n => n.Name == "Wreck");
        // The right button ends the placing.
        both.ToggleAdding();
        both.Click(both.Pair.In(.3, .8), true);
        both.SameBook("not placed");
        Assert.False(both.Marks.Edit.IsOpen);
        Assert.False(both.Marks.IsAdding);
        // The waypoint that is none: the right button makes a marker of it, the left one ends it.
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.SetActive(new(1, "Saturn", s_notes[1].Position, "over there"));
        both.Frame();
        both.Click(wreck, true);
        both.SameBook("the waypoint");
        Assert.Equal(("Save waypoint as marker", false), (both.Marks.Edit.Caption, both.Marks.Edit.OffersWaypoint));
        Commit(both, false);
        both.SameBook("a marker of it");
        Assert.NotNull(both.Mine.Book.Active!.NoteId);
        foreach (var book in new[] { both.Mine.Book, both.Todays }) book.SetActive(new(1, "Saturn", new(0, 20000, 0), "again"));
        both.Frame();
        both.Click(both.PlaceOf(new(0, 20000, 0)));
        both.SameBook("ended");
        Assert.Null(both.Mine.Book.Active);
        // Without the arrow a click on a marker is the map's, without the markers there is none.
        both.Take(s_all with { WaypointArrow = false });
        both.Click(ore);
        both.SameBook("without the arrow");
        both.Click(ore, true);
        both.SameBook("without the arrow, changed");
        Assert.False(both.Marks.Edit.OffersWaypoint);
        both.ToggleAdding();
        both.Take(s_all with { MapMarkers = false });
        both.SameBook("without the markers");
        both.ToggleAdding();
        both.SameBook("without the markers there is no new one");
        both.Click(ore, true);
        both.SameBook("without the markers, a click");
    });

    /// <summary>On a marker the mouse is on nothing of the map; a drag that begins there moves the map; a click that is taken is not heard by the map.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsNotOnAMarkIsTheMaps() => With(both =>
    {
        var pair = both.Pair;
        var station = NextModernMapTests.Sector.First(t => t.Id == 21);
        pair.Point(pair.PlaceOf(21));
        Assert.Equal(21u, pair.Pip.MouseA4.ObjectId00);
        both.Mine.Book.Add(1, "Saturn", new(station.X, station.Y, 0), "On it");
        both.Frame();
        both.Frame();
        Assert.Equal(0u, pair.Pip.MouseA4.ObjectId00);
        pair.Put(1);
        both.Frame();
        pair.Put(1, 0x1000);
        both.Frame();
        Assert.False(pair.World.Client.Targeting12A4!.IsPending10);
        Assert.Equal("On it", both.Mine.Book.Active!.Label);
        both.Mine.Book.SetActive(null);
        // Nearer, so that it can be moved.
        for (int i = 0; i < 8; i++) pair.Pip.Zoom(.05f);
        pair.Pip.FollowShip(false);
        pair.Pip.MoveTo(new(station.X, station.Y));
        both.Frame();
        pair.Point(both.PlaceOf(new(station.X, station.Y, 0)));
        both.Frame();
        Assert.NotNull(both.Marks.Hovered);
        var before = pair.Pip.Eye68;
        pair.Put(1);
        both.Frame();
        var from = pair.Desk.Pointer;
        for (int i = 1; i < 6; i++) pair.Point(new(from.X - 8 * i, from.Y));
        pair.Put(1, 0x1000);
        both.Frame();
        Assert.NotEqual(before, pair.Pip.Eye68);
        Assert.Null(both.Mine.Book.Active);
    });

    /// <summary>A marker has the color that was chosen in its dialog, one of a click or one of the wheel; without a choice it is as it always was, and nothing is kept of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMarkerHasItsColor() => With(both =>
    {
        var pair = both.Pair;
        var book = both.Mine.Book;
        Assert.All(book.Notes, static n => Assert.Null(n.Color));
        Assert.All(both.Marks.All, static m => Assert.Equal(EnbNextMapMarks.Usual, m.Colour));
        string? ColorOf(string name) => book.Notes.Find(n => n.Name == name)!.Color;
        void Press(int part, int index, double across = .5, double down = .5)
        {
            both.Frame();
            var place = both.Mine.Dialog!.Hits.Last(h => h.Part == part && h.Index == index).Bounds;
            pair.Point(new(place.X + place.Width * across, place.Y + place.Height * down));
            Assert.True(pair.Put(1));
            both.Frame();
            Assert.True(pair.Put(1, 0x1000));
            both.Frame();
        }

        var ore = both.PlaceOf(s_notes[0].Position);
        both.Click(ore, true);
        Press(EnbOwnMarkerDialog.Swatch, 3);
        Commit(both, false);
        Assert.Equal(EnbOwnColour.Code(EnbOwnMarkerDialog.Swatches[3]), ColorOf("Ore field"));
        both.Frame();
        Assert.Equal(ColorOf("Ore field"), EnbOwnColour.Code(both.Marks.All.Single(static m => m.Name == "Ore field").Colour));

        // The wheel opens with what the marker has; its right edge is red, and the bar makes it darker.
        both.Click(ore, true);
        double low = both.Mine.Dialog!.Bounds.Height;
        Assert.DoesNotContain(both.Mine.Dialog.Hits, static h => h.Part == EnbOwnMarkerDialog.Disc);
        Press(EnbOwnMarkerDialog.More, 0);
        Assert.True(both.Mine.Dialog.Bounds.Height > low + 50);
        Press(EnbOwnMarkerDialog.Bright, 0, .9999);
        Press(EnbOwnMarkerDialog.Disc, 0, .995);
        Commit(both, false);
        Assert.Equal("#FF0000", ColorOf("Ore field"));
        both.Click(ore, true);
        Press(EnbOwnMarkerDialog.More, 0);
        Press(EnbOwnMarkerDialog.Bright, 0);
        Commit(both, false);
        Assert.Matches("^#(7F|80)0000$", ColorOf("Ore field"));

        // Who does not keep it has changed nothing; the first one takes the color away again.
        both.Click(ore, true);
        Press(EnbOwnMarkerDialog.Swatch, 2);
        Press(EnbOwnMarkerDialog.Cancel, 0);
        Assert.Matches("^#(7F|80)0000$", ColorOf("Ore field"));
        both.Click(ore, true);
        Press(EnbOwnMarkerDialog.Swatch, 0);
        Commit(both, false);
        Assert.Null(ColorOf("Ore field"));
        both.Click(ore, true);
        Commit(both, false);
        Assert.Null(ColorOf("Ore field"));

        // What is no color in the file is as none.
        Assert.Equal(EnbNextMapMarks.Usual, EnbNextMapMarks.ColourOf(s_notes[0] with { Color = "green" }));
    });

    /// <summary>A marker keeps its color under the mouse and as the arrow's target: what it is then says a ring round it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARingSaysWhichOneItIs() => With(both =>
    {
        var book = both.Mine.Book;
        book.Update(s_notes[0] with { Color = "#55DDFF" });
        both.Pair.Point(both.Pair.In(.62, .31));
        both.Frame();
        EnbNext.Assets.EnbTextureImage its = EnbModernIcons.MapNote(EnbOwnColour.Read("#55DDFF")!.Value), white = EnbModernIcons.MapRing(new(1, 1, 1)), green = EnbModernIcons.MapRing(new(77 / 255f, 1, 77 / 255f));
        string Pictures()
        {
            both.Frame();
            return string.Join(' ', both.Pair.Pip.OwnDrawing!.Pictures.Select(p => p.Image == its ? "its" : p.Image == white ? "white" : p.Image == green ? "green" : "").Where(static p => p.Length > 0));
        }

        Assert.Equal("its", Pictures());
        both.Pair.Point(both.PlaceOf(s_notes[0].Position));
        Assert.Equal("white its", Pictures());
        book.Activate(book.Notes.Find(static n => n.Name == "Ore field")!);
        Assert.Equal("green its", Pictures());
        both.Pair.Point(both.Pair.In(.62, .31));
        Assert.Equal("green its", Pictures());
    });

    private static void Write(Both both, string name, string note)
    {
        both.Frame();
        var dialog = both.Mine.Dialog!;
        (dialog.NameLine.Editor.Text, dialog.NoteLine.Editor.Text) = (name, note);
    }

    private static void Commit(Both both, bool waypoint)
    {
        both.Frame();
        var place = both.Mine.Dialog!.Hits.Last(h => h.Part == (waypoint ? EnbOwnMarkerDialog.Waypoint : EnbOwnMarkerDialog.Save)).Bounds.Center;
        both.Pair.Point(place);
        Assert.True(both.Pair.Put(1));
        both.Frame();
        Assert.True(both.Pair.Put(1, 0x1000));
        both.Frame();
    }

    /// <summary>The dialog lies where the earlier client's lies, with the same buttons, and has the keys and the mouse as long as it is open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDialogIsTodays() => With(both =>
    {
        var pair = both.Pair;
        foreach (var (note, waypoint, arrow) in new (EnbMapNote?, bool, bool)[] { (null, false, true), (s_notes[0], false, true), (null, true, true), (s_notes[3], false, false) })
        {
            both.Take(s_all with { WaypointArrow = arrow });
            both.Marks.Edit.Open(1, "Saturn", new(12000, -3000, 0), note, "there", waypoint);
            both.Frame();
            both.Frame();
            var dialog = both.Mine.Dialog!;
            Assert.True(dialog.IsOpen);
            NextFixed.Is(dialog.Bounds);
            var mine = dialog.Hits.Where(h => h.Part != EnbOwnMarkerDialog.All).Select(h => (Key: h.Part switch { EnbOwnWindow.Line => h.Index == 0 ? "name" : "note", EnbOwnMarkerDialog.Save => "save", EnbOwnMarkerDialog.Waypoint => "waypoint", EnbOwnMarkerDialog.Delete => "delete", EnbOwnMarkerDialog.Swatch => "color " + h.Index, EnbOwnMarkerDialog.More => "more", _ => "cancel" }, h.Bounds)).ToList();
            NextFixed.Is(mine.Select(h => h.Key));
            NextFixed.Is(dialog.Elements.OfType<EnbOwnFrame>().Count());
            var letters = dialog.Elements.OfType<EnbOwnIcon>().ToArray();
            Assert.NotEmpty(letters);
            foreach (double at in letters.SelectMany(c => new[] { c.Bounds.X * pair.Desk.Scale, c.Bounds.Y * pair.Desk.Scale })) Assert.True(Math.Abs(at - Math.Round(at)) < .001, $"the letters are blurred: {at}");
            // Typed: into the name first, then into the other line.
            string name = dialog.NameLine.Text;
            Letters(pair, "ab");
            Assert.True(pair.Put(9));
            pair.Put(9, 0x1000);
            Letters(pair, "c");
            Assert.Equal((name + "ab", (note?.Note ?? "") + "c"), (dialog.NameLine.Text, dialog.NoteLine.Text), EqualityComparer<(string, string)>.Create((a, b) => a.Item1.Equals(b.Item1, StringComparison.OrdinalIgnoreCase) && a.Item2.Equals(b.Item2, StringComparison.OrdinalIgnoreCase)));
            // Beside it nothing is reached, and the keys stay.
            pair.Point(new(3, 3));
            Assert.True(pair.Put(1));
            Assert.True(pair.Put(1, 0x1000));
            both.Frame();
            Letters(pair, "d");
            Assert.EndsWith("D", dialog.NoteLine.Text.ToUpperInvariant());
            Assert.True(pair.Put(0x1B));
            pair.Put(0x1B, 0x1000);
            both.Frame();
            Assert.False(dialog.IsOpen || both.Marks.Edit.IsOpen);
            Assert.Equal(s_notes.Length, both.Mine.Book.Notes.Count);
        }

        // Enter keeps it; without the markers it goes.
        both.Take(s_all);
        both.Marks.Edit.Open(1, "Saturn", default, null, "Entered", false);
        both.Frame();
        Assert.True(pair.Put(0xD));
        pair.Put(0xD, 0x1000);
        both.Frame();
        Assert.Contains(both.Mine.Book.Notes, n => n.Name == "Entered");
        Assert.False(both.Mine.Dialog!.IsOpen);
        both.Marks.Edit.Open(1, "Saturn", default, null, "", false);
        both.Frame();
        both.Take(s_all with { MapMarkers = false });
        both.Frame();
        Assert.False(both.Mine.Dialog.IsOpen);
    });

    /// <summary>What was begun in one sector ends when the next one loads, or when he is somewhere else: nothing of it stands over the map that loads, and no marker is kept for the sector he has left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItEndsWithTheSector() => With(both =>
    {
        var client = both.Pair.World.Client;
        int first = client.MainView1354!.OrbitalSector;
        foreach (var (leaves, back) in new (Action, Action)[] { (() => client.IsLoading = true, () => client.IsLoading = false), (() => client.MainView1354!.OrbitalSector = first + 1, () => client.MainView1354!.OrbitalSector = first) })
        {
            both.Frame();
            both.Marks.Edit.Open(1, "Saturn", default, null, "", false);
            both.Frame();
            both.Frame();
            Assert.True(both.Marks.Edit.IsOpen && both.Mine.Dialog!.IsOpen);
            leaves();
            both.Frame();
            Assert.False(both.Marks.Edit.IsOpen || both.Mine.Dialog!.IsOpen);
            back();
            both.Frame();
            both.Marks.ToggleAdding();
            both.Frame();
            Assert.True(both.Marks.IsAdding);
            leaves();
            both.Frame();
            back();
            both.Frame();
            Assert.False(both.Marks.IsAdding);
        }
    });

    private static void Letters(Pair pair, string text)
    {
        foreach (char letter in text)
        {
            Assert.True(pair.Put(char.ToUpperInvariant(letter)));
            Assert.True(pair.Put(char.ToUpperInvariant(letter), 0x1000));
        }
    }

    /// <summary>In the client's own window: the button one place right of the last one, as the earlier client's frame has it, there only when a marker can be placed; the marks are in the scene of the map.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientsWindowHasTheButton() => Rig.With(rig =>
    {
        using var world = new EnbStarMapInterfaceTests.World(rig, EnbStarMapPipTests.Options(), open: false);
        var client = world.Client;
        client.IsLoading = false;
        client.MainView1354!.OrbitalSector = 1;
        world.Add(4, 60000f, 40000f);
        world.Add(5, -60000f, -40000f);
        var window = world.Window;
        window.Open();
        world.Pass();
        Assert.Null(window.OwnButton);      // retail's alone
        Assert.False(window.OnAction(EnbStarMapWindow.ActionOwnMarker));
        window.Close();
        var play = new EnbNextPlay(client);
        play.Waypoints.Book.Load(s_notes, null);
        window.Open();
        world.Pass();
        var button = window.OwnButton!;
        Assert.True(button.Object30!.IsHidden() && window.OwnHand!.IsHidden() && !button.IsEnabled());
        Assert.Empty(window.StarMapA0.OwnDrawing!.Pictures);
        play.Take(s_all);
        world.Pass();
        Assert.True(!button.Object30.IsHidden() && !window.OwnHand.IsHidden() && button.IsEnabled());
        Assert.Equal(3, window.StarMapA0.OwnDrawing.Pictures.Count());
        for (int i = 0; i < 2; i++)
        {
            var box = button.Object30.GetBoundingBox();
            ref readonly var hand = ref window.OwnHand.Transform;
            NextFixed.Is(Math.Abs(hand.M14 - box.Center.X) < .01 && Math.Abs(hand.M24 - box.Center.Y) < .01, hand.M11, hand.M22);
            window.OnAction(EnbStarMapWindow.ActionResize);
            for (int k = 0; k < 40; k++) world.Pass(50);
        }

        // The hand lies over the button, and the picture it is cut out of is as large as that says.
        Assert.NotNull(window.OwnHand.Texture);
        Assert.Equal(button.Object30.GetStaticSortLevel() - 1, window.OwnHand.GetStaticSortLevel());
        // Pressed: bright until the marker is placed.
        world.Sounds.Clear();
        Assert.True(window.OnAction(EnbStarMapWindow.ActionOwnMarker));
        Assert.Equal(["TextClick03.wav 2"], world.Sounds);
        world.Pass();
        Assert.True(play.Waypoints.Marks.IsAdding && button.Flash20.Present);
        Assert.Contains(window.StarMapA0.OwnDrawing.Texts, t => Rig.TextOf(t).TrimEnd() == EnbNextMapMarks.Hint);
        var gadget = (EnbStarMapGadget)window.StarMapA0.Gadget38!;
        gadget.Mouse38 = new(.3f, .6f);
        gadget.Press(true);
        gadget.LetGo(true);
        rig.Said.Clear();       // the tests have no cursor
        var place = window.StarMapA0.PlaceAt(new(.3f, .6f));
        Assert.Equal(new Vector3(place, 0), play.Waypoints.Marks.Edit.Position);
        world.Pass();
        Assert.False(play.Waypoints.Marks.IsAdding || button.Flash20.Present);
        // Not on the galaxy's map, not in a station.
        window.ShowOther(1);
        world.Pass();
        Assert.False(button.IsEnabled());
        Assert.Empty(rig.Said);
        window.ShowOther(0);
        world.Pass();
        Assert.True(button.IsEnabled());
        client.IsLoading = true;
        world.Pass();
        Assert.False(button.IsEnabled());
        client.IsLoading = false;
        world.Pass();
        Assert.Equal(3, window.StarMapA0.OwnDrawing.Pictures.Count());
        Assert.Empty(rig.Said);
        play.Leave();
        Assert.Null(client.OwnMarks);
        world.Pass();
        Assert.Null(window.StarMapA0.OwnDrawing);
        Assert.False(button.IsEnabled());
        Assert.Empty(rig.Said);
    });

    /// <summary>A hundred windows leave nothing behind, and a frame in which nothing is another makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeftBehind() => Rig.With(rig =>
    {
        using var world = new EnbStarMapInterfaceTests.World(rig, EnbStarMapPipTests.Options());
        var client = world.Client;
        client.IsLoading = false;
        client.MainView1354!.OrbitalSector = 1;
        (client.SectorXMin, client.SectorYMin, client.SectorXMax, client.SectorYMax) = (-40000, -30000, 42000, 28000);
        world.Add(4, 60000f, 40000f);
        world.Add(5, -60000f, -40000f);
        var play = new EnbNextPlay(client);
        play.Take(s_all);
        play.Waypoints.Book.Load(s_notes, null);
        world.End();
        (uint, int, int) before = default;
        for (int round = 0; round < 60; round++)
        {
            var window = world.Window = world.Made();
            window.Open();
            world.Pass();
            if (round % 2 == 0) window.OnAction(EnbStarMapWindow.ActionOwnMarker);
            world.Pass();
            Assert.NotEmpty(window.StarMapA0.OwnDrawing!.Bands);
            if (round % 3 == 0)
            {
                window.Close();
                window.Open();
                world.Pass();
            }

            var (part, hand) = (window.OwnButton!.Object30!, window.OwnHand!);
            var textures = window.StarMapA0.OwnDrawing!.Pictures.Select(p => p.Texture!).Distinct().ToArray();
            Assert.NotEmpty(textures);
            world.End();
            Assert.True(part.Freed && hand.Freed);
            Assert.All(textures, t => Assert.True(t.Freed));
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
            if (round == 6) before = now;
            else if (round > 6) Assert.Equal(before, now);
        }

        world.Window = world.Made();
        world.Window.Open();
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
        void Frame()
        {
            play.Waypoints.Step();
            world.Pass();
            world.View.Render(true);
        }

        for (int i = 0; i < 300; i++) Frame();
        EnbAllocations.None(200, Frame);
        play.Leave();
        Assert.Empty(rig.Said);
    });
}
