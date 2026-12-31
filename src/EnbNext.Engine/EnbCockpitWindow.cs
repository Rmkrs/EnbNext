using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The window that asks a player without a ship that flies whether he wants to be towed (0x1B4 bytes, constructor 00551FB0; ui_avatar_dialog.cpp), as the cockpit uses it: <see cref="EnbAvatarDialog"/>,
/// which the sclient makes (<see cref="IEnbInterfaceClient.MakeRescueDialog"/>).</summary>
public unsafe interface IEnbRescueDialog
{
    void Load();
    void SetView(EnbUiView? view, bool open);
    /// <summary>In 00584690: what the packet 0x90 says of the ship is written into it, and it opens.</summary>
    void Show(EnbIncapacitanceDetailsPacket* packet);
    void Close();
    /// <summary>+0x7C.</summary>
    bool IsOpen { get; }
    /// <summary>00553A40: what the player chose: 0 the tow, 1 the distress beacon, -1 nothing.</summary>
    int GetAnswer();
    void Release();
}

/// <summary>The cockpit of the main view (its +0x1D0; 0x178 bytes, vtable 00AF0CFC, constructor 0057D830; ui_cpit.cpp): the model TSI01A with the buttons of the flight, the speed, the three gauges of the player's ship and the frame round space, and the
/// windows that belong to it: the scanner, the shortcut bar, a wreck's hold, what is mined. <para>What the player does with the engine is told to the server and flown at once: a button or a key once for as long as it is held; a second held on the button,
/// the key "Lock", or with the option "Cpit_ThrottleClickLocks" each press, and the ship flies on by itself. The server can lock the speed ("LockSpeed") and the steering ("LockOrient").</para> Type: base +0xAC, +0x178.</summary>
public sealed unsafe partial class EnbCockpitWindow : EnbMeshWindow, IEnbSClientCockpit, IEnbDamageFeedback, IEnbCockpitItemsOwner, IEnbServerCockpit
{
    /// <summary>00B7E5F0: ui_cpit.cpp.</summary>
    private const uint File = 0x00B7E5F0, NoTarget = 0x00B7E8C0;

    /// <summary>The numbers of the keys and of the gadgets (005806E0).</summary>
    public const int PressWarp = 2, ReleaseWarp = 3, Forward = 8, Backward = 9, ToggleForward = 0xA, LockForward = 0xB, LockBackward = 0xC, Stop = 0xD, Left = 0x10, Right = 0x11, EndTurn = 0x12, Up = 0x13, Down = 0x14, EndTilt = 0x15;

    /// <summary>The way of the ship (+0x144): with the button held, and by itself. (5 and 6, a speed no ship has, had the numbers 0xE and 0xF, which no key gives.)</summary>
    public const int Still = 0, Ahead = 1, Astern = 2, AheadLocked = 3, AsternLocked = 4;

    // What the packet 0x14 says.
    private const int MoveAhead = 0, MoveAstern = 1, MoveAheadLocked = 2, MoveAsternLocked = 3, MoveStop = 4;

    /// <summary>How fast the light of a button runs: held, and by itself.</summary>
    private const float Runs = 1f, RunsByItself = 2f;

    private static ReadOnlySpan<byte> LayoutFile => "fc_cpit.ini\0"u8;
    /// <summary>00BE5BD0, filled by 0057D590.</summary>
    private static ReadOnlySpan<byte> CriticalSound => "critical_hit_1.wav"u8;
    private static ReadOnlySpan<byte> LocksOption => "Cpit_ThrottleClickLocks"u8;
    private static readonly byte* s_maxSpeed = EnbInternedText.Intern("MaxSpeed"u8), s_minSpeed = EnbInternedText.Intern("MinSpeed"u8), s_lockSpeed = EnbInternedText.Intern("LockSpeed"u8), s_lockOrient = EnbInternedText.Intern("LockOrient"u8),
        s_following = EnbInternedText.Intern("IsAutoFollowing"u8), s_available = EnbInternedText.Intern("WarpAvailable"u8), s_warpState = EnbInternedText.Intern("PrivateWarpState"u8), s_warpTime = EnbInternedText.Intern("WarpTriggerTime"u8);

    // What it shows the contents of (+0xF4 the wreck, +0x110 what is mined; 0x1C bytes each): when that goes away, so does the window.
    private sealed class HulkListener(EnbCockpitWindow owner) : EnbObjectUpdateListener
    {
        // vt+4 00584AF0.
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.CloseHulk();
    }

    private sealed class HarvestListener(EnbCockpitWindow owner) : EnbObjectUpdateListener
    {
        // vt+4 00584BE0.
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.EndHarvest();
    }

    /// <summary>+0xB0: the frame round space (tsi01_gutter), counted.</summary>
    public EnbRenderObjClass? GutterB0 { get; private set; }
    /// <summary>+0xB4: the button of the warp; +0xB8 / +0xBC: ahead, astern; +0xC0 / +0xC4: to the left, to the right.</summary>
    public EnbWarpButtonGadget? WarpB4 { get; private set; }
    public EnbHeldButtonGadget? AheadB8 { get; private set; }
    public EnbHeldButtonGadget? AsternBC { get; private set; }
    public EnbMovingButtonGadget? LeftC0 { get; private set; }
    public EnbMovingButtonGadget? RightC4 { get; private set; }
    /// <summary>+0xC8: a wreck's hold; +0xCC: what can be mined.</summary>
    public EnbCockpitItemsWindow? HulkC8 { get; private set; }
    public EnbCockpitItemsWindow? HarvestCC { get; private set; }
    /// <summary>+0xD0: the gauges of the player's ship.</summary>
    public EnbShipHealthGauges? GaugesD0 { get; private set; }
    /// <summary>+0xD4.</summary>
    public EnbScannerWindow? ScannerD4 { get; private set; }
    /// <summary>+0xDC.</summary>
    public EnbShortcutBarWindow? ShortcutsDC { get; private set; }
    /// <summary>+0xE0: it asks a player whose ship is out of order; +0xE4: it has been asked.</summary>
    private IEnbRescueDialog? _rescueE0;
    public IEnbRescueDialog? RescueE0 => _rescueE0;
    private bool _rescueAskedE4;
    /// <summary>+0xF4 / +0x110, and their +4: the wreck, and what is mined.</summary>
    private readonly HulkListener _hulkF4;
    private readonly HarvestListener _harvest110;
    public EnbClientGameObject? CurrentHulkF8 { get; private set; }
    public EnbClientGameObject? CurrentHarvest114 { get; private set; }
    /// <summary>+0x130: the speed that is written.</summary>
    private int _shownSpeed130 = 0xFFFFFF;
    public int ShownSpeed130 => _shownSpeed130;
    /// <summary>+0x134 / +0x138: the turn and the tilt the server knows of.</summary>
    public int Turn134 { get; private set; }
    public int Tilt138 { get; private set; }
    /// <summary>+0x13C: "Cpit_ThrottleClickLocks".</summary>
    public bool ClickLocks13C { get; private set; } = true;
    /// <summary>+0x13D: the ship is out of order, and that is shown.</summary>
    public bool IsOutOfOrder13D { get; private set; }
    /// <summary>+0x13E: the button of the warp is to be looked at anew, whatever is new; +0x13F: a tow is on its way; +0x140: the distress beacon is on.</summary>
    private bool _anew13E, _towed13F, _beacon140;
    /// <summary>+0x144.</summary>
    public int Way144 { get; private set; }
    /// <summary>+0x148: it is shown.</summary>
    private bool _shown148;
    /// <summary>+0x150: the last "WarpAvailable" allowed it.</summary>
    private bool _canWarp150;
    /// <summary>+0x154: "SpeedDisplay", not counted.</summary>
    public EnbInterfaceTextElementRenderObj? SpeedText154 { get; private set; }
    /// <summary>+0x15C (+0x160 how many): the numbers of the damage that rise.</summary>
    private readonly EnbStdVector<EnbInterfaceTextElementRenderObj?> _damage158 = new();
    /// <summary>+0x16C, +0x170, +0x174: the lights of the engine ahead, astern and of the warp, counted.</summary>
    private EnbRenderObjClass? _aheadOn16C, _asternOn170, _warpOn174;

