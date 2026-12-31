using System.Globalization;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>The font of the Modern UI, as the chat measures with it.</summary>
internal interface IEnbModernChatFont
{
    double Measure(ReadOnlySpan<char> text);
}

/// <summary>A row of a window: a part of what a line shows, or between two lines the day or the session that begins with the newer one.</summary>
internal struct EnbModernChatRow
{
    /// <summary>The number of the line in the store.</summary>
    public long Line;
    /// <summary>Which part of <see cref="EnbModernChatLine.Shown"/>.</summary>
    public int Start, Length;
    public double Indent;
    /// <summary>The first row of a line, with its time before it.</summary>
    public bool ShowsTime;
    /// <summary>No line: the day, or (<see cref="NewSession"/>) the session.</summary>
    public bool Separator, NewSession;
}

/// <summary>Not in the original client: what a window of the Modern UI's chat shows of the <see cref="EnbModernChatStore"/> through the filter of its tab. Where a line is broken is worked out for the rows that are seen; of the others only the
/// number of rows is kept, and that anew only for another width or size of the letters. No text is copied.</summary>
internal sealed unsafe class EnbModernChatView : IDisposable
{
    private readonly EnbModernChatStore _store;
    /// <summary>How many rows each line has, by its place in the ring; 0 where it is not known; looked at up to <see cref="_counted"/>.</summary>
    private ushort* _rowCounts;
    private long _counted;
    private int _generation = -1;
    private (double Width, double Indent, float Pixels) _key;
    private EnbModernChatRow[] _rows = new EnbModernChatRow[64];
    private int _start;
    // Where the rows of the line that is broken now begin and how long they are.
    private int[] _breaks = new int[64];

    // The sum for the scroll bar, and for what it was made.
    private int _total;
    private (long First, long End, int Generation, int Hidden, int Filter, EnbModernChatFilter? Of) _totalOf;

    public EnbModernChatView(EnbModernChatStore store)
    {
        _store = store;
        _rowCounts = (ushort*)EnbRetailHeap.AllocateMemory(EnbModernChatStore.Capacity * sizeof(ushort));
    }

    public void Dispose()
    {
        EnbRetailHeap.FreeMemory(_rowCounts);
        _rowCounts = null;
    }

    /// <summary>The rows of the last <see cref="Fill"/>, the oldest first.</summary>
    public ReadOnlySpan<EnbModernChatRow> Rows => _rows.AsSpan(_start);

    /// <summary>The words of a row, in the store.</summary>
    public ReadOnlySpan<char> TextOf(in EnbModernChatRow row) => _store[row.Line].Shown.Slice(row.Start, row.Length);

    /// <summary>The time before a row, or what stands in one between two lines; the number of letters.</summary>
    public int Write(in EnbModernChatRow row, Span<char> to)
    {
        ref readonly var line = ref _store[row.Line];
        int length;
        if (!row.Separator) line.Time.TryFormat(to, out length, "HH:mm", CultureInfo.InvariantCulture);
        else if (row.NewSession) line.Session.TryFormat(to, out length, "dddd d MMMM, HH:mm", CultureInfo.InvariantCulture);
        else line.Time.TryFormat(to, out length, "dddd d MMMM", CultureInfo.InvariantCulture);
        return length;
    }

    /// <summary>So many rows of the tab at most, from where it is scrolled to upwards. Room before the text for the time: 0 for none; then the further rows of a line stand in by the indent.</summary>
    public void Fill(EnbModernChatFilter filter, IEnbModernChatFont font, double width, int most, double timeWidth, double indent, float pixels)
    {
        Prepare(width - timeWidth, timeWidth > 0 ? 0 : indent, pixels);
        if (_rows.Length < most) _rows = new EnbModernChatRow[most];
        double further = timeWidth > 0 ? timeWidth : indent;
        int left = Collect(filter, font, most, timeWidth, further);
        if (filter.Scroll == 0 || Rows.Length == most) return;
        // Scrolled further than there are lines: the oldest one stands at the top then, and the window is full.
        filter.Scroll = Math.Max(0, filter.Scroll - left - (most - Rows.Length));
        Collect(filter, font, most, timeWidth, further);
    }

