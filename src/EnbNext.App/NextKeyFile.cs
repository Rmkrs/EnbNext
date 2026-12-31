using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>Not in the original client: the keys of Next's own actions in Next's files (next-keys/SECTION.json beside startup.json), one for each section of keymap.ini, which hears nothing of them.</summary> <param
/// name="folder">Where startup.json is.</param> <param name="isModern">Whether the player has the Modern UI now.</param>
internal sealed class NextKeyFile(string folder, Func<bool> isModern, Action<string> log) : IEnbNextKeyKeeper
{
    private readonly Dictionary<string, NextFileWriter<Dictionary<string, string[]>>> _files = [];

    // The sections whose file was there and could not be read when the client wanted its keys, with those it has instead; and what the player changed of them since.
    private readonly Dictionary<string, (Dictionary<string, string[]> Keys, HashSet<string> Set, Dictionary<string, string[]>? There)> _began = [];

    private NextFileWriter<Dictionary<string, string[]>> FileOf(string section)
    {
        if (!_files.TryGetValue(section, out var file))
            _files.Add(section, file = new(new(PathFor(folder, section), static () => [], log), there => { if (_began.TryGetValue(section, out var began)) _began[section] = began with { There = there }; }, Join));
        return file;
    }

    private static Dictionary<string, string[]> Join(Dictionary<string, string[]> there, Dictionary<string, string[]> mine)
    {
        var all = new Dictionary<string, string[]>(there);
        foreach (var (action, keys) in mine) all[action] = keys;
        return all;
    }

    internal static string PathFor(string folder, string section) => Path.Combine(folder, "next-keys", section + ".json");

    public bool IsModern => isModern();

    public Dictionary<string, string[]>? Load(string section)
    {
        _began.Remove(section);
        return FileOf(section).Read() is { Count: > 0 } saved ? saved : null;
    }

    public void Began(string section, Dictionary<string, string[]> keys)
    {
        if (FileOf(section).IsHeld) _began[section] = (keys, [], null);
    }

    // The client has the defaults for a file that was held, until it reads the keys the next time: only what the player has set since goes into the file.
    public void Save(string section, Dictionary<string, string[]> keys)
    {
        if (_began.TryGetValue(section, out var began))
        {
            foreach (var (action, its) in keys) if (!began.Keys.TryGetValue(action, out string[]? was) || !was.AsSpan().SequenceEqual(its)) began.Set.Add(action);
            var set = keys.Where(k => began.Set.Contains(k.Key)).ToDictionary();
            keys = began.There is { } there ? Join(there, set) : set;
        }

        FileOf(section).Keep(keys);
    }

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        foreach (var file in _files.Values) file.Step();
    }

    /// <summary>The program ends: what still waits is written, if it can be within that time.</summary>
    public void Finish(TimeSpan limit)
    {
        long until = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        foreach (var file in _files.Values) file.Finish(TimeSpan.FromMilliseconds(Math.Max(0, until - Environment.TickCount64)));
    }
}
