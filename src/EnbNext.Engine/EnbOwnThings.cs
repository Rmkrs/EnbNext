using System.Diagnostics;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Net7;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What is kept of the choices the player makes in Next's windows themselves.</summary>
internal interface IEnbOwnChoices
{
    (bool Open, double Opacity, int Columns) Local { get; set; }
    (int Names, bool Coordinates, double Solid) Map { get; set; }
    (double Solid, bool IsFlat) Galaxy { get; set; }
    /// <summary>How solid the backgrounds of the windows are, by their names (<see cref="EnbOwnGrounds"/>); null: nothing was chosen.</summary>
    Dictionary<string, double>? Grounds { get; set; }
    /// <summary>The hold and the vault: as a list, the column it is in the order of, turned round (<see cref="EnbOwnStock.View"/>).</summary>
    (bool IsList, int By, bool Down) Hold { get; set; }
    (bool IsList, int By, bool Down) Vault { get; set; }
    /// <summary>How large the text of a talk is; null: as it is made.</summary>
    double? TalkText { get; set; }
    /// <summary>Combat music may take over; whose music plays (0: that of the player's own race).</summary>
    (bool Combat, int Races) Music { get; set; }
}

/// <summary>Whether a section of the settings is one set for all characters of the player, or each character's own: the multibox menu and the window of the options in the Modern UI ask and set it here.</summary>
internal interface IEnbOwnScopes
{
    /// <summary>The sections, by name.</summary>
    const string Game = "game", Navigation = "navigation", Multibox = "multibox", Chat = "chat";

    /// <summary>null: nobody plays, or there is no such section.</summary>
    bool? IsForAll(string section);
    void SetForAll(string section, bool all);
}

/// <summary>Focus mode of several clients, for the menu of multibox: one client large and the others as small pictures with their names (NextMultiboxFocus).</summary>
internal interface IEnbOwnFocus
{
    const int SmallestName = 12, BiggestName = 40;
    bool IsOn { get; }
    int NameSize { get; }
    /// <summary>In space the small pictures show no interface: of this client, or while it runs of all.</summary>
    bool HidesInterface { get; }
    /// <summary>This client is a small picture that shows none.</summary>
    bool IsHidden { get; }
    void Set(bool on);
    /// <summary>Seen at once in every client, and kept for the next time.</summary>
    void SetHidesInterface(bool on);
    /// <summary>Seen at once in every client, and kept for the next time.</summary>
    void SetNameSize(int size);
    /// <summary>The same while the player still looks for the size: it is kept with <see cref="KeepSize"/>.</summary>
    void ShowNameSize(int size);
    void KeepSize();
}

