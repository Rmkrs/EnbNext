using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One line of a chat (0x2C bytes, vtable 00AFC174 over RefCountClass): a message, or a part of one that is as wide as the window. On the retail heap; nothing derives from it, so it has no table.</summary>
public unsafe struct EnbChatLine
{
    /// <summary>The bits of <see cref="Flags28"/>. Changed: the text that shows it has to be made anew. First and Last: it begins, it ends a message. Passed: the mark '^' stands before it in place of a space.
    /// None: it is the line that is given for one that is not there.</summary>
    public const byte Changed = 1, First = 2, Last = 4, Passed = 8, None = 0x10;

    /// <summary>+0x04.</summary>
    public int RefCount;
    /// <summary>+0x08: its number; the next line has the next one.</summary>
    public uint Number08;
    /// <summary>+0x0C.</summary>
    public EnbHeapString Text0C;
    /// <summary>+0x1C.</summary>
    public Vector3 Colour1C;
    /// <summary>+0x28. Retail leaves the three highest bits as the memory had them; nothing reads them.</summary>
    public byte Flags28;
    /// <summary>+0x29: too wide for the window, so it is never shown.</summary>
    public bool TooWide29;

    /// <summary>In line in 006812C0, 006818C0, 00681DB0 and 006821F0: a line with a reference for the caller.</summary>
    public static EnbChatLine* Make(uint number, ref readonly EnbHeapString text, in Vector3 colour, byte flags)
    {
        var line = (EnbChatLine*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbChatLine));
        line->RefCount = 1;
        line->Number08 = number;
        line->Text0C.Allocator = 0;
        line->Text0C.ConstructCopy(in text);
        line->Colour1C = colour;
        line->TooWide29 = false;
        line->Flags28 = flags;
        return line;
    }

    /// <summary>The same with a C text, as 006818C0 and 006821F0 make one of a part of a message.</summary>
    public static EnbChatLine* Make(uint number, byte* text, in Vector3 colour, byte flags)
    {
        EnbHeapString copy = default;
        copy.Construct(text);
        var line = Make(number, in copy, in colour, flags);
        copy.Destruct();
        return line;
    }

    /// <summary>The release; at 0 the destructor 00681570 -> 006815A0.</summary>
    public static void Release(EnbChatLine* line)
    {
        if (--line->RefCount != 0) return;
        line->Text0C.Destruct();
        EnbRetailHeap.FreeMemory(line);
    }

    /// <summary>In line at each place that marks a line as passed: only the first time is it a change.</summary>
    public static void Pass(EnbChatLine* line)
    {
        if ((line->Flags28 & Passed) == 0) line->Flags28 |= Passed | Changed;
    }
}

/// <summary>The lines of a chat, cut to a width, and which of them are seen (0x60 bytes, vtable 00AFC180; chat_window_history.cpp 006808D0..006832C0). A message is one line or more; the oldest messages leave
/// when there are too many. Seen are <see cref="Seen50"/> lines, <see cref="Back4C"/> lines above the end. Only the lines on the screen derive from it (<see cref="EnbChatLines"/>), and they have their own answer
/// to the commands (vt+0x14), so "/chat page" (006828D0) and the bound of a page it switches (+0x5C, always off) cannot be reached and are not ported. Managed, as its font is; made with its window. The lines are
/// on the retail heap. Type: +0x60.</summary>
public abstract unsafe class EnbChatHistory
{
    /// <summary>00B8DBA8: chat_window_history.cpp.</summary>
    private const uint File = 0x00B8DBA8;

    /// <summary>+0x04: a std::vector of references.</summary>
    private EnbHeapVector<nint> _lines04;
    /// <summary>+0x14: what cuts them (+0x38..+0x3A are its three switches).</summary>
    protected readonly EnbTextWrap Wrap14 = new();
    /// <summary>+0x40: the line that is given for one that is not there.</summary>
    private EnbChatLine* _none40;
    /// <summary>+0x44: as many lines are kept, or as many as the window has if that is more.</summary>
    public readonly uint Most44;
    /// <summary>+0x48: the lines the window has room for.</summary>
    public uint Page48 { get; private set; }
    /// <summary>+0x4C: how far above the end the lowest seen line is.</summary>
    public int Back4C { get; private set; }
    /// <summary>+0x50: how many lines are seen: fewer than a page while there are not more, and after a step past the end.</summary>
    public uint Seen50 { get; private set; }
    /// <summary>+0x54: the width a line is cut to.</summary>
    public uint Width54 { get; private set; } = 0x7FFFFF;
    /// <summary>+0x58: the number of the next line.</summary>
    private uint _next58;

