namespace EnbNext.RetailRender;

/// <summary>Retail's poly task pool: slabs of 0xC04 bytes, each a link and 0x100 tasks, chained from 00C075A4 with the newest in front; the
/// free tasks from 00C075A0, their count 00C075A8, the count of all 00C075AC, the lock 00C075B0. The slabs are never freed. A task holds a
/// category range and a counted mesh, which is managed, so a slab stays a managed object.</summary>
public static unsafe class EnbPolyTaskPool
{
    private const int SlabTasks = 0x100;

    /// <summary>One slab: +0 the slab made before it, +4 the tasks.</summary>
    public sealed class Slab
    {
        public Slab? Next;
        public readonly EnbPolyTask[] Tasks = new EnbPolyTask[SlabTasks];
    }

    private static readonly Lock PoolLock = new();
    private static int _freeHead;
    private static EnbPolyTask[][] s_slabs = []; // by the order they were made in

    /// <summary>The task with this number.</summary>
    public static EnbPolyTask At(int number) => Volatile.Read(ref s_slabs)[(number - 1) / SlabTasks][(number - 1) % SlabTasks];

    /// <summary>00C075A4.</summary>
    public static Slab? SlabHead { get; private set; }
    /// <summary>00C075A8.</summary>
    public static int FreeCount { get; private set; }
    /// <summary>00C075AC.</summary>
    public static int Capacity { get; private set; }

    /// <summary>The start of 009776F0, also inline in 00977940, 00977B00 and 00979620: the first free task; without one, a new slab first,
    /// its tasks free in their order.</summary>
    public static EnbPolyTask Take()
    {
        lock (PoolLock)
        {
            if (_freeHead == 0)
            {
                var slab = new Slab { Next = SlabHead };
                SlabHead = slab;
                var tasks = slab.Tasks;
                for (int i = SlabTasks - 1; i >= 0; i--) tasks[i] = new EnbPolyTask { Number = Capacity + i + 1, Next = i + 1 < SlabTasks ? Capacity + i + 2 : 0 };
                Volatile.Write(ref s_slabs, [.. s_slabs, tasks]);
                _freeHead = tasks[0].Number;
                FreeCount += SlabTasks;
                Capacity += SlabTasks;
            }
            var task = At(_freeHead);
            _freeHead = task.Next;
            task.Next = 0;
            FreeCount--;
            return task;
        }
    }

    /// <summary>The end of 0097A230's loop: the task in front of the free ones. It lets go of what it held.</summary>
    public static void Return(EnbPolyTask task)
    {
        lock (PoolLock)
        {
            task.Record = null;
            task.Mesh = null;
            task.Next = _freeHead;
            _freeHead = task.Number;
            FreeCount++;
        }
    }
}
