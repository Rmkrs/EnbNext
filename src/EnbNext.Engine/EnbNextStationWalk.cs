using System.Globalization;
using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public partial class EnbSClient
{
    /// <summary>Not in the original client: who walks for the player in a station, and how he walks himself; <see cref="EnbNextPlay"/> gives it.</summary>
    public EnbNextStationWalk? OwnWalk { get; set; }
}

/// <summary>Not in the original client: the person walks by himself to somebody, to a terminal or into another room, round what stands in the way and through the doors, and does there what a click does; the player's own steps end it. With the option "free movement" the keys go where the camera looks and the mouse turns it. The room
/// asks in each of its frames (<see cref="EnbStationRoom.Steer"/>); the steps themselves are the client's own (<see cref="EnbClientAvatarObject"/>), against the same walls. So it was in the client before.</summary>
public sealed unsafe class EnbNextStationWalk(EnbSClient client)
{
    private const uint Stall = 2500, PlanAgain = 1200;

    // Where to: who or what, in which room.
    private EnbStationRosterKind _kind;
    private uint _id;
    private int _to = -1;
    private EnbStationView? _in;

    // The way through the room he is in.
    private int _leg = -1, _step;
    private Vector2[]? _path;
    private bool _walks, _partial;
    private uint _plannedAt, _movedAt, _waits;
    private bool _waiting;
    private Vector3 _plannedGoal, _movedFrom;

    /// <summary>He is on his way for the player.</summary>
    public bool IsWalking => _to >= 0;

    // ---- where to

    /// <summary>To somebody or something in the station, as "Local" and the station map name it: "npc/room/slot", "terminal/room/slot", "player/id"; "room/number" or "door/room/to" into another room. The room is counted as <see cref="EnbStationView.Shown50"/> does. False: he does not go.</summary>
    internal bool WalkTo(string key, int room)
    {
        int slash = key.LastIndexOf('/');
        if (slash < 0 || !uint.TryParse(key.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out uint id)) return false;
        var kind = key[..key.IndexOf('/')] switch { "player" => EnbStationRosterKind.Player, "npc" => EnbStationRosterKind.Character, "terminal" => EnbStationRosterKind.Terminal, "room" or "door" => EnbStationRosterKind.Door, _ => default };
        return kind != default && WalkTo(kind, id, kind == EnbStationRosterKind.Door ? (int)id : room);
    }

    internal bool WalkTo(EnbOwnStationThing thing) => WalkTo(thing.Kind, thing.Id, thing.Room);

    internal bool WalkTo(EnbStationRosterKind kind, uint id, int room)
    {
        if ((uint)room >= EnbStationView.Rooms || client.CockpitView135C is not EnbStationView { Shown60: EnbStationRoom } view) return false;
        Know(view);
        (_kind, _id, _to, _in, _leg, _path, _waiting) = (kind, id, room, view, -1, null, false);
        return true;
    }

    /// <summary>He stands, and goes nowhere.</summary>
    public void End()
    {
        _to = -1;
        _path = null;
        _in = null;
        Stand();
    }

    private void Stand()
    {
        if (!_walks) return;
        _walks = false;
        if ((client.CockpitView135C as EnbStationView)?.Shown60 is not EnbStationRoom { PlayerCC.Person04: { } person }) return;
        person.StopWalking();
        person.StopTurning();
    }

    /// <summary>Once a frame, behind the client's own: a station that was left is forgotten, and what of the map is ready is taken.</summary>
    public void Step()
    {
        var view = client.CockpitView135C as EnbStationView;
        if (_to >= 0 && _in != view) End();
        if (view is null) (Spawn, _ownAt, _follows) = (null, null, false);
        if (view?.Shown60 is null) LetMouse();      // no room asks any more
        if (view is null || !client.IsInAvatarPresentation)
        {
            if (_known is not null) Forget();
        }
        else if (_wantsMap) StepMap(view);
    }

    // ---- behind the leader

    private const uint OwnSteps = 2000;
    private const float Far = 40f;
    private uint? _ownAt;
    private bool _follows;

    /// <summary>The leader of the player's own clients, while this one walks behind him: in which station and room he stands, where, and whether he runs. Null: nobody is followed.</summary>
    public (uint Station, int Room, Vector3 Place, bool Runs)? Leader { get; set; }

