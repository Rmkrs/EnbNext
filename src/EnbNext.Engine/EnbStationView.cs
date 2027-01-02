using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A room of a station as the station's view uses it (ui_starbase.cpp, vtable 00AF836C, 0x224 bytes; <see cref="EnbStationRoom"/>). It is a window with a model (<see cref="EnbMeshWindow"/>): the view makes
/// it at its first visit, loads and attaches it (vt+0x54), opens it (vt+0x58), closes it (vt+0x5C) and steps it (vt+0x60).</summary>
public interface IEnbStationRoom : IEnbServerRoom, IEnbCockpitObject174
{
    /// <summary>The room itself.</summary>
    EnbMeshWindow Window { get; }

    /// <summary>vt+0x88 00638CB0: a window of the station opens over it.</summary>
    void Leave();

    /// <summary>vt+0x8C 00638DA0: that window has closed.</summary>
    void Return();

    /// <summary>00639030(text): the person the player talks to (+0xC4) says it.</summary>
    void Say(ReadOnlySpan<byte> text);

    /// <summary>00640110(what): what the others see the player do, 8 while he trades, 0 for nothing; not 0 while a window is open (0069CBE0). The room tells the server (0063E2B0).</summary>
    void SetDoing(int what);

    /// <summary>006435E0: the player's person has other looks: the old one goes, and the new one stands where that stood.</summary>
    void ShowPlayerAnew();
}

/// <summary>What a room asks of the view it is in (+0xB0 of the room); <see cref="EnbStationView"/> alone is one.</summary>
public unsafe partial interface IEnbStationView
{
    /// <summary>+0x1B4: what there is in the station.</summary>
    EnbStationInfo* Info1B4 { get; }

    /// <summary>+0x58: the room that was shown before, or the command of the window that was open last.</summary>
    int Before58 { get; }

    /// <summary>+0x1E0: how far from the door the player's person stood when he went through it, for the room behind it (0063FCB0 writes it).</summary>
    Vector3 Offset1E0 { get; set; }

    /// <summary>0069CBE0: the window of a terminal or a talk is open, and does not close just now.</summary>
    bool HasWindow { get; }

    /// <summary>0069CC10: one of the seven windows but the talk is open.</summary>
    bool HasTerminal { get; }

    /// <summary>0069CCD0: one of the seven, the talk, what is sold in it, or the trade with a player.</summary>
    bool HasPanel { get; }

    /// <summary>0069F460(room) (RET 4): that room is shown from the next frame on.</summary>
    void ChangeRoom(int room);

    /// <summary>006A23E0 and 006A2430 (RET 0x14), +0x1EC to +0x1F0: how the player walked when he went through a door, for the room behind it (the room's +0x214, +0x215, +0x216, +0x217, +0x1B3).</summary>
    (bool A, bool B, bool C, bool D, bool E) Walk1EC { get; set; }

    /// <summary>006A24C0(section, number of the room, mesh) (RET 0xC): the sounds of a room, and those that belong to its model.</summary>
    void LoadSounds(int room, EnbRenderObjClass? mesh, ReadOnlySpan<byte> own);

    /// <summary>006A2500(the same): the sounds that belong to one more model.</summary>
    void LoadMeshSounds(int room, EnbRenderObjClass? mesh, ReadOnlySpan<byte> own);
}

/// <summary>What the client shows in a station (StarbaseViewClass, 0x240 bytes, vtable 00AFD2FC; sbaseview.cpp 0069AD30..006A2600): one room at a time in a lit scene of its own, the interface over it, the windows of the terminals and of a talk, the
/// trade between players, the group and the buffs. The sclient has it at +0x135C from the packet 0x4F or 0x50 on (<see cref="EnbSClient.OpenStation"/>). The people, the doors and the keys are the rooms' (<see cref="IEnbStationRoom"/>), what there
/// is in the station says <see cref="EnbStationInfo"/>. Type: base +0x50, +0x240. <para>Left out, for nobody sees them: the light in +0x68 (00490900) and the two in +0x1CC and +0x1D0, which only the dead 006A0540, 006A0590 and 006A1C90 put into a
/// scene; +0x1C0, a speech, which only the dead 006A1000 sets; +0x1BC and +0x1D4 to +0x1DC, read by the dead 0069EF00 and 006A1C90. Not called as well: 006A0E00, 006A0EC0, 006A2480.</para></summary>
public unsafe partial class EnbStationView : EnbClientView, IEnbCockpitView, IEnbServerStation, IEnbStationView
{
    /// <summary>00B91038: sbaseview.cpp.</summary>
    private const uint File = 0x00B91038;

