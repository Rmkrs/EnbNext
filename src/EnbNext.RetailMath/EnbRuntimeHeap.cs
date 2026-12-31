using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>The C runtime's own heap, for what retail makes with _malloc 00A28218 or _strdup and gives back with free 00A26F5C, and not with
/// AllocateMemory / FreeMemory (<see cref="EnbRetailHeap"/>). The two are different heaps in retail: a block goes back to the
/// one it came from.</summary>
public static unsafe class EnbRuntimeHeap
{
    [ThreadStatic] private static int t_live;

    /// <summary>For tests: the blocks this thread made less those it freed.</summary>
    public static int LiveOfThread => t_live;

    /// <summary>_malloc 00A28218: not zeroed.</summary>
    public static void* Malloc(uint byteCount)
    {
        if (EnbMemoryAllocator.s_outOfRoom) throw new OutOfMemoryException();
        void* block = NativeMemory.Alloc(byteCount);
        t_live++;
        return block;
    }

    /// <summary>free 00A26F5C: nothing for a null pointer.</summary>
    public static void Free(void* pointer)
    {
        if (pointer == null) return;
        t_live--;
        NativeMemory.Free(pointer);
    }

    /// <summary>_strdup: a copy of the text with its 0; null for a null pointer.</summary>
    public static byte* StrDup(byte* text)
    {
        if (text == null) return null;
        uint bytes = 1;
        while (text[bytes - 1] != 0) bytes++;
        var copy = (byte*)Malloc(bytes);
        EnbSecretBytes.Copy(text, copy, (int)bytes); // the login's name and password come through here
        return copy;
    }
}
