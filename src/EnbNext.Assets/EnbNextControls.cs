using System.Collections.Immutable;
using System.Text.Json;

namespace EnbNext.Assets;

/// <summary> Next key actions shown in the retail Control Options lists. Their bindings are kept in EnbNext's own files
/// (Directory/next-keys/section.json); the retail control_keys.ini and keymap.ini are never changed. A default is used only when nothing is saved and
/// the chord is free in the retail map. In the ported client <c>EnbControlKeysManager.Own</c> has them behind the client's own, with the same names,
/// defaults and files. </summary>
public static class EnbNextControls
{
    public const string HideInterface = "Next Hide Interface";
    /// <summary>One key for what the buttons of the target do: loot, mine, land, dock, jump; and for the first item of the window that opens.</summary>
    public const string UseTarget = "Next Use Target";
    public const string Factions = "Next Factions", Local = "Next Local", Items = "Next Item Catalogue", Music = "Next Music", CaptainLog = "Next Captain's Log";
    /// <summary>Modern UI windows that have no retail key.</summary>
    public static readonly ImmutableArray<string> ModernWindows = [Factions, Local, Items, Music, CaptainLog, Wiki, Database, Options];
    /// <summary>Modern UI windows that a menu opens, without a retail key.</summary>
    public const string Wiki = "Next Wiki", Database = "Next Database", Options = "Next Options";
    /// <summary>Windows that both interfaces have, without a retail key.</summary>
    public const string Friends = "Next Friends", Guild = "Next Guild", GroupFinder = "Next Group Finder", Commands = "Next Commands", DamageMeter = "Next Damage Meter", MyCharacters = "Next My Characters", Multibox = "Next Multibox";
    /// <summary>What the buttons of the stopwatch do.</summary>
    public const string Stopwatch = "Next Stopwatch", StopwatchReset = "Next Stopwatch Reset";
    /// <summary>What the keys of the windows are called on the page of the Modern UI, in their order there: each as its window, retail's too.</summary>
    public static readonly ImmutableArray<(string Action, string Title)> Windows =
    [
        ("Cargo", "Inventory"), ("Vault", "Vault"), ("Equipment", "Equipment"), ("Character", "Skills"), ("Missions", "Missions"), (Factions, "Factions"), ("Nav Map", "Sector Map"), ("Galaxy Map", "Galaxy Map"), (Local, "Local"),
        (Music, "Music"), (Items, "Item catalogue"), (Friends, "Friends List"), (Guild, "Guild Information"), (GroupFinder, "Group Finder"), (CaptainLog, "Captain's Log"), (Commands, "Commands"),
        (Wiki, "Net-7 Wiki"), (Database, "Net-7 Database"), (Options, "Game Options"), (DamageMeter, "Damage meter"), (Multibox, "Multibox"), (MyCharacters, "My characters"),
    ];
    /// <summary>The Modern UI action bar's second row (shown as Alt+1-6): a key of its own per slot instead of
    /// retail's Alt bank switch.</summary>
    public static readonly ImmutableArray<string> ModernSlots = ["Use Slot 7", "Use Slot 8", "Use Slot 9", "Use Slot 10", "Use Slot 11", "Use Slot 12"];
    /// <summary>Retail's Alt bank switch: where the Modern UI bar shows both banks it has no use, and is listed only while that bar shows one of them (EnbControlKeysManager.SwapsShortcuts).</summary>
    public const string ShiftShortcuts = "Shift Shortcuts";
    /// <summary>A control that only Modern UI uses: listed and active only with Modern UI on.</summary>
    public static bool ModernOnly(string action) => ModernWindows.Contains(action) || ModernSlots.Contains(action);
    /// <summary>A control that only the classic interface uses: listed and active only with Modern UI off.</summary>
    public static bool ClassicOnly(string action) => action == ShiftShortcuts;
    public static bool Shown(string action, bool modern) => modern ? !ClassicOnly(action) : !ModernOnly(action);
    public static readonly ImmutableArray<EnbRetailControlDefinition> Definitions =
    [
        new(HideInterface, "Hide user interface", "Camera", null, "@Z", "", "@Z", ""),
        new(UseTarget, "Use target", "Targeting", null, ",", "", ".", ""), // the comma is Retail's "Formation" in the second set
        .. ModernSlots.Select((action, i) => new EnbRetailControlDefinition(action, $"Fire/Activate slot {i + 7}", "Activation", null, $"@{i + 1}", "", $"@{i + 1}", "")),
        new(Factions, "Toggle factions on/off", "General", null, "", "", "", ""),
        new(Local, "Toggle Local on/off", "General", null, "B", "", "B", ""),
        new(Items, "Toggle item catalogue on/off", "General", null, "", "", "", ""),
        new(Music, "Toggle music player on/off", "General", null, "", "", "", ""),
        new(CaptainLog, "Toggle Captain's Log on/off", "General", null, "", "", "", ""),
        new(Friends, "Toggle friends list on/off", "General", null, "", "", "", ""),
        new(Guild, "Toggle guild information on/off", "General", null, "", "", "", ""),
        new(GroupFinder, "Toggle group finder on/off", "General", null, "", "", "", ""),
        new(Commands, "Toggle commands on/off", "General", null, "", "", "", ""),
        new(Wiki, "Toggle Net-7 Wiki on/off", "General", null, "", "", "", ""),
        new(Database, "Toggle Net-7 Database on/off", "General", null, "", "", "", ""),
        new(Options, "Toggle game options on/off", "General", null, "", "", "", ""),
        new(DamageMeter, "Toggle damage meter on/off", "General", null, "", "", "", ""),
        new(Multibox, "Toggle multibox on/off", "General", null, "", "", "", ""),
        new(MyCharacters, "Toggle my characters on/off", "General", null, "", "", "", ""),
        new(Stopwatch, "Start/stop stopwatch", "General", null, "", "", "", ""),
        new(StopwatchReset, "Reset stopwatch", "General", null, "", "", "", ""),
    ];
    /// <summary>The Next preferences directory, set by the client at start-up.</summary>
    public static string? Directory { get; set; }
    public static bool IsNext(string action) => Definitions.Any(d => d.Action.Equals(action, StringComparison.OrdinalIgnoreCase));
    private static string? PathOf(string section) => Directory is { } directory ? System.IO.Path.Combine(directory, "next-keys", section + ".json") : null;

    /// <summary>Saved chords per action ([primary, alternate]); null when this section has none saved.</summary>
    public static Dictionary<string, string[]>? Load(string section)
    {
        try
        {
            return PathOf(section) is { } path && EnbNext.Installation.EnbPathCase.FileExists(path)
                ? JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(EnbNext.Installation.EnbPathCase.Resolve(path))) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string section, Func<string, int, string> encoded)
    {
        if (PathOf(section) is not { } path) return;
        var saved = Definitions.ToDictionary(d => d.Action, d => new[] { encoded(d.Action, 1), encoded(d.Action, 2) });
        EnbNext.Installation.EnbWholeFile.Write(path, JsonSerializer.Serialize(saved));
    }
}
