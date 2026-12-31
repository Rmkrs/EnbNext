using System.Text.Json;
using System.Text.Json.Serialization;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Not in the original client: the layouts of the interface (ui-layouts.json beside startup.json), which all characters and all clients of the player share. What the editor saves goes in value by value; what another client saves comes from there within a second.</summary>
internal sealed class NextLayoutFile : IEnbLayoutStore, IDisposable
{
    private static readonly JsonSerializerOptions s_form = new() { WriteIndented = true, Converters = { new Places() } };

    private readonly string _path;
    private readonly EnbOwnFile<EnbUiLayoutDocument> _file;
    private readonly EnbFileStampWatch _watch = new();
    private readonly string?[] _paths;
    private long _seen, _next;

    public NextLayoutFile(string folder, Action<string> log)
    {
        _path = Path.Combine(folder, "ui-layouts.json");
        _paths = [_path];
        _file = Open(log);
    }

    // A frame waits with it, so not for long: it is looked at again.
    private EnbOwnFile<EnbUiLayoutDocument> Open(Action<string> log) => new(_path, static () => new(), log, s_form) { AtStart = TimeSpan.FromMilliseconds(200) };

    public EnbUiLayoutDocument? Read()
    {
        var there = _file.Read();
        return _file.Found == EnbOwnFile<EnbUiLayoutDocument>.State.Held ? null : there;
    }

    public EnbUiLayoutDocument? Look()
    {
        var now = Open(static _ => { });
        var there = now.Read();
        return now.Found == EnbOwnFile<EnbUiLayoutDocument>.State.Held ? null : there;
    }

    public bool Write(EnbUiLayoutDocument now) => _file.Write(now);

    /// <summary>Once a frame. True, at most once a second: the file has changed, or could not be read the last time.</summary>
    public bool Step()
    {
        long now = Environment.TickCount64;
        if (now < _next) return false;
        _next = now + 1000;
        _watch.Watch(_paths);
        return !_watch.Unchanged(_paths, ref _seen) || _file.Found == EnbOwnFile<EnbUiLayoutDocument>.State.Held;
    }

    public void Dispose() => _watch.Dispose();

    // A part of the interface that only a newer client knows is left out here, and so it stays in the file.
    private sealed class Places : JsonConverter<Dictionary<EnbUiGroup, EnbUiPlacement>>
    {
        public override Dictionary<EnbUiGroup, EnbUiPlacement> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var all = JsonDocument.ParseValue(ref reader);
            Dictionary<EnbUiGroup, EnbUiPlacement> known = [];
            foreach (var one in all.RootElement.EnumerateObject())
                if (Enum.TryParse<EnbUiGroup>(one.Name, out var part) && part.ToString() == one.Name && part != EnbUiGroup.None) known[part] = one.Value.Deserialize<EnbUiPlacement>();
            return known;
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<EnbUiGroup, EnbUiPlacement> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (part, at) in value)
            {
                writer.WritePropertyName(part.ToString());
                JsonSerializer.Serialize(writer, at);
            }

            writer.WriteEndObject();
        }
    }
}
