using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>The slots every packet class has, in retail's order (base table 00AEDE88). A family of classes adds its own behind
/// them, from +0x28. The functions of the base are in EnbNext.Engine (EnbPacketBase).</summary>
public unsafe struct EnbPacketVt
{
    /// <summary>+0x00: the scalar deleting destructor; frees when bit 0 is set.</summary>
    public delegate*<EnbPacket*, byte, void*> ScalarDeletingDestructor;
    /// <summary>+0x04: a new envelope on the heap with the packet written into it; the caller frees it.</summary>
    public delegate*<EnbPacket*, EnbPacketEnvelope*> MakeEnvelope;
    /// <summary>+0x08: Process_Packet. The argument is the client, a class of EnbNext.Engine. False: not now, the packet stays
    /// the next one.</summary>
    public delegate*<EnbPacket*, object, bool> ProcessPacket;
    /// <summary>+0x0C: the bytes of the body.</summary>
    public delegate*<EnbPacket*, int> GetBodySize;
    /// <summary>+0x10: the packet as text for the log: into (buffer, room), answers the length.</summary>
    public delegate*<EnbPacket*, byte*, int, int> FormatText;
    /// <summary>+0x14.</summary>
    public delegate*<EnbPacket*, int> Slot14;
    /// <summary>+0x18: -1 in the base.</summary>
    public delegate*<EnbPacket*, int> Slot18;
    /// <summary>+0x1C: 0 in the base.</summary>
    public delegate*<EnbPacket*, int> Slot1C;
    /// <summary>+0x20: true in the base.</summary>
    public delegate*<EnbPacket*, bool> Slot20;
    /// <summary>+0x24: false in the base.</summary>
    public delegate*<EnbPacket*, bool> Slot24;
}

/// <summary>What every packet object starts with. It lies on the retail heap; the fields of its class follow.</summary>
public unsafe struct EnbPacket
{
    /// <summary>+0x00.</summary>
    public EnbPacketVt* Vt;
    /// <summary>+0x04: the connection it came from (an <c>EnbConnection</c>), 0 for one the client made.</summary>
    public void* Connection;
    /// <summary>+0x08: 00BF4128, counted up for every packet object.</summary>
    public uint Id;

    /// <summary>delete packet: vt+0(1); nothing for null.</summary>
    public static void Delete(EnbPacket* packet)
    {
        if (packet != null) packet->Vt->ScalarDeletingDestructor(packet, 1);
    }
}

/// <summary>A packet as it goes over the line (0x22C bytes): a 4-byte header and the buffer with the body. The send path gets a new
/// one from the packet's vt+4; a received frame gets one on the stack (008696C0).</summary>
public unsafe struct EnbPacketEnvelope
{
    /// <summary>+0x00: the body and these 4 bytes.</summary>
    public short Size;
    /// <summary>+0x02.</summary>
    public short Opcode;
    /// <summary>+0x04.</summary>
    public EnbByteBuffer Buffer;
    /// <summary>+0x20, +0x24, +0x28, +0x29: used by the UDP connection only; not set by a constructor.</summary>
    public uint Udp20, Udp24;
    public byte Udp28, Udp29;
    /// <summary>+0x2A: a name for the log; not set by a constructor.</summary>
    public fixed byte Name[0x202];

    /// <summary>The start of every vt+4 (0089D9C0 and its like): the envelope, its buffer as large as the body, growing by
    /// 0x400.</summary>
    public static EnbPacketEnvelope* Create(EnbPacket* packet, short opcode)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbPacketEnvelope>();
        int size = packet->Vt->GetBodySize(packet);
        self->Buffer.Construct(size, 0x400);
        self->Opcode = opcode;
        self->Size = (short)(size + 4);
        return self;
    }

    /// <summary>00823550, then FreeMemory; nothing for null. Not in retail: what holds a name or a ticket (0x02, 0x35, 0x6D, 0x72, 0x77) is cleared first.</summary>
    public static void Delete(EnbPacketEnvelope* self)
    {
        if (self == null) return;
        if (self->Opcode is 0x02 or 0x35 or 0x6D or 0x72 or 0x77 && self->Buffer.Data != null)
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(new Span<byte>(self->Buffer.Data, self->Buffer.Capacity));
        self->Buffer.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }
}
