using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>Retail's WWLib StringClass: one pointer to the bytes. In front of them lie the capacity (-8, the closing 0 included) and
/// the cached length (-4; 0 is "not counted yet": a reader counts and stores it). The bytes are a block of capacity + 8 on the retail
/// heap, one of the eight temporary slots of 0x100 bytes at 00C1D000, or the shared empty string at 00BC7730, which has no header.
/// <para>Copying the struct in C# copies the pointer, and two strings then free one block: use <see cref="ConstructCopy"/> or
/// <see cref="Assign(in EnbStringClass)"/>, take a ref to a string that lies in an object, and never make a field of this type
/// readonly (a method then works on a copy). <see cref="Free"/> stands where retail's destructor runs. All zeroes is no string: it
/// needs its constructor.</para></summary>
public unsafe struct EnbStringClass
{
    private const int SlotSize = 0x100, SlotCount = 8, SlotCapacity = 0xF8;

    /// <summary>PTR_DAT_00BC7730: the shared empty string.</summary>
    public static readonly byte* Empty = (byte*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbStringClass), 1);
    // 00C1D000: retail knows a temporary string by ((p - 8) ^ 00C1D57C) & FFFFF800 being 0.
    private static readonly byte* s_slots =
        (byte*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbStringClass), SlotSize * SlotCount);
    // 00C1CD78
    private static uint s_lock;
    /// <summary>00C1DD80: the temporary slots in use.</summary>
    public static uint TemporaryMask;
    /// <summary>00C1DD7C: the byte the constructors write first. Nothing sets it: 0.</summary>
    public static byte NullCharacter;

    /// <summary>+0: the bytes.</summary>
    public byte* Ptr;

    /// <summary>The default constructor, inline at its users (006BDA40, 004E6B10).</summary>
    public EnbStringClass()
    {
        Ptr = Empty;
        SetBufferCapacity(0, false);
        Ptr[0] = NullCharacter;
    }

    /// <summary>The constructor with a capacity, inline at its users (00750260).</summary>
    public EnbStringClass(int capacity, bool temporary)
    {
        Ptr = Empty;
        SetBufferCapacity(capacity, temporary);
        Ptr[0] = NullCharacter;
    }

    /// <summary>The copy constructor, inline at its users (006D64C0): room for the source's text when it has any, then 0048C500.</summary>
    public void ConstructCopy(in EnbStringClass source)
    {
        Ptr = Empty;
        int n = source.GetLength();
        if (n > 0) SetBufferCapacity(n + 1, false);
        Assign(in source);
    }

    /// <summary>The constructor from a C string, inline at its users (006D6FA0's case 0xA).</summary>
    public void ConstructCString(ReadOnlySpan<byte> text)
    {
        Ptr = Empty;
        int n = StrLen(text);
        if (n > 0) SetBufferCapacity(n + 1, false);
        AssignCString(text);
    }

    /// <summary>True when it has a buffer of its own.</summary>
    public readonly bool HasBuffer => Ptr != Empty;

    /// <summary>The dword at -8; 0 for the empty string.</summary>
    public readonly int Capacity => HasBuffer ? ((int*)Ptr)[-2] : 0;

    /// <summary>The dword at -4 as it is; 0 for the empty string.</summary>
    public readonly int CachedLength => HasBuffer ? ((int*)Ptr)[-1] : 0;

    /// <summary>The temporary slot 0..7, or -1.</summary>
    public readonly int TemporarySlot
    {
        get
        {
            nuint offset = (nuint)Ptr - 8 - (nuint)s_slots;
            return offset < SlotSize * SlotCount ? (int)(offset >> 8) : -1;
        }
    }

    /// <summary>The whole buffer, of the empty string its one 0. Valid until the next change.</summary>
    public readonly Span<byte> Bytes => new(Ptr, HasBuffer ? Capacity : 1);

    /// <summary>The text up to its first 0. Valid until the next change.</summary>
    public readonly ReadOnlySpan<byte> Text => MemoryMarshal.CreateReadOnlySpanFromNullTerminated(Ptr);

    /// <summary>strlen of a 0-terminated byte run.</summary>
    public static int StrLen(ReadOnlySpan<byte> s)
    {
        int i = 0;
        while (s[i] != 0) i++;
        return i;
    }

    // 009CEFF0. Not recursive, as in retail.
    private static void AcquireLock() => EnbMemoryAllocator.Acquire(ref s_lock);

    private static void ReleaseLock() => Volatile.Write(ref s_lock, 0);

    /// <summary>009CF4B0, which 009CF040, 009CF3D0 and 009CF2D0 have inline: lets go of the buffer, and is the empty string.</summary>
    public void Free()
    {
        if (!HasBuffer) return;
        int slot = TemporarySlot;
        if (slot >= 0)
        {
            Ptr[0] = 0;
            AcquireLock();
            TemporaryMask &= ~(1u << slot);
            ReleaseLock();
        }
        else EnbRetailHeap.FreeMemory(Ptr - 8);
        Ptr = Empty;
    }

    /// <summary>009CF2B0: the capacity dword, not on the empty string.</summary>
    public readonly void SetCapacityField(int n)
    {
        if (HasBuffer) ((int*)Ptr)[-2] = n;
    }

    /// <summary>0048E910: the length dword, not on the empty string.</summary>
    public readonly void SetLength(int n)
    {
        if (HasBuffer) ((int*)Ptr)[-1] = n;
    }

    /// <summary>The length, inline at its users (0048C500, 006D0F70): the cached one, or counted and stored.</summary>
    public readonly int GetLength()
    {
        int n = CachedLength;
        if (n == 0 && HasBuffer)
        {
            n = Text.Length;
            SetLength(n);
        }
        return n;
    }

    // AllocateMemory(n + 8), the header written. The 0 in the first byte is the port's: in retail 009CF3D0 and 009CF040 hand the block out
    // with what its last user left, and a reader (006CE4E0 after 006CE5D8) then shows that memory or runs past the block.
    private static byte* NewBuffer(int n)
    {
        int* block = (int*)EnbRetailHeap.AllocateMemory((uint)(n + 8));
        block[1] = 0;
        block[0] = n;
        *(byte*)(block + 2) = 0;
        return (byte*)(block + 2);
    }

    private void Take(byte* buffer, int capacity)
    {
        Free();
        Ptr = buffer;
        SetCapacityField(capacity);
        SetLength(0);
    }

    /// <summary>009CF040: a buffer for <paramref name="n"/> bytes, the old one let go without its text. A temporary one of at most 0xF8
    /// bytes is the first free slot, with what its last user left in it; when none is free, a heap block. 0 and not temporary is the
    /// constructor's call: the empty string, and an old buffer is not freed.
    /// <para>A temporary string that asks for a temporary buffer again waits for its own lock for ever; no caller does.</para></summary>
    public void SetBufferCapacity(int n, bool temporary)
    {
        if (!temporary && n == 0)
        {
            Ptr = Empty;
            return;
        }
        if (temporary && n <= SlotCapacity && TemporaryMask != 0xFF)
        {
            byte* taken = null;
            AcquireLock();
            for (int i = 0; i < SlotCount; i++)
            {
                if ((TemporaryMask & (1u << i)) != 0) continue;
                TemporaryMask |= 1u << i;
                taken = s_slots + i * SlotSize + 8;
                Take(taken, SlotCapacity);
                break;
            }
            ReleaseLock();
            if (taken != null) return;
        }
        if (n > 0) Take(NewBuffer(n), n);
        else Free();
    }

    /// <summary>009CF3D0: a smaller buffer is replaced and its text is gone. The cached length is 0 either way.</summary>
    public void EnsureCapacity(int n)
    {
        if (n > Capacity) Take(NewBuffer(n), n);
        SetLength(0);
    }

    /// <summary>009CF2D0: a smaller buffer is replaced and its text copied; the cached length is then 0, and else as it was.</summary>
    public void Grow(int n)
    {
        if (n <= Capacity) return;
        byte* buffer = NewBuffer(n);
        NativeMemory.Copy(Ptr, buffer, (nuint)Text.Length + 1);
        Take(buffer, n);
    }

    /// <summary>0048C500: operator=.</summary>
    public void Assign(in EnbStringClass source)
    {
        int length = source.GetLength();
        EnsureCapacity(length + 1);
        SetLength(length);
        NativeMemory.Copy(source.Ptr, Ptr, (nuint)(length + 1));
    }

    /// <summary>0048CA70: operator= of a C string. The text may not lie in the string's own buffer.</summary>
    public void AssignCString(ReadOnlySpan<byte> text) => AssignText(text[..StrLen(text)]);

    /// <summary>0048CA70 for a text whose length is known; <paramref name="text"/> has no closing 0.</summary>
    public void AssignText(ReadOnlySpan<byte> text)
    {
        EnsureCapacity(text.Length + 1);
        SetLength(text.Length);
        text.CopyTo(Bytes);
        Ptr[text.Length] = 0;
    }

    /// <summary>0048CA70 of a text the port holds as a managed string: one byte per character.</summary>
    public void AssignManaged(ReadOnlySpan<char> text)
    {
        EnsureCapacity(text.Length + 1);
        SetLength(text.Length);
        for (int i = 0; i < text.Length; i++) Ptr[i] = (byte)text[i];
        Ptr[text.Length] = 0;
    }

    /// <summary>The constructor from a C string (see <see cref="ConstructCString"/>) for a text the port holds as a managed string.</summary>
    public void ConstructManaged(ReadOnlySpan<char> text)
    {
        Ptr = Empty;
        if (text.Length > 0) SetBufferCapacity(text.Length + 1, false);
        AssignManaged(text);
    }

    /// <summary>A copy of a name in a temporary buffer in lower case, as the name tables' look-ups make it (009A6F10, 00964380, 0091DE00).
    /// The caller frees it.</summary>
    public static EnbStringClass LoweredCopy(ReadOnlySpan<char> name)
    {
        var copy = new EnbStringClass(name.Length + 1, true);
        copy.AssignManaged(name);
        copy.ToLower();
        return copy;
    }

    /// <summary>00A27F25 (_strlwr) on the buffer, in the C locale (00C411F0 is 0): only A to Z change.</summary>
    public readonly void ToLower()
    {
        for (byte* p = Ptr; *p != 0; p++)
            if (*p is >= (byte)'A' and <= (byte)'Z') *p += 0x20;
    }

    /// <summary>00A41C70 (_strupr) on the buffer, in the C locale: only a to z change.</summary>
    public readonly void ToUpper()
    {
        for (byte* p = Ptr; *p != 0; p++)
            if (*p is >= (byte)'a' and <= (byte)'z') *p -= 0x20;
    }

    /// <summary>0048E940: the hash of the string tables. Up to 7 bytes count each, from 8 on only the four that lie 8 before the end.</summary>
    public readonly uint Hash()
    {
        int length = GetLength();
        if (length < 8)
        {
            uint h = 0;
            for (int i = 0; i < length; i++) h = Ptr[i] + h * 38;
            return h;
        }
        uint v = *(uint*)(Ptr + length - 8);
        return (v >> 5) + (v >> 10) + v + (v >> 20);
    }

    /// <summary>009CF640 after its _vsnprintf (00A28477) into a cleared stack buffer of 0x200 bytes. A text that fills the buffer has no
    /// closing 0, and retail counts on into its frame; the callers here format far less.</summary>
    public void SetFormatted(ReadOnlySpan<byte> formatted) => AssignCString(formatted);

    /// <summary>006CE730: operator+= of a C string.</summary>
    public void AppendCString(ReadOnlySpan<byte> text)
    {
        int own = GetLength();
        int n = StrLen(text);
        Grow(own + n + 1);
        SetLength(own + n);
        text[..(n + 1)].CopyTo(Bytes[own..]);
    }

    /// <summary>00510BE0, also inline in 00510440 and 00750260: operator+=. An empty source leaves the string alone.</summary>
    public void Append(in EnbStringClass source)
    {
        int n = source.GetLength();
        if (n <= 0) return;
        int own = GetLength();
        Grow(own + n + 1);
        SetLength(own + n);
        NativeMemory.Copy(source.Ptr, Ptr + own, (nuint)(n + 1));
    }
}
