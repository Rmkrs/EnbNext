using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The sclient as the windows, the packets, the game objects and the main view see it: each name says the field of retail's it stands for.
public unsafe partial class EnbSClient
{
    // For the windows (IEnbInterfaceClient).
    private EnbCockpitWindow? Cockpit => MainView1354?.Interface1D0 as EnbCockpitWindow;

    /// <summary>Who asks what can be done for the ship, when it is out of order; for Next's own window over it.</summary>
    internal EnbAvatarDialog? RescueDialog => Cockpit?.RescueE0 as EnbAvatarDialog;
    EnbInterfaceWindow? IEnbInterfaceClient.ShortcutBar00514400 => Cockpit?.ShortcutsDC;
    void IEnbInterfaceClient.LootTarget00581E60() => Cockpit?.LootTarget();
    int IEnbInterfaceClient.Mode136C => Mode;
    bool IEnbInterfaceClient.IsCameraAway => IsCameraAway;
    void IEnbInterfaceClient.SetThrust(int direction) => SetThrust(direction, false);
    bool? IEnbInterfaceClient.PrepareWarp1354() => (MainView1354?.Radar80 as EnbRadarSystem)?.PrepareWarp(true);
    void IEnbInterfaceClient.ResetLoadedMap1368()
    {
        if (LoadingView is { Byte68: true }) ResetLoadedMap();
    }
    IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => this;
    uint IEnbInterfaceClient.FrameTime10BC => FrameTime;
    bool IEnbInterfaceClient.IsOutside117C => ViewMode117C != 0;
    IEnbInterfaceMouse IEnbInterfaceClient.Mouse1274 => Mouse ?? throw new InvalidOperationException("The mouse (sclient +0x1274) is not made.");
    IEnbChatPanel? IEnbInterfaceClient.ChatPanel127C => ChatPanel;
    System.Numerics.Vector3 IEnbInterfaceClient.GetChatColour(int kind) => (uint)kind < ChatColourCount ? ChatColours13CC[kind] : System.Numerics.Vector3.One;
    IEnbInterfaceCamera IEnbInterfaceClient.Camera12A8 => Camera ?? throw new InvalidOperationException("The camera (sclient +0x12A8) is not made.");
    long IEnbInterfaceClient.AvatarId12E8 => AvatarId;
    EnbClientGameObject? IEnbInterfaceClient.GetObject1130() => GetShipObject();
    EnbClientGameObject? IEnbInterfaceClient.GetObject1134() => FindClientObjectByObjectId(TradePartnerObjectId);
    EnbClientGameObject? IEnbInterfaceClient.GetCurrentTarget00744FE0() => GetMainViewTarget();
    IEnbRescueDialog? IEnbInterfaceClient.MakeRescueDialog() => new EnbAvatarDialog(this);
    bool IEnbInterfaceClient.IsTalkOpen1298 => CurrentTalk1298 is { Open7C: true };
    bool IEnbInterfaceClient.IsVendorOpen1298 => CurrentTalk1298 is EnbTalkWindow { IsVendorOpen: true };
    /// <inheritdoc cref="IEnbInterfaceClient.ShownTrade"/>
    public EnbPlayerTradeWindow? ShownTrade => IsInAvatarPresentation ? (CockpitView135C as EnbStationView)?.Trade1A4 : MainView1354?.Interface1E4 as EnbPlayerTradeWindow;
    EnbClientGameObject? IEnbInterfaceClient.GetManufacturingLab0074BF80() => ManufacturingLabObjectId != 0 ? FindClientObjectByObjectId(ManufacturingLabObjectId) : null;
    EnbAuxDataObject* IEnbInterfaceClient.PlayerTree12C0 => LocalPlayer.Player;
    bool IEnbInterfaceClient.CanTrade => !IsInAvatarPresentation && MainView1354?.Interface1E4 is { Byte7C: false };
    uint IEnbInterfaceClient.PlayerId112C => PlayerObjectId;
    IEnbPlayerWindows? IEnbInterfaceClient.PlayerWindows1284 => Player1284 as IEnbPlayerWindows;
    void IEnbInterfaceClient.ClosePlayerWindows00695F40() => (Player1284 as EnbPlayerWindows)?.CloseAll();
    void IEnbInterfaceClient.CountOwned(int kind, out int items, out int slots)
    {
        items = slots = 0;
        (Player1284 as EnbPlayerWindows)?.CountOwned(kind, out items, out slots);
    }
    uint IEnbInterfaceClient.PartnerId1134 => TradePartnerObjectId;
    bool IEnbInterfaceClient.GetAvatarName(uint id, ref EnbNext.RetailMath.EnbHeapString name)
    {
        if (FindAvatar(id) is not { } avatar) return false;
        byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        name.Assign(text, (uint)EnbClientAvatarData.FullName(avatar.AvatarData, text));
        return true;
    }
    // 005C2664: the two options as the main view has read them last.
    int IEnbInterfaceClient.SpacePolygons => MainView1354 is { GraphicsDefault: false } view ? (int)EnbX87.Ftol(view.GraphicsSpacePoly * 0.01f * 32000f + 8000f) : Graphics.PolyBudget;
    bool IEnbInterfaceClient.GetSectorLight(out System.Numerics.Vector3 colour, out float intensity)
    {
        (colour, intensity) = (default, 0f);
        if (MainView1354?.OrbitalManager is not { } orbitals) return false;
        var light = orbitals.GetLightColor(0);
        (colour, intensity) = (new System.Numerics.Vector3(light[0], light[1], light[2]), light[3]);
        return true;
    }
    bool IEnbInterfaceClient.IsMainView1354(EnbUiView view) => ReferenceEquals(view, MainView1354);
    bool IEnbInterfaceClient.IsStationShown => IsInAvatarPresentation;
    bool IEnbInterfaceClient.IsStationView135C(EnbUiView? view) => ReferenceEquals(view, CockpitView135C);
    IEnbShipEquipPip? IEnbInterfaceClient.MakeShipEquipPip() => new EnbShipEquipPip(this);
    IEnbShipStatsDisplay? IEnbInterfaceClient.MakeShipStats(EnbRenderObjClass model) => new EnbShipStatsDisplay(this, model);
    EnbOptionsManager? IEnbInterfaceClient.OptionsManager => Options;
    EnbGadgetListManager? IEnbInterfaceClient.Gadgets1278 => InputList as EnbGadgetListManager;
    EnbView? IEnbInterfaceClient.View1350 => ActiveView1350 as EnbView;
    bool IEnbInterfaceClient.IsMainViewShown => ReferenceEquals(ActiveView1350, MainView1354);
    IEnbQuestion? IEnbInterfaceClient.Question34 => ShownQuestion;
    bool IEnbInterfaceClient.IsQuestionUnderMouse(float x, float y) => ShownQuestion?.IsAnswerAt(x, y) == true;
    /// <summary>0074C9D0(talk) (RET 4; raw): that is the talk now, counted; null for the client's own in space (+0x129C).</summary>
    public void ShowTalk(EnbInterfaceWindow? talk)
    {
        if (ReferenceEquals(talk, CurrentTalk1298)) return;
        talk ??= Talk129C;
        if (talk is not null) talk.Count3C++;
        CurrentTalk1298?.Release();
        CurrentTalk1298 = talk;
    }

