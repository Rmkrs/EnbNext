using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.App;

/// <summary>What a thing that is plugged into the host may know of it: who plays, where, and the window.</summary>
internal interface IEnbHostPlayer
{
    string Server { get; }
    /// <summary>Told to nobody and written nowhere as it is.</summary>
    string AccountName { get; }
    string CharacterName { get; }
    /// <summary>The number of the account, as the server gives it with the characters; the files of a character have it in their names.</summary>
    ulong Account { get; }
    /// <summary>The number of the character in that list.</summary>
    ulong Character { get; }
    /// <summary>"Tradesman", and the three levels together, as that list says it.</summary>
    string CharacterClass { get; }
    int CharacterLevel { get; }
    /// <summary>The group it was started with, and which of its members it is; null: with none.</summary>
    (Guid Group, Guid Member)? Launched { get; }
    /// <summary>It has started that group.</summary>
    bool LeadsLaunch { get; }
    EnbHostWindow Window { get; }
    bool Front { get; }
    /// <summary>The most pictures a second now.</summary>
    int PerSecond { get; }
    /// <summary>When the parts of the last turn ended.</summary>
    EnbTurnMarks Marks { get; }
    EnbNext.Net7.EnbHostNetwork Network { get; }
    /// <summary>He has given this key of Windows, with what is held down with it, to an action of the game.</summary>
    bool IsBound(byte key, SDL.SDL_Keymod held);
}

/// <summary>What Next has of its own in the game (<see cref="EnbOwnThings"/>), as the program gives it to the ported client: made with each session, stepped behind each turn, gone with the end of the session; and the files, choices and other clients of the player that stand
/// behind it. The windows and things themselves are named in EnbOwnThings alone.</summary> <param name="folder">Where startup.json is, and Next's other files beside it.</param> <param name="logs">The folder of the chat's logs, in the player's documents.</param> <param
/// name="music">The folder with the player's own music.</param> <param name="showFolder">Shows him a folder, in the program that Windows has for that.</param>
internal sealed class EnbHostOwnThings : IEnbHostFeature, IEnbOwnCommands, IEnbOwnScopes, IEnbQuickSetupHost, IDisposable
{
    private readonly IEnbHostPlayer _host;
    private readonly string _folder;
    private readonly Action<string> _log, _showFolder;
    private readonly NextMarkerFile _markers;
    private readonly NextTrackerFile _tracked;
    private readonly NextLockFile _locks;
    private readonly NextRouteFile _savedRoutes;
    private readonly NextAvoidedFile _avoided;
    private readonly NextRadioFile _radio;
    private readonly NextCharacterFile _character;
    private readonly NextMultiboxFile _multibox;
    private readonly NextChoices _choices;
    private readonly NextCharacters _characters;
    private readonly NextGameOptions _game;
    private readonly NextChatTabs _tabs;
    private readonly NextSharedQuality _quality;
    private readonly NextKeyFile _keys;
    private readonly NextDisplay _display;
    private readonly NextDisplayFile _displayFile;
    private readonly EnbUiLayoutProfiles _layout = new(null);
    private readonly NextLayoutFile _layoutFile;
    private readonly EnbOwnThingsHost _things;
    private readonly Guid _instance = Guid.NewGuid();
    private readonly Func<IEnbModernTextRenderer> _font;
    private IEnbModernTextRenderer? _ownFont;
    private EnbSClient? _client;
    private string _account = "", _name = "";
    private NextCircles? _circles;
    private MultiboxPeer? _bus;
    private Task _gone = Task.CompletedTask;
    private long _next;
    private bool _over, _ends;