    /// <summary>006812C0(most) (RET 4).</summary>
    protected EnbChatHistory(uint most)
    {
        _lines04.Construct();
        Most44 = most;
        EnbHeapString empty = default;
        empty.Construct();
        _none40 = EnbChatLine.Make(uint.MaxValue, in empty, Vector3.Zero, EnbChatLine.First | EnbChatLine.Last | EnbChatLine.Changed | EnbChatLine.None);
        empty.Destruct();
        Wrap14.Trims26 = false;
        Wrap14.Backslash24 = false;
    }

    /// <summary>00681610 -> 00681640: the lines, what stands for none, and what cuts them.</summary>
    public virtual void Destruct()
    {
        for (int i = 0; i < _lines04.Count; i++) EnbChatLine.Release(At(i));
        _lines04.Destruct();
        Back4C = 0;
        Seen50 = 0;
        EnbChatLine.Release(_none40);
        _none40 = null;
        Wrap14.Destruct();
    }

    /// <summary>How many lines there are.</summary>
    public int Count => _lines04.Count;

    private EnbChatLine* At(int i) => (EnbChatLine*)_lines04.First[i];

    /// <summary>006817A0(font) (RET 4): another font (004FAAC0), so every line is cut anew.</summary>
    protected void SetWrapFont(EnbInterfaceFont font)
    {
        Wrap14.Font28 = font;
        Join();
        Cut();
    }

    /// <summary>vt+4 006817E0(page, width) (RET 8; raw): the room for lines and their width, which is a multiple of 8, or 1. A window that was full stays full. True when one of them is another.</summary>
    public virtual bool SetSize(uint page, uint width)
    {
        bool other = false;
        if (Page48 != page)
        {
            uint seen = Seen50;
            other = true;
            if (Page48 == seen || page < seen) Seen50 = page;
            Page48 = page;
            if ((uint)Count < Seen50) Seen50 = (uint)Count;
            if (Back4C != 0)
            {
                Back4C = Back4C - (int)Seen50 + (int)seen;
                if (Back4C < 0) Back4C = 0;
            }
        }
        if (Width54 != width)
        {
            width &= ~7u;
            if (width == 0) width = 1;
            if (Width54 != width)
            {
                Width54 = width;
                Join();
                Cut();
            }
            other = true;
        }
        return other;
    }

    /// <summary>006818C0: each message is cut to the width. One with a character that is wider than that is one line that is not shown.</summary>
    private void Cut()
    {
        var old = _lines04;
        _lines04.Construct();
        for (nint* at = old.First; at != old.Last; at++)
        {
            var message = (EnbChatLine*)*at;
            byte* text = message->Text0C.CStr();
            if (!Wrap14.Wrap(text, Width54, 0))
            {
                var line = EnbChatLine.Make(_next58++, text, in message->Colour1C, EnbChatLine.First | EnbChatLine.Last | EnbChatLine.Changed);
                line->TooWide29 = true;
                EnbChatLine.Pass(line);
                _lines04.Append((nint)line);
            }
            else
            {
                int count = Wrap14.LineCount;
                for (int i = 0; i < count; i++)
                {
                    var line = EnbChatLine.Make(_next58++, Wrap14.Line(i), in message->Colour1C, Part(i, count));
                    EnbChatLine.Pass(line);
                    _lines04.Append((nint)line);
                }
            }
        }
        if ((uint)Count < Seen50) Seen50 = (uint)Count;
        Free(ref old);
    }

    private static byte Part(int i, int count) => (byte)(EnbChatLine.Changed | (i == 0 ? EnbChatLine.First : 0) | (i + 1 == count ? EnbChatLine.Last : 0));

    /// <summary>00681DB0: the lines of each message are one line again; nothing was taken off when it was cut.</summary>
    private void Join()
    {
        var old = _lines04;
        _lines04.Construct();
        EnbHeapString text = default;
        text.Construct();
        for (nint* at = old.First; at != old.Last; at++)
        {
            var part = (EnbChatLine*)*at;
            text.Append(in part->Text0C);
            if ((part->Flags28 & EnbChatLine.Last) == 0) continue;
            var line = EnbChatLine.Make(_next58++, in text, in part->Colour1C, EnbChatLine.First | EnbChatLine.Last | EnbChatLine.Changed);
            EnbChatLine.Pass(line);
            _lines04.Append((nint)line);
            text.Erase(0, EnbHeapString.Npos);
        }
        text.Destruct();
        Free(ref old);
    }

