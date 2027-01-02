using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A client game object as MainView reads it: +0xAC its render object, +0x94 its type byte.</summary>
public interface IEnbMainViewGameObject
{
    /// <summary>+0xAC</summary>
    EnbRenderObjClass? RenderObject { get; }
    /// <summary>+0x94</summary>
    byte ObjectType { get; }
    /// <summary>+0x90: the object id.</summary>
    uint ObjectId { get; }
    /// <summary>vt+0x24(out): the position (006F4C20 for the client game objects).</summary>
    System.Numerics.Vector3 GetPosition();
    /// <summary>vt+0x30: the distance radius (006F2CC0: +0x9C).</summary>
    float GetDistanceRadius();
}

/// <summary>MainView's orbital view interface (8 bytes, vtable 00AED01C, +4 = the MainView; / ): vt+0 = 0050C2B0, the
/// MainView's vt+0x74 (0050B880: +0x11C); vt+4 = 0050C2D0, +0x1C8 (the sector 00513700 stored).</summary>
public sealed class EnbMainViewOrbitalView(EnbMainView view) : IEnbOrbitalViewInterface
{
    public IEnbSceneClass? GetScene() => view.Scene11C;
    public int GetSectorNumber() => view.OrbitalSector;
}

/// <summary>The client (MainView +0x4C) as 005137F0 and 00514010 read it.</summary>
public interface IEnbMainViewClient
{
    /// <summary>vt+0x18: the sclient; null is the "sclient" assert (mainview line 0x7BD).</summary>
    IEnbMainViewSClient? GetSClient();
    /// <summary>+0x136C: Get_Mode.</summary>
    int Mode { get; }
    /// <summary>The client part of 007511A0 before its renderer calls: the avatar cache (+0x1394) rebuilt (AvatarData
    /// copies of every cached avatar, each cached object's vt+0x38 and release, the map cleared, CreateAndCacheAvatar per
    /// copy).</summary>
    void RebuildAvatarCache();
    /// <summary>The client part of 007511A0 after its renderer calls: 009EF0B0 on the audio manager DAT_00C404D8 (its 256
    /// cache buckets at +0x16C emptied, +0x1970 = 0).</summary>
    void FlushAudioCache();
    /// <summary>ReportAssertionFailure 0040AA51(message, file, line): the report, then on.</summary>
    void ReportAssertionFailure(uint message, uint file, int line);
    /// <summary>+0x1160: the default land polygon budget 005146D0 copies to MainView +0x70.</summary>
    int DefaultLandPoly { get; }
    /// <summary>+0x1164: the default land detail 005146D0 copies to MainView +0x74.</summary>
    int DefaultLandDetail { get; }
    /// <summary>+0x1158: the default space polygon budget 005146D0 copies to MainView +0x78.</summary>
    int DefaultSpacePoly { get; }
    /// <summary>+0x1168: the default texture reduction 005146D0 copies to MainView +0x7C.</summary>
    int DefaultTextureReduction { get; }
}

/// <summary>A user-interface object MainView holds (+0x138, +0x1D0; made by InitializeMainViewUiInterfaces 0050C690 with
/// the classes of the interface) as 00514010 uses it.</summary>
public interface IEnbMainViewInterface
{
    /// <summary>The byte +0x7C.</summary>
    bool Byte7C { get; }
    /// <summary>vt+0x58.</summary>
    void Vt58();
    /// <summary>+0x3C: the reference count (ClientViewAttachInterface 006B4940 adds 1).</summary>
    int Count3C { get; set; }
    /// <summary>vt+0x60: the per-frame update of an active interface (ViewObjectUpdateChildren 006B4860).</summary>
    void Vt60();
    /// <summary>vt+0x64: the per-frame step of an inactive interface (ViewObjectUpdateChildren 006B4860).</summary>
    void Vt64();
    /// <summary>vt+0x5C.</summary>
    void Vt5C();
    /// <summary>0053DFB0(index), 0053E030(value) and 0053E470(place) of the +0x138 object (00513CD0, 00513D20, 0050F1B0), which is <see cref="EnbDebrisWindow"/>; the others have none of them.</summary>
    void SelectView(uint index) { }
    void Apply0053E030(float value) { }
    void Move0053E470(Vector3 wind) { }
    /// <summary>vt+0x8C(obj) on the +0x1DC object (00513600). The +0x1DC object is user-interface state; the unwired
    /// default (no panels) takes nothing.</summary>
    void Vt8C(EnbRenderObjClass? obj) { }
    /// <summary>vt+0x88(obj): only the +0x1DC sky screen has it (0053AC80, <see cref="EnbMainViewSkyScreen"/>).</summary>
    void Vt88(EnbRenderObjClass? obj);
    /// <summary>vt+0x7C(0, 0) = 005412F0: it leaves its view. The unwired default is in none.</summary>
    void Vt7C() { }
    /// <summary>+0x38 vt+0, at a count +0x3C of 0: it is deleted. The unwired default holds nothing.</summary>
    void Delete38() { }

