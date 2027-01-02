using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What the sclient holds: made before the game (00741180) and let go behind it (00741BB0), each in retail's order. The game task (EnbGameTask) calls both.
public unsafe partial class EnbSClient : IEnbSClientInterface, IEnbOrbitalClient, IEnbBridgeClient
{
    private const int ChatColourCount = 24;

    /// <summary>g_OptionsManager 00BE8B38: the options of the player. Whoever starts the client gives it before <see cref="MakeParts"/>.</summary>
    public EnbOptionsManager? Options;

    /// <summary>+0x1270: who takes which key.</summary>
    public EnbInputDispatcher? Keys1270 { get; private set; }

    /// <summary>+0x1280: the lines of text over the picture.</summary>
    public EnbInterfaceWindow? Lines1280 { get; private set; }

    /// <summary>+0x1284: the player's own windows.</summary>
    public EnbInterfaceWindow? Player1284 { get; internal set; }

    /// <summary>+0x1290: the hot keys.</summary>
    public EnbInterfaceWindow? HotKeys1290 { get; private set; }

    /// <summary>+0x1294: who waits for the verbs of an object.</summary>
    public EnbVerbManager? Verbs1294 { get; private set; }

    /// <summary>+0x1298: the window of the talk that goes on, counted; <see cref="Talk129C"/> from the start on.</summary>
    public EnbInterfaceWindow? CurrentTalk1298 { get; private set; }

    /// <summary>+0x129C: the talk of the sclient itself, in the main view.</summary>
    public EnbInterfaceWindow? Talk129C { get; private set; }

    /// <summary>+0x12A0: the galaxy, on the retail heap.</summary>
    public EnbGalaxyMapClient* Galaxy12A0 { get; internal set; }

    /// <summary>+0x132C: the music.</summary>
    public EnbMusicManager? Music132C { get; private set; }

    /// <summary>+0x1330: the sounds of the sector.</summary>
    public EnbSectorAmbient? SectorSounds1330 { get; private set; }

    /// <summary>+0x137C: the main view starts with its windows closed; 0 from the constructor.</summary>
    public bool HidesInterface137C;

    /// <summary>+0x13C4 and +0x13C8: the debug text with its font.</summary>
    public EnbSClientDebugText? DebugText { get; private set; }

    /// <summary>+0x13CC: the colours of the chat, one for each kind of line.</summary>
    public readonly Vector3[] ChatColours13CC = [.. Enumerable.Repeat(Vector3.One, ChatColourCount)];

    /// <summary>What is made is there.</summary>
    public bool HasParts { get; private set; }

    // ---- the windows that are made here ----

    /// <summary>00561DD0(sclient), 0x268 bytes: the chat.</summary>
    protected virtual IEnbChatPanel? MakeChatPanel127C() => new EnbChatPanel(this);
    /// <summary>005A5410(sclient), 0x100 bytes: the lines of text.</summary>
    protected virtual EnbInterfaceWindow? MakeLines1280() => new EnbLineDisplay(this);
    /// <summary>TargetingContextCtor 007C6120(sclient), 0x14 bytes.</summary>
    protected virtual EnbTargeting? MakeTargeting12A4() => new(this);
    /// <summary>00693140(sclient), 0xC0 bytes: the player's windows.</summary>
    protected virtual EnbInterfaceWindow? MakePlayer1284() => new EnbPlayerWindows(this);
    /// <summary>0059C6F0(sclient), 0x84 bytes: the hot keys.</summary>
    protected virtual EnbInterfaceWindow? MakeHotKeys1290() => new EnbHotKeyWindow(this);
    /// <summary>0064F310(sclient), 0x184 bytes: the talk.</summary>
    protected virtual EnbInterfaceWindow? MakeTalk129C() => new EnbSpaceTalkWindow(this);