    /// <summary>So near behind him he stands still.</summary>
    public float FollowDistance { get; set; } = 15f;

    /// <summary>He is behind the leader right now, on his way.</summary>
    public bool IsFollowing => _follows;

    /// <summary>Where he stands, for those that follow him; null: he is not in a room yet, or on his way out.</summary>
    public (uint Station, int Room, Vector3 Place, bool Runs)? Place => client.IsInAvatarPresentation && client.CockpitView135C is EnbStationView { Shown60: EnbStationRoom { Byte200: false, Byte21C: false, PlayerCC.Person04: { } person } room }
        ? ((uint)client.StationId1324, room.RoomAC, new(person.F330[3], person.F330[7], person.F330[11]), person.F2F4 != 0) : null;

    /// <summary>Which of the places for those who arrive (0 to the last one) he gets in this station; null: by lot, as in retail.</summary>
    public Func<uint, int, int?>? SharedSpawn { get; set; }

    /// <summary>The one he got, of how many, and in which station.</summary>
    public (uint Station, int Index, int Last)? Spawn { get; private set; }

    internal int PickSpawn(int last)
    {
        uint station = (uint)client.StationId1324;
        int index = SharedSpawn?.Invoke(station, last) is { } shared && (uint)shared <= (uint)last ? shared : EnbGameRandom.Bdbb84.Pick(0, last);
        Spawn = (station, index, last);
        return index;
    }

    // Straight at the leader, or at the way into the next room: he comes where the leader has gone. True: this has told him how. The player's own steps come first, and for two seconds behind them.
    private bool Follow(EnbStationRoom room, EnbClientAvatarObject person, bool types)
    {
        if (Leader is { } leader && leader.Station == (uint)client.StationId1324 && !(_ownAt is { } own && client.FrameTime - own < OwnSteps))
        {
            if (types)
            {
                StopFollowing();
                return true;
            }

            int here = room.RoomAC;
            var at = new Vector3(person.F330[3], person.F330[7], person.F330[11]);
            (Vector3 Place, float Stop)? goal = leader.Room == here ? (leader.Place, FollowDistance) : NextRoom(room.ViewB0, here, leader.Room) is var next and >= 0 && room.FindWayTo(next) is { } way ? (way, 0f) : null;
            if (goal is { } there && Head(person, at, HeadingOf(person), there.Place, there.Stop, leader.Runs || Vector2.Distance(new(at.X, at.Y), new(there.Place.X, there.Place.Y)) > Far)) return _follows = true;
        }

        StopFollowing();
        return false;
    }

    private void StopFollowing()
    {
        if (!_follows) return;
        _follows = false;
        Stand();
    }

    // ---- the frame of a room

    /// <summary>Something else has him: a door, his beam, the camera; or a window, or he leaves: then his walk is over.</summary>
    internal void Hold(EnbStationRoom room)
    {
        LetMouse();
        (_yaw, _pitch, _course) = (0f, 0f, null);
        StopFollowing();
        if (_to < 0) return;
        if (room.ViewB0.HasPanel || room.Signs1F8 is { Open7C: true } || room.Byte201 || room.ChosenC0 >= 0 || room.SpeakerC4 >= 0) End();
        else Rest();
    }

    // He waits; that he does not come on meanwhile is no reason to give up.
    private void Rest()
    {
        Stand();
        _movedAt = client.FrameTime;
    }

    /// <summary>He may walk. True: this has told him how; else the player's keys and his mouse do, as in retail.</summary>
    internal bool Steer(EnbStationRoom room, EnbClientAvatarObject person, bool aside, bool runs, bool types)
    {
        _course = null;
        if (FreeMovement)
        {
            var wish = SteerFree(room, person, aside);
            if (wish != default) (_to, _ownAt, _follows) = (-1, client.FrameTime, false);
            if (wish == default && _to >= 0) Walk(room, person, types);
            else if (wish != default || !Follow(room, person, types)) Go(room, person, wish, runs);
            _walks = _walks && (_to >= 0 || _follows);
            return true;
        }

        LetMouse();
        _letters = 0;
        bool his = room.Key214 || room.Key215 || room.Key216 && !aside || room.Key217 && !aside || room.Key21A || room.Byte1B3;
        if (his) _ownAt = client.FrameTime;
        if (_to < 0 && !(his && _follows)) return Follow(room, person, types);
        if (his)
        {
            (_to, _follows) = (-1, false);
            _walks = false;
            person.StopTurning();       // the mouse in the middle of the screen would leave his turn as it is
            return false;
        }

        Walk(room, person, types);
        return true;
    }

