using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernInventoryTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>The radio in the window of the music player: the stations at the top of the list, one that is chosen, what it says of it, and a station that is added, changed and taken away. Nothing is received.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextModernRadioTests : IDisposable
{
    private readonly NextModernInventoryTests _globals = new();
    public void Dispose() => _globals.Dispose();

    private static readonly EnbRadioStation s_one = new(Guid.NewGuid(), "One", "http://one/live"), s_two = new(Guid.NewGuid(), "Two", "https://two/live");

    private sealed class Seat(Pair pair, EnbOwnMusicWindow window, EnbMusicPlayer player, NextRadioStations stations)
    {
        public readonly EnbMusicPlayer Player = player;
        public readonly EnbOwnMusicWindow Window = window;
        public readonly NextRadioStations Stations = stations;
        public uint Now = 1000;

        public void Frame()
        {
            Now += 251;
            for (int i = 0; i < 2; i++)
            {
                Window.Follow();
                pair.Frame();
            }
        }

        public void Click(int part, int index = 0, double across = .5)
        {
            var at = Window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
            // After a press the light comes back when the mouse moves.
            pair.Point(new(at.X + at.Width * across - 1, at.Center.Y));
            Frame();
            pair.Point(new(at.X + at.Width * across, at.Center.Y));
            Frame();
            Assert.Equal((part, index), Window.Hover);
            pair.Press(1);
            Frame();
            pair.Release();
            Frame();
        }

        public void Key(ushort key)
        {
            pair.Put(key);
            Frame();
        }

        public void Type(string name, string address)
        {
            (Window.NameLine.Editor.Text, Window.AddressLine.Editor.Text) = (name, address);
            Key(0xD);
        }

        public bool Has(int part, int index = 0) => Window.Hits.Any(h => (h.Part, h.Index) == (part, index));
        public string[] Texts() => [.. Window.Elements.OfType<EnbInterfaceTextElement>().Where(static e => e.TextStorage.Texture is { } own && ReferenceEquals(own, e.Texture)).Select(static e => new string((char[])Of("_text").GetValue(e.TextStorage)!, 0, (int)Of("_length").GetValue(e.TextStorage)!))];
        private static System.Reflection.FieldInfo Of(string name) => typeof(EnbModernTextSlot).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        public bool Typing => pair.Desk.Typing is not null;
    }

    private static void With(Action<Seat> body, params EnbRadioStation[] first) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new Pair(rig, world, view, 1);
        var player = new EnbMusicPlayer { Folder = @"C:\Music", Library = EnbMusicPlayer.BuildLibrary(new EnbRetailMusicCatalog([new(0, 0, "Wander", 0, -1, 0, [new("TerranWander01.mp3", 1, 1), new("TerranWander02.mp3", 1, 1)])], 20, 60), []), Category = "Wander", OwnRace = 0 };
        var stations = new NextRadioStations(first);
        var window = new EnbOwnMusicWindow(pair.Desk, pair.World, () => player) { Stations = stations };
        var seat = new Seat(pair, window, player, stations);
        pair.Desk.Clock = () => seat.Now;
        Assert.True(window.Toggle());
        seat.Frame();
        body(seat);
        window.Leave();
    });

    /// <summary>A click listens; what it says follows the station; a piece of the game, or the next one, leaves it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickListens() => With(s =>
    {
        Assert.Equal(1, s.Stations.Looked);
        Assert.Contains("Radio", s.Texts());
        s.Click(EnbOwnMusicWindow.Row, 2, .2);
        Assert.Equal(s_two, s.Player.Station);
        Assert.Contains("Connecting...", s.Texts());
        Assert.False(s.Has(EnbOwnMusicWindow.Seek));
        void Says(string what, EnbRadioNow now)
        {
            s.Player.Radio = now;
            s.Frame();
            Assert.Contains(what, string.Join(' ', s.Texts()));
        }

        Says("Radio", new(EnbRadioState.Playing, 1, 44100));
        Says("A song", new(EnbRadioState.Playing, 1, 44100, "A song"));
        Says("No answer. Trying again in 10 seconds.", new(EnbRadioState.Waiting, Problem: "No answer.", Again: 10));
        Says("Many stations have an MP3 address too.", new(EnbRadioState.Refused, Problem: App.NextRadio.Cannot("AAC")));
        s.Click(EnbOwnMusicWindow.Play);
        Assert.True(s.Player.Paused);
        Assert.Contains("Paused", s.Texts());
        s.Click(EnbOwnMusicWindow.Row, 2, .2);
        Assert.Equal((false, true), (s.Player.Paused, s.Player.Again));
        s.Click(EnbOwnMusicWindow.Row, 4, .2); // a heading, and then the first piece
        Assert.Null(s.Player.Station);
        Assert.Equal("Terran Wander 1", s.Player.Chosen!.Name);
        s.Click(EnbOwnMusicWindow.Row, 1, .2);
        Assert.Equal(s_one, s.Player.Station);
        Assert.Null(s.Player.Chosen);
        s.Click(EnbOwnMusicWindow.After);
        Assert.Equal((null, 1), (s.Player.Station, s.Player.Step));
    }, s_one, s_two);

    [InstalledRetailFact(windowsOnly: true)]
    public void AStationIsAddedChangedAndTakenAway() => With(s =>
    {
        s.Click(EnbOwnMusicWindow.Add);
        Assert.True(s.Typing);
        Assert.False(s.Has(EnbOwnMusicWindow.Delete));
        Assert.False(s.Has(EnbOwnMusicWindow.Row));
        s.Type(" One ", "one/live");
        Assert.Contains(EnbRadioStation.NotHttp, s.Texts());
        s.Type(" One ", "http://me:word@one/live");
        Assert.Contains(EnbRadioStation.WithName, s.Texts());
        Assert.Empty(s.Stations.Now);
        s.Type(" One ", " http://one/live ");
        Assert.False(s.Typing);
        var made = Assert.Single(s.Stations.Now);
        Assert.Equal(("One", "http://one/live"), (made.Name, made.Address));
        Assert.Null(s.Player.Station);

        // One without a name has that of its server; Escape keeps nothing.
        s.Click(EnbOwnMusicWindow.Add);
        s.Type("", "https://radio.example/live");
        Assert.Equal("radio.example", s.Stations.Now[1].Name);
        s.Click(EnbOwnMusicWindow.Add);
        s.Window.NameLine.Editor.Text = "No";
        s.Key(0x1B);
        Assert.False(s.Typing);
        Assert.True(s.Window.IsOpen);
        Assert.Equal(2, s.Stations.Now.Count);

        // The one that plays is changed, and taken away.
        s.Click(EnbOwnMusicWindow.Row, 1, .2);
        s.Click(EnbOwnMusicWindow.Edit, 0);
        Assert.Equal(("One", "http://one/live"), (s.Window.NameLine.Text, s.Window.AddressLine.Text));
        s.Type("Uno", "http://one/other");
        Assert.Equal(made with { Name = "Uno", Address = "http://one/other" }, s.Player.Station);
        Assert.Equal("Uno", s.Stations.Now[0].Name);
        s.Click(EnbOwnMusicWindow.Edit, 0);
        s.Click(EnbOwnMusicWindow.Delete);
        Assert.Null(s.Player.Station);
        Assert.Equal("radio.example", Assert.Single(s.Stations.Now).Name);
        s.Click(EnbOwnMusicWindow.Edit, 0);
        s.Click(EnbOwnMusicWindow.Cancel);
        Assert.Single(s.Stations.Now);
        Assert.False(s.Typing);
    });
}