    /// <summary>InitializeMainViewUiInterfaces 0050C690 (vt+8 of the main view): in retail's order, which is that of the view's list: the rate of the frames, which only the view holds, the cockpit (+0x1D0), the row of the
    /// buffs (+0x1D4), the group (+0x1D8), the trade with a player (+0x1E4), the sky (+0x1DC), the debris (+0x138), which reads settings.ini.</summary>
    protected virtual void MakeMainViewWindows(EnbMainView view)
    {
        using var settings = new EnbIniClass();
        settings.LoadFile(EnbClientGameObject.Files!, "settings.ini"); // 00B76320
        if (!settings.IsLoaded) EnbRetailReport.ReportAssertionFailure(0x00B76300, 0x00B762D0, 0x133);
        var rate = new EnbFrameRateWindow(view, view.Scene24);
        rate.Load();
        rate.Open();
        view.Attach(rate);
        rate.Release();
        view.Interface1D0 = EnbCockpitWindow.Make(view);
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        var buffs = new EnbBuffWindow(view, in layer);
        layer.Release();
        view.Interface1D4 = buffs;
        buffs.Load();
        view.Attach(buffs);
        // 0050C88A (raw): made for the client of the view, loaded, in the view and closed; so is the next.
        var group = new EnbGroupWindow(this);
        view.Interface1D8 = group;
        group.Load();
        group.SetView(view, false);
        // 0050C8D3 (raw): made for the client of the view, loaded, in the view and closed.
        var trade = new EnbPlayerTradeWindow(this);
        view.Interface1E4 = trade;
        trade.Load();
        trade.SetView(view, false);
        view.CreateSkyScreen(EnbRetailReport.ReportAssertionFailure);
        var debris = new EnbDebrisWindow(view, view.GameScene, settings);
        view.Interface138 = debris;
        debris.Load();
        debris.Open();
        view.Attach(debris);
    }

    /// <summary>007416D1: the camera (00798D20).</summary>
    protected virtual IEnbSClientCamera? MakeCamera12A8() => new EnbCameraManager(this);

    // ---- made ----

    /// <summary>SClientInitializeGameplayPresentationSystems 00741180 (vt+0x54). What it reads comes from the files of the game and goes to the device that is there. Left out: the document of
    /// metals.ini, which it loads and drops again unread; the empty collision system it stands on; the layout file without a name, which is none; the numbers +0x1380 and 00BBB084, which
    /// nobody reads.</summary> <param name="noProjectors">-NOPROJECTORS of the command line.</param>
    public void MakeParts(bool noProjectors = false)
    {
        var files = EnbClientGameObject.Files!;
        var assets = EnbW3DAssetManager.Instance!;
        var dx8 = assets.Dx8!;
        var options = Options!;
        HasParts = true;

        Verbs1294 = new EnbVerbManager(this);
        CameraModes.Load(files, AvatarId);
        ReadChatColours();
        Definitions = new EnbRenderStateListStore();
        Definitions.LoadRenderSettingsIni(files, "rs.ini");
        DecalDefinitions1334 = new EnbDecalDefinitionManager(assets, files);
        LoadProjectedDecals(files, assets);
        Keys1270 = new EnbInputDispatcher();
        LoadColours(files);
        EnbSClientSharedResources.Acquire(files);
        // 006F51D0 loads it for the first object that is made.
        EnbBaseAssetRenderObjectFactory.Basset ??= EnbRenderStateListStore.ReadIni(files, "basset.ini") ?? EnbRetailIniDocument.Parse("");
        EnbControlKeysManager.Add(this, files);
        EnbChatGadget.Keys = EnbControlKeysManager.Instance;

        var mouse = new EnbInterfaceMouse(this);
        Mouse = mouse;
        mouse.SetPicture00515120(2);
        ChatPanel = MakeChatPanel127C();
        (ChatPanel as EnbInterfaceWindow)?.Load();
        Lines1280 = MakeLines1280();
        Lines1280?.Load();
        Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(Galaxy12A0, options.GetBoolean("Galaxymap_Show_All"u8));
        Targeting12A4 = MakeTargeting12A4();
        Player1284 = MakePlayer1284();
        Player1284?.Load();
        Bridge128C = new EnbClientBridge(this, options, files);
        HotKeys1290 = MakeHotKeys1290();

        var view = new EnbMainView { Client = this };
        MainView1354 = view;
        view.InitializeRenderResources(dx8, noProjectors, Graphics.StarBudget, options);
        view.OrbitalManager!.Basset = EnbBaseAssetRenderObjectFactory.Basset;
        MakeMainViewWindows(view);
        var map = new EnbLoadingView(this);
        LoadingView = map;
        map.Initialize();
        EnvironmentMap ??= new EnbEnvironmentMap();
        EnvironmentMap.LoadConfig(files, dx8, "envmaps.ini");
        var start = new EnbInitializationView();
        View1358 = start;
        start.Initialize();

        Talk129C = MakeTalk129C();
        if (Talk129C is { } talk)
        {
            talk.Load();
            talk.SetView(view, false);
            CurrentTalk1298 = talk;
            talk.Count3C++;
        }
        EnbMainView.CreateBootCamera(view);
        Camera = MakeCamera12A8();
        (Camera as EnbCameraManager)?.Connect(this, s_onChase);
        if (options.GetBoolean("Bridge_Mode"u8)) CameraModes.Set(0);
        else CameraModes.Restore();
        CameraTurnedTime = FrameTime;
        CameraTurned12B4 = 0;
        TakeCameraMode();
        BindBridge();
        Music132C = new EnbMusicManager();
        LocalPlayer.Initialize(PlayerObjectId);
        if (HidesInterface137C) view.CloseInterfaces();
        else view.OpenInterfaces();
        Countdown = 3;
        DebugText = new EnbSClientDebugText();
        DebugText.Make();
        DebugOverlay = new EnbMainViewDebugOverlay(this);
    }

