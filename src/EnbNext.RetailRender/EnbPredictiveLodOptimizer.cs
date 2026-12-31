namespace EnbNext.RetailRender;

/// <summary>The predictive LOD optimizer's globals (one per process, as retail): the object list 00C07540 (count 00C07548,
/// capacity 00C07544) and the total cost 00C0754C, the heaps, and Optimize_LODs 0096F180.</summary>
public static class EnbPredictiveLodOptimizer
{
    /// <summary>00C07540: the listed objects (null until the first one). It holds counted render objects, so it is a managed
    /// array, made and replaced only where 0096F0C0 calls AllocateMemory.</summary>
    public static EnbRenderObjClass?[]? Objects;
    /// <summary>00C07544: the capacity 0096F0C0 compares with; its first block of 100 leaves it 0.</summary>
    public static int ObjectCapacity;
    /// <summary>00C07548.</summary>
    public static int ObjectCount;
    /// <summary>The objects in the list.</summary>
    public static ReadOnlySpan<EnbRenderObjClass?> Listed => new(Objects, 0, ObjectCount);
    /// <summary>00C0754C.</summary>
    public static float TotalCost;

    /// <summary>DAT_00B1155C (0x7F7FFFFF): the value of an object at its minimum LOD.</summary>
    public const float AtMinLod = float.MaxValue;
    /// <summary>DAT_00B11560: the value of an object at its maximum LOD.</summary>
    public const float AtMaxLod = -1.0f;

    /// <summary>00C0753C: the decrement heap, 1-based (entry 0 is the sift-up sentinel slot).</summary>
    public static EnbLodHeapEntry[] DecrementHeap = [];
    /// <summary>00C07534: the increment heap (retail: entry n+1 of the same 2n+2 block), 1-based.</summary>
    public static EnbLodHeapEntry[] IncrementHeap = [];
    /// <summary>00C07538: the entries each heap has room for.</summary>
    public static int HeapCapacity;

    /// <summary>The start of 0096F180: when the capacity is below count, it becomes count and both heaps are replaced by
    /// new ones of count + 1 entries (the old contents dropped, as retail frees the old block with 0096F6C0).</summary>
    public static void GrowHeaps(int count)
    {
        if (HeapCapacity >= count) return;
        HeapCapacity = count;
        DecrementHeap = new EnbLodHeapEntry[count + 1];
        IncrementHeap = new EnbLodHeapEntry[count + 1];
    }

    /// <summary>0096F590 (max-heap sift-down over a 1-based heap of count entries): the entry at index moves down past
    /// every larger child (the right child when the left one's key is lower; an equal child stops it).</summary>
    public static void SiftDown(EnbLodHeapEntry[] heap, int count, int index)
    {
        var e = heap[index];
        while (index <= count / 2)
        {
            int c = 2 * index;
            if (c < count && heap[c].Key < heap[c + 1].Key) c++;
            if (heap[c].Key <= e.Key) break;
            heap[index] = heap[c];
            index = c;
        }
        heap[index] = e;
    }

    /// <summary>0096F530: entry 0's key becomes FLT_MAX (0x7F7FFFFF) as the sentinel; the entry at index moves up past every
    /// parent whose key is not above its own (equal keys move up).</summary>
    public static void SiftUp(EnbLodHeapEntry[] heap, int index)
    {
        var e = heap[index];
        heap[0].Key = float.MaxValue;
        while (true)
        {
            int p = index / 2;
            if (e.Key < heap[p].Key) break;
            heap[index] = heap[p];
            index = p;
        }
        heap[index] = e;
    }

