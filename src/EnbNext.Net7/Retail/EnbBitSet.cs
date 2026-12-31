using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>The bits of a delta (0xC bytes, on the caller's stack, its bytes on the retail heap; app\shared\auxdata\bitset.cpp).
/// (004A47B0..004A4C90). Not ported, because nothing calls them: 004A4980..004A4A30, 004A4BB0, 004A4C00, 004A4C60.</summary>
public unsafe struct EnbBitSet
{
    private const uint File = 0x00B73010, SizeText = 0x00B71CEC, BuffSizeText = 0x00B73050, BufferArgumentText = 0x00B73048, RangeText = 0x00B73060;

    /// <summary>+0</summary>
    public byte* Bytes;
    /// <summary>+4</summary>
    public uint ByteCount;
    /// <summary>+8</summary>
    public uint BitCount;

    /// <summary>004A47B0: so many bits, all 0. None is reported (8).</summary>
    public void Construct(uint bits)
    {
        BitCount = bits;
        if (bits == 0) EnbRetailReport.ReportAssertionFailure(SizeText, File, 8);
        ByteCount = bits >> 3;
        if ((bits & 7) != 0) ByteCount++;
        Bytes = (byte*)EnbRetailHeap.AllocateMemory(ByteCount);
        Unsafe.InitBlockUnaligned(Bytes, 0, ByteCount);
    }

    /// <summary>004A4870: a copy of the bytes; 0 bytes are reported (0x1C) and taken for 1, a null pointer (0x1D) gives zeros.</summary>
    public void Construct(byte* from, int bytes)
    {
        if (bytes == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(BuffSizeText, File, 0x1C);
            bytes = 1;
        }
        if (from == null) EnbRetailReport.ReportAssertionFailure(BufferArgumentText, File, 0x1D);
        ByteCount = (uint)bytes;
        BitCount = (uint)bytes * 8;
        Bytes = (byte*)EnbRetailHeap.AllocateMemory((uint)bytes);
        if (from != null) Unsafe.CopyBlockUnaligned(Bytes, from, ByteCount);
        else Unsafe.InitBlockUnaligned(Bytes, 0, ByteCount);
    }

    /// <summary>004A4960.</summary>
    public readonly void Destruct() => EnbRetailHeap.FreeMemory(Bytes);

    /// <summary>004A4AA0; a bit that is not there is reported (0x5C) and read all the same.</summary>
    public readonly bool IsSet(uint bit)
    {
        if (Bytes == null || bit >= BitCount) EnbRetailReport.ReportAssertionFailure(RangeText, File, 0x5C);
        return (Bytes[bit >> 3] & (1 << (int)(bit & 7))) != 0;
    }

    /// <summary>004A4B10; a bit that is not there is reported (100) and set all the same.</summary>
    public readonly void Set(uint bit)
    {
        if (Bytes == null || bit >= BitCount) EnbRetailReport.ReportAssertionFailure(RangeText, File, 100);
        Bytes[bit >> 3] |= (byte)(1 << (int)(bit & 7));
    }

    /// <summary>004A4B80: every bit of its bytes.</summary>
    public readonly void SetAll() => Unsafe.InitBlockUnaligned(Bytes, 0xFF, ByteCount);

    /// <summary>004A4C30: one is set.</summary>
    public readonly bool Any()
    {
        for (uint i = 0; i < ByteCount; i++)
            if (Bytes[i] != 0) return true;
        return false;
    }
}
