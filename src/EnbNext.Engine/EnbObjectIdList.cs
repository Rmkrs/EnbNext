using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Ids of objects, one of them the current one (0x18 bytes with its vtable 00B08C60, whose slots are the destructor and 00846870; constructor 00846330): the way over the navigation points
/// (<see cref="EnbNavigationRoute"/>), also as the packet of the warp has it. 00846900 is reached by nothing. That packet writes it (00846730, 008467B0: EnbWarpPacket); the way out of one
/// (00846430) is for a client that receives it, which this one never does.</summary>
public unsafe struct EnbObjectIdList
{
    /// <summary>+4: the ids.</summary>
    public EnbHeapVector<uint> Ids;

    /// <summary>+0x14: which one is the current one; -1: none.</summary>
    public int Current;

    /// <summary>00846330.</summary>
    public void Construct()
    {
        Ids.Construct();
        Current = 0;
    }

    /// <summary>00846390(right) (RET 4): a copy, in a block for exactly the ids.</summary>
    public void ConstructCopy(EnbObjectIdList* right)
    {
        Ids.ConstructCopy(&right->Ids);
        Current = right->Current;
    }

    /// <summary>008466F0.</summary>
    public void Destruct() => Ids.Destruct();

    /// <summary>vt+4, 00846870: no ids any more; the block stays, and the first is the current one again.</summary>
    public void Clear()
    {
        Ids.Clear();
        Current = 0;
    }

    /// <summary>008467F0: the id of the current one; 0xFFFFFFFF when there is none.</summary>
    public readonly uint CurrentId => (uint)Current < (uint)Ids.Count ? Ids.First[Current] : uint.MaxValue;

    /// <summary>00846830: the current one is the last. Also so with no ids and none current.</summary>
    public readonly bool IsAtLast => Current == Ids.Count - 1;

    /// <summary>008468C0(index) (RET 4): that one is the current one. Behind the last: none, and false.</summary>
    public bool SetCurrent(uint index)
    {
        if (index >= (uint)Ids.Count)
        {
            Current = -1;
            return false;
        }
        Current = (int)index;
        return true;
    }

    /// <summary>00846940(id, ahead) (RET 8): it is one of them, with <paramref name="ahead"/> only from the current one on.</summary>
    public readonly bool Contains(uint id, bool ahead)
    {
        int count = Ids.Count;
        if (ahead && (uint)Current >= (uint)count) return false;
        for (int i = ahead ? Current : 0; i < count; i++)
            if (Ids.First[i] == id) return true;
        return false;
    }
}