/// <summary>What Next's own things in the game want of the host.</summary>
internal sealed class EnbOwnThingsHost
{
    /// <summary>What the player has chosen, as it is now: the same object while nothing of it is another.</summary>
    public required Func<EnbQualityOfLifeOptions> Options { get; init; }
    /// <summary>Pixels for one unit of the interface.</summary>
    public required Func<double> Scale { get; init; }
    /// <summary>The same as far as the player chose it himself; 1 when it is the screen's, or that of a small picture of focus mode.</summary>
    public Func<double> Chosen { get; init; } = static () => 1;
    /// <summary>The window of the game is in front.</summary>
    public required Func<bool> Front { get; init; }
    public required IEnbOwnPlaces Places { get; init; }
    public required IEnbOwnChoices Choices { get; init; }
    /// <summary>The player's markers and the lines of the chat, which are the same in each session.</summary>
    public required EnbWaypointBook Markers { get; init; }
    /// <summary>The missions each of his characters follows.</summary>
    public required EnbTrackedBook Tracked { get; init; }
    /// <summary>The slots each of his characters has locked.</summary>
    public EnbLockBook Locks { get; init; } = new();
    /// <summary>The player's saved warp routes, which all his characters share.</summary>
    public EnbRouteBook SavedRoutes { get; init; } = new();
    /// <summary>The navs the player avoids, likewise.</summary>
    public EnbAvoidedBook Avoided { get; init; } = new();
    public required EnbModernChatStore Lines { get; init; }
    /// <summary>The music player: whether there is music of combat, the races he wants, and the folder with his own files.</summary>
    public required Func<(bool Combat, int Races, string Folder)> Music { get; init; }
    /// <summary>The file with the tabs of the chat, for a character.</summary>
    public required Func<uint, string?> ChatTabs { get; init; }
    /// <summary>Where the player has put the parts of the interface, and how large (ui-layouts.json), with the profile of the character who plays.</summary>
    public required EnbUiLayoutProfiles Layout { get; init; }
    /// <summary>Which of his settings are one set for all his characters, and the player says which.</summary>
    public required IEnbOwnScopes Scopes { get; init; }
    /// <summary>His characters in the game and his saved groups.</summary>
    public required IEnbOwnCharacters Characters { get; init; }
    /// <summary>Focus mode; null: no session.</summary>
    public required Func<IEnbOwnFocus?> Focus { get; init; }
    /// <summary>The title of the window, and what stands there now.</summary>
    public required Func<string> Title { get; init; }
    public required Action<string> SetTitle { get; init; }
    /// <summary>The window shows a title bar now.</summary>
    public Func<bool> HasTitle { get; init; } = static () => true;
    /// <summary>How the connection is; null: there is none.</summary>
    public required Func<Net7ConnectionSample?> Connection { get; init; }
    /// <summary>The shortcuts of the player's other clients; null: no session.</summary>
    public required Func<IEnbNextCircles?> Circles { get; init; }
    /// <summary>A page in a window of Next's; null: the wiki does not open.</summary>
    public required Func<Uri, string, string, IEnbInventoryBrowser>? Browser { get; init; }
    /// <summary>The folder of the player's own music is shown to him; it is made when it is missing.</summary>
    public required Action<string> OpenMusicFolder { get; init; }
    /// <summary>His radio stations, and who receives one of them.</summary>
    public required IEnbRadioStations Stations { get; init; }
    public required Func<IEnbRadioReceiver> Radio { get; init; }
    /// <summary>The folder with the logs of the chat is shown to him.</summary>
    public required Action OpenLogFolder { get; init; }
    /// <summary>The time of the stopwatch, which goes on from one session to the next.</summary>
    public EnbOwnTaken Taken { get; } = new();
    /// <summary>What is kept of "Quick Setup".</summary>
    public required IEnbQuickSetupHost Setup { get; init; }
}

/// <summary>THE ONE PLACE where a window or another thing of Next's own is made and plugged into the ported client. Who ports one adds it here with the same commit: what is there in both interfaces to this class, what is there with the Modern UI alone to <see
/// cref="EnbOwnModern"/>; it is made in the constructor, stepped in Step, and goes in Leave. EnbOwnThingsTests goes through the classes of Next's own: one that cannot be reached from here is red, unless the test names it among those that are still to come; so is a
/// hook of one of them that nobody fills. <para>One for each session of the client, all of it on the client's thread.</para></summary>
internal sealed class EnbOwnThings : IEnbOwnCommands
{
    private readonly EnbOwnThingsHost _host;
    private readonly IEnbOwnCommands[] _commands;
    private EnbQualityOfLifeOptions? _taken;
    private bool _front = true;
    private readonly Func<Vector2, Vector2?> _tooltip;
    private readonly EnbOwnClassicLayout _classic;

    public readonly EnbSClient Client;

    // ---- with both interfaces

    /// <summary>What Next draws stands here.</summary>
    public readonly EnbOwnDesk Desk;
    /// <summary>What flies and walks along: the route, the autopilot, the wormholes, the formation, the walk in a station, the waypoint with its arrow, the damage meter, the tracker of missions.</summary>
    public readonly EnbNextPlay Play;
    /// <summary>The menu of multibox. The buttons of both interfaces ask it whether they are there (<see cref="EnbOwnMultiboxMenu.HasButton"/>) and open it (<see cref="EnbOwnMultiboxMenu.Toggle"/>).</summary>
    public readonly EnbOwnMultiboxMenu Multibox;
    private readonly EnbOwnMultiboxButton _multiboxButton;
    /// <summary>The options in one window, with the Modern UI; here, for it stays while he switches that off in it.</summary>
    public readonly EnbOwnOptions Options;
    public readonly EnbOwnOptionPages OptionPages;
    private readonly Action _edit;
    /// <summary>"My characters": the panel with the clients he has in the game.</summary>
    public readonly EnbOwnMyCharacters Characters;
    /// <summary>Edit mode: the player moves and scales the parts of the interface. "Edit mode" in the quit menu of either interface calls <see cref="EnbOwnLayoutEditor.Begin"/>.</summary>
    public readonly EnbOwnLayoutEditor Editor;
    /// <summary>The shortcuts of his other characters beside the original window of the group.</summary>
    public readonly EnbOwnClassicCircles Circles;
    /// <summary>The counter of frames in the title ("/fps"), and its line on the picture while there is no title bar.</summary>
    public readonly EnbNextFrameTitle Title;
    public readonly EnbOwnFrameRate FrameRate;
    /// <summary>The clock and the stopwatch on the picture.</summary>
    public readonly EnbOwnClock Clock;
    public readonly EnbOwnStopwatch Stopwatch;
    /// <summary>How many frames a second it makes, for the tooltip of the connection indicator.</summary>
    public readonly EnbNextFrameRate Rate = new();
    /// <summary>"Hide user interface", by its key (Alt+Z).</summary>
    public readonly EnbNextHiddenInterface Hidden;
    /// <summary>"Use target", by its key.</summary>
    public readonly EnbNextUseTarget UseTarget;
    /// <summary>"Quick Setup": the original game or Modern, with one press.</summary>
    public readonly EnbNextQuickSetup Setup;
    private readonly Action _askSetup;