    private void Walk(EnbStationRoom room, EnbClientAvatarObject person, bool types)
    {
        if (types)
        {
            Rest();
            return;
        }

        uint now = client.FrameTime;
        int here = room.RoomAC;
        var at = new Vector3(person.F330[3], person.F330[7], person.F330[11]);
        if (_leg != here) (_leg, _path, _movedAt, _movedFrom, _waiting) = (here, null, now, at, false);
        Vector3 goal;
        float arrive;
        if (_to == here)
        {
            if (FindGoal(room) is not { } found)
            {
                End();
                return;
            }

            if (found.InReach)
            {
                int action = _kind == EnbStationRosterKind.Player ? -1 : (int)_id + (_kind == EnbStationRosterKind.Terminal ? EnbStationRoom.ActionTerminals : EnbStationRoom.ActionPeople);
                End();
                if (action >= 0) room.OnAction(action);
                return;
            }

            // Within the reach of a click, with a little to spare.
            (goal, arrive) = (found.Place, _kind == EnbStationRosterKind.Terminal ? 9f : 10f);
        }
        else if (NextRoom(room.ViewB0, here, _to) is var next and >= 0 && room.FindWayTo(next) is { } way) (goal, arrive) = (way, 3f);
        else
        {
            End();
            return;
        }

        if (GridOf(room.ViewB0, here, out bool reads) is not { } grid && reads)
        {
            Rest();
            return;
        }

        // Something in the way that the plan does not know of.
        if (Vector3.Distance(at, _movedFrom) > 1f) (_movedFrom, _movedAt) = (at, now);
        else if (_walks && now - _movedAt > Stall)
        {
            End();
            return;
        }

        var place = new Vector2(at.X, at.Y);
        if (_grid is { } known && (_path is null || now - _plannedAt > PlanAgain || Vector3.Distance(goal, _plannedGoal) > 2f)) Plan(room, known, place, goal, arrive, now);
        // A few steps ahead on the way; at its end, or without one, straight to the goal.
        var aim = goal;
        float ahead = new Vector2(goal.X - at.X, goal.Y - at.Y).Length();
        if (_path is { Length: > 0 } path && (path.Length > 1 || _partial))
        {
            int nearest = _step;
            float best = float.MaxValue;
            for (int i = _step; i < Math.Min(path.Length, _step + 12); i++)
            {
                float d = Vector2.DistanceSquared(path[i], place);
                if (d < best) (best, nearest) = (d, i);
            }

            _step = nearest;
            if (nearest < path.Length - 1)
            {
                var look = path[Math.Min(nearest + 4, path.Length - 1)];
                aim = new(look.X, look.Y, at.Z);
            }
            else if (_partial)
            {
                // It does not lead all the way: he waits at its end, for people move on.
                Stand();
                if (!_waiting) (_waiting, _waits) = (true, now);
                else if (now - _waits > 2 * Stall) End();
                return;
            }

            ahead = (path.Length - 1 - nearest) * EnbStationNavigation.Cell;
        }

        float heading = HeadingOf(person);
        // Fast where it is open, slowly round a corner and at the end.
        if (!Head(person, at, heading, aim, 0f, ahead > 15f && MathF.Abs(MathF.IEEERemainder(MathF.Atan2(aim.Y - at.Y, aim.X - at.X) - heading, MathF.Tau)) < .35f)) End();
    }

    private static float HeadingOf(EnbClientAvatarObject person) => MathF.Atan2(person.F330[4], person.F330[0]);

    /// <summary>One frame towards a place; false: he is as near as that.</summary>
    internal bool Head(EnbClientAvatarObject person, Vector3 at, float heading, Vector3 aim, float stop, bool runs)
    {
        float x = aim.X - at.X, y = aim.Y - at.Y;
        if (MathF.Sqrt(x * x + y * y) <= stop) return false;
        _walks = true;
        person.SetRuns(runs);
        person.StopLookingAside();
        person.StopLooking();
        float angle = MathF.IEEERemainder(MathF.Atan2(y, x) - heading, MathF.Tau);
        if (angle > 0f) person.TurnLeft(MathF.Min(angle, 1f));
        else if (angle < 0f) person.TurnRight(MathF.Min(-angle, 1f));
        else person.StopTurning();
        if (MathF.Abs(angle) < .8f) person.WalkForward((person.F2F8 & 2) == 0);
        else person.StopWalking();
        return true;
    }

