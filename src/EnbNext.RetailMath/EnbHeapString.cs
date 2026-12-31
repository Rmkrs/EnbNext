using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace EnbNext.RetailMath;

/// <summary>The C++ library's std::string of client.exe (MSVC 6): a value inside its owner, its characters on the retail heap.
/// The byte before the characters counts the OTHER strings that share them: 0 is one owner, 0xFF one owner that gave out a
/// writable pointer (such characters are never shared). A whole copy shares the characters until the count is 0xFE; every
/// change of shared characters first makes its own.
/// <para>Copying the struct in C# copies the pointer without counting it: use <see cref="ConstructCopy"/> or
/// <see cref="Assign(ref readonly EnbHeapString)"/>, and <see cref="Destruct"/> where retail's destructor runs. All zeroes is the
/// empty string.</para></summary>
public unsafe struct EnbHeapString
{
    /// <summary>00AE70A8: std::string::npos.</summary>
    public const uint Npos = 0xFFFFFFFF;
    // 0042D120: max_size.
    private const uint MaxSize = 0xFFFFFFFD;
    private const uint MinSize = 0x1F;
    private const byte Frozen = 0xFF;

    // 00AE70A4: the empty string's one 0, with a 0 before it as in the image.
    private static readonly byte* s_null = (byte*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbHeapString), 2) + 1;

    /// <summary>+0x00: the allocator object, which has no fields. Copied along, never read.</summary>
    public byte Allocator;
    /// <summary>+0x04: the characters, a 0 behind them; the count is the byte before. Null: no characters.</summary>
    public byte* Ptr;
    /// <summary>+0x08.</summary>
    public uint Length;
    /// <summary>+0x0C: room for characters, the closing 0 not counted. The block has 2 bytes more.</summary>
    public uint Capacity;

    private readonly bool IsShared => Ptr != null && Ptr[-1] != 0 && Ptr[-1] != Frozen;

    /// <summary>0042A820 with 0: the default constructor. The allocator byte stays as it was.</summary>
    public void Construct() => Reset(false);

    /// <summary>0042C4E0: the copy constructor.</summary>
    public void ConstructCopy(ref readonly EnbHeapString right)
    {
        Allocator = right.Allocator;
        Reset(false);
        Assign(in right, 0, Npos);
    }

    /// <summary>0047CE60: the constructor from a C string.</summary>
    public void Construct(byte* text)
    {
        Reset(false);
        Assign(text);
    }

    /// <summary>00507AD0: the constructor of a repeated character.</summary>
    public void Construct(uint count, byte character)
    {
        Reset(false);
        Assign(count, character);
    }

    /// <summary>0042A6C0: the destructor.</summary>
    public void Destruct() => Reset(true);

    /// <summary>c_str(), inlined at its users (00553A60 is one alone): never null.</summary>
    public readonly byte* CStr() => Ptr != null ? Ptr : s_null;

    /// <summary>The characters without the closing 0; valid until the next change.</summary>
    public readonly ReadOnlySpan<byte> Span => new(Ptr, (int)Length);

    /// <summary>0042A820 (_Tidy): lets go of the characters when <paramref name="built"/>, and is empty.</summary>
    public void Reset(bool built)
    {
        if (built && Ptr != null)
        {
            byte count = Ptr[-1];
            if (count == 0 || count == Frozen) EnbRetailHeap.FreeMemory(Ptr - 1);
            else Ptr[-1] = (byte)(count - 1);
        }
        Ptr = null;
        Length = 0;
        Capacity = 0;
    }

    /// <summary>0042A970 (_Grow): room for <paramref name="length"/> characters of its own; true when the caller goes on to write
    /// them. With <paramref name="trim"/> the old characters are not wanted, and a block above 0x1F is let go.</summary>
    public bool Reserve(uint length, bool trim)
    {
        if (length > MaxSize) ThrowLength();
        if (IsShared)
        {
            if (length == 0)
            {
                Reset(true);
                return false;
            }
            EnsureCapacity(length);
            return true;
        }
        if (length == 0)
        {
            if (trim) Reset(true);
            else if (Ptr != null) SetLength(0);
            return false;
        }
        if (trim)
        {
            if (Capacity > MinSize || Capacity < length)
            {
                Reset(true);
                EnsureCapacity(length);
            }
        }
        else if (Capacity < length) EnsureCapacity(length);
        return true;
    }

    /// <summary>0042AB30 / 0042ABB0 (_Copy): a new block with room for <paramref name="length"/> | 0x1F, the characters that fit
    /// moved over, the old block let go.</summary>
    private void EnsureCapacity(uint length)
    {
        uint room = length | MinSize;
        if (room > MaxSize) room = length;
        int bytes = (int)(room + 2);
        if (bytes < 0) bytes = 0;
        // 0042AB87: a handler for a failed allocation asks once more for the exact length. AllocateMemory never fails that way.
        byte* block = (byte*)EnbRetailHeap.AllocateMemory((uint)bytes);
        if (Length != 0) NativeMemory.Copy(Ptr, block + 1, Math.Min(Length, room));
        uint old = Length;
        Reset(true);
        Ptr = block + 1;
        Ptr[-1] = 0;
        Capacity = room;
        SetLength(Math.Min(old, room));
    }

    /// <summary>0042A940 (_Eos).</summary>
    public void SetLength(uint length)
    {
        Length = length;
        Ptr[length] = 0;
    }

    /// <summary>0042CD30 (_Split): characters of its own. It takes them up to their first 0, so a shared string with a 0 inside
    /// loses what is behind it.</summary>
    public void Detach()
    {
        if (!IsShared) return;
        byte* text = Ptr;
        Reset(true);
        Assign(text);
    }

    /// <summary>004E2CC0 (_Freeze): characters of its own that nobody will share, for a caller that writes into them.</summary>
    public void Freeze()
    {
        if (IsShared) Reserve(Length, false);
        if (Ptr != null) Ptr[-1] = Frozen;
    }

    /// <summary>00508450: operator[] of a string that can be written. Past the length, or without characters, the shared
    /// empty string's 0.</summary>
    public byte* At(uint position)
    {
        if (Length < position || Ptr == null) return s_null;
        Freeze();
        return Ptr + position;
    }

    /// <summary>operator=: 0042CAB0 with 0 and npos.</summary>
    public void Assign(ref readonly EnbHeapString right) => Assign(in right, 0, Npos);

    /// <summary>0042CAB0: a part of a string. The whole of another string is shared; a part of itself is what two erases leave.</summary>
    public void Assign(ref readonly EnbHeapString right, uint position, uint count)
    {
        if (right.Length < position) ThrowRange();
        uint n = Math.Min(right.Length - position, count);
        if (Unsafe.AreSame(in this, in right))
        {
            Erase(position + n, Npos);
            Erase(0, position);
            return;
        }
        if (n != 0 && n == right.Length && right.CStr()[-1] < 0xFE)
        {
            Reset(true);
            Ptr = right.CStr();
            Length = right.Length;
            Capacity = right.Capacity;
            Ptr[-1]++;
            return;
        }
        if (Reserve(n, true))
        {
            NativeMemory.Copy(right.CStr() + position, Ptr, n);
            SetLength(n);
        }
    }

    /// <summary>A C string: the length is counted at the caller in retail, then 0042D050.</summary>
    public void Assign(byte* text) => Assign(text, StrLen(text));

    /// <summary>0042D050: <paramref name="count"/> bytes.</summary>
    public void Assign(byte* text, uint count)
    {
        byte* old = Ptr;
        FreedStart start = new(old);
        bool freed = old != null && !IsShared && (Capacity > MinSize || Capacity < count);
        if (!Reserve(count, true)) return;
        NativeMemory.Copy(text, Ptr, count);
        if (freed) start.Restore(text, Ptr, count);
        SetLength(count);
    }

    /// <summary>00508360: <paramref name="count"/> times one character.</summary>
    public void Assign(uint count, byte character)
    {
        if (count == Npos) ThrowLength();
        if (!Reserve(count, true)) return;
        NativeMemory.Fill(Ptr, count, character);
        SetLength(count);
    }

    /// <summary>0042CF30: a part of a string behind this one. The string itself is allowed: its characters are read again
    /// after the room is made.</summary>
    public void Append(ref readonly EnbHeapString right, uint position, uint count)
    {
        if (right.Length < position) ThrowRange();
        uint n = Math.Min(right.Length - position, count);
        if (Npos - Length <= n) ThrowLength();
        if (n == 0) return;
        uint total = Length + n;
        if (!Reserve(total, false)) return;
        NativeMemory.Copy(right.CStr() + position, Ptr + Length, n);
        SetLength(total);
    }

    /// <summary>operator+= with a string: 0042CF30 with 0 and npos.</summary>
    public void Append(ref readonly EnbHeapString right) => Append(in right, 0, Npos);

    /// <summary>A C string, counted at the caller in retail, then 004407B0.</summary>
    public void Append(byte* text) => Append(text, StrLen(text));

    /// <summary>004407B0: <paramref name="count"/> bytes behind this string.</summary>
    public void Append(byte* text, uint count)
    {
        if (Npos - Length <= count) ThrowLength();
        if (count == 0) return;
        uint total = Length + count;
        byte* old = Ptr;
        FreedStart start = new(old);
        bool shared = IsShared;
        if (!Reserve(total, false)) return;
        NativeMemory.Copy(text, Ptr + Length, count);
        if (old != null && !shared && Ptr != old) start.Restore(text, Ptr + Length, count);
        SetLength(total);
    }

    /// <summary>0042A710: <paramref name="count"/> times one character behind this string.</summary>
    public void Append(uint count, byte character)
    {
        if (Npos - Length <= count) ThrowLength();
        if (count == 0) return;
        uint total = Length + count;
        if (!Reserve(total, false)) return;
        NativeMemory.Fill(Ptr + Length, count, character);
        SetLength(total);
    }

    /// <summary>004B5740.</summary>
    public void Erase(uint position, uint count)
    {
        if (Length < position) ThrowRange();
        Detach();
        uint tail = Length - position;
        uint n = Math.Min(tail, count);
        if (n == 0) return;
        NativeMemory.Copy(Ptr + position + n, Ptr + position, tail - n);   // memmove
        uint length = Length - n;
        if (Reserve(length, false)) SetLength(length);
    }

    /// <summary>004B58D0: a new string, <paramref name="left"/> and a C string behind it.</summary>
    public static void ConstructConcat(EnbHeapString* self, ref readonly EnbHeapString left, byte* right)
    {
        EnbHeapString sum = default;
        sum.Allocator = left.Allocator;
        sum.Construct();
        sum.Assign(in left);
        sum.Append(right);
        self->ConstructCopy(in sum);
        sum.Destruct();
    }

    /// <summary>004F5C60: a new string, <paramref name="left"/> and <paramref name="right"/> behind it.</summary>
    public static void ConstructConcat(EnbHeapString* self, ref readonly EnbHeapString left, ref readonly EnbHeapString right)
    {
        EnbHeapString sum = default;
        sum.Allocator = left.Allocator;
        sum.Construct();
        sum.Assign(in left);
        sum.Append(in right);
        self->ConstructCopy(in sum);
        sum.Destruct();
    }

    /// <summary>00441480: -1, 0 or 1; bytes without a sign, then the lengths.</summary>
    public readonly int Compare(ref readonly EnbHeapString right) => Compare(0, Length, right.CStr(), right.Length);

    /// <summary>A C string, counted at the caller in retail, then 0042DB80.</summary>
    public readonly int Compare(byte* text) => Compare(0, Length, text, StrLen(text));

    /// <summary>0042DB80: a part of this string against <paramref name="textLength"/> bytes.</summary>
    public readonly int Compare(uint position, uint count, byte* text, uint textLength)
    {
        if (Length < position) ThrowRange();
        uint n = Math.Min(Length - position, count);
        int order = new ReadOnlySpan<byte>(Ptr + position, (int)Math.Min(n, textLength))
            .SequenceCompareTo(new ReadOnlySpan<byte>(text, (int)Math.Min(n, textLength)));
        if (order != 0) return order < 0 ? -1 : 1;
        return n < textLength ? -1 : n != textLength ? 1 : 0;
    }

    /// <summary>004E2C00: the first place at or behind <paramref name="position"/> where the <paramref name="count"/> bytes
    /// stand, or npos.</summary>
    public readonly uint Find(byte* text, uint position, uint count)
    {
        if (count == 0 && position <= Length) return position;
        if (position >= Length || count > Length - position) return Npos;
        int at = new ReadOnlySpan<byte>(Ptr + position, (int)(Length - position)).IndexOf(new ReadOnlySpan<byte>(text, (int)count));
        return at < 0 ? Npos : position + (uint)at;
    }

    /// <summary>0042DB00: times 5, plus the character with its sign, up to the first 0. Retail takes the string by value and
    /// destroys that copy; the answer is the same without one.</summary>
    public readonly int HashTimesFive()
    {
        int hash = 0;
        for (byte* at = CStr(); *at != 0; at++) hash = hash * 5 + (sbyte)*at;
        return hash;
    }

    private static uint StrLen(byte* text)
    {
        byte* at = text;
        while (*at != 0) at++;
        return (uint)(at - text);
    }

    // 00A17E50: std::length_error.
    private static void ThrowLength() => throw new ArgumentException("string too long");

    // 00A1807C: std::out_of_range.
    private static void ThrowRange() => throw new ArgumentOutOfRangeException("position", "invalid string position");

    /// <summary>For tests and logs only: the bytes as Latin-1.</summary>
    public override readonly string ToString() => Encoding.Latin1.GetString(Span);

    /// <summary>For tests only.</summary>
    public void AssignManaged(string text)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(text);
        fixed (byte* at = bytes) Assign(at, (uint)bytes.Length);
    }

    /// <summary>A source inside the string's own old characters is read after they are freed. In retail they are whole then: the
    /// free list's link lies on the block's header. Here the link is 8 bytes and covers the first 4 of the block, so the
    /// first three characters are kept here and put where the source meets them.</summary>
    private readonly struct FreedStart
    {
        private readonly byte* _old;
        private readonly byte _a, _b, _c;

        public FreedStart(byte* old)
        {
            _old = old;
            if (old == null) return;
            _a = old[0];
            _b = old[1];    // a block has room for 0x1F characters at least
            _c = old[2];
        }

        public void Restore(byte* source, byte* target, uint count)
        {
            // The same block given again: _Copy has put the closing 0 of the empty string on its first character (0042AC22).
            Put(source, target, count, 0, target == _old ? (byte)0 : _a);
            Put(source, target, count, 1, _b);
            Put(source, target, count, 2, _c);
        }

        private void Put(byte* source, byte* target, uint count, int index, byte value)
        {
            nint at = (nint)(_old + index - source);
            if (at >= 0 && at < (nint)count) target[at] = value;
        }
    }
}
