using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>The prototypes of the asset manager stand in a native block that grows as retail's, and nothing of it on the GC heap.</summary>
public sealed class EnbPrototypeListBytesTests
{
    private static object[] Of(EnbHandleVector<object> vector)
    {
        var all = new List<object>();
        foreach (var one in vector) all.Add(one);
        return [.. all];
    }

    [Fact]
    public void It_grows_by_its_step_and_makes_nothing()
    {
        var vector = new EnbHandleVector<object> { GrowthStep = 0x20 };
        Assert.True(vector.Resize(0x100));
        var one = new object();
        for (int i = 0; i < 3; i++) vector.Add(one);
        vector.Clear();
        vector.Resize(0x100);
        EnbNext.RetailRender.Tests.EnbAllocations.None(5000, () => vector.Add(one));
        Assert.Equal((5000, 0x100 + (5000 - 0x100 + 0x1F) / 0x20 * 0x20), (vector.Count, vector.VectorMax));
        Assert.Same(one, vector[4999]);
        Assert.Null(vector[5000]);
        vector.GrowthStep = 0;
        while (vector.Count < vector.VectorMax) Assert.True(vector.Add(one));
        Assert.False(vector.Add(one));
        Assert.False(vector.Resize(-1));
        vector.Clear();
        Assert.Equal((0, 0), (vector.Count, vector.VectorMax));
    }

    [Fact]
    public void What_is_taken_out_leaves_the_order_and_an_empty_slot()
    {
        object a = new(), b = new(), c = new(), d = new();
        var vector = new EnbHandleVector<object>();
        foreach (var one in new[] { a, b, a, c, d }) vector.Add(one);
        Assert.Equal(10, vector.VectorMax);
        vector.DeleteValue(a); // the first of the two
        Assert.Equal([b, a, c, d], Of(vector));
        Assert.Null(vector[4]);
        vector.DeleteAt(3);
        vector.DeleteAt(3);
        vector.DeleteAt(-1);
        vector.DeleteValue(new object());
        Assert.Equal([b, a, c], Of(vector));
        vector.Resize(2);
        Assert.Equal([b, a], Of(vector));
        Assert.Throws<ArgumentOutOfRangeException>(() => vector[2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => vector[-1]);
        vector.Resize(0);
        Assert.Equal((0, 0), (vector.Count, vector.VectorMax));
        vector.Add(d);
        Assert.Equal([d], Of(vector));
        vector.Clear();
    }

    /// <summary>What is in it lives, what was taken out does not; and what a vector held that nobody cleared goes with it.</summary>
    [Fact]
    public void It_holds_what_is_in_it_and_no_more()
    {
        var vector = new EnbHandleVector<object>();
        var held = Fill(vector);
        Collect();
        Assert.All(held, one => Assert.True(one.IsAlive));
        vector.DeleteAt(1);
        Collect();
        Assert.Equal([true, false, true, true], held.Select(one => one.IsAlive));
        vector.Resize(2);
        Collect();
        Assert.Equal([true, false, true, false], held.Select(one => one.IsAlive));
        vector.Clear();
        Collect();
        Assert.DoesNotContain(held, one => one.IsAlive);
        var left = Fill(null);
        for (int i = 0; i < 3; i++) Collect(); // the vector, its finalizer, what it held
        Assert.DoesNotContain(left, one => one.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] Fill(EnbHandleVector<object>? vector)
    {
        vector ??= new EnbHandleVector<object>();
        var held = new WeakReference[4];
        for (int i = 0; i < 4; i++)
        {
            var one = new object();
            vector.Add(one);
            held[i] = new WeakReference(one);
        }
        return held;
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
