using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using EnbNext.Installation;

namespace EnbNext.App;

/// <summary>A file of Next's own (JSON: the choices, accounts, groups), which several clients share. What <see cref="EnbPlayerFolder"/> does for retail's files is done here for these: one that is not there, one that is whole, one that is damaged and one that
/// somebody holds are four things and not one. A held file is waited for; what the client goes on without is never written as a whole. At each writing the file is read anew, and only what THIS client changed since it read or wrote it goes in: value by value,
/// and in a list of things with an Id (accounts, groups) thing by thing. What this client does not know (a newer one's values) stays. The new file is written beside the old one and takes its place.</summary> <param name="nothing">What the client has without
/// the file.</param> <param name="log">Hears once why a file could not be read or written, until it goes again.</param>
internal class EnbOwnFile<T>(string path, Func<T> nothing, Action<string> log, JsonSerializerOptions? options = null) where T : class
{
    internal enum State { NotThere, Whole, Damaged, Held }

    private const int Tries = 5;
    private const string Unfinished = ".tmp";
    internal const string Damaged = EnbNext.Installation.EnbWholeFile.Damaged;

    private readonly string _path = Path.GetFullPath(path);
    private readonly JsonTypeInfo<T> _type = TypeOf(options);
    private T? _last;
    private JsonNode? _from;
    private string? _told;

    /// <summary>How long a held file is waited for: at the start of the client, and in play, where a frame waits with it.</summary>
    internal TimeSpan AtStart = TimeSpan.FromSeconds(5), InPlay = TimeSpan.FromMilliseconds(40);
    /// <summary>For tests: a write is ready and has not taken the place of the file yet.</summary>
    internal Action? Replacing { get; set; }

    /// <summary>How the last reading found it.</summary>
    internal State Found { get; private set; }

    internal T Read() => Read(AtStart);

    internal T Read(TimeSpan patience)
    {
        Found = Look(patience, out var there, out string why);
        T? read = null;
        if (Found == State.Whole)
            try { read = there.Deserialize(_type); }
            catch (JsonException ex) { why = ex.Message; } // whole, but a value in it is not understood: it stays as it is, only changes go in
        if (read is null && Found != State.NotThere) Tell("read", why);
        _last = read ?? Without();
        _from = NodeOf(_last);
        return _last;
    }

    /// <summary>What the client goes on with when the file has told nothing.</summary>
    protected virtual T Without() => nothing();

    /// <summary>A value with all its parts, each as the client has it while the file has none; null: there is no such part.</summary>
    protected virtual T? Filled => null;

    // A part that is null here and stands in the file was not read: of what the client has made of it since, only what differs from its beginning was changed.
    private JsonNode? Before(JsonNode? mine, JsonNode? now)
    {
        if (_from is not JsonObject from || mine is not JsonObject all || now is not JsonObject there || Filled is not { } filled) return _from;
        var parts = (JsonObject)NodeOf(filled)!;
        var before = (JsonObject)from.DeepClone();
        foreach (var (name, value) in all)
            if (value is JsonObject && there[name] is JsonObject && before[name] is null && parts[name] is { } first) before[name] = first.DeepClone();
        return before;
    }

    /// <summary>What this client has taken over from another one is no change of its own: it is not written, so what is there by then stays.</summary>
    internal void Took(Func<T, T> taken)
    {
        if (_last is not null) _from = NodeOf(_last = taken(_last));
    }

