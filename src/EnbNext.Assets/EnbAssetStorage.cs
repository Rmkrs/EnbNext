using System.Runtime.CompilerServices;

namespace EnbNext.Assets;

/// <summary>
/// Storage for asset data that lives as long as its asset: decoded texture pixels, compressed blocks, model
/// geometry. Arrays of plain values are made on the pinned object heap, which young collections neither mark nor
/// move: an asset first seen during play is then not copied by the next young collection, nor copied again into the
/// old generation by the one after. Retail loads these into memory that is never moved; its pinned heap is swept
/// only by full collections, which run in the background. Small arrays go there too: a model's many short streams
/// (a small mesh's positions, indices, metadata) were most of what the collection after an arrival copied.
/// Empty arrays are the shared empty array.
/// </summary>
public static class EnbAssetStorage
{
    // Every non-empty array goes to the pinned heap. A threshold of half a kilobyte left the small streams of every
    // arriving model on the ordinary heap, to be copied twice: with them pinned, the collection after an arrival in
    // the replay probe promoted 7.9 MB instead of 11.0-11.6 MB (pause 9.9 ms instead of 12-20 ms), and the arrival
    // frame itself took no longer (the pinned heap's allocation lock is taken inside a frame that is already long).
    private const int PinnedMinimumBytes = 1;

    /// <summary>A zeroed array of <paramref name="length"/> elements for data kept with its asset.</summary>
    public static T[] Array<T>(int length) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0) return [];
        return (long)length * Unsafe.SizeOf<T>() >= PinnedMinimumBytes
            ? GC.AllocateArray<T>(length, pinned: true)
            : new T[length];
    }

    [ThreadStatic] private static EnbNativeStore? t_store;

    /// <summary>While a long-lived owner decodes data it keeps, <see cref="Buffer{T}"/> on this thread takes its blocks
    /// from the owner's native store. Dispose the scope to restore the previous one.</summary>
    public static StoreScope Into(EnbNativeStore? store)
    {
        var previous = t_store;
        t_store = store;
        return new StoreScope(previous);
    }

    public readonly ref struct StoreScope(EnbNativeStore? previous)
    {
        public void Dispose() => t_store = previous;
    }

    /// <summary>A zeroed buffer for data kept with its asset: native, in the store of the owner decoding on this thread
    /// (<see cref="Into"/>), otherwise as <see cref="Array{T}"/> makes it.</summary>
    public static Memory<T> Buffer<T>(int length) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0) return Memory<T>.Empty;
        return t_store is { } store ? store.Allocate<T>(length).Memory : Array<T>(length);
    }

    /// <summary>A kept copy of <paramref name="source"/>, made as <see cref="Buffer{T}"/> makes storage.</summary>
    public static Memory<T> BufferCopy<T>(ReadOnlySpan<T> source) where T : unmanaged
    {
        var copy = Buffer<T>(source.Length);
        source.CopyTo(copy.Span);
        return copy;
    }
}
