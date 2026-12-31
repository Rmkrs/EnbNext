using System.Runtime.CompilerServices;

namespace EnbNext.RetailMath;

/// <summary>How a name, a password or a ticket is copied and searched: one letter at a time. (Not in retail, which leaves its copies where they are.)
/// <para>Why not memmove, Span.CopyTo or IndexOf: they move 16 and 32 letters at once, and the last ones stay in a vector register. The first call of any method behind it saves these registers on the stack of the thread (the runtime
/// does so while it makes the method), and nobody clears them there: a thread that waits for the network then has a piece of the ticket on its stack for as long as it waits. Here a register never has more than one letter.</para>
/// <para>Neither method is inlined, and both are compiled in full from the first call on.</para></summary>
public static unsafe class EnbSecretBytes
{
    private const MethodImplOptions Alone = MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization;

    /// <summary>From the first to the last, so a block may go down over itself, but not up.</summary>
    [MethodImpl(Alone)]
    public static void Copy(byte* from, byte* to, int count)
    {
        for (int i = 0; i < count; i++) to[i] = from[i];
    }

    /// <summary>The target may be larger; a smaller one is refused.</summary>
    public static void Copy(ReadOnlySpan<byte> from, Span<byte> to)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from.Length, to.Length);
        fixed (byte* a = from, b = to) Copy(a, b, from.Length);
    }

    /// <summary>The first place of a letter; below 0: it is not there.</summary>
    [MethodImpl(Alone)]
    public static int IndexOf(ReadOnlySpan<byte> text, byte letter)
    {
        for (int i = 0; i < text.Length; i++)
            if (text[i] == letter) return i;
        return -1;
    }

    [MethodImpl(Alone)]
    public static bool Same(ReadOnlySpan<byte> one, ReadOnlySpan<byte> other)
    {
        if (one.Length != other.Length) return false;
        for (int i = 0; i < one.Length; i++)
            if (one[i] != other[i]) return false;
        return true;
    }

    /// <summary>A C text without its 0; nothing for a null.</summary>
    [MethodImpl(Alone)]
    public static ReadOnlySpan<byte> Text(byte* text)
    {
        if (text == null) return default;
        int length = 0;
        while (text[length] != 0) length++;
        return new(text, length);
    }
}