    /// <summary>What the player's other clients mine and how full their reactors are, for the window of the loot, the frame of the target and the group; null: there are none.</summary>
    public IEnbOwnFarHarvests? Harvests
    {
        get;
        set
        {
            field = value;
            Modern?.Know(value);
        }
    }

    /// <summary>The windows of the Modern UI, while the player has it.</summary>
    public EnbOwnModern? Modern { get; private set; }

    public EnbOwnThings(EnbSClient client, EnbOwnThingsHost host)
    {
        (Client, _host) = (client, host);
        Desk = new EnbOwnDesk(EnbW3DAssetManager.Instance!.Dx8!) { Scale = host.Scale(), Places = host.Places, Layout = host.Layout, Sound = Sound };
        Desk.Grounds.Restore(_grounds = host.Choices.Grounds);
        Desk.Grounds.Kept = () => host.Choices.Grounds;
        Desk.Grounds.Changed = all => host.Choices.Grounds = all;
        Play = new EnbNextPlay(client, host.Markers, host.Tracked, host.SavedRoutes, host.Avoided);
        Hidden = new EnbNextHiddenInterface(client, Desk);
        Play.Keys.Give(EnbNextControls.HideInterface, Hidden.Toggle);
        UseTarget = new EnbNextUseTarget(client, () => Modern is null ? null : Harvests, Sound);
        Play.Keys.Give(EnbNextControls.UseTarget, UseTarget.Press);
        EnbInterfaceTooltip.OwnPlace = _tooltip = PlaceOfTooltip;
        Play.Waypoints.Show(Desk);
        Play.Damage.Show(Desk);
        Play.Missions.Show(Desk);
        _classic = new EnbOwnClassicLayout(host.Layout);
        Editor = new EnbOwnLayoutEditor(Desk, host.Layout, () => client, host.Options, () => FrameRate!.IsOpen);
        client.EditLayout = _edit = () => Editor.Begin(); // "Edit mode" in the client's own quit menu
        Multibox = new EnbOwnMultiboxMenu(Desk, () => client.OwnOptions, host);
        _multiboxButton = new EnbOwnMultiboxButton(Multibox);
        // The keys of the windows that both interfaces have. Those of the client's chat are its own pages; the Modern UI has the commands in a window by itself.
        void Page(string action, EnbChatPage page) => Play.Keys.Give(action, () => (client.ChatPanel as EnbChatPanel)?.TogglePage(page));
        Page(EnbNextControls.Friends, EnbChatPage.Friends);
        Page(EnbNextControls.Guild, EnbChatPage.Guild);
        Page(EnbNextControls.GroupFinder, EnbChatPage.GroupFinder);
        Play.Keys.Give(EnbNextControls.Commands, () =>
        {
            if (Modern is { } modern) modern.Chat.Commands.Toggle();
            else (client.ChatPanel as EnbChatPanel)?.TogglePage(EnbChatPage.Commands);
        });
        Play.Keys.Give(EnbNextControls.DamageMeter, () =>
        {
            if (Play.Damage.HasButton) Play.Damage.Toggle();
        });
        Play.Keys.Give(EnbNextControls.Multibox, () =>
        {
            if (Modern is { } modern) modern.Screen.Press(EnbOwnButton.Multibox);
            else (client.Player1284 as EnbPlayerWindows)?.OnAction(EnbPlayerWindows.MultiboxButton);
        });
        Play.Keys.Give(EnbNextControls.MyCharacters, Multibox.TogglePanel);
        Setup = new EnbNextQuickSetup(client, host.Setup, IsBusy);
        client.AskSetup = _askSetup = Setup.Ask;
        OptionPages = new EnbOwnOptionPages(client, () => IsModern, Sound, host.OpenLogFolder, host.Scopes);
        Options = new EnbOwnOptions(Desk, OptionPages);
        Characters = new EnbOwnMyCharacters(Desk, host.Characters, () => IsModern);
        var player = Play.Music.Player;
        (player.CombatMusic, player.Races, player.Folder) = host.Music();
        player.Rescan(); // his folder, once for each session
        Play.Music.MakeRadio = host.Radio;
        Title = new EnbNextFrameTitle(client, () => IsModern, host.Title, host.SetTitle, host.HasTitle);
        FrameRate = new EnbOwnFrameRate(Desk, Title);
        Clock = new EnbOwnClock(Desk, host.Options, Choose);
        Stopwatch = new EnbOwnStopwatch(Desk, host.Taken, Choose) { Above = Clock };
        Play.Keys.Give(EnbNextControls.Stopwatch, () =>
        {
            if (host.Options().Stopwatch) host.Taken.Toggle();
        });
        Play.Keys.Give(EnbNextControls.StopwatchReset, () =>
        {
            if (host.Options().Stopwatch) host.Taken.Reset();
        });
        _commands = [Play.Waypoints, new EnbNextCommands(Title), Setup];
        Circles = new EnbOwnClassicCircles(Desk, client) { Circles = host.Circles };
        host.Lines.StartSession();
        client.ChatListener = host.Lines;   // also while retail's chat is shown: who changes the interface over has what was said
    }