    /// <summary>The release of a held one, inline in 0050C2F0 and 006B46F0: +0x3C - 1, and at 0 +0x38 vt+0.</summary>
    static void Release(ref IEnbMainViewInterface? held)
    {
        if (held is { } iface && --iface.Count3C == 0) iface.Delete38();
        held = null;
    }
}

/// <summary>The sclient as 005137F0 reads it.</summary>
public interface IEnbMainViewSClient
{
    /// <summary>+0x1320: the byte 0046A3A0 passes to 004691D0 and keeps at the land's +0x135.</summary>
    byte LandFlag { get; }
    /// <summary>+0x1354: MainView (stored when 00745160 makes the views).</summary>
    EnbMainView? MainView1354 { get; }
    /// <summary>+0x112C: the local player's object id (006FCB70 compares a game object's +0x90 with it).</summary>
    uint Id112C { get; }
    /// <summary>+0x1350: the active view (as OnLocalPlayerSpaceObjectInitialized 0074D950 reads it).</summary>
    IEnbPresentedView? ActiveView1350 { get; }
    /// <summary>+0x135C: the cockpit view (as 0074D950 reads it).</summary>
    IEnbCockpitView? CockpitView135C { get; }
    /// <summary>+0x128C: the object the bound scene objects 0050D520 frame (null: none).</summary>
    IEnbMainViewBoundTarget? Target128C { get; }
    /// <summary>+0x14EC: the debug page (1: 0050D520's PB / SB / LB / LOD line).</summary>
    int DebugPage14EC { get; }
    /// <summary>The debug overlay 0050D520 draws: 00408170 on the sclient, 00510440, the text object +0x13C4.</summary>
    IEnbMainViewDebugOverlay DebugOverlay { get; }
    /// <summary>+0x13C4: the debug text object (009738E0 / 009721E0 / vt+4; null before it is made).</summary>
    IEnbDebugTextObject? Text13C4 => null;
}

/// <summary>MainView (vtable 00AECF78; source "app/client/mainview"), the render host outside the wall: its scene set
/// (InitializeMainViewRenderResources 0050BA60, released by 0050C332) and the game-object path (vt+0x80 00514270,
/// vt+0x84 00514390, vt+0x64 00514430).</summary>
public sealed partial class EnbMainView
{
    /// <summary>+0x10C (param[0x43]): the 0xF4-byte world scene 0075ECF0.</summary>
    public EnbGameScene? GameScene;
    /// <summary>+0x110 (param[0x44]): SimpleScene (the shared scene pass 0050D060).</summary>
    public EnbSimpleSceneClass? Scene110;
    /// <summary>+0x114 (param[0x45]): SimpleScene.</summary>
    public EnbSimpleSceneClass? Scene114;
    /// <summary>+0x118 (param[0x46]): SimpleScene.</summary>
    public EnbSimpleSceneClass? Scene118;
    /// <summary>+0x11C (param[0x47]): SimpleScene (the shared world pass 0050CE00).</summary>
    public EnbSimpleSceneClass? Scene11C;
    /// <summary>+0x120 (param[0x48]): SimpleScene (the bound scene objects 0050D520; holds the second light of each pair).</summary>
    public EnbSimpleSceneClass? Scene120;
    /// <summary>+0x124 (param[0x49]): the DazzleLayerClass 0096EAA0.</summary>
    public EnbDazzleLayer? DazzleLayer;
    /// <summary>+0x128 (param[0x4A]): the game's dazzle visibility handler 0075DD00.</summary>
    public EnbClientDazzleVisibility? DazzleVisibility;
    /// <summary>+0x144..+0x150 (param[0x51..0x54]): the first light of each pair.</summary>
    public readonly EnbLightClass?[] Lights144 = new EnbLightClass?[4];
    /// <summary>+0x154..+0x160 (param[0x55..0x58]): the second light of each pair, in scene +0x120.</summary>
    public readonly EnbLightClass?[] Lights154 = new EnbLightClass?[4];
    /// <summary>+0x164 (param[0x59])</summary>
    public EnbLightClass? Light164;
    /// <summary>+0x134 (param[0x4D]): the 0xA4 item-list render object 004826E0 (vtable 00AEA258), in scene +0x114.</summary>
    public EnbMainViewItemListRenderObj? ItemList134;

