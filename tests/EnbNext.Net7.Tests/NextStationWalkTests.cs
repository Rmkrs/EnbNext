using System.Numerics;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>Walking by itself in a station, the map of a station, and free movement, on the ported client: through the frame of the client and through what flies along (EnbNextPlay), as the host has it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextStationWalkTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly Held _held = new();
    private readonly Cursor _cursor = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private sealed class Held : EnbKeyboardHandler
    {
        public readonly HashSet<int> Down = [];
        public override bool Query(int key, int withModifiers) => Down.Contains(key);
    }

    // A cursor that stands where it was put, on whole pixels.
    private sealed class Cursor : EnbMouseHandler
    {
        public float X = .5f, Y = .5f;
        public int Puts;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
        public override void SetPosition(float x, float y)
        {
            Puts++;
            (X, Y) = (MathF.Round(x * 1024f) / 1024f, MathF.Round(y * 768f) / 768f);
        }
    }

    // Where there is a place in every room, and who stands there.
    private static readonly (int Room, int Slot, int Kind)[] s_places = [(0, 0, 1), (0, 1, 7), (1, 0, 0), (1, 1, 1), (1, 2, 2), (1, 3, 3), (2, 0, 1), (3, 0, 4), (3, 1, 6)];
    private static readonly Who[] s_people = [.. Enumerable.Range(0, 42).Select(i => new Who(1 + i / 14, i % 14, i / 14 == 1 ? i % 9 : 8, 0, "Somebody " + i, "A" + i, "B"))];

    internal void Station(Action<Rig, Visitor, EnbNextPlay> body, int whose = 0, int[]? flags = null) => With((rig, client) =>
    {
        EnbInputHandlers.Keyboard = _held;
        EnbInputHandlers.Mouse = _cursor;
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        var play = new EnbNextPlay(client);
        Dock(client);
        TellAll(client, whose, flags ?? [], s_places, s_people);
        client.Countdown = 0;
        Step(rig, client, play, 1);
        body(rig, client, play);
        play.Leave();
        Assert.Null(client.OwnWalk);
    });

    private static readonly System.Reflection.MethodInfo s_stepCamera = typeof(EnbStationView).GetMethod("StepCamera", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    // A frame as the host makes it; what is worked out beside the game is ready before the next one.
    internal static void Step(Rig rig, Visitor client, EnbNextPlay play, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Run(client, rig, 1);
            s_stepCamera.Invoke(client.View, null);       // 0069C5E0 does it with the picture, which is not drawn here
            play.Step();
            foreach (var work in play.Walk.Work) Assert.True(work.Wait(60000), "what is worked out beside the game does not end");
        }
    }

    internal static void Go(Rig rig, Visitor client, EnbNextPlay play, int room)
    {
        if (room != 1 && client.View.Shown50 != 1) Go(rig, client, play, 1);
        client.View.ChangeRoom(room);
        Step(rig, client, play, 1);
        client.Room.Byte1FC = client.Room.Byte1FD = false;
        for (int i = 0; i < 400 && client.Room.PlayerCC!.Person04!.Way318.Count != 0; i++) Step(rig, client, play, 1);
        Assert.Equal(room, client.Room.RoomAC);
    }

    internal static Vector3 At(EnbClientAvatarObject person) => new(person.F330[3], person.F330[7], person.F330[11]);
    private static float Heading(EnbClientAvatarObject person) => MathF.Atan2(person.F330[4], person.F330[0]);

    /// <summary>The picture of a station, with the names on their places and the doors, for each kind of station.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMapIsTodays()
    {
        foreach (var (whose, flags) in new[] { (0, new int[5]), (1, [0, 0x0C, 0x80, 0]), (2, [0x40, 0x40, 0x0C, 0x0C]), (3, new int[5]) })
            Station((rig, client, play) =>
            {
                Assert.Null(play.Walk.Map);
                for (int i = 0; i < 8 && play.Walk.Map is null; i++) Step(rig, client, play, 1);
                var map = play.Walk.Map!;
                for (int r = 0; r < 4; r++)
                {
                    var a = map.Rooms.Single(x => x.Room.Room == r).Room;
                    byte[] cells = [.. Enumerable.Range(0, a.Navigation.Width * a.Navigation.Height).Select(i => (byte)((a.Navigation.Walkable(i % a.Navigation.Width, i / a.Navigation.Width) ? 1 : 0) | (a.Navigation.Obstructed(i % a.Navigation.Width, i / a.Navigation.Width) ? 2 : 0)))];
                    NextFixed.Is((whose, r, a.Navigation.Width, a.Navigation.Height, a.Navigation.Origin, cells), a.Marks.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => (m.Key, m.Name, m.Kind, m.At)), a.Doors.OrderBy(d => d.To).Select(d => (d.To, d.At, d.Out, d.Reach)));
                }

                NextFixed.Is(map.Floor, map.PixelSize, map.Min);
                int seen = map.Floor.MipLevels[0].Pixels.ToArray().Count(static p => p.A != 0);
                Assert.True(seen > map.Floor.Width * map.Floor.Height / 20, seen.ToString());
                NoStrayLines(map, $"station {whose}");
            }, whose, flags);
    }

    // Every line of the picture is the edge of a floor: each piece of it has a pixel with floor all around.
    private static void NoStrayLines(EnbStationMap map, string what)
    {
        int width = map.Floor.Width, height = map.Floor.Height;
        var pixels = map.Floor.MipLevels[0].Pixels.Span;
        var known = new bool[pixels.Length];
        for (int first = 0; first < known.Length; first++)
        {
            if (known[first] || pixels[first].A == 0) continue;
            var piece = new List<int> { first };
            known[first] = true;
            bool floor = false;
            for (int n = 0; n < piece.Count; n++)
            {
                int around = 0;
                for (int y = Math.Max(0, piece[n] / width - 1); y <= Math.Min(height - 1, piece[n] / width + 1); y++)
                    for (int x = Math.Max(0, piece[n] % width - 1); x <= Math.Min(width - 1, piece[n] % width + 1); x++)
                    {
                        int i = y * width + x;
                        if (pixels[i].A == 0) continue;
                        around++;
                        if (known[i]) continue;
                        known[i] = true;
                        piece.Add(i);
                    }
                floor |= around == 9;
            }

            Assert.True(floor, $"{what}: a line of {piece.Count} pixels at {first % width}, {first / width} of {width} x {height}");
        }
    }

    /// <summary>What the grid is made of is what holds him: the solid parts of the room as it is loaded, with its doors shut.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheShapeIsTheRoomThatHoldsHim()
    {
        for (int kind = 0; kind < 4; kind++)
        {
            int whose = kind;
            Station((rig, client, play) =>
            {
                for (int r = 0; r < 4; r++)
                {
                    if (r != 0) Go(rig, client, play, r);
                    var shape = EnbStationRoom.ReadShape(client.View, r)!;
                    var loaded = new List<(Vector3 A, Vector3 B, Vector3 C, bool Physical)>();
                    EnbStationRoom.Collect(client.Room.Mesh84.Model1C!, loaded);
                    static HashSet<(int, int, int, bool)> Keys(List<(Vector3 A, Vector3 B, Vector3 C, bool Physical)> all)
                        => [.. all.Select(t => (t.A + t.B + t.C) / 3f is var m ? ((int)MathF.Round(m.X * 10), (int)MathF.Round(m.Y * 10), (int)MathF.Round(m.Z * 10), t.Physical) : default)];
                    var (a, b) = (Keys(shape.Surfaces), Keys(loaded));
                    int missing = b.Count(k => !a.Contains(k)), more = a.Count(k => !b.Contains(k));
                    output.WriteLine($"{whose} {r}: {shape.Surfaces.Count} of the shape, {loaded.Count} of the room; {missing} missing, {more} more");
                    Assert.True(shape.Surfaces.Count > 50);
                    Assert.True(missing + more <= b.Count / 100, $"{whose} {r} {missing} {more}");
                }
            }, whose);
        }
    }

    /// <summary>From the main deck to a trader of the bazaar: through the door, round what stands there, and there he does what a click does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeWalksThroughTheDoorAndDoesWhatAClickDoes()
    {
        for (int kind = 0; kind < 4; kind++)
        {
            int whose = kind;
            Station((rig, client, play) =>
            {
                Go(rig, client, play, 1);
                client.Changes.Clear();
                Assert.True(play.Walk.WalkTo("npc/2/3", 2));
                bool ran = false, walked = false, fastAtTheEnd = false;
                int frames = Until(rig, client, play, () =>
                {
                    if (client.Room.PlayerCC?.Person04 is { F2F8: var does and not 0 } he && (does & 1) != 0) (ran, walked, fastAtTheEnd) = (ran || he.F2F4 != 0, walked || he.F2F4 == 0, he.F2F4 != 0);
                    return !play.Walk.IsWalking;
                }, 6000);
                output.WriteLine($"{whose}: {frames} frames, room {client.Room.RoomAC}, at {At(client.Room.PlayerCC!.Person04!)}, {client.Room.SpeakerC4}");
                Assert.Equal((2, 3), (client.Room.RoomAC, client.Room.SpeakerC4));
                Assert.Equal([(2, 1)], client.Changes);
                Assert.True(ran && walked && !fastAtTheEnd);
                Until(rig, client, play, () => !client.Room.Byte1FC, 200);       // the camera has come to them; the talk itself comes from the server
                Assert.Equal(0x20, client.Room.DoingD0 & 0x20);
                Assert.False(play.Walk.WalkTo("somebody", 1) || play.Walk.WalkTo("npc/2/x", 2) || play.Walk.WalkTo("npc/7/3", 7));
            }, whose);
        }
    }

    /// <summary>Two doors away, to a terminal, from the window "Local" as it is made; and to a room alone, where nothing is opened.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void FromTheListThroughTwoRoomsToATerminal() => Station((rig, client, play) =>
    {
        Go(rig, client, play, 2);
        using var desk = new EnbOwnDesk(rig.Assets.Dx8!);
        var local = new EnbOwnLocal(desk, client);
        client.Changes.Clear();
        local.Walk!(new EnbOwnStationThing { Kind = EnbStationRosterKind.Terminal, Id = 1, Room = 3 });
        Assert.True(play.Walk.IsWalking);
        Until(rig, client, play, () => !play.Walk.IsWalking, 9000);
        Assert.Equal((3, 1), (client.Room.RoomAC, client.Room.ChosenC0));
        Assert.Equal([(1, 2), (3, 1)], client.Changes);
        Until(rig, client, play, () => client.View.HasPanel, 200);
        client.View.CloseWindow();
        Until(rig, client, play, () => !client.Room.Byte1FC && !client.Room.Byte1FD && !client.View.HasPanel, 400);
        Assert.True(play.Walk.WalkTo("door/3/1", 3));
        Until(rig, client, play, () => !play.Walk.IsWalking, 6000);
        Step(rig, client, play, 60);
        Assert.Equal((1, -1, -1, false), (client.Room.RoomAC, client.Room.ChosenC0, client.Room.SpeakerC4, client.View.HasPanel));
        Assert.Equal(0, client.Room.PlayerCC!.Person04!.F2F8);
    });

    /// <summary>A step of the player ends it, a look does not; while he types it waits; a window ends it; another station does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayersOwnStepsEndIt() => Station((rig, client, play) =>
    {
        Go(rig, client, play, 1);
        var room = client.Room;
        var person = room.PlayerCC!.Person04!;
        void Begin()
        {
            Assert.True(play.Walk.WalkTo("room/2", 2));
            Step(rig, client, play, 20);
            Until(rig, client, play, () => (person.F2F8 & 1) != 0, 200);
            Assert.True(play.Walk.IsWalking);
        }

        foreach (int key in Enumerable.Range(0, 6))
        {
            Begin();
            (room.Key214, room.Key215, room.Key216, room.Key217, room.Byte1B3) = (key == 0, key == 1, key == 2, key == 3, key == 4);
            if (key == 5)
            {
                _held.Down.Add(2);
                room.Key21A = true;
            }

            Step(rig, client, play, 1);
            Assert.False(play.Walk.IsWalking);
            Assert.Equal(key switch { 0 or 4 => 1, 1 => 2, 2 => 4, 3 => 8, _ => 1 }, person.F2F8 & 0xF);
            _held.Down.Clear();
            room.StandStill();
        }

        Begin();
        room.Key218 = true;
        Step(rig, client, play, 5);
        Assert.True(play.Walk.IsWalking);
        room.Key218 = false;
        // He types: he stands so long, however long it is.
        for (int i = 0; i < 300; i++)
        {
            client.FrameTime += 16;
            Assert.True(play.Walk.Steer(room, person, false, true, true));
        }

        Assert.Equal((true, 0), (play.Walk.IsWalking, person.F2F8 & 0xF));
        // He was sent somewhere: the walk goes on behind it.
        room.Byte1FE = true;
        Step(rig, client, play, 200);
        Assert.Equal((true, 0), (play.Walk.IsWalking, person.F2F8));
        room.Byte1FE = false;
        Step(rig, client, play, 5);
        Assert.True((person.F2F8 & 1) != 0);
        // A click on something else.
        room.OnAction(EnbStationRoom.ActionTerminals + 1);
        Step(rig, client, play, 1);
        Assert.False(play.Walk.IsWalking);
        Until(rig, client, play, () => client.View.HasPanel, 200);
        client.View.CloseWindow();
        Until(rig, client, play, () => !client.Room.Byte1FC && !client.Room.Byte1FD && !client.View.HasPanel, 400);
        // Nobody has that place: he stays.
        Assert.True(play.Walk.WalkTo("player/77", 1));
        Until(rig, client, play, () => !play.Walk.IsWalking, 100);
        Begin();
        play.Walk.End();
        Assert.Equal(0, person.F2F8 & 0xF);
    });

    /// <summary>The way is shut by people: he goes as near as he can, waits there and gives up; when they go meanwhile he goes on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeWaitsWhereItIsShut() => Station((rig, client, play) =>
    {
        Go(rig, client, play, 1);
        var room = client.Room;
        var person = room.PlayerCC!.Person04!;
        var door = EnbNextStationWalk.BuildRoom(EnbStationRoom.ReadShape(client.View, 1)!)!.Doors.Single(d => d.To == 2);
        var crowd = room.People13C.Where(o => o?.Person04 is not null).Select(o => o!.Person04!).Take(5).ToArray();
        var places = crowd.Select(c => (c.F330[3], c.F330[7])).ToArray();
        void Shut(bool shut)
        {
            for (int i = 0; i < crowd.Length; i++)
            {
                var at = door.At - door.Out * 6 + new Vector2(door.Out.Y, -door.Out.X) * (i - 2) * 4;
                (crowd[i].F330[3], crowd[i].F330[7]) = shut ? (at.X, at.Y) : places[i];
            }
        }

        Shut(true);
        Step(rig, client, play, 2);
        Assert.True(play.Walk.WalkTo("room/2", 2));
        int frames = Until(rig, client, play, () => play.Walk.IsWalking && person.F2F8 == 0 && person.F308 == 0f && client.FrameTime > 0 && (new Vector2(person.F330[3], person.F330[7]) - door.At).Length() < 25f, 3000);
        output.WriteLine($"he stands behind {frames} frames, {(new Vector2(person.F330[3], person.F330[7]) - door.At).Length()} from the door");
        Step(rig, client, play, 100);
        Assert.Equal((true, 0), (play.Walk.IsWalking, person.F2F8));
        Shut(false);
        Until(rig, client, play, () => client.Room.RoomAC == 2, 3000);
        Go(rig, client, play, 3);       // not out of that door
        Go(rig, client, play, 1);
        room = client.Room;
        Shut(true);
        Assert.True(play.Walk.WalkTo("room/2", 2));
        Until(rig, client, play, () => !play.Walk.IsWalking, 3000);
        Assert.Equal(1, client.Room.RoomAC);
    });

    /// <summary>The option: the keys go where the camera looks, and the person turns there; in the first person he steps aside.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void FreeMovementIsTodays()
    {
        var random = new Random(297);
        int moved = 0;
        for (int round = 0; round < 12; round++)
        {
            bool third = round % 3 != 2;
            Station((rig, client, play) =>
            {
                play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: true, StationLookSpeed: 200, RouteWormholes: true));
                Assert.True(play.UsesWormholes && play.Walk.FreeMovement && play.Walk.LookSpeed == 2f);
                Go(rig, client, play, 1);
                var room = client.Room;
                var person = room.PlayerCC!.Person04!;
                person.F2F5 = (byte)(third ? 1 : 0);
                person.F30C = person.F310 = 0f;
                Vector2 wish = default;
                for (int i = 0; i < 160; i++)
                {
                    if (i % 20 == 0) wish = new(random.Next(3) - 1, random.Next(3) - 1);
                    (room.Key214, room.Key215, room.Key216, room.Key217) = (wish.Y > 0, wish.Y < 0, wish.X < 0, wish.X > 0);
                    var before = At(person);
                    Step(rig, client, play, 1);
                    if (client.Room != room || person.Way318.Count != 0) break;      // through a door
                    NextFixed.Is(Heading(person), person.F310);
                    Assert.Equal((wish == default ? 0 : wish is { X: 0f, Y: < 0f } ? 2 : 1), person.F2F8 & 0xF);
                    // Where the step goes, when no wall turned it.
                    if (wish == default || person.F360 * person.F360 + person.F364 * person.F364 < 1e-4f) continue;
                    float view = Heading(person) + (third ? person.F310 : 0f), course = (wish is { X: 0f, Y: < 0f } ? view : view + MathF.Atan2(-wish.X, wish.Y)) + (person.F308 < 0f ? MathF.PI : 0f);
                    float length = MathF.Sqrt(person.F360 * person.F360 + person.F364 * person.F364);
                    if (MathF.Abs(length - MathF.Abs(person.F308) * .016f) > 1e-4f) continue;
                    moved++;
                    Assert.True(MathF.Abs(MathF.IEEERemainder(MathF.Atan2(person.F364, person.F360) - course, MathF.Tau)) < .01f, $"{round} {i} {wish} goes {MathF.Atan2(person.F364, person.F360)} and not {course}");
                }
            });
        }

        Assert.True(moved > 300, moved.ToString());
    }

    /// <summary>The buttons of the mouse turn the view, the right one the person with it, both go ahead; the cursor stays where the button went down, and is not seen meanwhile. A walk goes on while the player looks round.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseTurnsTheView() => Station((rig, client, play) =>
    {
        play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: true));
        Go(rig, client, play, 1);
        var room = client.Room;
        var person = room.PlayerCC!.Person04!;
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        person.F2F5 = 1;
        float heading = Heading(person);
        // The left one, on the floor: only the view, by .006 a pixel.
        _held.Down.Add(1);
        room.FloorB8!.WasPressed = true;
        Step(rig, client, play, 1);
        Assert.True(mouse.Hidden24);
        _cursor.X += 100f / 1024f;
        _cursor.Y -= 50f / 768f;
        Step(rig, client, play, 1);
        Assert.Equal((.5f, .5f), (_cursor.X, _cursor.Y));
        float first = person.F310;
        Assert.InRange(first, -.3f, -.1f);         // not at once
        Step(rig, client, play, 60);
        Assert.Equal(-.6f, person.F310, .001f);
        Assert.Equal(-.2f, person.F30C, .001f);
        Assert.Equal(heading, Heading(person), .001f);
        // Both: he goes ahead, and looks where the view does.
        _held.Down.Add(2);
        room.Key21A = true;
        Step(rig, client, play, 1);
        Assert.Equal((1, 0f), (person.F2F8 & 0xF, person.F310));
        Assert.Equal(0f, MathF.IEEERemainder(Heading(person) - (heading - .6f), MathF.Tau), .001f);
        _held.Down.Remove(1);
        Step(rig, client, play, 1);
        Assert.Equal(0, person.F2F8 & 0xF);
        _held.Down.Clear();
        Step(rig, client, play, 2);
        Assert.False(mouse.Hidden24);
        int puts = _cursor.Puts;
        _cursor.X = .7f;
        Step(rig, client, play, 2);
        Assert.Equal((puts, .7f), (_cursor.Puts, _cursor.X));
        // "Move Forward Toggle".
        Assert.True(room.OnAction(0x1D));
        Step(rig, client, play, 3);
        Assert.Equal(1, person.F2F8 & 0xF);
        room.Key215 = true;
        Step(rig, client, play, 1);
        room.Key215 = false;
        Step(rig, client, play, 1);
        Assert.Equal(2, person.F2F8 & 0xF);
        Assert.True(room.OnAction(0x1D));
        Step(rig, client, play, 1);
        Assert.Equal(0, person.F2F8 & 0xF);
        // A walk goes on under a look.
        Assert.True(play.Walk.WalkTo("room/2", 2));
        _held.Down.Add(1);
        room.FloorB8.WasPressed = true;
        Step(rig, client, play, 30);
        Assert.True(play.Walk.IsWalking && mouse.Hidden24 && (person.F2F8 & 1) != 0);
        room.Key216 = true;
        Step(rig, client, play, 1);
        Assert.False(play.Walk.IsWalking);
        // A window takes the mouse back.
        room.Byte1FE = true;
        Step(rig, client, play, 1);
        Assert.False(mouse.Hidden24);
        room.Byte1FE = false;
        // With Ctrl the edges of the screen turn the view.
        room.StandStill();
        _held.Down.Clear();
        _held.Down.Add(0x11);
        (_cursor.X, _cursor.Y) = (.999f, .5f);
        float yaw = person.F310;
        Step(rig, client, play, 10);
        Assert.True(person.F310 < yaw - .1f, $"{yaw} {person.F310}");
        // The station is left with the button down.
        _held.Down.Clear();
        _held.Down.Add(1);
        room.FloorB8.WasPressed = true;
        Step(rig, client, play, 1);
        Assert.True(mouse.Hidden24);
        client.View.LeaveStation();
        Step(rig, client, play, 2);
        Assert.False(client.IsInAvatarPresentation && client.View.Shown60 is not null);
        Assert.False(mouse.Hidden24);
    });

    /// <summary>The cursor is away as long as a button turns the view, in whatever order the two go down and up, also while he walks with the keys: a door, a person and a terminal that come under its place do not show it again, and say nothing. Before and behind it they do as always.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCursorStaysAwayWhileTheMouseTurnsTheView() => Station((rig, client, play) =>
    {
        play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: true));
        Go(rig, client, play, 1);
        var room = client.Room;
        var person = room.PlayerCC!.Person04!;
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        person.F2F5 = 1;
        EnbUiButtonGadget[] near = [room.Doors118.First(d => d is not null)!, room.People13C.First(p => p?.Person04 is not null)!.Gadget14!, room.TerminalsF8.First(t => t is not null)!];
        foreach (var gadget in near)
        {
            // He stands beside it, and it comes under the mouse in each frame.
            void Frame(bool there = true)
            {
                var what = gadget == near[1] ? room.People13C.First(p => p?.Person04 is not null)!.Person04! : gadget.Object30!;
                what.ValidateTransform();
                person.SetPosition(new(what.Transform.M14, what.Transform.M24, what.Transform.M34));
                foreach (var one in near) one.Flags2C &= ~0x14u;
                if (there) gadget.Flags2C |= 0x14;
                room.Steer();
                room.StepNearnessNow();
            }

            void Left(bool down)
            {
                if (down) _held.Down.Add(1);
                else _held.Down.Remove(1);
                if (down) room.FloorB8!.WasPressed = true;
            }

            void Right(bool down)
            {
                if (down) _held.Down.Add(2);
                else _held.Down.Remove(2);
                room.Key21A = down;
            }

            int which = Array.IndexOf(near, gadget);
            void Away(string when)
            {
                foreach (bool there in new[] { true, false, true })
                {
                    Frame(there);
                    Assert.True(mouse.Hidden24 && mouse.Sprite04 is null, $"{which}: {when}");
                    Assert.True(client.View.MouseText1B8!.IsHidden(), $"{which}: {when}, its text");
                }
            }

            void There(int picture)
            {
                Frame();
                Frame();
                Assert.Equal((which, false, picture), (which, mouse.Hidden24, mouse.Picture0C));
                Assert.NotNull(mouse.Sprite04);
            }

            int shown = gadget == near[0] ? 7 : gadget == near[1] ? 5 : 6;
            There(shown);
            Left(true);
            Away("the left one");
            room.Key214 = true;
            Away("the left one, ahead");
            room.Key214 = false;
            room.Key216 = true;
            Away("the left one, aside");
            room.Key216 = false;
            Right(true);
            Away("the right one too");
            Left(false);
            Away("the right one alone");
            Left(true);
            Away("the left one again");
            Right(false);
            Away("the left one alone");
            Left(false);
            There(shown);
            Right(true);
            Away("the right one");
            Right(false);
            There(shown);
        }
    });

    /// <summary>W, A, S and D walk and step aside while the option and the one above it are on, whatever else has the letter; the player's own keys go on beside them. Without it the letters are the player's keys.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TheLettersWalk(bool free, bool letters) => Station((rig, client, play) =>
    {
        play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: free, StationLetterKeys: letters));
        Go(rig, client, play, 1);
        var room = client.Room;
        var person = room.PlayerCC!.Person04!;
        person.F2F5 = 1;
        void Key(int key, bool down, int held = 0)
        {
            var e = new EnbInputEvent { Key = (ushort)key, Flags = (ushort)(held | (down ? 0 : 0x1000)) };
            client.HandleEvent(ref e);
        }

        // The way he goes against where the camera looks: ahead is 0, to the left a quarter turn; null: he stands.
        int? Goes()
        {
            Step(rig, client, play, 1);
            if ((person.F2F8 & 0xF) == 0) return null;
            var from = (person.F330[3], person.F330[7]);
            Step(rig, client, play, 40);
            (person.F330[3], person.F330[7]) = from; // no wall and no door comes into it
            return (int)MathF.Round(MathF.IEEERemainder(person.F310, MathF.Tau) * -180f / MathF.PI) + ((person.F2F8 & 2) != 0 ? 180 : 0);
        }

        bool on = free && letters;
        Assert.Null(Goes());
        foreach (var (key, course) in new[] { ('W', 0), ('S', 180), ('A', 90), ('D', -90) })
        {
            person.F310 = 0f;
            Key(key, true);
            Assert.Equal(key == 'A' && !on, room.Key214);       // "Begin moving forward", as the installed keys have it
            int? goes = Goes();
            Assert.True(goes == (on ? course : key == 'A' ? 0 : null), $"{key}: {goes}");
            Key(key, false);
            Assert.False(room.Key214);
            Assert.Null(Goes());
        }

        if (!on) return;
        // Two of them at once, and one beside a key of the player's.
        person.F310 = 0f;
        Key('W', true);
        Key('D', true);
        Assert.Equal(-45, Goes());
        Key('W', false);
        Key(0x25, true);     // the arrow to the left
        Assert.True(room.Key216);
        Assert.Null(Goes());
        Key('D', false);
        person.F310 = 0f;
        Assert.Equal(90, Goes());
        Key(0x25, false);
        Key('Z', true);
        person.F310 = 0f;
        Assert.Equal(180, Goes());
        Key('Z', false);

        // With Shift, Ctrl or Alt they are not meant; who lets that go first, or takes it later, is not left walking.
        foreach (int held in new[] { 0x100, 0x200, 0x400 })
        {
            Key('W', true, held);
            Assert.Null(Goes());
            Key('W', true);
            Assert.NotNull(Goes());
            Key('W', false, held);
            Assert.Null(Goes());
        }

        // Nobody walks while he types or while a window is open, and nobody goes on walking behind it by himself.
        Key('W', true);
        room.Byte1FE = true;
        Step(rig, client, play, 1);
        room.Byte1FE = false;
        Assert.Null(Goes());
        room.Byte1FD = true;
        Key('W', true);
        room.Byte1FD = false;
        Assert.Null(Goes());

        // Through a door he goes on with what he holds, until he lets it go.
        int next = Enumerable.Range(2, 2).First(i => room.FindWayTo(i) is not null);
        var way = room.FindWayTo(next)!.Value;
        Key('W', true);
        (person.F330[3], person.F330[7]) = (way.X, way.Y);
        for (int i = 0; i < 400 && (client.Room == room || client.Room.PlayerCC!.Person04!.Way318.Count != 0); i++) Step(rig, client, play, 1);
        room = client.Room;
        person = room.PlayerCC!.Person04!;
        Assert.Equal(next, room.RoomAC);
        Step(rig, client, play, 1);
        Assert.Equal(1, person.F2F8 & 0xF);
        Key('W', false);
        Assert.Null(Goes());

        // The option goes off while one is held.
        Key('W', true);
        Assert.NotNull(Goes());
        play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: true, StationLetterKeys: false));
        Assert.Null(Goes());
        play.Take(new EnbQualityOfLifeOptions(StationFreeMovement: true));
        Assert.Null(Goes());
    });

    /// <summary>A left button that goes down on the floor of the room comes to it through the input of the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFloorHearsTheButton() => Station((rig, client, play) =>
    {
        Go(rig, client, play, 1);
        var floor = client.Room.FloorB8!;
        var e = new EnbInputEvent { Key = 1, X = .5f, Y = .5f };
        floor.OnEvent(ref e, .5f, .5f, 4);
        Assert.False(floor.WasPressed);
        Assert.True(floor.HandleInput(ref e, .5f, .5f, 1));
        Assert.True(floor.WasPressed);
    });

    /// <summary>Who stands, and who walks between two plans, makes no managed bytes; the map is made once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => Station((rig, client, play) =>
    {
        Go(rig, client, play, 1);
        client.Quiet = true;
        for (int i = 0; i < 12; i++)
        {
            _ = play.Walk.Map;
            Step(rig, client, play, 1);
        }

        Assert.NotNull(play.Walk.Map);
        Assert.Same(play.Walk.Map, play.Walk.Map);
        var self = play.Walk.Self!.Value;
        Assert.Equal((1u, new Vector2(client.Room.PlayerCC!.Person04!.F330[3], client.Room.PlayerCC.Person04.F330[7])), self);
        EnbAllocations.None(200, () =>
        {
            play.Walk.Step();
            _ = play.Walk.Map;
        });
        var room = client.Room;
        play.Walk.FreeMovement = true;
        EnbAllocations.None(200, room.Steer);
        // The server tells anew what there is, with a room less.
        var before = play.Walk.Map!;
        Assert.Equal(4, before.Rooms.Length);
        TellAll(client, 0, [], s_places, s_people, 3);
        for (int i = 0; i < 8; i++) Step(rig, client, play, 1);
        Assert.Equal([0u, 1u, 2u], play.Walk.Map!.Rooms.Select(r => r.Room.Room).Order());
        client.View.LeaveStation();
        Step(rig, client, play, 2);
        Assert.Null(play.Walk.Self);
    });

    private int Until(Rig rig, Visitor client, EnbNextPlay play, Func<bool> done, int most)
    {
        for (int i = 0; i < most; i++)
        {
            if (done()) return i;
            Step(rig, client, play, 1);
        }

        var person = client.Room.PlayerCC!.Person04!;
        Assert.Fail($"not in {most} frames: room {client.Room.RoomAC}, at {At(person)} heading {Heading(person)}, does {person.F2F8}, walks {play.Walk.IsWalking}");
        return most;
    }
}