    public bool IsModern => _host.Options().ModernUi;

    // An option that is chosen on the picture: kept at once, also while a page of the options is open, which stays as it stands.
    private void Choose(Func<EnbQualityOfLifeOptions, EnbQualityOfLifeOptions> change)
    {
        if (Client.OwnOptions is not { } own) return;
        var (now, kept) = (own.Now, own.Kept);
        own.Keep(kept with { Quality = change(kept.Quality) });
        if (!ReferenceEquals(now, kept.Quality)) own.Show(change(now));
    }

    /// <summary>The route planner and the autopilot, as the player has them for this character.</summary>
    public EnbCharacterInterfaceSettings Character { get; private set; } = new();

    /// <summary>What is kept for the character alone; called by the host when he comes into the game and when the player changes it. What Next has of its own takes it from here (Play.TakeCharacter).</summary>
    public void TakeCharacter(EnbCharacterInterfaceSettings character)
    {
        Character = character;
        Play.Autopilot.IsAllowed = character.AutoPilotAvailable;
        Modern?.TakeCharacter(character);
    }

    public bool Run(ReadOnlySpan<byte> line)
    {
        foreach (var commands in _commands) if (commands.Run(line)) return true;
        return false;
    }

    // How solid the backgrounds of the windows are, as the desk has it.
    private Dictionary<string, double>? _grounds;