    /// <summary>The rooms, by the numbers the view has for them: the hangar, the main deck, the bazaar, the lounge.</summary>
    public const int Rooms = 4;

    private static ReadOnlySpan<byte> LayoutFile => "fa_sbase.ini\0"u8;     // 00B91014

    private readonly EnbSClient _sclient;

    /// <summary>+0x50: the room that is shown, -1 for none; +0x54: the one that is wanted.</summary>
    public int Shown50 { get; private set; } = -1;
    public int Wanted54 { get; private set; } = -1;

    /// <summary>+0x58: the room before, or the command of the window that was open last.</summary>
    public int Before58 { get; private set; } = -1;

    /// <summary>+0x60: the room that is shown, counted.</summary>
    public IEnbStationRoom? Shown60 { get; private set; }

    /// <summary>+0x6C, +0x70: the room's camera and scene.</summary>
    public EnbCameraClass? Camera6C;
    public EnbLitScene? Scene70;

    /// <summary>+0x74, +0x78: those of the picture behind some of the windows, drawn in the place of the room while there is a model in it.</summary>
    public EnbCameraClass? Camera74;
    public EnbSimpleSceneClass? Scene78;

    /// <summary>+0x7C: the layer of the interface, which the windows get; +0x80: that of the room.</summary>
    public EnbRenderLayer Layer7C = new();
    public EnbRenderLayer Layer80 = new();

    /// <summary>+0x174, +0x178, +0x180, +0x17C: the rooms by their number (2 and 3 stand the other way round there). Each is made at the first visit and stays.</summary>
    private readonly IEnbStationRoom?[] _rooms = new IEnbStationRoom?[Rooms];

    /// <summary>+0x170.</summary>
    private bool _leaves170;

    /// <summary>+0x1A4: the trade with a player; +0x1A8: the group, without its buttons; +0x1AC: the buffs. Counted.</summary>
    public EnbPlayerTradeWindow? Trade1A4 { get; private set; }
    public EnbGroupWindow? Group1A8 { get; private set; }
    public EnbBuffWindow? Buffs1AC { get; private set; }

    /// <summary>+0x1B4: what there is in the station, from the packet 0x52 on; the view's own.</summary>
    public EnbStationInfo* Info1B4 { get; private set; }

    /// <summary>+0x1B8: the text beside the mouse.</summary>
    public EnbInterfaceTextElementRenderObj? MouseText1B8 { get; private set; }

    /// <summary>+0x1E0.</summary>
    public Vector3 Offset1E0 { get; set; }

    /// <summary>+0x1EC to +0x1F0.</summary>
    public (bool A, bool B, bool C, bool D, bool E) Walk1EC { get; set; }

    /// <summary>+0x1F4: what is heard in the rooms.</summary>
    public readonly EnbStarbaseAmbient Ambient1F4;

    /// <summary>A room by its number, when it was visited.</summary>
    public IEnbStationRoom? GetRoom(int room) => _rooms[room];

    IEnbServerRoom? IEnbServerStation.Room60 => Shown60;

    /// <summary>+0x174, as 0074D950 has it: the hangar, which hears that the player's ship is there.</summary>
    IEnbCockpitObject174? IEnbCockpitView.Object174 => _rooms[0];

