namespace EnbNext.RetailRender;

/// <summary>The face index vector at 00C011B0 (vtable 00B11174; +4 the data, +8 the capacity, +0xC the count) that the
/// pass draw 0093F620 empties and the face collections 0092A900 / 0092AAE0 fill. Its static initializer 0093E820 starts
/// it with no data, capacity 0 and count 0.</summary>
public sealed class EnbProjectedFaceList
{
    /// <summary>00C011B0: the one vector retail keeps.</summary>
    public static readonly EnbProjectedFaceList Shared = new();

    private EnbHeapSimpleDynVec<int> _faces;

    /// <summary>+4: the faces in use, on the retail heap.</summary>
    public ReadOnlySpan<int> Data => _faces.Entries;
    /// <summary>+8.</summary>
    public int Capacity => _faces.Capacity;
    /// <summary>+0xC.</summary>
    public ref int Count => ref _faces.Count;

    /// <summary>The append 0092A900 and 0092AAE0 inline: at capacity (count &gt;= capacity) the new capacity is
    /// capacity + capacity / 4 (truncated toward zero), at least capacity + 4, and 0 when not positive; vt+4 resizes
    /// and a false return skips the face. Then data[count] = face and count + 1.</summary>
    public void Add(int face) => _faces.Add(face);

    /// <summary>vt+4 = 009411A0(n): a different n: below 1 the capacity 0 and the data freed; else a new block of
    /// n entries, the old capacity's entries (at most n) copied, the old block freed, data and capacity n. Then a count
    /// above the capacity is cut to it. True.</summary>
    public bool Resize(int n) => _faces.Resize(n);

    /// <summary>0093E850: the block freed at the end of the process.</summary>
    public void Free() => _faces.Free();
}
