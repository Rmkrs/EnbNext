using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The table of an object that writes itself into a packet and reads itself from one.</summary>
public unsafe struct EnbPacketPartVt
{
    /// <summary>+0x00.</summary>
    public delegate*<void*, EnbByteBuffer*, void> Write;
    /// <summary>+0x04.</summary>
    public delegate*<void*, EnbByteBuffer*, void> Read;
    /// <summary>+0x08: the bytes it writes.</summary>
    public delegate*<void*, int> Size;
}

/// <summary>The readers of packets/pk.cpp and packets/pkfl.cpp. All read at the position of the envelope's buffer. A field the frame has
/// no bytes for keeps what it held, which is 0 (<see cref="EnbPacketBase.Create{T}"/>); where the reader itself sets something first, its text says so.</summary>
public static unsafe class EnbPacketReader
{
    private const uint File = 0x00BB2E60;

    /// <summary>Not in retail: the frame has another byte. A loop over a count from the frame ends without one.</summary>
    public static bool HasMore(EnbPacketEnvelope* from) => from->Buffer.Position < from->Buffer.Length;

    /// <summary>What a length from the frame comes to, before anything is allocated for it. Not as in retail: what is there is read, and what
    /// lies past the end is not: a length of more than the frame still has is what it has. The server does send such lengths (0x1B). Retail
    /// takes a block of the length that is said, up to 2 GB, and leaves in the rest of it what the memory held. A negative length is refused:
    /// reported as retail reports a read of a negative count, 0, and the frame ends there.</summary>
    public static int Within(EnbPacketEnvelope* from, int length)
    {
        int left = Math.Max(from->Buffer.Length - Math.Max(from->Buffer.Position, 0), 0);
        if (length < 0 || length > left) EnbFrameTexts.Short(); // Next's own
        if (length >= 0) return Math.Min(length, left);
        EnbRetailReport.ReportAssertionFailure(0x00B7347C, 0x00B73424, 0x4B);
        if (left > 0) from->Buffer.Position = from->Buffer.Length;
        return 0;
    }

    /// <summary>The same for a count of entries that take <paramref name="size"/> bytes each at the least: no more than can begin in what is
    /// left. The loop over them ends where the frame ends (<see cref="HasMore"/>), so the last one may be a part of an entry.</summary>
    public static int EntriesWithin(EnbPacketEnvelope* from, int count, int size)
    {
        if (count < 0) return Within(from, count);
        int left = Math.Max(from->Buffer.Length - Math.Max(from->Buffer.Position, 0), 0);
        if (count > (left + size - 1) / size) EnbFrameTexts.Short(); // Next's own
        return Math.Min(count, (left + size - 1) / size);
    }

    /// <summary>0086ED20.</summary>
    public static void Bytes(EnbPacketEnvelope* from, void* target, int count) => from->Buffer.Read(target, count);

    /// <summary>0086EED0: a new heap text, or null (<see cref="EnbByteBuffer.ReadCString"/>). Not as in retail (what lies past the end is not
    /// read): at the end of the frame it is an empty one, where retail reads on into what lies behind the frame up to a 0.</summary>
    public static byte* CString(EnbPacketEnvelope* from)
    {
        if (from->Buffer.Position != from->Buffer.Length) return from->Buffer.ReadCString();
        byte* text = (byte*)EnbRetailHeap.AllocateMemory(1);
        *text = 0;
        return text;
    }

    /// <summary>The same as a std::string (inline in the classes that have one): the text goes back to the heap.</summary>
    public static void CStringInto(EnbPacketEnvelope* from, EnbHeapString* target)
    {
        byte* text = CString(from);
        target->Assign(text);
        EnbRetailHeap.FreeMemory(text);
    }

    /// <summary>0086ED50: an object by its own table; nothing for null.</summary>
    public static void PartOrNothing(EnbPacketEnvelope* from, void* part)
    {
        if (part != null) Part(from, part);
    }

    /// <summary>0086ED80: an object by its own table.</summary>
    public static void Part(EnbPacketEnvelope* from, void* part) => (*(EnbPacketPartVt**)part)->Read(part, &from->Buffer);

