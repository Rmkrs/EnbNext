namespace EnbNext.RetailRender;

/// <summary>A view-interface pool node (8 bytes: +0 its next, +4 its object) of the lists like the mesh's +0x20 of the
/// window message table (EnbWindowMessages) and of the asset manager's Font3D data list (EnbSList); the pool
/// (FreeViewInterfaceNodeHead) hands nodes out of 0x804-byte blocks of 0x100 (00430370 and its inline copies) and takes
/// them back (00430450, as 005B8640 returns them). Type: +0x8.</summary>
public sealed class EnbBridgeMeshPoolNode
{
    /// <summary>+0: the next node.</summary>
    public EnbBridgeMeshPoolNode? Next0;
    /// <summary>+4: the object.</summary>
    public object? Value4;
    /// <summary>TotalViewInterfaceNodeCount.</summary>
    public static int TotalCount;

    /// <summary>00430370(&amp;FreeViewInterfaceNodeHead) (fastcall): under the lock, no free node -&gt; a new block
    /// (ViewInterfaceNodeBlockHead) of 0x100 nodes, each linked to the next, the last to none, the free and total counts +
    /// 0x100; the free head taken (the head = its next), the free count - 1.</summary>
    public static EnbBridgeMeshPoolNode Allocate()
    {
        lock (AllocatorLock)
        {
            if (FreeHead is null)
            {
                EnbBridgeMeshPoolNode? next = null;
                for (int i = 0; i < 0x100; i++) next = new EnbBridgeMeshPoolNode { Next0 = next };
                FreeHead = next;
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            var node = FreeHead!;
            FreeHead = node.Next0;
            FreeCount--;
            return node;
        }
    }

    /// <summary>FreeViewInterfaceNodeHead.</summary>
    public static EnbBridgeMeshPoolNode? FreeHead;
    /// <summary>FreeViewInterfaceNodeCount.</summary>
    public static int FreeCount;
    /// <summary>ViewInterfaceNodeAllocatorLock.</summary>
    private static readonly object AllocatorLock = new();

    /// <summary>The pool return under ViewInterfaceNodeAllocatorLock: +0 = the free head, the count + 1, the head = it. Retail leaves the
    /// object in +4; here that would keep it alive.</summary>
    public static void Free(EnbBridgeMeshPoolNode node)
    {
        lock (AllocatorLock)
        {
            node.Value4 = null;
            node.Next0 = FreeHead;
            FreeCount++;
            FreeHead = node;
        }
    }
}
