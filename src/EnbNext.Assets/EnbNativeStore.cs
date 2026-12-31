using System.Buffers;
using System.Collections;
using System.Runtime.InteropServices;

namespace EnbNext.Assets;

/// <summary>
/// Native storage for asset data kept by one long-lived owner (a texture resolver, a model cache): blocks come from
/// native slabs that the garbage collector never moves or scans, and are freed together when the owner disposes the
/// store, as retail frees its loaded set. A store nobody disposes is freed after it becomes unreachable (every buffer
/// keeps its store, so only once all of its buffers are unreachable too), at a frame boundary (CollectRetired).
/// The garbage collector is not told about these bytes: it has nothing to collect in them.
/// </summary>
public sealed unsafe class EnbNativeStore : IDisposable
{
    // Slabs start small (a store may keep one texture) and double up to a megabyte.
    private const int FirstSlabBytes = 1 << 12, SlabBytes = 1 << 20;
    private const int DedicatedBytes = SlabBytes / 4;
    private int _nextSlabBytes = FirstSlabBytes, _slabBytes;
    private const int Alignment = 16;
    // Writers lock the store itself: one object per store, not a gate besides it.
    private byte* _slab;
    private int _slabUsed;
    // Every native block this store owns (slabs and dedicated blocks), freed together: the first in a field (most
    // stores keep one slab), the rest in a table made when a second block is taken.
    private nint _firstBlock;
    private nint[]? _moreBlocks;
    private int _blockCount;
    private nint BlockAt(int index) => index == 0 ? _firstBlock : _moreBlocks![index - 1];
    private bool _disposed;

    /// <summary>Bytes handed out (each rounded to the alignment).</summary>
    public long AllocatedBytes { get; private set; }
    /// <summary>Bytes reserved from the system (slabs and dedicated blocks).</summary>
    public long ReservedBytes { get; private set; }

    /// <summary>A zeroed buffer of <paramref name="length"/> elements.</summary>
    public EnbNativeBuffer<T> Allocate<T>(int length) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0) return EnbNativeBuffer<T>.Empty;
        nuint bytes = checked((nuint)length * (nuint)sizeof(T));
        return new EnbNativeBuffer<T>(this, (T*)Reserve(bytes), length);
    }

    private void* Reserve(nuint bytes)
    {
        nuint rounded = (bytes + (Alignment - 1)) & ~(nuint)(Alignment - 1);
        lock (this)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            AllocatedBytes += (long)rounded;
            if (rounded >= DedicatedBytes)
            {
                void* block = NativeMemory.AlignedAlloc(rounded, Alignment);
                NativeMemory.Clear(block, rounded);
                Track(block, rounded);
                return block;
            }
            if ((nuint)(_slabBytes - _slabUsed) < rounded)
            {
                int size = _nextSlabBytes;
                while ((nuint)size < rounded) size *= 2;
                _nextSlabBytes = Math.Min(size * 2, SlabBytes);
                _slab = (byte*)NativeMemory.AlignedAlloc((nuint)size, Alignment);
                NativeMemory.Clear(_slab, (nuint)size);
                Track(_slab, (nuint)size);
                _slabBytes = size;
                _slabUsed = 0;
            }
            void* result = _slab + _slabUsed;
            _slabUsed += (int)rounded;
            return result;
        }
    }

    private void Track(void* block, nuint bytes)
    {
        if (_blockCount == 0) _firstBlock = (nint)block;
        else
        {
            _moreBlocks ??= new nint[4];
            if (_blockCount - 1 == _moreBlocks.Length) Array.Resize(ref _moreBlocks, _moreBlocks.Length * 2);
            _moreBlocks[_blockCount - 1] = (nint)block;
        }
        _blockCount++;
        ReservedBytes += (long)bytes;
        Interlocked.Add(ref s_heldBytes, (long)bytes);
    }

    /// <summary>Frees every block. The owner calls this once nothing reads its buffers any more.</summary>
    public void Dispose()
    {
        lock (this) Free();
        GC.SuppressFinalize(this);
    }

    private void Free()
    {
        if (_disposed) return;
        _disposed = true;
        for (int i = 0; i < _blockCount; i++) NativeMemory.AlignedFree((void*)BlockAt(i));
        Interlocked.Add(ref s_heldBytes, -ReservedBytes);
        _blockCount = 0; _slab = null; _slabBytes = _slabUsed = 0; ReservedBytes = 0;
    }

    // An undisposed store found unreachable: its blocks are retired, and freed by a later CollectRetired, after a
    // frame boundary, so a span a thread took from one of its buffers just before is no longer being read.
    ~EnbNativeStore()
    {
        if (_disposed || _blockCount == 0) return;
        _disposed = true;
        var blocks = new nint[_blockCount];
        for (int i = 0; i < blocks.Length; i++) blocks[i] = BlockAt(i);
        Interlocked.Add(ref s_retiredBytes, ReservedBytes);
        s_retired.Enqueue((Volatile.Read(ref s_boundary), blocks, ReservedBytes));
    }

    private static long s_heldBytes, s_retiredBytes;
    /// <summary>The bytes all stores of the process hold now, those that wait for a frame boundary counted in.</summary>
    public static long HeldBytes => Interlocked.Read(ref s_heldBytes);
    /// <summary>The bytes of stores nobody can reach any more that wait for a frame boundary.</summary>
    public static long RetiredBytes => Interlocked.Read(ref s_retiredBytes);

    private static readonly System.Collections.Concurrent.ConcurrentQueue<(long Boundary, nint[] Blocks, long Bytes)> s_retired = new();
    private static long s_boundary;

    /// <summary>Called once per frame by the frame loop: frees the blocks of stores retired before the previous call.</summary>
    public static void CollectRetired()
    {
        // One at a time: of two, one could take the entry behind the one it looked at, whose boundary has not come.
        lock (s_retired)
        {
            long boundary = Interlocked.Increment(ref s_boundary);
            while (s_retired.TryPeek(out var retired) && retired.Boundary < boundary - 1)
            {
                if (!s_retired.TryDequeue(out retired)) break;
                foreach (nint block in retired.Blocks) NativeMemory.AlignedFree((void*)block);
                Interlocked.Add(ref s_heldBytes, -retired.Bytes);
                Interlocked.Add(ref s_retiredBytes, -retired.Bytes);
            }
        }
    }
}

