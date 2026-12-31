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
    }

    private void Keep() => _file.Keep(new([.. Book.Notes], Book.Active));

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
