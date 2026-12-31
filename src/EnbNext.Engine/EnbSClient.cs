using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The task that owns the sclient (+0x1384) as 00443020 asks it: it is the current one when the object at its +4 has it at its own +4. <see cref="EnbGameTask"/>.</summary>
public interface IEnbSClientTask
{
    /// <summary>+4</summary>
    IEnbBackLinked? Owner04 { get; }
}

/// <summary>The view with the loading map (+0x1368; loadingview.cpp).</summary>
public interface IEnbSClientLoadingView : IEnbStallView
{
    /// <summary>ResetLoadedMapStateForStart 00692330: it lets go of the map and its byte +0x68 is 0.</summary>
    void ResetLoadedMap();
    /// <summary>00692160: the map comes, without a name.</summary>
    void BeginWithoutNames();
    /// <summary>LoadingViewBeginLocationTransition 00691830: the map from there to there.</summary>
    void Begin(ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem);
}

/// <summary>The cockpit of the main view (its +0x1D0, 0057D830) as the sclient uses it.</summary>
public interface IEnbSClientCockpit : IEnbMainViewInterface
{
    /// <summary>00584A60: +0x144 = 0.</summary>
    void ResetForStart();
    /// <summary>+0xD4, the display of the target, and its +0x88: the object it shows.</summary>
    EnbClientGameObject? ShownTarget { get; }
    /// <summary>+0xD4 itself, the scanner; a cockpit of a test may have none.</summary>
    EnbScannerWindow? ScannerD4 => null;
}

/// <summary>The sclient's camera (+0x12A8, camera_manager.cpp).</summary>
public interface IEnbSClientCamera : IEnbInterfaceCamera
{
    /// <summary>CameraSettingsControllerProcessAI 00799E40, once a frame.</summary>
    void Process();
    /// <summary>CameraControllerQueueEvent 0079B2B0.</summary>
    void QueueEvent(int cameraEvent);
    /// <summary>0079B690: the answer of its controller (vt+0x14).</summary>
    bool RunsEngine { get; }
    /// <summary>0079B670: it is behind the player's ship.</summary>
    bool Follows { get; }
    /// <summary>00799220, with the end of its signal (00744E50), from 00741BB0.</summary>
    void Destroy() { }
}

/// <summary>The client of the game (sclient.cpp; vtable 00B03240, constructor 007405E0, destructor 00740BB0). What is ported so far is the object with its fields and what
/// others ask it; the modes and the change of sector (12b), the frame (12c), the two sequences that make and release what it holds (12d), the input (12e) and the chat line
/// with the dialogs (12) each come as a file of their own.</summary>
public unsafe partial class EnbSClient : EnbClientBase, IEnbInterfaceClient, IEnbPacketSClient, IEnbGameObjectFrameClient, IEnbMainViewFrameClient
{
    private const uint SourceFile = 0x00B98684;

    /// <summary>007405E0. The graphics settings (+0x1150) are those of <see cref="EnbNextRenderSettings"/> (0075A280).</summary>
    public EnbSClient(IEnbSClientTask? task = null)
    {
        Task1384 = task;
        Windows = this;
        // 0075A42F, the last of 0075A280 and the only call of 00917A90: how the textures are read. Before the device, which brings its capabilities, there is nobody to tell.
        if (EnbW3DAssetManager.Instance is { Dx8: { Caps: not null } dx8 }) dx8.SetGlobalTextureFilterMode(Graphics.TextureFilter);
    }

    /// <summary>+0x448: the effects that live.</summary>
    public readonly EnbSClientEffectHash Effects = new();

    /// <summary>+0x1150: clamped, as 0075A280 does it.</summary>
    public EnbRetailRenderBudgetSourceSettings Graphics = EnbNextRenderSettings.Current.ClampLikeRetail();

    /// <summary>+0x1150, from +0x117C on: the modes of the camera; the constructor makes them (0075A280), <see cref="MakeParts"/> reads them.</summary>
    public readonly EnbCameraModes CameraModes = new();

    /// <summary>+0x1178: from the ship its bridge is seen; 1 from 0075A280.</summary>
    public bool ShowsBridge1178 = true;

    /// <summary>+0x117C: 0 the view from the bridge, any other from outside.</summary>
    public int ViewMode117C => (int)CameraModes.Current;

    /// <summary>+0x1198: it loads: 1 until <see cref="PrepareMainViewForStart"/>, and again from the handoff to another sector on.</summary>
    public bool IsLoading = true;

    /// <summary>+0x126C: the number of the sector's environment (00745000).</summary>
    public int EnvironmentBaseId = -1;

    /// <summary>+0x1274: the mouse.</summary>
    public IEnbInterfaceMouse? Mouse;

    /// <summary>+0x127C: the chat window.</summary>
    public IEnbChatPanel? ChatPanel;

    /// <summary>+0x128C: the bridge.</summary>
    public EnbClientBridge? Bridge128C { get; set; }

    /// <summary>+0x12A4: the choice of a target; <see cref="MakeParts"/> makes it.</summary>
    public EnbTargeting? Targeting12A4 { get; set; }