    /// <summary>+0x50: Graphics_Default as last read.</summary>
    public bool GraphicsDefault;
    /// <summary>+0x54: Graphics_Gamma.</summary>
    public float GraphicsGamma;
    /// <summary>+0x58: Graphics_Land_Poly.</summary>
    public float GraphicsLandPoly;
    /// <summary>+0x5C: Graphics_Land_Detail.</summary>
    public float GraphicsLandDetail;
    /// <summary>+0x60: Graphics_Space_Poly.</summary>
    public float GraphicsSpacePoly;
    /// <summary>+0x64: Graphics_Texture_Size.</summary>
    public float GraphicsTextureSize;
    /// <summary>+0x68: a graphics value changed.</summary>
    public bool GraphicsValuesChanged;
    /// <summary>+0x69: Graphics_Default changed.</summary>
    public bool GraphicsDefaultChanged;
    /// <summary>+0x6C: the gamma 005146D0 applied (1.0 .. 3.0).</summary>
    public float AppliedGamma;
    /// <summary>+0x70: the land polygon budget (8000 .. 40000).</summary>
    public int AppliedLandPoly;
    /// <summary>+0x74: the land detail (0 .. 7) 005146D0 stores; MainView::Update 0050F1B0 passes it to the land's
    /// 0046B3C0.</summary>
    public int AppliedLandDetail;
    /// <summary>+0x78: the space polygon budget (8000 .. 40000).</summary>
    public int AppliedSpacePoly;
    /// <summary>+0x7C: the texture reduction (0 .. 3).</summary>
    public int AppliedTextureReduction;
    /// <summary>+0x140: the OrbitalManager (004F3250; loaded per sector by MainViewLoadOrbitalIni 00513700).</summary>
    public EnbOrbitalManager? OrbitalManager;

    /// <summary>The client (MainView +0x4C), passed to the dazzle handler.</summary>
    public object? Client;

    /// <summary>+0x4C as the windows take it.</summary>
    public override IEnbInterfaceClient? Client4C { get => Client as IEnbInterfaceClient; set { } }

    /// <summary>MainView vt+0x14 = 005129D0 (thunk 00403490), called by SClientRunFrame 00742B60 on the active view +0x1350
    /// after SClientProcessAI while +0x1198 is clear: RefreshSelectedTargetUi (<see cref="RefreshTarget"/>),
    /// ClientViewUpdateUiSystems 0065B470, then +0x48 vt+0x34 (<see cref="Effects48"/>).</summary>
    public override void UpdateView()
    {
        RefreshTarget();
        UpdateUiSystems();
        ClientViewUi.UpdateInterfaceShake(this);
    }

    private EnbCameraEffects? _effects48;
    /// <summary>+0x48: what shakes its interface.</summary>
    public EnbCameraEffects Effects48 => _effects48 ??= new EnbCameraEffects(this);

    /// <summary>+0x12C: the camera (MainViewSetCamera 005123C0).</summary>
    public EnbCameraClass? Camera;
    /// <summary>+0x138 (param[0x4E]): the debris that passes the ship (<see cref="EnbDebrisWindow"/>, 0053D250).</summary>
    public IEnbMainViewInterface? Interface138;
    /// <summary>+0x1D0 (param[0x74]): the 0x178 interface object 0057D830.</summary>
    public IEnbMainViewInterface? Interface1D0;
    /// <summary>+0x1D4: the row of the buffs; +0x1D8: the group; +0x1E4: the trade with a player. +0x1E0: 0050C690 makes none.</summary>
    public IEnbMainViewInterface? Interface1D4, Interface1D8, Interface1E0, Interface1E4;
    /// <summary>+0x1DC (param[0x77]): the sky screen 0053AA30 InitializeMainViewUiInterfaces 0050C690 makes
    /// (<see cref="CreateSkyScreen"/>).</summary>
    public IEnbMainViewInterface? Interface1DC;

    /// <summary>005141A0: the cockpit, +0x1D4 and +0x1D8 opened (vt+0x58).</summary>
    public void OpenInterfaces()
    {
        Interface1D0?.Vt58();
        Interface1D4?.Vt58();
        Interface1D8?.Vt58();
    }

    /// <summary>00514220: the three closed (vt+0x5C), and the trade.</summary>
    public void CloseInterfaces()
    {
        Interface1D0?.Vt5C();
        Interface1D4?.Vt5C();
        Interface1D8?.Vt5C();
        Interface1E4?.Vt5C();
    }

    /// <summary>00513600(obj) (thiscall): +0x1DC vt+0x8C(obj).</summary>
    public void SetInterface1DCObject(EnbRenderObjClass? obj) => Interface1DC!.Vt8C(obj);

    /// <summary>00513CD0(index) (thiscall): 0053DFB0(+0x138, index).</summary>
    public void SelectInterfaceView(uint index) => Interface138!.SelectView(index);

    /// <summary>00513D20(value) (thiscall, RET 4): 0053E030(+0x138, value).</summary>
    public void ApplyInterfaceValue(float value) => Interface138!.Apply0053E030(value);

    /// <summary>vt+0x7C = 0050B8E0 (thunk 004060A0): +0x12C.</summary>
    public EnbCameraClass? GetCamera() => Camera;

