namespace EnbNext.RetailMath;

/// <summary>A multi-list node (0x14 bytes in retail) between objects on the retail heap. The managed objects have the same class as
/// EnbMultiListNode in the renderer.</summary>
public unsafe struct EnbHeapMultiListNode
{
    /// <summary>+0x00: the previous node of the list; the next free node while it is in the pool.</summary>
    public EnbHeapMultiListNode* Prev;
    /// <summary>+0x04: the next node of the list.</summary>
    public EnbHeapMultiListNode* Next;
    /// <summary>+0x08: the next node on the object's chain.</summary>
    public EnbHeapMultiListNode* ChainNext;
    /// <summary>+0x0C.</summary>
    public EnbHeapMultiListObject* Object;
    /// <summary>+0x10.</summary>
    public EnbHeapMultiList* List;
}

/// <summary>The node pool 00C1E1C0 for heap objects: blocks of 0x100 nodes from AllocateMemory, never given back. Retail has one pool;
/// the port has a second one, of the renderer, because its objects are managed.</summary>
public static unsafe class EnbHeapMultiListNodePool
{
    private const int NodesInABlock = 0x100;
    private static uint s_lock;                      // 00C1E1D0
    private static EnbHeapMultiListNode* s_free;     // 00C1E1C0
    private static void** s_blocks;                  // 00C1E1C4: +0 of a block is the one before it

    /// <summary>00C1E1C8.</summary>
    public static int FreeCount { get; private set; }
    /// <summary>00C1E1CC.</summary>
    public static int TotalCount { get; private set; }

    /// <summary>Inline in 009D1040, 009D1160 and 009D1270. The new block is allocated with the lock held. Not in retail, which knows no failure there: without memory the lock is given back, and the lists are as they were; or the next one who wants a node waits for good.</summary>
    internal static EnbHeapMultiListNode* Allocate()
    {
        EnbHeapMultiListNode* node;
        EnbMemoryAllocator.Acquire(ref s_lock);
        try
        {
            node = s_free;
            if (node == null)
            {
                void** before = s_blocks;
                s_blocks = (void**)EnbRetailHeap.AllocateMemory((uint)(sizeof(void*) + NodesInABlock * sizeof(EnbHeapMultiListNode)));
                *s_blocks = before;
                node = s_free = (EnbHeapMultiListNode*)(s_blocks + 1);
                for (int i = 0; i < NodesInABlock; i++) node[i].Prev = node + i + 1;
                node[NodesInABlock - 1].Prev = null;
                FreeCount += NodesInABlock;
                TotalCount += NodesInABlock;
            }
            FreeCount--;
            s_free = node->Prev;
        }
        finally { Volatile.Write(ref s_lock, 0); }
        *node = default;
        return node;
    }

    /// <summary>Inline in 009D13A0, 009D1430 and 009D0F50: to the front of the free list; the other words stay.</summary>
    internal static void Free(EnbHeapMultiListNode* node)
    {
        EnbMemoryAllocator.Acquire(ref s_lock);
        node->Prev = s_free;
        FreeCount++;
        s_free = node;
        Volatile.Write(ref s_lock, 0);
    }
}

/// <summary>MultiListObjectClass (vtable 00AE84DC): the first base of an object on the retail heap that can lie in multi-lists. Its first word is
/// the object's own vtable, which the derived class types; the second its chain of nodes, one for each list it is in.</summary>
public unsafe struct EnbHeapMultiListObject
{
    /// <summary>+0x00.</summary>
    public void* Vt;
    /// <summary>+0x04.</summary>
    public EnbHeapMultiListNode* Head;

    /// <summary>009D0F50, its destructor: out of every list. (The vtable 00AE80E4 it writes is not kept: nothing calls it after this.)</summary>
    public static void Destruct(EnbHeapMultiListObject* self)
    {
        for (EnbHeapMultiListNode* head = self->Head; head != null; head = self->Head)
            Unlink(self, FindOnChain(self, head->List, out EnbHeapMultiListNode* before), before);
    }

    internal static EnbHeapMultiListNode* FindOnChain(EnbHeapMultiListObject* self, EnbHeapMultiList* list, out EnbHeapMultiListNode* before)
    {
        before = null;
        EnbHeapMultiListNode* node = self->Head;
        while (node != null && node->List != list)
        {
            before = node;
            node = node->ChainNext;
        }
        return node;
    }

