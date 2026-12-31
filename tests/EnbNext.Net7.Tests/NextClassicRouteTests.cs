using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using SDL;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The route planner on the client's own maps, in the whole client as the program makes it, with the mouse as Windows sends it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClassicRouteTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-classic-route-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private const uint Saturn = 1071, Jupiter = 1070;

    private sealed class Play(Whole client, EnbSClient session)
    {
        public readonly EnbSClient Session = session;
        public EnbOwnThings Things => client.Own.Things!;
        public EnbNextRoutes Routes => Things.Play.Routes;
        public EnbPlayerWindows Windows => (EnbPlayerWindows)Session.Player1284!;
        public EnbStarMapWindow Map => Windows.StarMapA8!;
        public EnbNextRouteBox? Box => Map.RouteBox is { Open7C: true } box ? box : null;

        // The client has taken all events, and has made two pictures since.
        public void Heard()
        {
            client.Until(() => client.Surface.Events.Count == 0 && !EnbInputHandlers.PeekEvent(out _), "the mouse");
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented >= shown + 2, "two pictures");
        }

        public void Turns(int count)
        {
            for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
        }

        // A place of the interface's 640 x 480, 0 in the middle.
        public void Point(Vector2 at)
        {
            (client.Surface.X, client.Surface.Y) = ((at.X + 320f) / 640f * client.Surface.PixelWidth, (240f - at.Y) / 480f * client.Surface.PixelHeight);
            SDL_Event e = default;
            e.type = (uint)SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
            client.Surface.Events.Enqueue(e);
            Heard();
        }

        public void Click(Vector2? at, byte button = 1)
        {
            if (at is { } place) Point(place);
            foreach (var type in new[] { SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP })
            {
                SDL_Event e = default;
                e.type = (uint)type;
                (e.button.button, e.button.x, e.button.y) = (button, client.Surface.X, client.Surface.Y);
                client.Surface.Events.Enqueue(e);
                Heard();
            }
        }

        public void Take(bool plans)
        {
            Things.TakeCharacter(new EnbCharacterInterfaceSettings { RoutePlanner = plans });
            Turns(3);
        }

        // The mouse goes there, and the map has found the sector under it.
        public void ClickSector(uint sector, Func<Vector2, Vector2>? seen = null)
        {
            for (int i = 0; i < 20 && IdUnder() != sector; i++) Point(seen is null ? PlaceOf(sector) : seen(PlaceOf(sector)));
            Assert.Equal(sector, IdUnder());
            Click(null);
        }

        private uint IdUnder() => Map.GalaxyA4.Map54!.Under.Sector is { } under ? under.Sector->HashId0C : 0;

        // Once the camera stands still.
        public Vector2 PlaceOf(uint sector)
        {
            Vector2? before = null;
            client.Until(() =>
            {
                for (int i = 0; i < 10; i++) client.Host.Turn();
                var now = Map.GalaxyA4.PlaceInPicture(Map.GalaxyA4.FindPlace(sector, false)!.Value);
                bool stands = now is not null && now == before;
                before = now;
                return stands;
            }, "the camera");
            ref readonly var map = ref Map.GalaxyA4.Place14;
            var at = Map.GalaxyA4.PlaceInPicture(Map.GalaxyA4.FindPlace(sector, false)!.Value)!.Value;
            return new(map.Left14 + at.X * map.Width24, map.Top20 - at.Y * map.Height28);
        }
    }

    // In Saturn, with the galaxy of the installed game, a gate to Jupiter and the client's own map open.
    private void In(EnbQualityOfLifeOptions? choices, Action<Play> body) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: choices);
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = (int)Saturn;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        NextOwnWorld.PutGalaxy(session, NextOwnWorld.InstalledGalaxy());
        var rpg = &((EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->RPGInfo;
        rpg->Object.Property.State = 1;
        NextOwnWorld.Set(&rpg->Race, (EnbPlayerRace)0);
        NextOwnWorld.Set(&rpg->Profession, (EnbPlayerProfession)0);
        var gate = EnbClientGameObject.Create(session, 11, 80);
        NextOwnWorld.Place(gate, new Vector3(20000f, 5000f, 0f));
        NextOwnWorld.Name(gate, "Sector Gate to Jupiter");
        session.AddGameObject(gate);
        NextOwnWorld.Navigate(gate);
        session.SetMode(0);
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        body(new Play(client, session));
    });

    private static string? Behind(EnbStarMapObjectLabel? label) => label?.Behind is { } text ? Encoding.Latin1.GetString(text) : null;

    /// <summary>A click on a sector of the galaxy plans the way there and leaves the camera where it is; the box says it, on both maps; the gate is marked on the map of the sector; a right click on the box ends it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickOnASectorPlansTheRouteThere() => In(null, play =>
    {
        play.Take(true);
        Assert.True(play.Windows.Open(EnbPlayerWindows.Map));
        play.Turns(5);
        Assert.True(play.Map.Shows(0));
        Assert.Null(play.Box); // no route, and this is not the map to choose one on
        play.Map.ShowOther(1);
        play.Turns(60); // the camera is on its way at first
        Assert.Equal((EnbNextRouteBox.Invitation, ""), (play.Box!.First, play.Box.Second));

        // As wide as the map, at its lower edge.
        EnbAABoxClass box = default;
        bool Fits()
        {
            ref readonly var map = ref play.Map.GalaxyA4.Place14;
            play.Box!.Window88.GetBox30(out box);
            return Math.Abs(box.Center.X - box.Extent.X - map.Left14) <= 1f && Math.Abs(box.Center.X + box.Extent.X - map.Right1C) <= 1f && Math.Abs(box.Center.Y - box.Extent.Y - map.Bottom18) <= 1.5f;
        }

        for (int i = 0; i < 100 && !Fits(); i++) play.Turns(5); // a window opens in some time
        Assert.True(Fits(), $"{box.Center} {box.Extent}");

        var before = play.Map.GalaxyA4.To94;
        play.ClickSector(Jupiter);
        Assert.Equal(Jupiter, play.Routes.Destination);
        Assert.Equal(before.Place00, play.Map.GalaxyA4.To94.Place00);
        Assert.Equal(("Next sector: Jupiter", "Saturn > Jupiter"), (play.Box!.First, play.Box.Second));
        Assert.Equal("Next sector: Jupiter\nSaturn > Jupiter\nRight-click here to clear route.", play.Box.Tip);
        Assert.Equal(80u, play.Routes.Gate);

        // The help lies in the same place.
        play.Map.OnAction(EnbStarMapWindow.ActionHelp);
        play.Turns(3);
        Assert.True(play.Map.HelpTellsOfRoutes && play.Map.HelpDC!.Open7C);
        Assert.Null(play.Box);
        play.Map.OnAction(EnbStarMapWindow.ActionHelp);
        play.Turns(3);
        Assert.NotNull(play.Box);

        // On the map of the sector: the gate, and the box.
        play.Map.ShowOther(0);
        play.Turns(10);
        Assert.NotNull(play.Box);
        var view = play.Map.StarMapA0.RouteView!;
        Assert.Equal((80u, 80u, " [Route]"), (view.Gate, view.GateLabel!.ObjectId00, Behind(view.GateLabel)));

        // A right click on it ends the route, a left one does nothing.
        play.Box!.Window88.GetBox30(out box);
        play.Click(new(box.Center.X, box.Center.Y));
        Assert.Equal(Jupiter, play.Routes.Destination);
        play.Click(new(box.Center.X, box.Center.Y), 3);
        Assert.Null(play.Routes.Destination);
        play.Turns(3);
        Assert.True(play.Box is null && play.Map.StarMapA0.RouteView is null);
        play.Windows.Close(EnbPlayerWindows.Map, true);
    });

    /// <summary>Without the player's option the maps are retail's: a click moves the camera, there is no box, and a route that was there is over. Nor with the Modern UI, whose maps have it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutTheOptionTheMapsAreRetails(bool modern) => In(modern ? new(ModernUi: true) : null, play =>
    {
        play.Take(true);
        play.Routes.Choose(Jupiter);
        play.Turns(3);
        Assert.Equal(modern, play.Map.OwnRoutes is null);
        if (!modern) play.Take(false);
        Assert.Null(play.Map.OwnRoutes);
        play.Turns(1);
        Assert.False(play.Map.HelpTellsOfRoutes);
        Assert.Equal(modern ? Jupiter : null, play.Routes.Destination);
        if (modern) return;
        play.Windows.Open(EnbPlayerWindows.Map);
        play.Map.ShowOther(1);
        play.Turns(60);
        Assert.Null(play.Box);
        var before = play.Map.GalaxyA4.To94;
        play.ClickSector(Jupiter);
        Assert.Null(play.Routes.Destination);
        Assert.NotEqual(before.Place00, play.Map.GalaxyA4.To94.Place00);
        play.Windows.Close(EnbPlayerWindows.Map, true);
    });

    /// <summary>The Modern UI's jobs say how far each place is from here; without the route planner a job names none, and no route is said to be planned.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheJobsSayHowFarAPlaceIs() => In(new(ModernUi: true), play =>
    {
        play.Take(true);
        var jobs = play.Things.Modern!.Chat.Terminals.Jobs;
        (uint, int?)[] Named() => [.. jobs.Named!("Go from Saturn to Jupiter.").Select(static s => (s.Sector, s.Jumps)).OrderBy(static s => s.Sector)];
        Assert.Equal([(Jupiter, 1), (Saturn, 0)], Named());
        play.Session.MainView1354!.OrbitalSector = (int)Jupiter;
        Assert.Equal([(Jupiter, 0), (Saturn, 1)], Named());
        Assert.True(jobs.Route!(Saturn, "Saturn"));
        play.Take(false);
        Assert.Empty(Named());
        Assert.False(jobs.Route!(Saturn, "Saturn") || play.Things.Modern.Wiki.Route!(Saturn, "Saturn"));
        Assert.Null(play.Routes.Destination);
    });

    /// <summary>The player has moved the map in Edit mode and made it smaller: the box goes with it, and both have the mouse where they are seen, not where they were.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBoxGoesWithTheMap() => In(null, play =>
    {
        EnbUiPlacement place = new(.12, -.06, .8);
        Vector2 Seen(Vector2 at)
        {
            var on = place.Apply(new EnbUiPoint((at.X + 320) / 640, (240 - at.Y) / 480), new(1, 1));
            return new((float)on.X * 640f - 320f, 240f - (float)on.Y * 480f);
        }

        play.Take(true);
        var layout = play.Things.Desk.Layout!;
        layout.Begin();
        layout.Create("Mine", false);
        layout.Set(EnbUiGroup.Map, place);
        Assert.True(layout.Save(), layout.Error);
        Assert.True(play.Windows.Open(EnbPlayerWindows.Map));
        play.Map.ShowOther(1);
        play.Turns(60);
        play.ClickSector(Jupiter, Seen);
        Assert.Equal(Jupiter, play.Routes.Destination);
        for (int i = 0; i < 20; i++) play.Turns(5); // the box opens in some time
        play.Box!.Window88.GetBox30(out var box);
        // Near its left end, which is beside it at the place where it was.
        Vector2 left = new(box.Center.X - box.Extent.X * .9f, box.Center.Y);
        Assert.True(Seen(left).X > left.X + 20f);
        play.Click(left, 3);
        Assert.Equal(Jupiter, play.Routes.Destination);
        play.Click(Seen(left), 3);
        Assert.Null(play.Routes.Destination);
        play.Windows.Close(EnbPlayerWindows.Map, true);
    });

    /// <summary>A frame in which nothing changes makes nothing, and the box lets go of all it made.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => In(null, play =>
    {
        play.Take(true);
        play.Windows.Open(EnbPlayerWindows.Map);
        play.Routes.Choose(Jupiter);
        play.Turns(20);
        Assert.NotNull(play.Box);
        long Bytes()
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) play.Map.Step();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        // The map itself comes to rest first.
        long made = 1;
        for (int i = 0; i < 50 && made != 0; i++) made = Bytes();
        Assert.Equal(0, made);
        play.Windows.Close(EnbPlayerWindows.Map, true);
        Assert.Null(play.Box);
    });
}