    /// <summary>ConstructStarbaseView 0069AD30(client, station) (RET 8; raw).</summary>
    public EnbStationView(EnbSClient sclient, int station)
    {
        // Retail pushes a 4 to the constructor of its base (0069AD50), which never reads it: 0065B810 writes 0 into +0x18, and nobody after it. So the interface has the cameras of the space view (type 0) here too, and lies before the room.
        Client4C = _sclient = sclient;
        Ambient1F4 = new EnbStarbaseAmbient(station);
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 0069B090 -> 0069B0C0.</summary>
    public override void Destroy()
    {
        ForgetInfo();
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        Ambient1F4.Destroy();
        base.Destroy();
    }

    /// <summary>vt+4 StarbaseViewInitialize 0069B5E0 (raw), in its order; the caller of the constructor calls it (0074B943).</summary>
    public void Initialize()
    {
        InitializeClientViewRenderResources();
        var sort = new EnbLocalInterfaceSort(this, true);
        try
        {
            Scene70 = new EnbLitScene();
            Scene70.SetAmbient(new Vector3(0.5f));
            Camera6C = new EnbCameraClass();
            Camera6C.SetPosition(new Vector3(0f, 0f, 100f));
            Camera6C.SetFieldOfView(BitConverter.UInt32BitsToSingle(0x3F91361E), -1f);     // 65 degrees
            Camera6C.SetClipPlanes(1f, 2000f);
            Scene78 = new EnbSimpleSceneClass();
            Scene78.SetAmbient(Vector3.One);
            Camera74 = new EnbCameraClass();
            Camera74.SetPosition(new Vector3(0f, 0f, 640f));
            Camera74.SetFieldOfView(0.7853982f, -1f);
            Camera74.SetClipPlanes(1f, 10000f);
            Bind(ref Layer7C, GetScene(), Camera20);
            Bind(ref Layer80, Scene70, Camera6C);

            MouseText1B8 = new EnbInterfaceTextElementRenderObj("MouseText_SBASE\0"u8, null, "\0"u8);       // 00B91024
            MouseText1B8.AddToScene(GetScene()!);

            Trade1A4 = new EnbPlayerTradeWindow(_sclient);
            Trade1A4.Load();
            Trade1A4.SetView(this, false);
            Group1A8 = new EnbGroupWindow(_sclient) { WithoutButtonsF1 = true };
            Group1A8.Load();
            Group1A8.SetView(this, false);
            var layer = new EnbRenderLayer();
            Bind(ref layer, GetScene(), Camera20);
            Buffs1AC = new EnbBuffWindow(this, in layer);
            layer.Release();
            Buffs1AC.Load();
            Attach(Buffs1AC);
            Group1A8.Open();
            Buffs1AC.Open();
        }
        finally { sort.Close(); }
    }

    // 009679F0(scene, camera, 0, 0, black)
    private static void Bind(ref EnbRenderLayer layer, IEnbSceneClass? scene, EnbCameraClass? camera)
    {
        layer.ClearDepth0D = false;
        layer.SetScene(scene);
        layer.SetCamera(camera);
    }

    /// <summary>vt+0x10 0069C0D0 (raw), in its order: the windows and the rooms leave with the base's part, then the view lets them go, then its scenes. (The client stays: retail goes to the base of <see cref="EnbClientView"/> at once.)</summary>
    public override void ReleaseClientViewRenderResources()
    {
        var client = Client4C;
        base.ReleaseClientViewRenderResources();
        Client4C = client;
        Shown60?.Window.Release();
        Shown60 = null;
        LetWindow();
        LetRoom(0);
        LetRoom(1);
        LetRoom(3);
        LetRoom(2);
        LetTerminals();
        for (int i = 0; i < _modelsEC.Length; i++) DropModel(i);
        for (int i = 0; i < Animations; i++) StopAnimation(i);
        if (Trade1A4 is { } trade)
        {
            trade.Close();
            trade.Release();
            Trade1A4 = null;
        }
        if (Group1A8 is { } group)
        {
            group.Close();
            group.Release();
            Group1A8 = null;
        }
        if (Buffs1AC is { } buffs)
        {
            buffs.Close();
            buffs.Release();
            Buffs1AC = null;
        }
        if (MouseText1B8 is { } text)
        {
            text.RemoveFromScene();
            text.ReleaseRef();
            MouseText1B8 = null;
        }
        Let(ref Scene70);
        Let(ref Camera6C);
        Let(ref Scene78);
        Let(ref Camera74);
        Layer80.Release();
        Layer7C.Release();
    }

    private void LetRoom(int room)
    {
        _rooms[room]?.Window.Release();
        _rooms[room] = null;
    }

    private static void Let<T>(ref T? field) where T : EnbRefCountClass
    {
        field?.ReleaseRef();
        field = null;
    }

    // ---- what the station has in it ----

    /// <summary>006A0FD0(packet) (RET 4), from the packet 0x52. (Retail loses what was there before.)</summary>
    public void SetLounge(EnbLoungeNpcPacket* packet)
    {
        ForgetInfo();
        Info1B4 = EnbStationInfo.Create(packet);
        Told++;
    }

    /// <summary>Not in retail: how often the server has told what there is (<see cref="EnbNextStationWalk"/> keeps what it made of it).</summary>
    internal int Told { get; private set; }

    private void ForgetInfo()
    {
        if (Info1B4 != null) EnbStationInfo.Delete(Info1B4);
        Info1B4 = null;
    }

    // ---- the rooms ----

    /// <summary>vt+0x18 0069C5A0(on) (RET 4; raw): shown, the hangar is wanted; not shown any more, no room is there.</summary>
    public override void SetPresented(bool presented)
    {
        if (!presented) ShowRoom(-1);
        else ChangeRoom(0);
    }

    /// <summary>0069F460(room) (RET 4).</summary>
    public void ChangeRoom(int room)
    {
        Wanted54 = room;
        Before58 = Shown50;
    }

    /// <summary>+0x170.</summary>
    public void LeaveStation() => _leaves170 = true;

    /// <summary>In 0069D030: ConstructStationAvatarDisplayController 006333E0(view, layer +0x80, number, model), 0x224 bytes.</summary>
    protected virtual IEnbStationRoom? MakeRoom(int room, string model) => new EnbStationRoom(this, room, model);

    /// <summary>StarbaseViewSelectAvatarPanel 0069D030(room) (RET 4; raw): nothing before the server has told what there is (but for -1), nor for the room that is there. The one before is closed; the new one is made at the first visit, loaded and attached,
    /// and opened. Then the player hears from the camera, and the sounds of the room begin once those of the other are over. (The numbers 4 and on have no room; the sounds hear of them as well.)</summary>
    public void ShowRoom(int room)
    {
        if (Info1B4 == null && room != -1 || room == Shown50) return;
        Shown60?.Window.Close();
        Shown50 = room;
        if ((uint)room < Rooms)
        {
            if (_rooms[room] is null && MakeRoom(room, GetModelName(room)) is { } made)
            {
                _rooms[room] = made;
                made.Window.Load();
                Attach(made.Window);
                _sclient.Countdown = 3;
            }
            _rooms[room]?.Window.Open();
        }
        var now = (uint)room < Rooms ? _rooms[room] : null;
        if (now is not null) now.Window.Count3C++;
        Shown60?.Window.Release();
        Shown60 = now;
        if (room != -1)
        {
            if (Camera6C is { } camera)
            {
                camera.ValidateTransform();
                var ear = camera.Transform;
                EnbMatrix3D.ApplyRotationA(ref ear, -1.5707964f);
                EnbMatrix3D.ApplyRotationB(ref ear, 1.5707964f);
                if (EnbWWAudio.Engine != null) EnbSoundLibrary.SetListenerTransform(&ear);     // a client without a sound library hears nothing; in retail there is none
            }
            Ambient1F4.ChangeTo(room);
        }
        Wanted54 = Shown50;
    }

    // 00B90F3C: what the station's data call the rooms of the view.
    private static uint KindOf(int room) => room switch { 2 => 3, 3 => 2, _ => (uint)room };

    // 00B90F4C: ten for each room, by whose station it is.
    internal static string ModelOf(int room, int whose) => room switch
    {
        0 => whose switch { 0 => "tsd01a", 1 => "jsd01a", 2 => "psd01a", _ => "tsd07a" },
        1 => whose switch { 0 => "tbar01_h", 1 => "jbar01_h", 2 => "pbar01_h", _ => "nbar01_h" },
        2 => whose switch { 0 => "tbar01_v", 1 => "jbar01_v", 2 => "pbar01_v", _ => "nbar01_v" },
        _ => whose switch { 0 => "tbar01", 1 => "jbar01", 2 => "pbar01", _ => "nbar01" },
    };

    /// <summary>BuildStationRoomDisplayResourceName 006A2120(room) (RET 8; raw): by whose station it is, with "3" behind it when the room has its flag 7, else "2" with its flag 6; without that ending when there is no such model. (A room that the server has
    /// not told of has no ending; retail reads through a null.)</summary>
    public string GetModelName(int room)
    {
        string name = ModelOf(room, Info1B4->Field18);
        var info = Info1B4->FindRoom(KindOf(room));
        if (info == null || !info->Has04[7] && !info->Has04[6]) return name;
        string other = name + (info->Has04[7] ? "3" : "2");     // 00B6E938, 00B6E93C
        if (EnbW3DAssetManager.Instance!.CreateRenderObj(other) is not { } found) return name;
        found.ReleaseRef();
        return other;
    }

    /// <summary>006A24C0.</summary>
    public void LoadSounds(int room, EnbRenderObjClass? mesh, ReadOnlySpan<byte> own)
    {
        Ambient1F4.LoadRoom(room, own);
        Ambient1F4.LoadMesh(room, mesh, own);
    }

    /// <summary>006A2500.</summary>
    public void LoadMeshSounds(int room, EnbRenderObjClass? mesh, ReadOnlySpan<byte> own) => Ambient1F4.LoadMesh(room, mesh, own);

    // ---- the frame ----

    /// <summary>vt+0x14 StarbaseViewUpdate 0069C8F0 (raw).</summary>
    public override void UpdateView()
    {
        UpdateUiSystems();
        StepTalk();
        if (_closes1B0) CloseWindow();
        if (Wanted54 != Shown50) ShowRoom(Wanted54);
        if (_leaves170)
        {
            ShowRoom(-1);
            _sclient.CloseStation(true, 0, 0);
            _leaves170 = false;
        }
        TakeInvitation();
        if (Shown60 is { } room) Ambient1F4.Update((int)_sclient.FrameTime, room.Window.Mesh84);
        StepTradeAndGroup();
    }

    /// <summary>vt+0xC 0069C5E0(clear the screen) (RET 4; raw). The camera goes on its way and the animations go on, the text beside the mouse goes with it, then the scenes and the text for those who made the game. While there is a model in the scene behind the windows, that is drawn in the place of the room. Half as fine again as the player gives space: two
    /// thirds of its polygons. Always 0.</summary>
    public override int Render(bool flag)
    {
        StepCamera();
        StepAnimations();
        PlaceMouseText();
        EnbWW3D.BeginRender(flag, true, Vector3.Zero, null);
        EnbPredictiveLodOptimizer.Clear();
        Scene70!.CheckVisibility(Camera6C!);
        View1C!.Scene.CheckVisibility(Camera20!);
        Scene24!.CheckVisibility(Camera28!);
        EnbPredictiveLodOptimizer.Optimize(Polygons * 0.67f);       // 00AFD370
        // Not in the original client: the player may see the room alone; the picture behind a window goes with the window.
        bool hidden = EnbOwnInterface.IsHidden;
        if (Behind is null || hidden) EnbWW3D.RenderScene(Scene70, Camera6C!, false, false, Vector3.Zero);
        else EnbWW3D.RenderScene(Scene78!, Camera74!, false, false, Vector3.Zero);
        if (!hidden)
        {
            EnbOwnInterface.Begin(this);
            EnbMainView.UpdateSceneCameraBinding(View1C, Camera20);
            EnbOwnInterface.Draw(this);
        }

        EnbWW3D.RenderScene(Scene24, Camera28!, false, false, Vector3.Zero);
        ShowDebugText();
        EnbWW3D.EndRender(true);
        return 0;
    }

    // 0069C725..0069C777: +0x1158 of the client, or the player's option, in which 1 is a hundredth of 32,000.
    private int Polygons => _sclient.Options is { } options && !options.GetBoolean("Graphics_Default"u8)
        ? (int)EnbX87.Ftol(options.GetFloat("Graphics_Space_Poly"u8) * 0.01f * 32000f + 8000f)      // 00AE72F8, 00AED088, 00AED084
        : _sclient.Graphics.PolyBudget;
}
