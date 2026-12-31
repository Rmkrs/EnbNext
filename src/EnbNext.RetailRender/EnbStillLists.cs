using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>Multi-lists of objects on the retail heap that lie inside an owner which is managed here (a container, the mesh renderer): the nodes point at a
/// list, so it must not move. They live and go with their owner; nothing has to be freed.</summary>
internal sealed unsafe class EnbStillLists
{
    private readonly EnbHeapMultiList[] _lists;
    private readonly EnbHeapMultiList* _first;

    public EnbStillLists(int count)
    {
        _lists = GC.AllocateArray<EnbHeapMultiList>(count, pinned: true);
        _first = (EnbHeapMultiList*)Unsafe.AsPointer(ref _lists[0]);
        for (int i = 0; i < count; i++) EnbHeapMultiList.Construct(_first + i);
    }

    public EnbHeapMultiList* At(int index) => (uint)index < (uint)_lists.Length ? _first + index : throw new ArgumentOutOfRangeException(nameof(index));
}
