namespace EnbNext.RetailRender;

/// <summary>A material-pass task (0xC bytes): +0 the pass, +4 the mesh, +8 the next task. A free task's +0 links the
/// free list (here <see cref="Next"/> does).</summary>
public sealed class EnbMaterialTask
{
    /// <summary>+0.</summary>
    public EnbMaterialPassClass? Pass;
    /// <summary>+4.</summary>
    public EnbMeshClass? Mesh;
    /// <summary>+8.</summary>
    public EnbMaterialTask? Next;
}

/// <summary>The material-task pool 00977940 / 00977C20 / 009789F0 / 009797A0 share: the spin
/// lock EnbMaterialTaskPoolLock (00C075C8, 009CEFF0), the free head EnbMaterialTaskFreeHead (00C075B8), the slab chain
/// EnbMaterialTaskSlabHead (00C075BC; each slab 0xC04 bytes: the previous slab, then 0x100 tasks chained, the last with
/// no next), the free count EnbMaterialTaskFreeCount (00C075C0) and the total 00C075C4.</summary>
public static class EnbMaterialTaskPool
{
    private static readonly object PoolLock = new();

    /// <summary>00C075B8.</summary>
    public static EnbMaterialTask? FreeHead { get; private set; }
    /// <summary>00C075C0.</summary>
    public static int FreeCount { get; private set; }
    /// <summary>00C075C4.</summary>
    public static int TotalCount { get; private set; }
    /// <summary>The slabs on 00C075BC.</summary>
    public static int SlabCount { get; private set; }

    /// <summary>The allocation half of 00977940: under the lock, an empty free list gets a new slab of 0x100 chained tasks
    /// (both counts + 0x100); the head leaves the list and the free count drops by one.</summary>
    public static EnbMaterialTask Allocate()
    {
        lock (PoolLock)
        {
            if (FreeHead is null)
            {
                EnbMaterialTask? head = null;
                for (int i = 0; i < 0x100; i++) head = new EnbMaterialTask { Next = head };
                FreeHead = head;
                SlabCount++;
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            var task = FreeHead!;
            FreeHead = task.Next;
            FreeCount--;
            return task;
        }
    }

    /// <summary>The return half of 00977C20 / 009789F0 / 009797A0: under the lock the task heads the free list, the free
    /// count + 1.</summary>
    public static void Free(EnbMaterialTask task)
    {
        lock (PoolLock)
        {
            task.Pass = null;
            task.Mesh = null;
            task.Next = FreeHead;
            FreeHead = task;
            FreeCount++;
        }
    }
}