    /// <summary>LoadChatColorPaletteFromOptions 00765010 into +0x13CC.</summary>
    public void ReadChatColours()
    {
        for (int i = 0; i < ChatColourCount; i++) ChatColours13CC[i] = _keptColours[i] = Options!.GetVector(ChatColourOption(i));
    }

    // As the options have them.
    private readonly Vector3[] _keptColours = new Vector3[ChatColourCount];

    /// <summary>Not in the original client: his options were read again, for another client has changed them. A colour that is another one there is taken; one that is not stays as it is here.</summary>
    public void TakeChatColours()
    {
        for (int i = 0; i < ChatColourCount; i++)
        {
            var now = Options!.GetVector(ChatColourOption(i));
            if (Vector3.DistanceSquared(now, _keptColours[i]) < 1e-9f) continue; // the file has six digits
            ChatColours13CC[i] = _keptColours[i] = now;
        }
    }

    // 00765540: back into the options, each that is there.
    internal void KeepChatColours()
    {
        for (int i = 0; i < ChatColourCount; i++) KeepChatColour(i);
    }

    private void KeepChatColour(int kind)
    {
        var option = Options!.FindVector(ChatColourOption(kind));
        if (option != null) option->Value = _keptColours[kind] = ChatColours13CC[kind];
    }

    // The order of both.
    private static ReadOnlySpan<byte> ChatColourOption(int kind) => kind switch
    {
        0 => "Color_Context"u8,
        1 => "Color_OOC"u8,
        2 => "Color_Broadcast"u8,
        3 => "Color_Tell"u8,
        4 => "Color_Group"u8,
        5 => "Color_NPC"u8,
        6 => "Color_Tip"u8,
        7 => "Color_Local"u8,
        8 => "Color_Guild"u8,
        9 => "Color_General_Channel"u8,
        10 => "Color_OOC_Channel"u8,
        11 => "Color_Newbie_Channel"u8,
        12 => "Color_Market_Channel"u8,
        13 => "Color_Private_Channel"u8,
        14 => "Color_Race_Channel"u8,
        15 => "Color_Class_Channel"u8,
        16 => "Color_Echo"u8,
        17 => "Color_Error_Context"u8,
        18 => "Color_Error_OOC"u8,
        19 => "Color_Error_System"u8,
        20 => "Color_Combat"u8,
        21 => "Color_Warning"u8,
        22 => "Color_Attention"u8,
        _ => "Color_Debug"u8,
    };

    // ---- let go ----

