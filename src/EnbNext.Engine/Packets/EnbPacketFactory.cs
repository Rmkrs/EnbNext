using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The packet factory of client.exe (packets/pk.cpp): from a frame to the object of its opcode's class.</summary>
public static unsafe class EnbPacketFactory
{
    /// <summary>Gives the stream connection its way from a frame to a packet; once, before the client makes a connection.</summary>
    public static void Install() => EnbStreamConnection.PacketFromFrame = &FromFrame;

    /// <summary>Not in the original client: of the last frame a packet was made of, for the file about a client that stands still; -1: none yet.</summary>
    public static int LastOpcode { get; private set; } = -1;

    /// <summary>008696C0: an envelope on the stack over the frame (4 header bytes, then the body), and the factory. The frame is
    /// the caller's.</summary>
    public static EnbPacket* FromFrame(byte* frame)
    {
        var envelope = View(frame);
        LastOpcode = envelope.Opcode;
        EnbFrameTexts.Begin(frame);
        var packet = Create(&envelope);
        EnbFrameTexts.Made(envelope.Buffer.Position);
        envelope.Buffer.Destruct();
        return packet;
    }

    internal static EnbPacketEnvelope View(byte* frame)
    {
        EnbPacketEnvelope envelope = default;
        envelope.Buffer.ConstructView(frame + 4, 1, 0x400, false);
        envelope.Size = *(short*)frame;
        envelope.Opcode = *(short*)(frame + 2);
        envelope.Buffer.SetSize(envelope.Size - 4);
        envelope.Buffer.BlockEnd = frame + BlockBytes((uint)envelope.Size);
        return envelope;
    }

    /// <summary>The bytes a frame of <paramref name="size"/> has in its heap block: a small block is that of its size class
    /// (009DAE10), less the 4 header bytes.</summary>
    private static uint BlockBytes(uint size)
    {
        uint total = size + 4;
        return total < 0x800 ? ((total >> 4) + 1) * 16 - 4 : size;
    }

