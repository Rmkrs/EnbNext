using System.Text.Json;
using System.Text.Json.Serialization;

namespace EnbNext.Presentation;

/// <summary>What is kept of "Quick Setup", in startup.json, for all characters.</summary>
/// <param name="Asked">The player has seen the question; it does not come by itself again.</param>
/// <param name="IsModern">Modern was chosen last.</param>
/// <param name="Set">What that switched on, by name, with commas: it was off before.</param>
/// <param name="Wish">"Modern" or "Original": chosen before EnbNext was there. It is done at the next start, without a question, and is gone then.</param>
/// <param name="Characters">What it switched on of a character's own: "NAME=RoutePlanner,DamageMeter;NAME=". One that is not there has not come into the game since. In the file each is a value of its own, so that clients that write at the same moment leave each other's.</param>
public sealed record EnbQuickSetup(bool Asked = false, bool IsModern = false, string Set = "", [property: JsonConverter(typeof(EnbQuickSetup.Apart))] string Characters = "", [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Wish = null)
{
    /// <summary>What another client of the player has kept (<paramref name="there"/>), with what this one has changed itself since the two were alike (<paramref name="alike"/>): what was chosen there holds, and of the characters each client writes its own.</summary>
    public EnbQuickSetup Taking(EnbQuickSetup there, EnbQuickSetup alike)
    {
        var chosen = (there.IsModern, there.Set) != (alike.IsModern, alike.Set) ? there : this;
        var (all, mine, before) = (Of(there.Characters), Of(Characters), Of(alike.Characters));
        foreach (string name in mine.Keys.Union(before.Keys).ToArray())
        {
            if (mine.GetValueOrDefault(name) == before.GetValueOrDefault(name)) continue;
            if (mine.TryGetValue(name, out string? its)) all[name] = its;
            else all.Remove(name);
        }

        return new(Asked || there.Asked, chosen.IsModern, chosen.Set, TextOf(all));
    }

    /// <summary><see cref="Characters"/>, by name.</summary>
    public static Dictionary<string, string> Of(string characters)
    {
        var all = new Dictionary<string, string>();
        foreach (string one in characters.Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (one.IndexOf('=') is var at and > 0) all[one[..at]] = one[(at + 1)..];
        return all;
    }

    private sealed class Apart : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => reader.TokenType == JsonTokenType.String ? reader.GetString()! : TextOf(JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options)!);

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => JsonSerializer.Serialize(writer, Of(value), options);
    }

    public static string TextOf(Dictionary<string, string> characters) => string.Join(';', characters.OrderBy(static c => c.Key, StringComparer.Ordinal).Select(static c => c.Key + "=" + c.Value));
}
