using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

// What the windows have the sclient send (IEnbInterfaceClient). Retail makes each packet where it is sent, always with these ids.
public unsafe partial class EnbSClient
{
    /// <summary>+0x13C1: the player has asked in the cockpit to be towed (00581AED); the command (0074AF58) does not set it. The hangar of the station he comes to reads it, and it is over (006415B0).</summary>
    public bool AsksForTow13C1 { get; internal set; }

    void IEnbInterfaceClient.SendTurn(float part)
    {
        if (part != 0f) PlayersDeeds?.Steered(); // Next's own
        SendNumber(EnbIdAndNumberPacket.TurnTable, PlayerObjectId, BitConverter.SingleToUInt32Bits(part));
    }

    void IEnbInterfaceClient.SendTilt(float part)
    {
        if (part != 0f) PlayersDeeds?.Steered(); // Next's own
        SendNumber(EnbIdAndNumberPacket.TiltTable, PlayerObjectId, BitConverter.SingleToUInt32Bits(part));
    }

    void IEnbInterfaceClient.SendLootRequest() => SendNumber(EnbIdAndNumberPacket.LootTable, (uint)StartId1138, 0);
    void IEnbInterfaceClient.SendMove(int kind)
    {
        PlayersDeeds?.Steered(); // Next's own
        SendByte(EnbIdAndBytePacket.MoveTable, (byte)kind);
    }

    void IEnbInterfaceClient.SendDistressBeacon(bool on) => SendByte(EnbIdAndBytePacket.BeaconTable, on ? (byte)1 : (byte)0);
    void IEnbInterfaceClient.SendRescueDetailsRequest() => SendId(EnbIdPacket.RescueDetailsTable);

    void IEnbInterfaceClient.SendRescueRequest(bool fromCockpit)
    {
        if (fromCockpit) AsksForTow13C1 = true;
        SendId(EnbIdPacket.RescueTable);
    }

