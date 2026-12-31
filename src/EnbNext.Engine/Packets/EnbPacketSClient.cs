using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>What the handlers of the packets need of the sclient itself beside <see cref="EnbClientBase"/>. and implements this.</summary>
public unsafe interface IEnbPacketSClient : IEnbPacketLoopClient, IEnbMainViewSClient, IEnbBaseAssetClient, IEnbGameObjectFrameClient
{
    /// <summary>+0x1138: the id the last start packet brought.</summary>
    int StartId1138 { set; }

    /// <summary>+0x1134: the object of the player one trades with, 0 for none.</summary>
    uint TradePartner1134 { set; }

    /// <summary>+0x1394: the avatars by the id of their object.</summary>
    EnbClientAvatarMap Avatars { get; }

    /// <summary>SClientRegisterEffect 00727780 (vt+0x48) with the scene of the main view that lies over its interface (vt+0x48, +0x24) and the camera of space (vt+0x7C): the texts of 0x64 (00738E5F).</summary>
    void AddEffectOverInterface(EnbEffectBase effect);

    /// <summary>MainView's +0x1D0, the cockpit; null without one.</summary>
    IEnbDamageFeedback? DamageFeedback { get; }

    /// <summary>Not in the original client: what the player changed of the texts in space; null: all as in retail.</summary>
    EnbNextLabels? OwnLabels => null;

    /// <summary>+0x12A0: the galaxy, on the retail heap.</summary>
    EnbGalaxyMapClient* Galaxy12A0 { get; }

    /// <summary>+0x1334: the decals there are.</summary>
    EnbDecalDefinitionManager? DecalDefinitions1334 { get; }

    /// <summary>+0x1338: the environment map of the ships (0x24 bytes, made by 007405E0).</summary>
    EnbEnvironmentMap? EnvironmentMap1338 { get; }

    /// <summary>+0x128C.</summary>
    EnbClientBridge? Bridge128C { get; }

    /// <summary>AddChatMessage 0074D990(kind, text, without its head).</summary>
    void AddChatMessage(int kind, byte* text, bool plain);

    /// <summary>+0x1280: the lines over the screen, <see cref="EnbLineDisplay"/>.</summary>
    IEnbServerLines? ServerLines1280 { get; }

    /// <summary>+0x34 of the main view +0x1354, or of +0x135C while a station is shown (00744B60): the question in front of it; none without a view.</summary>
    IEnbServerQuestion? ServerQuestion34 { get; }

    /// <summary>+0x127C: the chat window; none before the client has made it.</summary>
    IEnbServerChat? ServerChat127C { get; }

    /// <summary>MainView +0x1D8: the window of the group; none while there is no main view.</summary>
    IEnbServerGroup? ServerGroup1D8 { get; }

    /// <summary>+0x135C: the view of the station; none in space.</summary>
    IEnbServerStation? ServerStation135C { get; }

    /// <summary>MainView +0x1D0: the cockpit, <see cref="EnbCockpitWindow"/>; none while there is no main view.</summary>
    IEnbServerCockpit? ServerCockpit1D0 { get; }

    /// <summary>+0x1278: the gadgets of the view that is shown.</summary>
    EnbGadgetListManager? Gadgets1278 { get; }

    /// <summary>+0x14F4: the points for friends that can be spent; the answer to that question sends them (SendBonusPoints 00751660).</summary>
    int BonusPoints14F4 { get; set; }

    /// <summary>+0x119C: who or what the question that is shown is about; its answer names it (SendGuildAction and the like; 0074EDB0).</summary>
    void SetQuestionAbout(ReadOnlySpan<byte> text);

    /// <summary>A window of its own with what a game master asked for: the inventory of a player (SetPlayerPackDisplayData, packet 0xEA) or the missions (006B3340, 0xEB).</summary>
    void ShowGameMasterTexts(bool inventory, uint id, RetailMath.EnbHeapVector<RetailMath.EnbHeapString>* texts);

    /// <summary>+0x1328: the laboratory one works at, 0 for none.</summary>
    uint ManufacturingLabObjectId { get; set; }

    /// <summary>+0x1298: the talk that is shown (<see cref="EnbTalkWindow"/>), or none.</summary>
    IEnbServerTalk? ServerTalk1298 { get; }

    /// <summary>+0x1294: who waits for the verbs of an object.</summary>
    EnbVerbManager? Verbs1294 { get; }

    /// <summary>+0x13C0: the player looks for a group.</summary>
    bool LooksForGroup13C0 { get; set; }

    /// <summary>FindAvatarByObjectId 0074C840.</summary>
    EnbClientAvatarObject? FindAvatar(uint id);

    /// <summary>ClientIsGroupLeader 0074D690.</summary>
    bool IsGroupLeader();

    /// <summary>ClientIsInGuild 00728300.</summary>
    bool IsInGuild();

    /// <summary>00750F70(name, kind): the ship or the person of that name has two seconds long the colour of the kind (00765DF0 of +0x13CC).</summary>
    void MarkSpeaker(byte* name, int kind);


    /// <summary>0074E710(text, id, type): an action waits for the player's yes.</summary>
    void OfferAction(byte* text, uint id, int type);

    /// <summary>0074EB00(type, id): it waits no longer.</summary>
    void EndAction(int type, uint id);

    /// <summary>SClientPrepareMainViewForStartPacket 00745160: +0x1198 (loading) = 0, then the cockpit (MainView's +0x1D0) +0x144 = 0; reports
    /// a missing MainView (00B98A2C, line 0x86E) and a missing cockpit (00B98A20, line 0x870).</summary>
    void PrepareMainViewForStart();

    /// <summary>ResetLoadedMapStateForStart 00692330 on +0x1368: the loading map lets go of its objects.</summary>
    void ResetLoadedMap();

    /// <summary>SClientSetMode 00745F30.</summary>
    void SetMode(int mode);

    /// <summary>What ProcessServerHandoffPacket 00737CB0 does.</summary>
    void HandOff(EnbSectorJoinData* join, ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem);

    /// <summary>SClientOpenOrRequestStarbase 0074B680.</summary>
    void OpenStation(bool ask, int station);

    /// <summary>SClientCloseStarbaseViewAndSetMode 0074BA30.</summary>
    void CloseStation(bool ask, int station, int mode);

    /// <summary>0074B600 and 0074B640.</summary>
    void ShowMainWindows();

    /// <summary>CameraControllerQueueEvent 0079B2B0 of +0x12A8, and what the camera looks at.</summary>
    void StartCamera(int cameraEvent, EnbCameraTarget at, uint id);

    /// <summary>0043ADF0 of the music +0x132C, if there is any.</summary>
    void FadeMusicOut();

    /// <summary>00743290.</summary>
    void LogOff();

    /// <summary>The end of ServerParametersPacketProcess 00737F00: the sky, the stars, the sounds and the land.</summary>
    void EnterSector(int environment, int sector);

    /// <summary>ClientIsInAvatarPresentationMode 00744B60: there is an active view (+0x1350) and it is the cockpit (+0x135C).</summary>
    static bool IsInAvatarPresentationMode(IEnbMainViewSClient? sclient)
        => sclient?.ActiveView1350 is { } view && ReferenceEquals(view, sclient.CockpitView135C);
}
