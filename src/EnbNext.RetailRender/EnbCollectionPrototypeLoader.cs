using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The collection prototype loader (vtable 00B134D8; the retail global 00C0B74C, third in the asset manager's
/// loader list). / 00991F50, 00991AB0, the prototype slots 00992050 / 00992060 / 00992070 / 009920A0 (raw 00991AB0,
/// 009C64C0, 0091C2C0). No installed file holds a 0x420 chunk.</summary>
public sealed class EnbCollectionPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C0B74C.</summary>
    public static readonly EnbCollectionPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 00990220: 0x420 (W3D_CHUNK_COLLECTION).</summary>
    public uint ChunkType() => 0x420;

    /// <summary>vt+4 Load 00991F50: a new 0x44 definition (the name vector +0x10 (vtable 00AEA478) and the placeholder
    /// vector +0x2C (vtable 00B136E0), both empty with growth 10, +0x28 null) loads (00991AB0); 0 -&gt; a new 0xC prototype
    /// (vtable 00B13748, +4 chain 0, +8 the definition); else each name freed, the placeholders cleared and destroyed, the
    /// names destroyed, the definition freed (the snap points are not released), null.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var def = new EnbCollectionDefinition();
        if (def.Load(loader) == 0) return new EnbCollectionPrototype(def);
        def.Free();
        return null;
    }
}

/// <summary>One 0x34-byte placeholder, a slot of the vectors 00B136E0: +0 the name (StringClass), +4..+0x30 the
/// transform as a Matrix3D's three rows. 00990650 builds a slot with the empty name (PTR_DAT_00BC7730), 00991880 copies
/// the name and the 12 floats.</summary>
public struct EnbCollectionPlaceholder
{
    private string? _name;
    /// <summary>+0.</summary>
    public string Name { readonly get => _name ?? ""; set => _name = value; }
    /// <summary>+4..+0x30.</summary>
    public EnbMatrix3D Transform;
}

/// <summary>The collection definition (0x44 bytes): +0 the name (char[16]), +0x10 the object names (a vector of strdup'd
/// buffers, count +0x20), +0x28 the snap points, +0x2C the placeholders (count +0x3C).</summary>
public sealed class EnbCollectionDefinition
{
    /// <summary>+0.</summary>
    public string Name = "";
    /// <summary>+0x10.</summary>
    public readonly EnbDynamicVectorClass<string> ObjectNames = new();
    /// <summary>+0x28.</summary>
    public EnbSnapPointsClass? SnapPoints;
    /// <summary>+0x2C.</summary>
    public readonly EnbDynamicVectorClass<EnbCollectionPlaceholder> Placeholders = new();

    /// <summary>The failure path of 00991F50 and the destructor body of 009920A0: each name freed, the placeholders
    /// cleared and destroyed, the names destroyed. The snap points are not released.</summary>
    public void Free()
    {
        Placeholders.ClearToSize();
        Placeholders.VectorDestruct();
        ObjectNames.VectorDestruct();
    }

