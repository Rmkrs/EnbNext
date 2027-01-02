using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.Assets;
using EnbNext.Installation;

namespace EnbNext.App;

/// <summary>Not in the original client: a section of the settings whose file somebody else reads and writes (retail's options, the tabs of the chat), where the player may have said that it is the same for all his characters (settings-scopes.json): then what stands for all
/// goes into the character's file, a change of it goes to all, and what another client changed comes from there within a second. The other sections, whose values Next keeps itself, are <see cref="NextSection{T}"/>.</summary> <param name="folder">Where startup.json
/// is.</param> <param name="section">The name of the file for all characters.</param> <param name="what">What it is, for the log.</param> <param name="isForAll">Whether the player has said so.</param> <param name="says">He says so, or not any more.</param>
internal sealed class NextSharedText(string folder, string section, string what, Func<SettingsScopes, bool> isForAll, Func<SettingsScopes, bool, SettingsScopes> says, Action<string> log) : IDisposable
{
    private readonly string _scopes = Path.Combine(folder, "settings-scopes.json"), _shared = Path.Combine(folder, "all-characters", section);
    private readonly EnbFileStampWatch _watch = new();
    private EnbSettingsMirror? _mirror;
    private string?[] _paths = [];
    private long _seen, _next;
    private bool _told;

    /// <summary>As last looked.</summary>
    public bool IsForAll { get; private set; }

    /// <summary>Another client has changed it: what he changed here and nobody has saved yet is put into his file now, before the other one's comes over it.</summary>
    public Action? Saves { get; set; }

    /// <summary>This character's file counts now, and nobody has read it for him yet. True: another one stands in it.</summary>
    public bool Begin(string own, EnbSettingsMirror mirror)
    {
        (_mirror, _paths, _next, IsForAll) = (mirror, [_scopes, own, _shared], 0, false);
        bool newer = false;
        Contain(() =>
        {
            if (LookForAll()) newer = mirror.Take(own, _shared);
            return true;
        });
        return newer;
    }

    /// <summary>Once a frame, and it looks once a second. True: another client has changed it.</summary>
    public bool Step()
    {
        if (_mirror is null || Environment.TickCount64 < _next) return false;
        _next = Environment.TickCount64 + 1000;
        _watch.Watch(_paths);
        return !_watch.Unchanged(_paths, ref _seen) && Look();
    }

    /// <summary>The same at once. Not through Contain: a look at files that were written just now comes each second and makes nothing.</summary>
    public bool Look()
    {
        if (_mirror is not { } mirror) return false;
        try
        {
            bool other = false;
            if (!LookForAll()) mirror.Forget();
            else
            {
                if (Saves is { } saves && mirror.HasNews(_shared)) saves();
                other = mirror.Step(_paths[1]!, _shared) == EnbSettingsMirror.Change.Taken;
            }

            _told = false;
            return other;
        }
        catch (Exception fault) when (IsOfTheFiles(fault))
        {
            Tell(fault);
            return false;
        }
    }

    /// <summary>All his characters have from now on what this one has; or each has his own again, which is at first what he has now. False: it could not be written, and is as it was.</summary>
    public bool SetForAll(bool all) => Contain(() =>
    {
        if (_mirror is not { } mirror) return false;
        if (all) mirror.Seed(_paths[1]!, _shared);
        else mirror.Forget();
        var scopes = new EnbOwnFile<SettingsScopes>(_scopes, static () => new(), log);
        if (!scopes.Write(says(scopes.Read(), all))) return false;
        (IsForAll, _next) = (all, 0);
        return true;
    });

    public void Leave() => _mirror = null;

    private bool LookForAll() => IsForAll = isForAll(SettingsScopes.Read(_scopes));

    private bool Contain(Func<bool> action)
    {
        try
        {
            bool done = action();
            _told = false;
            return done;
        }
        catch (Exception fault) when (IsOfTheFiles(fault))
        {
            Tell(fault);
            return false;
        }
    }

    private static bool IsOfTheFiles(Exception fault) => EnbDisk.IsOfTheDisk(fault) || fault is JsonException;

    // Told once, until it goes again.
    private void Tell(Exception fault)
    {
        if (!_told) log(what + " for all characters: " + fault.Message);
        (_told, _seen) = (true, 0); // tried again, also when no file is written meanwhile
    }

    public void Dispose() => _watch.Dispose();
}

