using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>A text cut into lines of a width (0x2C bytes, vtable 00AECBAC over 00AECB9C; app\shared\split...), and the line and column of a cursor in it. The lines are a std::vector
/// of std::string on the retail heap. Managed as its font is; made with its owner. Type: +0x2C.</summary>
public sealed unsafe class EnbTextWrap
{
    private EnbHeapString* _lines;
    private int _count, _room;

    /// <summary>+0x14: the widest line; -1 when one character is too wide.</summary>
    public float Widest14;
    /// <summary>+0x18 / +0x1C: the cursor.</summary>
    public int CursorLine18, CursorColumn1C;
    /// <summary>+0x20: the line breaks of the text itself.</summary>
    public int Breaks20;
    /// <summary>+0x24: "\n" as two characters is a line break as well.</summary>
    public bool Backslash24 = true;
    /// <summary>+0x25 / +0x26: the spaces at the end of the last line, and of every other, are taken off.</summary>
    public bool TrimsLast25 = true, Trims26 = true;
    /// <summary>+0x28: the font; without one each character is 1 wide.</summary>
    public EnbInterfaceFont? Font28;

    /// <summary>004FA9C0 -&gt; 004FA9F0 -&gt; 004F9CC0: the lines and their block.</summary>
    public void Destruct()
    {
        Erase();
        EnbRetailHeap.FreeMemory(_lines);
        _lines = null;
        _room = 0;
        Font28 = null;
    }

    /// <summary>004FA710.</summary>
    public int LineCount => _count;

    /// <summary>004FA740(line) (RET 4): its C text, null when there is none.</summary>
    public byte* Line(int line) => (uint)line < (uint)_count ? _lines[line].CStr() : null;

    // vt+8 004FAB70 and 004FA800 of the class below it.
    private float CharWidth(byte c) => Font28 is { } font ? font.ScreenCharWidth(c, 640f) : c != 0 ? 1f : 0f;

    // vt+4 004FAB30 and 004FA790.
    private float TextWidth(byte* text) => Font28 is { } font ? font.ScreenTextWidth(new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1), 640f) : EnbStringEditor.StrLen(text);

    // 00433540 and 00432C30: the block stays.
    private void Erase()
    {
        for (int i = 0; i < _count; i++) _lines[i].Destruct();
        _count = 0;
    }

    // 00432D50(at the end, 1, text): a full block grows by its size, at least by one.
    private void Add(ref readonly EnbHeapString text)
    {
        if (_count == _room)
        {
            int room = _count + Math.Max(_count, 1);
            var block = (EnbHeapString*)EnbRetailHeap.AllocateMemory((uint)(room * sizeof(EnbHeapString)));
            for (int i = 0; i < _count; i++)
            {
                block[i].ConstructCopy(ref _lines[i]);
                _lines[i].Destruct();
            }
            EnbRetailHeap.FreeMemory(_lines);
            _lines = block;
            _room = room;
        }
        _lines[_count].Allocator = 0;
        _lines[_count++].ConstructCopy(in text);
    }

    // The text as a line; with trim without the spaces at its end (004FA830, find_last_not_of). Nothing but spaces: an empty line, or none.
    private void AddLine(byte* text, bool trim, bool none)
    {
        EnbHeapString line = default;
        line.Construct();
        line.Assign(text);
        if (!trim) Add(in line);
        else
        {
            uint length = line.Length;
            while (length != 0 && text[length - 1] == (byte)' ') length--;
            if (length != 0 || !none)
            {
                EnbHeapString part = default;
                part.Construct();
                part.Assign(in line, 0, length);
                Add(in part);
                part.Destruct();
            }
        }
        line.Destruct();
    }

    /// <summary>004F9D90(text, width, cursor) (thunk 00418A2F, RET 0xC; raw where floats are compared): the lines anew. A character that does not fit (a width of 0 and less takes all) ends
    /// the line behind its last space, or without one before that character. A break (\n, \r\n) stands as one or two spaces at the end of its line, so that the lines
    /// together are as long as the text. The cursor is found on the way; behind the end it gets a line of its own if need be, and empty lines behind it go away. One character
    /// that is wider than all: the whole text as one line, false. A block of the text's length on the retail heap is the line that is built.</summary>
    public bool Wrap(byte* text, float width, uint cursor)
    {
        Erase();
        Widest14 = 0f;
        CursorLine18 = CursorColumn1C = Breaks20 = 0;
        if (text == null || *text == 0) return true;
        int size = EnbStringEditor.StrLen(text) + 1;
        byte* buffer = (byte*)EnbRetailHeap.AllocateMemory((uint)size), to = buffer, from = text, at = text + cursor;
        new Span<byte>(buffer, size).Clear();
        float length = 0f;
        while (*from != 0)
        {
            int skip = 0;
            if (from == at) FindCursor(buffer);
            float wide = CharWidth(*from);
            if (width > 0f && (float)(wide + length) > width)
            {
                for (; buffer < to; to--, from--)
                {
                    if (*to != (byte)' ') continue;
                    to[1] = 0;
                    from++;
                    length = TextWidth(buffer);
                    break;
                }
                if (to == buffer)
                {
                    int all = EnbStringEditor.StrLen(buffer);
                    if (all == 0)
                    {
                        Erase();
                        Widest14 = -1f;
                        AddLine(text, false, false);
                        EnbRetailHeap.FreeMemory(buffer);
                        return false;
                    }
                    from += all;
                }
            }
            else
            {
                if (Backslash24 && *from == (byte)'\\' && from[1] == (byte)'n') skip = 2;
                else if (*from == (byte)'\n') skip = 1;
                else if (*from == (byte)'\r' && from[1] == (byte)'\n') skip = 2;
                if (skip == 0)
                {
                    length = wide + length;
                    *to++ = *from++;
                    continue;
                }
                Breaks20++;
                new Span<byte>(to, skip).Fill((byte)' ');
                from += skip;
            }
            AddLine(buffer, Trims26, false);
            new Span<byte>(buffer, size).Clear();
            if (!(Widest14 >= length)) Widest14 = length;
            length = 0f;
            to = buffer;
        }
        if (from <= at) FindCursor(buffer);
        if (*buffer != 0)
        {
            AddLine(buffer, TrimsLast25, true);
            if (!(Widest14 >= length)) Widest14 = length;
        }
        int last = _count - 1;
        if (CursorLine18 < last)
        {
            for (; CursorLine18 < last && _lines[last].Length == 0; last--) _lines[--_count].Destruct();
        }
        else if (last < CursorLine18)
        {
            EnbHeapString empty = default;
            empty.Construct();
            while (_count <= CursorLine18) Add(in empty);
            empty.Destruct();
        }
        EnbRetailHeap.FreeMemory(buffer);
        return true;
    }

    private void FindCursor(byte* buffer) => (CursorLine18, CursorColumn1C) = (_count, EnbStringEditor.StrLen(buffer));
}
