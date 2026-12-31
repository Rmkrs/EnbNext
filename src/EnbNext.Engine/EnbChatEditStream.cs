using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The chat edit stream (shared\chat_edit_stream.cpp; 0xC, 004C4430, vtable 00AEBAA8 over the pure base
/// 00B046F4): +4 the entry bytes on the CRT heap (_malloc / realloc, freed by vt+0x10), +8 their size. One entry: +0 its
/// type (8 ends the stream, 1 a text), +1 its value byte, +2 a short: the data length (a text's length + 1 for its 0, else
/// 0), +4 the data. The avatar object holds one at +0xE8 (the NLP parse 0078F690 writes it).</summary>
public sealed unsafe class EnbChatEditStream
{
    /// <summary>+4 (null: none).</summary>
    public byte* Buffer;
    /// <summary>+8</summary>
    public int Size;

    /// <summary>004C4430 (fastcall): the vtable, +4 = 0, +8 = 0.</summary>
    public EnbChatEditStream()
    {
        Buffer = null;
        Size = 0;
    }

    /// <summary>vt+0 004C43D0: +4.</summary>
    public byte* Data() => Buffer;

    /// <summary>vt+4 004C43F0: +8.</summary>
    public int Length() => Size;

    /// <summary>vt+8 004C48C0(out) (thiscall): p = vt+0; none -> nothing. Each type-1 entry's text strcat'd onto out (its
    /// bytes with the 0 copied over out's 0), any other entry skipped (+2 + 4), until a type-8 entry.</summary>
    public void AppendTexts(byte* output)
    {
        byte* p = Data();
        if (p == null) return;
        while (true)
        {
            for (; *p == 1; p += *(short*)(p + 2) + 4)
            {
                byte* text = p + 4;
                int n = 0;
                while (text[n] != 0) n++;
                byte* end = output;
                while (*end != 0) end++;
                for (int i = 0; i <= n; i++) end[i] = text[i];
            }
            if (*p == 8) return;
            p += *(short*)(p + 2) + 4;
        }
    }

    /// <summary>vt+0xC 004C4940 (fastcall): p = vt+0; a type-1 entry before the type-8 one -> 1 (AL; the upper bytes are
    /// the pointer's), else 0.</summary>
    public bool HasText()
    {
        byte* p = Data();
        if (p != null)
        {
            while (true)
            {
                if (*p == 1) return true;
                if (*p == 8) break;
                p += *(short*)(p + 2) + 4;
            }
        }
        return false;
    }

    /// <summary>004C44E0(entries, size) (thiscall RET 8): vt+0x10, then a copy of its own. Not one of its slots.</summary>
    public void Set(byte* entries, int size)
    {
        Clear();
        Buffer = (byte*)NativeMemory.Alloc((nuint)size);
        NativeMemory.Copy(entries, Buffer, (nuint)size);
        Size = size;
    }

    /// <summary>Not in retail: the entries end with one of type 8 within <paramref name="size"/>, and each text has its 0. The walks above and those of the avatar have no other end.</summary>
    public static bool IsWhole(byte* entries, int size)
    {
        for (int at = 0; at < size;)
        {
            if (entries[at] == 8) return true;
            if (at + 4 > size) return false;
            int length = *(short*)(entries + at + 2);
            if (length < 0 || at + 4 + length > size) return false;
            if (entries[at] == 1 && new ReadOnlySpan<byte>(entries + at + 4, length).IndexOf((byte)0) < 0) return false;
            at += 4 + length;
        }
        return false;
    }

    /// <summary>vt+0x10 004C44A0 (fastcall): +4 set -> RuntimeHeapFree, +4 = 0, +8 = 0.</summary>
    public void Clear()
    {
        if (Buffer != null)
        {
            NativeMemory.Free(Buffer);
            Buffer = null;
            Size = 0;
        }
    }

    /// <summary>vt+0x14 004C4850(entries, stopAtEnd) (thiscall): none -> +4. vt+0x10; then each entry through vt+0x1C, the
    /// type-8 one last (not copied when stopAtEnd). Returns +4.</summary>
    public byte* CopyFrom(byte* entries, bool stopAtEnd)
    {
        if (entries == null) return Buffer;
        Clear();
        bool done = false;
        do
        {
            if (*entries == 8)
            {
                done = true;
                if (stopAtEnd) break;
            }
            AppendEntry(entries);
            entries += *(short*)(entries + 2) + 4;
        } while (!done);
        return Buffer;
    }

    /// <summary>vt+0x18 004C47B0(other, stopAtEnd) (thiscall): no other, or its vt+0 none -> +4; else as vt+0x14 without
    /// the clear. Returns +4.</summary>
    public byte* AppendFrom(EnbChatEditStream? other, bool stopAtEnd)
    {
        if (other is null) return Buffer;
        byte* p = other.Data();
        if (p == null) return Buffer;
        bool done = false;
        do
        {
            if (*p == 8)
            {
                done = true;
                if (stopAtEnd) break;
            }
            AppendEntry(p);
            p += *(short*)(p + 2) + 4;
        } while (!done);
        return Buffer;
    }

    /// <summary>vt+0x1C 004C46E0(entry) (thiscall): none -> +4. n = its +2 (a short) + 4; at = vt+4, size = vt+4; no +4 ->
    /// _malloc(n), +8 = n; else realloc(+4, size + n), +8 = size + n; the n new bytes at +4 + size zeroed; the entry's n
    /// bytes copied to +4 + at. Returns +4.</summary>
    public byte* AppendEntry(byte* entry)
    {
        if (entry == null) return Buffer;
        int n = *(short*)(entry + 2) + 4;
        int at = Length();
        int size = Length();
        Grow(size, n);
        new Span<byte>(Buffer + size, n).Clear();
        new ReadOnlySpan<byte>(entry, n).CopyTo(new Span<byte>(Buffer + at, n));
        return Buffer;
    }

    /// <summary>vt+0x20 004C45B0(type, value, data, length) (thiscall RET 0x10): type above 9 -> ReportAssertionFailure("type
    /// &lt;= HIGHWATER" 00B74494, chat_edit_stream.cpp 00B744AC, 0x5E) and on. at = vt+4; d = length, plus 1 when not 0;
    /// the head = type | value &lt;&lt; 8 | d &lt;&lt; 16; n = d + 4; size = vt+4; no +4 -> _malloc(n), +8 = n; else realloc(+4,
    /// size + n), +8 = size + n; the n new bytes at +4 + size zeroed; the head at +4 + at; data set and length above 0 ->
    /// its length bytes after the head (the text's 0 is the zeroed byte). Returns +4.</summary>
    public byte* Add(sbyte type, byte value, byte* data, short length)
    {
        if (type > 9)
            EnbRetailReport.ReportAssertionFailure(0x00B74494, 0x00B744AC, 0x5E);
        int at = Length();
        int d = length;
        if (d != 0) d = d + 1;
        uint head = (uint)(byte)type | (uint)value << 8 | (uint)(ushort)(short)d << 16;
        int n = d + 4;
        int size = Length();
        Grow(size, n);
        new Span<byte>(Buffer + size, n).Clear();
        uint* slot = (uint*)(Buffer + at);
        *slot = head;
        if (data != null && length > 0)
            new ReadOnlySpan<byte>(data, length).CopyTo(new Span<byte>(slot + 1, length));
        return Buffer;
    }

    /// <summary>vt+0x24 004C4410 (fastcall): vt+0x20(8, 0, 0, 0), the end entry.</summary>
    public void End() => Add(8, 0, null, 0);

    private void Grow(int size, int n)
    {
        if (Buffer == null)
        {
            Buffer = (byte*)NativeMemory.Alloc((nuint)n);
            Size = n;
        }
        else
        {
            Buffer = (byte*)NativeMemory.Realloc(Buffer, (nuint)(size + n));
            Size = size + n;
        }
    }
}
