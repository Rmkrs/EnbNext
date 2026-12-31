using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>SimpleVecClass (0xC bytes: vtable, +4 the block, +8 its size) of plain data, its block on the retail heap: the scratch
/// arrays that the renderer keeps and lets grow. The same two steps stand inline where retail has an array and its size as two
/// globals (00983410). A field or a static, never copied with <c>=</c>. Nothing is written into a new block.</summary>
public unsafe struct EnbHeapSimpleVec<T> where T : unmanaged
{
    /// <summary>+0x04.</summary>
    public T* Data;
    /// <summary>+0x08.</summary>
    public int Size;

    /// <summary>The whole block.</summary>
    public readonly Span<T> Span => new(Data, Size);

    /// <summary>The element at i, tested against the size (retail reads on).</summary>
    public readonly ref T this[int i] => ref Span[i];

    /// <summary>vt+4 (n, 0) = 0047E770: another size than n: none for one below 1; else a new block, the first min(n, size) elements
    /// copied, the old block freed.</summary>
    public void Resize(int n)
    {
        if (n == Size) return;
        if (n < 1)
        {
            Free();
            return;
        }
        T* block = (T*)EnbRetailHeap.AllocateMemory(checked((uint)n * (uint)sizeof(T)));
        if (Data != null)
        {
            int keep = n < Size ? n : Size;
            for (int i = 0; i < keep; i++) block[i] = Data[i];
            EnbRetailHeap.FreeMemory(Data);
        }
        Data = block;
        Size = n;
    }

    /// <summary>vt+8 (n): when n is above the size and above 0, the old block freed and a new one of n made; nothing is kept.</summary>
    public void UninitialisedGrow(int n)
    {
        if (n <= Size || n <= 0) return;
        Free();
        Data = (T*)EnbRetailHeap.AllocateMemory(checked((uint)n * (uint)sizeof(T)));
        Size = n;
    }

    /// <summary>The destructor: the block freed, the size 0.</summary>
    public void Free()
    {
        EnbRetailHeap.FreeMemory(Data);
        Data = null;
        Size = 0;
    }
}
