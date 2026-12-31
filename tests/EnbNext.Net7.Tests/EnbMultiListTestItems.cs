using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Test-side snapshot of a multi-list: its items in walk order, as an array for the asserts. The list itself has
/// only the non-allocating walk.</summary>
public static class EnbMultiListTestItems
{
    public static T[] Items<T>(this EnbMultiListClass<T> list) where T : class, IEnbMultiListObject
    {
        int count = 0;
        foreach (var _ in list) count++;
        var items = new T[count];
        int i = 0;
        foreach (var item in list) items[i++] = item;
        return items;
    }
}