    void IEnbInterfaceClient.TakeGraphicsOptions()
    {
        if (MainView1354 is not { } view || Options is not { } options) return; // retail reads through a null
        view.ReadGraphicsOptions(options);
        view.ApplyGraphicsOptions(EnbW3DAssetManager.Instance!.Dx8!);
        OwnPictureChanged?.Invoke();
    }

    /// <summary>+0x34 of the main view +0x1354, or of the station's +0x135C while that is shown.</summary>
    public EnbQuestionWindow? ShownQuestion => (IsInAvatarPresentation ? CockpitView135C as EnbUiView : MainView1354)?.Object34 as EnbQuestionWindow;
    IEnbSlotShortcuts? IEnbInterfaceClient.MakeSlotShortcuts(EnbSlotWindow window, ReadOnlySpan<byte> section) => new EnbSlotShortcuts(window, section, this);
    // What the connection does not know stays 0; retail shows what lay on the stack.
    bool IEnbInterfaceClient.GetNetworkStatistics(out EnbNetworkStatistics now)
    {
        now = default;
        if (Connection1124 == null) return false;
        var connection = &Connection1124->Base.Base;
        fixed (EnbNetworkStatistics* s = &now)
            return connection->Vt->GetStatistics(connection, &s->Sent, &s->Received, &s->RoundTrip, &s->WindowSize, &s->WindowUsed, &s->Lost, &s->NothingFor);
    }
    bool IEnbInterfaceClient.IsHeld1368 => LoadingView is { Byte68: true };
    EnbAuxDataString* IEnbInterfaceClient.FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => obj.FindAuxDataText(name);