    /// <summary>Optimize_LODs 0096F180(budget) (RendererSetSceneTimeOffset in the database): an empty list returns at once
    /// (the total is kept). Otherwise both heaps are filled (decrement keys -Get_Value vt+0x118, increment keys
    /// Get_Post_Increment_Value vt+0x11C) and heapified (0096F590); then, while within budget, the top of the increment
    /// heap goes one level up (vt+0x10C) and, while over budget, the top of the decrement heap one level down (vt+0x110),
    /// each move re-keying the other heap (0096F530 / 0096F590) and the total cost (vt+0x114). It stops on a top key of -1
    /// (DAT_00B11560) or -FLT_MAX (DAT_00B1155C), or when the object just decremented is the one last incremented; then
    /// every listed object is released (vt+0 at 0) and its slot cleared, the count and the total 0. The heap entries hold no
    /// references and keep their objects.</summary>
    public static void Optimize(float budget)
    {
        int n = ObjectCount;
        if (Objects is null || n == 0) return;
        GrowHeaps(n);
        var d = DecrementHeap;
        var inc = IncrementHeap;
        for (int i = 0; i < n; i++)
        {
            var o = Objects[i]!;
            d[i + 1] = new EnbLodHeapEntry { Obj = o, Key = -o.GetValue() };
            inc[i + 1] = new EnbLodHeapEntry { Obj = o, Key = o.GetPostIncrementValue() };
        }
        for (int k = n / 2; k >= 1; k--) SiftDown(d, n, k);
        for (int k = n / 2; k >= 1; k--) SiftDown(inc, n, k);
        EnbRenderObjClass? incremented = null;
        char label = 'A';
        while (true)
        {
            if (label == 'A')
            {
                incremented = null;
                if (budget < TotalCost) { label = 'B'; continue; }
                if (inc[1].Key == AtMaxLod) break;
                incremented = inc[1].Obj!;
                TotalCost -= incremented.GetCost();
                incremented.IncrementLod();
                TotalCost = incremented.GetCost() + TotalCost;
                inc[1].Key = incremented.GetPostIncrementValue();
                SiftDown(inc, n, 1);
                Rekey(d, n, incremented, -incremented.GetValue());
                label = 'C';
                continue;
            }
            if (label == 'C')
            {
                label = TotalCost <= budget ? 'A' : 'B';
                continue;
            }
            if (d[1].Key == -AtMinLod) break;
            var decremented = d[1].Obj!;
            TotalCost -= decremented.GetCost();
            decremented.DecrementLod();
            TotalCost = decremented.GetCost() + TotalCost;
            d[1].Key = -decremented.GetValue();
            SiftDown(d, n, 1);
            Rekey(inc, n, decremented, decremented.GetPostIncrementValue());
            if (ReferenceEquals(decremented, incremented)) break;
            label = 'C';
        }
        ReleaseAll();
    }

    // The tail of 0096F180 and 0096F060: each listed object released and its slot cleared, then the total and the count 0.
    private static void ReleaseAll()
    {
        for (int i = 0; Objects is not null && i < ObjectCount; i++)
        {
            Objects[i]?.ReleaseRef();
            Objects[i] = null;
        }
        TotalCost = 0f;
        ObjectCount = 0;
    }

    /// <summary>0096F620: <see cref="Clear"/>, then the list and the heaps freed and their capacities 0. Retail's one caller is the
    /// WW3D shutdown 00917730, here the end of the one retail host (EnbRetailStaticMeshes).</summary>
    public static void Free()
    {
        ReleaseAll();
        Objects = null;
        ObjectCapacity = 0;
        DecrementHeap = [];
        IncrementHeap = [];
        HeapCapacity = 0;
    }

    // The first entry holding obj gets key; up (0096F530) when the old key is not above it, else down (0096F590).
    private static void Rekey(EnbLodHeapEntry[] heap, int n, EnbRenderObjClass obj, float key)
    {
        for (int k = 1; k <= n; k++)
        {
            if (!ReferenceEquals(heap[k].Obj, obj)) continue;
            float old = heap[k].Key;
            heap[k].Key = key;
            if (old <= key) SiftUp(heap, k); else SiftDown(heap, n, k);
            return;
        }
    }

    /// <summary>0096F060 (RendererResetScenePassState in the database): each listed object released, the total and the
    /// count 0.</summary>
    public static void Clear() => ReleaseAll();

    /// <summary>0096F0C0 (raw): without a list a block of 100, whose size is not stored (00C07544 has no other writer than this
    /// function and 0096F620, and starts at 0); else, when the capacity is not above the count, a block of count + 100 with the
    /// listed objects copied, and that is the capacity. So the second object replaces the first block by one of 101. Then the
    /// object stored and referenced (+4 + 1), the count + 1, and its cost (vt+0x114) added to the total.</summary>
    public static void Add(EnbRenderObjClass obj)
    {
        if (Objects is null) Objects = new EnbRenderObjClass?[100];
        else if (ObjectCapacity <= ObjectCount)
        {
            int capacity = ObjectCount + 100;
            var block = new EnbRenderObjClass?[capacity];
            Array.Copy(Objects, block, ObjectCount);
            Objects = block;
            ObjectCapacity = capacity;
        }
        Objects[ObjectCount] = obj;
        obj.AddRef();
        ObjectCount++;
        TotalCost += obj.GetCost();
    }
}