    /// <summary>Once a frame, behind the client's own. A frame in which nothing changes makes nothing.</summary>
    public void Step()
    {
        Desk.Scale = _host.Scale();
        Desk.Factor = IsModern ? _host.Chosen() : 1;
        // Another client has changed them; not while the player has a slider of them open here.
        if (Desk.SettingsOf is null && !ReferenceEquals(_grounds, _host.Choices.Grounds)) Desk.Grounds.Take(_grounds = _host.Choices.Grounds);
        _host.Layout.SetContext(Client.IsInAvatarPresentation, Desk.Size, Desk.Factor); // in a station another set of places than in space
        _classic.Step();
        Editor.Step();
        bool front = _host.Front();
        if (_front && !front)
        {
            Desk.LeftTheFront();
            Editor.LeftTheFront();
        }

        _front = front;
        var options = _host.Options();
        if (!ReferenceEquals(options, _taken)) Take(_taken = options);
        Desk.TooltipArea = options.FixedTooltips ? _host.Layout.Apply(EnbUiGroup.Tooltip, EnbTooltipPlace.DefaultArea(Desk.Size)) : null; // Edit mode moves it
        (Client.MainView1354?.Interface1D0 as EnbCockpitWindow)?.OfferLootAll(options is { LootAll: true, ModernUi: false });
        Client.Targeting12A4?.Take(options);
        Hidden.Step(_host.Focus() is { IsHidden: true });
        if (Client.ActiveView1350 is EnbStationView { Manufacturing18C: { Open7C: true } laboratory }) laboratory.AskForAllLevels();
        Modern?.Step();
        OptionPages.Step();
        Options.Follow();
        Desk.Step(); // behind it: the hold stands alone before it is followed
        if (Client.Player1284 is EnbPlayerWindows windows) windows.OwnMultibox = _multiboxButton;
        Multibox.Step();
        Characters.Step();
        long frame = System.Diagnostics.Stopwatch.GetTimestamp();
        Title.Step(frame);
        FrameRate.Follow();
        Clock.Follow(options.Clock, Client.IsLoading);
        Stopwatch.Follow(options.Stopwatch, Client.IsLoading);
        Rate.Step(frame);
        // The route planner on the client's own maps; with the Modern UI its maps show the route.
        if (!Character.RoutePlanner && Play.Routes.Destination is not null) Play.Routes.Choose(null);
        if (Client.Player1284 is EnbPlayerWindows { StarMapA8: { } map }) map.OwnRoutes = Modern is null && Character.RoutePlanner ? Play.Routes : null;
        UseTarget.Step();
        Play.Step();
        Setup.Step();
        _host.Lines.Update();
    }

    // Something of the player's is open or at work, so that no question comes by itself now.
    private bool IsBusy()
        => !_front || Hidden.IsHidden || Hidden.IsBusy || EnbInputGadget.ActiveUI is not null || Multibox.IsOpen || Characters.IsOpen || Client.OpenHulk != 0 || Client.Mined is not null || Client.MainView1354?.Interface1E4 is { Byte7C: true }
            || Client.CockpitView135C is EnbStationView { HasPanel: true } || Client.IsInAvatarPresentation && Client.CockpitView135C is not EnbStationView;

    private void Take(EnbQualityOfLifeOptions options)
    {
        Play.Take(options);
        // Without it the kept lines are deleted, and no Cancel brings them back: so as it is kept, and not as it stands on an open page.
        _host.Lines.KeepHistory = (Client.OwnOptions?.Kept.Quality ?? options).ChatKeepHistory;
        _host.Lines.SaveLog = options.ModernUi && options.ChatSaveLogs;
        // The captain's log does not go over into the other interface: closed as by its own button, which keeps what was written.
        if (options.ModernUi != (Modern is not null) && (Client.ChatPanel as EnbChatPanel)?.PageF8 is EnbCaptainsLogWindow { Open7C: true } log) log.OnAction(EnbCaptainsLogWindow.ExitId);
        if (options.ModernUi)
        {
            Circles.Close();
            (Modern ??= new EnbOwnModern(this, _host)).Take(options);
        }
        else
        {
            Circles.Open();
            // The window of the music goes: nobody could end a station there, or a pause.
            (Play.Music.Player.Station, Play.Music.Player.Paused) = (null, false);
            Modern?.GiveTheWindowsBack();
            Modern?.Leave();
            Modern = null;
        }
    }

    /// <summary>The session ends; its client and the graphics are still there.</summary>
    public void Leave()
    {
        Hidden.Show();
        if (EnbInterfaceTooltip.OwnPlace == _tooltip) EnbInterfaceTooltip.OwnPlace = null;
        OptionPages.Leave();
        if (Client.EditLayout == _edit) Client.EditLayout = null;
        if (Client.AskSetup == _askSetup) Client.AskSetup = null;
        Setup.Leave();
        Editor.Dispose();
        Modern?.Leave();
        Modern = null;
        if (Client.Player1284 is EnbPlayerWindows { StarMapA8: { } map }) map.OwnRoutes = null;
        Play.Leave();
        if (ReferenceEquals(Client.ChatListener, _host.Lines)) Client.ChatListener = null;
        FrameRate.Close();
        Clock.Close();
        Stopwatch.Close();
        Desk.Dispose();
        if (Client.Player1284 is EnbPlayerWindows windows && windows.OwnMultibox == _multiboxButton) windows.OwnMultibox = null;
        _classic.Leave();
        Multibox.Dispose();
        Characters.Dispose();
    }

