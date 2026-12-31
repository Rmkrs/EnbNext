using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using SDL;

namespace EnbNext.App;

/// <summary>What this session has said to the log, for a report: the last of it, at most <see cref="Most"/> letters.</summary>
internal sealed class EnbHostTranscript(Action<string> log)
{
    internal const int Most = 256 * 1024;
    private readonly StringBuilder _said = new();

    /// <summary>From any thread.</summary>
    public void Say(string line)
    {
        log(line);
        lock (_said)
        {
            _said.Append(DateTime.UtcNow.ToString("HH:mm:ss.fff ", CultureInfo.InvariantCulture)).Append(line).Append('\n');
            if (_said.Length > Most) _said.Remove(0, _said.Length - Most / 2);
        }
    }

    public string Text { get { lock (_said) return _said.ToString(); } }
}

/// <summary>What the ported client tells others about the game: the reports about lag to the developer, with "/report", and what the player's friends see on Discord. Both ask for it on the client's thread, behind its turn; a turn in which nothing is another makes nothing.</summary>
internal sealed unsafe class EnbHostTold : IEnbHostFeature, IEnbOwnCommands, IEnbReportedClient, IEnbPresentClient
{
    /// <summary>What it has of the program.</summary>
    internal sealed record Places
    {
        public required HttpClient Http { get; init; }
        /// <summary>For the recordings, which take longer than any limit of the other one.</summary>
        public required HttpClient Recordings { get; init; }
        public required string Address { get; init; }
        /// <summary>Where a report waits that could not be sent.</summary>
        public required string Waiting { get; init; }
        public required Func<DiscordPresenceClient> Discord { get; init; }
        public required EnbHostTranscript Said { get; init; }
        /// <summary>The last minutes; null: with --record.</summary>
        public NextBlackBox? Box { get; init; }
        /// <summary>Where a file of them goes.</summary>
        public required string Saved { get; init; }
        public required Action<string> ShowFolder { get; init; }
    }

    private const int Notice = 0x13;
    private static readonly Encoding s_letters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
    private static readonly byte* s_combat = EnbInternedText.Intern("RPGInfo.CombatLevel"u8), s_trade = EnbInternedText.Intern("RPGInfo.TradeLevel"u8), s_explore = EnbInternedText.Intern("RPGInfo.ExploreLevel"u8);
    private static readonly EnbQualityOfLifeOptions s_none = new();

    private readonly IEnbHostPlayer _host;
    private readonly EnbHostOwnThings _own;
    private readonly IEnbHostSurface _surface;
    private readonly Places _places;
    private readonly EnbHostReports _reports;
    private readonly NextBlackBoxSaver _box;
    private readonly EnbHostPresence _presence;
    private readonly NextSharedPresence _shared;
    private EnbSClient? _client;
    private (int, bool) _placeRead;
    private string? _place;