    private (Vector3 Place, bool InReach)? FindGoal(EnbStationRoom room)
    {
        EnbRenderObjClass? what = null;
        switch (_kind)
        {
            case EnbStationRosterKind.Player:
                if (room.OthersD4.TryGetValue(_id, out var other)) what = other.Person04;
                break;
            case EnbStationRosterKind.Character or EnbStationRosterKind.Vendor when _id < EnbStationRoom.MaxPeople && room.People13C[_id] is { } occupant:
                what = (EnbRenderObjClass?)(occupant.Person04 ?? occupant.Ambient08) ?? occupant.Gadget14?.Object30;
                break;
            case EnbStationRosterKind.Terminal when _id < EnbStationRoom.MaxPlaces: what = room.Terminals108[_id]; break;
        }

        if (what is null) return null;
        what.ValidateTransform();
        return (new(what.Transform.M14, what.Transform.M24, what.Transform.M34), room.IsInReach(what, _kind == EnbStationRosterKind.Terminal));
    }

    /// <summary>The first room on the shortest way through the doors; -1: there is none.</summary>
    internal static int NextRoom(EnbStationView view, int from, int to)
    {
        if (from == to || (uint)from >= EnbStationView.Rooms) return -1;
        // For each room that was found the first one on the way to it.
        Span<int> first = stackalloc int[EnbStationView.Rooms], queue = stackalloc int[EnbStationView.Rooms];
        first.Fill(-1);
        int count = 0;
        queue[count++] = from;
        for (int i = 0; i < count; i++)
            for (int door = 0; door < EnbStationRoom.MaxPlaces; door++)
            {
                int next = EnbStationRoom.RoomBehind(view, queue[i], door);
                if (next < 0 || next == from || first[next] >= 0) continue;
                first[next] = i == 0 ? next : first[queue[i]];
                if (next == to) return first[next];
                queue[count++] = next;
            }

        return -1;
    }

    private void Plan(EnbStationRoom room, EnbStationNavigation grid, Vector2 place, Vector3 goal, float arrive, uint now)
    {
        Span<Vector2> people = stackalloc Vector2[32];
        int count = 0;
        foreach (var pair in room.OthersD4) Add(people, ref count, pair.Value.Person04);
        int own = count;        // those who belong to the room let him no nearer than five (00641C00)
        foreach (var occupant in room.People13C) Add(people, ref count, occupant?.Person04 ?? occupant?.Ambient08);
        var around = people[..count];
        bool waited = _partial && _path is not null;
        var to = new Vector2(goal.X, goal.Y);
        _path = grid.FindPath(place, to, arrive, around, wideFrom: own);
        // The place behind a door may lie off the floor: then to the middle of the door.
        if (_path is null && _to != room.RoomAC && _shown is { } shown && NextRoom(room.ViewB0, room.RoomAC, _to) is var next)
            foreach (var door in shown.Doors)
                if (door.To == next && door.Out != default) _path = grid.FindPath(place, door.At + door.Out * 2, 2f, around, wideFrom: own);
        // Somebody stands in it: as near as it goes, never straight at a wall.
        _path ??= grid.FindPath(place, to, arrive, around, closest: true, wideFrom: own);
        // He stands where it ended before, and there is nothing nearer still.
        if (_path is null && waited) _path = [place];
        _partial = _path is not null && Vector2.Distance(_path[^1], to) > arrive;
        if (!_partial) _waiting = false;
        (_step, _plannedAt, _plannedGoal) = (0, now, goal);

        static void Add(Span<Vector2> people, ref int count, EnbClientAvatarObject? who)
        {
            if (who is null || count == people.Length) return;
            who.ValidateTransform();
            people[count++] = new(who.Transform.M14, who.Transform.M24);
        }
    }

    // ---- the rooms as they are walked in, and the map