    // The client's own tooltips stand where those of Next's do, measured in the interface's 640 x 480 with 0 in the middle.
    private Vector2? PlaceOfTooltip(Vector2 size)
    {
        if (Desk.TooltipArea is not { } area) return null;
        double x = Desk.Size.Width / 640, y = Desk.Size.Height / 480;
        var place = EnbOwnTooltip.Fixed(new(0, 0, size.X * x, size.Y * y), area, Desk.Size);
        return new((float)(place.Center.X / x - 320), (float)(240 - place.Center.Y / y));
    }

    // The sounds of the interface as the ported windows play theirs.
    internal static void Sound(string file)
    {
        Span<byte> name = stackalloc byte[file.Length + 1];
        System.Text.Encoding.Latin1.GetBytes(file, name);
        name[^1] = 0;
        EnbBridgeInterfaceMesh.PlaySound(name);
    }
}

/// <summary>What is there with the Modern UI alone; made when the player has it, and it goes when he takes retail's. See <see cref="EnbOwnThings"/>.</summary>
internal sealed class EnbOwnModern
{
    private readonly EnbSClient _client;
    private readonly EnbNextPlay _play;
    private readonly EnbOwnDesk _desk;

    /// <summary>The chat, and with it what hangs on it: "Local", friends, guild, group finder, captain's log, the terminals, the maps.</summary>
    public readonly EnbOwnChat Chat;
    public readonly EnbOwnInventory Hold;
    public readonly EnbOwnEquipment Equipment;
    public readonly EnbOwnVault Vault;
    public readonly EnbOwnTrade Trade;
    public readonly EnbOwnLoot Loot;
    /// <summary>What is asked: how many of a pile, and everything the client's own question asks.</summary>
    public readonly EnbOwnHowMany HowMany;
    public readonly EnbOwnQuestion Question;
    public readonly EnbOwnWiki Wiki;
    public readonly EnbOwnDatabase Database;
    /// <summary>The frames, the bars and the small buttons, which always stand on the screen.</summary>
    public readonly EnbOwnScreen Screen;
    /// <summary>Every item of the game.</summary>
    public readonly EnbOwnCatalogueWindow Items;
    public readonly EnbOwnMusicWindow Music;
    /// <summary>The slots he has locked; they hold as long as he sees them, which is here.</summary>
    public readonly EnbNextLocks Locks;