    // How many rows the scroll goes too far.
    private int Collect(EnbModernChatFilter filter, IEnbModernChatFont font, int most, double timeWidth, double further)
    {
        _start = _rows.Length;
        int skip = filter.Scroll, last = _rows.Length - most;
        long newer = -1;
        for (long i = _store.End - 1; i >= _store.First && _start > last; i--)
        {
            ref readonly var line = ref _store[i];
            if (!filter.Shows(in line, _store.HiddenTypes)) continue;
            if (newer >= 0 && IsApart(in _store[newer], in line, out bool session))
            {
                if (skip > 0) skip--;
                else _rows[--_start] = new EnbModernChatRow { Line = newer, Separator = true, NewSession = session };
                if (_start <= last) break;
            }
            newer = i;
            // Below what is seen the number is enough.
            if (skip > 0)
            {
                int rows = CountRows(i, font);
                if (rows <= skip)
                {
                    skip -= rows;
                    continue;
                }
            }
            int count = Break(line.Shown, font);
            for (int row = count - 1; row >= 0 && _start > last; row--)
            {
                if (skip > 0)
                {
                    skip--;
                    continue;
                }
                _rows[--_start] = new EnbModernChatRow { Line = i, Start = _breaks[row * 2], Length = _breaks[row * 2 + 1], Indent = row > 0 ? further : timeWidth, ShowsTime = row == 0 && timeWidth > 0 };
            }
        }
        return skip;
    }

    private static bool IsApart(ref readonly EnbModernChatLine newer, ref readonly EnbModernChatLine older, out bool session)
    {
        session = newer.Session != older.Session;
        return session || newer.Time.Date != older.Time.Date;
    }

    /// <summary>All rows of the tab, for the scroll bar; with the widths of the last <see cref="Fill"/>.</summary>
    public int CountRows(EnbModernChatFilter filter, IEnbModernChatFont font)
    {
        Follow();
        var of = (_store.First, _store.End, _store.Generation, _store.HiddenVersion, filter.Version, filter);
        if (_totalOf == of) return _total;
        int count = 0;
        long newer = -1;
        for (long i = _store.End - 1; i >= _store.First; i--)
        {
            if (!filter.Shows(in _store[i], _store.HiddenTypes)) continue;
            if (newer >= 0 && IsApart(in _store[newer], in _store[i], out _)) count++;
            newer = i;
            count += CountRows(i, font);
        }
        (_total, _totalOf) = (count, of);
        return count;
    }

    private void Prepare(double width, double indent, float pixels)
    {
        if (_key != (width, indent, pixels))
        {
            _key = (width, indent, pixels);
            _generation = -1;
        }
        Follow();
    }

    // Other lines, or another width: no number is known any more. 0 is one that is not known, for each line has a row.
    private void Follow()
    {
        if (_generation != _store.Generation)
        {
            _generation = _store.Generation;
            _counted = _store.First;
            _totalOf = default;
        }
        for (long i = Math.Max(_counted, _store.First); i < _store.End; i++) _rowCounts[i % EnbModernChatStore.Capacity] = 0;
        _counted = _store.End;
    }

    private int CountRows(long number, IEnbModernChatFont font)
    {
        ref ushort count = ref _rowCounts[number % EnbModernChatStore.Capacity];
        if (count == 0) count = (ushort)Math.Min(Break(_store[number].Shown, font), ushort.MaxValue);
        return count;
    }

    // Each row as long as it fits, broken where there is room between two words, if there is any.
    private int Break(ReadOnlySpan<char> text, IEnbModernChatFont font)
    {
        int count = 0, start = 0;
        while (start < text.Length)
        {
            double room = count == 0 ? _key.Width : _key.Width - _key.Indent;
            int end = text.Length;
            if (font.Measure(text[start..]) > room)
            {
                // Found by halving: a long line is measured a few times, not once for each letter.
                int fit = start + 1, over = text.Length;
                while (over - fit > 1)
                {
                    int middle = (fit + over) / 2;
                    if (font.Measure(text[start..middle]) <= room) fit = middle;
                    else over = middle;
                }
                int space = text[start..fit].LastIndexOf(' ');
                end = space > 0 ? start + space : fit;
            }
            Put(count++, start, end - start);
            start = end;
            while (start < text.Length && text[start] == ' ') start++;
        }
        if (count == 0) Put(count++, 0, 0);
        return count;
    }

    private void Put(int row, int start, int length)
    {
        if (row * 2 + 1 >= _breaks.Length) Array.Resize(ref _breaks, _breaks.Length * 2);
        (_breaks[row * 2], _breaks[row * 2 + 1]) = (start, length);
    }
}