    private readonly Task<EnbStationMapRoom?>?[] _rooms = new Task<EnbStationMapRoom?>?[EnbStationView.Rooms];
    private EnbStationView? _known;
    private int _told;
    private EnbStationMapRoom? _shown;
    private EnbStationNavigation? _grid;
    private bool _wantsMap;
    private int _composed;
    private Task<EnbStationMap?>? _compose;

    /// <summary>The whole station as one picture; null while it is drawn. Who asks has it made: a room a frame is read, the rest is worked out beside the game.</summary>
    internal EnbStationMap? Map
    {
        get
        {
            _wantsMap = true;
            return _compose is { IsCompletedSuccessfully: true } made ? made.Result : null;
        }
    }

    /// <summary>The room he is in and where he stands; null: he does not stand in one.</summary>
    internal (uint Room, Vector2 At)? Self => client.IsInAvatarPresentation && client.CockpitView135C is EnbStationView { Shown60: EnbStationRoom { Byte200: false, Byte21C: false, PlayerCC.Person04: { } person } room } ? ((uint)room.RoomAC, new(person.F330[3], person.F330[7])) : null;

    /// <summary>Which way he looks there, in the room's own directions: 0 along its x, a quarter turn further along its y.</summary>
    internal float? Heading => Self is not null && client.CockpitView135C is EnbStationView { Shown60: EnbStationRoom { PlayerCC.Person04: { } person } } ? HeadingOf(person) : null;

    /// <summary>For the tests: what is worked out beside the game.</summary>
    internal IEnumerable<Task> Work => [.. _rooms.OfType<Task>(), .. _compose is null ? Array.Empty<Task>() : [_compose]];

    // Another station, or the server has told anew what there is.
    private void Know(EnbStationView view)
    {
        if (_known == view && _told == view.Told) return;
        Forget();
        (_known, _told) = (view, view.Told);
    }

    private void Forget()
    {
        Array.Clear(_rooms);
        (_known, _told, _shown, _grid, _compose, _composed, _wantsMap) = (null, 0, null, null, null, 0, false);
    }

    // The frame reads the shape, for the models are the client's; the grid is made of numbers alone.
    private Task<EnbStationMapRoom?> Read(EnbStationView view, int room) => _rooms[room] ??= EnbStationRoom.ReadShape(view, room) is { } shape ? Build(shape) : Task.FromResult<EnbStationMapRoom?>(null);

    private static Task<EnbStationMapRoom?> Build(EnbNextRoomShape shape) => Task.Run(() => BuildRoom(shape));

    internal static EnbStationMapRoom? BuildRoom(EnbNextRoomShape shape)
    {
        try
        {
            var grid = EnbStationNavigation.Build(shape.Surfaces, shape.Level);
            return new((uint)shape.Room, grid, [.. shape.Marks], [.. shape.Doors.Select(d => EnbStationMaps.FindWayOut(grid, d.To, d.At, d.First, d.Second))]);
        }
        catch (InvalidDataException) { return null; }       // a room without a floor: he goes straight there, and the map is without it
    }

    // Null and reads: it is not ready yet; null alone: this room has none.
    private EnbStationNavigation? GridOf(EnbStationView view, int room, out bool reads)
    {
        Know(view);
        var task = Read(view, room);
        reads = !task.IsCompleted;
        _shown = task is { IsCompletedSuccessfully: true } ? task.Result : null;
        return _grid = _shown?.Navigation;
    }

    private void StepMap(EnbStationView view)
    {
        bool wants = _wantsMap;
        Know(view);
        _wantsMap = wants;
        if (view.Info1B4 == null) return;
        // The one he is in first; one in each frame.
        int here = view.Shown50, next = (uint)here < EnbStationView.Rooms && _rooms[here] is null ? here : -1;
        for (int i = 0; next < 0 && i < _rooms.Length; i++) if (_rooms[i] is null) next = i;
        if (next >= 0)
        {
            if (view.Info1B4->FindRoom(next switch { 2 => 3u, 3 => 2u, _ => (uint)next }) == null) _rooms[next] = Task.FromResult<EnbStationMapRoom?>(null);
            else Read(view, next);
            return;
        }

        if (_composed != 0) return;
        foreach (var room in _rooms) if (!room!.IsCompleted) return;
        _composed = 1;
        EnbStationMapRoom[] ready = [.. _rooms.Where(r => r!.IsCompletedSuccessfully && r.Result is not null).Select(r => r!.Result!)];
        _compose = Compose(ready);
    }

