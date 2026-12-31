using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The text a gadget edits (0x20 bytes on the retail heap, no vtable; stredit.cpp): a buffer of the largest
/// length + 2 bytes from the same heap, zeroed, with '~' as its last byte, which every change checks. Type:
/// +0x20.</summary>
public unsafe struct EnbStringEditor
{
    /// <summary>00BB0FEC: stredit.cpp.</summary>
    private const uint File = 0x00BB0FEC;

    /// <summary>+0: the text, a C text.</summary>
    public byte* Text00;
    /// <summary>+4: never written here.</summary>
    public uint Field04;
    /// <summary>+8: the most characters.</summary>
    public int MaxLength08;
    /// <summary>+0xC: how many there are.</summary>
    public int Length0C;
    /// <summary>+0x10: the characters <see cref="Flags14"/> speaks of, a text that stays where it is, or none.</summary>
    public byte* Characters10;
    /// <summary>+0x14: 1 capitals, 2 small letters, 4 digits, 8 letters, 0x10 both of them (with 4, 8 or 0x10 the characters of
    /// +0x10 are allowed too, without one of these only they are), 0x20 the characters of +0x10 are forbidden, 0x40 Enter puts a new line,
    /// 0x200 a space is allowed.</summary>
    public uint Flags14;
    /// <summary>+0x18: the cursor, a place in the text.</summary>
    public byte* Cursor18;
    /// <summary>+0x1C: typing moves the rest along; without it a character is overwritten.</summary>
    public bool Insert1C;

    /// <summary>0084AA10(max length, text, flags, characters) (thunk 004027E3, RET 0x10).</summary>
    public static EnbStringEditor* Construct(EnbStringEditor* self, int maxLength, byte* text, uint flags, byte* characters)
    {
        byte* buffer = (byte*)EnbRetailHeap.AllocateMemory((uint)(maxLength + 2));
        self->Characters10 = characters;
        self->Flags14 = flags;
        self->Text00 = buffer;
        self->MaxLength08 = maxLength;
        self->Insert1C = true;
        new Span<byte>(buffer, maxLength + 1).Clear();
        if (text != null) CopyPadded(buffer, text, (uint)maxLength);
        self->Length0C = StrLen(buffer);
        self->Cursor18 = buffer + self->Length0C;
        buffer[maxLength + 1] = (byte)'~';
        return self;
    }

    /// <summary>0084AAB0: the text freed.</summary>
    public void Destruct()
    {
        Clear(); // not as in retail, which frees it as it is: it can be a password
        EnbRetailHeap.FreeMemory(Text00);
    }

    /// <summary>strlen.</summary>
    public static int StrLen(byte* text)
    {
        int length = 0;
        while (text[length] != 0) length++;
        return length;
    }

    /// <summary>strncpy 00A26770: at most <paramref name="count"/> characters, the rest of the count 0.</summary>
    private static void CopyPadded(byte* to, byte* from, uint count)
    {
        uint i = 0;
        for (; i < count && from[i] != 0; i++) to[i] = from[i];
        for (; i < count; i++) to[i] = 0;
    }

    private readonly void Check(int line)
    {
        if (Text00[MaxLength08 + 1] != '~') EnbRetailReport.ReportAssertionFailure(0x00BB0FB8, File, line);
    }