    void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value)
    {
        EnbActionPacket packet;
        EnbActionPacket.Construct(&packet);
        packet.Id = PlayerObjectId;
        packet.Action = (sbyte)action;                      // MOVSX in the constructor
        packet.Target = target;
        packet.Value = value;
        SendPacket(&packet.Base);
        if (action == FireAllAction) PlayersDeeds?.FiredAll(); // Next's own
    }

    void IEnbInterfaceClient.SendVerbRequest(uint target, int kind)
    {
        EnbVerbRequestPacket packet;
        EnbVerbRequestPacket.Construct(&packet);
        packet.Id = PlayerObjectId;
        packet.Target = target;
        packet.Kind = kind;
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendInventoryTransaction(int from, int fromSlot, int to, int toSlot, int count)
    {
        if (EnbInventoryTransaction.IsShut(this, from, to) || OwnLocks?.Stops(from, fromSlot, to, toSlot) == true) return;
        EnbInventoryTransactionPacket packet;
        EnbInventoryTransactionPacket.Construct(&packet);
        packet.Id = ShipObjectId;
        packet.From = (uint)from;
        packet.FromSlot = (uint)fromSlot;
        packet.To = (uint)to;
        packet.ToSlot = (uint)toSlot;
        packet.Count = (uint)count;
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendInventorySort(int inventory, int first, int second, int third, bool reverse)
    {
        if (EnbInventoryTransaction.IsShut(this, inventory, inventory) || OwnLocks?.HasAny(inventory) == true) return;
        EnbInventorySortPacket packet;
        EnbInventorySortPacket.Construct(&packet);
        packet.Id = PlayerObjectId;
        packet.Inventory = (uint)inventory;
        packet.First = (uint)first;
        packet.Second = (uint)second;
        packet.Third = (uint)third;
        packet.Reverse = reverse ? (byte)1 : (byte)0;
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendItemState(byte kind, byte slot, uint mask, bool on)
    {
        EnbItemStatesPacket packet;
        EnbItemStatesPacket.Construct(&packet);
        packet.Id = ShipObjectId;
        packet.Mask = mask;
        packet.On = on ? (byte)1 : (byte)0;
        packet.Kind = kind;
        packet.Slot = slot;
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendUseItem(byte inventory, byte slot)
    {
        if (EnbInventoryTransaction.IsShut(this, inventory, inventory)) return;
        EnbUseItemPacket packet;
        EnbUseItemPacket.Construct(&packet);
        packet.Id = ShipObjectId;
        packet.Inventory = inventory;
        packet.Slot = slot;
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendShipLooks(EnbShipData* ship)
    {
        EnbShipLooksPacket packet;
        EnbShipLooksPacket.Construct(&packet, (uint)StartId1138, ship);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendGadgetControl(int action, byte* name)
    {
        EnbGadgetDonePacket packet;
        EnbGadgetDonePacket.Construct(&packet, PlayerObjectId, action, name);
        SendPacket(&packet.Base);
    }

    private static readonly byte* s_sendTriggers = EnbInternedText.Intern("ClientSendUITriggers"u8);

    // 00744560: only while the server wants to hear it.
    void IEnbInterfaceClient.SendUiTrigger(int what)
    {
        EnbAuxDataName name = default;
        name.Construct(s_sendTriggers);
        var wanted = EnbAuxDataTrees.FindValidValue<int>(LocalPlayer.Player, &name);
        if (wanted != null && wanted->Value > 0) SendNumber(EnbIdAndNumberPacket.TriggerTable, PlayerObjectId, (uint)what);
    }

    // 005833A5. Not in retail: without a radar nothing; its button asks the radar first and stops there (line 0x64F).
    void IEnbInterfaceClient.SendWarp()
    {
        if (MainView1354?.Radar80 is not EnbRadarSystem radar) return;
        EnbWarpPacket packet;
        fixed (EnbObjectIdList* way = &radar.Warp40.List) EnbWarpPacket.Construct(&packet, (uint)StartId1138, way);
        SendPacket(&packet.Base);
        EnbWarpPacket.Destruct(&packet);
        OwnWarpRoute?.Sent();
        OwnWarpPlan?.Sent();
    }

    /// <summary>The packet 0xA3 as 0056B700, 005C9580 and 005910D0 make it: a player, a channel, a text; none is an empty one.</summary>
    void IEnbInterfaceClient.SendChatRequest(int what, byte* player, byte* channel, byte* text, EnbClientAvatarObject? speaker)
    {
        EnbChatRequestPacket packet;
        EnbChatRequestPacket.Construct(&packet, what, (uint)StartId1138);
        if (player != null) packet.Text14.Assign(player);
        if (channel != null) packet.Text24.Assign(channel);
        if (text != null) packet.Text34.Assign(text);
        if (speaker != null)
        {
            packet.Entries44 = speaker.FE8.Data();
            packet.EntriesSize48 = speaker.FE8.Length();
        }
        SendPacket(&packet.Base);
        EnbChatRequestPacket.Destruct(&packet);
    }

    /// <summary>00744762: the server hears that another view is shown.</summary>
    protected virtual void SendViewNew() => ((IEnbInterfaceClient)this).SendChatRequest(0x1E, null, null, null);

    // 0056AFA2 on: the person has the entries in its stream, and they go out; what it does comes back with 0x5F.
    void IEnbInterfaceClient.PlayEmote00781760(EnbClientAvatarObject person, byte* command)
    {
        person.ReadLine(command);
        EnbPersonSaysPacket packet;
        EnbPersonSaysPacket.Construct(&packet, PlayerObjectId, person.FE8.Data(), person.FE8.Length(), 1, null);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendLine(byte* text, int kind, byte* other)
    {
        EnbPlayerLinePacket packet;
        EnbPlayerLinePacket.Construct(&packet, PlayerObjectId, text, (byte)kind, other);
        SendPacket(&packet.Base);
    }

    /// <summary>In 0074F5C0 and 00750800: the answer to an action of 0xBE.</summary>
    public void SendActionAnswer(uint action, bool yes)
    {
        EnbActionAnswerPacket packet;
        EnbActionAnswerPacket.Construct(&packet, PlayerObjectId, action, yes);
        SendPacket(&packet.Base);
    }

    // The laboratory and the missions: all with the id of the start.
    void IEnbInterfaceClient.SendManufacturingMode(int mode) => SendTurned(EnbIdAndTurnedNumberPacket.LabModeTable, mode);
    void IEnbInterfaceClient.SendManufactureAction(int action) => SendTurned(EnbIdAndTurnedNumberPacket.LabActionTable, action);
    void IEnbInterfaceClient.SendRefineryItem(int item) => SendNumber(EnbIdAndNumberPacket.RefineryTable, (uint)StartId1138, (uint)item);
    void IEnbInterfaceClient.SendManufacturingCategory(int category) => SendTurned(EnbIdAndTurnedNumberPacket.CategoryTable, category);
    void IEnbInterfaceClient.SendManufactureItem(int item) => SendTurned(EnbIdAndTurnedNumberPacket.ItemTable, item);
    void IEnbInterfaceClient.SendMissionForfeit(int mission) => SendTurned(EnbIdAndTurnedNumberPacket.ForfeitTable, mission);
    void IEnbInterfaceClient.SendMissionDismissal(int mission) => SendTurned(EnbIdAndTurnedNumberPacket.ClearTable, mission);

    void IEnbInterfaceClient.SendTechLevelFilter(bool shown, uint levels)
    {
        EnbFormulaFilterPacket packet;
        EnbFormulaFilterPacket.Construct(&packet, (uint)StartId1138, shown, levels);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendGuildLeaderAnswer(byte* name, bool yes)
    {
        EnbGuildLeaderAnswerPacket packet;
        EnbGuildLeaderAnswerPacket.Construct(&packet, (uint)StartId1138, name, yes);
        SendPacket(&packet.Base);
        EnbGuildLeaderAnswerPacket.Destruct(&packet);
    }

    void IEnbInterfaceClient.SendGuildAction(int action, byte* name)
    {
        EnbGuildActionPacket packet;
        EnbGuildActionPacket.Construct(&packet, action, (uint)StartId1138, name);
        SendPacket(&packet.Base);
        EnbGuildActionPacket.Destruct(&packet);
    }

    void IEnbInterfaceClient.SendGuildRecruitAnswer(bool yes)
    {
        EnbIdAndBytePacket packet;
        EnbIdAndBytePacket.Construct(&packet, EnbIdAndBytePacket.RecruitTable, (uint)StartId1138, yes ? (byte)1 : (byte)0);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendGuildRanksRequest() => SendId(EnbIdPacket.RankNamesTable);

    void IEnbInterfaceClient.SendBonusPoints(int points)
    {
        EnbIdPacket packet;
        EnbIdPacket.Construct(&packet, EnbIdPacket.PointsTable, (uint)points);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendMasterList(bool second, uint id, byte* line, bool ends)
    {
        EnbMasterListPacket packet;
        EnbMasterListPacket.Construct(&packet, second ? EnbMasterListPacket.SecondTable : EnbMasterListPacket.FirstTable, id, line, ends);
        SendPacket(&packet.Base);
        EnbMasterListPacket.Destruct(&packet);
    }

    // For windows that come later; which one, its member in IEnbInterfaceClient says.
    void IEnbInterfaceClient.SendTargetsTarget(uint target) => SendNumber(EnbIdAndNumberPacket.GroupTargetTable, PlayerObjectId, target);
    void IEnbInterfaceClient.SendGroupRequest(uint target, int what) => SendTwo(EnbIdAndTwoNumbersPacket.GroupTable, (int)target, what);
    void IEnbInterfaceClient.SendTrainSkill(int skill) => SendTwo(EnbIdAndTwoNumbersPacket.TrainTable, 1, skill);
    void IEnbInterfaceClient.SendAbility(int ability) => SendTwo(EnbIdAndTwoNumbersPacket.AbilityTable, 0, ability);
    void IEnbInterfaceClient.SendRoomChange(int to, int from) => SendTwo(EnbIdAndTwoNumbersPacket.RoomTable, Math.Max(to, -1), Math.Max(from, -1));

    void IEnbInterfaceClient.SendPlayerActionByName(int action, byte* name, int value)
    {
        EnbNamedActionPacket packet;
        EnbNamedActionPacket.Construct(&packet, PlayerObjectId, (sbyte)action, name, value);
        SendPacket(&packet.Base);
        EnbNamedActionPacket.Destruct(&packet);
    }

    void IEnbInterfaceClient.SendOption(int what, bool on)
    {
        EnbGroupFinderPacket packet;
        EnbGroupFinderPacket.Construct(&packet, PlayerObjectId, what, on);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendTalkAction(byte answer)
    {
        EnbIdAndBytePacket packet;
        EnbIdAndBytePacket.Construct(&packet, EnbIdAndBytePacket.TalkTable, (uint)StartId1138, answer);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendAvatarLooks(EnbClientAvatarData looks)
    {
        EnbAvatarLooksPacket packet;
        EnbAvatarLooksPacket.Construct(&packet, (uint)StartId1138, looks);
        SendPacket(&packet.Base);
        EnbAvatarLooksPacket.Destruct(&packet);
    }

    void IEnbInterfaceClient.SendPetition(int kind, byte* subject, byte* text, byte* players)
    {
        EnbPetitionPacket packet;
        EnbPetitionPacket.Construct(&packet, ShipObjectId, kind, subject, text, players);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendStationPlace(int room, float heading, System.Numerics.Vector3 place, int doing)
    {
        EnbStationPlacePacket packet;
        EnbStationPlacePacket.Construct(&packet, PlayerObjectId, Math.Max(room, -1), heading, place, doing);
        SendPacket(&packet.Base);
    }

    void IEnbInterfaceClient.SendShipEmote(int kind)
    {
        EnbShipEmotePacket packet;
        EnbShipEmotePacket.Construct(&packet, PlayerObjectId, kind);
        SendPacket(&packet.Base);
    }

    // 0074BB50: when he is leaving already, the chat says where he goes now. The server hears it each time; it lets him go with 0xBA (LogOff).
    void IEnbInterfaceClient.LogOff0074BB50(int kind)
    {
        if (LogoffKind138C != 0)
        {
            var text = kind switch { 1 => "Logging off to desktop."u8, 2 => "Logging off to login screen."u8, 3 => "Logging off to character selection."u8, _ => default };
            if (!text.IsEmpty) AddChatMessage(0x13, text, false);
        }
        if (Connection1124 != null) SendLogoff();
        LogoffKind138C = kind;
    }

    private void SendLogoff()
    {
        EnbLogoffPacket packet;
        EnbLogoffPacket.Construct(&packet, (uint)StartId1138);
        SendPacket(&packet.Base);
    }

    private void SendTwo(EnbPacketVt* table, int first, int second)
    {
        EnbIdAndTwoNumbersPacket packet;
        EnbIdAndTwoNumbersPacket.Construct(&packet, table, PlayerObjectId, first, second);
        SendPacket(&packet.Base);
    }

    private void SendTurned(EnbPacketVt* table, int value)
    {
        EnbIdAndTurnedNumberPacket packet;
        EnbIdAndTurnedNumberPacket.Construct(&packet, table, (uint)StartId1138, (uint)value);
        SendPacket(&packet.Base);
    }

    private void SendNumber(EnbPacketVt* table, uint id, uint value)
    {
        EnbIdAndNumberPacket packet;
        EnbIdAndNumberPacket.Construct(&packet, table, id, value);
        SendPacket(&packet.Base);
    }

    private void SendByte(EnbPacketVt* table, byte value)
    {
        EnbIdAndBytePacket packet;
        EnbIdAndBytePacket.Construct(&packet, table, PlayerObjectId, value);
        SendPacket(&packet.Base);
    }

    private void SendId(EnbPacketVt* table)
    {
        EnbIdPacket packet;
        EnbIdPacket.Construct(&packet, table, PlayerObjectId);
        SendPacket(&packet.Base);
    }
}
