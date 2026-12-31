using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using Xunit;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)] // the bytes of all stores are the process's
public class EnbNativeStoreTests
{
    [Fact]
    public void BuffersAreZeroedNativeAndKeepTheirValues()
    {
        using var store = new EnbNativeStore();
        var small = store.Allocate<Vector3>(10);
        var large = store.Allocate<int>(200_000);
        Assert.All(small, value => Assert.Equal(Vector3.Zero, value));
        Assert.Equal(0, large.Span[199_999]);
        small.Span[3] = new Vector3(1, 2, 3);
        large.Span[199_999] = 7;
        Memory<Vector3> memory = small.Memory;
        Assert.Equal(new Vector3(1, 2, 3), memory.Span[3]);
        Assert.Equal(7, large[199_999]);
        Assert.False(MemoryMarshal.TryGetArray<Vector3>(memory, out _));
        Assert.Same(store, small.Store);
        Assert.True(store.ReservedBytes >= 800_000);
    }

    [Fact]
    public void BufferTakesTheStoreOfTheOwnerDecodingOnThisThread()
    {
        using var store = new EnbNativeStore();
        Memory<byte> outside = EnbAssetStorage.Buffer<byte>(16);
        Memory<byte> inside;
        using (EnbAssetStorage.Into(store)) inside = EnbAssetStorage.Buffer<byte>(16);
        Memory<byte> after = EnbAssetStorage.Buffer<byte>(16);
        Assert.True(MemoryMarshal.TryGetArray<byte>(outside, out _));
        Assert.False(MemoryMarshal.TryGetArray<byte>(inside, out _));
        Assert.True(MemoryMarshal.TryGetArray<byte>(after, out _));
        Assert.Equal(16, store.AllocatedBytes);
    }

    [Fact]
    public void AnUnreachableStoreIsFreedAtALaterFrameBoundary()
    {
        static void MakeAndDrop()
        {
            var store = new EnbNativeStore();
            store.Allocate<int>(1000).Span.Fill(5);
        }
        // What the tests before left goes first.
        for (int i = 0; i < 2; i++) FreeUnreachable();
        long held = EnbNativeStore.HeldBytes;
        MakeAndDrop();
        Assert.True(EnbNativeStore.HeldBytes > held);
        FreeUnreachable();
        Assert.Equal((held, 0), (EnbNativeStore.HeldBytes, EnbNativeStore.RetiredBytes));
    }

    // A finalizer retires the store, and it waits for two frame boundaries.
    private static void FreeUnreachable()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (int i = 0; i < 3; i++) EnbNativeStore.CollectRetired();
    }

    [Fact]
    public void AStoreThatIsDisposedHoldsNothing()
    {
        FreeUnreachable();
        long held = EnbNativeStore.HeldBytes;
        var store = new EnbNativeStore();
        store.Allocate<int>(1000).Span.Fill(5);
        store.Allocate<int>(200_000).Span.Fill(5);
        Assert.Equal(held + store.ReservedBytes, EnbNativeStore.HeldBytes);
        store.Dispose();
        Assert.Equal(held, EnbNativeStore.HeldBytes);
    }
}
