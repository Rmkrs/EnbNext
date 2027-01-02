using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The parts of the Modern UI that always stand on the screen: made with the interface, open as long as it is there, and what their buttons do. What of the client's they stand for works on behind them and is not seen; it is there again when they go, and when one of them
/// fails.</summary>
internal sealed class EnbOwnScreen
{
    private readonly EnbSClient _client;
    private readonly EnbOwnDesk _desk;
    private readonly EnbOwnChat _chat;
    private readonly EnbOwnCatalogueWindow _items;
    private readonly EnbOwnMusicWindow _music;
    private readonly EnbOwnMultiboxMenu _multibox;
    private readonly EnbOwnHud[] _all;
    private readonly Func<bool> _escape, _swaps;
    // The server was asked to take this target away with Escape, and has not done it yet.
    private EnbClientGameObject? _leaves;

    public readonly EnbOwnPlayer Player;
    public readonly EnbOwnTarget Target;
    public readonly EnbOwnTargetButtons TargetButtons;
    public readonly EnbOwnExperience Experience;
    public readonly EnbOwnActionBar Bar;
    public readonly EnbOwnEngine Engine;
    public readonly EnbOwnGroup Group;
    public readonly EnbOwnButtons Buttons;

    private EnbCockpitWindow? Cockpit => _client.MainView1354?.Interface1D0 as EnbCockpitWindow;
    // Its model is drawn with the scene itself and not through the list that asks what is replaced (EnbUiLayeredSortList.Replaced), so it has to go out of the scene.
    // The row of a station goes too: the Modern UI shows no buffs there.
    private void HideBuffs(bool on)
    {
        (_client.MainView1354?.Interface1D4 as EnbBuffWindow)?.SetUnseen(on);
        (((IEnbInterfaceClient)_client).View1350 as EnbStationView)?.Buffs1AC?.SetUnseen(on);
    }

    public EnbOwnScreen(EnbOwnDesk desk, EnbSClient client, EnbOwnThingsHost host, EnbOwnChat chat, EnbOwnWiki wiki, EnbOwnDatabase database, EnbOwnCatalogueWindow items, EnbOwnMusicWindow music, EnbOwnMultiboxMenu multibox)
    {
        (_desk, _client, _chat, _items, _music, _multibox) = (desk, client, chat, items, music, multibox);
        var person = chat.Person;
        Player = new(desk, () => _client);
        Target = new(desk, () => _client, () => Cockpit?.ScannerD4) { FactionName = person.FactionName, ShowFaction = key => person.ShowFaction(key), Wiki = topic => wiki.OpenPage(topic) };
        TargetButtons = new(desk, () => _client, () => Cockpit?.ScannerD4);
        Experience = new(desk, () => _client);
        Bar = new(desk, () => _client, () => Cockpit?.ShortcutsDC) { Gave = Player.Gave };
        Engine = new(desk, () => _client, () => Cockpit);
        Group = new(desk, () => _client, () => ((IEnbInterfaceClient)_client).View1350 is EnbStationView station ? station.Group1A8 : _client.MainView1354?.Interface1D8 as EnbGroupWindow) { Circles = host.Circles };
        Buttons = new(desk, () => _client)
        {
            Chosen = Press,
            Commands = chat.Commands.Show,
            Wiki = () => Open(wiki, wiki.OpenHome),
            Database = () => Open(database, database.OpenHome),
            Support = () => Choose("Self Help"u8), // the page of the support
            Report = () => _client.OwnCommands?.Run("/report"u8),
            SaveBox = () => _client.OwnCommands?.Run("/blackbox"u8),
            Friends = () => Choose("Friends List"u8),
            Guild = () => Choose("Guild Info"u8),
            GroupFinder = () => Choose("Find / Leave"u8),
            Connection = host.Connection,
        };
        _all = [Player, Target, TargetButtons, Experience, Bar, Engine, Group, Buttons];
        desk.ButtonsAt = () => Buttons.OnScreen;
        desk.ShortcutsAt = () => Bar.IsOpen ? (desk.Layout?.Placement(EnbUiGroup.ActionBar) ?? EnbUiPlacement.Identity).Apply(Bar.SlotBounds(0), desk.Size) : null;
        desk.OthersAt = () => new(Kept(Player.Kept, EnbUiGroup.PlayerFrame), Kept(Target.Kept, EnbUiGroup.TargetFrame), Kept(Buttons.Kept, EnbUiGroup.Utility), chat.Windows is [{ Position: null } first, ..] ? chat.FirstPlace with { Height = first.Bounds.Height } : null, ClockBottom());
        chat.Clearance = () => (Player.Kept, Engine.Left, Bar.IsRaised);
        _client.OwnEscape = _escape = EscapeLetsGo;
        EnbControlKeysManager.SwapsShortcuts = _swaps = () => Bar.Swaps;
    }

