namespace EnbNext.RetailRender.Tests;

/// <summary>Retail's lists made and read by the tests (the walk of a multi-list: EnbMultiListTestItems).</summary>
internal static class MultiListTestExtensions
{
    public static List<T> Items<T>(this EnbSimpleDynVecClass<T> vector) => vector.Data is null ? [] : [.. vector.Data.Take(vector.Count)];

    /// <summary>The elements in use of a vector on the retail heap.</summary>
    public static T[] Items<T>(this EnbHeapSimpleDynVec<T> vector) where T : unmanaged => vector.Entries.ToArray();

    /// <summary>The whole array.</summary>
    public static T[] Items<T>(this EnbHeapSimpleVec<T> vector) where T : unmanaged => vector.Span.ToArray();

    /// <summary>The elements in use of a vector on the retail heap.</summary>
    public static T[] Items<T>(this EnbNext.RetailMath.EnbHeapDynamicVector<T> vector) where T : unmanaged => vector.Entries.ToArray();

    public static List<T> Items<T>(this EnbSList<T> list) where T : class
    {
        var items = new List<T>();
        for (var node = list.Head; node is not null; node = node.Next0) items.Add(EnbSList<T>.DataOf(node));
        return items;
    }

    public static T[] Items<T>(this EnbStdVector<T> vector) => vector.AsSpan().ToArray();

    /// <summary>The entries of a std::vector on the retail heap.</summary>
    public static T[] Items<T>(this EnbNext.RetailMath.EnbHeapVector<T> vector) where T : unmanaged => vector.Entries.ToArray();

    /// <summary>A std::vector on the retail heap with the elements, one put behind the other.</summary>
    public static EnbNext.RetailMath.EnbHeapVector<T> HeapVectorOf<T>(params T[] items) where T : unmanaged
    {
        EnbNext.RetailMath.EnbHeapVector<T> vector = default;
        vector.Construct();
        foreach (var item in items) vector.Append(item);
        return vector;
    }

    /// <summary>A std::vector of the elements, one put behind the other.</summary>
    public static EnbStdVector<T> VectorOf<T>(params T[] items)
    {
        var vector = new EnbStdVector<T>();
        foreach (var item in items) vector.PushBack(item);
        return vector;
    }

    /// <summary>A list of the objects, in this order.</summary>
    public static EnbMultiListClass<T> ListOf<T>(params T[] items) where T : class, IEnbMultiListObject
    {
        var list = new EnbMultiListClass<T>();
        foreach (var item in items) list.AddTail(item);
        return list;
    }
}
