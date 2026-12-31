using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

/// <summary>0x17 Request_Target (constructor 008A7EA0, table 00B0BCF0): the player wants that object as the target, or none.</summary>
public unsafe struct EnbRequestTargetPacket
{
    public EnbPacket Base;
    public uint Player;                 // +0x0C
    public uint Target;                 // +0x10: 0 for none

    public static readonly EnbPacketVt* Table = EnbSentPacket.MakeTable(typeof(EnbRequestTargetPacket), &MakeEnvelope, &BodySize);

    public static void Construct(EnbRequestTargetPacket* self, uint player, uint target)
    {
        EnbPacketBase.Construct(&self->Base);
        self->Player = player;
        self->Target = target;
        self->Base.Vt = Table;
    }

    /// <summary>008A7FE0.</summary>
    private static EnbPacketEnvelope* MakeEnvelope(EnbPacket* packet)
    {
        var self = (EnbRequestTargetPacket*)packet;
        var to = EnbPacketEnvelope.Create(packet, 0x17);
        EnbPacketWriter.Bytes(to, &self->Player, 4);
        EnbPacketWriter.Bytes(to, &self->Target, 4);
        return to;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008A80B0
}
