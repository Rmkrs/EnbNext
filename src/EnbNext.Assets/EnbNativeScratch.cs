using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnbNext.Assets;

/// <summary>
/// Zeroed native scratch for one operation: taken from native memory and freed when the scope ends, as the game takes
/// a temporary surface from its allocator and frees it once a conversion has consumed it. Nothing is allocated on the
/// managed heap.
/// </summary>
public readonly unsafe ref struct EnbNativeScratch<T> where T : unmanaged
{
    private readonly T* _items;
    private readonly int _length;

    private EnbNativeScratch(T* items, int length)
    {
        _items = items;
        _length = length;
    }

    /// <summary>A zeroed block of <paramref name="length"/> elements, freed by <see cref="Dispose"/>.</summary>
    public static EnbNativeScratch<T> Rent(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0) return default;
        var items = (T*)NativeMemory.AllocZeroed((nuint)length, (nuint)Unsafe.SizeOf<T>());
        return new(items, length);
    }

    public Span<T> Span => new(_items, _length);

    public void Dispose()
    {
        if (_items != null) NativeMemory.Free(_items);
    }
}
