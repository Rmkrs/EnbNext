namespace EnbNext.RetailMath;

/// <summary>A node of <see cref="EnbHeapIntMap{T}"/> (0x18 bytes in retail with a pointer as the value).</summary>
public unsafe struct EnbHeapIntMapNode<T> where T : unmanaged
{
    /// <summary>+0x00 / +0x04 / +0x08. Of the head node: the first node, the root, the last node.</summary>
    public EnbHeapIntMapNode<T>* Left, Parent, Right;
    /// <summary>+0x0C.</summary>
    public int Key;
    /// <summary>+0x10.</summary>
    public T Value;
    /// <summary>+0x14: 0 red, 1 black.</summary>
    public int Colour;
}

/// <summary>The MSVC 6 library's std::map from an int on the retail heap (0x10 bytes in retail), as the client has it for who waits for an object's verbs (0081F430, 0081FB20,
/// 0081FD50, 00820440): the red-black tree of <see cref="EnbHeapIntSet"/> with a value in each node. What the values hold is the owner's. Taking a single entry out (0081FE70)
/// is not here: no caller does it.</summary>
public unsafe struct EnbHeapIntMap<T> where T : unmanaged
{
    /// <summary>+0x00, +0x01: the allocator and the comparison, copied and never read. (+0x08, equal keys allowed, is 0.)</summary>
    public byte Allocator;
    /// <summary>+0x04.</summary>
    public EnbHeapIntMapNode<T>* Head;
    /// <summary>+0x0C.</summary>
    public int Count;

    // 00BE8E7C and its count 00BE8E78: the nil node all maps of a kind share. The first map makes it, the last one frees it, both under a lock.
    private static EnbHeapIntMapNode<T>* s_nil;
    private static int s_maps;
    private static readonly Lock s_lock = new();

    /// <summary>An empty map.</summary>
    public void Construct()
    {
        lock (s_lock)
        {
            if (s_nil == null)
            {
                s_nil = EnbRetailHeap.AllocateMemory<EnbHeapIntMapNode<T>>();
                s_nil->Parent = null;
                s_nil->Colour = 1;
                s_nil->Left = null;
                s_nil->Right = null;
            }
            s_maps++;
        }
        Head = EnbRetailHeap.AllocateMemory<EnbHeapIntMapNode<T>>();
        Head->Parent = s_nil;
        Head->Colour = 0;
        Count = 0;
        Head->Left = Head;
        Head->Right = Head;
    }

    /// <summary>The destructor 0081F430: all nodes (00820340), the head, and the nil node with the last map.</summary>
    public void Destruct()
    {
        Erase(Head->Parent);
        EnbRetailHeap.FreeMemory(Head);
        Head = null;
        Count = 0;
        lock (s_lock)
        {
            if (--s_maps != 0) return;
            EnbRetailHeap.FreeMemory(s_nil);
            s_nil = null;
        }
    }

    // 00820340
    private static void Erase(EnbHeapIntMapNode<T>* node)
    {
        while (node != s_nil)
        {
            Erase(node->Right);
            var left = node->Left;
            EnbRetailHeap.FreeMemory(node);
            node = left;
        }
    }

    /// <summary>0081FC50: the node of the smallest number, <see cref="Head"/> in an empty map.</summary>
    public readonly EnbHeapIntMapNode<T>* First => Head->Left;

    /// <summary>0081FDE0: the node behind this one, <see cref="Head"/> behind the last.</summary>
    public static EnbHeapIntMapNode<T>* Next(EnbHeapIntMapNode<T>* node)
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

    // 00820750
    private static EnbHeapIntMapNode<T>* Previous(EnbHeapIntMapNode<T>* node)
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

    /// <summary>find(key) (0081FD50): <see cref="Head"/> when it is not there.</summary>
    public readonly EnbHeapIntMapNode<T>* Find(int key)
    {
        var found = Head;
        for (var at = Head->Parent; at != s_nil;)
        {
            if (at->Key < key) at = at->Right;
            else
            {
                found = at;
                at = at->Left;
            }
        }
        return found != Head && found->Key <= key ? found : Head;
    }

    /// <summary>insert(key, value) (0081FB20): the new node, or the one that is there already, whose value stays.</summary>
    public EnbHeapIntMapNode<T>* Insert(int key, T value)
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
            if (before == Head->Left) return InsertAt(parent, key, value);
            before = Previous(before);
        }
        return before->Key < key ? InsertAt(parent, key, value) : before;
    }

    // 00820440. Its first argument, the place, is always the nil node here.
    private EnbHeapIntMapNode<T>* InsertAt(EnbHeapIntMapNode<T>* parent, int key, T value)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbHeapIntMapNode<T>>();
        made->Parent = parent;
        made->Colour = 0;
        made->Left = s_nil;
        made->Right = s_nil;
        made->Key = key;
        made->Value = value;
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
        return made;
    }

    // The two rotations, inline in 00820440.
    private void Rotate(EnbHeapIntMapNode<T>* node, bool toLeft)
    {
        EnbHeapIntMapNode<T>* up;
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