    /// <summary>00991AB0(loader): each name freed (the count is left as it was; a new definition has none), the
    /// placeholders cleared (vt+0xC) and resized to their capacity (vt+8). A chunk must open with id 0x421 and give 0x20
    /// bytes, then closes (else 2): the name strncpy'd 16 bytes from +4, the name vector resized to +0x14. Then each
    /// chunk until none opens: 0x422 a buffer of the chunk's length read whole and added to the names; 0x423 a 0x38-byte
    /// header (+0 index, +4..+0x33 the file's float[4][3], +0x34 the name length) and the name (length bytes, 0 added),
    /// added as a placeholder with the matrix rows (t[0][r], t[1][r], t[2][r], t[3][r]); 0x440 a new snap-point vector
    /// into +0x28 (the old one not released) filled by 009C64C0; any other id skipped; the chunk closed. 0. The reads of
    /// 0x422 / 0x423 are not checked, nor 009C64C0's result.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        Placeholders.ClearToSize();
        Span<byte> header = stackalloc byte[0x20];
        if (!loader.OpenChunk() || loader.CurChunkId() != 0x421 || loader.Read(header) != 0x20 || !loader.CloseChunk()) return 2;
        Name = CString(header, 4, 0x10);
        int names = BinaryPrimitives.ReadInt32LittleEndian(header[0x14..]);
        if (!loader.CanHold(names, 8)) return 2; // a name is a chunk; not in retail
        ObjectNames.Resize(names);
        Span<byte> h = stackalloc byte[0x38];
        while (loader.OpenChunk())
        {
            switch (loader.CurChunkId())
            {
                case 0x422:
                {
                    if (!loader.CanHold(loader.CurChunkLength())) return 2; // not in retail
                    var buffer = new byte[loader.CurChunkLength()];
                    loader.Read(buffer);
                    ObjectNames.Add(CString(buffer, 0, buffer.Length));
                    break;
                }
                case 0x423:
                {
                    h.Clear();
                    loader.Read(h);
                    int length = BinaryPrimitives.ReadInt32LittleEndian(h[0x34..]);
                    if (!loader.CanHold(length)) return 2; // not in retail
                    var name = new byte[length];
                    loader.Read(name);
                    static float T(ReadOnlySpan<byte> h, int i, int j) => BinaryPrimitives.ReadSingleLittleEndian(h[(4 + (i * 3 + j) * 4)..]);
                    Placeholders.Add(new EnbCollectionPlaceholder
                    {
                        Name = CString(name, 0, name.Length),
                        Transform = new EnbMatrix3D
                        {
                            M11 = T(h, 0, 0), M12 = T(h, 1, 0), M13 = T(h, 2, 0), M14 = T(h, 3, 0),
                            M21 = T(h, 0, 1), M22 = T(h, 1, 1), M23 = T(h, 2, 1), M24 = T(h, 3, 1),
                            M31 = T(h, 0, 2), M32 = T(h, 1, 2), M33 = T(h, 2, 2), M34 = T(h, 3, 2),
                        },
                    });
                    break;
                }
                case 0x440:
                    SnapPoints = new EnbSnapPointsClass();
                    SnapPoints.Load(loader);
                    break;
            }
            loader.CloseChunk();
        }
        return 0;
    }

    // The bytes up to the first 0 inside the buffer. Retail's char[16] name and the strdup'd buffers read on past the
    // buffer when there is no 0 in it; here they stop at its end.
    private static string CString(ReadOnlySpan<byte> b, int at, int max)
    {
        var field = b.Slice(at, max);
        int end = field.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? field : field[..end]);
    }
}

/// <summary>The collection prototype (0xC bytes {vtable 00B13748, +4 chain, +8 the definition}).</summary>
public sealed class EnbCollectionPrototype : EnbPrototypeClass
{
    /// <summary>+8.</summary>
    public readonly EnbCollectionDefinition Definition;

    public EnbCollectionPrototype(EnbCollectionDefinition definition) => Definition = definition;

    /// <summary>vt+4 = 00992050: the definition's +0 name.</summary>
    public override string? GetName() => Definition.Name;

    /// <summary>vt+8 = 00992060: 0x17.</summary>
    public override int GetClassId() => 0x17;

    /// <summary>vt+0xC = 00992070: a 0x118 CollectionClass 00990450(definition) over the asset manager DAT_00BFAEE0.</summary>
    public override EnbRenderObjClass Create() => new EnbCollectionClass(Definition, EnbW3DAssetManager.Instance!);

    /// <summary>vt+0 = 009920A0: the definition's names freed, its placeholders cleared and destroyed, its names destroyed
    /// and the definition freed (the snap points are not released); the base vtable 00AEA5B4 written back.</summary>
    public override void Destroy() => Definition.Free();
}
