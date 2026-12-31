using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>Two values inside their owner, as an array in a retail object is: no object of its own.</summary>
[InlineArray(2)]
public struct EnbInline2<T>
{
    private T _first;

    /// <summary>All of them, where they are.</summary>
    [UnscopedRef]
    public Span<T> AsSpan() => MemoryMarshal.CreateSpan(ref _first, 2);

    /// <summary>A copy, for the tests.</summary>
    public T[] ToArray() => AsSpan().ToArray();
}

/// <summary>Four values inside their owner, as an array in a retail object is: no object of its own.</summary>
[InlineArray(4)]
public struct EnbInline4<T>
{
    private T _first;

    /// <summary>All of them, where they are.</summary>
    [UnscopedRef]
    public Span<T> AsSpan() => MemoryMarshal.CreateSpan(ref _first, 4);

    /// <summary>A copy, for the tests.</summary>
    public T[] ToArray() => AsSpan().ToArray();
}
