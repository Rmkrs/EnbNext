using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What the gadgets and windows call of the client (a window has it at +0x40): the fields and slots of retail's sclient that
/// their code reads.</summary>
public unsafe interface IEnbInterfaceClient
{
    /// <summary>vt+0x18: the sclient, itself or none.</summary>
    IEnbInterfaceClient? GetSClient();
    /// <summary>vt+0x28 00726940: the player's object.</summary>
    EnbClientGameObject? GetPlayerObject();
    /// <summary>0074B5E0 (00443020 of +0x1384): the game state is the current one.</summary>
    bool IsStateCurrent();
    /// <summary>+0x10BC: the time of the frame.</summary>
    uint FrameTime10BC { get; }
    /// <summary>+0x117C is not 0: the view from outside; 0: from the bridge.</summary>
    bool IsOutside117C { get; }
    /// <summary>+0x1274: the mouse's picture (smouse.cpp).</summary>
    IEnbInterfaceMouse Mouse1274 { get; }
    /// <summary>+0x127C: the chat window, or none.</summary>
    IEnbChatPanel? ChatPanel127C { get; }
    /// <summary>00765DF0 of +0x13CC: the player's colour of a kind of chat line; white for a kind that is none.</summary>
    System.Numerics.Vector3 GetChatColour(int kind) => System.Numerics.Vector3.One;
    /// <summary>+0x128C: the bridge, or none.</summary>
    EnbClientBridge? Bridge128C { get; }
    /// <summary>+0x12A8: the camera (camera_manager.cpp).</summary>
    IEnbInterfaceCamera Camera12A8 { get; }
    /// <summary>Not in the original client: how far the mouse turns the camera; 1 is as it is at first.</summary>
    float CameraTurnSpeed => 1f;
    /// <summary>Not in the original client: the slots of the hold and the vault that the player has locked; null: none can be.</summary>
    EnbNextLocks? OwnLocks => null;
    /// <summary>+0x12B0 and +0x12B4: the time the player turned the camera last, and a 0 with it.</summary>
    void SetCameraTurned(uint time12B0, int field12B4);
    /// <summary>+0x12E8 / +0x12EC: the avatar's id.</summary>
    long AvatarId12E8 { get; }
    /// <summary>+0x1354 vt+0x5C: the object the main view has as its target; none without a main view.</summary>
    EnbClientGameObject? GetMainViewTarget();
    /// <summary>+0x1350: the view that is shown; none while there is none.</summary>
    EnbView? View1350 => null;
    /// <summary>+0x1368 and its byte +0x68: a view that holds the game is up.</summary>
    bool IsHeld1368 { get; }
    /// <summary>The point is on a button of the question that stands in front (005898F0 of +0x34 of the main view +0x1354, or of +0x135C while an avatar is shown). The
    /// sclient answers.</summary>
    bool IsQuestionUnderMouse(float x, float y) => false;
    /// <summary>SClientTryGetNetworkStatisticsSnapshot 00728100 (RET 0x1C): false: the connection has none. The sclient answers.</summary>
    bool GetNetworkStatistics(out EnbNetworkStatistics now)
    {
        now = default;
        return false;
    }
    /// <summary>AddChatMessage 0074D990(kind, text, without its head): the chat window shows it.</summary>
    void AddChatMessage(int kind, byte* text, bool plain);
    /// <summary>The AuxData (+0x88) text of the name; null without a property of it, one of another class (reported) or one that is not valid
    /// (<see cref="EnbAuxDataTrees.FindString"/>, until an object has retail's tree).</summary>
    EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name);
    /// <summary>00750B60: the player's object has "IsIncapacitated" (00B767D8) set in its AuxData.</summary>
    bool IsPlayerIncapacitated() => false;
    /// <summary>+0x13C4 vt+4 (<see cref="EnbMainViewDebugOverlay"/>): the debug text empty again.</summary>
    void ResetDebugText13C4() { }
    /// <summary>vt+0x30 00726A30: the object with the id +0x1130, whose cargo and equipment the player's windows show (EnbClientBase.GetShipObject).</summary>
    EnbClientGameObject? GetObject1130() => null;
    /// <summary>The object with the id +0x1134 (00727070): the player one trades with.</summary>
    EnbClientGameObject? GetObject1134() => null;
    /// <summary>GetCurrentTargetClientObject 00744FE0 (thunk 0040F3C6).</summary>
    EnbClientGameObject? GetCurrentTarget00744FE0() => null;
    /// <summary>ResolveActiveManufacturingLabClientObject 0074BF80 (thunk 00409F7A).</summary>
    EnbClientGameObject? GetManufacturingLab0074BF80() => null;
    /// <summary>+0x12C0: the player's own tree (EnbLocalPlayerTrees), or none.</summary>
    EnbAuxDataObject* PlayerTree12C0 => null;
    /// <summary>0074C7B0: the person of the id, counted for the caller. EnbSClient.TakeAvatar; none for a client without people.</summary>
    EnbClientAvatarObject? TakeAvatar(uint id) => null;
    /// <summary>Not in retail: that is the person of this id still. Nothing is made ready for it.</summary>
    bool HasAvatar(uint id, EnbClientAvatarObject person) => true;
    /// <summary>+0x12A0 (EnbGalaxyMapClient.Construct, 007A4830): the galaxy as the client has it. EnbSClient has it; none for a client without one.</summary>
    EnbGalaxyMapClient* Galaxy12A0 => null;
    /// <summary>+0x1138: the id the last start packet brought (<see cref="Packets.IEnbPacketSClient"/>); the galaxy's packet 0x98 takes it for its channel. EnbSClient has it.</summary>
    int StartId1138 => 0;
    /// <summary>InventoryObjectRegistry_FindByRuntimeId 008318B0: a kind of item (EnbClientBase.FindItem); -1 is the "Null Item".</summary>
    EnbItemDefinition? FindItem(uint id) => null;
    /// <summary>00818520(name): the place of the skill among all, whatever the case of its name; -1 for none.</summary>
    int FindSkill(byte* name) => EnbSkillNames.Find(name);
    /// <summary>The packet 0x29 ItemStates 00895C00(+0x1130, kind, slot, mask, on) sent (SClientQueueOutgoingPacket 00728150): the server is asked for these bits of the state of an item. The sclient does it.</summary>
    void SendItemState(byte kind, byte slot, uint mask, bool on) { }
    /// <summary>+0x34 of the main view +0x1354, or of +0x135C while an avatar is shown (ClientIsInAvatarPresentationMode): the question that stands in front. The sclient has it.</summary>
    IEnbQuestion? Question34 => null;
    /// <summary>The packet InventoryTransaction (the id +0x1130, the player's ship, 00690EB9; from, its slot, to, its slot, how many) sent (SClientQueueOutgoingPacket 00728150). The sclient does it.</summary>
    void SendInventoryTransaction(int from, int fromSlot, int to, int toSlot, int count) { }
    /// <summary>00695E10(kind) (thunk 004014B5) of the player's windows +0x1284: how many of that kind of item the player has in the hold, on the ship and in the vault, and in how many slots. The sclient answers.</summary>
    void CountOwned(int kind, out int items, out int slots) => items = slots = 0;
    /// <summary>ShortcutUi_Ctor 00630490(window, name of its section) (thunk 0040F349, RET 0xC): what the shortcut bar has of the slots of a window. The sclient makes it (<see cref="EnbSlotShortcuts"/>).</summary>
    IEnbSlotShortcuts? MakeSlotShortcuts(EnbSlotWindow window, ReadOnlySpan<byte> section) => null;
    /// <summary>+0x1354: the main view is that one.</summary>
    bool IsMainView1354(EnbUiView view) => false;
    /// <summary>00514400 (thunk 004068CF) of the main view +0x1354: the shortcut bar (+0xDC) of its cockpit (+0x1D0). The sclient has it.</summary>
    EnbInterfaceWindow? ShortcutBar00514400 => null;
    /// <summary>The packet InventorySort (00894FC0: the id +0x112C, the player's; inventory, by what first, second and third, the other way round) sent (SClientQueueOutgoingPacket 00728150). The sclient does it.</summary>
    void SendInventorySort(int inventory, int first, int second, int third, bool reverse) { }
    /// <summary>g_OptionsManager 00BE8B38: the options of the player; none before he is in the game. The sclient has it.</summary>
    EnbOptionsManager? OptionsManager => null;
    /// <summary>+0x1284: the player's windows. The sclient has them.</summary>
    IEnbPlayerWindows? PlayerWindows1284 => null;
    /// <summary>+0x135C: the view of the station is that one. The sclient has it.</summary>
    bool IsStationView135C(EnbUiView? view) => false;
    /// <summary>+0x1134: the id of the object of the player one trades with. The sclient has it.</summary>
    uint PartnerId1134 => 0;
    /// <summary>0074C7B0(id) with 004C1200 of the avatar's +0xF8: the name of the person of that object; false while there is none. The sclient has it.</summary>
    bool GetAvatarName(uint id, ref EnbNext.RetailMath.EnbHeapString name) => false;
    /// <summary>005A7DE0 of the lines over the picture (+0x1280, <see cref="EnbLineDisplay"/>): each of them at its end. The sclient has them.</summary>
    void EndLines1280() { }
    /// <summary>005734D0(sclient), 0xD8 bytes, in 00693230: the window of the character, <see cref="EnbCharacterWindow"/>. The sclient makes it.</summary>
    EnbInterfaceWindow? MakeCharacterWindow() => null;
    /// <summary>005D7630(sclient), 0xC0 bytes, in 00693230: the light of the connection, <see cref="EnbNetworkStatisticsWindow"/>. The sclient makes it.</summary>
    EnbInterfaceWindow? MakeConnectionLight() => null;
    /// <summary>0058C450(model, window), 0x28 bytes, in 00693230 and 00546DD0: the bars of what the player has learned, <see cref="EnbExperienceBars"/>. The sclient makes them.</summary>
    IEnbExperienceBars? MakeExperienceBars(EnbNext.RetailRender.EnbRenderObjClass model, EnbInterfaceWindow window) => null;
    /// <summary>00541DE0(sclient), 0xB0 bytes: the player's ship in the equipment window. The sclient makes it.</summary>
    IEnbShipEquipPip? MakeShipEquipPip() => null;
    /// <summary>006A2ED0(sclient, model of the window), 0xCC bytes: the numbers of the ship beside it. The sclient makes them.</summary>
    IEnbShipStatsDisplay? MakeShipStats(EnbNext.RetailRender.EnbRenderObjClass model) => null;
    /// <summary>The packet 0x79 ManufacturingModeRequest (ConstructManufacturingModeRequestPacket: the id +0x1138, mode) sent (SClientQueueOutgoingPacket 00728150): 0 away from the lab, 1 at the terminal where things are made, 2 at that of the analysis, 4 at the refinery. The sclient does it.</summary>
    void SendManufacturingMode(int mode) { }
    /// <summary>The packet 0x7E ManufactureAction (ConstructManufactureActionPacket: the id +0x1138, action) sent: 0 all out of the lab, 1 once more with the same, 2 begin, 3 the refinery all of it. The sclient does it.</summary>
    void SendManufactureAction(int action) { }
    /// <summary>The packet 0x7C RefinerySetItemId (ConstructRefinerySetItemIdPacket: the id +0x1138, kind of item) sent: the components of that are asked for. The sclient does it.</summary>
    void SendRefineryItem(int item) { }
    /// <summary>The packet 0x7A 0089B5A0(+0x1138, category) sent, in 005B2FE0: the formulas of a category are asked for. The sclient does it.</summary>
    void SendManufacturingCategory(int category) { }
    /// <summary>The packet 0x7B 0089B7E0(+0x1138, kind of item) sent, in 005B39B0: the components of what is to be made are asked for. The sclient does it.</summary>
    void SendManufactureItem(int item) { }
    /// <summary>The packet 0x80 0089C360(+0x1138, shown, levels) sent, in 005B67C0 (1 &lt;&lt; level - 1) and 005B6A80 (0x1FF): formulas of these levels are shown, or not. The sclient does it.</summary>
    void SendTechLevelFilter(bool shown, uint levels) { }
    /// <summary>The packets 0x86 0089C640 and 0x87 0089C880 (+0x1138, the mission's +0x120) sent, in 005C66D0: a mission is given up, or one that is over goes off the list. The sclient does it.</summary>
    void SendMissionForfeit(int mission) { }
    /// <inheritdoc cref="SendMissionForfeit"/>
    void SendMissionDismissal(int mission) { }
    /// <summary>The packet 0xC5 0088C540(+0x1138, name, yes) sent, in 0074EDB0: the answer to who wants to found a guild with the player. The name ends with a 0. The sclient does it.</summary>
    void SendGuildLeaderAnswer(byte* name, bool yes) { }
    /// <summary>The packet 0xCD 0088C130(action, +0x1138, name) sent, in 0074EDB0: 2 up, 4 the leader, 6 down, 8 out, 10 leave, 12 the end of the guild, 14 to 21 those of a game master. The sclient does it.</summary>
    void SendGuildAction(int action, byte* name) { }
    /// <summary>The packet 0xC9 0088CE30(+0x1138, yes) sent, in 0074EDB0: the answer to a guild that asks the player in. The sclient does it.</summary>
    void SendGuildRecruitAnswer(bool yes) { }
    /// <summary>The packet 0xD4 GuildRankNamesRequest 0088D850(+0x112C) sent. The sclient does it.</summary>
    void SendGuildRanksRequest() { }
    /// <summary>The packet 0xE8 008A5510(points) sent, in 00751660: the points for friends are taken. The sclient does it.</summary>
    void SendBonusPoints(int points) { }
    /// <summary>The packets 0xEC 008716D0 (<paramref name="second"/>: 0xED 00871C10)(id, line, ends) sent, in 006B0C80 and 006B0E90 (006B35F0 and 006B3810): a line is taken out of the list a game master sees, or, without a line, its
    /// window goes. The sclient does it.</summary>
    void SendMasterList(bool second, uint id, byte* line, bool ends) { }
    /// <summary>The packet 0x18 Request_Target_Target 008A8110(+0x112C, object) sent: what that one has as his target. The sclient does it.</summary>
    void SendTargetsTarget(uint target) { }
    /// <summary>The packet 0x2D Action2 00876610(+0x112C, action, name, value) sent: the same for one whose object is not in the sector. The sclient does it.</summary>
    void SendPlayerActionByName(int action, byte* name, int value) { }
    /// <summary>The packet 0xBC CTA_Request 0086F070(+0x112C, object, what) sent, about the group: 4, 5 and 6 a formation, 7 into it, 8 out of it, 9 none any more, 0xC help for that one, or for all (-1). The sclient does it.</summary>
    void SendGroupRequest(uint target, int what) { }
    /// <summary>The packet 0x2E Option 0089F490(+0x112C, what, on) sent: 0 the player looks for a group, 1 he can be asked, 3 to 5 what the leader sets for it. The sclient does it.</summary>
    void SendOption(int what, bool on) { }
    /// <summary>The packet 0x55 008A75F0(+0x1138, answer) sent, in 0064C8D0 (0xE6: the talk ends) and 0064D770. The sclient does it.</summary>
    void SendTalkAction(byte answer) { }
    /// <summary>The packet 0x57 008A49F0(+0x112C, 1, skill) sent, in 00548C50. The sclient does it.</summary>
    void SendTrainSkill(int skill) { }
    /// <summary>The packet 0x58 008A4C70(+0x112C, 0, ability) sent, in 0062D730. The sclient does it.</summary>
    void SendAbility(int ability) { }
    /// <summary>The packet 0x84 008A0AE0(+0x1138, looks) sent, in 0054EC30. The sclient does it.</summary>
    void SendAvatarLooks(EnbClientAvatarData looks) { }
    /// <summary>The packet 0x88 0089F740(+0x1130, the ship's; kind, subject, text, players) sent, in 005D6550 and 005D7420 (without players). Without a subject or a text it says "Error". The sclient does it.</summary>
    void SendPetition(int kind, byte* subject, byte* text, byte* players) { }
    /// <summary>The packet 0x9D 008A3600(+0x112C, room, heading, place, what it does) sent, in 0063E2B0; no room is -1. The sclient does it.</summary>
    void SendStationPlace(int room, float heading, System.Numerics.Vector3 place, int doing) { }
    /// <summary>The packet 0x9F 008A3CE0(+0x112C, to, from) sent, in 0063E4B0: from a room into another; none is -1. The sclient does it.</summary>
    void SendRoomChange(int to, int from) { }
    /// <summary>The packet 0xA1 00886000(+0x112C, kind) sent, in 00747C70: "/wave" 0, "/loop" 1, "/dive" 2, 00B98DE8 3, "/leftroll" 4, "/spin" 5, "/leftspin" 6. The sclient does it.</summary>
    void SendShipEmote(int kind) { }
    /// <summary>00514480 and 005146D0 of the main view (+0x1354), as the page of the graphics has them (005CF310): what the options say of the graphics is taken. The sclient does it.</summary>
    void TakeGraphicsOptions() { }
    /// <summary>0074BB50(where to) (thunk 004011C2, RET 4), from the options' window (005CEB00, <see cref="EnbQuitWindow"/>): 1 out of the game, 2 to the login, 3 to the characters. The sclient does it.</summary>
    void LogOff0074BB50(int kind) { }
    /// <summary>SendUiTrigger 00744560(what) (thunk 0040CB99, RET 4): the packet 008AB800(+0x112C, what) sent, but only while the player's tree (+0x12C0) asks for it with a valid number above 0. The sclient does it.</summary>
    void SendUiTrigger(int what) { }
    /// <summary>The packet 0x4E 008A2D70(+0x1138, action, station) sent (SClientQueueOutgoingPacket 00728150): 0 into a station, 1 out, 0xB a window for looks is open. The sclient does it.</summary>
    void SendStationAction(int action, int station) { }
    /// <summary>The packet 0x82 008A0380(+0x1138, the ship) sent (SClientQueueOutgoingPacket 00728150): the ship as the player has bought it. The sclient does it.</summary>
    void SendShipLooks(EnbShipData* ship) { }
    /// <summary>The packet UseInventoryItem 0x5D (008AE810: the id +0x1130, inventory, slot) sent (SClientQueueOutgoingPacket 00728150). The sclient does it.</summary>
    void SendUseItem(byte inventory, byte slot) { }
    /// <summary>ClientIsInAvatarPresentationMode 00744B60: the view that is shown (+0x1350) is that of a station (+0x135C).</summary>
    bool IsStationShown => false;
    /// <summary>0064EEA0 of the talk with somebody in a station (+0x1298): what he sells is open (+0x160, the window shown at +0x15C).</summary>
    bool IsVendorOpen1298 => false;
    /// <summary>The window for the trade between players of the view that is shown, open or not. The sclient has it.</summary>
    EnbPlayerTradeWindow? ShownTrade => null;
    /// <summary>+0x1298 (+0x7C): somebody talks to the player. The sclient has it.</summary>
    bool IsTalkOpen1298 => false;
    /// <summary>+0x1278: the gadgets of the view that is shown.</summary>
    EnbGadgetListManager? Gadgets1278 => null;
    /// <summary>byte +0x10: with Alt the tooltips are the names of the gadgets (0 from 00726100; nothing sets it that was found).</summary>
    bool ShowsGadgetNames10 => false;
    /// <summary>The packet 0x68 00887CC0(+0x112C, action, name) sent (SClientQueueOutgoingPacket 00728150). The sclient does it.</summary>
    void SendGadgetControl(int action, byte* name) { }
    /// <summary>+0x1294: who waits for the verbs of an object (the packets 0x5B and 0x5C). The sclient has it.</summary>
    EnbVerbManager? Verbs1294 => null;
    /// <summary>+0x112C: the id of the player's object.</summary>
    uint PlayerId112C => 0;
    /// <summary>The packet 0x2C Action 00876360(+0x112C, action, object, value) sent (00728150). The sclient does it.</summary>
    void SendPlayerAction(int action, uint target, int value) { }
    /// <summary>The packet 0x14 Move 0089D070(+0x112C, kind) sent. The sclient does it.</summary>
    void SendMove(int kind) { }
    /// <summary>The packet 0x5A VerbRequest (+0x112C, object, kind) sent; the kinds are <see cref="EnbVerbManager"/>'s. The sclient does it.</summary>
    void SendVerbRequest(uint target, int kind) { }
    /// <summary>CameraControllerQueueEvent 0079B2B0 of the camera +0x12A8.</summary>
    void QueueCameraEvent(int cameraEvent) { }
    /// <summary>CameraStateIsEnabledByOptions 0079B4F0 of the camera +0x12A8: the player wants the camera's own way for that state (3: the gate). The sclient answers.</summary>
    bool IsCameraOptionOn(int cameraEvent) => false;
    /// <summary>+0x13B8: the planet the player lands on. The sclient keeps it.</summary>
    void SetLandingTarget13B8(uint id) { }
    /// <summary>InteractWithCurrentTargetOrOpenTell 00744E70(reply): a word with the target. The sclient does it.</summary>
    void OpenTell00744E70(bool reply) { }
    /// <summary>AutoAcceptPendingActionConfirmation 00750800: yes to what the server asked first (0074E710), when the chat shows a question (its packet is EnbSClient.SendActionAnswer). The sclient does it.</summary>
    void AcceptPending00750800() { }
    /// <summary>vt+0x34 0074ABC0(command): a command of the client, "/loop" and the like, typed or chosen; false: none of them. The sclient does it.</summary>
    bool RunCommand34(byte* command) => false;
    /// <summary>What 0065CCD0 does with a line that is no command: it goes where the chat window says. The sclient does it.</summary>
    void SubmitLine(byte* text) { }
    /// <summary>00781760 of the person, who makes the emote of that command, and the packet 0x5E 0087DEC0 (the player's id +0x112C, his stream 007817E0, 1, no text) sent (00728150). The sclient does it.</summary>
    void PlayEmote00781760(EnbClientAvatarObject person, byte* command) { }
    /// <summary>The packet 0xA3 00878A50(what, +0x1138) sent (00728150), with a player (+0x14), a channel (+0x24) and a text (+0x34); null: an empty text; <paramref name="speaker"/>: with the entries of his stream (00878D90). What: 0 a line to a channel, 1 to a player, 6 to hear a channel, 8 and 9 a friend more and no longer, 10 and 11
    /// the same for one who is ignored, 0x17 and 0x18 the lists of both, 0x1C and 0x1D not to be found by others, or to be. The sclient does it.</summary>
    void SendChatRequest(int what, byte* player, byte* channel, byte* text, EnbClientAvatarObject? speaker = null) { }
    /// <summary>The packet 0x33 008785D0(+0x112C, a line or a command, the kind of the chat, to whom) sent (00728150): for the input line and the windows of the guild. The sclient does it.</summary>
    void SendLine(byte* text, int kind, byte* other) { }
    /// <summary>The packet 0xC0 00870BD0(+0x112C, action, yes) sent (00728150), in 0074F5C0 and 00750800: the answer to an action the server asked about (0xBE). The sclient does it.</summary>
    void SendActionAnswer(uint action, bool yes) { }
    /// <summary>00695F40 of the player's windows (+0x1284): those that are open go. The sclient does it.</summary>
    void ClosePlayerWindows00695F40() { }
    /// <summary>No avatar is shown (00744B60), and the main view's window for a trade (+0x1354, +0x1E4) is there and not open. The sclient answers.</summary>
    bool CanTrade => false;
    /// <summary>00581E60 of the main view's cockpit (+0x1D0): the target is looted. The sclient does it.</summary>
    void LootTarget00581E60() { }
    /// <summary>+0x136C: 0 in space, 1 on a planet, 5 on a gas giant. The sclient has it.</summary>
    int Mode136C => 0;
    /// <summary>00551FB0(sclient): the window that asks a player whose ship is out of order (<see cref="EnbAvatarDialog"/>). The sclient makes it.</summary>
    IEnbRescueDialog? MakeRescueDialog() => null;
    /// <summary>SetAvatarThrustDirection 00745E40(direction, 0): the ship itself flies, 1 ahead, -1 astern, 0 stops. The sclient does it.</summary>
    void SetThrust(int direction) { }
    /// <summary>SetHorizontalSteeringInput 00745B90 and SetVerticalSteeringInput 00745C70: the ship itself turns, -1 to 1. The sclient does it.</summary>
    void SteerSideways(float part) { }
    /// <inheritdoc cref="SteerSideways"/>
    void SteerUpwards(float part) { }
    /// <summary>00745D50(sideways, upwards): both at once. The sclient does it.</summary>
    void Steer(float sideways, float upwards) { }
    /// <summary>00745DD0: the ship ends its turn and levels. The sclient does it.</summary>
    void StopSteering() { }
    /// <summary>00744D80: the camera as the mode that is on has it, with a click on the own ship and with the key "Restore Camera". The sclient does it.</summary>
    void RestoreCamera00744D80() { }
    /// <summary>The packets 008AB560 and 008AAAB0 (+0x112C, part) sent: the ship turns, or tilts. The sclient does it.</summary>
    void SendTurn(float part) { }
    /// <inheritdoc cref="SendTurn"/>
    void SendTilt(float part) { }
    /// <summary>The packet 008B1AA0(+0x1138, the way of the warp 007BD960) sent. The sclient does it.</summary>
    void SendWarp() { }
    /// <summary>The packet 008A2530(+0x1138, 0) sent: the hold of the wreck the player looks at. The sclient does it.</summary>
    void SendLootRequest() { }
    /// <summary>The packet 0x8D 00871F70(+0x112C) sent: what can be done for a ship that is out of order. The sclient does it.</summary>
    void SendRescueDetailsRequest() { }
    /// <summary>The packet 0x8E 00872180(+0x112C, on) sent: the distress beacon. The sclient does it.</summary>
    void SendDistressBeacon(bool on) { }
    /// <summary>The packet 0x8F 008723E0(+0x112C) sent, with the byte +0x13C1 of the sclient set: the player is towed. The sclient does it.</summary>
    void SendRescueRequest(bool fromCockpit) { }
    /// <summary>IsWarpPathReady 007BD980 of the radar (+0x80) of the main view +0x1354: null without a radar. The sclient answers.</summary>
    bool? PrepareWarp1354() => null;
    /// <summary>In 00581670: ResetLoadedMapStateForStart 00692330 on +0x1368 when that holds the game. The sclient does it.</summary>
    void ResetLoadedMap1368() { }
    /// <summary>0079B600 of the camera +0x12A8: it shows a landing, a docking, an arrival or a departure (the states 5, 6, 7 and 9). The sclient answers.</summary>
    bool IsCameraAway => false;
    /// <summary>TargetingClearTarget 007C61B0 of the targeting +0x12A4: the player has no target any more; false when there is no targeting. The sclient does it.</summary>
    bool ClearTarget12A4() => false;
    /// <summary>The next target of the targeting +0x12A4, or the one before, of the kind that was chosen last (007C6250, 007C6280) or of all (007C61F0, 007C6220); false when there is no
    /// targeting.</summary>
    bool SelectTarget12A4(bool next, bool ofKind) => false;
    /// <summary>+0x12A4: the choice of a target. The sclient has it.</summary>
    EnbTargeting? Targeting12A4 => null;
    /// <summary>The view that is shown (+0x1350) is the main view (+0x1354); none of both is the same too. The sclient answers.</summary>
    bool IsMainViewShown => false;
    /// <summary>+0x48 of the radar (+0x80) of the main view +0x1354: the number the buttons of the scanner tell; none without a radar.</summary>
    int? RadarCount1354 => null;
    /// <summary>The polygons the player gives space (005C2664, raw): +0x1158 with "Graphics_Default", else "Graphics_Space_Poly" percent of 32000, and 8000 more. The sclient answers.</summary>
    int SpacePolygons => 0;
    /// <summary>The colour and the strength of the sector's first light: 004F50D0(0) of the orbitals (+0x140) of the main view +0x1354; false without them. The sclient answers.</summary>
    bool GetSectorLight(out System.Numerics.Vector3 colour, out float intensity)
    {
        (colour, intensity) = (default, 0f);
        return false;
    }
}

