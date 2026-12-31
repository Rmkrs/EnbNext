using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The std::list of the MSVC 6 library on the retail heap (<see cref="EnbHeapList{T}"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)] // it counts the blocks of the heap that all share
public sealed unsafe class EnbHeapListTests
{
    private static int s_gone;

    private static void Forget(int* value) => s_gone += *value;

    private static string Forwards(EnbHeapList<int>* list)
    {
        List<int> values = [];
        for (var node = list->First; node != list->Head && values.Count < 100; node = node->Next) values.Add(node->Value);
        return string.Join(" ", values);
    }

    private static string Backwards(EnbHeapList<int>* list)
    {
        List<int> values = [];
        for (var node = list->Head->Previous; node != list->Head && values.Count < 100; node = node->Previous) values.Add(node->Value);
        return string.Join(" ", values);
    }

    [Fact]
    public void What_is_in_it_stands_in_a_ring_and_goes_with_it()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        EnbHeapList<int> list = default;
        list.Construct();
        Assert.Equal(before + 1, heap->GetUsedBlocks()); // the node between the last and the first
        Assert.Equal("", Forwards(&list));
        for (int i = 1; i <= 5; i++) *list.Append() = i;
        Assert.Equal((before + 6, "1 2 3 4 5", "5 4 3 2 1"), (heap->GetUsedBlocks(), Forwards(&list), Backwards(&list)));
        s_gone = 0;
        list.Erase(list.First->Next->Next, &Forget);
        Assert.Equal((3, before + 5, "1 2 4 5", "5 4 2 1"), (s_gone, heap->GetUsedBlocks(), Forwards(&list), Backwards(&list)));
        list.Erase(list.First, &Forget);
        list.Erase(list.Head->Previous, &Forget);
        Assert.Equal((9, "2 4", "4 2"), (s_gone, Forwards(&list), Backwards(&list)));
        s_gone = 0;
        list.Clear(&Forget);
        Assert.Equal((6, before + 1, ""), (s_gone, heap->GetUsedBlocks(), Forwards(&list)));
        *list.Append() = 7;
        *list.Append() = 8;
        Assert.Equal(("7 8", "8 7"), (Forwards(&list), Backwards(&list)));
        s_gone = 0;
        list.Destruct(&Forget);
        Assert.Equal((15, before), (s_gone, heap->GetUsedBlocks()));
    }
}