    /// <summary>MainViewHandleClientModeChanged 00514010(old, new) (thiscall, RET 8): when both modes are 0, 1 or 5:
    /// +0x138's byte +0x7C kept, set: +0x138 vt+0x5C; the game scene +0x10C vt+0x60; set: +0x138 vt+0x58. Then 007511A0 on
    /// the client (+0x4C). Same modes: done. The client's mode (+0x136C) not the new one: the assert (00B76708, 00B762D0,
    /// line 0x86F). Leaving 1: +0x1D0 vt+0x5C, the camera's +0xBC = 0 and +0xC0 = 1.0f; leaving 0 or 5: +0x1D0 vt+0x5C,
    /// +0x138 vt+0x5C. Entering 1: +0x1D0 vt+0x58, +0x138 vt+0x5C, the land (+0x13C) added to the game scene (vt+0xC) when
    /// there is one; entering 0 or 5: +0x1D0 vt+0x58, +0x138 vt+0x58.</summary>
    public void HandleClientModeChanged(int oldMode, int newMode)
    {
        if (oldMode is 5 or 0 or 1 && newMode is 5 or 0 or 1)
        {
            bool active = Interface138!.Byte7C;
            if (active) Interface138.Vt5C();
            GameScene!.RemoveAllRenderObjects();
            if (active) Interface138.Vt58();
        }
        var client = (Client as IEnbMainViewClient)!;
        ClientModeRefresh(client);
        if (oldMode == newMode) return;
        if (client.Mode != newMode) client.ReportAssertionFailure(0x00B76708, 0x00B762D0, 0x86F);
        switch (oldMode)
        {
            case 0:
            case 5:
                Interface1D0!.Vt5C();
                Interface138!.Vt5C();
                break;
            case 1:
                Interface1D0!.Vt5C();
                Camera!.DepthMin = 0f;
                Camera.DepthMax = 1f;
                break;
        }
        switch (newMode)
        {
            case 0:
            case 5:
                Interface1D0!.Vt58();
                Interface138!.Vt58();
                break;
            case 1:
                Interface1D0!.Vt58();
                Interface138!.Vt5C();
                if (Land is { } land) GameScene!.AddRenderObject(land);
                break;
        }
    }

    /// <summary>007511A0 (thunk 00412CD3; raw from 007512C2): the client's avatar cache rebuilt; then the renderer:
    /// EnbMeshRendererInvalidate 0097B2D0 on 00C07630, 00926E40(0), the asset manager's (DAT_00BFAEE0) vt+0x10
    /// Free_Assets; then 009EF0B0 on the audio manager; the two scratch vectors freed.</summary>
    public static void ClientModeRefresh(IEnbMainViewClient client)
    {
        client.RebuildAvatarCache();
        var renderer = EnbWW3D.MeshRenderer!;
        renderer.Invalidate();
        renderer.Dx8.ResourceManagerDiscardBytes(0);
        (EnbW3DAssetManager.Instance!).FreeAssets();
        client.FlushAudioCache();
    }

    /// <summary>+0x13C: the land (0046A3A0), made by 005137F0 and released by 00513FC0.</summary>
    public EnbLandClass? Land;
    /// <summary>+0x1A8: [GENERAL] SEAFOGNEAR (100).</summary>
    public float SeaFogNear;
    /// <summary>+0x1AC: [GENERAL] SEAFOGFAR (3000).</summary>
    public float SeaFogFar;
    /// <summary>+0x1B0: [GENERAL] SEACOLORR (1).</summary>
    public float SeaColorR;
    /// <summary>+0x1B4: [GENERAL] SEACOLORG (1).</summary>
    public float SeaColorG;
    /// <summary>+0x1B8: [GENERAL] SEACOLORB (1).</summary>
    public float SeaColorB;