    /// <summary>False: it could not be written now; the next call tries again.</summary>
    internal bool Write(T value)
    {
        if (_last is null) _from = NodeOf(_last = nothing()); // it never looked: what it writes is all it wants to change
        if (value.Equals(_last)) return true;
        var mine = NodeOf(value);
        if (!JsonNode.DeepEquals(_from, mine))
            try { Commit(mine); }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex) || ex is TimeoutException)
            {
                Tell("saved", ex.Message);
                return false;
            }
        _last = value;
        _from = mine;
        _told = null;
        return true;
    }

    private JsonNode? NodeOf(T value) => JsonSerializer.SerializeToNode(value, _type);

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050", Justification = "A program that is compiled ahead of time gives options of its own.")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "As above.")]
    private static JsonTypeInfo<T> TypeOf(JsonSerializerOptions? options)
    {
        options ??= JsonSerializerOptions.Default;
        if (options.TypeInfoResolver is null) options.MakeReadOnly(populateMissingResolver: true);
        return (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
    }

    private void Tell(string what, string why)
    {
        if (_told == what) return;
        _told = what;
        log($"{Path.GetFileName(_path)} could not be {what}: {why}");
    }

    private State Look(TimeSpan patience, out JsonNode? there, out string why)
    {
        there = null;
        why = "";
        var found = EnbDisk.Look(_path, patience, out byte[]? bytes, out var fault);
        if (found == EnbDisk.Found.Nothing) return State.NotThere;
        if (found == EnbDisk.Found.Held)
        {
            why = fault!.Message;
            return State.Held;
        }
        try
        {
            using var text = new StreamReader(new MemoryStream(bytes!)); // with or without the mark at its beginning
            there = JsonNode.Parse(text.ReadToEnd());
            if (there?.GetValueKind() == NodeOf(nothing())!.GetValueKind()) return State.Whole;
            why = "It is something else.";
        }
        catch (JsonException ex) { why = ex.Message; }
        there = null;
        return State.Damaged;
    }

    private void Commit(JsonNode? mine)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        using var one = new Mutex(false, "EnbNext-own-" + EnbDisk.Hash(_path));
        try
        {
            if (!one.WaitOne(InPlay)) throw new TimeoutException("Another client writes.");
        }
        catch (AbandonedMutexException) { } // a client ended in the middle: the file is the old one, whole
        try
        {
            for (int i = 1; !Replace(mine); i++)
                if (i == Tries) throw new IOException("Another program writes it again and again.");
        }
        finally { one.ReleaseMutex(); }
    }

    // False: somebody who knows nothing of the mutex wrote meanwhile; what he wrote is read first.
    private bool Replace(JsonNode? mine)
    {
        var stamp = EnbDisk.Stamp(_path);
        var found = Look(InPlay, out var now, out string why);
        if (found == State.Held) throw new IOException(why);
        if (found == State.Damaged) File.Copy(_path, _path + Damaged, true); // perhaps the player can still make something of it
        string text = (found == State.Whole ? Merge(Before(mine, now), mine, now) : mine)!.ToJsonString(options);
        string unfinished = $"{_path}.{Guid.NewGuid():N}{Unfinished}";
        try
        {
            using (var file = new FileStream(unfinished, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(System.Text.Encoding.UTF8.GetBytes(text));
                file.Flush(true);
            }
            EnbDisk.UntilFree(unfinished, InPlay);
            Replacing?.Invoke();
            if (EnbDisk.Stamp(_path) != stamp) return false;
            var since = System.Diagnostics.Stopwatch.StartNew();
            while (true)
                try
                {
                    File.Move(unfinished, _path, true);
                    if (found == State.Damaged) EnbNext.Installation.EnbWholeFile.TellDamaged(_path); // now there is another one
                    return true;
                }
                catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex) && since.Elapsed < InPlay) { Thread.Sleep(2); } // somebody reads it
        }
        finally
        {
            try { File.Delete(unfinished); }
            catch (Exception ex) when (EnbDisk.IsOfTheDisk(ex)) { }
        }
    }

    /// <summary>What is there now, with what was changed from <paramref name="from"/> to <paramref name="mine"/>.</summary>
    internal static JsonNode? Merge(JsonNode? from, JsonNode? mine, JsonNode? now)
    {
        if (JsonNode.DeepEquals(from, mine)) return now?.DeepClone();
        if (mine is JsonObject changed && now is JsonObject there)
        {
            var before = from as JsonObject ?? [];
            var all = (JsonObject)there.DeepClone();
            foreach (var (name, value) in changed)
                if (!before.TryGetPropertyValue(name, out var was)) all[name] = Merge(null, value, there[name]) ?? value?.DeepClone();
                else if (!JsonNode.DeepEquals(was, value)) all[name] = Merge(was, value, there[name]);
            foreach (var (name, _) in before) if (!changed.ContainsKey(name)) all.Remove(name);
            return all;
        }
        if (ById(mine) is { } things && ById(now) is { } those && ById(from ?? new JsonArray()) is { } earlier)
        {
            var list = new JsonArray();
            foreach (var (id, thing) in those)
                if (things.TryGetValue(id, out var own)) list.Add(Merge(earlier.GetValueOrDefault(id), own, thing));
                else if (!earlier.ContainsKey(id)) list.Add(thing.DeepClone()); // else this client took it away
            foreach (var (id, thing) in things) if (!those.ContainsKey(id) && !JsonNode.DeepEquals(earlier.GetValueOrDefault(id), thing)) list.Add(thing.DeepClone()); // else another one did
            return list;
        }
        return mine?.DeepClone();
    }

    // In their order; null: not a list of things that each have an Id of their own.
    private static OrderedDictionary<string, JsonNode>? ById(JsonNode? node)
    {
        if (node is not JsonArray list) return null;
        var things = new OrderedDictionary<string, JsonNode>();
        foreach (var thing in list)
            if (thing is not JsonObject o || o["Id"]?.ToJsonString() is not { } id || !things.TryAdd(id, o)) return null;
        return things;
    }
}