    /// <summary>00869790: by the opcode as a signed short. An opcode without a class is reported and has no packet, which the
    /// caller cannot tell from "nothing there": the frame is gone and the client's loop ends until the next one.</summary>
    public static EnbPacket* Create(EnbPacketEnvelope* envelope)
    {
        switch (envelope->Opcode)
        {
            case 0x04: return EnbCreatePacket.Create(envelope);
            case 0x05: return EnbStartPacket.Create(envelope);
            case 0x07: return EnbRemovePacket.Create(envelope);
            case 0x26: return EnbChangeBaseAssetPacket.Create(envelope);
            case 0x37: return EnbClientAvatarPacket.Create(envelope);
            case 0x38: return EnbSplinePacket.Create(envelope);
            case 0x47: return EnbClientShipPacket.Create(envelope);
            case 0x4A: return EnbCreateAttachmentPacket.Create(envelope);
            case 0x08: return EnbSimplePositionPacket.Create(envelope);
            case 0x3E: return EnbAdvancedPositionPacket.Create(envelope);
            case 0x3F: return EnbPlanetPositionPacket.Create(envelope);
            case 0x40: return EnbConstantPositionPacket.Create(envelope);
            case 0x41: return EnbFormationPositionPacket.Create(envelope);
            case 0x46: return EnbComponentPositionPacket.Create(envelope);
            case 0x61: return EnbAvatarDescriptionPacket.Create(envelope);
            case 0xB4: return EnbSubPartsPacket.Create(envelope);
            case 0x09: return EnbObjectEffectPacket.Create(envelope);
            case 0x0A: return EnbPointEffectPacket.Create(envelope);
            case 0x0F: return EnbRemoveEffectPacket.Create(envelope);
            case 0x2F: return EnbInitRenderStatePacket.Create(envelope);
            case 0x30: return EnbRenderStatePacket.Create(envelope, EnbRenderStatePacket.ActivateTable);
            case 0x31: return EnbRenderStatePacket.Create(envelope, EnbRenderStatePacket.ActivateNextOnceTable);
            case 0x32: return EnbRenderStatePacket.Create(envelope, EnbRenderStatePacket.DeactivateTable);
            case 0x64: return EnbDamagePacket.Create(envelope);
            case 0x0B: return EnbObjectToObjectEffectPacket.Create(envelope);
            case 0x0C: return EnbObjectToEffectEffectPacket.Create(envelope);
            case 0x0D: return EnbObjectToPointEffectPacket.Create(envelope);
            case 0x0E: return EnbDurationLinkedEffectPacket.Create(envelope);
            case 0x10: return EnbDecalPacket.Create(envelope);
            case 0x11: return EnbColorizationPacket.Create(envelope);
            case 0xB2: return EnbNameDecalPacket.Create(envelope);
            case 0x1B: return EnbAuxDataPacket.Create(envelope, EnbAuxDataPacket.Table);
            case 0x1C: return EnbAuxDataPacket.Create(envelope, EnbAuxDataPacket.PlayerVarTable);
            case 0x25: return EnbItemBasePacket.Create(envelope);
            case 0x89: return EnbRelationshipPacket.Create(envelope);
            case 0x8A: return EnbReactionUpdatePacket.Create(envelope);
            case 0x8B: return EnbAttackingUpdatePacket.Create(envelope);
            case 0x19: return EnbSetTargetPacket.Create(envelope);
            case 0x97: return EnbGalaxyMapPacket.Create(envelope);
            case 0x99: return EnbNavigationPacket.Create(envelope);
            case 0x9A: return EnbNavigationDeletePacket.Create(envelope);
            case 0x9C: return EnbWarpIndexPacket.Create(envelope);
            case 0x1D: return EnbMessageStringPacket.Create(envelope, EnbMessageStringPacket.Table);
            case 0x1E: return EnbMessageStringPacket.Create(envelope, EnbMessageStringPacket.GroupTable);
            case 0x20: return EnbMessageLinePacket.Create(envelope, EnbMessageLinePacket.PriorityTable);
            case 0x21: return EnbMessageLinePacket.Create(envelope, EnbMessageLinePacket.QueueTable);
            case 0x22: return EnbMessageLinePacket.Create(envelope, EnbMessageLinePacket.PushTable);
            case 0x23: return EnbSuperLinePacket.Create(envelope);
            case 0x24: return EnbClearMessageLinePacket.Create(envelope);
            case 0x5F: return EnbMessageChatPacket.Create(envelope);
            case 0x60: return EnbMessageTimePacket.Create(envelope);
            case 0x62: return EnbDialogPacket.Create(envelope);
            case 0xA2: return EnbNotifyEmotePacket.Create(envelope);
            case 0xA5: return EnbChatEventPacket.Create(envelope);
            case 0xB7: return EnbNoteListPacket.Create(envelope);
            case 0xB8: return EnbNoteContentPacket.Create(envelope);
            case 0xA4: return EnbChatListPacket.Create(envelope);
            case 0xA6: return EnbChatErrorPacket.Create(envelope);
            case 0xBD: return EnbCtaResponsePacket.Create(envelope);
            case 0xBE: return EnbConfirmedActionOfferPacket.Create(envelope);
            case 0xBF: return EnbConfirmedActionTimeoutPacket.Create(envelope);
            case 0x2A: return EnbSetZBandPacket.Create(envelope);
            case 0x2B: return EnbSetBBoxPacket.Create(envelope);
            case 0x34: return EnbSetClientTimePacket.Create(envelope);
            case 0x36: return EnbClientRedirectPacket.Create(envelope);
            case 0x3A: return EnbServerHandoffPacket.Create(envelope);
            case 0x3C: return EnbSetClientTypePacket.Create(envelope);
            case 0x42: return EnbServerParametersPacket.Create(envelope);
            case 0x4C: return EnbModeChangePacket.Create(envelope);
            case 0x4F: return EnbStarbaseSetPacket.Create(envelope);
            case 0x50: return EnbStarbaseTowPacket.Create(envelope);
            case 0x92: return EnbCameraControlPacket.Create(envelope);
            case 0xBA: return EnbLogoffConfirmationPacket.Create(envelope);
            case 0x1F: return EnbTradePacket.Create(envelope);
            case 0x52: return EnbLoungeNpcPacket.Create(envelope);
            case 0x53: return EnbFindMemberPacket.Create(envelope);
            case 0x54: return EnbTalkTreePacket.Create(envelope);
            case 0x56: return EnbTalkTreeActionPacket.Create(envelope);
            case 0x59: return EnbHullUpgradePacket.Create(envelope);
            case 0x5B: return EnbVerbListPacket.Create(envelope);
            case 0x5C: return EnbVerbUpdatePacket.Create(envelope);
            case 0x66: return EnbOpenInterfacePacket.Create(envelope);
            case 0x67: return EnbGadgetPacket.Create(envelope);
            case 0x69: return EnbClickIndicatorPacket.Create(envelope);
            case 0x6A: return EnbSoundPacket.Create(envelope);
            case 0x6B: return EnbSoundCommandPacket.Create(envelope);
            case 0x7F: return EnbManufactureSetPacket.Create(envelope);
            case 0x8C: return EnbLootHulkPermissionPacket.Create(envelope);
            case 0x91: return EnbRescueConfirmationPacket.Create(envelope);
            case 0x81: return EnbRecustomizeShipStartPacket.Create(envelope);
            case 0x83: return EnbRecustomizeAvatarStartPacket.Create(envelope);
            case 0x85: return EnbRecustomizeAvatarUpdatePacket.Create(envelope);
            case 0x90: return EnbIncapacitanceDetailsPacket.Create(envelope);
            case 0x93: return EnbJobListPacket.Create(envelope);
            case 0x94: return EnbJobDescriptionPacket.Create(envelope);
            case 0x95: return EnbJobDeletePacket.Create(envelope);
            case 0x96: return EnbJobAcceptReplyPacket.Create(envelope);
            case 0x9E: return EnbStarbaseAvatarUpdatePacket.Create(envelope);
            case 0xA0: return EnbStarbaseRoomUpdatePacket.Create(envelope);
            case 0xE9: return EnbReferralPointsPacket.Create(envelope);
            case 0xC8: return EnbGuildRecruitConfirmPacket.Create(envelope);
            case 0xCC: return EnbGuildSimplePacket.Create(envelope);
            case 0xD0: return EnbGuildMessagePacket.Create(envelope);
            case 0xD2: return EnbGuildPermissionsPacket.Create(envelope);
            case 0xD3: return EnbGuildRankNamesPacket.Create(envelope);
            case 0xD8: return EnbGuildRenameConfirmPacket.Create(envelope);
            case 0xEA: return EnbGameMasterTextsPacket.CreateInventory(envelope);
            case 0xEB: return EnbGameMasterTextsPacket.CreateMissionLog(envelope);
            case 0x01: return EnbVersionResponsePacket.Create(envelope);
            case 0x6F: return EnbGlobalTicketPacket.Create(envelope);
            case 0x70: return EnbGlobalAvatarListPacket.Create(envelope);
            case 0x75: return EnbGlobalErrorPacket.Create(envelope);
            case 0x76: return EnbGlobalLoginPacket.Create(envelope);
            case 0x78: return EnbSetReferrerResponsePacket.Create(envelope);
        }
        var stub = EnbClientStubPacket.Find(envelope->Opcode);
        if (stub != null) return EnbClientStubPacket.Create(envelope, stub);
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00BB2E60, 0x436);
        return null;
    }
}

