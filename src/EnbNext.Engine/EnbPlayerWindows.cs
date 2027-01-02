using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The window of the character (0xD8 bytes; ui_character.cpp) as the player's windows use it.</summary>
public interface IEnbCharacterWindow
{
    /// <summary>00574220(page) (RET 4): that page is shown: 0 the character, 1 the missions.</summary>
    bool Shows(int page);
    /// <summary>005742B0(page) (RET 4): that page from now on.</summary>
    void ShowPage(int page);
}

/// <summary>The three bars of what the player has learned, beside the buttons of the player's windows (0x28 bytes, constructor 0058C450; ui_experience.cpp).</summary>
public interface IEnbExperienceBars
{
    /// <summary>+4: whose they are.</summary>
    EnbClientGameObject? Object04 { get; }
    /// <summary>vt+8(object) (RET 4): another one.</summary>
    void SetObject(EnbClientGameObject? player);
    /// <summary>vt+0x10, once a frame.</summary>
    void Step();
    /// <summary>0058CF60 and vt+0(1): out of the window, and freed.</summary>
    void Destroy();
}

/// <summary>The player's windows (0xC0 bytes, vtable 00AFD148, constructor 00693140; pdaint.cpp, 00693140..00696320): four buttons in the main view (the map, the character, the ship, the options) with the bars of the experience, and the windows
/// they open, one beside the other: the hold with the equipment or with the vault, the character, the map. On the bridge the player turns to the hold, the character and the map first, so such a window opens only when the bridge has got there (<see
/// cref="Waiting"/>). The sclient has it at +0x1284. All its windows are made and loaded with the client, closed: that gives what is mounted on the ship its place in the shortcut bar. <para>Left out: vt+0x10 at the end of its loading (004A1800),
/// which does nothing for a window: its vt+4 (004A19A0) says 0.</para> Managed with the other windows. Type: base +0x84, +0xC0.</summary>
public sealed unsafe partial class EnbPlayerWindows : EnbInterfaceWindow, IEnbPlayerWindows
{
    /// <summary>The numbers of the windows.</summary>
    public const int Cargo = 0, Equipment = 1, Character = 2, Vault = 3, Map = 4;

    /// <summary>00B90AA8: pdaint.cpp.</summary>
    private const uint File = 0x00B90AA8;
    private const uint NoClient = 0x00B7DB1C, NoSClient = 0x00B839F0, NoManager = 0x00B7D218;

    /// <summary>What <see cref="OnAction"/> hears: the four buttons, then the keys, and the background.</summary>
    internal const int MapButton = 1, CharacterButton = 2, ShipButton = 3, OptionsButton = 4, PingKey = 6, EquipmentKey = 7, CargoKey = 8, VaultKey = 9, CharacterKey = 0xA, MissionsKey = 0xB, NavMapKey = 0xC, GalaxyMapKey = 0xD, Back = 0xE;

    /// <summary>+0x84: the buttons.</summary>
    private readonly EnbUiButtonGadget?[] _buttons84 = new EnbUiButtonGadget?[4];
    /// <summary>+0x94: their model, counted.</summary>
    public EnbRenderObjClass? Model94 { get; private set; }
    /// <summary>+0x98, +0x9C, +0xA0, +0xA8: the equipment, the hold, the vault and the map, counted.</summary>
    public EnbEquipmentWindow? Equipment98 { get; private set; }
    public EnbCargoWindow? Cargo9C { get; private set; }
    public EnbVaultWindow? VaultA0 { get; private set; }
    public EnbStarMapWindow? StarMapA8 { get; private set; }
    /// <summary>+0xA4: the character, counted (<see cref="EnbCharacterWindow"/>).</summary>
    public EnbInterfaceWindow? CharacterA4 { get; private set; }
    /// <summary>+0xAC: what opens beside the hold, the equipment or the vault, once that is there; counted.</summary>
    private EnbInterfaceWindow? _besideAC;
    /// <summary>+0xB0: what opens when the bridge has turned to it, counted.</summary>
    private EnbInterfaceWindow? _waitingB0;
    /// <summary>+0xB4: <see cref="EnbExperienceBars"/>.</summary>
    private IEnbExperienceBars? _barsB4;
    /// <summary>+0xB8: the light of the connection, counted.</summary>
    public EnbInterfaceWindow? ConnectionB8 { get; private set; }
    /// <summary>+0xBC: its buttons and keys do something.</summary>
    public bool WorksBC { get; private set; } = true;

    /// <summary>Next's own, for the Modern UI: its windows stand each by itself, so the hold, the equipment and the vault open and close alone and at once, whatever else is open, and the bridge does not turn. Off: as in retail.</summary>
    internal bool Apart;