    // 00682940 and the end of 00681DB0.
    private static void Free(ref EnbHeapVector<nint> lines)
    {
        for (nint* at = lines.First; at != lines.Last; at++) EnbChatLine.Release((EnbChatLine*)*at);
        lines.Destruct();
    }

    /// <summary>vt+0x10 00682080(lines) (RET 4; raw): so many lines up, or down below 0. Up: first the window fills. Down past the end the lowest lines go up and leave room below them. The answer: how many lines
    /// the highest seen one is further than before.</summary>
    public virtual int Scroll(int lines)
    {
        if (Page48 == 0 || lines == 0) return 0;
        int before = Count - (int)Seen50 - Back4C;
        Back4C += lines;
        while (Back4C > 0 && Seen50 < Page48)
        {
            Back4C--;
            Seen50++;
        }
        int most = Count - (int)Seen50;
        if (most < Back4C) Back4C = most;
        while (Back4C < 0)
        {
            Back4C++;
            if (Seen50 != 0) Seen50--;
        }
        return Count - (int)Seen50 - Back4C - before;
    }

    /// <summary>vt+0xC 006821C0(colour, text) (RET 8): a message, and back to the end. It calls 006821F0 itself, not the slot.</summary>
    public virtual void AddAtEnd(in Vector3 colour, ref readonly EnbHeapString text)
    {
        Back4C = 0;
        AddLines(in colour, in text);
    }

    /// <summary>vt+8: <see cref="AddLines"/>.</summary>
    public virtual int Add(in Vector3 colour, ref readonly EnbHeapString text) => AddLines(in colour, in text);

    /// <summary>006821F0(colour, text) (RET 8; raw): a message, cut to the width; the answer is how many lines it is. The window follows it, unless it is above the end: then it stays where it is. The line that
    /// goes out of the first page is marked as passed. While there are more lines than are kept the oldest message goes, all of it.</summary>
    private int AddLines(in Vector3 colour, ref readonly EnbHeapString text)
    {
        if (text.Length == 0) return 0;
        Wrap14.TrimsLast25 = false;
        Wrap14.Backslash24 = false;
        Wrap14.Wrap(text.CStr(), Width54, 0);
        int count = Wrap14.LineCount;
        for (int i = 0; i < count; i++)
        {
            // One line keeps the text itself, which it shares.
            var line = count == 1
                ? EnbChatLine.Make(_next58++, in text, in colour, EnbChatLine.First | EnbChatLine.Last | EnbChatLine.Changed)
                : EnbChatLine.Make(_next58++, Wrap14.Line(i), in colour, Part(i, count));
            _lines04.Append((nint)line);
            EnbChatLine.Pass(LineAt((uint)Count - Page48 - 1));
        }
        for (int i = 0; i < count; i++)
        {
            if (Back4C != 0) Back4C++;
            else if (Seen50 < Page48) Seen50++;
            else break;
        }
        uint most = Math.Max(Most44, Page48);
        while ((uint)Count > most)
        {
            int last = 0;
            while ((At(last)->Flags28 & EnbChatLine.Last) == 0) last++;
            RemoveOldest(last + 1);
        }
        return count;
    }

    // In line in 006821F0: the rest goes to the begin, reference by reference in retail.
    private void RemoveOldest(int count)
    {
        for (int i = 0; i < count; i++) EnbChatLine.Release(At(i));
        int rest = Count - count;
        new Span<nint>(_lines04.First + count, rest).CopyTo(new Span<nint>(_lines04.First, rest));
        _lines04.Last = _lines04.First + rest;
    }

    /// <summary>00682730(i) (RET 4): a line from the oldest; one that is not there is the line for none.</summary>
    protected EnbChatLine* LineAt(uint i) => i < (uint)Count ? At((int)i) : _none40;

    /// <summary>00682770(i) (RET 4): a line of the last message, from its first.</summary>
    protected EnbChatLine* LineOfLast(uint i)
    {
        if (Count == 0) return _none40;
        int at = Count - 1;
        if ((At(at)->Flags28 & EnbChatLine.Last) == 0) EnbRetailReport.ReportAssertionFailure(0x00B8DB94, File, 0x19C);
        uint count = 1;
        for (; (At(at)->Flags28 & EnbChatLine.First) == 0; at--, count++)
        {
            if (at != 0) continue;
            EnbRetailReport.ReportFailIfTriggered(0x00B8DB78, File, 0x1A2);
            break;
        }
        return count <= i ? _none40 : At(at + (int)i);
    }

    /// <summary>00682840: which line is the highest seen one.</summary>
    protected int Highest => Count - (int)Seen50 - Back4C;
}
