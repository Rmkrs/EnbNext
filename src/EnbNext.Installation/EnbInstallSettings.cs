using System.Text.Json;
using System.Text.Json.Serialization;

namespace EnbNext.Installation;

public sealed record EnbInstallSettings(string? EarthAndBeyondFolder = null, string? Net7Folder = null)
{
    public static string DefaultPath => EnbOwnPlaces.Of("install.json");

    /// <summary>What <see cref="Load"/> answers in this process instead of the player's file, and then no other game is looked for. Only the tests set it: they work on a copy of the game (EnbTestInstallation).</summary>
    internal static EnbInstallSettings? OfThisProcess { get; set; }

    /// <summary>The fault for whoever looks for the installed game in this process. Only the tests set it, where the game is not installed: then the test that asked is skipped (EnbTestRun). Null: who looks finds nothing, as ever.</summary>
    internal static Func<Exception>? NoGame { get; set; }

    public static EnbInstallSettings Load(string? path = null)
    {
        if (path is null && OfThisProcess is { } own) return own;
        path ??= DefaultPath;
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize(File.ReadAllText(path), EnbInstallJson.Default.EnbInstallSettings) ?? new(); }
        catch (JsonException ex) { throw new InvalidDataException($"Installation settings are invalid. Please correct or remove {path}.", ex); }
    }

    /// <summary>Where <see cref="Save"/> writes; null: nowhere, for this process has settings of its own, and they are not the player's.</summary>
    public static string? PlaceFor(string? path) => path ?? (OfThisProcess is null ? DefaultPath : null);

    public void Save(string? path = null)
    {
        if (PlaceFor(path) is not { } place) return;
        EnbWholeFile.Write(place, JsonSerializer.Serialize(this, EnbInstallJson.Default.EnbInstallSettings));
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(EnbInstallSettings))]
internal sealed partial class EnbInstallJson : JsonSerializerContext;