/// <summary>The sclient's +0x1274 as the interface uses it.</summary>
public interface IEnbInterfaceMouse
{
    /// <summary>00515400.</summary>
    void Restore00515400();
    /// <summary>005153B0.</summary>
    void Hide005153B0();
    /// <summary>PresentationControllerSetMode 00515120(picture) (thunk 0040DD23, RET 4): another picture (+0xC); the one before.</summary>
    int SetPicture00515120(int picture);
    /// <summary>+0x14 / +0x18: its place, 0..1 of the screen.</summary>
    System.Numerics.Vector2 Place14 { get; }
    /// <summary>+0x1C / +0x20: from its place to the corner of the picture, parts of the screen.</summary>
    System.Numerics.Vector2 Size1C { get; }
    /// <summary>+4: its picture; none while it is hidden, and for a mouse that has none.</summary>
    EnbNext.RetailRender.EnbRenderObjClass? Sprite04 => null;
    /// <summary>+0x2C: what it drags.</summary>
    EnbMouseDrag? Drag2C => null;
    /// <summary>00515510(drag): it drags that from now on.</summary>
    bool StartDrag(EnbMouseDrag? drag) => false;
    /// <summary>005155A0(drag): it does no more.</summary>
    bool EndDrag(EnbMouseDrag? drag) => false;
}