    /// <summary>InitializeMainViewRenderResources 0050BA60, its render part in order: the client view base's ClientViewInitializeRenderResources 0065A820 (0050BA83, thunk
    /// 00408C9C) and +0x1C vt+0x24(0) (0050BA8E); SimpleScenes (0x98, SceneObjectCtor 009659B0) at +0x110 and +0x114, the world scene (0xF4, 0075ECF0) at +0x10C with -NOPROJECTORS
    /// from the command line, SimpleScenes at +0x118, +0x11C, +0x120, the dazzle layer (8, 0096EAA0) at +0x124, the handler (8, 0075DD00(client)) at +0x128 installed by
    /// SetGlobalProviderOrDefault; the radar system at +0x80 and the radar in the gutter at +0x84; fog off (vt+0x24(0)) on +0x110, +0x114, +0x10C, +0x118; four pairs of lights
    /// 00953600(1) with ambient / diffuse / specular (+0x9C..+0xBC) zeroed, the second of each added to +0x120 (vt+0xC); one more at +0x164, zeroed the same way. Then the 0xA4
    /// object 004826E0(client +0x115C) at +0x134 added to +0x114 (vt+0xC) (00514A20 wraps it without a reference: the new object's 1, the temporary's add and release, and the
    /// scene's add leave 2), the options read 00514480, +0x68 = +0x69 = 1 and the apply 005146D0 over the DX8 wrapper the host gives (as the land load 005137F0 gets it). Between
    /// the lights and +0x134 the profile manager's Reset 009EAB50 and +0x1E8 = the iterator 009EADC0.</summary>
    public void InitializeRenderResources(EnbDX8Wrapper dx8, bool noProjectors, int client115C, IEnbMainViewOptions options)
    {
        InitializeClientViewRenderResources();
        View1C!.Scene.SetFogEnable(false);
        Scene110 = new EnbSimpleSceneClass();
        Scene114 = new EnbSimpleSceneClass();
        GameScene = new EnbGameScene(noProjectors);
        Scene118 = new EnbSimpleSceneClass();
        Scene11C = new EnbSimpleSceneClass();
        Scene120 = new EnbSimpleSceneClass();
        DazzleLayer = new EnbDazzleLayer();
        DazzleVisibility = new EnbClientDazzleVisibility(Client);
        EnbDazzleVisibilityClass.SetGlobalProviderOrDefault(DazzleVisibility);
        MakeRadars(options);
        Scene110.SetFogEnable(false);
        Scene114.SetFogEnable(false);
        GameScene.SetFogEnable(false);
        Scene118.SetFogEnable(false);
        // 0050BD12..0050BD6C: the 0x1D4 OrbitalManager 004F3250(client +0x4C, an 8-byte view interface: vtable 00AED01C,
        // +4 = this) at +0x140.
        OrbitalManager = new EnbOrbitalManager(Client as IEnbOrbitalClient, new EnbMainViewOrbitalView(this), null);
        for (int i = 0; i < 4; i++)
        {
            Lights144[i] = ZeroedLight();
            Lights154[i] = ZeroedLight();
            Scene120.AddRenderObject(Lights154[i]!);
        }
        Light164 = ZeroedLight();
        EnbProfileManager.Reset();
        ProfileIterator1E8 = EnbProfileManager.GetIterator();
        ItemList134 = new EnbMainViewItemListRenderObj(client115C);
        Scene114.AddRenderObject(ItemList134);
        ReadGraphicsOptions(options);
        GraphicsValuesChanged = true;
        GraphicsDefaultChanged = true;
        ApplyGraphicsOptions(dx8);
    }

    /// <summary>005146D0 (thiscall): +0x69 and +0x50 set: the defaults, +0x6C = 1.2f (0x3F99999A) and +0x70 / +0x74 /
    /// +0x78 / +0x7C = the client's (+0x4C) +0x1160 / +0x1164 / +0x1158 / +0x1168. +0x69 set and +0x50 clear, or +0x69
    /// clear, +0x50 clear and +0x68 set: +0x6C = (+0x54 * 0.01f (00AE72F8)) doubled (FADD ST0,ST0) + 1.0f; +0x70 =
    /// __ftol(+0x58 * 0.01f * 32000 (00AED088) + 8000 (00AED084)); +0x74 = __ftol(+0x5C * 0.01f * 8 (00AED080)); +0x78 =
    /// __ftol(+0x60 * 0.01f * 32000 + 8000); +0x7C = __ftol((100 (00AEA214) - +0x64) * 0.01f * 3 (00AE7960)). Always:
    /// +0x6C below 1.0 (FCOM, TEST AH,1) is 1.0, else above 3.0 (TEST AH,0x41) 3.0; +0x70 and +0x78 8000 .. 40000, +0x74 0
    /// .. 7, +0x7C 0 .. 3. After either path: 00919090(+0x6C, 0, 1.0f, 1), the land (+0x13C) +0x136 = 1 when there is one,
    /// and 00918CB0(+0x7C).</summary>
    public void ApplyGraphicsOptions(EnbDX8Wrapper dx8)
    {
        bool defaults = false, computed = false;
        bool compute;
        if (GraphicsDefaultChanged) compute = !GraphicsDefault;
        else compute = !GraphicsDefault && GraphicsValuesChanged;
        if (GraphicsDefaultChanged && GraphicsDefault)
        {
            var client = (IEnbMainViewClient)Client!;
            AppliedGamma = 1.2f;
            defaults = true;
            AppliedLandPoly = client.DefaultLandPoly;
            AppliedLandDetail = client.DefaultLandDetail;
            AppliedSpacePoly = client.DefaultSpacePoly;
            AppliedTextureReduction = client.DefaultTextureReduction;
        }
        else if (compute)
        {
            float gamma = GraphicsGamma * 0.01f;
            AppliedGamma = gamma + gamma + 1f;
            AppliedLandPoly = (int)EnbX87.Ftol(GraphicsLandPoly * 0.01f * 32000f + 8000f);
            AppliedLandDetail = (int)EnbX87.Ftol(GraphicsLandDetail * 0.01f * 8f);
            AppliedSpacePoly = (int)EnbX87.Ftol(GraphicsSpacePoly * 0.01f * 32000f + 8000f);
            AppliedTextureReduction = (int)EnbX87.Ftol((100f - GraphicsTextureSize) * 0.01f * 3f);
            computed = true;
        }
        float applied = AppliedGamma;
        if (!(applied >= 1f)) applied = 1f;
        else if (applied > 3f) applied = 3f;
        AppliedGamma = applied;
        AppliedLandPoly = AppliedLandPoly < 8000 ? 8000 : AppliedLandPoly > 40000 ? 40000 : AppliedLandPoly;
        AppliedLandDetail = AppliedLandDetail < 0 ? 0 : AppliedLandDetail > 7 ? 7 : AppliedLandDetail;
        AppliedSpacePoly = AppliedSpacePoly < 8000 ? 8000 : AppliedSpacePoly > 40000 ? 40000 : AppliedSpacePoly;
        AppliedTextureReduction = AppliedTextureReduction < 0 ? 0 : AppliedTextureReduction > 3 ? 3 : AppliedTextureReduction;
        if (!defaults && !computed) return;
        dx8.SetGamma(applied, 0f, 1f, true);
        if (Land is { } land) land.Field136 = true;
        dx8.SetTextureReduction(AppliedTextureReduction);
    }