    /// <summary>SClientReleaseSectorPresentation 00741BB0 (vt+0x58): no view, two empty pictures, then all that <see cref="MakeParts"/> and the game have made. Not as in retail: what was not made
    /// is not let go, where retail reads through the null of the music and of the camera.</summary>
    public void ReleaseParts()
    {
        if (!HasParts) return;
        HasParts = false;
        EndPart(() => Let(Talk129C));
        Talk129C = null;
        EndPart(() => Let(CurrentTalk1298));
        CurrentTalk1298 = null;
        EndPart(() => ShowView(null));
        EndPart(() => ShowEmptyPictures());
        EndPart(() => Music132C?.Clear());
        EndPart(() => Music132C?.Destroy());
        Music132C = null;
        EndPart(() => SectorSounds1330?.Destroy());
        SectorSounds1330 = null;
        EndPart(() => (Camera as EnbCameraManager)?.Disconnect(this, s_onChase));
        EndPart(() => Camera?.Destroy());
        Camera = null;
        EndPart(() => CameraModes.Destroy());

        EndPart(() => ReleaseResourcesOf(MainView1354));
        EndPart(() => ReleaseResourcesOf(View1358));
        EndPart(() => ReleaseResourcesOf(CockpitView135C));
        EndPart(() => ReleaseResourcesOf(FilmView));
        EndPart(() => ReleaseResourcesOf(ScriptedFilmView));
        EndPart(() => ReleaseResourcesOf(LoadingView));
        EndPart(() => Let(Lines1280));
        Lines1280 = null;
        EndPart(() => Let(Player1284));
        Player1284 = null;
        if (Galaxy12A0 != null)
        {
            EndPart(EndGalaxy);
            Galaxy12A0 = null;
        }
        Targeting12A4 = null;
        EndPart(() => Bridge128C?.Destroy());
        Bridge128C = null;
        EndPart(() => Let(HotKeys1290));
        HotKeys1290 = null;
        EndPart(() => Let(ChatPanel as EnbInterfaceWindow));
        ChatPanel = null;
        EndPart(() => Delete(MainView1354));
        MainView1354 = null;
        EndPart(() => Delete(View1358));
        View1358 = null;
        EndPart(() => Delete(CockpitView135C));
        CockpitView135C = null;
        EndPart(() => Delete(FilmView));
        FilmView = null;
        EndPart(() => Delete(ScriptedFilmView));
        ScriptedFilmView = null;
        EndPart(() => (Mouse as EnbInterfaceMouse)?.Destroy());
        Mouse = null;
        EndPart(() => Delete(LoadingView));
        LoadingView = null;

        EndPart(() => Definitions?.Destroy());
        Definitions = null;
        EndPart(() => DecalDefinitions1334?.Destroy());
        DecalDefinitions1334 = null;
        EndPart(() => EnvironmentMap?.Destroy());
        EnvironmentMap = null;
        EndPart(() => DecalManager?.Destroy());
        DecalManager = null;
        EndPart(() => EnbSClientSharedResources.Release());
        EndPart(() => Keys1270?.Destroy());
        Keys1270 = null;
        // 007421A4: +0x12BC deleted; only 0 is ever written there.
        EndPart(() => LocalPlayer.Destroy());
        EndPart(() => DeleteEffects());
        EndPart(() => Verbs1294?.Destroy());
        Verbs1294 = null;
        // 007422EE -> 00918900: the film of the pictures ends; nothing begins one, so there is none.
        DebugOverlay = EnbMainViewDebugOverlayUnwired.Instance;
        EndPart(() => DebugText?.Release());
        DebugText = null;
    }

    // Not as in retail, which ends there: what throws at the end is told, and the parts behind it end all the same.
    private static void EndPart(Action end)
    {
        try { end(); }
        catch (Exception fault) { EnbObjectFaults.Tell("A part of the client could not end.", fault); }
    }

    private void EndGalaxy()
    {
        // 007A49A0 first: the option as the map was left.
        var option = Options!.FindBoolean("Galaxymap_Show_All"u8);
        if (option != null) option->Value = Galaxy12A0->ShowsAll98 ? (byte)1 : (byte)0;
        EnbGalaxyMapClient.Destruct(Galaxy12A0);
        EnbRetailHeap.FreeMemory(Galaxy12A0);
    }