    internal static void Unlink(EnbHeapMultiListObject* self, EnbHeapMultiListNode* node, EnbHeapMultiListNode* before)
    {
        node->Prev->Next = node->Next;
        node->Next->Prev = node->Prev;
        if (before == null) self->Head = node->ChainNext;
        else before->ChainNext = node->ChainNext;
        EnbHeapMultiListNodePool.Free(node);
    }
}

/// <summary>The multi-list (vtable 00AEA78C, +4 its sentinel node) of objects on the retail heap. It lies inside its owner, and
/// the nodes point at it: it must not move, so it is a part of a heap object, never a local that is copied.</summary>
public unsafe struct EnbHeapMultiList
{
    /// <summary>+0x04: its +0 is the last node, its +4 the first.</summary>
    public EnbHeapMultiListNode Sentinel;

    /// <summary>00494E10.</summary>
    public static void Construct(EnbHeapMultiList* self)
    {
        self->Sentinel = default;
        self->Sentinel.Prev = self->Sentinel.Next = &self->Sentinel;
    }

    /// <summary>The derived destructors, 0097B450 and the like: popped until it is empty.</summary>
    public static void Destruct(EnbHeapMultiList* self)
    {
        while (self->Sentinel.Next != &self->Sentinel) PopFirst(self);
    }

    /// <summary>A node of the object's chain names this list (inline in 009D1040, 009D1160 and 009D1270).</summary>
    public static bool Contains(EnbHeapMultiList* self, EnbHeapMultiListObject* item) => EnbHeapMultiListObject.FindOnChain(item, self, out _) != null;

    // A new node on the object's chain, linked behind the node given.
    private static bool Link(EnbHeapMultiList* self, EnbHeapMultiListObject* item, EnbHeapMultiListNode* before)
    {
        EnbHeapMultiListNode* node = EnbHeapMultiListNodePool.Allocate();
        node->Object = item;
        node->ChainNext = item->Head;
        item->Head = node;
        node->Prev = before;
        node->Next = before->Next;
        before->Next->Prev = node;
        before->Next = node;
        node->List = self;
        return true;
    }

    /// <summary>009D1040(item, only once): to the front; false when it is in the list already and may be there only once.</summary>
    public static bool AddHead(EnbHeapMultiList* self, EnbHeapMultiListObject* item, bool onlyOnce) =>
        !(onlyOnce && Contains(self, item)) && Link(self, item, &self->Sentinel);

    /// <summary>009D1160(item, only once): to the end.</summary>
    public static bool AddTail(EnbHeapMultiList* self, EnbHeapMultiListObject* item, bool onlyOnce) =>
        !(onlyOnce && Contains(self, item)) && Link(self, item, self->Sentinel.Prev);

    /// <summary>009D1270(item, after, only once): behind the first node of <paramref name="after"/>'s chain that names this list. Retail reads the
    /// node before it tests it for null, so an "after" that is not in the list ends there; so does this.</summary>
    public static bool AddAfter(EnbHeapMultiList* self, EnbHeapMultiListObject* item, EnbHeapMultiListObject* after, bool onlyOnce)
    {
        if (onlyOnce && Contains(self, item)) return false;
        EnbHeapMultiListNode* before = after->Head;
        while (before->List != self) before = before->ChainNext;
        return Link(self, item, before);
    }

    /// <summary>009D13A0(item): the first node of its chain that names this list; false when none does.</summary>
    public static bool Remove(EnbHeapMultiList* self, EnbHeapMultiListObject* item)
    {
        EnbHeapMultiListNode* node = EnbHeapMultiListObject.FindOnChain(item, self, out EnbHeapMultiListNode* before);
        if (node == null) return false;
        EnbHeapMultiListObject.Unlink(item, node, before);
        return true;
    }

    /// <summary>009D1430: the first object, out of the list, or null. It is the first node of the object's chain with this list that goes.</summary>
    public static EnbHeapMultiListObject* PopFirst(EnbHeapMultiList* self)
    {
        if (self->Sentinel.Next == &self->Sentinel) return null;
        EnbHeapMultiListObject* item = self->Sentinel.Next->Object;
        Remove(self, item);
        return item;
    }
}
