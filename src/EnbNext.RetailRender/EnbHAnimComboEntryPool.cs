namespace EnbNext.RetailRender;

/// <summary>Retail's own pool of the 0x18-byte combo entries (static initializer 009312E0): the free head 00C00708, the
/// block chain 00C0070C, the free count 00C00710, the total 00C00714, the allocator spin lock 00C00718. A block (0x1804
/// bytes) holds its chain link and 0x100 entries. Blocks are only freed at process exit (00931310).</summary>
public static class EnbHAnimComboEntryPool
{
    /// <summary>One 0x1804-byte block: +0 the link to the previous block, then 0x100 entries.</summary>
    private sealed class Block
    {
        public Block? Link;
        public readonly EnbHAnimComboEntry[] Entries = new EnbHAnimComboEntry[0x100];
    }

    private static readonly Lock SpinLock = new();
    private static EnbHAnimComboEntry? s_free;
    private static Block? s_blocks;

    /// <summary>00C00710: entries on the free list.</summary>
    public static int FreeCount { get; private set; }

    /// <summary>00C00714: entries in every block.</summary>
    public static int TotalCount { get; private set; }

    /// <summary>005170F0 (inlined in 00931660) with the constructor 00931350(shared) every caller runs on the entry:
    /// with the free list empty a new block is linked to the block chain, its 0x100 entries chained in address order
    /// through +0 (the last one null) and both counts + 0x100; then the free head is taken and the free count -
    /// 1.</summary>
    public static EnbHAnimComboEntry Allocate(bool shared)
    {
        EnbHAnimComboEntry entry;
        lock (SpinLock)
        {
            if (s_free is null)
            {
                var block = new Block { Link = s_blocks };
                s_blocks = block;
                var entries = block.Entries;
                for (int i = 0; i < entries.Length; i++) entries[i] = new EnbHAnimComboEntry(false);
                for (int i = 0; i < entries.Length - 1; i++) entries[i].NextFree = entries[i + 1];
                entries[^1].NextFree = null;
                s_free = entries[0];
                FreeCount += 0x100;
                TotalCount += 0x100;
            }
            entry = s_free;
            s_free = entry.NextFree;
            FreeCount--;
        }
        entry.NextFree = null;
        entry.Construct(shared);
        return entry;
    }

    /// <summary>The inline free of 009318E0, 009317C0 and 005DD2E0, after 00931410: +0 (the animation) becomes the link
    /// to the old free head, the free count + 1, the entry the free head. The other words stay as they were.</summary>
    public static void Free(EnbHAnimComboEntry entry)
    {
        lock (SpinLock)
        {
            entry.Anim = null;
            entry.NextFree = s_free;
            FreeCount++;
            s_free = entry;
        }
    }
}
