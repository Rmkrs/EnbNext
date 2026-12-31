namespace EnbNext.RetailRender.Tests;

/// <summary>The elements of the renderer's own containers as an array, for the asserts: the containers are no IEnumerable (EnbWallNoBclCollectionTests).</summary>
internal static class EnbContainerTestItems
{
    public static T[] Items<T>(this EnbDynamicVectorClass<T> vector) => vector.Vector is null ? [] : vector.Vector[..vector.ActiveCount];

    public static T[] Items<T>(this EnbHeapPointerVector<T> vector) where T : class
    {
        var all = new T[vector.Count];
        for (int i = 0; i < all.Length; i++) all[i] = vector[i];
        return all;
    }

    public static T[] Items<T>(this EnbHandleVector<T> vector) where T : class
    {
        var all = new T[vector.Count];
        for (int i = 0; i < all.Length; i++) all[i] = vector[i]!;
        return all;
    }

    public static T[] Items<T>(this EnbCountedVector<T> vector) where T : EnbRefCountClass => vector.ToArray();

    public static T?[] Items<T>(this EnbCountedSlots<T> slots) where T : EnbRefCountClass => slots.ToArray();

    public static T?[] Items<T>(this EnbRefPointerArray<T> array) where T : EnbRefCountClass => array.ToArray();

    public static T[] Items<T>(this EnbShareBuffer<T> buffer) where T : unmanaged => buffer.ToArray();
}