    private EnbUiRect? Kept(EnbUiRect at, EnbUiGroup part) => _desk.IsPut(part) ? null : at;

    /// <summary>The clock and the stopwatch of Next's own.</summary>
    internal EnbOwnPlate[] Plates { private get; set; } = [];

    private double ClockBottom()
    {
        double low = 0;
        foreach (var plate in Plates) low = Math.Max(low, plate.LowAtFirst);
        return low;
    }

    // One that is small comes back as it was left.
    private static void Open(EnbOwnSite site, Func<bool> home)
    {
        if (site.IsSmall) site.Resize();
        else home();
    }

    public void Take(EnbQualityOfLifeOptions options)
    {
        EnbModernMeasures.EdgeRailHidden = options.HideGutterRail;
        Player.ShowsPercent = Target.ShowsPercent = Group.ShowsPercent = options.BarPercentages;
        Player.ShowsPortrait = options.OwnPortrait;
        (Experience.ShowsPercent, Experience.ShowsValues) = (options.ExperiencePercentages, options.ExperienceValues);
        Target.RightLetsGo = options.RightClickCancelsTarget;
        Buttons.ShowsConnection = options.ConnectionIndicator;
    }

    /// <summary>Once a frame. One that was shut by a fault opens again, and in the next sector when it failed too often.</summary>
    public void Step()
    {
        Buttons.ShowsMultibox = _multibox.HasButton;
        if (_leaves is not null && _client.GetMainViewTarget() != _leaves) _leaves = null;
        foreach (var part in _all) if (!part.IsOpen && !EnbOwnInterface.IsShut(part)) part.Open();
        Cockpit?.SetUnseen(Player.IsOpen && Target.IsOpen && TargetButtons.IsOpen && Bar.IsOpen && Engine.IsOpen);
        HideBuffs(Player.IsOpen);
    }

    public void Leave()
    {
        if (_multibox.IsOpen) _multibox.Close(); // its button goes
        _desk.ButtonsAt = null;
        if (_client.OwnEscape == _escape) _client.OwnEscape = null;
        if (EnbControlKeysManager.SwapsShortcuts == _swaps) EnbControlKeysManager.SwapsShortcuts = null;
        _desk.ShortcutsAt = null;
        _desk.OthersAt = null;
        _chat.Clearance = null;
        foreach (var part in _all) part.Close();
        Cockpit?.SetUnseen(false);
        HideBuffs(false);
    }

    // Escape closes the window in front, then lets go of the target, then brings the menu. What the server says to the target that is let go so is no news for the player. A server that does not answer does not keep him from the menu.
    private bool EscapeLetsGo()
    {
        if (_client.IsInAvatarPresentation || _client.GetMainViewTarget() is not { } target || target == _leaves || _client.ChatPanel is EnbChatPanel { Page104: not null }) return false;
        _leaves = target;
        _chat.Store.QuietTargetCanceled();
        Target.LetGoOfTarget();
        return true;
    }

    // An entry of the menus of the client's chat, by its name there.
    private void Choose(ReadOnlySpan<byte> entry) => (_client.ChatPanel as EnbChatPanel)?.Choose(entry);

    // The windows of the client open as with their key, so that the server hears the same.
    private void Press(EnbOwnButton button, EnbUiRect at) => Press(button);

    /// <summary>As with the button, which need not be there.</summary>
    internal void Press(EnbOwnButton button)
    {
        int key = button switch
        {
            EnbOwnButton.Inventory => EnbPlayerWindows.CargoKey,
            EnbOwnButton.Vault => EnbPlayerWindows.VaultKey,
            EnbOwnButton.Equipment => EnbPlayerWindows.EquipmentKey,
            EnbOwnButton.Skills => EnbPlayerWindows.CharacterKey,
            EnbOwnButton.Missions => EnbPlayerWindows.MissionsKey,
            EnbOwnButton.Map => EnbPlayerWindows.NavMapKey, // in a station the map of that
            EnbOwnButton.Galaxy => EnbPlayerWindows.GalaxyMapKey,
            EnbOwnButton.Options => EnbPlayerWindows.OptionsButton,
            _ => 0,
        };
        if (key != 0)
        {
            (_client.Player1284 as EnbPlayerWindows)?.OnAction(key);
            return;
        }

        switch (button)
        {
            case EnbOwnButton.Factions: _chat.Person.Toggle(_chat.Person.Factions); break;
            case EnbOwnButton.Local: _chat.Local.Toggle(); break;
            case EnbOwnButton.Log: (_client.ChatPanel as EnbChatPanel)?.ToggleLog(); break;
            case EnbOwnButton.Music: _music.Toggle(); break;
            case EnbOwnButton.Items: _items.Toggle(); break;
            case EnbOwnButton.Multibox: _multibox.Toggle(() => Buttons.PlaceOf(EnbOwnButton.Multibox) ?? default); break;
        }
    }
}