    /// <summary>0084AAD0(event) (thunk 004173C3, RET 4): true when the key did something. A release: false. Backspace, End, Home, left and
    /// right (with control to the next white space), Insert (the other way of typing), Delete (at the end a backspace); these are true even
    /// when there is nothing to do. Tab, Escape, the page, up and down, the function and the lock keys: false. Any other key types:
    /// <see cref="Type"/>.
    /// <para>Next's own: Ctrl+V and Shift+Insert type what the player copied elsewhere, true also when it is nothing; with <paramref name="lines"/> its line ends stay.</para></summary>
    public bool Key(in EnbInputEvent e, bool lines = false)
    {
        if ((e.Flags & 0x1000) != 0) return false;
        if (EnbClipboard.IsPaste(in e))
        {
            var self = (EnbStringEditor*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref this); // it is on the retail heap
            EnbClipboard.Read(letter => self->Put(letter), lines);
            Check(0x14F);
            return true;
        }

        bool done = true;
        switch (e.Key)
        {
            case 1 or 2 or 9 or 0xC or >= 0x10 and <= 0x14 or 0x1B or 0x21 or 0x22 or 0x26 or 0x28 or 0x2C or >= 0x70 and <= 0x7B or 0x90 or 0x91:
                done = false;
                break;
            case 8:
                Backspace();
                break;
            case 0x23:
                Cursor18 = Text00 + Length0C;
                break;
            case 0x24:
                Cursor18 = Text00;
                break;
            case 0x25:
                while (Text00 < Cursor18)
                {
                    Cursor18--;
                    if ((e.Flags & 0x200) == 0 || EnbCrtCType.Installed.IsSpace((sbyte)*Cursor18)) break;
                }
                break;
            case 0x27:
                while (Cursor18 < Text00 + Length0C)
                {
                    Cursor18++;
                    if ((e.Flags & 0x200) == 0 || EnbCrtCType.Installed.IsSpace((sbyte)*Cursor18)) break;
                }
                break;
            case 0x2D:
                Insert1C = !Insert1C;
                break;
            case 0x2E:
                if (Cursor18 == Text00 + Length0C) Backspace();
                else TakeOut(Cursor18);
                break;
            default:
                done = Type(e);
                break;
        }
        Check(0x14F);
        return done;
    }

    private void Backspace()
    {
        if (Text00 >= Cursor18) return;
        Cursor18--;
        TakeOut(Cursor18);
    }

    /// <summary>The character there gone, the rest one back.</summary>
    private void TakeOut(byte* at)
    {
        int length = StrLen(at);
        new ReadOnlySpan<byte>(at + 1, length).CopyTo(new Span<byte>(at, length));
        Length0C--;
    }

    /// <summary>0084AC54..0084AE1F: with control or alt but not shift: false. Enter: the flag 0x40 or false. Else the key's character, printable
    /// and allowed by the flags, or false. A full text takes nothing, yet true.</summary>
    private bool Type(in EnbInputEvent e)
    {
        if ((e.Flags & 0x700) != 0 && (e.Flags & 0x100) == 0) return false;
        return e.Key == 0xD ? Put(0xA) : EnbInputHandlers.ToCharacter(e) is not 0xA and var typed && Put(typed);
    }

    private bool Put(uint c)
    {
        if (c == 0xA)
        {
            if ((Flags14 & 0x40) == 0) return false;
        }
        else
        {
            var types = EnbCrtCType.Installed;
            if (c == 0 || !types.IsPrint((int)c)) return false;
            bool allowed = false;
            if (Characters10 != null)
            {
                bool among = new ReadOnlySpan<byte>(Characters10, StrLen(Characters10)).Contains((byte)c);
                if ((Flags14 & 0x20) != 0)
                {
                    if (among) return false;
                }
                else if ((Flags14 & 0x1C) != 0) allowed = among;
                else if (!among) return false;
            }
            if ((Flags14 & 0x200) != 0 && c == 0x20) allowed = true;
            if ((Flags14 & 1) != 0 && c is >= 'a' and <= 'z') c -= 0x20;
            if ((Flags14 & 2) != 0 && c is >= 'A' and <= 'Z') c += 0x20;
            if (!allowed
                && ((Flags14 & 4) != 0 && !types.IsDigit((int)c) || (Flags14 & 8) != 0 && !types.IsAlpha((int)c)
                    || (Flags14 & 0x10) != 0 && !types.IsAlnum((int)c))) return false;
        }
        if (Length0C < MaxLength08)
        {
            if (Insert1C)
            {
                int length = StrLen(Cursor18) + 1;
                new ReadOnlySpan<byte>(Cursor18, length).CopyTo(new Span<byte>(Cursor18 + 1, length));
                Length0C++;
            }
            else if (Cursor18 == Text00 + Length0C)
            {
                Cursor18[1] = 0;
                Length0C++;
            }
        }
        else if (Length0C == MaxLength08) return true;
        else if (Insert1C || Cursor18 == Text00 + Length0C) return false;
        *Cursor18++ = (byte)c;
        return true;
    }