/// <summary>The 149 classes whose Process_Packet is one of the functions 00867AA0 .. 00869660 (packets/clientstub.cpp): packets
/// that the client only sends, or never gets. Such a function reports its line and answers true, so the packet is dropped. In
/// retail each has a class with fields of its own; nothing reads those on this side, so one class stands for all here, without
/// them. The classes the client sends come with their writers (chunk 13).</summary>
public unsafe struct EnbClientStubPacket
{
    /// <summary>An opcode, the line its function reports, and the body size of its class (vt+0xC), -1 when that depends on
    /// the fields.</summary>
    public readonly struct Entry(short opcode, short line, short bodySize)
    {
        public readonly short Opcode = opcode, Line = line, BodySize = bodySize;
    }

    private static readonly Entry[] s_entries =
    [
        new(0x00, 275, 8), new(0x02, 14, -1), new(0x03, 20, 4), new(0x06, 29, 4), new(0x12, 32, 8), new(0x13, 35, 8),
        new(0x14, 38, 5), new(0x15, 41, 5), new(0x16, 41, 5), new(0x17, 50, 8), new(0x18, 257, 8), new(0x1A, 47, 12),
        new(0x27, 53, 24), new(0x28, 56, 21), new(0x29, 59, 11), new(0x2C, 65, 16), new(0x2D, 68, -1), new(0x2E, 272, 9),
        new(0x33, 62, -1), new(0x35, 158, -1), new(0x3B, 161, 10), new(0x3D, 77, 0), new(0x43, 80, 48), new(0x44, 17, 4),
        new(0x45, 83, 0), new(0x48, 104, -1), new(0x49, 110, 85), new(0x4B, 89, 8), new(0x4D, 254, 77), new(0x4E, 92, 9),
        new(0x51, 98, 8), new(0x55, 95, 5), new(0x57, 71, 12), new(0x58, 74, 12), new(0x5A, 101, 12), new(0x5D, 44, 6),
        new(0x5E, 194, -1), new(0x63, 197, -1), new(0x65, 230, 8), new(0x68, 200, -1), new(0x6C, 251, 16), new(0x6D, 233, -1),
        new(0x6E, 248, 4), new(0x71, 239, 4), new(0x72, 236, -1), new(0x73, 242, 87), new(0x74, 245, 85), new(0x77, 449, -1),
        new(0x79, 203, 8), new(0x7A, 206, 8), new(0x7B, 209, 8), new(0x7C, 212, 8), new(0x7D, 215, 12), new(0x7E, 218, 8),
        new(0x80, 221, 9), new(0x82, 455, -1), new(0x84, 458, -1), new(0x86, 224, 8), new(0x87, 227, 8), new(0x88, 260, -1),
        new(0x8D, 263, 4), new(0x8E, 266, 5), new(0x8F, 269, 4), new(0x98, 299, -1), new(0x9B, 278, -1), new(0x9D, 281, 28),
        new(0x9F, 284, 12), new(0xA1, 296, 8), new(0xA3, 302, -1), new(0xA7, 305, -1), new(0xA8, 320, -1), new(0xA9, 308, -1),
        new(0xAA, 311, 8), new(0xAB, 314, -1), new(0xAC, 317, -1), new(0xAD, 329, -1), new(0xAE, 332, 24), new(0xAF, 335, 8),
        new(0xB0, 338, -1), new(0xB1, 341, -1), new(0xB3, 287, -1), new(0xB5, 290, 73), new(0xB6, 293, 77), new(0xB9, 23, 4),
        new(0xBB, 26, 0), new(0xBC, 323, 12), new(0xC0, 326, 12), new(0xC1, 398, -1), new(0xC2, 353, 16), new(0xC3, 377, -1),
        new(0xC4, 356, -1), new(0xC5, 359, -1), new(0xC6, 362, -1), new(0xC7, 365, -1), new(0xC9, 368, 5), new(0xCA, 371, -1),
        new(0xCB, 344, -1), new(0xCD, 347, -1), new(0xCE, 350, -1), new(0xCF, 374, -1), new(0xD1, 380, 24), new(0xD4, 383, 4),
        new(0xD5, 389, -1), new(0xD6, 386, 8), new(0xD7, 392, -1), new(0xD9, 395, -1), new(0xDA, 401, 85), new(0xDB, 404, 85),
        new(0xDC, 407, -1), new(0xDD, 428, -1), new(0xDE, 431, -1), new(0xDF, 416, -1), new(0xE0, 419, -1),
        new(0xE1, 422, -1), new(0xE2, 425, -1), new(0xE3, 434, 16), new(0xE4, 437, 16), new(0xE5, 440, 12),
        new(0xE6, 410, -1), new(0xE7, 413, -1), new(0xE8, 452, 4), new(0xEC, 443, -1), new(0xED, 446, -1),
        new(0x1388, 164, 528), new(0x1389, 167, 536), new(0x138A, 170, 8), new(0x138B, 173, 8), new(0x138C, 176, 8),
        new(0x138D, 179, -1), new(0x138E, 182, -1), new(0x1391, 185, -1), new(0x1392, 188, -1), new(0x1393, 191, 0),
        new(0x7530, 86, 4), new(0x7531, 125, 0), new(0x7535, 116, -1), new(0x7536, 119, 4), new(0x7538, 122, -1),
        new(0x7539, 137, 4), new(0x753A, 140, 52), new(0x753C, 143, -1), new(0x753E, 131, -1), new(0x753F, 134, 0),
        new(0x7540, 128, -1), new(0x7541, 155, -1), new(0x7545, 113, -1), new(0x7547, 146, 0), new(0x7549, 149, 4),
        new(0x754B, 152, 0),
    ];

