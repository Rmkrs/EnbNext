using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>A file of the port that is not read from the disk while it is open: its bytes (null: it is not there), and who takes what was written when it is closed (null: it cannot be written). With <paramref name="look"/> the bytes are looked for when somebody wants to read them: who only writes waits for nothing.</summary>
internal sealed class EnbBytesFile(string name, byte[]? bytes, Action<string, byte[]>? write, Action<byte[]?>? opened = null, Func<byte[]?>? look = null) : IEnbFileClass
{
    private byte[]? _bytes = bytes;
    private Func<byte[]?>? _look = look;
    private MemoryStream? _written;
    private int _at;

    private byte[]? Bytes
    {
        get
        {
            if (_look is { } look) (_look, _bytes) = (null, look());
            return _bytes;
        }
    }

    public bool IsOpen { get; private set; }
    public bool IsAvailable(int forced) => IsOpen || Bytes is not null;

    public int Open(int mode)
    {
        Close();
        if (mode == 1 && Bytes is { } there) opened?.Invoke(there);
        else if (mode == 2 && write is not null) _written = new MemoryStream();
        else return 0;
        (IsOpen, _at) = (true, 0);
        return 1;
    }

    public int Read(Span<byte> buffer)
    {
        bool openedHere = !IsOpen;
        if ((openedHere && Open(1) == 0) || _written is not null) return 0;
        int count = Math.Min(buffer.Length, Bytes!.Length - _at);
        Bytes.AsSpan(_at, count).CopyTo(buffer);
        _at += count;
        if (openedHere) Close();
        return count;
    }

    public int Write(ReadOnlySpan<byte> buffer)
    {
        bool openedHere = !IsOpen;
        if ((openedHere && Open(2) == 0) || _written is null) return 0;
        _written.Write(buffer);
        if (openedHere) Close();
        return buffer.Length;
    }

    public void Close()
    {
        IsOpen = false;
        if (_written is not { } written) return;
        _written = null;
        (_look, _bytes) = (null, written.ToArray());
        write!(name, _bytes);
    }

    // As EnbRawFilePointer: a place outside of the file is its end or its start.
    public int Seek(int offset, int origin)
    {
        if (!IsOpen || _written is not null) return _written is null ? 0 : (int)_written.Length;
        long to = origin switch { 1 => (long)_at + offset, 2 => (long)Bytes!.Length + offset, _ => offset };
        return _at = (int)Math.Clamp(to, 0, Bytes!.Length);
    }

    public int Tell() => Seek(0, 1);
    public int Size() => _written is { } written ? (int)written.Length : Bytes?.Length ?? 0;
    public uint GetDateTime() => 0;
    public string FileName() => name;

    public int Create()
    {
        if (Open(2) == 0) return 0;
        Close();
        return 1;
    }

    /// <summary>Nothing in the port deletes one of these.</summary>
    public int Delete() => 0;
    public bool SetDateTime(uint stamp) => false;
    public void Error(int error, int canRetry, string? file) { }
    public void Bias(int start, int length) => throw new NotSupportedException();
}
