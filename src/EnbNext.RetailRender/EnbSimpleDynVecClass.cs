namespace EnbNext.RetailRender;

/// <summary>SimpleDynVecClass&lt;T&gt; of references to managed objects, its block a managed array (plain data: <see
/// cref="EnbHeapSimpleDynVec{T}"/>), as the decal meshes hold it (0x10 bytes: vtable, +4 the data, +8 the capacity, +0xC
/// the count). The constructors (009BA2F0 four-byte, 009BA3A0 eight-byte, 009BA460 twelve-byte entries) start with no
/// data and capacity 0 and, given a size above 0, run the resize body once; the decal meshes pass 0. Every vtable of the
/// kind has the same three slots: vt+0 the scalar deleting destructor (the data freed), vt+4 Resize, vt+8
/// Uninitialised_Grow. Rigid decal mesh instances: 00B143B0 (6-byte triangles; 009B9E00 / 009B9300 / 009B92B0), 00B12040
/// (Vector3; 00963AF0 / 009637F0 / 009637A0), 00B143A4 (shaders, new blocks filled with 0x8441B; 009B9EA0 / 009B9540 /
/// 009B94D0), 00B14398 (textures; 009B9F40 / 009B96D0 / 009B9690), 00B1438C (materials; 009B9FE0 / 009B9830 / 009B97F0),
/// 00B14380 (Vector2; 009BA080 / 009B99D0 / 009B9970), 00B14374 (12-byte decal entries; 009BA120 / 009B9B70 / 009B9B30).
/// The four-byte instance at 00B12C2C (vt+0 0097B670, vt+4 Resize 0097B5A0, vt+8 Uninitialised_Grow 0097B560; on the
/// SimpleVecClass vtable 00B12C38: 0097B630 / 0097B4D0 / 0097B560), referenced from 0097AA00 and the rigid container
/// code (009770D2 / 00977157), has the same three slots; it follows the UI element's vtable 00B12A44 in
/// memory.</summary>
public sealed class EnbSimpleDynVecClass<T>
{
    /// <summary>+4.</summary>
    public T[]? Data;
    /// <summary>+8.</summary>
    public int Capacity;
    /// <summary>+0xC.</summary>
    public int Count;

    /// <summary>The constructor with size 0: no data, capacity 0; count 0 (the owner writes +0xC).</summary>
    public EnbSimpleDynVecClass() { }

    /// <summary>The entry at i (retail's unchecked read; beyond the block it throws).</summary>
    public ref T this[int i] => ref Data![i];

    /// <summary>vt+4 Resize(n): a different n: below 1 the capacity 0 and the data freed; else a new block of n entries
    /// (filled for 00B143A4), the old block's first min(n, capacity) entries copied, the old block freed, data and
    /// capacity n. Then a count above the capacity is cut to it. True.</summary>
    public bool Resize(int n)
    {
        if (n != Capacity)
        {
            if (n < 1)
            {
                Capacity = 0;
                Data = null;
            }
            else
            {
                var block = new T[n];
                if (Data is not null)
                {
                    Array.Copy(Data, block, n < Capacity ? n : Capacity);
                    Data = null;
                }
                Capacity = n;
                Data = block;
            }
        }
        if (Capacity < Count) Count = Capacity;
        return true;
    }

    /// <summary>vt+8 Uninitialised_Grow(n): only when n is above the capacity and above 0: the old block freed, a new one
    /// of n entries (filled for 00B143A4; nothing copied), capacity n. The count is left. True.</summary>
    public bool UninitialisedGrow(int n)
    {
        if (Capacity < n && 0 < n)
        {
            Data = null;
            Data = new T[n];
            Capacity = n;
        }
        return true;
    }

    /// <summary>The append 00995570(value, 0) and the inline ones of Add_Decal 009B7250 and the clip 009B6460 (their
    /// growth 009BA220 / 009BA290 / 009BA2C0 / 00963CF0): at capacity (count &gt;= capacity) the new capacity is capacity
    /// + capacity / 4 (truncated toward zero), at least capacity + 4, and 0 when not positive; vt+4 resizes and a false
    /// return skips the value. Then data[count] = value and count + 1.</summary>
    public bool Add(T value)
    {
        if (Capacity <= Count)
        {
            int grown = Capacity / 4 + Capacity;
            if (grown <= Capacity + 4) grown = Capacity + 4;
            if (grown < 1) grown = 0;
            if (!Resize(grown)) return false;
        }
        Data![Count++] = value;
        return true;
    }

    /// <summary>The append of the skin Add_Decal 009B8A10 with its growth 009BA220 / 009BA290 / 009BA2C0 / 009BA370 /
    /// 009BA4F0(minimum): below capacity it appends; at capacity the new capacity is capacity + capacity / 4 (truncated
    /// toward zero), at least capacity + 4, and the minimum when that is at or above it; vt+4 resizes and a false return
    /// skips the value. Then data[count] = value and count + 1.</summary>
    public bool Add(T value, int minimum)
    {
        if (Capacity <= Count)
        {
            int grown = Capacity / 4 + Capacity;
            if (grown <= Capacity + 4) grown = Capacity + 4;
            if (grown <= minimum) grown = minimum;
            if (!Resize(grown)) return false;
        }
        Data![Count++] = value;
        return true;
    }

    /// <summary>009955E0(shrink): the count 0; with shrink set and capacity / 4 (truncated) above 0, vt+4(0).</summary>
    public void Reset(bool shrink)
    {
        Count = 0;
        if (shrink && 0 < Capacity / 4) Resize(0);
    }

    /// <summary>The shrink 009BA250 / 009BA270 / 009BA440 (and Delete_Decal's inline copies): a count below the capacity
    /// / 4 (truncated toward zero) resizes to the count (vt+4).</summary>
    public bool Shrink()
    {
        if (Count < Capacity / 4) return Resize(Count);
        return true;
    }

    /// <summary>The memmove of Delete_Decal: count entries removed at start (only moved when start is below Count - count;
    /// signed), then Count - count.</summary>
    public void RemoveRange(int start, int count)
    {
        if (start < Count - count) Array.Copy(Data!, start + count, Data!, start, Count - (start + count));
        Count -= count;
    }

    /// <summary>The destructor (the derived vt+0 body, then the base's): the data freed, the capacity 0.</summary>
    public void Free()
    {
        Data = null;
        Capacity = 0;
    }
}
