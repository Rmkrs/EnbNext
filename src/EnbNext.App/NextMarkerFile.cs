using System.Text.Json;
using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Not in the original client: the markers of the player and his waypoint in Next's file (map-markers.json beside startup.json), which all characters and all clients share.</summary>
internal sealed class NextMarkerFile
{
    // The names are those of the file.
    internal sealed record Content(List<EnbMapNote> Notes, EnbWaypoint? Active);

    private static readonly JsonSerializerOptions s_form = new() { IncludeFields = true, WriteIndented = true };
    private readonly NextFileWriter<Content> _file;

    public EnbWaypointBook Book { get; } = new();

    public NextMarkerFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "map-markers.json"), static () => new([], null), log, s_form), there => Book.Load(there.Notes ?? [], there.Active));
        var there = _file.Read();
        Book.Load(there.Notes ?? [], there.Active);
        Book.SaveNotes = _ => Keep();
        Book.SaveActive = _ => Keep();
        Book.Look = Look;
    }

    // The markers; what the arrow of this client points to stays, unless that marker is gone.
    private void Look()
    {
        var mine = Book.Active;
        _file.Look(there => there with { Active = mine is { NoteId: { } id } && there.Notes?.Exists(n => n.Id == id) != true ? null : mine });
    }

    private void Keep() => _file.Keep(new([.. Book.Notes], Book.Active));

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}

/// <summary>Not in the original client: the player's saved warp routes in Next's file (warp-routes.json beside startup.json), which all characters and all clients share.</summary>
internal sealed class NextRouteFile
{
    // The name is that of the file.
    internal sealed record Content(List<EnbSavedRoute> Routes);

    private static readonly JsonSerializerOptions s_form = new() { IncludeFields = true, WriteIndented = true };
    private readonly NextFileWriter<Content> _file;

    public EnbRouteBook Book { get; } = new();

    public NextRouteFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "warp-routes.json"), static () => new([]), log, s_form), there => Book.Load(there.Routes));
        Book.Load(_file.Read().Routes);
        Book.Changed = () => _file.Keep(new([.. Book.Routes]));
        Book.Look = Look;
    }

    /// <summary>What another client has saved since.</summary>
    public void Look() => _file.Look();

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}

/// <summary>Not in the original client: the navs the player avoids in Next's file (avoided-navs.json beside startup.json), which all characters and all clients share.</summary>
internal sealed class NextAvoidedFile
{
    // The name is that of the file.
    internal sealed record Content(List<EnbAvoidedNav> Navs);

    private static readonly JsonSerializerOptions s_form = new() { IncludeFields = true, WriteIndented = true };
    private readonly NextFileWriter<Content> _file;

    public EnbAvoidedBook Book { get; } = new();

    public NextAvoidedFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "avoided-navs.json"), static () => new([]), log, s_form), there => Book.Load(there.Navs));
        Book.Load(_file.Read().Navs);
        Book.Changed = () => _file.Keep(new([.. Book.Navs]));
        Book.Look = () => _file.Look();
    }

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}

/// <summary>Not in the original client: the missions each character follows, in Next's file (mission-tracker.json beside startup.json).</summary>
internal sealed class NextTrackerFile
{
    private static readonly JsonSerializerOptions s_form = new() { WriteIndented = true };
    private readonly NextFileWriter<Dictionary<uint, List<int>>> _file;

    public EnbTrackedBook Book { get; } = new();

    public NextTrackerFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "mission-tracker.json"), static () => [], log, s_form), there => Book.Load(Copy(there)), Join);
        Book.Load(Copy(_file.Read()));
        Book.Changed = () => _file.Keep(Copy(Book.Characters));
    }

    // Whom he followed before, and then whom he began to follow while nobody could know that.
    private static Dictionary<uint, List<int>> Join(Dictionary<uint, List<int>> there, Dictionary<uint, List<int>> mine)
    {
        var all = Copy(there);
        foreach (var (character, missions) in mine) all[character] = [.. all.GetValueOrDefault(character, []).Union(missions)];
        return all;
    }

    private static Dictionary<uint, List<int>> Copy(Dictionary<uint, List<int>> from) => from.ToDictionary(static c => c.Key, static c => new List<int>(c.Value ?? []));

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}

