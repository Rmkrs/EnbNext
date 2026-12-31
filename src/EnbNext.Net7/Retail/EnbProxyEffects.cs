using System.Runtime.InteropServices;

namespace EnbNext.Net7.Retail;

// The timed effects of net7proxy.exe (its object 0044E630): 30 places for the effects 0x0009 and 0x000B that end or begin at a time.
// The server gives an effect a duration; the proxy takes it away from the client when that is over, or holds it back until it begins.
internal sealed unsafe partial class EnbProxy
{
    private const int EffectSlots = 30, EffectGroup = 10;

    /// <summary>0x1C bytes in the proxy.</summary>
    private struct EffectSlot
    {
        public int Effect;          // +0x00: 0 is a free place
        public int Second;          // +0x04: the target of a 0x000B, 0 for a 0x0009
        public int First;           // +0x08: the object, or the source
        public short Definition;    // +0x0C: 0 is nothing to look at for the tick
        public short OffsetA;       // +0x0E: times 8
        public short OffsetB;       // +0x10
        public short Duration;      // +0x12: only a 0x000B writes it
        public uint Expiry;         // +0x14
        public uint Begin;          // +0x18: 0 when nothing waits
    }

    private EffectSlot* _effects = (EffectSlot*)NativeMemory.AllocZeroed(EffectSlots, (nuint)sizeof(EffectSlot));
    private int _effectGroup;       // +0x34C

    private void FreeEffects()
    {
        NativeMemory.Free(_effects);
        _effects = null;
    }

    /// <summary>The handoff. The proxy keeps them, and tells the client of the new sector of an effect of the old one; see <see cref="EndJobs"/>.</summary>
    private void EndEffects() => new Span<EffectSlot>(_effects, EffectSlots).Clear();

    /// <summary>How many places are taken.</summary>
    internal int TimedEffects
    {
        get
        {
            int count = 0;
            for (int i = 0; i < EffectSlots; i++)
                if (_effects[i].Effect != 0) count++;
            return count;
        }
    }

    private bool AdmitEffect(ushort opcode, byte* body, int count) =>
        opcode == 0x09 ? AdmitObjectEffect(new Fields(body, count)) : AdmitLinkedEffect(new Fields(body, count));

    /// <summary>00404490: a 0x0009. A duration of 32100 to 32200 is a delay of 0 to 100 quarters of a second instead: the effect is held
    /// back that long, and the time in the packet is moved on by it. A packet too short for its flags is passed on and not kept
    /// (the proxy reads on behind it).</summary>
    private bool AdmitObjectEffect(Fields f)
    {
        byte flags = f.Byte();
        int first = f.Int();
        short definition = (short)f.UShort();
        int effect = f.Int(), stamp = (flags & 2) != 0 ? f.Int() : 0;
        short duration = (flags & 4) != 0 ? (short)f.UShort() : (short)0;
        if ((flags & 8) != 0) f.Float();
        float a = (flags & 0x10) != 0 ? BitConverter.Int32BitsToSingle(f.Float()) : 0;
        float b = (flags & 0x20) != 0 ? BitConverter.Int32BitsToSingle(f.Float()) : 0;
        if (f.Short || duration <= 0) return true;
        uint now = Now;
        EffectSlot* slot = TakeEffectSlot();
        slot->Definition = definition;
        slot->OffsetA = ToShort(a);
        slot->OffsetB = ToShort(b);
        slot->Effect = effect;
        slot->First = first;
        slot->Second = 0;
        slot->Expiry = (uint)duration + 250 + now;
        slot->Begin = 0;
        if (duration is < 32100 or > 32200) return true;
        uint delay = (uint)(duration - 32100) * 250;
        slot->Begin = now + delay;
        slot->Expiry = (uint)stamp + delay;
        return false;
    }

    /// <summary>004046B0: a 0x000B. The widths it reads flags 8 to 0x80 with are the proxy's own, not client.exe's. Not kept: one with a
    /// name, one whose field of flag 0x800 is there and 0, one without a duration, one with a third offset of -1. A third offset above
    /// 0 is a delay in milliseconds.</summary>
    private bool AdmitLinkedEffect(Fields f)
    {
        ushort flags = f.UShort();
        int first = f.Int(), second = f.Int();
        short definition = (short)f.UShort();
        if (f.Byte() != 0) return true;
        int effect = (flags & 1) != 0 ? f.Int() : 0, stamp = (flags & 2) != 0 ? f.Int() : 0;
        short duration = (flags & 4) != 0 ? (short)f.UShort() : (short)0;
        if ((flags & 8) != 0) f.Int();
        if ((flags & 0x10) != 0) f.Byte();
        if ((flags & 0x20) != 0) f.Byte();
        if ((flags & 0x40) != 0) { f.Int(); f.Int(); f.Int(); }
        if ((flags & 0x80) != 0) f.Int();
        float x = (flags & 0x100) != 0 ? BitConverter.Int32BitsToSingle(f.Float()) : 0;
        float y = (flags & 0x200) != 0 ? BitConverter.Int32BitsToSingle(f.Float()) : 0;
        float z = (flags & 0x400) != 0 ? BitConverter.Int32BitsToSingle(f.Float()) : 0;
        if ((flags & 0x800) != 0 && BitConverter.Int32BitsToSingle(f.Float()) == 0) return true;
        if (f.Short || duration <= 0 || z == -1f) return true;
        uint now = Now;
        EffectSlot* slot = TakeEffectSlot();
        slot->Definition = definition;
        slot->OffsetA = ToShort(x * 8.0);
        slot->OffsetB = ToShort(y * 8.0);
        slot->Effect = effect;
        slot->First = first;
        slot->Second = second;
        slot->Expiry = (uint)duration + now;
        slot->Begin = 0;
        slot->Duration = duration;
        if (!(z > 0)) return true;
        uint delay = z >= 9223372036854775808f ? 0 : (uint)(long)z;     // FISTP to 64 bits, cut off; its low half
        slot->Begin = delay + now;
        slot->Expiry = delay + (uint)stamp;
        return false;
    }