    /// <summary>00514480: Graphics_Default (bool), then Graphics_Gamma, Graphics_Land_Poly, Graphics_Land_Detail,
    /// Graphics_Space_Poly, Graphics_Texture_Size (floats, stored as floats); +0x69 = +0x68 = 0. A Default unlike +0x50 is
    /// stored and sets +0x69. Each float (in that order, into +0x54..+0x64) whose |value - stored| (float FSUB, the sign
    /// bit cleared) compares above 1.0 (00AE7240; FCOMP, TEST AH,0x41: equal and unordered stay) is stored and sets +0x68.
    /// Then C404F8 = Doppler_Enabled.</summary>
    public void ReadGraphicsOptions(IEnbMainViewOptions options)
    {
        bool graphicsDefault = options.GetBoolean("Graphics_Default");
        float gamma = options.GetFloat("Graphics_Gamma");
        float landPoly = options.GetFloat("Graphics_Land_Poly");
        float landDetail = options.GetFloat("Graphics_Land_Detail");
        float spacePoly = options.GetFloat("Graphics_Space_Poly");
        float textureSize = options.GetFloat("Graphics_Texture_Size");
        GraphicsDefaultChanged = false;
        GraphicsValuesChanged = false;
        if (graphicsDefault != GraphicsDefault)
        {
            GraphicsDefault = graphicsDefault;
            GraphicsDefaultChanged = true;
        }
        if (MathF.Abs(gamma - GraphicsGamma) > 1f) { GraphicsValuesChanged = true; GraphicsGamma = gamma; }
        if (MathF.Abs(landPoly - GraphicsLandPoly) > 1f) { GraphicsValuesChanged = true; GraphicsLandPoly = landPoly; }
        if (MathF.Abs(landDetail - GraphicsLandDetail) > 1f) { GraphicsValuesChanged = true; GraphicsLandDetail = landDetail; }
        if (MathF.Abs(spacePoly - GraphicsSpacePoly) > 1f) { GraphicsValuesChanged = true; GraphicsSpacePoly = spacePoly; }
        if (MathF.Abs(textureSize - GraphicsTextureSize) > 1f) { GraphicsTextureSize = textureSize; GraphicsValuesChanged = true; }
        EnbSound3D.IsDopplerOn = options.GetBoolean("Doppler_Enabled");      // 0051461D
    }

    /// <summary>A new 00953600(1) (refcount 1; the slot's add and the temporary's release cancel) with +0x9C..+0xBC = 0.</summary>
    private static EnbLightClass ZeroedLight()
        => new(1) { Ambient = Vector3.Zero, Diffuse = Vector3.Zero, Specular = Vector3.Zero };

    /// <summary>ReleaseMainViewResources 0050C2F0, its render part in the asm order: the client view base's release 0065B4A0
    /// (thunk 00418CB9, the first call); the light loop 0050C2FB..0050C330 over +0x154..+0x160 (EBP = 4): +0x120 vt+0x10
    /// (Remove_Render_Object) of the slot (no null test on the scene), then the slot's +4 count - 1 (vt+0 at zero) when it is
    /// not null, and the slot = 0 (the first lights +0x144..+0x150 and +0x164 are not released here);
    /// SetGlobalProviderOrDefault(null) (the default C074F0 back), RendererSetActiveScene(null); the interface objects +0x1E0,
    /// +0x1D0, +0x1D4, +0x1D8, +0x1E4, +0x1DC, +0x138 (each its +0x3C count - 1, +0x38 vt+0 at zero; of these MainView keeps
    /// +0x1D0 and +0x138 here); the dazzle layer +0x124 (0096EAF0 + free); +0x48 vt+0(1) (outside the render host), +0x80
    /// (007BC930 + free), +0x84 (007B6D80 + free); the camera +0x12C released; the scenes +0x110, +0x114, +0x10C, +0x118,
    /// +0x11C, +0x120 released; the land +0x13C released; the OrbitalManager +0x140 (004F4FD0 + free); the handler +0x128
    /// (0075DE70 + free); last 009EADF0(+0x1E8), the iterator freed (+0x1E8 itself is not cleared).</summary>
    public void ReleaseRenderResources()
    {
        ReleaseClientViewRenderResources();
        ReleaseNumbers();
        for (int i = 0; i < 4; i++)
        {
            Scene120!.RemoveRenderObject(Lights154[i]!);
            Lights154[i]?.ReleaseRef();
            Lights154[i] = null;
        }
        EnbDazzleVisibilityClass.SetGlobalProviderOrDefault(null);
        EnbDazzleLayer.SetActive(null);
        IEnbMainViewInterface.Release(ref Interface1E0);
        IEnbMainViewInterface.Release(ref Interface1D0);
        IEnbMainViewInterface.Release(ref Interface1D4);
        IEnbMainViewInterface.Release(ref Interface1D8);
        IEnbMainViewInterface.Release(ref Interface1E4);
        IEnbMainViewInterface.Release(ref Interface1DC);
        IEnbMainViewInterface.Release(ref Interface138);
        DazzleLayer?.Destruct();
        DazzleLayer = null;
        ReleaseRadars();
        Camera?.ReleaseRef(); Camera = null;
        Scene110?.ReleaseRef(); Scene110 = null;
        Scene114?.ReleaseRef(); Scene114 = null;
        GameScene?.ReleaseRef(); GameScene = null;
        Scene118?.ReleaseRef(); Scene118 = null;
        Scene11C?.ReleaseRef(); Scene11C = null;
        Scene120?.ReleaseRef(); Scene120 = null;
        Land?.ReleaseRef(); Land = null;
        OrbitalManager?.Release(); OrbitalManager = null;
        DazzleVisibility?.Destruct(); DazzleVisibility = null;
        EnbProfileManager.ReleaseIterator(ProfileIterator1E8);
    }