/// <summary>Not in the original client: the slots each character has locked, in Next's file (slot-locks.json beside startup.json).</summary>
internal sealed class NextLockFile
{
    private static readonly JsonSerializerOptions s_form = new() { WriteIndented = true };
    private readonly NextFileWriter<Dictionary<uint, List<EnbLockedSlot>>> _file;

    public EnbLockBook Book { get; } = new();

    public NextLockFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "slot-locks.json"), static () => [], log, s_form), there => Book.Load(Copy(there)), Join);
        Book.Load(Copy(_file.Read()));
        Book.Changed = () => _file.Keep(Copy(Book.Characters));
    }

    // Those of before, and then those he made while nobody could know them.
    private static Dictionary<uint, List<EnbLockedSlot>> Join(Dictionary<uint, List<EnbLockedSlot>> there, Dictionary<uint, List<EnbLockedSlot>> mine)
    {
        var all = Copy(there);
        foreach (var (character, locks) in mine) all[character] = [.. all.GetValueOrDefault(character, []).Union(locks)];
        return all;
    }

    private static Dictionary<uint, List<EnbLockedSlot>> Copy(Dictionary<uint, List<EnbLockedSlot>> from) => from.ToDictionary(static c => c.Key, static c => new List<EnbLockedSlot>(c.Value ?? []));

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}

/// <summary>A file that is written when something changes; one that could not be written is tried again, once a second. So is one that somebody held when it was to be read: until then the client goes on with what it has without a file.</summary>
/// <param name="late">Hears what stands in it as soon as it can be read, with what was changed meanwhile.</param>
/// <param name="join">What stands in it with what is to be written, where the one would go over the other. Without it what is to be written goes in value by value, only what is another than without a file, and the file is read behind that.</param>
internal sealed class NextFileWriter<T>(EnbOwnFile<T> file, Action<T>? late = null, Func<T, T, T>? join = null) where T : class
{
    private T? _waits;
    private long _next;

    public T Read() => file.Read();

    /// <summary>It was there and could not be read; what is in it is not known.</summary>
    public bool IsHeld => file.Found == EnbOwnFile<T>.State.Held;

    public void Keep(T now)
    {
        (_waits, _next) = (now, 0);
        Step();
    }

    /// <summary>What another client has written since is heard, unless something of this one still waits. Without a whole file this client goes on with what it has, and writes all of it the next time.</summary>
    /// <param name="own">Puts into it what this client has for itself; that is not written for it.</param>
    public void Look(Func<T, T>? own = null)
    {
        if (_waits is not null) return;
        var there = file.Read(file.InPlay);
        if (file.Found != EnbOwnFile<T>.State.Whole) return;
        if (own is not null)
        {
            there = own(there);
            file.Took(_ => there);
        }

        late?.Invoke(there);
    }

    public void Step()
    {
        if (_waits is null && !IsHeld || Environment.TickCount64 < _next) return;
        _next = Environment.TickCount64 + 1000;
        Go();
    }

    // False: something still waits.
    private bool Go()
    {
        if (IsHeld && (_waits is null || join is not null))
        {
            var there = file.Read(file.InPlay);
            if (IsHeld) return _waits is null;
            if (_waits is { } mine) _waits = there = join!(there, mine);
            late?.Invoke(there);
        }

        if (_waits is null) return true;
        if (!file.Write(_waits)) return false;
        _waits = null;
        return true;
    }

    /// <summary>The program ends, or another character comes: what still waits is tried until it is written, or so long.</summary>
    public void Finish(TimeSpan limit)
    {
        long until = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        while (_waits is not null && !Go())
        {
            if (Environment.TickCount64 >= until) return;
            Thread.Sleep(10);
        }
    }
}