    // _ftol2 (00417470): toward zero, the low 16 bits. With SSE2 it is CVTTSD2SI to 32 bits, and what does not fit them is 0x80000000, whose low
    // half is 0. (Without SSE2 the proxy takes 64 bits; no PC that runs it is that old.)
    private static short ToShort(double value) => value is > -2147483649.0 and < 2147483648.0 ? (short)(int)value : (short)0;

    /// <summary>00404410: the first free place, else the one that ends first; that effect is taken from the client now.</summary>
    private EffectSlot* TakeEffectSlot()
    {
        int first = 0;
        uint expiry = uint.MaxValue;
        for (int i = 0; i < EffectSlots; i++)
        {
            if (_effects[i].Effect == 0) return _effects + i;
            if (_effects[i].Expiry >= expiry) continue;
            first = i;
            expiry = _effects[i].Expiry;
        }
        int effect = _effects[first].Effect;
        SendToClient(0x0F, &effect, 4);
        return _effects + first;
    }

    /// <summary>004049F0: a third of the places, the thirds in turn, at each pass of the proxy's main loop. Without a client
    /// everything waits. The times are compared without a sign.</summary>
    private void TickEffects()
    {
        uint now = Now;
        EffectSlot* end = _effects + (_effectGroup + 1) * EffectGroup;
        for (EffectSlot* slot = end - EffectGroup; slot < end; slot++)
        {
            if (slot->Definition == 0 || Line == null) continue;
            if (slot->Begin == 0 || now <= slot->Begin)
            {
                if (slot->Begin != 0 || slot->Expiry >= now) continue;
                int effect = slot->Effect;
                SendToClient(0x0F, &effect, 4);
                *slot = default;
            }
            else if (slot->Second < 1)
            {
                SendObjectEffect(slot);         // the proxy does not take this one away again
                *slot = default;
            }
            else
            {
                SendLinkedEffect(slot);
                slot->Begin = 0;
                slot->Expiry = (uint)(slot->Duration + 250) + now;
            }
        }
        if (++_effectGroup * EffectGroup > EffectSlots - 1) _effectGroup = 0;
    }

    /// <summary>00402C60, as the tick fills it: no duration, an offset only when it is not 0.</summary>
    private void SendObjectEffect(EffectSlot* slot)
    {
        byte* body = stackalloc byte[0x20];
        body[0] = (byte)(3 | (slot->OffsetA != 0 ? 0x10 : 0) | (slot->OffsetB != 0 ? 0x20 : 0));
        *(int*)(body + 1) = slot->First;
        *(short*)(body + 5) = slot->Definition;
        *(int*)(body + 7) = slot->Effect;
        *(uint*)(body + 11) = slot->Expiry != 0 ? slot->Expiry : Now;
        int at = 15;
        if (slot->OffsetA != 0) { *(float*)(body + at) = slot->OffsetA * 0.125f; at += 4; }
        if (slot->OffsetB != 0) { *(float*)(body + at) = slot->OffsetB * 0.125f; at += 4; }
        SendToClient(0x09, body, at);
    }

    /// <summary>00402DC0, as the tick fills it. The tick puts the offsets where the floats of flag 0x80 go, which is not set: for flag
    /// 0x100 the proxy writes a 0 and for 0x200 nothing.</summary>
    private void SendLinkedEffect(EffectSlot* slot)
    {
        byte* body = stackalloc byte[0x20];
        *(ushort*)body = (ushort)(7 | (slot->OffsetA != 0 ? 0x100 : 0) | (slot->OffsetB != 0 ? 0x200 : 0));
        *(int*)(body + 2) = slot->First;
        *(int*)(body + 6) = slot->Second;
        *(short*)(body + 10) = slot->Definition;
        body[12] = 0;
        *(int*)(body + 13) = slot->Effect;
        *(uint*)(body + 17) = slot->Expiry != 0 ? slot->Expiry : Now;
        *(short*)(body + 21) = slot->Duration;
        *(int*)(body + 23) = 0;
        SendToClient(0x0B, body, slot->OffsetA != 0 ? 27 : 23);
    }
}