    /// <summary>A button by its place.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttons84[place];
    /// <summary>+0xB0.</summary>
    public EnbInterfaceWindow? Waiting => _waitingB0;

    /// <summary>ConstructGameplayUtilityController 00693140(sclient) (RET 4).</summary>
    public EnbPlayerWindows(IEnbInterfaceClient? client) : base(client, 0xC0) { }

    private IEnbInterfaceClient? SClient => Client40?.GetSClient();

    // Another one in a place that counts.
    private static void Take(ref EnbInterfaceWindow? place, EnbInterfaceWindow? window)
    {
        if (window is not null) window.Count3C++;
        place?.Release();
        place = window;
    }

    /// <summary>vt+0 00693200 -&gt; 00693950.</summary>
    protected override void Destruct()
    {
        if (Model94 is not null) Objects58.Remove(Model94);
        _barsB4?.Destroy();
        _barsB4 = null;
        Equipment98?.Release();
        Cargo9C?.Release();
        VaultA0?.Release();
        CharacterA4?.Release();
        StarMapA8?.Release();
        ConnectionB8?.Release();
        (Equipment98, Cargo9C, VaultA0, CharacterA4, StarMapA8, ConnectionB8) = (null, null, null, null, null, null);
        Take(ref _waitingB0, null);
        Take(ref _besideAC, null);
        Model94?.ReleaseRef();
        Model94 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 InitializeGameplayUtilityViews 00693230: the model TSI14A, each window made and loaded, the four buttons, the background, the bars of the experience.</summary>
    public override void Load()
    {
        Model94 = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI14A");
        Objects58.Add(Model94, null);
        var sclient = SClient;
        Equipment98 = new EnbEquipmentWindow(sclient);
        Equipment98.Load();
        Cargo9C = new EnbCargoWindow(sclient, this);
        Cargo9C.Load();
        VaultA0 = new EnbVaultWindow(sclient);
        VaultA0.Load();
        CharacterA4 = sclient?.MakeCharacterWindow();
        CharacterA4?.Load();
        ConnectionB8 = sclient?.MakeConnectionLight();
        ConnectionB8?.Load();
        // The map reads the sclient itself; a client that is none has no map.
        if (sclient is EnbSClient own)
        {
            StarMapA8 = new EnbStarMapWindow(own);
            StarMapA8.Load();
        }
        if (Model94 is not { } model) return; // retail reads through a null
        for (int i = 0; i < _buttons84.Length; i++)
        {
            // 00B90A38
            var part = model.GetSubObjectByName(i switch { 0 => "MAP_BUT", 1 => "CHARACTER_BUT", 2 => "SHIP_BUT", _ => "OPTIONS_BUT" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, 0x55, 3);
            _buttons84[i] = button;
            part?.ReleaseRef();
            Gadgets64.Add(button, i + 1, null);
            button.SetLocalizedTooltip("UI_CPIT\0"u8, i switch { 0 => "MAP_BUT\0"u8, 1 => "CHARACTER_BUT\0"u8, 2 => "SHIP_BUT\0"u8, _ => "OPTIONS_BUT\0"u8 });
        }
        Gadgets64.Add(new EnbWindowBackGadget(model), Back, View48);
        _barsB4 = sclient?.MakeExperienceBars(model, this);
    }

    /// <summary>vt+0x5C 00694AF0.</summary>
    public override void Close()
    {
        if (Open7C) CloseBase();
    }

    /// <summary>vt+0x60 00693CA0: the bars; the window that waits opens when the bridge stands still, and after the hold what belongs beside it. Reported: no client (line 0x92). Asserted: something else beside the hold (00B90A8C, line 0xBD).</summary>
    public override void Step()
    {
        if (!Open7C) return;
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x92);
            return;
        }
        if (_barsB4 is { } bars)
        {
            var player = client.GetPlayerObject();
            if (bars.Object04 != player) bars.SetObject(player);
            bars.Step();
        }
        StepMultibox();
        if (_waitingB0 is null || SClient?.Bridge128C is { } bridge && bridge.CameraIndex1C != bridge.CameraIndex18) return;
        _waitingB0.Open();
        bool hold = _waitingB0 == Cargo9C;
        Take(ref _waitingB0, null);
        if (!hold) return;
        if (_besideAC is null) return;
        if (_besideAC == Equipment98) Open(Equipment);
        else if (_besideAC == VaultA0) Open(Vault);
        else
        {
            EnbRetailReport.ReportAssertionFailure(0x00B90A8C, File, 0xBD);
            Take(ref _besideAC, null);
        }
    }