    /// <summary>0086EDB0: 8 bytes, then 008B4560. That turns each half and throws the results away (raw): only the two halves
    /// change places. What was missing takes part in it.</summary>
    public static void Network64(EnbPacketEnvelope* from, ulong* target)
    {
        from->Buffer.Read(target, 8);
        *target = BitOperations.RotateLeft(*target, 32);
    }

    /// <summary>0086EDF0: read in place, then turned.</summary>
    public static void Network32(EnbPacketEnvelope* from, uint* target)
    {
        from->Buffer.Read(target, 4);
        *target = BinaryPrimitives.ReverseEndianness(*target);
    }

    /// <summary>0086EE90: read into a local, which is 0 before (retail: the envelope's address, the saved ECX), then turned and
    /// moved over as a float (FLD, FSTP: a signalling NaN comes out quiet): the target is always written.</summary>
    public static void Network32ByLocal(EnbPacketEnvelope* from, uint* target)
    {
        uint value = 0;
        from->Buffer.Read(&value, 4);
        *target = (uint)EnbX87.FldFstp((int)BinaryPrimitives.ReverseEndianness(value));
    }

    /// <summary>0086EE20.</summary>
    public static void Network16(EnbPacketEnvelope* from, ushort* target)
    {
        from->Buffer.Read(target, 2);
        *target = BinaryPrimitives.ReverseEndianness(*target);
    }

    /// <summary>0086EE50: one byte, 1 when it is not 0.</summary>
    public static void Boolean(EnbPacketEnvelope* from, byte* target)
    {
        from->Buffer.Read(target, 1);
        *target = *target != 0 ? (byte)1 : (byte)0;
    }

    /// <summary>0086EB50: a 2-byte length (0 when it is missing) and that many characters, through a block of their own. The
    /// string takes them up to the first 0. Null: reported. More characters than the frame has: those it has.</summary>
    public static void SharedString(EnbPacketEnvelope* from, EnbHeapString* target)
    {
        if (target == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B745A0, File, 0x483);
            return;
        }
        ushort length = 0;
        from->Buffer.Read(&length, 2);
        length = (ushort)Within(from, length);
        byte* text = (byte*)EnbRetailHeap.AllocateMemory(length + 1u);
        from->Buffer.Read(text, length);
        text[length] = 0;
        target->Assign(text);
        EnbRetailHeap.FreeMemory(text);
    }

    /// <summary>The characters of a text whose length was read before (inline in the classes that have one). Not as in retail: a 0 is put behind
    /// them, so that a text without one ends there; <see cref="Within"/> for a length the frame does not hold.</summary>
    public static byte* CountedText(EnbPacketEnvelope* from, short* length)
    {
        *length = (short)Within(from, *length);
        byte* text = (byte*)EnbRetailHeap.AllocateMemory((uint)*length + 1);
        from->Buffer.Read(text, *length);
        text[*length] = 0;
        return text;
    }

    /// <summary>0086EEF0: a 4-byte length and a new heap block with that many bytes (no 0 is added). Null when the length is not
    /// whole, or 0 and less (reported); <see cref="Within"/> for one the frame does not hold, null when nothing is left. Null target: reported.</summary>
    public static void Block(EnbPacketEnvelope* from, byte** target)
    {
        if (target == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92254, File, 0x4D1);
            return;
        }
        *target = null;
        int length = 0;
        if (from->Buffer.Read(&length, 4) != 4) return;
        if (length < 1)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BB2F28, File, 0x4DD);
            return;
        }
        length = Within(from, length);
        if (length == 0) return;
        *target = (byte*)EnbRetailHeap.AllocateMemory((uint)length);
        from->Buffer.Read(*target, length);
    }

    /// <summary>008877B0: the flags of an effect packet: 1, 2 or 4 bytes by the number of flags (the class's vt+0x28). More than 32
    /// is reported. The short forms start from 0, the 4-byte form reads into the target itself.</summary>
    public static void Flags(EnbPacketEnvelope* from, uint count, uint* target)
    {
        if (count > 0x20) EnbRetailReport.ReportAssertionFailure(0x00BB45F8, 0x00BB460C, 0x47);
        uint value = 0;
        if (count <= 8) from->Buffer.Read(&value, 1);
        else if (count <= 0x10) from->Buffer.Read(&value, 2);
        else
        {
            from->Buffer.Read(target, 4);
            return;
        }
        *target = value;
    }

    /// <summary>008875B0: a field that is there when its flag is set.</summary>
    public static void BytesIfFlag(EnbPacketEnvelope* from, uint flags, byte bit, void* target, int count)
    {
        if (HasFlag(flags, bit)) from->Buffer.Read(target, count);
    }

    /// <summary>00887650.</summary>
    public static bool HasFlag(uint flags, byte bit) => (flags & 1u << (bit & 0x1F)) != 0;
}

