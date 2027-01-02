using System.Numerics;
using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>"/way", the player's markers in their file, and the arrow to the waypoint, on the ported client, beside the earlier client's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextWaypointTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-way-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        Directory.Delete(_root, true);
    }

    private static readonly EnbQualityOfLifeOptions s_on = new(WaypointArrow: true, MapMarkers: true, MapSectorShading: true);

    /// <summary>The sample stands where the earlier client's does, before, to the right of and above the ship, wherever it looks; a waypoint of the player's own is shown instead of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSampleIsTodays() => With(s =>
    {
        // SdlApplication.PreviewWaypoint, which the tests are not built with: 10000 before the ship, 5800 to its right, 4000 above it.
        static EnbWaypoint Today(EnbPresentedShip ship)
        {
            var forward = Vector2.Normalize(new Vector2(ship.Forward.X, ship.Forward.Y));
            var offset = forward * 10000 + new Vector2(forward.Y, -forward.X) * 5800;
            return new(ship.Sector, "", ship.Position + new Vector3(offset, 4000), "Preview");
        }

        s.Play.Take(s_on);
        s.Book.SetActive(null);
        s.Frame();
        Assert.False(s.Arrow.IsOpen);
        s.Play.Waypoints.WantsSample = true;
        foreach (float heading in (float[])[0f, 1.2f, 3f, 5.5f])
        {
            Turn(s.Ship, new(1000 * heading, -500, 20), heading, .2f);
            s.Frame();
            s.Frame();
            var its = Today(s.Play.Waypoints.Ship!.Value);
            Assert.True(s.Arrow.IsOpen);
            Assert.Equal(its, s.Play.Waypoints.Target);
        }

        var his = new EnbWaypoint(1, "Earth", default, "His");
        s.Book.SetActive(his);
        Assert.Equal(his, s.Play.Waypoints.Target);
        s.Book.SetActive(null);
        s.Play.Take(s_on with { WaypointArrow = false });
        s.Frame();
        Assert.False(s.Arrow.IsOpen);
        s.Play.Take(s_on);
        s.Play.Waypoints.WantsSample = false;
        s.Frame();
        Assert.True(!s.Arrow.IsOpen && s.Play.Waypoints.Target is null);
    });

    private static bool Type(EnbSClient client, string line)
    {
        byte[] text = Encoding.Latin1.GetBytes(line + "\0");
        fixed (byte* p = text) return client.RunCommand34(p);
    }

    /// <summary>With the option "/way" is Next's and nothing of it is sent; without it the client goes on with the line as with any other.</summary>
    [Fact]
    public void WaySetsTheWaypointAndIsNotSent()
    {
        using var world = new NextOwnWorld();
        world.PutGalaxy(new([], [new(0, 100, "Sol", [], [], 0, 0)], [new(6, 10, 1, 100, "Earth", 6, []), new(6, 11, 2, 100, "Luna", 6, []), new(6, 12, 3, 100, "Luna Beta", 6, [])], []));
        var book = new EnbWaypointBook();
        var play = new EnbNextPlay(world.Client, book);
        world.Client.OwnCommands = play.Waypoints;
        Assert.False(play.Waypoints.Run("/way 1 2"u8));
        play.Take(s_on);
        Assert.True(play.Waypoints.ShowsMarkers && play.Waypoints.ShadesOutside && play.Waypoints.ShowsArrow);
        world.Sent.Clear();
        world.Client.Lines.Clear();
        Assert.True(Type(world.Client, "/WAY Luna, 1.5 -2 3 the wreck"));
        Assert.Equal(new EnbWaypoint(2, "Luna", new(1500, -2000, 3000), "the wreck"), book.Active);
        Assert.Equal(["19 Waypoint set: the wreck, Luna 1.5 -2 3."], world.Client.Lines);
        Assert.True(Type(world.Client, " /way"));
        Assert.StartsWith("19 Waypoint: the wreck, Luna 1.5 -2 3. Usage: /way [sector,] x y [z] [name]  -  /way", world.Client.Lines[^1]);
        Assert.True(Type(world.Client, "/way Lun 1 2"));
        Assert.Equal("19 \"Lun\" matches Luna, Luna Beta.", world.Client.Lines[^1]);
        Assert.True(Type(world.Client, "/way clear"));
        Assert.Null(book.Active);
        Assert.Empty(world.Sent);
        // Others begin with the same letters.
        Assert.False(play.Waypoints.Run("/wayne 1 2"u8) || play.Waypoints.Run("way 1 2"u8) || play.Waypoints.Run(""u8));
        play.Leave();
    }

    /// <summary>The file is Next's, with its names; what another client put into it stays; one that is held is written later.</summary>
    [Fact]
    public void TheMarkersAreInTodaysFile()
    {
        string path = Path.Combine(_root, "map-markers.json");
        // As SdlApplication.Waypoints writes it.
        var first = new EnbMapNote(Guid.NewGuid(), 11, "Luna", new(1, 2, 3), "Ore", "much");
        File.WriteAllText(path, JsonSerializer.Serialize(new { Notes = new[] { new { first.Id, first.Sector, first.SectorName, first.Position, first.Name, first.Note } }, Active = new EnbWaypoint(11, "Luna", new(1, 2, 3), "Ore", first.Id) }, new JsonSerializerOptions { IncludeFields = true, WriteIndented = true }));
        var log = new List<string>();
        NextMarkerFile one = new(_root, log.Add), two = new(_root, log.Add);
        Assert.Equal([first], one.Book.Notes);
        Assert.Equal(first.Id, one.Book.Active!.NoteId);
        Assert.Null(one.Book.Notes[0].Color); // what was written before there were colors
        var mine = one.Book.Add(11, "Luna", new(4, 5, 6), "Mine", "", "#55DDFF");
        var its = two.Book.Add(10, "Earth", new(7, 8, 9), "Its");
        Assert.Equal(new[] { first, mine, its }.OrderBy(n => n.Id), new NextMarkerFile(_root, log.Add).Book.Notes.OrderBy(n => n.Id));
        one.Book.Remove(mine.Id);
        one.Book.SetActive(null);
        var now = new NextMarkerFile(_root, log.Add).Book;
        Assert.Equal(new[] { first, its }.OrderBy(n => n.Id), now.Notes.OrderBy(n => n.Id));
        Assert.Null(now.Active);
        Assert.Empty(log);
        EnbMapNote late;
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            late = one.Book.Add(11, "Luna", new(0, 0, 0), "Late");
            Assert.Single(log);
        }

        Assert.DoesNotContain(late, new NextMarkerFile(_root, log.Add).Book.Notes);
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        object kept = typeof(NextMarkerFile).GetField("_file", Own)!.GetValue(one)!;
        kept.GetType().GetField("_next", Own)!.SetValue(kept, 0L);
        one.Step();
        Assert.Contains(late, new NextMarkerFile(_root, log.Add).Book.Notes);
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public float X = .9f, Y = .9f;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
    }

    private sealed class Places : IEnbOwnPlaces
    {
        public readonly Dictionary<string, EnbUiPoint> At = [];
        public EnbUiPoint? PlaceOf(string window) => At.TryGetValue(window, out var at) ? at : null;
        public EnbUiPoint? SizeOf(string window) => null;
        public void Moved(string window, EnbUiPoint at) => At[window] = at;
        public void Resized(string window, EnbUiPoint size) => Assert.Fail(window);
    }

    private sealed class Stage(EnbInstalledInterfaceRig rig, EnbSClient client, EnbNextPlay play, EnbOwnDesk desk, EnbOwnArrow arrow, Mouse mouse, Places places, EnbClientGameObject ship)
    {
        public readonly EnbInstalledInterfaceRig Rig = rig;
        public readonly EnbSClient Client = client;
        public readonly EnbNextPlay Play = play;
        public readonly EnbOwnDesk Desk = desk;
        public readonly EnbOwnArrow Arrow = arrow;
        public readonly Mouse Mouse = mouse;
        public readonly Places Places = places;
        public readonly EnbClientGameObject Ship = ship;
        public EnbWaypointBook Book => Play.Waypoints.Book;

        public void Frame()
        {
            EnbSClientSequenceTests.Run(Client, Rig, 1);
            Play.Step();
            EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
            EnbOwnInterface.Draw(null!);
            EnbWW3D.EndRender(false);
        }

        public bool Button(ushort key, bool down)
        {
            var e = new EnbInputEvent { Key = key, Flags = down ? (ushort)0 : (ushort)0x1000, X = Mouse.X, Y = Mouse.Y };
            return EnbOwnInterface.Take(in e);
        }
    }

    // The client in space with a ship that lies where it is put, as the host has it: what flies along is made by the feature's parts.
    private static void With(Action<Stage> body, int width = 1280, int height = 960)
    {
        using var around = new EnbSClientSequenceTests();
        EnbSClientSequenceTests.With(rig =>
        {
            var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
            client.IsLoading = false;
            client.SetMode(0);
            client.MainView1354!.OrbitalSector = 1;
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            var mouse = new Mouse();
            EnbInputHandlers.Mouse = mouse;
            Exception? fault = null;
            EnbOwnInterface.Failed = (_, e) => fault = e;
            var places = new Places();
            using (var desk = new EnbOwnDesk(rig.Assets.Dx8!) { Places = places })
            {
                var play = new EnbNextPlay(client);
                play.Take(s_on);
                var arrow = play.Waypoints.Show(desk);
                body(new(rig, client, play, desk, arrow, mouse, places, ship));
                play.Leave();
                Assert.False(arrow.IsOpen);
            }

            EnbOwnInterface.Failed = null;
            Assert.Null(fault);
            EnbSClientSequenceTests.End(client);
        }, width, height);
    }

    private static void Turn(EnbClientGameObject ship, Vector3 place, float heading, float tilt)
    {
        var data = new EnbConstantPositionalData { Position = place, Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -tilt) };
        EnbPositionState.Delete(ship.PositionState);
        ship.PositionState = EnbFixedPositionState.New(&data);
    }

    /// <summary>For the same waypoint and the same ship the arrow has the picture, the words, the colours and the places of the earlier client's, to less than a unit.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheArrowIsTodays()
    {
        With(s =>
        {
            var random = new Random(297);
            int arrived = 0, elsewhere = 0, pointing = 0;
            for (int i = 0; i < 60; i++)
            {
                var place = new Vector3(random.Next(-50000, 50000), random.Next(-50000, 50000), random.Next(-2000, 2000));      // higher the client does not let him
                float heading = random.NextSingle() * 6.28f, tilt = random.NextSingle() - .5f;
                Turn(s.Ship, place, heading, tilt);
                var options = s_on with { WaypointArrowSize = 50 + 10 * random.Next(16), WaypointArrowDistance = random.Next(3) != 0, WaypointArrowHeight = random.Next(2) == 0 };
                s.Play.Take(options);
                s.Book.SetActive(new(1, "Earth", i % 5 == 0 ? place + new Vector3(300, 200, 100) : new(random.Next(-90000, 90000), random.Next(-90000, 90000), random.Next(-20000, 20000)), i % 4 == 0 ? "" : (i % 4 == 1 ? "The wreck of a freighter that lies far out behind the last gate " : "Wreck ") + i));
                uint sector = s.Play.Routes.CurrentSector() ?? 0;
                s.Book.SetActive(s.Book.Active! with { Sector = i % 7 == 6 ? sector + 1 : sector });
                s.Frame();
                s.Frame();
                Assert.True(s.Arrow.IsOpen);
                var ship = s.Play.Waypoints.Ship!.Value;
                Assert.True((ship.Position - place).Length() < 1f, $"{i} {ship.Position} {place}");
                Assert.True((ship.Forward - new Vector3(MathF.Cos(heading) * MathF.Cos(tilt), MathF.Sin(heading) * MathF.Cos(tilt), MathF.Sin(tilt))).Length() < .001f, $"{i} {ship.Forward} {heading} {tilt}");
                var mine = s.Arrow.Elements.ToArray();
                NextFixed.Window(i.ToString(), s.Arrow);
                // The pictures: the arrow and the mark; they are the same objects.
                var pictures = mine.OfType<EnbInterfaceTextElement>().ToArray();
                Assert.True(pictures.Length is 0 or 2);
                foreach (var picture in pictures)
                {
                    NextFixed.Is(picture.Bounds);
                }
                var icons = mine.OfType<EnbOwnIcon>().ToArray();
                NextFixed.Is(icons.GroupBy(t => Math.Round(t.Clip!.Value.Y)).Count());

                NextFixed.Is(s.Arrow.Bounds);
                var bearing = EnbWaypointBearing.Of(s.Book.Active!, ship);
                if (bearing.Yaw is null) elsewhere++;
                else if (bearing.Arrived) arrived++;
                else pointing++;
            }
        });
    }

    /// <summary>It stands where the player drags it, a click alone does nothing, the right one ends the waypoint; it is there only with the option, a waypoint and a ship.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsDraggedAndEndsWithARightClick() => With(s =>
    {
        Turn(s.Ship, default, 0f, 0f);
        s.Frame();
        Assert.False(s.Arrow.IsOpen);
        uint sector = s.Play.Routes.CurrentSector() ?? 0;
        s.Book.SetActive(new(sector, "Earth", new(20000, 0, 0), "There"));
        s.Frame();
        s.Frame();
        Assert.True(s.Arrow.IsOpen);
        var first = s.Arrow.Center;
        Assert.Equal(new EnbUiPoint(.5, .2), first);
        Assert.False(s.Button(1, true));        // beside it
        s.Mouse.X = .5f;
        s.Mouse.Y = .2f;
        s.Frame();
        Assert.True(s.Button(1, true));
        s.Mouse.X += 1.5f / 1280;       // a hand is not so quiet
        s.Frame();
        s.Button(1, false);
        s.Frame();
        Assert.Equal(first, s.Arrow.Center);
        Assert.Empty(s.Places.At);
        s.Mouse.X = .5f;
        s.Frame();
        Assert.NotNull(s.Book.Active);
        Assert.True(s.Button(1, true));
        s.Mouse.X = .7f;
        s.Mouse.Y = .6f;
        s.Frame();
        s.Button(1, false);
        s.Frame();
        Assert.True(Math.Abs(s.Arrow.Center.X - .7) < .002 && Math.Abs(s.Arrow.Center.Y - .6) < .002, s.Arrow.Center.ToString());
        Assert.Equal(s.Arrow.Center, s.Places.At["WaypointArrow"]);
        // Another one begins where it was left.
        using (var again = new EnbOwnArrow(s.Desk, s.Play.Waypoints))
        {
            again.Open();
            s.Frame();
            Assert.Equal(s.Arrow.Center, again.Center);
            again.Close();
        }

        s.Client.IsLoading = true;
        s.Play.Step();
        Assert.False(s.Arrow.IsOpen);
        s.Client.IsLoading = false;
        s.Play.Step();
        Assert.True(s.Arrow.IsOpen);
        s.Play.Take(new());
        s.Play.Step();
        Assert.False(s.Arrow.IsOpen);
        s.Play.Take(s_on);
        s.Frame();
        s.Frame();
        Assert.True(s.Button(2, true));
        s.Button(2, false);
        Assert.Null(s.Book.Active);
        s.Frame();
        Assert.False(s.Arrow.IsOpen);
    });

    /// <summary>A frame in which nothing of it is another makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => With(s =>
    {
        Turn(s.Ship, default, 0f, 0f);
        s.Book.SetActive(new(s.Play.Routes.CurrentSector() ?? 0, "Earth", new(20000, 9000, 3000), "There"));
        for (int i = 0; i < 5; i++) s.Frame();
        EnbNext.RetailRender.Tests.EnbAllocations.None(200, () =>
        {
            s.Play.Waypoints.Step();
            EnbOwnInterface.Draw(null!);
        });
    });

    /// <summary>The whole ported client in its loop, with what the program puts into it: a session has what flies and walks along, "/way" is Next's, the marker is in the file, and the arrow stands over the ship; behind the end nothing is left of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InTheWholeClient()
    {
        string root = _root;
        EnbHostLoopTests.Alone(server =>
        {
            using var client = new EnbHostLoopTests.Client(root, server, choices: s_on with { StationFreeMovement = true, MissionTracker = true }, before: client =>
            {
                Directory.CreateDirectory(Path.Combine(client.Folder, "music"));
                File.WriteAllBytes(Path.Combine(client.Folder, "music", "mine.wav"), EnbWWAudioPlaylistTests.Tone(1, 44100));
                client.Host.Window.Change(static p => p with { MusicCombat = false, MusicRaces = 5 });
            });
            client.Login();
            Assert.Null(client.Own.Things);
            var session = client.Enter();
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var things = client.Own.Things!;
            var play = things.Play;
            Assert.True(session.OwnPilot == play.Autopilot && session.OwnWalk == play.Walk && play.Walk.FreeMovement && play.Waypoints.ShowsArrow);
            // The server of the tests tells of no sector: it is there, with his ship.
            session.IsLoading = false;
            session.MainView1354!.OrbitalSector = 1;
            if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
            Assert.True(Type(session, "/way 1 2 there"));
            Assert.Equal(new Vector3(1000, 2000, 0), new NextMarkerFile(client.Folder, static _ => { }).Book.Active!.Position);
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
            var arrow = play.Waypoints.Show(things.Desk);
            Assert.Equal(play.Waypoints.Ship is not null, arrow.IsOpen);
            Assert.NotNull(play.Waypoints.Ship);
            client.Host.Window.Change(p => p with { QualityOfLife = s_on with { WaypointArrow = false, MissionTracker = true } });
            Assert.True(client.Host.Turn());
            Assert.True(!arrow.IsOpen && !play.Walk.FreeMovement);
            var music = play.Music.Player;
            for (int i = 0; i < 2000 && music.OwnCount == 0; i++) Assert.True(client.Host.Turn());
            Assert.Equal((false, 5, 1), (music.CombatMusic, music.Races, music.OwnCount));
            Assert.Same(play.Music, session.Music132C!.Own);
            Assert.Contains(music.Library, t => t.Name == "Terran Wander 1, part 1");
            client.Own.Options.Keep(client.Own.Options.Kept with { Multibox = new(ShowDamageMeter: true, EnableDamageMeter: true) });
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            var meter = play.Damage.Show(things.Desk);
            Assert.True(meter.IsOpen && ReferenceEquals(session.HitListener, play.Damage.Combat));
            session.AvatarId = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(555u);
            if (session.LocalPlayer.Player == null) session.LocalPlayer.Initialize(session.PlayerObjectId);
            var missions = &((EnbLocalPlayerAuxData*)session.LocalPlayer.Player)->Missions;
            missions->Property.State = 1;
            NextOwnWorld.Set(&((EnbMissionAuxData*)missions->Begin[0])->ID, 500);
            NextOwnWorld.Set(&((EnbMissionAuxData*)missions->Begin[0])->Name, "One");
            play.Missions.Toggle(500);
            Assert.Equal([500], new NextTrackerFile(client.Folder, static _ => { }).Book.Of(555)!);
            for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
            var tracker = play.Missions.Show(things.Desk);
            Assert.True(tracker.IsOpen && ReferenceEquals(session.OwnMissions, play.Missions));
            play.Missions.Toggle(500);
            Assert.True(client.Host.Turn());
            Assert.False(tracker.IsOpen);
            Assert.Equal("{\"555\":[]}", string.Concat(File.ReadAllText(Path.Combine(client.Folder, "mission-tracker.json")).Where(static c => !char.IsWhiteSpace(c))));
            play.Missions.Toggle(500);
            Assert.True(client.Host.Turn());
            Assert.True(tracker.IsOpen);
            play.Catalogue.Begin();
            for (int i = 0; i < 10000 && !play.Catalogue.IsReady; i++) Assert.True(client.Host.Turn());
            Assert.True(play.Catalogue.Count > 1000 && play.Catalogue.Item(0) is not null);
            Assert.Empty(client.Told);
            client.Host.End();
            Assert.Equal(0, play.Catalogue.Count);
            Assert.True(!meter.IsOpen && !tracker.IsOpen && session.OwnMissions is null && session.HitListener is null);
            Assert.True(client.Own.Things is null && session.OwnWalk is null && session.OwnPilot is null);
        });
    }
}