    void IEnbInterfaceClient.SetCameraTurned(uint time12B0, int field12B4)
    {
        CameraTurnedTime = time12B0;
        CameraTurned12B4 = field12B4;
    }

    /// <summary>+0x1320: 1; only the constructor writes it.</summary>
    public byte LandFlag => 1;
    /// <summary>The same, as the maker of the render objects asks it.</summary>
    public bool OverbrightOnCreate => LandFlag != 0;
    /// <summary>+0x112C</summary>
    public uint Id112C => PlayerObjectId;
    /// <summary>+0x128C: the main view draws the scene that the bridge holds.</summary>
    public IEnbMainViewBoundTarget? Target128C => Bridge128C;

    // For the packets of the server (IEnbPacketSClient).
    uint Packets.IEnbPacketSClient.TradePartner1134 { set => TradePartnerObjectId = value; }
    Packets.IEnbServerChat? Packets.IEnbPacketSClient.ServerChat127C => For<Packets.IEnbServerChat>(ChatPanel);
    /// <summary>+0x1D8 of the main view (<see cref="EnbGroupWindow"/>).</summary>
    public virtual Packets.IEnbServerGroup? ServerGroup1D8 => For<Packets.IEnbServerGroup>(MainView1354?.Interface1D8);
    /// <summary>+0x13C0: 0 from the constructor.</summary>
    public bool LooksForGroup13C0 { get; set; }
    /// <summary>ClientIsInGuild 00728300.</summary>
    public bool IsInGuild() => HasOwnGuild();
    Packets.IEnbServerCockpit? Packets.IEnbPacketSClient.ServerCockpit1D0 => For<Packets.IEnbServerCockpit>(MainView1354?.Interface1D0);
    /// <summary>+0x119C: who or what the question that is shown is about.</summary>
    public byte[] QuestionAbout119C { get; private set; } = [];
    public void SetQuestionAbout(ReadOnlySpan<byte> text) => QuestionAbout119C = text.ToArray();
    /// <summary>In 0073F2E0 (what a player has) and 0073F1F0 (his missions), for game masters: a window of its own in the view that is shown, which alone holds it.</summary>
    public virtual void ShowGameMasterTexts(bool inventory, uint id, RetailMath.EnbHeapVector<RetailMath.EnbHeapString>* texts)
    {
        EnbGameMasterWindow window = inventory ? new EnbPlayerPackWindow(this) : new EnbMissionLogWindow(this);
        window.Load();
        window.SetView(IsInAvatarPresentation ? CockpitView135C as EnbUiView : MainView1354, true);
        window.ShowLines(id, texts);
        window.Release();
    }
    /// <summary>+0x14F4: the points for friends the question asks about.</summary>
    public int BonusPoints14F4 { get; set; }
    EnbGadgetListManager? Packets.IEnbPacketSClient.Gadgets1278 => InputList as EnbGadgetListManager;
    Packets.IEnbServerStation? Packets.IEnbPacketSClient.ServerStation135C => For<Packets.IEnbServerStation>(CockpitView135C);
    Packets.IEnbServerTalk? Packets.IEnbPacketSClient.ServerTalk1298 => For<Packets.IEnbServerTalk>(CurrentTalk1298);
    Packets.IEnbServerLines? Packets.IEnbPacketSClient.ServerLines1280 => For<Packets.IEnbServerLines>(Lines1280);
    /// <summary>005D7630(sclient).</summary>
    public EnbInterfaceWindow? MakeConnectionLight() => new EnbNetworkStatisticsWindow(this);
    public EnbInterfaceWindow? MakeCharacterWindow() => new EnbCharacterWindow(this);
    public IEnbExperienceBars? MakeExperienceBars(EnbRenderObjClass model, EnbInterfaceWindow window) => new EnbExperienceBars(model, window);
    /// <summary>005A7DE0 of +0x1280.</summary>
    public void EndLines1280() => For<Packets.IEnbServerLines>(Lines1280)?.Clear();
    Packets.IEnbServerQuestion? Packets.IEnbPacketSClient.ServerQuestion34 => ShownQuestion;
    // A window that is there and cannot take what the server sends is a fault of the port: reported.
    private static T? For<T>(object? window) where T : class
    {
        if (window is null or T) return (T?)window;
        Packets.EnbPacketProcess.ReportMissing();
        return null;
    }