    private static Task<EnbStationMap?> Compose(EnbStationMapRoom[] rooms) => Task.Run(() => EnbStationMaps.Compose(rooms));

    // ---- the player walks himself, where the camera looks

    /// <summary>The player's option "free movement in stations"; off at first.</summary>
    public bool FreeMovement { get; set; }

    /// <summary>With it W, A, S and D walk and step aside as well, whatever else the player has on them.</summary>
    public bool LetterKeys { get; set; }

    private const int LetterAhead = 1, LetterBack = 2, LetterLeft = 4, LetterRight = 8;
    // Those that are held, and those he held when he went through a door.
    private int _letters, _through;

    /// <summary>A key of the client's, before anybody of the client hears of it; true: it walks. Not with Shift, Ctrl or Alt, and only where the room would take the player's keys.</summary>
    internal bool Take(in EnbInputEvent e)
    {
        int letter = e.Key switch { 'W' => LetterAhead, 'S' => LetterBack, 'A' => LetterLeft, 'D' => LetterRight, _ => 0 };
        if (letter == 0) return false;
        if ((e.Flags & 0x1000) != 0)
        {
            bool held = ((_letters | _through) & letter) != 0;
            (_letters, _through) = (_letters & ~letter, _through & ~letter);
            return held;
        }

        if (!FreeMovement || !LetterKeys || (e.Flags & 0x700) != 0 || !client.IsInAvatarPresentation || client.CockpitView135C is not EnbStationView { Shown60: EnbStationRoom { TakesKeys: true } }) return false;
        if (client.ChatPanel is EnbChatPanel { Window138.IsTyping: true }) return false;
        _letters |= letter;
        return true;
    }

    /// <summary>Whoever holds a key holds it no longer, as with the keys of the room.</summary>
    internal void ForgetKeys() => _letters = 0;

    /// <summary>He goes through a door, and behind it on with the keys he still holds.</summary>
    internal void KeepKeys() => _through = _letters;

    internal void TakeKeys() => (_letters, _through) = (_through, 0);

    /// <summary>How far the mouse turns the view: 1 is as it is at first.</summary>
    public float LookSpeed { get; set; } = 1f;

    // The way he goes against where he looks, as long as a key is held; the step of the frame is turned there (Redirect).
    private float? _course;
    private int _thrust;
    private bool _left, _held;
    private float _pressX, _pressY, _yaw, _pitch;

    /// <summary>A button of the mouse turns the view: the cursor is away, and whoever gives it another picture would show it again.</summary>
    internal bool LooksRound => _held;

    // The cursor stays where the button went down and is not seen; how far it would have gone turns the view.
    private void ReadMouse(EnbStationRoom room)
    {
        if (room.FloorB8 is { } floor)
        {
            _left |= floor.WasPressed;
            floor.WasPressed = false;
        }

        if (!EnbInputHandlers.KeyboardQuery(1, 0)) _left = false;
        if (!_left && !room.Key21A)
        {
            LetMouse();
            return;
        }

        EnbInputHandlers.GetMousePosition(out float x, out float y);
        if (!_held)
        {
            (_held, _pressX, _pressY) = (true, x, y);
            client.Mouse?.Hide005153B0();
            return;
        }

        if (x == _pressX && y == _pressY) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float speed = Math.Clamp(LookSpeed, .1f, 5f);
        // A pixel turns .006 of a radian, to the right lowers the heading; and it tilts by .004.
        _yaw -= (x - _pressX) * dx8.DisplayWidth * .006f * speed;
        _pitch += (y - _pressY) * dx8.DisplayHeight * .004f * speed;
        EnbInputHandlers.SetMousePosition(_pressX, _pressY);
        // Where the cursor can stand there are whole pixels.
        EnbInputHandlers.GetMousePosition(out _pressX, out _pressY);
    }

    private void LetMouse()
    {
        _left = false;
        if (!_held) return;
        _held = false;
        client.Mouse?.Restore00515400();
    }