/// <summary>Not in the original client: the tabs of the chat of the Modern UI, where they are the same for all characters ("Chat tabs"). Which tab he looks at, and where the windows of the chat stand, stay each character's own.</summary>
internal sealed class NextChatTabs(string folder, Action<string> log) : IDisposable
{
    private readonly NextSharedText _text = new(folder, "chat-tabs.json", "The tabs of the chat", static s => s.ChatTabs, static (s, all) => s with { ChatTabs = all }, log);

    public bool IsForAll => _text.IsForAll;
    public bool SetForAll(bool all) => _text.SetForAll(all);

    /// <summary>This character plays now, and the chat has not read his file yet.</summary>
    public void Begin(string own) => _text.Begin(own, new(new System.Text.UTF8Encoding(false), Merge, alone: EnbWholeFile.Alone));

    /// <summary>Once a frame. True: another client has changed them, and the chat has to read them again.</summary>
    public bool Step() => _text.Step();

    /// <summary>His session is over.</summary>
    public void Leave()
    {
        _text.Look(); // what was changed last
        _text.Leave();
    }

    //
    internal static string Merge(string shared, string? own)
    {
        if (own is null) return shared;
        try
        {
            if (JsonNode.Parse(own) is not JsonObject mine || JsonNode.Parse(shared) is not JsonObject theirs) return shared;
            mine["Tabs"] = theirs["Tabs"]?.DeepClone();
            if (mine["Active"] is JsonValue active && active.TryGetValue(out int index) && theirs["Tabs"] is JsonArray tabs && index >= tabs.Count) mine["Active"] = 0;
            return mine.ToJsonString();
        }
        catch (JsonException) { return shared; }
    }

    public void Dispose() => _text.Dispose();
}

/// <summary>Not in the original client: the options of Next that are one set for all characters anyway (Quality of Life in startup.json), and the backgrounds of the windows, when another client of the player has kept others: they hold here within a second, but not while he chooses here.</summary>
/// <param name="path">startup.json.</param>
internal sealed class NextSharedQuality(EnbHostWindow window, string path, Action<string> log) : IDisposable
{
    private readonly EnbStartupPreferencesFile _file = new(path, log);
    private readonly EnbFileStampWatch _watch = new();
    private readonly string?[] _paths = [path];
    // As this client read it at its start.
    private EnbNext.Presentation.EnbQualityOfLifeOptions? _there = window.Preferences.QualityOfLife;
    // "Quick Setup": as it stood there last, what is held here, and what this client chose and changed again so soon that it can still come back from there.
    private EnbNext.Presentation.EnbQuickSetup _setupThere = window.Preferences.QuickSetup ?? s_noSetup;
    private static readonly EnbNext.Presentation.EnbQuickSetup s_noSetup = new();
    private EnbNext.Presentation.EnbQuickSetup? _setup = window.Preferences.QuickSetup;
    private readonly List<(EnbNext.Presentation.EnbQuickSetup Was, long At)> _setupBefore = [];
    private long _setupSince, _heldSince;
    private Dictionary<string, double>? _groundsThere = window.Preferences.ModernBackgrounds, _grounds = window.Preferences.ModernBackgrounds;
    private long _groundsSince;
    private DateTime _read;
    private long _seen, _next;
    // What he had here before, for some seconds: what this client keeps is written behind its back, so when he chooses quickly an older choice of his own can stand there, which is nobody else's.
    private const long OwnMs = 5000;
    private readonly List<(EnbNext.Presentation.EnbQualityOfLifeOptions Was, long At)> _before = [];
    private EnbNext.Presentation.EnbQualityOfLifeOptions? _held = window.Preferences.QualityOfLife;