    /// <summary>DestroyMainView 0050B950, its render part: +0x164, the second and the first lights (+0x154, +0x144; each array from its last
    /// slot) and the star list +0x134 released and cleared; then the client view base's 0065A760 (<see
    /// cref="EnbUiView.Destroy"/>).</summary>
    public override void Destroy()
    {
        Light164?.ReleaseRef(); Light164 = null;
        ReleaseLights(Lights154);
        ReleaseLights(Lights144);
        ItemList134?.ReleaseRef(); ItemList134 = null;
        _effects48?.Destroy();
        base.Destroy();
    }

    private static void ReleaseLights(EnbLightClass?[] lights)
    {
        for (int i = lights.Length - 1; i >= 0; i--)
        {
            lights[i]?.ReleaseRef();
            lights[i] = null;
        }
    }

    /// <summary>+0x1C8: the sector MainViewLoadOrbitalIni 00513700 was given.</summary>
    public int OrbitalSector;

    /// <summary>MainViewLoadOrbitalIni 00513700(sector) (thiscall, RET 4): +0x1C8 = sector; the star field
    /// 004829E0(+0x134, sector) (no null test: a missing +0x134 faults in retail and throws here); the OrbitalManager
    /// reset 004F3310(+0x140); "orbital%04d.ini" (00B76640) of the sector (IniDocumentCtorFromFile 009C7EB0) and, when
    /// loaded, 004F34C0(+0x140, ini); the ini destroyed (009C7FC0).</summary>
    public void LoadOrbitalIni(IEnbFileFactory files, int sector)
    {
        OrbitalSector = sector;
        var stars = ItemList134!;
        stars.LoadStars(files, sector);
        var orbitals = OrbitalManager!;
        orbitals.Reset();
        if (EnbRenderStateListStore.ReadIni(files, $"orbital{sector:D4}.ini") is { } ini) orbitals.LoadIni(files, ini);
    }

    /// <summary>005137F0(sector) (thiscall, RET 4): a land already at +0x13C is the "Land == NULL" assert (line 0x7B6) and
    /// nothing more. The name "land%04d.ini" (00B766C0) of the sector; the client (+0x4C) vt+0x18 gives the sclient (null: the
    /// "sclient" assert, line 0x7BD, and return); +0x13C = 0046A3A0(name, sclient +0x1320) (a null land is the "NULL != Land"
    /// assert, line 0x7BF, which retail cannot reach: 0046A3A0 faults first); the land added to the game scene +0x10C
    /// (vt+0xC). The ini (IniDocumentCtorFromFile 009C7EB0, the same name): [GENERAL] SEAFOGNEAR (100), SEAFOGFAR (3000),
    /// SEACOLORR / SEACOLORG / SEACOLORB (1.0) through 009CA770, each FSTP float into +0x1A8..+0x1B8. Then the two vectors and
    /// 004795D0(land, names, placements, "land%04d.dcb" (00B76654)); no names (null begin or (end - begin) and 0xFFFFFFF0
    /// zero) or no placements ((end - begin) / 0x38 zero): 00479D00(land, sector), else 0047A2F0(land, names, placements);
    /// both vectors freed, the ini destroyed (009C7FC0).</summary> <param name="drawnByItsScene">Whether the scene draws it,
    /// as in retail.</param>
    public void LoadLand(EnbDX8Wrapper dx8, IEnbFileFactory files, int sector, bool drawnByItsScene)
    {
        if (Land is not null) return;
        string iniName = EnbLandClass.FormatName(sector, ".ini");
        var client = (Client as IEnbMainViewClient)!;
        if (client.GetSClient() is not { } sclient) return;
        var land = EnbLandClass.Create(dx8, files, iniName, sclient.LandFlag);
        land.DrawnByItsScene = drawnByItsScene;
        Land = land;
        GameScene!.AddRenderObject(land);
        var ini = EnbRenderStateListStore.ReadIni(files, iniName) ?? EnbNext.Assets.EnbRetailIniDocument.Parse("");
        SeaFogNear = EnbRetailIni.GetFloat(ini, "GENERAL", "SEAFOGNEAR", 100f);
        SeaFogFar = EnbRetailIni.GetFloat(ini, "GENERAL", "SEAFOGFAR", 3000f);
        SeaColorR = EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORR", 1f);
        SeaColorG = EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORG", 1f);
        SeaColorB = EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORB", 1f);
        var names = new EnbStdVector<string>();
        EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationPlacement> placements = default;
        placements.Construct();
        try
        {
            EnbLandDecorationFile.Load(land.HeightField, files, EnbLandClass.FormatName(sector, ".dcb"), names, ref placements);
            if (names.Count == 0 || placements.Count == 0) EnbLandDecorations.Generate(land, dx8, files, sector);
            else EnbLandDecorations.Build(land, dx8, names, placements);
        }
        finally
        {
            placements.Destruct();
        }
    }