    private static float FrameSeconds
    {
        get
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            return Math.Min((dx8.TextureClock - dx8.PreviousTextureClock) * .001f, .25f);
        }
    }

    // What the keys and the mouse want: aside and ahead, seen from the camera. The view turns here.
    private Vector2 SteerFree(EnbStationRoom room, EnbClientAvatarObject person, bool aside)
    {
        ReadMouse(room);
        if (!LetterKeys) _letters = 0;
        bool Held(bool key, int letter) => key || (_letters & letter) != 0;
        int ahead = Held(room.Key214, LetterAhead) ? 1 : Held(room.Key215, LetterBack) ? -1 : 0, right = (Held(room.Key217, LetterRight) ? 1 : 0) - (Held(room.Key216, LetterLeft) ? 1 : 0), look = room.Key218 ? -1 : room.Key219 ? 1 : 0, turn = 0;
        if (aside)
        {
            EnbInputHandlers.GetMousePosition(out float x, out float y);
            turn = x < .01f ? -1 : x > .99f ? 1 : 0;
            if (look == 0) look = y < .01f ? -1 : y > .99f ? 1 : 0;
        }

        if (_left && room.Key21A) ahead = 1;
        // "Move Forward Toggle": he goes on when the key is let go, the way he went last.
        if (ahead != 0 || !room.Byte1B3) _thrust = ahead;
        else if (_thrust == 0) _thrust = 1;

        // With the right button he looks where the camera does, but not while he goes sideways, for then he turns that way. In the first person the camera is his own.
        bool faces = room.Key21A && right == 0;
        if (_yaw != 0f || _pitch != 0f)
        {
            // A quick movement swings the view: 63 of a hundred within 45 thousandths of a second.
            float share = MathF.Abs(_yaw) < 1e-4f && MathF.Abs(_pitch) < 1e-4f ? 1f : (float)(1 - Math.Exp(-FrameSeconds / .045));
            float yaw = _yaw * share, pitch = _pitch * share;
            _yaw -= yaw;
            _pitch -= pitch;
            Turn(person, yaw, pitch, faces || person.F2F5 == 0);
        }
        else if (faces) Turn(person, 0f, 0f, true);

        person.StopTurning();
        person.StopLookingAside();
        if (person.F2F5 == 0)
        {
            if (turn > 0) person.TurnRight(1f);
            else if (turn < 0) person.TurnLeft(1f);
        }
        else if (turn > 0) person.LookAsideDown(1f);
        else if (turn < 0) person.LookAsideUp(1f);

        if (look < 0) person.LookDown(1f);
        else if (look > 0) person.LookUp(1f);
        else person.StopLooking();
        return new(right, _thrust);
    }

    private static void Turn(EnbClientAvatarObject person, float yaw, float pitch, bool withHim)
    {
        person.F30C = Math.Clamp(person.F30C + pitch, -.8f, .4f);
        if (withHim)
        {
            person.Rotate(person.F310 + yaw);
            person.F310 = 0f;
        }
        else person.F310 = MathF.IEEERemainder(person.F310 + yaw, MathF.Tau);
    }

    private void Go(EnbStationRoom room, EnbClientAvatarObject person, Vector2 wish, bool runs)
    {
        person.SetRuns(runs);
        if (wish == default)
        {
            person.StopWalking();
            return;
        }

        bool back = wish is { X: 0f, Y: < 0f }, first = person.F2F5 == 0;
        if (back) person.WalkBack((person.F2F8 & 1) == 0);
        else person.WalkForward((person.F2F8 & 2) == 0);
        float heading = HeadingOf(person), view = first ? heading : heading + person.F310, course = back ? view : view + MathF.Atan2(-wish.X, wish.Y);
        _course = course;
        if (first) return;
        // He turns there quickly, and the camera goes on looking where it looked.
        float most = 10f * FrameSeconds, step = Math.Clamp(MathF.IEEERemainder(course - heading, MathF.Tau), -most, most);
        person.Rotate(step);
        person.F310 = MathF.IEEERemainder(person.F310 - step, MathF.Tau);
    }

    /// <summary>His step of this frame, before the walls are asked: he goes where the keys say, also while he turns there, and sideways in the first person.</summary>
    internal void Redirect(EnbClientAvatarObject person)
    {
        if (_course is not { } course || person.F2F8 == 0) return;
        float length = person.F360 * person.F330[0] + person.F364 * person.F330[4];
        if (length == 0f) return;
        float x = MathF.Cos(course) * length, y = MathF.Sin(course) * length;
        person.F330[3] += x - person.F360;
        person.F330[7] += y - person.F364;
        (person.F360, person.F364) = (x, y);
    }
}