    // 00741C28..00741D53: whatever the pictures before still hold on the device is let go by two that show nothing.
    private static void ShowEmptyPictures()
    {
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        for (int i = 0; i < 2; i++)
        {
            EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
            EnbWW3D.RenderScene(scene, camera, true, true, Vector3.Zero);
            EnbWW3D.EndRender(true);
        }
        scene.ReleaseRef();
        camera.ReleaseRef();
    }

    private static void Let(EnbInterfaceWindow? window) => window?.Release();

    // vt+0x10
    private static void ReleaseResourcesOf(object? view)
    {
        if (view is EnbMainView main) main.ReleaseRenderResources();
        else (view as EnbUiView)?.ReleaseClientViewRenderResources();
    }

    // vt+0(1)
    private static void Delete(object? view) => (view as EnbView)?.Destroy();

    // ---- its windows as the change of the view (00742530) and the picture (00744690) use them ----

    /// <summary>00695F40(+0x1284) and 005685C0(+0x127C): what the player has open there goes.</summary>
    void IEnbSClientInterface.ClearViewPanels()
    {
        (Player1284 as EnbPlayerWindows)?.CloseAll();
        (ChatPanel as EnbChatPanel)?.ClosePage();
    }

    void IEnbSClientInterface.PresentationCleared()
    {
        (Mouse as EnbInterfaceMouse)?.SetScene(null);
        Player1284?.SetView(null, false);
        (ChatPanel as EnbInterfaceWindow)?.SetView(null, false);
        HotKeys1290?.SetView(null, false);
    }

    void IEnbSClientInterface.BindSceneObject(object? sceneObject) => (Mouse as EnbInterfaceMouse)?.SetScene(sceneObject as IEnbSceneClass);

    /// <summary>With the question of both views (+0x34 of +0x1354 and of +0x135C) closed.</summary>
    void IEnbSClientInterface.ShowViewPanels(IEnbClientViewBase? viewBase)
    {
        Player1284?.SetView(viewBase as EnbUiView, true);
        (ChatPanel as EnbInterfaceWindow)?.SetView(viewBase as EnbUiView, true);
        (MainView1354?.Object34 as EnbQuestionWindow)?.Close();
        ((CockpitView135C as EnbUiView)?.Object34 as EnbQuestionWindow)?.Close();
    }

    /// <summary>0064EED0 of +0x1298 (00742643), the windows for a trade of both views (+0x1E4, +0x1A4) closed, 00584A20 of the cockpit.</summary>
    void IEnbSClientInterface.AfterViewPanelsShown()
    {
        (CurrentTalk1298 as EnbTalkWindow)?.CloseAll();
        if (MainView1354?.Interface1E4 is { Byte7C: true } trade) trade.Vt5C();
        if (CockpitView135C is EnbStationView { Trade1A4: { Open7C: true } own }) own.Close();
        Cockpit?.CloseRescue();
    }

    void IEnbSClientInterface.HideViewPanels()
    {
        Player1284?.SetView(null, false);
        (ChatPanel as EnbInterfaceWindow)?.SetView(null, false);
    }

    void IEnbSClientInterface.Present1290(IEnbClientViewBase? viewBase) => HotKeys1290?.SetView(viewBase as EnbUiView, true);
    void IEnbSClientInterface.Present1280(IEnbClientViewBase? viewBase) => Lines1280?.SetView(viewBase as EnbUiView, true);
    void IEnbSClientInterface.UpdateBoundObject() => (Mouse as EnbInterfaceMouse)?.Update();

    // ---- what is made, as others see it ----

    EnbVerbManager? IEnbInterfaceClient.Verbs1294 => Verbs1294;
    EnbGalaxyMapClient* IEnbInterfaceClient.Galaxy12A0 => Galaxy12A0;
    void IEnbInterfaceClient.ResetDebugText13C4() => DebugText?.Vt4();
    IEnbDebugTextObject? IEnbMainViewSClient.Text13C4 => DebugText;
    uint IEnbBridgeClient.Time10BC => FrameTime;

    /// <summary>00485440 on +0x1148.</summary>
    bool IEnbOrbitalClient.FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue)
        => EnbSplineCurve.LookupRgb(Splines, name, ref red, ref green, ref blue);
}