    /// <summary>Once a frame, and it looks once a second, but not while he tries something on a page of the options.</summary>
    public void Step()
    {
        long now = Environment.TickCount64;
        if (!ReferenceEquals(_held, window.Preferences.QualityOfLife))
        {
            // One that stood for longer is in the file since, and comes from there only when another client chose it again.
            if (_held is { } was && now - _heldSince < OwnMs) _before.Add((was, now));
            (_held, _heldSince) = (window.Preferences.QualityOfLife, now);
        }

        if (!ReferenceEquals(_setup, window.Preferences.QuickSetup))
        {
            if (_setup is { } was && now - _setupSince < OwnMs) _setupBefore.Add((was, now));
            (_setup, _setupSince) = (window.Preferences.QuickSetup, now);
        }

        if (!ReferenceEquals(_grounds, window.Preferences.ModernBackgrounds)) (_grounds, _groundsSince) = (window.Preferences.ModernBackgrounds, now);
        if (window.OnTrial || now < _next) return;
        _next = now + 1000;
        _watch.Watch(_paths);
        if (_watch.Unchanged(_paths, ref _seen)) return;
        // Each writing of it is a new file with its own time (EnbWholeFile, EnbOwnFile), so one that was read whole is not read again, though the watch says for some seconds that it is new.
        var written = File.GetLastWriteTimeUtc(path);
        if (written != _read) Look(written);
    }

    private void Look(DateTime written)
    {
        var there = _file.Read(_file.InPlay);
        if (_file.Found != EnbOwnFile<EnbStartupPreferences>.State.Whole)
        {
            _seen = 0; // held, or somebody writes it
            return;
        }

        // What this client itself has kept comes back from there too, and changes nothing.
        bool isAnother = there.QualityOfLife is { } its && its != _there;
        (_there, _read) = (there.QualityOfLife, written);
        TakeSetup(there);
        TakeGrounds(there.ModernBackgrounds);
        _before.RemoveAll(static b => Environment.TickCount64 - b.At > OwnMs);
        if (!isAnother || there.QualityOfLife == window.Preferences.QualityOfLife || _before.Exists(b => b.Was == there.QualityOfLife)) return;
        window.Take(p => p with { QualityOfLife = there.QualityOfLife });
        (_held, _heldSince) = (window.Preferences.QualityOfLife, 0);
    }

    // "Quick Setup" as another client kept it. The better graphics that were chosen with it come along.
    private void TakeSetup(EnbStartupPreferences there)
    {
        _setupBefore.RemoveAll(static b => Environment.TickCount64 - b.At > OwnMs);
        if (there.QuickSetup is not { Wish: null } setup || setup == _setupThere) return; // a wish is none of another client's choices
        var alike = _setupThere;
        _setupThere = setup;
        var mine = window.Preferences.QuickSetup ?? s_noSetup;
        if (setup == mine || _setupBefore.Exists(b => b.Was == setup)) return;
        var both = mine.Taking(setup, alike);
        if (both == mine) return;
        bool isChosen = both.IsModern != mine.IsModern;
        window.Take(p => p with { QuickSetup = setup, EnhancedGraphics = isChosen ? there.EnhancedGraphics : p.EnhancedGraphics });
        window.Change(p => p with { QuickSetup = both }); // and what this one has changed meanwhile is written
        (_setup, _setupSince) = (both, 0);
    }

    // So long after a choice here it is in the file, also when that was held for a moment.
    private const long WrittenWithin = 2000;

    // How solid the backgrounds of the windows are, window by window: what was changed in the file since the last look. What was chosen here just now is written first: what stands there then is the later one.
    private void TakeGrounds(Dictionary<string, double>? there)
    {
        var (before, mine) = (_groundsThere ?? [], window.Preferences.ModernBackgrounds ?? []);
        if (Environment.TickCount64 - _groundsSince < WrittenWithin)
        {
            // What was chosen here and stands there by now is where another client goes on from, also back to what was there before.
            Dictionary<string, double> seen = new(before);
            foreach (string name in before.Keys.Union((there ?? []).Keys))
                if (Of(there, name) is var its && its == Of(mine, name))
                    if (its is { } solid) seen[name] = solid;
                    else seen.Remove(name);
            (_groundsThere, _read, _seen) = (seen, default, 0);
            return;
        }

        _groundsThere = there;
        Dictionary<string, double> both = new(mine);
        bool changed = false;
        foreach (string name in before.Keys.Union((there ?? []).Keys))
        {
            double? now = Of(there, name);
            if (now == Of(before, name) || now == Of(mine, name)) continue;
            changed = true;
            if (now is { } solid) both[name] = solid;
            else both.Remove(name);
        }

        if (!changed) return;
        window.Take(p => p with { ModernBackgrounds = there });
        window.Change(p => p with { ModernBackgrounds = both });
        _grounds = both;
        static double? Of(Dictionary<string, double>? of, string name) => of is not null && of.TryGetValue(name, out double solid) ? solid : null;
    }

    public void Dispose() => _watch.Dispose();
}