    /// <summary>00513B90(sector) (thiscall, RET 4): "gas%04d.ini" (00B766F8) of the sector (IniDocumentCtorFromFile
    /// 009C7EB0); [GENERAL] (00B71994) WINDX / WINDY / WINDZ (00B766F0 / 00B766E8 / 00B766E0, default 0.0) through 009CA770,
    /// each FSTP float into +0x1BC / +0x1C0 / +0x1C4; then each FLD, FMUL 00AED07C (3600.0f), FSTP in that order; the ini
    /// destroyed (009C7FC0).</summary>
    public void LoadGasWind(IEnbFileFactory files, int sector)
    {
        var ini = EnbRenderStateListStore.ReadIni(files, $"gas{sector:D4}.ini") ?? EnbNext.Assets.EnbRetailIniDocument.Parse("");
        float x = EnbRetailIni.GetFloat(ini, "GENERAL", "WINDX", 0f);
        float y = EnbRetailIni.GetFloat(ini, "GENERAL", "WINDY", 0f);
        float z = EnbRetailIni.GetFloat(ini, "GENERAL", "WINDZ", 0f);
        x *= GasWindScaleAED07C;
        y *= GasWindScaleAED07C;
        z *= GasWindScaleAED07C;
        Rate1BC = new Vector3(x, y, z);
    }

    /// <summary>DAT_00AED07C: 3600.0f (0x45610000).</summary>
    public static readonly float GasWindScaleAED07C = BitConverter.Int32BitsToSingle(0x45610000);

    /// <summary>00513FC0: with a land at +0x13C: the game scene +0x10C vt+0x10 (Remove) of it, the land released (+4
    /// count - 1, vt+0 at zero), +0x13C = 0.</summary>
    public void ReleaseLand()
    {
        if (Land is not { } land) return;
        GameScene!.RemoveRenderObject(land);
        land.ReleaseRef();
        Land = null;
    }

    /// <summary>vt+0x64 = 00514430: +0x10C.</summary>
    public EnbGameScene? GetWorldScene() => GameScene;

    /// <summary>006F5D90: the object's type byte +0x94 is 0x1C or 0x1D.</summary>
    public static bool IsKeptOutOfWorldScene(IEnbMainViewGameObject obj) => obj.ObjectType is 0x1C or 0x1D;

    /// <summary>vt+0x80 = 00514270 MainViewAddGameObject: null -> assertion (line 0x8C1) and return; with a render object
    /// r (+0xAC): r vt+0x14C(obj, 0) (Set_User_Data); unless 006F5D90: r vt+0x34(this vt+0x64()) (Add to scene
    /// +0x10C); r vt+0x50(identity) (the asm builds the 3x4 identity on the stack).</summary>
    public void AddGameObject(IEnbMainViewGameObject? obj)
    {
        if (obj is null) return;
        EnbRenderObjClass? r = obj.RenderObject;
        if (r is null) return;
        r.SetUserData(obj, false);
        if (!IsKeptOutOfWorldScene(obj)) r.AddToScene(GetWorldScene()!);
        r.SetTransform(EnbMatrix3D.Identity);
    }

    /// <summary>vt+0x84 = 00514390 MainViewRemoveGameObject: null -> assertion (line 0x8D5) and return; with a render object
    /// and not 006F5D90: r vt+0x38() (Remove from scene).</summary>
    public void RemoveGameObject(IEnbMainViewGameObject? obj)
    {
        if (obj is null) return;
        if (obj.RenderObject is { } r && !IsKeptOutOfWorldScene(obj)) r.RemoveFromScene();
    }
}