    // The entries by opcode never change and never move: a copy beside the class's table.
    private static readonly Entry* s_table = CopyEntries();

    public EnbPacket Base;
    /// <summary>The line of its class.</summary>
    public short Line;
    /// <summary>What vt+0xC answers.</summary>
    public short BodySize;

    /// <summary>The tables of the classes, one for all.</summary>
    public static readonly EnbPacketVt* Table = MakeTable();

    /// <summary>How many classes there are.</summary>
    public static int Count => s_entries.Length;

    private static Entry* CopyEntries()
    {
        var copy = (Entry*)System.Runtime.CompilerServices.RuntimeHelpers.AllocateTypeAssociatedMemory(
            typeof(EnbClientStubPacket), s_entries.Length * sizeof(Entry));
        s_entries.CopyTo(new Span<Entry>(copy, s_entries.Length));
        return copy;
    }

    private static EnbPacketVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketVt>(typeof(EnbClientStubPacket));
        EnbPacketBase.FillTable(table);
        table->ProcessPacket = &Process;
        table->GetBodySize = &GetBodySize;
        return table;
    }

    /// <summary>The entry of an opcode, or null. The entries lie in the order of their opcodes.</summary>
    public static Entry* Find(short opcode)
    {
        int low = 0, high = s_entries.Length - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            if (s_table[middle].Opcode == opcode) return s_table + middle;
            if (s_table[middle].Opcode < opcode) low = middle + 1;
            else high = middle - 1;
        }
        return null;
    }

    /// <summary>The constructor of such a class. A body size that its fields would give is that of the frame.</summary>
    public static EnbPacket* Create(EnbPacketEnvelope* envelope, Entry* entry)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbClientStubPacket>();
        EnbPacketBase.Construct(&self->Base);
        self->Base.Vt = Table;
        self->Line = entry->Line;
        self->BodySize = entry->BodySize >= 0 ? entry->BodySize : (short)envelope->Buffer.Length;
        return &self->Base;
    }

    /// <summary>00867AA0 and the others.</summary>
    private static bool Process(EnbPacket* self, object client)
    {
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00BB2DE4, ((EnbClientStubPacket*)self)->Line);
        return true;
    }

    private static int GetBodySize(EnbPacket* self) => ((EnbClientStubPacket*)self)->BodySize;
}