/// <summary>The writers of packets/pk.cpp, all at the position of the envelope's buffer.</summary>
public static unsafe class EnbPacketWriter
{
    private const uint File = 0x00BB2E60;

    /// <summary>0086E870.</summary>
    public static void Bytes(EnbPacketEnvelope* to, void* source, int count) => to->Buffer.Append(source, count);

    /// <summary>0086EA20: the text with its 0.</summary>
    public static void CString(EnbPacketEnvelope* to, byte* text) => to->Buffer.AppendCString(text);

    /// <summary>0086EFE0: the bytes <see cref="CString"/> writes.</summary>
    public static int CStringSize(byte* text)
    {
        byte* end = text;
        while (*end != 0) end++;
        return (int)(end - text) + 1;
    }

    /// <summary>0086E8A0: an object by its own table.</summary>
    public static void Part(EnbPacketEnvelope* to, void* part) => (*(EnbPacketPartVt**)part)->Write(part, &to->Buffer);

    /// <summary>0086E8D0: 8 bytes, the two halves in each other's place (008B4510, as <see cref="EnbPacketReader.Network64"/>).</summary>
    public static void Network64(EnbPacketEnvelope* to, ulong* source)
    {
        ulong value = BitOperations.RotateLeft(*source, 32);
        to->Buffer.Append(&value, 8);
    }

    /// <summary>0086E920 and 0086E9E0, which do the same.</summary>
    public static void Network32(EnbPacketEnvelope* to, uint* source)
    {
        uint value = BinaryPrimitives.ReverseEndianness(*source);
        to->Buffer.Append(&value, 4);
    }

    /// <summary>0086E960.</summary>
    public static void Network16(EnbPacketEnvelope* to, ushort* source)
    {
        ushort value = BinaryPrimitives.ReverseEndianness(*source);
        to->Buffer.Append(&value, 2);
    }

    /// <summary>0086E9A0: 1 when the byte is not 0.</summary>
    public static void Boolean(EnbPacketEnvelope* to, byte* source)
    {
        byte value = *source != 0 ? (byte)1 : (byte)0;
        to->Buffer.Append(&value, 1);
    }

    /// <summary>0086EA40: a 4-byte length with the closing 0 in it, and the text with that 0. Null: reported, and then retail
    /// reads through the null as here.</summary>
    public static void CountedCString(EnbPacketEnvelope* to, byte* text)
    {
        if (text == null) EnbRetailReport.ReportAssertionFailure(0x00BB2EF8, File, 0x46F);
        int count = CStringSize(text);
        to->Buffer.Append(&count, 4);
        to->Buffer.Append(text, count);
    }

    /// <summary>0086EAC0: a 2-byte length and the characters; more than 0xFFFF are reported and cut there.</summary>
    public static void SharedString(EnbPacketEnvelope* to, EnbHeapString* text)
    {
        uint length = Clip(text, 0x00BB2EFC, 0x479);
        to->Buffer.Append(&length, 2);
        to->Buffer.Append(text->CStr(), (int)length);
    }

    /// <summary>0086ECE0: the bytes <see cref="SharedString"/> writes.</summary>
    public static int SharedStringSize(EnbHeapString* text) => (int)Clip(text, 0x00BB2F0C, 0x490) + 2;

    private static uint Clip(EnbHeapString* text, uint report, int line)
    {
        if (text->Length <= 0xFFFF) return text->Length;
        EnbRetailReport.ReportFailIfTriggered(report, File, line);
        return 0xFFFF;
    }
}
