using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>Retail's one snap-point vector (0x20 bytes), made by both 0x440 readers (the hierarchy-model loader 009B6000
/// and the collection loader 00991AB0): a vector of 0xC-byte points (vtable 00B13730, +4 the array, +8 the capacity,
/// +0xC byte 1, +0xD byte 0, +0x10 the count, +0x14 the growth 10) with the reference-count part at +0x18 (vtable
/// 00B13728, its count at +0x1C, 1 when made). HLOD +0x124 and the collection's snap points hold it.</summary>
public sealed class EnbSnapPointsClass : EnbRefCountClass
{
    /// <summary>+0..+0x17: the vector.</summary>
    public EnbHeapDynamicVector<Vector3> Points = EnbHeapDynamicVector<Vector3>.Empty;

    /// <summary>009C64C0(loader): count = the chunk length / 12; Resize(count) (vt+8 = 0047E9A0, the points kept up to it);
    /// each 12-byte point read (a short read ends it with 2) and added. 0.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        int count = (int)(loader.CurChunkLength() / 12);
        if (!loader.CanHold(count, 12)) return 2; // not in retail
        Points.Resize(count);
        Span<byte> bytes = stackalloc byte[12];
        for (int i = 0; i < count; i++)
        {
            if (loader.Read(bytes) != 12) return 2;
            Points.Add(new Vector3(BinaryPrimitives.ReadSingleLittleEndian(bytes), BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]),
                BinaryPrimitives.ReadSingleLittleEndian(bytes[8..])));
        }
        return 0;
    }

    /// <summary>00991EE0: the array freed when owned, the size 0.</summary>
    protected override void Destruct() => Points.Destruct();
}