    /// <summary>+0x12A8</summary>
    public IEnbSClientCamera? Camera;

    /// <summary>+0x12B0 and +0x12B4: when the player turned the camera last.</summary>
    public uint CameraTurnedTime;
    public int CameraTurned12B4;

    /// <summary>+0x12E8, in what the client joined the sector with (+0x12D8): the avatar's id.</summary>
    public long AvatarId;

    /// <summary>+0x1328: the object of the manufacturing lab one works at, 0 for none.</summary>
    public uint ManufacturingLabObjectId { get; set; }

    /// <summary>+0x1334: the decals there are; a step of 00741180 fills it (<see cref="MakeParts"/>).</summary>
    public EnbDecalDefinitionManager? DecalDefinitions1334 { get; set; }

    /// <summary>+0x1338: the environment maps.</summary>
    public EnbEnvironmentMap? EnvironmentMap = new();

    /// <summary>+0x133C: the kinds of damage a ship can show; <see cref="LoadProjectedDecals"/> fills it.</summary>
    public EnbProjectedDecalManager? DecalManager { get; set; }

    /// <summary>+0x1350: the view that is shown.</summary>
    public IEnbPresentedView? ActiveView1350 { get; set; }
    /// <summary>+0x1354: the main view.</summary>
    public EnbMainView? MainView1354 { get; set; }
    /// <summary>What the cockpit, the main view's +0x1D0, does with the damage the player takes; none without a cockpit.</summary>
    public IEnbDamageFeedback? DamageFeedback => MainView1354?.Interface1D0 as IEnbDamageFeedback;
    /// <summary>+0x135C: the view of a station with its avatars.</summary>
    public IEnbCockpitView? CockpitView135C { get; set; }
    /// <summary>+0x1368: the view with the loading map.</summary>
    public IEnbSClientLoadingView? LoadingView;

    /// <summary>+0x136C: 0 in space, 1 on land, 5 on a gas giant; 2 from the constructor.</summary>
    public int Mode { get; protected set; } = 2;
    /// <summary>+0x1370: the mode behind a film.</summary>
    public int NextMode { get; protected set; } = 3;
    /// <summary>+0x1374: so many pictures from now on are drawn without sound.</summary>
    public int Countdown { get; protected internal set; } = 3;

    /// <summary>+0x1384</summary>
    public readonly IEnbSClientTask? Task1384;

    /// <summary>+0x1388: the connection is lost, and the player has not answered yet.</summary>
    public bool IsConnectionLost { get; protected set; }

    /// <summary>+0x1394: the avatars by the id of their object.</summary>
    public EnbClientAvatarMap Avatars { get; } = new();

    /// <summary>+0x14EC: the page of the debug text.</summary>
    public int DebugPage14EC { get; set; }

    /// <summary>+0x18: the definitions of rs.ini.</summary>
    public EnbRenderStateListStore? Definitions { get; set; }

    /// <summary>What draws the debug text (+0x13C4 and the overlays).</summary>
    public IEnbMainViewDebugOverlay DebugOverlay { get; set; } = EnbMainViewDebugOverlayUnwired.Instance;

    /// <summary>+0x1138</summary>
    public int StartId1138 { get; set; }

    /// <summary>vt+0x18: itself.</summary>
    public override IEnbMainViewSClient? GetSClient() => this;

    /// <summary>LoadProjectileDecalConfig 00763050 of +0x133C with "proj_dec.ini" (00B98604), a step of 00741180. Without the file there are no kinds.</summary>
    public void LoadProjectedDecals(IEnbFileFactory files, EnbW3DAssetManager assets)
    {
        DecalManager?.Destroy();
        DecalManager = null;
        DecalManager = new EnbProjectedDecalManager(EnbRenderStateListStore.ReadIni(files, "proj_dec.ini") ?? EnbNext.Assets.EnbRetailIniDocument.Parse(""), assets);
    }

    /// <summary>The loop over +0x44C that the change of sector 00745750 and 00741BB0 have: every effect out of the hash and deleted.</summary>
    public void DeleteEffects()
    {
        while (Effects.Head.Next is { Record: { } effect } node)
        {
            Effects.Take(node);
            EnbEffectBase.End(effect);
        }
    }

    /// <summary>SClientDtorBody 00740BB0: its keys (00719E10), the environment maps, the kinds of damage and the avatars, then the client it stands on
    /// (<see cref="EnbClientBase.Destroy"/>). First what <see cref="ReleaseParts"/> would have let go, if nobody called it: retail's game task always does (007661F0).</summary>
    public override void Destroy()
    {
        ReleaseParts();
        if (EnbControlKeysManager.Find(this) != null) EnbControlKeysManager.Remove(this);
        LocalPlayer.Destroy();
        DeleteEffects();
        DecalDefinitions1334?.Destroy();
        DecalDefinitions1334 = null;
        EnvironmentMap?.Destroy();
        EnvironmentMap = null;
        DecalManager?.Destroy();
        DecalManager = null;
        Avatars.ReleaseAll();
        DestroyAnswers();
        base.Destroy();
    }
}