    public EnbOwnModern(EnbOwnThings all, EnbOwnThingsHost host)
    {
        (_client, _play, _desk) = (all.Client, all.Play, all.Desk);
        var desk = all.Desk;
        _client.OwnLocks = Locks = new EnbNextLocks(_client, host.Locks);
        Chat = new EnbOwnChat(desk, host.Lines, _client) { TabsPath = host.ChatTabs, Character = () => _client.AvatarId is var id and not 0 ? (uint)id : null };
        Hold = new EnbOwnInventory(desk, () => (_client.Player1284 as EnbPlayerWindows)?.Cargo9C);
        Hold.Restore(host.Choices.Hold);
        Hold.ViewChanged = () => host.Choices.Hold = Hold.View;
        desk.Followers.Add(Hold); // it opens and closes with the client's, a terminal's too
        Equipment = new EnbOwnEquipment(desk, () => _client.Player1284 as EnbPlayerWindows, Hold);
        desk.Followers.Add(Equipment);
        Vault = new EnbOwnVault(desk, () => _client.Player1284 as EnbPlayerWindows, Hold);
        Vault.Restore(host.Choices.Vault);
        Vault.ViewChanged = () => host.Choices.Vault = Vault.View;
        desk.Followers.Add(Vault); // behind the hold, whose place and slots it goes by
        Trade = new EnbOwnTrade(desk, _client, Hold);
        desk.Followers.Add(Trade);
        Loot = new EnbOwnLoot(desk, _client, Hold);
        desk.Followers.Add(Loot);
        HowMany = new EnbOwnHowMany(desk, () => desk.InTransaction(1)); // behind all that have items
        desk.Followers.Add(HowMany);
        EnbInventoryTransaction.AsksInstead = HowMany.AsksFor;
        Question = new EnbOwnQuestion(desk, _client);
        desk.Followers.Add(Question);
        var talks = Chat.Talks;
        talks.Serve(Hold);
        if (host.Choices.TalkText is { } size) talks.TextSize = size;
        talks.TextSizeChosen = chosen => host.Choices.TalkText = chosen;
        Wiki = new EnbOwnWiki(desk) { Browser = host.Browser, Places = PlacesOfTheGalaxy, Route = PlanRoute };
        Database = new EnbOwnDatabase(desk) { Browser = host.Browser };
        desk.Details.Wiki = topic => Wiki.OpenPage(topic);
        desk.Details.Database = name => Database.OpenItem(name);
        Chat.Person.OpenWiki = topic => Wiki.OpenPage(topic);
        Chat.Quit.Edit = () => all.Editor.Begin();
        Items = new EnbOwnCatalogueWindow(desk, _client, () => _play.Catalogue) { OpenWiki = topic => Wiki.OpenPage(topic), OpenDatabase = name => Database.OpenItem(name) };
        Music = new EnbOwnMusicWindow(desk, _client, () => _play.Music.Player) { OpenFolder = host.OpenMusicFolder, Stations = host.Stations };
        Music.ChoiceChanged = () => host.Choices.Music = (_play.Music.Player.CombatMusic, _play.Music.Player.Races);

        var (open, opacity, columns) = host.Choices.Local;
        var local = Chat.Local;
        local.Restore(open, opacity, columns);
        local.WantedChanged = wanted => host.Choices.Local = host.Choices.Local with { Open = wanted };
        local.OpacityChanged = solid => host.Choices.Local = host.Choices.Local with { Opacity = solid };
        local.ColumnsChanged = shown => host.Choices.Local = host.Choices.Local with { Columns = shown };

        var maps = Chat.Maps;
        maps.OpenWiki = topic => Wiki.OpenPage(topic);
        var (names, coordinates, solid) = host.Choices.Map;
        maps.Sector.Restore(names, coordinates, solid);
        maps.Sector.ChoiceChanged = () => host.Choices.Map = (maps.Sector.ShownNames, maps.Sector.ShowsCoordinates, maps.Sector.Solid);
        maps.Galaxy.Restore(host.Choices.Galaxy.Solid, host.Choices.Galaxy.IsFlat);
        maps.Galaxy.ChoiceChanged = () => host.Choices.Galaxy = (maps.Galaxy.Solid, maps.Galaxy.IsFlat);
        TakeCharacter(all.Character);

        local.Combat = _play.Damage.Ledger;
        _play.Missions.Opened = id => Chat.Person.ShowMission(id); // a click on a mission that is followed

        // The keys of Next's own windows. Who brings another one gives it here.
        _play.Keys.Give(EnbNextControls.Factions, () => Chat.Person.Toggle(Chat.Person.Factions));
        _play.Keys.Give(EnbNextControls.Local, Chat.Local.Toggle);
        _play.Keys.Give(EnbNextControls.Items, () => Items.Toggle());
        _play.Keys.Give(EnbNextControls.Music, () => Music.Toggle());
        _play.Keys.Give(EnbNextControls.CaptainLog, () => (_client.ChatPanel as EnbChatPanel)?.ToggleLog());
        void Site(string action, EnbOwnSite site, Func<bool> opens) => _play.Keys.Give(action, () =>
        {
            if (site.IsOpen) site.Resize(); // the page stays; its cross closes it
            else opens();
        });
        Site(EnbNextControls.Wiki, Wiki, Wiki.OpenHome);
        Site(EnbNextControls.Database, Database, Database.OpenHome);
        _play.Keys.Give(EnbNextControls.Options, () => Screen!.Press(EnbOwnButton.Options));

        Chat.Terminals.Jobs.Named = NamedSectors;
        Chat.Terminals.Jobs.Route = PlanRoute;
        Screen = new EnbOwnScreen(desk, _client, host, Chat, Wiki, Database, Items, Music, all.Multibox);
        Know(all.Harvests);
        Screen.Plates = [all.Clock, all.Stopwatch];
        Screen.Buttons.Performance = () => all.Rate.Now;
        for (int i = 0; i < EnbNextControls.ModernSlots.Length; i++)
        {
            int place = 6 + i;
            _play.Keys.Give(EnbNextControls.ModernSlots[i], () => Screen.Bar.Use(place));
        }

        var damage = _play.Damage;
        (Screen.Engine.HasMeter, Screen.Engine.ShowsMeter, Screen.Engine.ToggleMeter) = (() => damage.HasButton, () => damage.Options.DamageMeterVisible, damage.Toggle);
        Chat.Open();
    }

