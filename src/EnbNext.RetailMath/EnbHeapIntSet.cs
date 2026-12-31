namespace EnbNext.RetailMath;

/// <summary>A node of <see cref="EnbHeapIntSet"/> (0x14 bytes in retail).</summary>
public unsafe struct EnbHeapIntSetNode
{
    /// <summary>+0x00 / +0x04 / +0x08. Of the head node: the first node, the root, the last node.</summary>
    public EnbHeapIntSetNode* Left, Parent, Right;
    /// <summary>+0x0C.</summary>
    public int Key;
    /// <summary>+0x10: 0 red, 1 black.</summary>
    public int Colour;
}

/// <summary>The MSVC 6 library's std::set of int on the retail heap (0x10 bytes in retail), as the lists of verbs have it: a red-black tree in the
/// order of the numbers, each of them once.</summary>
public unsafe struct EnbHeapIntSet
{
    /// <summary>+0x00, +0x01: the allocator and the comparison, copied and never read. (+0x08, equal keys allowed, is 0.)</summary>
    public byte Allocator;
    /// <summary>+0x04.</summary>
    public EnbHeapIntSetNode* Head;
    /// <summary>+0x0C.</summary>
    public int Count;

    // 00BE5E74: the nil node all sets share; 00BF43DC counts the sets. The first one makes it, the last one frees it, both under a lock.
    private static EnbHeapIntSetNode* s_nil;
    private static int s_sets;
    private static readonly Lock s_lock = new();

    /// <summary>008B0940. Retail makes a nil node each time and frees it when there is one already.</summary>
    public void Construct()
    {
        lock (s_lock)
        {
            if (s_nil == null)
            {
                s_nil = EnbRetailHeap.AllocateMemory<EnbHeapIntSetNode>();
                s_nil->Parent = null;
                s_nil->Colour = 1;
                s_nil->Left = null;
                s_nil->Right = null;
            }
            s_sets++;
        }
        Head = EnbRetailHeap.AllocateMemory<EnbHeapIntSetNode>();
        Head->Parent = s_nil;
        Head->Colour = 0;
        Count = 0;
        Head->Left = Head;
        Head->Right = Head;
    }

    /// <summary>The destructor (inline in 008AEFE0 and 008AFBB0): all nodes (008B0730, 008B0FD0), the head, and the nil node with the last set.</summary>
    public void Destruct()
    {
        Erase(Head->Parent);
        EnbRetailHeap.FreeMemory(Head);
        Head = null;
        Count = 0;
        lock (s_lock)
        {
            if (--s_sets != 0) return;
            EnbRetailHeap.FreeMemory(s_nil);
            s_nil = null;
        }
    }

    // 008B0FD0
    private static void Erase(EnbHeapIntSetNode* node)
    {
        while (node != s_nil)
        {
            Erase(node->Right);
            var left = node->Left;
            EnbRetailHeap.FreeMemory(node);
            node = left;
        }
    }

    /// <summary>008B0420: the node of the smallest number, <see cref="Head"/> in an empty set.</summary>
    public readonly EnbHeapIntSetNode* First => Head->Left;

    /// <summary>008B1390: the node behind this one, <see cref="Head"/> behind the last.</summary>
    public static EnbHeapIntSetNode* Next(EnbHeapIntSetNode* node)
    {
        if (node->Right != s_nil)
        {
            node = node->Right;
            while (node->Left != s_nil) node = node->Left;
            return node;
        }
        var parent = node->Parent;
        while (node == parent->Right)
        {
            node = parent;
            parent = parent->Parent;
        }
        return node->Right != parent ? parent : node;
    }

    // 008B1510
    private static EnbHeapIntSetNode* Previous(EnbHeapIntSetNode* node)
    {
        if (node->Colour == 0 && node->Parent->Parent == node) return node->Right;
        if (node->Left != s_nil)
        {
            node = node->Left;
            while (node->Right != s_nil) node = node->Right;
            return node;
        }
        var parent = node->Parent;
        while (node == parent->Left)
        {
            node = parent;
            parent = parent->Parent;
        }
        return parent;
    }

    /// <summary>insert(value) (008B0460): false when the number is there already.</summary>
    public bool Insert(int key)
    {
        var parent = Head;
        bool less = true;
        for (var at = Head->Parent; at != s_nil;)
        {
            parent = at;
            less = key < at->Key;
            at = less ? at->Left : at->Right;
        }
        var before = parent;
        if (less)
        {
            if (before == Head->Left)
            {
                InsertAt(parent, key);
                return true;
            }
            before = Previous(before);
        }
        if (before->Key >= key) return false;
        InsertAt(parent, key);
        return true;
    }

    // 008B1020. Its second argument, the place, is always the nil node here.
    private void InsertAt(EnbHeapIntSetNode* parent, int key)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbHeapIntSetNode>();
        made->Parent = parent;
        made->Colour = 0;
        made->Left = s_nil;
        made->Right = s_nil;
        made->Key = key;
        Count++;
        if (parent == Head || key < parent->Key)
        {
            parent->Left = made;
            if (parent == Head)
            {
                Head->Parent = made;
                Head->Right = made;
            }
            else if (parent == Head->Left) Head->Left = made;
        }
        else
        {
            parent->Right = made;
            if (parent == Head->Right) Head->Right = made;
        }
        for (var node = made; node != Head->Parent && node->Parent->Colour == 0;)
        {
            var above = node->Parent->Parent;
            bool left = node->Parent == above->Left;
            var uncle = left ? above->Right : above->Left;
            if (uncle->Colour == 0)
            {
                node->Parent->Colour = 1;
                uncle->Colour = 1;
                above->Colour = 0;
                node = above;
                continue;
            }
            if (node == (left ? node->Parent->Right : node->Parent->Left))
            {
                node = node->Parent;
                Rotate(node, left);
            }
            node->Parent->Colour = 1;
            node->Parent->Parent->Colour = 0;
            Rotate(node->Parent->Parent, !left);
        }
        Head->Parent->Colour = 1;
    }

    // The two rotations, inline in 008B1020.
    private void Rotate(EnbHeapIntSetNode* node, bool toLeft)
    {
        EnbHeapIntSetNode* up;
        if (toLeft)
        {
            up = node->Right;
            node->Right = up->Left;
            if (up->Left != s_nil) up->Left->Parent = node;
        }
        else
        {
            up = node->Left;
            node->Left = up->Right;
            if (up->Right != s_nil) up->Right->Parent = node;
        }
        up->Parent = node->Parent;
        if (node == Head->Parent) Head->Parent = up;
        else if (node == node->Parent->Left) node->Parent->Left = up;
        else node->Parent->Right = up;
        if (toLeft) up->Left = node;
        else up->Right = node;
        node->Parent = up;
    }
}