    /// <summary>+0xAC: the click into space and the steering with the right mouse button; none for a view that is no main view, which only a test has.</summary>
    public EnbSpaceGadget? SpaceAC { get; private set; }

    /// <summary>0057D830(view, layer) (RET 8; decompile).</summary>
    public EnbCockpitWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("TSI01A", 1), view, in layer, 0x178)
    {
        _hulkF4 = new HulkListener(this);
        _harvest110 = new HarvestListener(this);
        GutterB0 = EnbW3DAssetManager.Instance!.CreateRenderObj("tsi01_gutter");
        if (GutterB0 is { } gutter) EnbRenderObjFunctions.SetSortLevel(gutter, 0x20, false);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C!);
    }

    /// <summary>0050C74D..0050C7E9 in InitializeMainViewUiInterfaces 0050C690 (raw): made in the layer of the view, loaded, and among the windows that the view steps and gives the keys to (ClientViewAttachInterface).</summary>
    public static EnbCockpitWindow Make(EnbUiView view)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        var cockpit = new EnbCockpitWindow(view, in layer);
        layer.Release();
        cockpit.Load();
        view.Attach(cockpit);
        return cockpit;
    }

    private EnbRenderObjClass Model => Mesh84.Model1C!;

    // ---- made and freed ----

    /// <summary>vt+0x54 InitializeCockpitHud 0057DD20 (raw). The view is asserted to be the main view (line 0x121). The parts of the gutter get the opacity the player wants ("Radar_Gutter_Opacity").</summary>
    public override void Load()
    {
        var client = Client40!;
        var options = client.OptionsManager;
        ClickLocks13C = options?.GetBoolean(LocksOption) ?? false;
        float opacity = options?.GetFloat("Radar_Gutter_Opacity"u8) ?? 0f;
        foreach (char side in "lrtb")
        {
            if (GutterB0?.GetSubObjectByName("tsi01_gutter.gutter_" + side) is not { } part) continue;
            var info = part.GetMaterialInfo();
            if (!info.IsNull)
            {
                info.VertexMaterials[0]?.SetOpacity(opacity);
                info.ReleaseRef();
            }
            part.ReleaseRef();
        }
        if (View48 is not EnbMainView) EnbRetailReport.ReportAssertionFailure(0x00B7E704, File, 0x121);
        SpeedText154 = EnbAttachedTexts.Instance!.Get("SpeedDisplay\0"u8, Model);

        // The whole screen behind everything else: space, and before it the wheel and the mouse beside every gadget.
        if (View48 is EnbMainView main)
        {
            SpaceAC = new EnbSpaceGadget(0, 0, 640, 480, main);
            SpaceAC.SetLastSortGroup(true);
            SpaceAC.SetSort(1000);
            Gadgets64.Add(SpaceAC, 0x48, View48, true, false);
            AddMeshGadget(SpaceAC);
        }
        var centre = new EnbCentreGadget(0, 0, 640, 480, client);
        centre.SetLastSortGroup(true);
        centre.SetSort(999);
        Gadgets64.Add(centre, 0x4D, View48, true, false);

        var sclient = client.GetSClient();
        HulkC8 = new EnbCockpitItemsWindow(this, sclient, EnbInventoryWindowKind.HulkCargo);
        HulkC8.Load();
        HulkC8.SetView(View48, false);
        HarvestCC = new EnbCockpitItemsWindow(this, sclient, EnbInventoryWindowKind.HarvestCargo);
        HarvestCC.Load();
        HarvestCC.SetView(View48, false);
        ScannerD4 = new EnbScannerWindow(View48!, in Layer88);
        ScannerD4.Load();
        View48!.Attach(ScannerD4);
        GaugesD0 = new EnbShipHealthGauges(Model, in Layer88, this, -1);
        ShortcutsDC = new EnbShortcutBarWindow(View48, in Layer88);
        ShortcutsDC.JoinWindow(this);
        ShortcutsDC.Load();
        View48.Attach(ShortcutsDC);
        _rescueE0 = sclient?.MakeRescueDialog();
        _rescueE0?.Load();
        _rescueE0?.SetView(View48, false);

        var part1 = Mesh84.FindSubObject("WARP");
        var part2 = Mesh84.FindSubObject("WARP_BAR");
        WarpB4 = new EnbWarpButtonGadget(part1, part2, in Layer88);
        Add(WarpB4, 1, "WARP\0"u8, part1, part2);
        LeftC0 = MakeTurn("LEFT", 6, "LEFT\0"u8);
        RightC4 = MakeTurn("RIGHT", 7, "RIGHT\0"u8);
        AheadB8 = MakeThrottle("THROTTLE", "THROTTLE\0"u8);
        AsternBC = MakeThrottle("REVERSE", "REVERSE\0"u8);
        _aheadOn16C = Model.GetSubObjectByName("throttle_on");
        _asternOn170 = Model.GetSubObjectByName("reverse_on");
        _warpOn174 = Model.GetSubObjectByName("warp_on");
        _aheadOn16C?.SetHidden(true);
        _asternOn170?.SetHidden(true);
        _warpOn174?.SetHidden(true);

        // Next's own.
        NextAutopilot = EnbNextRoundButton.Make(this, "A\0"u8, -1);
        if (NextAutopilot is not null) Gadgets64.Add(NextAutopilot, 0, View48);
        NextMeter = EnbNextRoundButton.Make(this, "D\0"u8, 1);
        if (NextMeter is not null) Gadgets64.Add(NextMeter, 0, View48);

        var back = new EnbWindowBackGadget(Model);
        back.SetView(in Layer88);
        Gadgets64.Add(back, 0x4F, View48, true, false);
    }

    /// <summary>Not in the original client: the button of the autopilot; null: the parts it is made of are not there.</summary>
    public EnbNextRoundButton? NextAutopilot { get; private set; }

    /// <summary>And that of the damage meter.</summary>
    public EnbNextRoundButton? NextMeter { get; private set; }

    private EnbMovingButtonGadget MakeTurn(string name, int id, ReadOnlySpan<byte> tooltip)
    {
        var robj = Mesh84.FindSubObject(name);
        var texture = Mesh84.FindSubObject(name + "_UV");
        var button = new EnbMovingButtonGadget(robj, texture, in Layer88, -1, 0, 3);
        Add(button, id, tooltip, robj, texture);
        return button;
    }

    private EnbHeldButtonGadget MakeThrottle(string name, ReadOnlySpan<byte> tooltip)
    {
        var robj = Mesh84.FindSubObject(name);
        var texture = Mesh84.FindSubObject(name + "_UV");
        var button = new EnbHeldButtonGadget(robj, texture, in Layer88, -1, 0);
        Add(button, 4, tooltip, robj, texture);
        return button;
    }

    private void Add(EnbGadget button, int id, ReadOnlySpan<byte> tooltip, EnbRenderObjClass? robj, EnbRenderObjClass? other)
    {
        Gadgets64.Add(button, id, View48, true, false);
        button.SetLocalizedTooltip("UI_CPIT\0"u8, tooltip);
        AddMeshGadget(button);
        other?.ReleaseRef();
        robj?.ReleaseRef();
    }

    /// <summary>vt+0 0057DC50 -&gt; 0057EB80 (raw): its windows, the numbers, the texts of the model, the ini file, the gauges; the option is kept as it is. Not as in retail: one that is still shown is closed first, where retail has let its windows go by
    /// then and calls them through 0 (0057ED04).</summary>
    protected override void Destruct()
    {
        Close();
        HulkC8?.Release();
        HulkC8 = null;
        HarvestCC?.Release();
        HarvestCC = null;
        ScannerD4?.Release();
        ScannerD4 = null;
        ShortcutsDC?.Release();
        ShortcutsDC = null;
        _rescueE0?.Release();
        _rescueE0 = null;
        foreach (var text in _damage158.AsSpan())
        {
            text!.RemoveFromScene();
            text.ReleaseRef();
        }
        _damage158.Tidy();
        SpeedText154 = null;
        NextAutopilot = NextMeter = null;           // the list of the gadgets has them
        SpaceAC = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbGameFiles.Factory, LayoutFile);
        GaugesD0?.Destroy();
        GaugesD0 = null;
        if (Client40?.OptionsManager is { } options)
        {
            var option = options.FindBoolean(LocksOption);
            if (option != null) option->Value = ClickLocks13C ? (byte)1 : (byte)0;
            if (EnbIniClass.WritingFiles is { } writing) options.Save(EnbGameFiles.Factory, writing);
        }
        Let(ref _aheadOn16C);
        Let(ref _asternOn170);
        Let(ref _warpOn174);
        _hulkF4.Listen(null);
        _harvest110.Listen(null);
        GutterB0?.ReleaseRef();
        GutterB0 = null;
        base.Destruct();
    }

    private static void Let(ref EnbRenderObjClass? held)
    {
        held?.ReleaseRef();
        held = null;
    }

    // ---- as a window ----

    /// <summary>vt+0x7C 0057F010(view, open) (RET 8): with all its windows; the two of items stay closed.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        base.SetView(view, open);
        HulkC8?.SetView(view, false);
        HarvestCC?.SetView(view, false);
        ShortcutsDC?.SetView(view, open);
        ScannerD4?.SetView(view, open);
    }

    /// <summary>vt+0x58 0057F080 (raw): the gauges get the player's ship; the bar and the scanner open with it; the gutter goes into the scene on the level of the view.</summary>
    public override void Open()
    {
        if (_shown148) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _shown148 = true;
            if (Client40?.GetPlayerObject() is { } player && GaugesD0!.Target04 != player) GaugesD0.SetTarget(player);
            ShortcutsDC!.Open();
            ScannerD4!.Open();
            ShowWarpWord();
            OpenMesh();
            var behind = new EnbLocalInterfaceSort(View48, false);
            try { GutterB0?.AddToScene(Layer88.Scene1C!); }
            finally { behind.Close(); }
        }
        finally { sort.Close(); }
    }

    /// <summary>Not in the original client: with the scanner and the shortcut bar. The rail round space stays: the player hides it with an option of its own (<see cref="EnbNextLabels.IsStripHidden"/>). Space itself can still be clicked.</summary>
    internal override void SetUnseen(bool on)
    {
        if (on == IsUnseen) return;
        base.SetUnseen(on);
        ScannerD4!.SetUnseen(on);
        ShortcutsDC!.SetUnseen(on);
    }

    /// <summary>vt+0x5C 0057F1B0.</summary>
    public override void Close()
    {
        if (!_shown148) return;
        GutterB0?.RemoveFromScene();
        Mesh84.ClearOwnItems();
        Mesh84.DeleteItems(-1);
        HulkC8!.Close();
        HarvestCC!.Close();
        ShortcutsDC!.Close();
        ScannerD4!.Close();
        CloseMesh();
        _shown148 = false;
    }

    // 0057F240 and 0057FCC0: the names in control_keys.ini, each with the number of its press and that of its release; 0 when that says nothing.
    private readonly ref struct KeyName(ReadOnlySpan<byte> name, int press, int release)
    {
        public readonly ReadOnlySpan<byte> Name = name;
        public readonly int Press = press, Release = release;
    }

    private const int KeyCount = 11;
    private const uint OnRelease = 0x1000;

    private static KeyName KeyAt(int i) => i switch
    {
        0 => new("Stop"u8, Stop, 0),
        1 => new("Move Backward"u8, Backward, Stop),
        2 => new("Move Forward"u8, Forward, Stop),
        3 => new("Move Forward Toggle"u8, ToggleForward, 0),
        4 => new("Move Forward Lock"u8, LockForward, 0),
        5 => new("Move Backward Lock"u8, LockBackward, 0),
        6 => new("Tilt Down"u8, Down, EndTilt),
        7 => new("Tilt Up"u8, Up, EndTilt),
        8 => new("Turn Left"u8, Left, EndTurn),
        9 => new("Turn Right"u8, Right, EndTurn),
        _ => new("Warp"u8, PressWarp, ReleaseWarp),
    };

    /// <summary>vt+0x70 0057F240(keys) (RET 4). None are reported (line 0x26F).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x26F);
            return;
        }
        for (int i = 0; i < KeyCount; i++)
        {
            var key = KeyAt(i);
            keys.AddKeys(Keys4C, key.Name, key.Press);
            if (key.Release != 0) keys.AddKeys(Keys4C, key.Name, key.Release, (ushort)OnRelease);
        }
    }

    /// <summary>vt+0x74 0057FCC0(keys) (RET 4). None are reported (line 0x287).</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x287);
            return;
        }
        for (int i = 0; i < KeyCount; i++)
        {
            var key = KeyAt(i);
            keys.RemoveKeys(Keys4C, key.Name);
            if (key.Release != 0) keys.RemoveKeys(Keys4C, key.Name, (ushort)OnRelease);
        }
    }

    // ---- the numbers of the ship ----

    private EnbAuxDataObject* PlayerTree => Client40?.GetPlayerObject() is { } player ? player.AuxDataTree : null;

    // Valid, or with least = 2 come with the last update.
    private static EnbAuxDataValue<T>* Find<T>(EnbAuxDataObject* tree, byte* name, uint least = 1) where T : unmanaged
    {
        if (tree == null) return null;
        EnbAuxDataName key = default;
        key.Construct(name);
        var value = EnbAuxDataTrees.FindValidValue<T>(tree, &key);
        return value != null && value->Property.State >= least ? value : null;
    }

    /// <summary>0057D6C0(client, speed, orientation) (cdecl): what the server has locked.</summary>
    internal static void GetLocks(IEnbInterfaceClient client, out bool speed, out bool orientation)
    {
        var player = client.GetPlayerObject();
        var tree = player == null ? null : player.AuxDataTree;
        var first = Find<byte>(tree, s_lockSpeed);
        var second = Find<byte>(tree, s_lockOrient);
        speed = first != null && first->Value != 0;
        orientation = second != null && second->Value != 0;
    }

    /// <summary>In 005806E0 and 005821C0: a ship whose highest speed is known and not 0. Else the player is told; without a ship nothing.</summary>
    private bool HasEngine()
    {
        var tree = PlayerTree;
        if (tree == null) return false;
        var speed = Find<float>(tree, s_maxSpeed);
        if (speed != null && speed->Value != 0f) return true;
        Say(0x11, "Engine unavailable. Please wait.\0"u8);
        return false;
    }

    private void Say(int kind, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) Client40!.GetSClient()!.AddChatMessage(kind, p, false);
    }

    private static void Click() => EnbBridgeInterfaceMesh.PlaySound("ButtonClick01.wav"u8);

    // ---- the keys ----

    /// <summary>vt+0x68 HandleCockpitControlCommand 005806E0(number) (RET 4; raw where the ways are): true for each of its keys, whatever it did. The keys of the speed do nothing while the server has locked it or without an engine, those of the steering
    /// while that is locked, and one that is held already.</summary>
    public override bool OnAction(int id)
    {
        GetLocks(Client40!, out bool speedLocked, out bool steeringLocked);
        switch (id)
        {
            case PressWarp:
            case ReleaseWarp:
                if (WarpB4!.IsEnabled())
                {
                    EnbInputEvent none = default;
                    WarpB4.OnEvent(ref none, 0f, 0f, id == PressWarp ? 1u : 4u);
                }
                return true;
            case Forward:
                if (!speedLocked && HasEngine())
                {
                    Fly(MoveAhead, 1, Ahead);
                    NoteLocks(false, false);
                    AheadB8!.RunDimmed(true, Runs);
                    AsternBC!.RunDimmed(false, 0f);
                }
                return true;
            case Backward:
                if (!speedLocked && HasEngine())
                {
                    Fly(MoveAstern, -1, Astern);
                    NoteLocks(false, false);
                    AheadB8!.RunDimmed(false, 0f);
                    AsternBC!.RunDimmed(true, Runs);
                }
                return true;
            case ToggleForward:
            case LockForward:
                if (!speedLocked && HasEngine()) LockAhead(id == ToggleForward);
                return true;
            case LockBackward:
                if (!speedLocked && HasEngine()) LockAstern();
                return true;
            case Stop:
                if (Client40?.GetSClient() is EnbSClient { OwnPilot: { } pilot } && pilot.StopPressed()) return true; // Next's own
                if (speedLocked) return true;
                Fly(MoveStop, 0, Still);
                NoteLocks(false, false);
                AheadB8!.RunDimmed(false, 0f);
                AsternBC!.RunDimmed(false, 0f);
                return true;
            case Left: return Turn(steeringLocked, -1);
            case Right: return Turn(steeringLocked, 1);
            case EndTurn: return Turn(steeringLocked, 0);
            case Up: return Tilt(steeringLocked, 1);
            case Down: return Tilt(steeringLocked, -1);
            case EndTilt: return Tilt(steeringLocked, 0);
            // The numbers of the gadgets over the whole screen: nothing, but answered.
            case 0x48 or 0x4B or 0x4C or 0x4D or 0x4E: return true;
            default: return false;
        }
    }

    // The server and the ship itself.
    private void Fly(int move, int direction, int way)
    {
        Client40!.SendMove(move);
        Client40.SetThrust(direction);
        Way144 = way;
    }

    private void NoteLocks(bool ahead, bool astern)
    {
        AheadB8!.NotePressOnly(ahead);
        AsternBC!.NotePressOnly(astern);
    }

    /// <summary>The keys "Toggle" and "Lock": from a press ahead it only goes on by itself, without a word to the server (as in retail); from any other way that is told. When it goes ahead by itself already, "Toggle" stops it and "Lock" leaves it; astern both
    /// stop it.</summary>
    private void LockAhead(bool toggle)
    {
        switch (Way144)
        {
            case Ahead:
                RunByItself(AheadB8!);
                Way144 = AheadLocked;
                return;
            case AheadLocked when !toggle: return;
            case AheadLocked or AsternLocked:
                StopShip();
                return;
        }
        Client40!.SendMove(MoveAheadLocked);
        Client40.SetThrust(1);
        RunByItself(AheadB8!);
        AsternBC!.NotePressOnly(false);
        AsternBC.RunDimmed(false, 0f);
        Way144 = AheadLocked;
    }

    private void LockAstern()
    {
        switch (Way144)
        {
            case Astern:
                RunByItself(AsternBC!);
                Way144 = AsternLocked;
                return;
            case AheadLocked:
                StopShip();
                return;
            case AsternLocked: return;
        }
        Client40!.SendMove(MoveAsternLocked);
        Client40.SetThrust(-1);
        RunByItself(AsternBC!);
        AheadB8!.NotePressOnly(false);
        AheadB8.RunDimmed(false, 0f);
        Way144 = AsternLocked;
    }

    private static void RunByItself(EnbHeldButtonGadget button)
    {
        button.NotePressOnly(true);
        button.Run(RunsByItself);
        button.Undim();
    }

    private void StopShip()
    {
        Fly(MoveStop, 0, Still);
        AheadB8!.NotePressOnly(false);
        AheadB8.RunDimmed(false, 0f);
        AsternBC!.NotePressOnly(false);
        AsternBC.RunDimmed(false, 0f);
    }

    private bool Turn(bool locked, int way)
    {
        if (locked || Turn134 == way) return true;
        SetTurn(way);
        LeftC0!.RunDimmed(way < 0, way < 0 ? Runs : 0f);
        RightC4!.RunDimmed(way > 0, way > 0 ? Runs : 0f);
        return true;
    }

    private void SetTurn(int way)
    {
        Turn134 = way;
        Client40!.SendTurn(way);
        Client40.SteerSideways(way);
    }

    private bool Tilt(bool locked, int way)
    {
        if (locked || Tilt138 == way) return true;
        Tilt138 = way;
        Client40!.SendTilt(way);
        Client40.SteerUpwards(way);
        return true;
    }

    // ---- once a frame ----

    /// <summary>vt+0x60 UpdateCockpitController 00581670 (raw): the wreck's hold closes and the mining ends when the player looks at something else; the gauges, the lights and the speed; the buttons; the numbers of the damage that have risen far enough go;
    /// a ship that is out of order; what the player has answered to that.</summary>
    public override void Step()
    {
        var client = Client40!;
        var target = ScannerD4!.Target88;
        if (CurrentHulkF8 is not null && CurrentHulkF8 != target) CloseHulk();
        if (CurrentHarvest114 is { } harvest && harvest != target)
        {
            client.SendPlayerAction(0x11, harvest.ObjectId, 0);
            Hear(_harvest110, null);
        }
        var player = client.GetPlayerObject();
        if (player is not null)
        {
            if (GaugesD0!.Target04 != player) GaugesD0.SetTarget(player);
            Refresh(player);
        }
        NextAutopilot?.Step(IsUnseen ? null : (client.GetSClient() as EnbSClient)?.OwnPilot as IEnbAutopilot); // Next's own
        NextMeter?.Step(IsUnseen ? null : (client.GetSClient() as EnbSClient)?.OwnMeter);
        // Not in the original client: the strip at the edge is off.
        bool hides = (client.GetSClient() as EnbSClient)?.OwnLabels is { IsStripHidden: true };
        if (hides != _hidesStrip) GutterB0?.SetHidden(_hidesStrip = hides);
        StepWarp();
        StepThrust();
        StepTurn();
        for (int i = 0; i < _damage158.Count;)
        {
            var text = _damage158[i]!;
            if (!text.IsComplete())
            {
                i++;
                continue;
            }
            text.RemoveFromScene();
            text.ReleaseRef();
            _damage158.Erase(i, i + 1);
        }
        GaugesD0!.Step();
        if (client.GetSClient()!.IsPlayerIncapacitated()) StepOutOfOrder(player);
        else if (IsOutOfOrder13D)
        {
            WarpB4!.SetState(EnbWarpButtonState.Empty, 0);
            WarpB4.Run(0f);
            IsOutOfOrder13D = _beacon140 = _towed13F = false;
        }
        if (_rescueAskedE4 && _rescueE0 is { IsOpen: false } dialog)
        {
            int answer = dialog.GetAnswer();
            _rescueAskedE4 = false;
            if (answer == 0)
            {
                _towed13F = true;
                client.GetSClient()!.SendRescueRequest(true);
            }
            else if (answer == 1)
            {
                _beacon140 = !_beacon140;
                client.SendDistressBeacon(_beacon140);
                Say(0, _beacon140 ? "Distress beacon activated.\0"u8 : "Distress beacon deactivated.\0"u8);
            }
        }
        ShowWarpWord();
        base.Step();
    }

    /// <summary>In 00581670: the first time everything stops, the server hears it, and the button of the warp is full; then it is the one that calls for help.</summary>
    private void StepOutOfOrder(EnbClientGameObject? player)
    {
        if (!IsOutOfOrder13D)
        {
            var client = Client40!;
            client.GetSClient()!.ResetLoadedMap1368();
            Fly(MoveStop, 0, Still);
            AheadB8!.RunDimmed(false, 0f);
            AsternBC!.RunDimmed(false, 0f);
            client.SendTurn(0f);
            client.SteerSideways(0f);
            client.SendTilt(0f);
            client.SteerUpwards(0f);
            player?.EndWarp();
            WarpB4!.SetState(EnbWarpButtonState.Full, 0);
            WarpB4.Run(RunsByItself);
            IsOutOfOrder13D = true;
            _beacon140 = _towed13F = false;
        }
        if (_towed13F) return;
        WarpB4!.SetEnabled(true);
        SetWarpTooltip("RESCUE\0"u8);
        ShowWarpBrightness();
    }

    private void SetWarpTooltip(ReadOnlySpan<byte> key) => WarpB4!.SetLocalizedTooltip("UI_CPIT\0"u8, key);

    /// <summary>005845A0, and written out in 00581670: the word on the button of the warp is half as bright while that is off.</summary>
    private void ShowWarpBrightness()
    {
        var word = EnbAttachedTexts.Instance!.Get("WARP_CPIT\0"u8, Model);
        word.Field2FC = WarpB4!.IsEnabled() ? 1f : 0.5f;
        word.Byte4C5 = 0;
    }

    /// <summary>00584110 (raw): "Warp", or "Distress" for a ship that is out of order. As in retail "Space" is never shown, on a planet neither.</summary>
    private void ShowWarpWord()
    {
        var texts = EnbAttachedTexts.Instance!;
        texts.Get("WARP_CPIT\0"u8, Model).SetHidden(IsOutOfOrder13D);
        texts.Get("DISTRESS_CPIT\0"u8, Model).SetHidden(!IsOutOfOrder13D);
        texts.Get("SPACE_CPIT\0"u8, Model).SetHidden(true);
    }

    private void SwitchWarp(bool on, ReadOnlySpan<byte> tooltip)
    {
        WarpB4!.SetEnabled(on);
        ShowWarpBrightness();
        SetWarpTooltip(tooltip);
    }

    /// <summary>RefreshCockpitWarpAndEngineUi 005821C0(player's object) (RET 4; raw where the values are compared): what the server says of the engine, the steering and the warp, when it is new, and all of the warp after something else had the button; then the
    /// lights and the speed.</summary>
    private void Refresh(EnbClientGameObject player)
    {
        var client = Client40!;
        var tree = player.AuxDataTree;
        var newMost = Find<float>(tree, s_maxSpeed, 2);
        var locked = Find<byte>(tree, s_lockSpeed, 2);
        if (newMost != null || locked != null)
        {
            if (locked == null) locked = Find<byte>(tree, s_lockSpeed);
            bool engine = HasEngine(), on = engine && (locked == null || locked->Value == 0);
            AheadB8!.SetEnabled(on);
            AsternBC!.SetEnabled(on);
            WarpB4!.SetEnabled(on);
            if (engine) _anew13E = true;
            ShowWarpBrightness();
        }
        if (Find<byte>(tree, s_lockOrient, 2) is var orientation && orientation != null)
        {
            LeftC0!.SetEnabled(orientation->Value == 0);
            RightC4!.SetEnabled(orientation->Value == 0);
        }

        // 0079B600: the camera shows a landing, a docking, an arrival or a departure.
        bool away = client.GetSClient()!.IsCameraAway;
        if (away)
        {
            if (WarpB4!.IsEnabled())
            {
                WarpB4.SetEnabled(false);
                SetWarpTooltip("CANNOT_WARP\0"u8);
                _anew13E = true;
                ShowWarpBrightness();
            }
        }
        else if (IsOutOfOrder13D)
        {
            if (!_anew13E)
            {
                WarpB4!.SetEnabled(true);
                SetWarpTooltip("RESCUE\0"u8);
                _anew13E = true;
            }
            else if (_towed13F) WarpB4!.SetEnabled(false);
        }
        else if (client.GetSClient()!.Mode136C is var mode && mode is 1 or 5) SwitchWarp(false, mode == 1 ? "ON_PLANET\0"u8 : "GAS_GIANT\0"u8);
        else RefreshWarp(tree);

        ShowSpeed(player, tree, away);
    }

    // The middle of 005821C0.
    private void RefreshWarp(EnbAuxDataObject* tree)
    {
        uint least = _anew13E ? 1u : 2u;
        var available = Find<int>(tree, s_available, least);
        if (available != null)
        {
            _canWarp150 = available->Value == 2;
            SwitchWarp(_canWarp150, _canWarp150 ? "WARP\0"u8 : available->Value == 1 ? "NO_WARP\0"u8 : "CANNOT_WARP\0"u8);
        }
        var state = Find<int>(tree, s_warpState, least);
        if (state != null)
        {
            switch (state->Value)
            {
                case 0:
                    if (_canWarp150) SwitchWarp(true, "WARP\0"u8);
                    else
                    {
                        available = Find<int>(tree, s_available);
                        SwitchWarp(false, available != null && available->Value == 1 ? "NO_WARP\0"u8 : "CANNOT_WARP\0"u8);
                    }
                    break;
                case 1:
                    SetWarpTooltip("WARP_DONE\0"u8);
                    ShowWarpTime(tree, EnbWarpButtonState.Fills);
                    break;
                case 2:
                    SetWarpTooltip("WARP_DONE\0"u8);
                    _warpOn174?.SetHidden(false);
                    WarpB4!.SetState(EnbWarpButtonState.Pulses, 0);
                    WarpB4.Run(Runs);
                    (View48 as EnbMainView)?.Effects48.Add(EnbCameraEffects.Warp, 1f, 0f); // 006E32E0
                    Client40!.GetSClient()?.Bridge128C?.PlayGesture(0x20001, 1f, 0, -1); // 0053B710
                    break;
                case 3 or 6 or 7 or 8 or 9 or 0xB:
                    SwitchWarp(false, "WARP_WAIT\0"u8);
                    ShowWarpTime(tree, EnbWarpButtonState.Empties);
                    Client40!.GetSClient()?.Bridge128C?.PlayGesture(0x20000, 1f, 0, -1); // 0053B740
                    _warpOn174?.SetHidden(true);
                    break;
                case 4: SwitchWarp(false, "WARP_LOCKED\0"u8); break;
                case 5: SwitchWarp(false, "WARP_ENGINE_NOT_INSTALLED\0"u8); break;
                case 10: SwitchWarp(false, "WARP_LOW\0"u8); break;
            }
        }
        _anew13E = false;
    }

    private void ShowWarpTime(EnbAuxDataObject* tree, EnbWarpButtonState state)
    {
        EnbAuxDataName key = default;
        key.Construct(s_warpTime);
        var time = EnbAuxDataTrees.FindTime(tree, &key);
        if (time != null && time->Property.State != 0)
        {
            // shared/duration.h: the milliseconds in 32 bits; more than that is reported (line 0xBE).
            uint until;
            if (time->Value > int.MaxValue)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
                until = int.MaxValue;
            }
            else until = time->Value < int.MinValue ? 0x80000000 : (uint)time->Value;
            WarpB4!.SetState(state, until);
        }
        WarpB4!.Run(0f);
    }

    /// <summary>With the button or its keys, or with both buttons of the mouse in space.</summary>
    internal bool FliesAhead => Way144 is Ahead or AheadLocked || SpaceAC is { Thrusts49: true };

    // The end of 005821C0 (raw).
    private void ShowSpeed(EnbClientGameObject player, EnbAuxDataObject* tree, bool away)
    {
        var velocity = player.GetVelocity();
        float speed = MathF.Sqrt((float)((float)((float)(velocity.Z * velocity.Z) + (float)(velocity.Y * velocity.Y)) + (float)(velocity.X * velocity.X))) * 1000f;
        var transform = player.GetTransform28(true);
        if ((float)((float)(velocity.Z * transform.M31) + (float)(velocity.Y * transform.M21)) + (float)(velocity.X * transform.M11) < 0f) speed = -speed;
        _aheadOn16C?.SetHidden(!FliesAhead);
        _asternOn170?.SetHidden(Way144 is not (Astern or AsternLocked));
        if (away)
        {
            SpeedText154!.SetTextWidgetText("100\0"u8, 0);
            _shownSpeed130 = 100;
        }
        else if (unchecked((int)EnbX87.Ftol(speed)) is var whole && whole != _shownSpeed130)
        {
            _shownSpeed130 = whole;
            Span<byte> text = stackalloc byte[0x20];
            text.Clear();
            var line = new EnbCrtSnprintf(text, "%03d"u8);
            line.Int(whole);
            line.End();
            SpeedText154!.SetTextWidgetText(text, 0);
        }

        // At its highest speed the button counts how long it is held.
        bool ahead = Way144 is Ahead or AheadLocked;
        if (ahead || Way144 is Astern or AsternLocked)
        {
            var most = Find<float>(tree, ahead ? s_maxSpeed : s_minSpeed);
            if (most == null) return;
            float near = most->Value * 0.99f;
            if (ahead ? near < speed : speed < near)
            {
                var button = ahead ? AheadB8! : AsternBC!;
                if (button.Mode80 == 0) button.CountTime(true);
                SpeedText154!.SetActiveColour(true);
                return;
            }
        }
        SpeedText154!.SetActiveColour(false);
    }

    /// <summary>ProcessWarpButtonInput 00583250 (raw): a press asks the server for the warp, along the way the radar has made, and the ship stops by itself; while the way is not there yet the player is told. On a planet the camera leaves with the ship
    /// (17). A ship that is out of order asks what can be done for it. No radar is reported (line 0x64F).</summary>
    private void StepWarp()
    {
        var button = WarpB4!;
        if (button.IsEnabled() && button.Pressed64)
        {
            Click();
            var client = Client40!;
            var sclient = client.GetSClient()!;
            if (IsOutOfOrder13D)
            {
                if (!_towed13F && !_rescueAskedE4) client.SendRescueDetailsRequest();
            }
            else if (sclient.Mode136C == 0)
            {
                if (sclient.PrepareWarp1354() is not { } ready)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B7EA38, File, 0x64F);
                    return;
                }
                if (ready)
                {
                    if ((sclient as EnbSClient)?.OwnPilot?.WarpPressed() != true) BeginWarp(); // Not in the original client: the group's pilot has it
                }
                else Say(0x11, "Warp path has not finished building!  Press warp again.\0"u8);
                AsternBC!.RunDimmed(false, 0f);
            }
            else if (sclient.Mode136C == 1) sclient.QueueCameraEvent(0x11);
        }
        button.Step();
        button.Forget();
    }

    // 005833A5: the server is asked, and the ship stops by itself. Next's autopilot begins it here too.
    internal void BeginWarp()
    {
        var client = Client40!;
        client.GetSClient()!.SendWarp();
        client.SteerUpwards(0f);
        client.SteerSideways(0f);
        client.SetThrust(0);
        Way144 = Still;
        AheadB8!.NotePressOnly(false);
        AheadB8.RunDimmed(false, 0f);
        AsternBC!.NotePressOnly(false);
    }

    /// <summary>ProcessThrustButtonInput 00583790 (raw): a press flies as long as it lasts, or with the option by itself; a second one stops the ship; held for a second at the highest speed it goes on by itself. While the ship follows another one
    /// both are off.</summary>
    private void StepThrust()
    {
        EnbHeldButtonGadget ahead = AheadB8!, astern = AsternBC!;
        if (!ahead.IsEnabled() && !astern.IsEnabled()) return;
        var tree = PlayerTree;
        if (tree == null) return;
        if (Find<byte>(tree, s_following, 2) != null)
        {
            ahead.RunDimmed(false, 0f);
            astern.RunDimmed(false, 0f);
            Way144 = Still;
            NoteLocks(false, false);
            return;
        }
        bool byItself = ahead.Mode80 == 2 || astern.Mode80 == 2;
        if (ahead.Released66 || astern.Released66 || (ahead.Pressed64 || astern.Pressed64) && byItself)
        {
            Click();
            Fly(MoveStop, 0, Still);
            ahead.RunDimmed(false, 0f);
            astern.RunDimmed(false, 0f);
            NoteLocks(false, false);
        }
        else if (ahead.Pressed64)
        {
            Click();
            if (ClickLocks13C)
            {
                Fly(MoveAheadLocked, 1, AheadLocked);
                ahead.RunDimmed(true, RunsByItself);
                NoteLocks(true, false);
            }
            else
            {
                Fly(MoveAhead, 1, Ahead);
                ahead.RunDimmed(true, Runs);
            }
        }
        else if (astern.Pressed64)
        {
            Click();
            if (ClickLocks13C)
            {
                Fly(MoveAsternLocked, -1, AsternLocked);
                astern.RunDimmed(true, RunsByItself);
                astern.NotePressOnly(true);
                ahead.NotePressOnly(false);
            }
            else
            {
                Fly(MoveAstern, -1, Astern);
                astern.RunDimmed(true, Runs);
            }
        }
        else if (ahead.TakeHeld(1f))
        {
            if (!ClickLocks13C) EnbBridgeInterfaceMesh.PlaySound("talk_auto_thrust_engaged.wav"u8);
            NoteLocks(true, false);
            ahead.RunDimmed(true, RunsByItself);
            Way144 = AheadLocked;
        }
        else if (astern.TakeHeld(1f))
        {
            // As in retail: the sound only with the option, and the way stays what it was.
            if (ClickLocks13C) EnbBridgeInterfaceMesh.PlaySound("talk_auto_thrust_engaged.wav"u8);
            NoteLocks(false, true);
            astern.RunDimmed(true, RunsByItself);
        }
        ahead.Step();
        astern.Step();
        ahead.Forget();
        astern.Forget();
    }

    /// <summary>ProcessHorizontalSteeringButtonInput 00583510 (decompile).</summary>
    private void StepTurn()
    {
        EnbMovingButtonGadget left = LeftC0!, right = RightC4!;
        if (!left.IsEnabled() && !right.IsEnabled()) return;
        if (left.Released66 || right.Released66)
        {
            Click();
            SetTurn(0);
            left.RunDimmed(false, 0f);
            right.RunDimmed(false, 0f);
        }
        else if (left.Pressed64)
        {
            Click();
            SetTurn(-1);
            left.RunDimmed(true, Runs);
        }
        else if (right.Pressed64)
        {
            Click();
            SetTurn(1);
            right.RunDimmed(true, Runs);
        }
        left.Step();
        right.Step();
        left.Forget();
        right.Forget();
    }

    // ---- what others ask of it ----

    /// <summary>00584A60.</summary>
    public void ResetForStart() => Way144 = Still;

    /// <summary>+0xD4, +0x88.</summary>
    public EnbClientGameObject? ShownTarget => ScannerD4?.Target88;

    private void Hear(HulkListener listener, EnbClientGameObject? obj)
    {
        CurrentHulkF8 = obj;
        listener.Listen(obj);
    }

    private void Hear(HarvestListener listener, EnbClientGameObject? obj)
    {
        CurrentHarvest114 = obj;
        listener.Listen(obj);
    }

    /// <summary>00582070, and written out elsewhere: the wreck is left, and the server's guide hears of it (12).</summary>
    private void CloseHulk()
    {
        if (CurrentHulkF8 is null) return;
        Client40!.GetSClient()!.SendUiTrigger(0xC);
        HulkC8!.Close();
        Hear(_hulkF4, null);
    }

    private void EndHarvest()
    {
        Hear(_harvest110, null);
        HarvestCC!.Close();
    }

    /// <summary>00581F90(wreck) (thunk 00410C49, RET 4), from the packet that opens it (00739770): only the one the player looks at. No wreck and no target are reported (lines 0x4AA, 0x4AD).</summary>
    public void AllowLoot(EnbClientGameObject? hulk)
    {
        if (hulk is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7E8DC, File, 0x4AA);
            return;
        }
        if (ShownTarget is not { } target)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTarget, File, 0x4AD);
            return;
        }
        if (hulk != target) return;
        Hear(_hulkF4, hulk);
        HulkC8!.Open();
        Client40!.GetSClient()!.SendUiTrigger(0xB);
    }

    /// <summary>005820C0(on) (thunk 00402DDD, RET 4), from the packet 00739868: the mining of what the player looks at begins or ends. One that is mined already is asserted (line 0x4CB), and so is nothing to mine (0x4CD).</summary>
    public void ShowHarvest(bool on)
    {
        if (!on)
        {
            EndHarvest();
            return;
        }
        if (CurrentHarvest114 is not null) EnbRetailReport.ReportAssertionFailure(0x00B7E900, File, 0x4CB);
        Hear(_harvest110, ShownTarget);
        if (CurrentHarvest114 is null) EnbRetailReport.ReportAssertionFailure(0x00B7E8E4, File, 0x4CD);
        HarvestCC!.Open();
    }

    /// <summary>HandleCockpitTargetControlCallback 00581CE0(window) (RET 4): the button of one of the two windows of items. Nothing is mined: reported (line 0x491); another window is asserted (line 0x499).</summary>
    public void OnItemsButton(EnbCockpitItemsWindow window)
    {
        if (window == HulkC8) CloseHulk();
        else if (window != HarvestCC) EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x499);
        else if (CurrentHarvest114 is not { } harvest) EnbRetailReport.ReportFailIfTriggered(0x00B7E8A4, File, 0x491);
        else
        {
            Client40!.SendPlayerAction(0x11, harvest.ObjectId, 0);
            Hear(_harvest110, null);
        }
    }

    /// <summary>Not in the original client: the press on the button of that window, if something is mined.</summary>
    public void LeaveHarvest()
    {
        if (CurrentHarvest114 is not null && HarvestCC is { } window) OnItemsButton(window);
    }

    /// <summary>00581E60 (thunk 004082DD): the wreck the player looks at is asked for its hold, or the one that is open closes. No target is reported (line 0x4A4).</summary>
    public void LootTarget()
    {
        if (CurrentHulkF8 is not null) CloseHulk();
        else if (ShownTarget is null) EnbRetailReport.ReportFailIfTriggered(NoTarget, File, 0x4A4);
        else Client40!.SendLootRequest();
    }

    /// <summary>CockpitQueueIncomingDamageFeedback 00583DC0(text, header, inflicted, emp) (RET 0x10; raw): they rise from the bar of the shield, or of the reactor. It takes over their counts. As in retail a critical hit is only heard with its header.</summary>
    public void QueueIncomingDamage(EnbInterfaceTextElementRenderObj text, EnbInterfaceTextElementRenderObj? header, int inflicted, bool emp)
    {
        string bone = emp ? "reactor_bar0" : "shield_bar0";
        Rise(text, bone);
        if (header is null) return;
        Rise(header, bone);
        HearCritical(inflicted);
    }

    internal static void HearCritical(int inflicted)
    {
        if (inflicted == 3 && EnbSpeechChannels.Current != null) EnbSpeechChannels.Current->PlayNow(CriticalSound, 1);
    }

    private bool _hidesStrip;

    private void Rise(EnbInterfaceTextElementRenderObj text, string bone)
    {
        Model.AddSubObjectToBone(text, bone);
        _damage158.PushBack(text);
    }

    /// <summary>00584690(packet 0x90) (thunk, RET 4): the player's person on the bridge loses control, and the player is asked.</summary>
    public void ShowIncapacitated(EnbIncapacitanceDetailsPacket* packet)
    {
        Client40!.GetSClient()?.Bridge128C?.PlayGesture(0x10000, 1f, 0, -1); // 0053B770
        if (_rescueE0 is null) return; // retail always has one
        _rescueE0.Show(packet);
        _rescueAskedE4 = true;
    }

    /// <summary>00584A20: it asks no more.</summary>
    public void CloseRescue()
    {
        if (_rescueE0 is not { IsOpen: true } dialog) return;
        dialog.Close();
        _rescueAskedE4 = false;
    }
}