/// <summary>The sclient's +0x12A8 as the centre gadget uses it: 0079B370..0079B430 on the camera at its +4.</summary>
public interface IEnbInterfaceCamera
{
    /// <summary>+8 (0079B390, 0079B370): the angle round the ship.</summary>
    float Heading08 { get; set; }
    /// <summary>+0xC (0079B3D0, 0079B3B0): how far.</summary>
    float Distance0C { get; set; }
    /// <summary>+0x10 (0079B410, 0079B3F0): the angle up.</summary>
    float Tilt10 { get; set; }
    /// <summary>The manager's own byte +0x28: the player moves the camera.</summary>
    bool Moved28 { get; set; }
}

/// <summary>The chat window (the sclient's +0x127C) as the chat gadget uses it.</summary>
public unsafe interface IEnbChatPanel
{
    /// <summary>00565120: the list of where a line can go.</summary>
    void RebuildDestinations();
    /// <summary>00565390(back): the next one of them.</summary>
    void NextDestination(bool back);
    /// <summary>00564F50: the channel used before again; <see cref="SelectChannel"/>'s answer.</summary>
    bool SelectLastChannel();
    /// <summary>SelectChatInputChannel 005646A0(channel): 0 all, 1 local, 2 guild, 3 group, 4 private, 5 public, 6..8 one of the three last names,
    /// 9 who wrote last.</summary>
    bool SelectChannel(int channel);
    /// <summary>005658B0(name): one player.</summary>
    void SelectPlayer(byte* name);
    /// <summary>00567540(on): the menu of who can be answered.</summary>
    void OpenReplyMenu(bool on);
    /// <summary>+0x118: the id of the player whose picture the chat shows; 0 for nobody.</summary>
    uint Target118 { get; }
    /// <summary>00563910(id, true) for a target that is a player, (0, false) for any other and for none.</summary>
    void SetTarget(uint id, bool isPlayer);
    /// <summary>+0x104 (00694AA0), the window of the options: closed (vt+0x5C), and its +0x98 set; false when there is none. The chat does it.</summary>
    bool ShutMenu() => false;
    /// <summary>00565F30(menu) (RET 4): +0x108, that window with the next step; 1 the menu, for which +0x10C is set too. The chat does it.</summary>
    void OpenMenu(int menu) { }
    /// <summary>+0x138, the window of the chat that is used, its +0xC8: the lower edge of the line that is typed, on which the lines over the picture stand (005A6EB3); none without a window.</summary>
    float? LowerEdge138 { get; }
}

/// <summary>ControlKeysManager (control_keys_manager.cpp) as the chat gadget uses it.</summary>
public interface IEnbControlKeys
{
    /// <summary>00719ED0(module, name, id): the key of that name is this module's, with this id. A name keys.ini does not have, the id -1 and a
    /// key that has a module already are reported, and false.</summary>
    bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id);
    /// <summary>0071A100(client, module, event): the id of the client's key that is this one, -1 none of this module's.</summary>
    int FindKeyId(IEnbInterfaceClient client, ref readonly EnbHeapString module, ref EnbInputEvent e);
    /// <summary>00719E80(client): the client's keys, what a window fills its own from; none for a client without any.</summary>
    IEnbClientKeys? GetClientKeys(IEnbInterfaceClient? client) => null;
}