    /// <summary>+0x1338</summary>
    public EnbEnvironmentMap? EnvironmentMap1338 => EnvironmentMap;

    // For the game objects (IEnbGameObjectFrameClient).
    /// <summary>+0x113C, one less each time.</summary>
    public uint TakeOwnEffectId() => (uint)--NextOwnId;
    /// <summary>Without a camera the event is lost.</summary>
    public virtual void QueueCameraEvent(int cameraEvent) => Camera?.QueueEvent(cameraEvent);
    /// <summary>Without a camera: no.</summary>
    public virtual bool CameraRunsEngine => Camera is { RunsEngine: true };
    public virtual bool CameraFollows => Camera is { Follows: true };

    // For the main view (IEnbMainViewFrameClient).
    bool IEnbMainViewFrameClient.Byte10 => false;           // 00726100; its other writers are not traced
    uint IEnbMainViewFrameClient.Time10BC => FrameTime;
    long IEnbMainViewFrameClient.Time10C0 => ServerTimeOffset;
    float IEnbMainViewFrameClient.Time1390 => 0f;           // only the constructor writes it
    float IEnbMainViewFrameClient.FogStart10EC => FogStart;
    float IEnbMainViewFrameClient.FogEnd10F0 => FogEnd;
    bool IEnbMainViewFrameClient.Byte10F8 => UsesOrbitalAmbient;
    bool IEnbMainViewFrameClient.Byte10F9 => HasSceneFog;
    float IEnbMainViewFrameClient.Fog10FC => SceneFogStart;
    float IEnbMainViewFrameClient.Fog1100 => SceneFogEnd;
    bool IEnbMainViewFrameClient.Byte10FA => Flag10FA;
    bool IEnbMainViewFrameClient.Byte1198 => IsLoading;
    /// <summary>+0x1155: "/fps" switches the debug text on and off.</summary>
    public bool Byte1155 { get; set; }
    int IEnbMainViewFrameClient.Value115C => Graphics.StarBudget;
    int IEnbMainViewClient.DefaultLandPoly => Graphics.LandPolyBudget;
    int IEnbMainViewClient.DefaultLandDetail => Graphics.LandLod;
    int IEnbMainViewClient.DefaultSpacePoly => Graphics.PolyBudget;
    int IEnbMainViewClient.DefaultTextureReduction => Graphics.TextureReduction;

    /// <summary>What 007511A0 asks of the sound (009EF0B0).</summary>
    public IEnbAudioCache AudioCache { get; set; } = new EnbEngineAudioCache();
    void IEnbMainViewClient.RebuildAvatarCache() => Avatars.Rebuild(PlayerObjectId, Bridge128C);
    void IEnbMainViewClient.FlushAudioCache() => AudioCache.Flush();
    void IEnbMainViewClient.ReportAssertionFailure(uint message, uint file, int line) => EnbRetailReport.ReportAssertionFailure(message, file, line);
}
