using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The MSVC 6 std::deque of plain data, on the retail heap as in retail (0x30 bytes: the allocator byte, two iterators of
/// four pointers, the map of block pointers, its size, the count). Blocks are 0x1000 bytes. The level spread 0046AA40 has one of
/// (x, y) pairs on its stack: push_back is 0046BF70 (and inline there), its block growth 0046C320, the map growth 0046C4E0 (inline
/// in 0046C320); pop_front is inline.</summary>
public unsafe struct EnbHeapStdDeque<T> where T : unmanaged
{
    /// <summary>An iterator: the block, its end, the place in it, the block's slot in the map (0046C590 makes one).</summary>
    public struct Iterator
    {
        /// <summary>+0.</summary>
        public T* First;
        /// <summary>+4.</summary>
        public T* Last;
        /// <summary>+8.</summary>
        public T* Next;
        /// <summary>+0xC.</summary>
        public T** Map;

        /// <summary>0046C590(place, slot).</summary>
        public Iterator(T* next, T** map)
        {
            First = *map;
            Last = First + BlockSize;
            Next = next;
            Map = map;
        }
    }

    private const int BlockBytes = 0x1000;

    /// <summary>The elements of a block.</summary>
    public static int BlockSize => BlockBytes / sizeof(T);

    /// <summary>+4: the front element.</summary>
    public Iterator Begin;
    /// <summary>+0x14: behind the last element.</summary>
    public Iterator End;
    /// <summary>+0x24.</summary>
    public T** Map;
    /// <summary>+0x28.</summary>
    public int MapSize;
    /// <summary>+0x2C.</summary>
    public int Count;

    /// <summary>The front element.</summary>
    public readonly ref T Front => ref *Begin.Next;

    /// <summary>push_back: an empty deque, or one whose place is at the block's end, first takes a block; when the element fills the
    /// block, the next one is taken at once.</summary>
    public void PushBack(in T value)
    {
        if (Count == 0 || End.Next == End.Last)
        {
            BuyBack();
            *End.Next++ = value;
        }
        else if (End.Next + 1 == End.Last)
        {
            *End.Next++ = value;
            BuyBack();
        }
        else *End.Next++ = value;
        Count++;
    }

    // 0046C320: a new block. An empty deque: a map of two, the block in its second slot, both iterators in the block's middle.
    // Room behind the last slot: the next one. Else a map of twice the slots in use, they from a quarter of it on, the block
    // behind them; the old map freed.
    private void BuyBack()
    {
        var block = (T*)EnbRetailHeap.AllocateMemory(BlockBytes);
        if (Count == 0)
        {
            MapSize = 2;
            Map = (T**)EnbRetailHeap.AllocateMemory(checked((uint)MapSize * (uint)sizeof(T*)));
            Map[MapSize / 2] = block;
            Begin = new Iterator(block + BlockSize / 2, Map + MapSize / 2);
            End = Begin;
        }
        else if (End.Map < Map + (MapSize - 1))
        {
            *++End.Map = block;
            End = new Iterator(block, End.Map);
        }
        else
        {
            int used = (int)(End.Map - Begin.Map) + 1;
            int size = checked(used * 2);
            var map = (T**)EnbRetailHeap.AllocateMemory(checked((uint)size * (uint)sizeof(T*)));
            var to = map + size / 4;
            for (int i = 0; i < used; i++) to[i] = Begin.Map[i];
            EnbRetailHeap.FreeMemory(Map);
            Map = map;
            MapSize = size;
            to[used] = block;
            Begin = new Iterator(Begin.Next, to);
            End = new Iterator(block, to + used);
        }
    }

    /// <summary>pop_front: the place one on, the count one less; at 0, or at the block's end, the front block is freed; at 0 both
    /// iterators are cleared and the map is freed, else the next block is the front. As in retail an emptied deque frees one block
    /// only: when its last element was the last of its block, the block push_back took ahead stays allocated. The level spread never gets
    /// there: it pushes 1 + 2w(w - 1) pairs, an odd number, and a block ends after an even one.</summary>
    public void PopFront()
    {
        Begin.Next++;
        Count--;
        if (Count != 0 && Begin.Next != Begin.Last) return;
        EnbRetailHeap.FreeMemory(*Begin.Map++);
        if (Count == 0)
        {
            Begin = default;
            End = default;
            EnbRetailHeap.FreeMemory(Map);
        }
        else Begin = new Iterator(*Begin.Map, Begin.Map);
    }

    /// <summary>The destructor: popped until it is empty.</summary>
    public void Destruct()
    {
        while (Count != 0) PopFront();
    }
}
