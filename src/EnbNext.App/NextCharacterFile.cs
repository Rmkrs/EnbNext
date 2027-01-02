using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.Assets;
using EnbNext.Installation;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Which settings sections are one set for all characters, in settings-scopes.json. A section set to all characters holds for every character, old and new; there is no per-character exception.</summary>
internal sealed record SettingsScopes(bool GameOptions = false, bool Navigation = false, bool Multibox = false, bool ChatTabs = false)
{
    private static readonly SettingsScopes s_nothing = new();

    /// <summary>As the player has it now; without the file each character has his own.</summary>
    public static SettingsScopes Read(string path) => File.Exists(path) && JsonSerializer.Deserialize<SettingsScopes>(File.ReadAllText(path)) is { } scopes ? scopes : s_nothing;
}

/// <summary>Not in the original client: one section of what is kept for the character who plays, in Next's file. Has the player said that it is the same for all his characters (settings-scopes.json), then the one file for all goes into the character's when he comes, a change made
/// here goes there, and one that another client made comes from there within a second.</summary> <param name="folder">Where startup.json is.</param> <param name="section">The name of the file for all characters.</param> <param name="isForAll">Whether the player has said so.</param>
/// <param name="says">He says so, or not any more.</param> <param name="taken">What was read, as it holds here; with the path it was read from.</param>
internal sealed class NextSection<T>(string folder, string section, Func<SettingsScopes, bool> isForAll, Func<SettingsScopes, bool, SettingsScopes> says, Func<T> first, Func<string, T, T> taken, Action<string> log) : IDisposable where T : class
{
    // Another character comes: so long what still waits for the file of the one before is tried.
    private static readonly TimeSpan s_change = TimeSpan.FromSeconds(1);

    private readonly string _scopes = Path.Combine(folder, "settings-scopes.json"), _shared = Path.Combine(folder, "all-characters", section);
    private readonly EnbSettingsMirror _mirror = new(new UTF8Encoding(false), static (shared, _) => shared, join: Join, alone: EnbWholeFile.Alone);
    private readonly EnbFileStampWatch _watch = new();
    private NextFileWriter<T>? _file;
    private string?[] _paths = [];
    private long _seen, _next;
    private bool _told, _late;

    /// <summary>As it is now; another object with each change.</summary>
    public T Now { get; private set; } = first();

    /// <summary>It is one set for all his characters, as last looked: with another character, and within a second when another client has changed that.</summary>
    public bool IsForAll { get; private set; }

    /// <summary>All his characters have from now on what this one has; or each has his own again, which is at first what he has now. False: it could not be written, and is as it was.</summary>
    public bool SetForAll(bool all)
    {
        if (_file is not { } file) return false;
        file.Finish(s_change); // what he has now stands in his file first
        bool done = false;
        Contain(() =>
        {
            if (all) _mirror.Seed(_paths[1]!, _shared);
            else _mirror.Forget();
            var scopes = new EnbOwnFile<SettingsScopes>(_scopes, static () => new(), log);
            return done = scopes.Write(says(scopes.Read(), all));
        });
        if (done) IsForAll = all;
        _next = 0; // it looks again with the next frame
        return done;
    }

    /// <summary>The character with this file plays now.</summary>
    public void Begin(string path)
    {
        _file?.Finish(s_change);
        _paths = [_scopes, path, _shared];
        _mirror.Forget();
        IsForAll = false;
        Contain(() => LookForAll() && _mirror.Take(path, _shared));
        _late = false;
        _file = new(new(path, first, log), read => (Now, _late) = (taken(path, read), true));
        Now = taken(path, _file.Read());
        _next = 0;
    }

    /// <summary>The player has chosen. Before a character plays it holds, and is written nowhere.</summary>
    public void Keep(T now)
    {
        Now = now;
        _file?.Keep(now);
        _next = 0;
    }

    /// <summary>Once a frame. True: it is another than before, by another client or because the file could not be read until now.</summary>
    public bool Step()
    {
        if (_file is not { } file) return false;
        file.Step();
        if (_late)
        {
            _late = false;
            return true;
        }

        long now = Environment.TickCount64;
        if (now < _next) return false;
        _next = now + 1000;
        _watch.Watch(_paths);
        return !_watch.Unchanged(_paths, ref _seen) && Look(file);
    }

    // Not through Contain: a look at files that were written just now comes each second and makes nothing.
    private bool Look(NextFileWriter<T> file)
    {
        bool other = false;
        try
        {
            if (LookForAll()) other = _mirror.Step(_paths[1]!, _shared) == EnbSettingsMirror.Change.Taken;
            else _mirror.Forget();
            _told = false;
        }
        catch (Exception fault) when (IsOfTheFiles(fault)) { Tell(fault); }
        if (other) Now = taken(_paths[1]!, file.Read());
        return other;
    }

    // Both were changed in one second: what he changed here goes into what the other client wrote. One that is damaged is replaced by the other. What they were before (from) may be damaged too: then nobody knows what he changed, and all that he has counts.
    private static string Join(string from, string mine, string now)
    {
        if (Parse(now) is not JsonObject there) return mine;
        return Parse(mine) is JsonObject his ? EnbOwnFile<T>.Merge(Parse(from) as JsonObject, his, there)!.ToJsonString() : now;

        static JsonNode? Parse(string text)
        {
            try { return text.Length == 0 ? null : JsonNode.Parse(text); }
            catch (JsonException) { return null; }
        }
    }