    public EnbHostTold(IEnbHostPlayer host, EnbHostOwnThings own, IEnbHostSurface surface, Places places)
    {
        (_host, _own, _surface, _places) = (host, own, surface, places);
        _reports = new(this, places.Http, places.Address, places.Waiting, static () => Environment.TickCount64, static () => DateTime.UtcNow, places.Box, new(places.Recordings, places.Address, places.Waiting, static () => DateTime.UtcNow, places.Said.Say));
        _box = new(places.Box, places.Saved, () => Options.BlackBox, (text, clicked) =>
        {
            if (clicked is not null && HasLinks) SayWithLink(text, clicked);
            else Say(text);
        }, places.ShowFolder, places.Said.Say);
        _presence = new(this, () => host.Window.Preferences.DiscordPresence, places.Discord, static () => Environment.TickCount64, static () => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        _shared = new(() => own.Box, () => _presence.Place, own.Others, _presence.Part, static () => Environment.TickCount64);
        _presence.Together = _shared.Show;
    }

    private EnbQualityOfLifeOptions Options => _host.Window.Preferences.QualityOfLife ?? s_none;

    public void Session(EnbSClient client)
    {
        (_client, _placeRead, _place) = (client, default, null);
        client.OwnReport = AskForReport;
    }

    public void Leaves(EnbSClient client)
    {
        if (!ReferenceEquals(client, _client)) return;
        _client = null;
        _presence.Update();
    }

    public void Behind(EnbKernel kernel)
    {
        _reports.Turn(_host.Marks);
        if (CanSay) _box.Turn();
        _presence.Turn();
    }

    public void End(TimeSpan limit)
    {
        _client = null;
        _reports.End();
        Task.WhenAll(_shared.End(), _presence.End()).Wait(limit);
    }

    public bool Run(ReadOnlySpan<byte> line)
    {
        line = line.Trim((byte)' ');
        if (Ascii.EqualsIgnoreCase(line, "/blackbox"u8)) _box.Save();
        else if (Ascii.EqualsIgnoreCase(line, "/report"u8)) AskForReport();
        else return false;
        return true;
    }

    /// <summary>Ctrl+F12 saves the last minutes, unless the player has given it to an action of the game.</summary>
    public bool Takes(in SDL_Event e)
    {
        const SDL_Keymod Others = SDL_Keymod.SDL_KMOD_SHIFT | SDL_Keymod.SDL_KMOD_ALT;
        if ((SDL_EventType)e.type != SDL_EventType.SDL_EVENT_KEY_DOWN || e.key.scancode != SDL_Scancode.SDL_SCANCODE_F12 || (e.key.mod & SDL_Keymod.SDL_KMOD_CTRL) == 0 || (e.key.mod & Others) != 0 || !CanSay || _host.IsBound(0x7B, e.key.mod)) return false;
        if (!e.key.repeat) _box.Save();
        return true;
    }

    /// <summary>"/report"; and "Send a report to the developer" of the help.</summary>
    public void AskForReport() => _reports.Ask();

    // ---- what the client does now

    private EnbSClient? There => _client is { HasParts: true, IsLoading: false, IsConnectionLost: false, PlayerObjectId: not 0 } client ? client : null;

    bool IEnbPresentClient.IsPlaying => _client is not null;
    public bool IsThere => There is not null;
    public bool IsDocked => _client is IEnbInterfaceClient { IsStationShown: true };
    public string? Class => _host.CharacterClass;
    public string? Name => _host.CharacterName;

    /// <summary>The name of the place, as the server gave it last.</summary>
    public string? Place
    {
        get
        {
            if (_client is not { } client) return null;
            var galaxy = client.Galaxy12A0;
            var now = galaxy == null ? default : (galaxy->Place7C, true);
            if (now == _placeRead) return _place;
            _placeRead = now;
            return _place = galaxy == null ? null : EnbNextGalaxy.TextOf(galaxy->SectorAC.CStr());
        }
    }

    /// <summary>The three levels together; until the server has told them, what the list of the characters said.</summary>
    public int Level
    {
        get
        {
            if (_client?.GetPlayerObject() is not { } player || player.AuxDataTree == null) return _host.CharacterLevel;
            int level = LevelOf(player, s_combat) + LevelOf(player, s_trade) + LevelOf(player, s_explore);
            return level > 0 ? level : _host.CharacterLevel;
        }
    }

    private static int LevelOf(EnbClientGameObject player, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var value = EnbAuxDataTrees.FindValidValue<int>(player.AuxDataTree, &key);
        return value != null ? Math.Max(0, value->Value) : 0;
    }

    // ---- the reports

    bool IEnbReportedClient.IsPlaying => There is not null;
    public bool IsInFront => _host.Front;
    // Another station, or out of one, is another place for the monitor.
    public int Station
    {
        get
        {
            if (!IsDocked) return 0;
            var galaxy = _client!.Galaxy12A0;
            return galaxy == null || galaxy->Place7C == 0 ? 1 : galaxy->Place7C;
        }
    }

    public int FrameRateCap => _host.PerSecond;
    public bool WantsReports => Options.LagReports;
    public bool SendsUnasked => Options.LagReportsAutomatic;
    public bool KeepsLast => Options.BlackBox;
    public bool SendsLastUnasked => Options.BlackBoxAutomatic;
    public bool HasLinks => _own.Things?.Modern is not null;
    public bool CanSay => _client is { HasParts: true };
    public void Say(string text) => _client!.AddChatMessage(Notice, s_letters.GetBytes(text), false);

    public void SayWithLink(string text, Action clicked)
    {
        Say(text);
        _own.Things?.Modern?.Chat.AddLink(text, clicked);
    }

    public void Log(string text) => _places.Said.Say(text);

    /// <summary>The same, but the two times of the drawing, which the ported client does not have apart. The names are taken out of all of it (<see cref="EnbLagReport.Package"/>).</summary>
    public (JsonObject Summary, List<(string Name, string Text)> Files, List<string?> Names) Gather(EnbLagMonitor monitor, EnbLagDetection found, bool unasked)
    {
        var kept = _host.Window.Preferences;
        var (fps, hitches, worst) = monitor.LastMinute();
        DateTime started;
        using (var process = Process.GetCurrentProcess()) started = process.StartTime.ToUniversalTime();
        var summary = new JsonObject
        {
            ["format"] = 1,
            ["createdAtUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["client"] = new JsonObject
            {
                ["version"] = typeof(EnbHostTold).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
                ["runtime"] = RuntimeInformation.FrameworkDescription,
                ["process"] = RuntimeInformation.ProcessArchitecture.ToString(),
                ["uptimeSeconds"] = (long)(DateTime.UtcNow - started).TotalSeconds,
                ["diagnosticFiles"] = DiagnosticFiles.Enabled,
            },
            ["trigger"] = new JsonObject
            {
                ["kind"] = found.Kind switch { EnbLagKind.LowFrameRate => "low-frame-rate", EnbLagKind.Stutter => "stutter", EnbLagKind.Freeze => "freeze", _ => "manual" },
                ["summary"] = found.Summary,
                ["automatic"] = unasked,
                ["detectedAtUtc"] = found.DetectedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            },
            ["game"] = new JsonObject
            {
                ["sector"] = Place,
                ["docked"] = IsDocked,
                ["profession"] = Class,
                ["level"] = Level,
                ["interface"] = Options.ModernUi ? "modern" : "classic",
                ["server"] = kept.Server,
                ["multiboxClients"] = (_own.Box?.Bus?.Peers.Length ?? 0) + 1,
            },
            ["performance"] = new JsonObject
            {
                ["lastMinuteFramesPerSecond"] = Math.Round(fps, 1),
                ["lastMinuteHitches"] = hitches,
                ["lastMinuteWorstFrameMs"] = Math.Round(worst, 1),
                ["frameRateCap"] = FrameRateCap,
                ["managedHeapMegabytes"] = GC.GetTotalMemory(false) / (1024 * 1024),
                ["workingSetMegabytes"] = Environment.WorkingSet / (1024 * 1024),
                ["garbageCollections"] = new JsonArray(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)),
            },
            ["system"] = Computer(),
            ["settings"] = JsonSerializer.SerializeToNode(kept with { SoundSettingsOwner = null }),
        };
        string said = _places.Said.Text;
        List<(string, string)> files =
        [
            ("timeline.csv", monitor.TimelineCsv()),
            ("frames.csv", monitor.FramesCsv()),
            ("session.log", said),
            ("issues.txt", string.Join('\n', said.Split('\n').Where(static l => l.Contains("FAULT", StringComparison.Ordinal)))),
        ];
        List<string?> names = [_host.AccountName, _host.CharacterName, .. _host.CharacterName.Split(' '), Environment.UserName, Environment.MachineName, .. (_own.Box?.Bus?.Peers ?? []).Select(static p => p.Name)];
        return (summary, files, names);
    }

    private JsonObject Computer()
    {
        var adapters = new JsonArray();
        string? used = null;
        try
        {
            long? card = _surface.Card.Card;
            foreach (var (_, name, id) in _surface.Card.Cards())
            {
                if (id == card) used = name;
                adapters.Add(new JsonObject { ["name"] = name, ["used"] = id == card });
            }
        }
        catch (Exception fault) { adapters.Add("unavailable: " + fault.Message); }
        var displays = new JsonArray();
        var display = _surface.Display;
        try
        {
            var current = display.Screen.Id;
            foreach (var screen in display.Screens) displays.Add(new JsonObject { ["width"] = screen.PixelWidth, ["height"] = screen.PixelHeight, ["scale"] = Math.Round(screen.Scale, 2), ["game"] = screen.Id == current });
        }
        catch (Exception fault) { displays.Add("unavailable: " + fault.Message); }
        return new JsonObject
        {
            ["os"] = RuntimeInformation.OSDescription,
            ["cpu"] = EnbLagReport.Processor(),
            ["logicalProcessors"] = Environment.ProcessorCount,
            ["memoryMegabytes"] = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024),
            ["graphics"] = used ?? CrashFile.Card,
            ["graphicsContext"] = CrashFile.Card,
            ["adapters"] = adapters,
            ["displays"] = displays,
            ["window"] = new JsonObject { ["width"] = display.PixelWidth, ["height"] = display.PixelHeight, ["scale"] = Math.Round(display.Scale, 2), ["fullscreen"] = display.State == EnbWindowState.FullScreen, ["maximized"] = display.State == EnbWindowState.Maximized },
        };
    }
}