    /// <param name="display">The window, the card, the textures and the better graphics of the host.</param>
    public EnbHostOwnThings(IEnbHostPlayer host, NextDisplay display, string folder, string logs, string music, Action<string> showFolder, Action<string> log, Action<string> setTitle, Func<IEnbModernTextRenderer> font, Func<Uri, string, string, IEnbInventoryBrowser>? browser)
    {
        (_host, _folder, _log, _font, _showFolder) = (host, folder, log, font, showFolder);
        _markers = new NextMarkerFile(folder, log);
        _tracked = new NextTrackerFile(folder, log);
        _locks = new NextLockFile(folder, log);
        _savedRoutes = new NextRouteFile(folder, log);
        _avoided = new NextAvoidedFile(folder, log);
        _radio = new NextRadioFile(folder, log);
        _character = new NextCharacterFile(folder, log);
        _multibox = new NextMultiboxFile(folder, log);
        _game = new NextGameOptions(folder, log);
        _tabs = new NextChatTabs(folder, log);
        _quality = new NextSharedQuality(host.Window, Path.Combine(folder, "startup.json"), log);
        _layoutFile = new NextLayoutFile(folder, log);
        _choices = new NextChoices(() => host.Window.Preferences, change => host.Window.Change(change), _character, _multibox, TakeCharacter);
        Options = new EnbNextOptions(_choices);
        _display = display;
        _displayFile = new NextDisplayFile(host.Window, Path.Combine(folder, "startup.json"), log);
        EnbControlKeysManager.Own = _keys = new NextKeyFile(folder, () => Options.Now.ModernUi, log); // before the first client reads its keys
        Lines = new EnbModernChatStore { HistoryPath = ChatFile(".history.jsonl"), LogDirectory = logs };
        _characters = new NextCharacters(Path.Combine(folder, "groups.json"), log, Say, static file => EnbOwnThings.Sound(file));
        var kept = new PlacesAndChoices(host.Window);
        _things = new EnbOwnThingsHost
        {
            Options = () => Options.Now,
            Scale = () => host.Window.Scale,
            Chosen = () => host.Window.ChosenScale,
            Front = () => host.Front,
            Places = kept,
            Choices = kept,
            Markers = _markers.Book,
            Tracked = _tracked.Book,
            Locks = _locks.Book,
            SavedRoutes = _savedRoutes.Book,
            Avoided = _avoided.Book,
            Lines = Lines,
            Music = () => (kept.Music.Combat, kept.Music.Races, music),
            OpenMusicFolder = ShowMusic,
            Stations = _radio,
            Radio = static () => new NextRadio(),
            OpenLogFolder = () => Show(logs, "the logs", []),
            ChatTabs = ChatFile(".json"),
            Layout = _layout,
            Scopes = this,
            Characters = _characters,
            Focus = () => Focus,
            Title = () => _name.Length == 0 ? "EnbNext" : "EnbNext: " + _name,
            SetTitle = setTitle,
            HasTitle = () => host.Window.HasTitle,
            Connection = () => host.Network.Connection,
            Circles = () => _circles,
            Browser = browser,
            Setup = this,
        };
    }

    // ---- "Quick Setup"

    private static readonly EnbQuickSetup s_setup = new();
    EnbQuickSetup IEnbQuickSetupHost.Kept { get => _host.Window.Preferences.QuickSetup ?? s_setup; set => _host.Window.Change(p => p with { QuickSetup = value }); }
    bool IEnbQuickSetupHost.IsForAll(string section) => IsForAll(section) == true;
    string IEnbQuickSetupHost.Character => FormattableString.Invariant($"{_host.Account}-{_host.Character}");

    // Of the player's own clients in a group the leader's asks, and of those that were started together the first.
    bool IEnbQuickSetupHost.MayAsk => (_host.Launched is null || _host.LeadsLaunch) && _client is { } client && (Box is not { Own.Count: > 0 } || client.IsGroupLeader());

    /// <summary>What the player chooses of Next's own, for the pages of the options and for whoever lives by one of them. THE ONE WAY to change one.</summary>
    public EnbNextOptions Options { get; }

    // With the two folders in it whose pieces play in those moments, so that he sees where they go.
    private void ShowMusic(string folder) => Show(folder, "the music", ["Combat", "Planet"]);

