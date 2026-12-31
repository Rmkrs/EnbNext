namespace EnbNext.RetailMath;

/// <summary>The MSVC 6 library's std::list on the retail heap (0xC bytes in retail: the allocator, the head, the count), as the client's classes have it inline: a head without an entry, and a block for each
/// entry with the one behind it and the one before it. An entry that holds blocks of its own needs its class's destructor.</summary>
public unsafe struct EnbHeapList<T> where T : unmanaged
{
    public struct Node
    {
        /// <summary>+0x00, +0x04; of the head: the first and the last entry.</summary>
        public Node* Next, Previous;
        /// <summary>+0x08; the head's is written by nobody.</summary>
        public T Value;
    }

    /// <summary>+0x04: the head, which is also behind the last entry.</summary>
    public Node* Head;
    /// <summary>+0x08.</summary>
    public int Count;

    public void Construct()
    {
        Head = EnbRetailHeap.AllocateMemory<Node>();
        Head->Next = Head->Previous = Head;
        Count = 0;
    }

    public readonly Node* First => Head->Next;

    /// <summary>insert(end, 1, value) (004B55A0 and the like): a node before the head; its entry is for the caller to construct.</summary>
    public T* Append()
    {
        var node = EnbRetailHeap.AllocateMemory<Node>();
        node->Next = Head;
        node->Previous = Head->Previous;
        Head->Previous = node;
        node->Previous->Next = node;
        Count++;
        return &node->Value;
    }

    /// <summary>erase(place) (004B5560): the entry goes; the one behind it.</summary>
    public Node* Erase(Node* node, delegate*<T*, void> destruct = null)
    {
        var next = node->Next;
        node->Previous->Next = next;
        next->Previous = node->Previous;
        if (destruct != null) destruct(&node->Value);
        EnbRetailHeap.FreeMemory(node);
        Count--;
        return next;
    }

    /// <summary>erase(begin, end) (004B55F0).</summary>
    public void Clear(delegate*<T*, void> destruct = null)
    {
        for (var node = Head->Next; node != Head;) node = Erase(node, destruct);
    }

    public void Destruct(delegate*<T*, void> destruct = null)
    {
        Clear(destruct);
        EnbRetailHeap.FreeMemory(Head);
        Head = null;
    }
}