    private bool LookForAll() => IsForAll = isForAll(SettingsScopes.Read(_scopes));

    // Told once, until it goes again.
    private void Contain(Func<bool> action)
    {
        try
        {
            action();
            _told = false;
        }
        catch (Exception fault) when (IsOfTheFiles(fault)) { Tell(fault); }
    }

    private static bool IsOfTheFiles(Exception fault) => fault is IOException or UnauthorizedAccessException or JsonException;

    private void Tell(Exception fault)
    {
        if (!_told) log("The settings for all characters: " + fault.Message);
        (_told, _seen) = (true, 0); // tried again, also when no file is written meanwhile
    }

    /// <summary>The program ends: what still waits is written, if it can be within that time.</summary>
    public void Finish(TimeSpan limit) => _file?.Finish(limit);

    public void Dispose() => _watch.Dispose();
}

/// <summary>Not in the original client: the route planner, the autopilot and the layout of the character who plays ("Navigation and UI layout").</summary>
internal sealed class NextCharacterFile(string folder, Action<string> log) : IDisposable
{
    private readonly NextSection<EnbCharacterInterfaceSettings> _section = new(folder, "navigation.json", static s => s.Navigation, static (s, all) => s with { Navigation = all }, static () => new(), static (_, read) => read, log);

    public EnbCharacterInterfaceSettings Now => _section.Now;

    public bool IsForAll => _section.IsForAll;
    public bool SetForAll(bool all) => _section.SetForAll(all);

    /// <summary>This character plays now, by the numbers the server has for him and his account.</summary>
    public void Begin(ulong account, ulong character) => _section.Begin(EnbCharacterInterfaceSettings.PathFor(account, character, Path.Combine(folder, "characters")));

    public void Keep(bool routePlanner, bool autoPilot)
    {
        if ((routePlanner, autoPilot) != (Now.RoutePlanner, Now.AutoPilot)) _section.Keep(new() { RoutePlanner = routePlanner, AutoPilot = autoPilot, LayoutProfile = Now.LayoutProfile });
    }

    /// <summary>The profile of the layout that he plays with; empty: Default.</summary>
    public void Keep(Guid layout)
    {
        if (layout != Now.LayoutProfile) _section.Keep(new() { RoutePlanner = Now.RoutePlanner, AutoPilot = Now.AutoPilot, LayoutProfile = layout });
    }

    /// <summary>Once a frame. True: another client has changed them.</summary>
    public bool Step() => _section.Step();
    public void Finish(TimeSpan limit) => _section.Finish(limit);
    public void Dispose() => _section.Dispose();
}

/// <summary>Not in the original client: the multibox options of the character who plays, the damage meter's among them ("Multibox settings"). THE ONE PLACE that writes them, whoever changes them.</summary>
internal sealed class NextMultiboxFile(string folder, Action<string> log) : IDisposable
{
    private readonly NextSection<EnbMultiboxOptions> _section = new(folder, "multibox.json", static s => s.Multibox, static (s, all) => s with { Multibox = all }, static () => new(), Taken, log);

    /// <summary>As they are now; another object with each change.</summary>
    public EnbMultiboxOptions Now => _section.Now;

    public bool IsForAll => _section.IsForAll;
    public bool SetForAll(bool all) => _section.SetForAll(all);

    /// <summary>Next's file: the account only as a number made of its name, and the number the character has in the session, as the server means it.</summary>
    internal static string PathFor(string folder, string server, string login, uint session, string kind = "multibox")
        => Path.Combine(folder, kind, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.ToUpperInvariant() + "/" + login.ToUpperInvariant())))[..16] + "-" + session + ".json");

    public void Begin(string server, string login, uint session) => _section.Begin(PathFor(folder, server, login, session));

    public void Keep(EnbMultiboxOptions now)
    {
        now = Within(now);
        if (now != Now) _section.Keep(now);
    }

    // The limits.
    private static EnbMultiboxOptions Within(EnbMultiboxOptions its) => its with
    {
        ShortcutButtons = Math.Clamp(its.ShortcutButtons, 0, 12), EncounterPauseSeconds = Math.Clamp(its.EncounterPauseSeconds, 1, 60),
        AutoFormation = Math.Clamp(its.AutoFormation, 0, 3), StationFollowDistance = Math.Clamp(its.StationFollowDistance, 1, 30),
        ReactorMessagePercent = its.ReactorMessageLevel,
    };

    // An old file has only "Show damage meter", which was the one switch then.
    private static EnbMultiboxOptions Taken(string path, EnbMultiboxOptions read)
    {
        if (read is { ShowDamageMeter: true, EnableDamageMeter: false } && !Names(path, nameof(EnbMultiboxOptions.EnableDamageMeter))) read = read with { EnableDamageMeter = true };
        return Within(read);
    }

    private static bool Names(string path, string option)
    {
        try
        {
            using var its = JsonDocument.Parse(File.ReadAllText(path));
            return its.RootElement.TryGetProperty(option, out _);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException) { return true; }
    }

    /// <summary>Once a frame. True: another client has changed them.</summary>
    public bool Step() => _section.Step();
    public void Finish(TimeSpan limit) => _section.Finish(limit);
    public void Dispose() => _section.Dispose();
}