/// <summary>Marks a list that is kept native storage nobody rewrites, so it can be held instead of copied.</summary>
public interface IEnbKeptStorage { }

/// <summary>
/// A block of an <see cref="EnbNativeStore"/>: native elements behind <see cref="Memory{T}"/>, <see cref="Span"/> and a
/// read-only list. The view is one small object; its elements are not on the garbage-collected heap. It keeps its store.
/// </summary>
public sealed unsafe class EnbNativeBuffer<T> : MemoryManager<T>, IReadOnlyList<T>, IEnbKeptStorage where T : unmanaged
{
    /// <summary>The shared empty buffer.</summary>
    public static readonly EnbNativeBuffer<T> Empty = new(null, null, 0);
    private readonly T* _items;

    internal EnbNativeBuffer(EnbNativeStore? store, T* items, int length)
    {
        Store = store;
        _items = items;
        Length = length;
    }

    /// <summary>The store that owns the elements (kept alive by this view).</summary>
    public EnbNativeStore? Store { get; }
    public int Length { get; }
    public int Count => Length;
    /// <summary>The elements, writable while the owner fills them.</summary>
    public Span<T> Span => new(_items, Length);
    public ReadOnlySpan<T> ReadOnlySpan => new(_items, Length);

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Length) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];
        }
    }

    public override Span<T> GetSpan() => new(_items, Length);
    public override MemoryHandle Pin(int elementIndex = 0)
    {
        if ((uint)elementIndex > (uint)Length) throw new ArgumentOutOfRangeException(nameof(elementIndex));
        return new MemoryHandle(_items + elementIndex, default, this);
    }
    public override void Unpin() { }
    // The store owns the memory: disposing a view frees nothing.
    protected override void Dispose(bool disposing) { }

    public Enumerator GetEnumerator() => new(this);
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator(EnbNativeBuffer<T> buffer) : IEnumerator<T>
    {
        private int _index = -1;
        public readonly T Current => buffer._items[_index];
        readonly object IEnumerator.Current => Current;
        public bool MoveNext() => ++_index < buffer.Length;
        public void Reset() => _index = -1;
        public readonly void Dispose() { }
    }
}