    /// <summary>vt+0x7C 00694B10(view, open) (RET 8): its windows go to that view, closed.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        // Retail opens it again only over 00695FE0; a view it is in already changes nothing.
        if (view == View48) return;
        Equipment98?.SetView(view, false);
        Cargo9C?.SetView(view, false);
        VaultA0?.SetView(view, false);
        CharacterA4?.SetView(view, false);
        ConnectionB8?.SetView(view, false);
        StarMapA8?.SetView(view, false);
        Take(ref _besideAC, null);
        SetViewBase(view, open);
    }

    // ---- the keys ----

    private static ReadOnlySpan<byte> NameOf(int key) => key switch
    {
        PingKey => "Toggle Ping"u8, EquipmentKey => "Equipment"u8, CargoKey => "Cargo"u8, VaultKey => "Vault"u8, CharacterKey => "Character"u8, MissionsKey => "Missions"u8, NavMapKey => "Nav Map"u8, _ => "Galaxy Map"u8,
    };

    /// <summary>vt+0x70 00694BE0(keys) (RET 4). None: reported (line 0x1CA).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x1CA);
            return;
        }
        for (int key = PingKey; key <= GalaxyMapKey; key++) keys.AddKeys(Keys4C, NameOf(key), key);
    }

    /// <summary>vt+0x74 00695110(keys) (RET 4). None: reported (line 0x1D9).</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x1D9);
            return;
        }
        for (int key = PingKey; key <= GalaxyMapKey; key++) keys.RemoveKeys(Keys4C, NameOf(key));
    }

    // The vault was opened in space: the server hears neither of that nor of its end.
    private bool _onlyLooked;

    /// <summary>vt+0x68 00693E70(id) (RET 4): a button or a key opens its window, or closes it when it is open; what opens shuts the menu of the options. The sound: SR_scifielectronic40 when the map, the character or the ship was opened by its
    /// button, or the hold by its key, else 42. True for all but a number it does not know, and while <see cref="WorksBC"/> is off for that too.</summary>
    public override bool OnAction(int id)
    {
        if (!WorksBC) return true;
        if (id == MultiboxButton)
        {
            PressMultibox();
            return true;
        }
        if (Apart && id is ShipButton or CargoKey or EquipmentKey or VaultKey)
        {
            Toggle(id switch { EquipmentKey => Equipment, VaultKey => Vault, _ => Cargo });
            ShutMenu();
            EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav\0"u8);
            return true;
        }
        if (OwnCharacter is { } own && id is CharacterButton or CharacterKey or MissionsKey)
        {
            own.Toggle(id == MissionsKey ? own.Missions : own.Skills);
            ShutMenu();
            return true;
        }
        bool opened = false;
        switch (id)
        {
            case MapButton or NavMapKey when OwnMaps is { } station && SClient is { IsStationShown: true }:
                opened = station.Station.Toggle();
                ShutMenu();
                break;
            case MapButton or NavMapKey when OwnMaps is not null:
                if (ToggleSectorMap() is not { } shown) return true;
                opened = shown;
                break;
            case GalaxyMapKey when OwnMaps is { } maps:
                if (maps.ToggleGalaxy() is not { } galaxy) return true;
                opened = galaxy;
                ShutMenu();
                break;
            case MapButton: opened = Press(Map); break;
            case CharacterButton: opened = Press(Character); break;
            case ShipButton or CargoKey:
                opened = !IsOpen(Cargo);
                if (opened)
                {
                    Open(Cargo);
                    ShutMenu();
                    break;
                }
                Close(Cargo, true);
                Close(Equipment, true);
                Close(Vault, true);
                break;
            case OptionsButton:
                if (SClient?.ChatPanel127C is { } chat && !ShutMenu()) chat.OpenMenu(1);
                break;
            case PingKey:
                if (ConnectionB8 is { Open7C: true }) ConnectionB8.Close();
                else ConnectionB8?.Open();
                break;
            case EquipmentKey:
                if (IsOpen(Equipment))
                {
                    Close(Cargo, true);
                    Close(Equipment, true);
                    break;
                }
                OpenBeside(Equipment, Equipment98);
                ShutMenu();
                break;
            case VaultKey:
                if (SClient?.IsStationShown != true) return true;
                if (IsOpen(Vault))
                {
                    Close(Cargo, true);
                    Close(Vault, true);
                    break;
                }
                OpenBeside(Vault, VaultA0);
                ShutMenu();
                break;
            case CharacterKey or MissionsKey:
                PressCharacter(id - CharacterKey);
                break;
            case NavMapKey or GalaxyMapKey:
                PressMap(id - NavMapKey);
                break;
            default:
                return false;
        }
        if (EnbRslSoundSystem.LoadAudioResource(opened ? "SR_scifielectronic40.wav"u8 : "SR_scifielectronic42.wav"u8, 0) is { } sound)
        {
            sound.SetPan(0.5f);
            sound.Play(true);
            sound.Release();
        }
        return true;
    }

    // The buttons 1 and 2: true: it is to be opened.
    private bool Press(int window)
    {
        if (IsOpen(window))
        {
            Close(window, true);
            return false;
        }
        Open(window);
        ShutMenu();
        return true;
    }

    // The hold first, and beside it the other one once the hold is there; with a hold that is open the other one at once.
    private void OpenBeside(int window, EnbInterfaceWindow? beside)
    {
        if (Open(Cargo)) Take(ref _besideAC, beside);
        else Open(window);
    }

    // The keys 0xA and 0xB: closed when it shows that page, else to that page.
    private void PressCharacter(int page)
    {
        if (CharacterA4 is null) return; // retail has one always
        var pages = CharacterA4 as IEnbCharacterWindow;
        if (!CharacterA4.Open7C)
        {
            pages?.ShowPage(page);
            Open(Character);
            ShutMenu();
        }
        else if (pages?.Shows(page) == true) Close(Character, true);
        else pages?.ShowPage(page);
    }

    // The keys 0xC and 0xD.
    private void PressMap(int which)
    {
        if (StarMapA8 is not { } map) return; // retail has one always
        if (!map.Open7C)
        {
            map.ShowOther(which);
            Open(Map);
        }
        else if (map.Shows(which))
        {
            Close(Map, true);
            return;
        }
        else map.ShowOther(which);
        ShutMenu();
    }

    /// <summary>In line everywhere: +0x104 of the chat window (00694AA0), the menu of the options: closed, and it is told so (+0x98). False: there is none.</summary>
    private bool ShutMenu() => SClient?.ChatPanel127C?.ShutMenu() ?? false;

    /// <summary>Next's own, for the Modern UI: the sector map and the galaxy map are windows of their own, so their button and keys open and close each alone and at once, whatever else is open. None: as in retail.</summary>
    internal EnbOwnMaps? OwnMaps;

    /// <summary>Next's own, for the Modern UI: the pages of the window of the character are windows of their own, and that window stays closed. None: as in retail.</summary>
    internal EnbOwnCharacter? OwnCharacter;

    /// <summary>The sector map: opened (true) or closed. Null: nothing was done, for the bridge turns, or the player is in a station, where the button opens the map of that (<see cref="EnbOwnStationMap"/>).</summary>
    internal bool? ToggleSectorMap()
    {
        if (StarMapA8 is not { } map || SClient is not { IsStationShown: false } sclient) return null;
        var bridge = sclient.Bridge128C;
        if (bridge is not null && bridge.CameraIndex1C != bridge.CameraIndex18) return null;
        if (map.Open7C && map.Shows(0))
        {
            Close(Map, true);
            return false;
        }
        map.ShowOther(0);
        if (!map.Open7C)
        {
            sclient.SendUiTrigger(0x13);
            map.Open();
            bridge?.TurnTo(3);
        }
        ShutMenu();
        return true;
    }

    // ---- which is open ----

    /// <summary>006956C0(window) (RET 8): the window of that number. Another number: asserted (00B6F5E0, line 0x20D), none.</summary>
    private EnbInterfaceWindow? Find(int window)
    {
        switch (window)
        {
            case Cargo: return Cargo9C;
            case Equipment: return Equipment98;
            case Character: return CharacterA4;
            case Vault: return VaultA0;
            case Map: return StarMapA8;
        }
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x20D);
        return null;
    }

    /// <summary>00695C50(window) (RET 4).</summary>
    public bool IsOpen(int window) => Find(window) is { Open7C: true };

    /// <summary>00695D70(window) (thunk 004022C0, RET 4).</summary>
    public void Toggle(int window)
    {
        if (IsOpen(window)) Close(window, true);
        else Open(window);
    }

    /// <summary>00695780(window) (thunk, RET 4): it waits for the bridge (<see cref="Step"/>), the others are closed, but the equipment and the vault leave the hold open; the server is told, and the bridge turns to the hold, the character and the map. False: it is
    /// open already, or the bridge turns. Reported: no client (line 0x215), no sclient (0x217).</summary>
    public bool Open(int window)
    {
        if (Client40 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x215);
            return false;
        }
        if (SClient is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0x217);
            return false;
        }
        if (Apart && window is Cargo or Equipment or Vault)
        {
            if (Find(window) is not { Open7C: false } alone) return false;
            if (alone is EnbVaultWindow vault) _onlyLooked = vault.IsOnlyLookedAt;
            if (window != Vault || !_onlyLooked) sclient.SendUiTrigger(TriggerOf(window));
            alone.Open();
            return true;
        }
        var bridge = sclient.Bridge128C;
        if (bridge is not null && bridge.CameraIndex1C != bridge.CameraIndex18) return false;
        Take(ref _waitingB0, Find(window));
        if (_waitingB0 is null) return false;
        if (_waitingB0.Open7C)
        {
            Take(ref _waitingB0, null);
            return false;
        }
        for (int i = 0; i < 5; i++) if (i != window && (window is not (Equipment or Vault) || i != Cargo) && !(Apart && i is Cargo or Equipment or Vault)) Close(i, false);
        sclient.SendUiTrigger(TriggerOf(window));
        if (window is Cargo or Character or Map) bridge?.TurnTo(window switch { Cargo => 1, Character => 2, _ => 3 });
        return true;
    }

    // What the server is told when that one opens.
    private static int TriggerOf(int window) => window switch { Cargo => 0, Equipment => 0xF, Character => 2, Vault => 0x11, _ => 0x13 };

    /// <summary>00695A00(window, the bridge too) (RET 8): closed when it is open, and the server is told. With the hold goes what is beside it. The bridge turns home; not for the equipment and the vault.</summary>
    public void Close(int window, bool bridge)
    {
        if (Find(window) is not { Open7C: true } it) return;
        it.Count3C++;
        it.Close();
        var sclient = SClient;
        switch (window)
        {
            case Cargo:
                Take(ref _besideAC, null);
                sclient?.SendUiTrigger(1);
                if (Apart) break;
                Close(Equipment, false);
                Close(Vault, false);
                break;
            case Equipment: sclient?.SendUiTrigger(0x10); break;
            case Character: sclient?.SendUiTrigger(3); break;
            case Vault when _onlyLooked: _onlyLooked = false; break;
            case Vault: sclient?.SendUiTrigger(0x12); break;
            case Map: sclient?.SendUiTrigger(0x14); break;
        }
        // (The other map of the Modern UI is on the same side of the bridge.)
        if (bridge && window is not (Equipment or Vault) && !(Apart && window == Cargo) && !(window == Map && OwnMaps is { Galaxy.IsOpen: true }))
        {
            if (Client40 is null) EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0x278);
            else sclient?.Bridge128C?.TurnTo(0);
        }
        it.Release();
    }

    /// <summary>00695F40: all of them.</summary>
    public void CloseAll()
    {
        OwnMaps?.Galaxy.Close();
        OwnCharacter?.CloseAll();
        if (StarMapA8 is { Open7C: true }) Close(Map, true);
        if (CharacterA4 is { Open7C: true }) Close(Character, true);
        if (VaultA0 is { Open7C: true }) Close(Vault, true);
        if (Cargo9C is { Open7C: true }) Close(Cargo, true);
        if (Equipment98 is { Open7C: true }) Close(Equipment, true);
    }

    /// <summary>00695FE0(on) (RET 4): it is there and works, or it is away with all its windows.</summary>
    public void SetWorks(bool on)
    {
        if (WorksBC == on) return;
        WorksBC = on;
        if (on) Open();
        else
        {
            CloseAll();
            Close();
        }
    }

    /// <summary>00695DC0(on) (RET 4).</summary>
    public void ChooseInHold(bool on)
    {
        Cargo9C!.SetChooses(on);
        if (on) Open(Cargo);
        else Close(Cargo, true);
    }

    /// <summary>00695680.</summary>
    public EnbInventoryWindow? Hold => Cargo9C;

    /// <summary>00695CE0.</summary>
    public bool IsAnyOpen => Cargo9C is { Open7C: true } || Equipment98 is { Open7C: true } || VaultA0 is { Open7C: true } || CharacterA4 is { Open7C: true } || StarMapA8 is { Open7C: true } || _waitingB0 is not null;

    /// <summary>00695E10(kind, how many, in how many slots) (thunk, RET 0xC): in the equipment, the hold and the vault. (A place for a number that is null, lines 0x2C6 and 0x2C7, cannot be here.)</summary>
    public void CountOwned(int kind, out int items, out int slots)
    {
        Equipment98!.Count(kind, out items, out slots);
        Cargo9C!.Count(kind, out int more, out int moreSlots);
        items += more;
        slots += moreSlots;
        VaultA0!.Count(kind, out more, out moreSlots);
        items += more;
        slots += moreSlots;
    }
}
