using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The asset manager's hierarchy-tree table at +0x38 (built by 00963EC0): +0x00 the count, +0x04 4096 tree slots, +0x4004 the
/// table of their names (0x10 bytes).</summary>
public sealed class EnbHTreeManager
{
    /// <summary>+0x00.</summary>
    public int Count;
    /// <summary>+0x04: 0x1000 slots (00963EC0 zeroes them).</summary>
    public readonly EnbHTreeClass?[] Slots = new EnbHTreeClass?[0x1000];
    /// <summary>+0x4004: the lowered names. Retail's value is the tree's address, the port's the tree's slot. Nothing frees its two blocks
    /// yet (the destructor of the asset manager).</summary>
    public EnbHashTemplateClass<int> Names = new();

    /// <summary>00964130(loader): a 0x1C-byte tree (00988AD0) loaded by 00988EC0. 1 when the load fails or a tree has that name already
    /// (_stricmp 00A2A9A0); the new one is then destroyed. Else it takes the next slot and an entry under its lowered name, and 0.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        var tree = EnbHTreeClass.CreateEmpty();
        if (tree.Load(loader) != 0)
        {
            tree.Destroy();
            return 1;
        }
        for (int i = 0; i < Count; i++)
        {
            if (Slots[i] is not { } slot || !EnbInfluenceRoom.AsciiEqualsIgnoreCase(tree.Name, slot.Name)) continue;
            tree.Destroy();
            return 1;
        }
        Slots[Count] = tree;
        Count++;
        var name = EnbStringClass.LoweredCopy(tree.Name);
        Names.Add(in name, Count - 1);
        name.Free();
        return 0;
    }

    /// <summary>00964090: every chain of the name table goes to its unused entries, then each tree is destroyed (00988C20) and freed, and its
    /// slot emptied.</summary>
    public void FreeAll()
    {
        Names.Clear();
        for (int i = 0; i < 0x1000; i++)
        {
            if (Slots[i] is not { } tree) continue;
            tree.Destroy();
            Slots[i] = null;
        }
        Count = 0;
    }

    /// <summary>The destructor 00963F00: as <see cref="FreeAll"/>, then the name table's two blocks.</summary>
    public void Destroy()
    {
        FreeAll();
        Names.Destruct();
    }

    /// <summary>00964380(name): the tree of the lowered name, or null.</summary>
    public unsafe EnbHTreeClass? Find(ReadOnlySpan<char> name)
    {
        var lowered = EnbStringClass.LoweredCopy(name);
        int entry = Names.Find(in lowered);
        var tree = entry == -1 ? null : Slots[Names.Entries[entry].Value];
        lowered.Free();
        return tree;
    }
}