    /// <summary>0084B020(text) (thunk 00413B0B, RET 4): the text at the cursor, which goes behind it. False for none or an empty one. With
    /// <see cref="Insert1C"/> as much as there is room for, false when there is none; the length is checked (00BB101C, line 0x17E). Without
    /// it character by character over the old ones; the one that brings the cursor to the end counts one more even when it replaced the last
    /// character; one that has no room ends the text at the cursor and is false.</summary>
    public bool InsertText(byte* text)
    {
        if (text == null || *text == 0) return false;
        if (Insert1C)
        {
            int count = StrLen(text);
            if (Length0C + count > MaxLength08) count = MaxLength08 - Length0C;
            if (count == 0) return false;
            int rest = StrLen(Cursor18) + 1;
            new ReadOnlySpan<byte>(Cursor18, rest).CopyTo(new Span<byte>(Cursor18 + count, rest));
            new ReadOnlySpan<byte>(text, count).CopyTo(new Span<byte>(Cursor18, count));
            Cursor18 += count;
            Length0C += count;
            if (Length0C != StrLen(Text00)) EnbRetailReport.ReportAssertionFailure(0x00BB101C, File, 0x17E);
        }
        else
        {
            do
            {
                if (Length0C >= MaxLength08)
                {
                    *Cursor18 = 0;
                    return false;
                }
                *Cursor18++ = *text++;
                if (Cursor18 >= Text00 + Length0C)
                {
                    Length0C++;
                    *Cursor18 = 0;
                }
            } while (*text != 0);
        }
        Check(0x190);
        return true;
    }

    /// <summary>The text emptied (inlined where it is used: 006AA340, 006AA570, 006AA5F0, 006AA720, 0084B200): the most characters 0, the
    /// cursor at the start.</summary>
    public void Clear()
    {
        new Span<byte>(Text00, MaxLength08).Clear();
        Cursor18 = Text00;
        Length0C = 0;
    }

    /// <summary>0084B1B0(size, to) (thunk 004108B1, RET 8): strncpy of the text, the size 0xFFFFFFFF: the length + 1. Without a place a
    /// block of that size on the retail heap, which the caller frees.</summary>
    public readonly byte* CopyText(uint size, byte* to)
    {
        if (size == 0xFFFFFFFF) size = (uint)(Length0C + 1);
        if (to == null) to = (byte*)EnbRetailHeap.AllocateMemory(size);
        CopyPadded(to, Text00, size);
        return to;
    }

    /// <summary>0084B200(std::string): the text instead of the old one.</summary>
    public void SetText(ref readonly EnbHeapString text)
    {
        Clear();
        InsertText(text.CStr());
    }

    /// <summary>0084B270(std::string): put in at the cursor, whatever <see cref="Insert1C"/> is.</summary>
    public void InsertText(ref readonly EnbHeapString text)
    {
        bool insert = Insert1C;
        Insert1C = true;
        InsertText(text.CStr());
        Insert1C = insert;
    }

    /// <summary>0084B2B0(position) (raw): the cursor there, at most at the end (compared unsigned); true when it moved.</summary>
    public bool SetCursor(uint position)
    {
        byte* before = Cursor18;
        if (position > (uint)Length0C) position = (uint)Length0C;
        Cursor18 = Text00 + position;
        return before != Cursor18;
    }

    /// <summary>0084B2F0(by) (raw): the cursor moved. The new position is compared unsigned, so one before the start becomes the
    /// end.</summary>
    public bool MoveCursor(int by) => SetCursor((uint)((int)(Cursor18 - Text00) + by));
}