    private void Show(string folder, string what, ReadOnlySpan<string> kinds)
    {
        try
        {
            Directory.CreateDirectory(folder);
            foreach (string kind in kinds) Directory.CreateDirectory(Path.Combine(folder, kind));
            _showFolder(folder);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException) { _log("The folder of " + what + " could not be shown: " + fault.GetType().Name); }
    }

    public EnbModernChatStore Lines { get; }
    public EnbOwnThings? Things { get; private set; }
    /// <summary>The player's other clients.</summary>
    public NextMultibox? Box { get; private set; }
    /// <summary>Focus mode: this client large and the others as small pictures, or this one as one of these.</summary>
    public NextMultiboxFocus? Focus { get; private set; }
    private EnbToolsGpu? _label;

    // Per account and character (the number of the session, as the server means it), and the account only as a number made of its name.
    private Func<uint, string?> ChatFile(string end) => character => Path.Combine(_folder, "modern-chat", AccountKey + "-" + (uint)EnbHostLaunch.NumberOf(character) + end);
    private string AccountKey => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_account.ToUpperInvariant())))[..16];

    public bool Run(ReadOnlySpan<byte> line) => Things?.Run(line) == true;

    // Before any setting of the character is asked.
    public void OptionsRead(EnbOptionsManager options, EnbPlayerFolder player)
    {
        NextOldSettings.Take(_folder, player.Directory, _log);
        _game.Begin(options, player);
    }

    public void Session(EnbSClient client)
    {
        Leave();
        _client = client;
        EnbModernText.Renderer ??= _ownFont = _font(); // without one nothing of Next's is written
        _account = _host.Server + "/" + _host.AccountName;
        uint character = (uint)client.AvatarId;
        _name = _host.CharacterName;
        Lines.SetCharacter(character, _name);
        _character.Begin(_host.Account, _host.Character);
        _multibox.Begin(_host.Server, _host.AccountName, (uint)EnbHostLaunch.NumberOf(character));
        if (_things.ChatTabs(character) is { } tabs) _tabs.Begin(tabs);
        client.OwnOptions = Options;
        if (Launcher?.Launched is { } member) _displayFile.BeginMember(member.Group, member.Member);
        else _displayFile.Begin(_host.Account, _host.Character);
        client.OwnDisplay = _display;
        Things = new EnbOwnThings(client, _things);
        TakeCharacter();
        _things.SetTitle(_things.Title());
        Things.Play.WarpRoute.Log = Things.Play.Autopilot.Log = _log;
        Box = new NextMultibox(client, NextMultiboxPilot.Of(_host.Server, _host.AccountName, (uint)EnbHostLaunch.NumberOf(character), _name), _instance) { Play = Things.Play, Options = _multibox.Now, Log = _log };
        Things.Play.Damage.Changed = now => Options.Keep(Options.Kept with { Multibox = now }); // the button of the meter
        Things.Harvests = Box;
        _circles = new NextCircles(Box, new NextRemoteShortcuts(Path.ChangeExtension(NextMultiboxFile.PathFor(_folder, _host.Server, _host.AccountName, (uint)EnbHostLaunch.NumberOf(character)), "shortcuts.json"))); // Next's file
        client.OwnDeeds = Box;
        client.OwnEars = Box;
        _characters.Take(Box);
        Focus = new NextMultiboxFocus(_instance, _name, _host.Window, _host.Window.Preferences.FocusNameSize, _host.Window.Preferences.FocusHidesInterface)
        {
            KeepNameSize = size => _host.Window.Change(p => p with { FocusNameSize = size }),
            KeepHidesInterface = on => _host.Window.Change(p => p with { FocusHidesInterface = on }),
        };
    }

    /// <summary>The launch of a group in this client; null: there is none in this program.</summary>
    internal INextGroupLaunch? Launcher { get => _characters.Launcher; set => _characters.Launcher = value; }

    private unsafe void Say(string text)
    {
        fixed (byte* line = Encoding.Latin1.GetBytes(text + "\0")) _client?.AddChatMessage(0x13, line, false);
    }

    public bool? IsForAll(string section) => _client is null ? null : section switch
    {
        IEnbOwnScopes.Game => _game.IsForAll, IEnbOwnScopes.Navigation => _character.IsForAll, IEnbOwnScopes.Multibox => _multibox.IsForAll, IEnbOwnScopes.Chat => _tabs.IsForAll, _ => null,
    };

    public void SetForAll(string section, bool all)
    {
        if (IsForAll(section) is not { } now || now == all) return;
        if (section == IEnbOwnScopes.Chat) Things?.Modern?.Chat.Save(); // his tabs stand in his file first
        var (name, done) = section switch
        {
            IEnbOwnScopes.Game => ("Game options", _game.SetForAll(all)),
            IEnbOwnScopes.Navigation => ("Navigation and UI layout", _character.SetForAll(all)),
            IEnbOwnScopes.Multibox => ("Multibox settings", _multibox.SetForAll(all)),
            _ => ("Chat tabs", _tabs.SetForAll(all)),
        };
        if (done && all) Things?.Setup.Share(section);
        if (done) Say(name + (all ? " are now the same for all your characters." : " are now each character's own again."));
    }

    // The settings of the character who plays: with each session, so with another character too, and whenever the player or another of his clients has changed them (NextChoices).
    private void TakeCharacter()
    {
        if (Things is not { } things) return;
        things.TakeCharacter(_character.Now);
        TakeLayout();
    }

    // Another client of his may have saved another one; what he is at counts, and "Save" puts both together.
    private void TakeLayout()
    {
        if (_layout.Editing) return;
        _layout.OpenStore(_layoutFile, _character.Now.LayoutProfile, _character.Keep);
        if (_layout.Error is { } fault && fault != _layoutFault) _log(fault);
        _layoutFault = _layout.Error;
    }

    private string? _layoutFault;

    public void Before(EnbKernel kernel) => _display.Step();

    public void Behind(EnbKernel kernel)
    {
        _markers.Step();
        _tracked.Step();
        _locks.Step();
        _savedRoutes.Step();
        _avoided.Step();
        _radio.Step();
        _keys.Step();
        if (Things is not { } things)
        {
            if (_over) _game.Leave(); // his options are saved by now
            _over = false;
            return;
        }

        _displayFile.Step();
        if (_game.Step())
        {
            EnbTextStyleManager.Instance?.ReadFontOptions();
            things.Client.TakeChatColours();
        }

        _choices.Step();
        _quality.Step();
        if (_tabs.Step()) things.Modern?.Chat.Reload();
        if (!_layout.Editing && _layoutFile.Step()) TakeLayout();
        if (!ReferenceEquals(Box!.Options, _multibox.Now)) Box.Options = _multibox.Now;
        Join();
        _characters.Step();
        things.Step();
        Box!.Step();
        _circles!.Step();
        Focus!.Step();
    }

    /// <summary>A small picture takes nothing of the mouse for the game: a click on it makes it the large one.</summary>
    public bool Takes(in SDL.SDL_Event e) => Focus is { } focus && focus.Takes((SDL.SDL_EventType)e.type switch
    {
        SDL.SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED => NextFocusEvent.Activated,
        SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN => NextFocusEvent.ButtonDown,
        SDL.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP => NextFocusEvent.ButtonUp,
        SDL.SDL_EventType.SDL_EVENT_MOUSE_MOTION => NextFocusEvent.Moved,
        SDL.SDL_EventType.SDL_EVENT_MOUSE_WHEEL => NextFocusEvent.Wheel,
        _ => NextFocusEvent.Other,
    }, Environment.TickCount64);

    /// <summary>The name of who plays stands in a small picture.</summary>
    public bool Draws => Focus is { IsThumbnail: true };
    public void Draw(EnbGlApi gl, int width, int height) => (_label ??= new()).RenderFocusLabel(gl, width, height, _host.Window.Density, Focus!.Name, Focus.NameSize);

    public void LeaveCard(bool lost)
    {
        _label?.Deinitialize(lost);
        _label = null;
    }

    // The others are looked for when the player has that switched on, and once he is somewhere. Once a second.
    private void Join()
    {
        long now = Environment.TickCount64;
        if (now < _next) return;
        _next = now + 1000;
        var box = Box!;
        if (box.Options.Enabled == (_bus is not null)) return;
        if (_bus is not null) Part();
        else if (_gone.IsCompleted && box.Capture() is { } self) box.Bus = Focus!.Bus = _bus = new MultiboxPeer(Path.Combine(_folder, "multibox"), self);
    }

    /// <summary>Where the player's clients find each other.</summary>
    public string Others => Path.Combine(_folder, "multibox");

    private void Part()
    {
        if (Box is { } box) box.Bus = null;
        if (Focus is { } focus)
        {
            focus.Bus = null;
            focus.Step(); // the window is the player's again
        }
        if (_bus is { } bus) _gone = bus.DisposeAsync().AsTask();
        _bus = null;
    }

    /// <summary>The session ends; its client is still whole.</summary>
    public void Leaves(EnbSClient client)
    {
        if (ReferenceEquals(client, _client)) Leave();
    }

    private void Leave()
    {
        if (_client is not { } client) return;
        (_client, _over) = (null, true);
        Part();
        if (ReferenceEquals(client.OwnDeeds, Box)) client.OwnDeeds = null;
        if (ReferenceEquals(client.OwnEars, Box)) client.OwnEars = null;
        if (ReferenceEquals(client.OwnOptions, Options)) client.OwnOptions = null;
        if (ReferenceEquals(client.OwnDisplay, _display)) client.OwnDisplay = null;
        if (!_ends) _displayFile.Leave(); // with the end of the program the window stays where it is
        if (Box is { } box) box.Play = null;
        (Box, Focus) = (null, null);
        _circles = null;
        _characters.Take(null);
        var things = Things;
        Things = null;
        _name = "";
        try { things?.Leave(); }
        finally
        {
            _tabs.Leave();
            _things.SetTitle(_things.Title());
        }
    }

    /// <summary>His files, one after the other within what there is; then what was said goes to the thread that writes, and that is waited for.</summary>
    public void Keep(TimeSpan limit)
    {
        long until = Environment.TickCount64 + (long)limit.TotalMilliseconds;
        TimeSpan Left() => TimeSpan.FromMilliseconds(Math.Max(0, until - Environment.TickCount64));
        _ends = true;
        _host.Window.Cancel();
        _host.Window.Capture();
        _displayFile.Finish(Left());
        _markers.Finish(Left());
        _tracked.Finish(Left());
        _locks.Finish(Left());
        _savedRoutes.Finish(Left());
        _avoided.Finish(Left());
        _radio.Finish(Left());
        _character.Finish(Left());
        _multibox.Finish(Left());
        _keys.Finish(Left());
        limit = Left();
        Things?.Modern?.Chat.Save();
        Lines.Update();
        if (!EnbFileWriteQueue.Flush(limit)) return;
        Lines.Update(); // what came while the thread had the lines before it
        EnbFileWriteQueue.Flush(limit);
    }

    public void End(TimeSpan limit)
    {
        long began = Environment.TickCount64;
        Leave();
        _markers.Step();
        _tracked.Step();
        _locks.Step();
        _savedRoutes.Step();
        _avoided.Step();
        _radio.Step();
        _game.Leave();
        _game.Dispose();
        if (ReferenceEquals(EnbControlKeysManager.Own, _keys)) EnbControlKeysManager.Own = null;
        _character.Dispose();
        _layoutFile.Dispose();
        _tabs.Dispose();
        _quality.Dispose();
        _multibox.Dispose();
        Lines.Dispose();
        if (!EnbFileWriteQueue.Flush(limit)) _log("SHUTDOWN: the lines of the chat are not all written.");
        limit -= TimeSpan.FromMilliseconds(Environment.TickCount64 - began);
        if (limit < TimeSpan.Zero) limit = TimeSpan.Zero;
        if (_ownFont is { } font && ReferenceEquals(EnbModernText.Renderer, font)) EnbModernText.Renderer = null;
        (_ownFont as IDisposable)?.Dispose();
        _ownFont = null;
        if (!_gone.Wait(limit)) _log("SHUTDOWN: the way to the player's other clients is left behind.");
    }

    public void Dispose() => End(TimeSpan.Zero);

    // The places, sizes and choices of Next's windows among the choices of startup.json, by the names they have there: "Inventory" is ModernInventoryX and so on, and a size is Width and Height, or Width and Rows.
    private sealed class PlacesAndChoices(EnbHostWindow window) : IEnbOwnPlaces, IEnbOwnChoices
    {
        private EnbStartupPreferences Now => window.Preferences;

        private static (double? X, double? Y) Read(EnbStartupPreferences p, string name, bool size) => (name, size) switch
        {
            ("Inventory", false) => (p.ModernInventoryX, p.ModernInventoryY),
            ("Friends", false) => (p.ModernFriendsX, p.ModernFriendsY),
            ("Guild", false) => (p.ModernGuildX, p.ModernGuildY),
            ("Finder", false) => (p.ModernFinderX, p.ModernFinderY),
            ("Log", false) => (p.ModernLogX, p.ModernLogY),
            ("Terminal", false) => (p.ModernTerminalX, p.ModernTerminalY),
            ("Local", false) => (p.ModernLocalX, p.ModernLocalY),
            ("Local", true) => (p.ModernLocalWidth, p.ModernLocalRows),
            ("LocalStation", false) => (p.ModernLocalStationX, p.ModernLocalStationY),
            ("LocalStation", true) => (p.ModernLocalStationWidth, p.ModernLocalStationRows),
            ("Wiki", false) => (p.ModernWikiX, p.ModernWikiY),
            ("Database", false) => (p.ModernDatabaseX, p.ModernDatabaseY),
            ("WikiTab", false) => (p.ModernWikiTabX, p.ModernWikiTabY),
            ("DatabaseTab", false) => (p.ModernDatabaseTabX, p.ModernDatabaseTabY),
            ("Database", true) => (p.ModernDatabaseWidth, p.ModernDatabaseHeight),
            ("Page", false) => (p.ModernPageX, p.ModernPageY),
            ("Wiki", true) => (p.ModernWikiWidth, p.ModernWikiHeight),
            ("Page", true) => (p.ModernPageWidth, p.ModernPageHeight),
            ("Map", false) => (p.ModernMapX, p.ModernMapY),
            ("Map", true) => (p.ModernMapWidth, p.ModernMapHeight),
            ("Galaxy", false) => (p.ModernGalaxyX, p.ModernGalaxyY),
            ("Galaxy", true) => (p.ModernGalaxyWidth, p.ModernGalaxyHeight),
            ("Equipment", false) => (p.ModernEquipmentX, p.ModernEquipmentY),
            ("Skills", false) => (p.ModernSkillsX, p.ModernSkillsY),
            ("Missions", false) => (p.ModernMissionsX, p.ModernMissionsY),
            ("Factions", false) => (p.ModernFactionsX, p.ModernFactionsY),
            ("Commands", false) => (p.ModernCommandsX, p.ModernCommandsY),
            ("Options", false) => (p.ModernOptionsX, p.ModernOptionsY),
            ("Characters", false) => (p.ModernCharactersX, p.ModernCharactersY),
            ("Meter", false) => (p.ModernMeterX, p.ModernMeterY),
            ("Talk", false) => (p.ModernTalkX, p.ModernTalkY),
            ("Trade", false) => (p.ModernTradeX, p.ModernTradeY),
            ("Loot", false) => (p.ModernLootX, p.ModernLootY),
            ("Vendor", false) => (p.ModernVendorX, p.ModernVendorY),
            ("Music", false) => (p.ModernMusicX, p.ModernMusicY),
            ("Items", false) => (p.ModernItemsX, p.ModernItemsY),
            ("StationMap", false) => (p.ModernStationMapX, p.ModernStationMapY),
            ("Vault", false) => (p.ModernVaultX, p.ModernVaultY),
            ("Items", true) => (p.ModernItemsWidth, p.ModernItemsHeight),
            ("WaypointArrow", false) => (p.WaypointArrowX, p.WaypointArrowY),
            ("MissionTracker", false) => (p.MissionTrackerX, p.MissionTrackerY),
            ("Clock", false) => (p.ClockX, p.ClockY),
            ("Stopwatch", false) => (p.StopwatchX, p.StopwatchY),
            ("Clock", true) => (p.ClockSize, p.ClockSize),
            ("Stopwatch", true) => (p.StopwatchSize, p.StopwatchSize),
            _ => (null, null),
        };

        private static EnbStartupPreferences Write(EnbStartupPreferences p, string name, bool size, double x, double y) => (name, size) switch
        {
            ("Inventory", false) => p with { ModernInventoryX = x, ModernInventoryY = y },
            ("Friends", false) => p with { ModernFriendsX = x, ModernFriendsY = y },
            ("Guild", false) => p with { ModernGuildX = x, ModernGuildY = y },
            ("Finder", false) => p with { ModernFinderX = x, ModernFinderY = y },
            ("Log", false) => p with { ModernLogX = x, ModernLogY = y },
            ("Terminal", false) => p with { ModernTerminalX = x, ModernTerminalY = y },
            ("Local", false) => p with { ModernLocalX = x, ModernLocalY = y },
            ("Local", true) => p with { ModernLocalWidth = x, ModernLocalRows = y },
            ("LocalStation", false) => p with { ModernLocalStationX = x, ModernLocalStationY = y },
            ("LocalStation", true) => p with { ModernLocalStationWidth = x, ModernLocalStationRows = y },
            ("Wiki", false) => p with { ModernWikiX = x, ModernWikiY = y },
            ("Database", false) => p with { ModernDatabaseX = x, ModernDatabaseY = y },
            ("WikiTab", false) => p with { ModernWikiTabX = x, ModernWikiTabY = y },
            ("DatabaseTab", false) => p with { ModernDatabaseTabX = x, ModernDatabaseTabY = y },
            ("Database", true) => p with { ModernDatabaseWidth = x, ModernDatabaseHeight = y },
            ("Page", false) => p with { ModernPageX = x, ModernPageY = y },
            ("Wiki", true) => p with { ModernWikiWidth = x, ModernWikiHeight = y },
            ("Page", true) => p with { ModernPageWidth = x, ModernPageHeight = y },
            ("Map", false) => p with { ModernMapX = x, ModernMapY = y },
            ("Map", true) => p with { ModernMapWidth = x, ModernMapHeight = y },
            ("Galaxy", false) => p with { ModernGalaxyX = x, ModernGalaxyY = y },
            ("Galaxy", true) => p with { ModernGalaxyWidth = x, ModernGalaxyHeight = y },
            ("Equipment", false) => p with { ModernEquipmentX = x, ModernEquipmentY = y },
            ("Skills", false) => p with { ModernSkillsX = x, ModernSkillsY = y },
            ("Missions", false) => p with { ModernMissionsX = x, ModernMissionsY = y },
            ("Factions", false) => p with { ModernFactionsX = x, ModernFactionsY = y },
            ("Commands", false) => p with { ModernCommandsX = x, ModernCommandsY = y },
            ("Options", false) => p with { ModernOptionsX = x, ModernOptionsY = y },
            ("Characters", false) => p with { ModernCharactersX = x, ModernCharactersY = y },
            ("Meter", false) => p with { ModernMeterX = x, ModernMeterY = y },
            ("Talk", false) => p with { ModernTalkX = x, ModernTalkY = y },
            ("Trade", false) => p with { ModernTradeX = x, ModernTradeY = y },
            ("Loot", false) => p with { ModernLootX = x, ModernLootY = y },
            ("Vendor", false) => p with { ModernVendorX = x, ModernVendorY = y },
            ("Music", false) => p with { ModernMusicX = x, ModernMusicY = y },
            ("Items", false) => p with { ModernItemsX = x, ModernItemsY = y },
            ("StationMap", false) => p with { ModernStationMapX = x, ModernStationMapY = y },
            ("Vault", false) => p with { ModernVaultX = x, ModernVaultY = y },
            ("Items", true) => p with { ModernItemsWidth = x, ModernItemsHeight = y },
            ("WaypointArrow", false) => p with { WaypointArrowX = x, WaypointArrowY = y },
            ("MissionTracker", false) => p with { MissionTrackerX = x, MissionTrackerY = y },
            ("Clock", false) => p with { ClockX = x, ClockY = y },
            ("Stopwatch", false) => p with { StopwatchX = x, StopwatchY = y },
            ("Clock", true) => p with { ClockSize = x },
            ("Stopwatch", true) => p with { StopwatchSize = x },
            _ => p, // it is where it opens: EnbOwnThingsTests names those that have no place
        };

        private EnbUiPoint? Point(string name, bool size) => Read(Now, name, size) is ({ } x, { } y) ? new(x, y) : null;
        public EnbUiPoint? PlaceOf(string name) => Point(name, false);
        public EnbUiPoint? SizeOf(string name) => Point(name, true);
        public void Moved(string name, EnbUiPoint at) => window.Change(p => Write(p, name, false, at.X, at.Y));
        public void Resized(string name, EnbUiPoint size) => window.Change(p => Write(p, name, true, size.X, size.Y));

        public (bool Open, double Opacity, int Columns) Local
        {
            get => (Now.ModernLocalOpen == true, Now.ModernLocalOpacity ?? 1, Now.ModernLocalColumns ?? 0);
            set => window.Change(p => p with { ModernLocalOpen = value.Open, ModernLocalOpacity = value.Opacity, ModernLocalColumns = value.Columns });
        }

        public (int Names, bool Coordinates, double Solid) Map
        {
            get => (Now.ModernMapNames, Now.ModernMapPointerCoordinates, EnbStartupPreferences.Solid(Now.ModernMapSeeThrough, Now.ModernMapSolid));
            set => window.Change(p => p with { ModernMapNames = value.Names, ModernMapPointerCoordinates = value.Coordinates, ModernMapSeeThrough = value.Solid < 1, ModernMapSolid = value.Solid });
        }

        public (bool IsList, int By, bool Down) Hold
        {
            get => (Now.ModernInventoryList, Now.ModernInventorySort, Now.ModernInventorySortDown);
            set => window.Change(p => p with { ModernInventoryList = value.IsList, ModernInventorySort = value.By, ModernInventorySortDown = value.Down });
        }

        public (bool IsList, int By, bool Down) Vault
        {
            get => (Now.ModernVaultList, Now.ModernVaultSort, Now.ModernVaultSortDown);
            set => window.Change(p => p with { ModernVaultList = value.IsList, ModernVaultSort = value.By, ModernVaultSortDown = value.Down });
        }

        public (double Solid, bool IsFlat) Galaxy
        {
            get => (EnbStartupPreferences.Solid(Now.ModernGalaxySeeThrough, Now.ModernGalaxySolid), Now.ModernGalaxySchematic);
            set => window.Change(p => p with { ModernGalaxySeeThrough = value.Solid < 1, ModernGalaxySolid = value.Solid, ModernGalaxySchematic = value.IsFlat });
        }

        public Dictionary<string, double>? Grounds
        {
            get => Now.ModernBackgrounds;
            set => window.Change(p => p with { ModernBackgrounds = value });
        }

        public double? TalkText
        {
            get => Now.ModernDialogueTextScale;
            set => window.Change(p => p with { ModernDialogueTextScale = value });
        }

        public (bool Combat, int Races) Music
        {
            get => (Now.MusicCombat ?? true, Now.MusicRaces ?? 0);
            set => window.Change(p => p with { MusicCombat = value.Combat, MusicRaces = value.Races });
        }
    }
}