    internal void Know(IEnbOwnFarHarvests? others) => Loot.Others = Screen.Target.Others = Screen.Group.Others = others;

    public void TakeCharacter(EnbCharacterInterfaceSettings character) => Chat.Maps.PlansRoutes = character.RoutePlanner;

    public void Take(EnbQualityOfLifeOptions options)
    {
        (Chat.TextSize, Chat.Times) = (options.ChatTextSize, options.ChatTimes);
        Chat.Local.StaysWithEscape = options.KeepLocalOnEscape;
        Loot.OffersAll = options.LootAll;
        Screen.Take(options);
        Chat.Person.Tracked = options.MissionTracker ? _play.Missions : null;
    }

    /// <summary>Once a frame. The client's hold, equipment and vault stand each by itself here (<see cref="EnbPlayerWindows.Apart"/>), from the first moment on when nothing waits for the bridge. What was open as in retail is closed first, for with it goes the turn of the bridge.</summary>
    public void Step()
    {
        Locks.Step(_client.IsLoading);
        Screen.Step();
        Items.Follow();
        Music.Follow();
        _play.Damage.WantsLedger = Chat.Local.IsOpen && (Chat.Local.ShownColumns & EnbOwnLocal.DamageColumns) != 0;
        if (_client.Player1284 is not EnbPlayerWindows { Apart: false, Waiting: null } windows) return;
        windows.Close(EnbPlayerWindows.Cargo, true);
        windows.Apart = true;
    }

    /// <summary>The player takes retail's interface while he plays: there these three belong together and to the bridge, so none that was opened alone stays.</summary>
    public void GiveTheWindowsBack()
    {
        if (_client.Player1284 is not EnbPlayerWindows { Apart: true } windows) return;
        foreach (int window in (ReadOnlySpan<int>)[EnbPlayerWindows.Cargo, EnbPlayerWindows.Equipment, EnbPlayerWindows.Vault]) windows.Close(window, false);
        windows.Apart = false;
    }

    public void Leave()
    {
        if (ReferenceEquals(_client.OwnLocks, Locks)) _client.OwnLocks = null;
        Screen.Leave();
        (_play.Damage.WantsLedger, _play.Missions.Opened) = (false, null);
        if (Wiki.IsOpen) Wiki.Close();
        Wiki.End();
        if (Database.IsOpen) Database.Close();
        Database.End();
        Items.Leave();
        Music.Leave();
        if (EnbInventoryTransaction.AsksInstead?.Target == HowMany) EnbInventoryTransaction.AsksInstead = null;
        // These first: they ask the others.
        foreach (var window in (ReadOnlySpan<EnbOwnPage>)[Question, HowMany, Loot, Trade])
        {
            _desk.Followers.Remove(window);
            window.Leave();
        }
        _desk.Followers.Remove(Vault);
        Vault.Leave();
        _desk.Followers.Remove(Equipment);
        Equipment.Leave();
        _desk.Followers.Remove(Hold);
        Hold.Leave();
        Chat.Dispose();
    }

    private IEnumerable<(string Name, uint Sector)> PlacesOfTheGalaxy()
    {
        if (_play.Routes.Galaxy is not { } galaxy) yield break;
        foreach (var sector in galaxy.Sectors) yield return (sector.Name, sector.Id);
    }

    private bool PlanRoute(uint sector, string name)
    {
        if (!Chat.Maps.PlansRoutes) return false; // a destination would be dropped at once
        _play.Routes.Choose(sector);
        return _play.Routes.Destination == sector;
    }

    private (string Text, EnbNextGalaxy Galaxy, (uint Sector, string Name)[] Found)? _named;

    // The window asks each second for the same text. Without the route planner a job names no places.
    private IReadOnlyList<EnbNamedSector> NamedSectors(string text)
    {
        if (text.Length == 0 || !Chat.Maps.PlansRoutes || _play.Routes.Galaxy is not { } galaxy) return [];
        if (_named is not { } named || named.Text != text || !ReferenceEquals(named.Galaxy, galaxy))
            _named = named = (text, galaxy, [.. EnbPlaceNames.FindNamedSectors(text, galaxy.Sectors.Select(static s => (s.Id, s.Name)))]);
        return [.. named.Found.Select(f => new EnbNamedSector(f.Sector, f.Name, galaxy.Find(f.Sector)?.System ?? "", _play.Routes.JumpsTo(f.Sector)))];
    }
}
