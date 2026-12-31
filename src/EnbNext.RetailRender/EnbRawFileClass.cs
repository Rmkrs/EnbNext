namespace EnbNext.RetailRender;

/// <summary>The path object 009D0C60 searches with: 009D07D0 / String::AssignNormalizedPath give it a directory (the
/// thumbnail code passes "..\data\client\mixfiles\", 00B7021C, relative to the working directory), and 009D0C60 makes a
/// raw file (NullResolvedFileCtor 009E7900, vtable 00B154C0) named by that directory and the file name. 009D0EC0 returns
/// the file.</summary>
public sealed class EnbRawFileFactory(string directory) : IEnbFileFactory
{
    /// <summary>The directory the path object was given.</summary>
    public string Directory { get; } = directory;

    /// <summary>009D0C60: a raw file for the directory and name; an absolute name (a drive or a UNC prefix) is taken as
    /// it is.</summary>
    public IEnbFileClass? GetFile(string name) => new EnbRawFileClass(Path.IsPathRooted(name) ? name : Path.Combine(Directory, name));

    /// <summary>009D0EC0: the file deleted through its virtual destructor (slot 0 with 1); the raw file's destructor
    /// closes its handle (Close), which is all of it the port keeps.</summary>
    public void ReturnFile(IEnbFileClass file) => file?.Close();
}

/// <summary>The raw disk file of vtable 00B154C0 (0x2C bytes, NullResolvedFileCtor 009E7900): +4 the open rights, +8 the
/// bias start, +0xC the bias length (-1 = none), +0x10 the handle (a FileStream here; none = closed), +0x14 the name.
/// The read buffer of +0x1C..+0x28 (Read 009E7A10, Seek 009E7B40, Close 009E79E0) only reads ahead of the position:
/// the positions and bytes a caller sees are those of the unbuffered slots ported here. Small reads come from a window
/// that is lent, larger ones straight into the caller's memory; the stream itself has no buffer.</summary>
public sealed class EnbRawFileClass(string path) : IEnbFileClass
{
    private FileStream? _handle;
    private int _pointer;
    private int _rights;
    private int _biasStart;
    private int _biasLength = -1;
    // What a file that is open for reading alone has read ahead; lent while it is open.
    private byte[]? _window;
    private int _windowAt, _windowBytes;

    /// <summary>Not in the original client: what others may do with a file that is read here. Retail lets them read; a file of the player's own he may also move or delete meanwhile.</summary>
    public FileShare ReadShare { get; init; } = FileShare.Read;

    /// <summary>The file's name (+0x14).</summary>
    public string Path { get; } = path;

    // Where the disk has it. The names are those of Windows, in retail's texts and in its search list: where a file system tells large letters from small ones, or has another separator, it is the file that is there.
    private string OnDisk => OperatingSystem.IsWindows() ? Path : EnbNext.Installation.EnbPathCase.Resolve(Path.Replace('\\', System.IO.Path.DirectorySeparatorChar));

    /// <summary>+4: the mode of the last Open.</summary>
    public int Rights => _rights;

    /// <summary>vt+4 File_Name (00683DF0): the name (+0x14).</summary>
    public string FileName() => Path;

    /// <summary>vt+0x14 Is_Available (006842E0): false for an empty name; true when open; otherwise the file is opened
    /// for reading (CreateFile GENERIC_READ, FILE_SHARE_READ, OPEN_EXISTING) and closed again: whether that worked. A
    /// forced call opens it through Open(1) and answers true either way.</summary>
    public bool IsAvailable(int forced)
    {
        if (Path.Length == 0) return false;
        if (IsOpen) return true;
        if (forced == 0)
        {
            FileStream? probe = Create(FileMode.Open, FileAccess.Read, ReadShare);
            if (probe is null) return false;
            probe.Dispose();
            return true;
        }
        Open(1);
        if (!IsOpen) return true;
        _handle!.Dispose();
        _handle = null;
        return true;
    }

    /// <summary>vt+0x18 Is_Open (00683E40): the handle is set.</summary>
    public bool IsOpen => _handle is not null;

    /// <summary>vt+0x1C Open (006841D0): closes first; mode 1 reads (OPEN_EXISTING, shared for reading), 2 writes
    /// (CREATE_ALWAYS), 3 reads and writes (OPEN_ALWAYS); any other mode sets errno EINVAL and leaves the file closed. A
    /// biased file then seeks to 0. 1 when the handle is open, else 0.</summary>
    public int Open(int mode)
    {
        Close();
        _rights = mode;
        if (mode == 1) _handle = Create(FileMode.Open, FileAccess.Read, ReadShare);
        else if (mode == 2) _handle = Create(FileMode.Create, FileAccess.Write, FileShare.None);
        else if (mode == 3) _handle = Create(FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _pointer = 0;
        if (_biasStart != 0 || _biasLength != -1) Seek(0, 0);
        return IsOpen ? 1 : 0;
    }

    // CreateFileA: INVALID_HANDLE_VALUE (null here) when the file cannot be opened that way.
    private FileStream? Create(FileMode mode, FileAccess access, FileShare share)
    {
        try { return new FileStream(OnDisk, mode, access, share, 1); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return null; }
    }

    /// <summary>vt+0x24 Read (00684420): a closed file is opened (Open(1)) for the read and closed after it (0 when it
    /// cannot be opened); a biased file reads at most the bias length less the position; ReadFile is repeated until the
    /// count is read or a read gives 0 bytes. A failed ReadFile (a handle opened only for writing) goes to Error, which
    /// returns, and the loop asks again with the same count: retail never leaves it, and neither does the port (as for
    /// 009BEB20's endless loop). The bytes read.</summary>
    public int Read(Span<byte> buffer)
    {
        bool opened = false;
        if (!IsOpen)
        {
            if (Open(1) == 0) return 0;
            opened = true;
        }
        int count = buffer.Length;
        if (_biasLength != -1)
        {
            int left = _biasLength - Seek(0, 1);
            if (left <= count) count = left;
        }
        int total = 0;
        while (count > 0)
        {
            if (!ReadFile(buffer.Slice(total, count), out int n)) continue;
            if (n == 0) break;
            total += n;
            count -= n;
        }
        if (opened) Close();
        return total;
    }

    // ReadFile on the handle at the pointer: a handle opened only for writing fails (false; Error does nothing).
    private bool ReadFile(Span<byte> into, out int n)
    {
        n = 0;
        if (!_handle!.CanRead) return false;
        const int Window = 8192;
        if (_rights == 1 && into.Length <= Window / 4)
        {
            if (_window is null || _pointer < _windowAt || _pointer + into.Length > _windowAt + _windowBytes)
            {
                _window ??= System.Buffers.ArrayPool<byte>.Shared.Rent(Window);
                _windowAt = _pointer;
                _handle.Position = _pointer;
                _windowBytes = _handle.Read(_window, 0, Window);
            }
            n = Math.Min(into.Length, _windowBytes);
            _window.AsSpan(_pointer - _windowAt, n).CopyTo(into);
            _pointer += n;
            return true;
        }
        _handle.Position = _pointer;
        n = _handle.Read(into);
        _pointer += n;
        return true;
    }

    /// <summary>vt+0x28 Seek (009E7B40 over 006846C0, EnbRawFilePointer): the new position, or -1 when SetFilePointer
    /// fails on a file without a bias.</summary>
    public int Seek(int offset, int origin)
        => EnbRawFilePointer.Seek(IsOpen, ref _pointer, IsOpen ? _handle!.Length : 0, _biasStart, _biasLength, offset, origin);

    /// <summary>vt+0x2C Tell (00683D20): Seek(0, 1).</summary>
    public int Tell() => Seek(0, 1);

    /// <summary>vt+0x30 Size (006848F0): the bias length; without a bias it is set now to the file's size less the bias
    /// start (GetFileSize when open; otherwise the file is opened with Open(1), sized through this slot and closed; 0 when
    /// it cannot be opened).</summary>
    public int Size()
    {
        if (_biasLength == -1)
        {
            int size = 0;
            if (IsOpen) size = (int)_handle!.Length;
            else if (Open(1) != 0)
            {
                size = Size();
                Close();
            }
            _biasLength = size - _biasStart;
        }
        return _biasLength;
    }

    /// <summary>vt+0x34 Write (009E7B20 -> 00684540): a closed file is opened with Open(2) for the write and closed
    /// after it (0 when it cannot be opened); WriteFile at the pointer (on a handle not opened for writing it fails and
    /// writes 0 bytes); a biased file whose pointer is now past start + length has its bias length grown to it. The
    /// bytes written.</summary>
    public int Write(ReadOnlySpan<byte> buffer)
    {
        bool opened = false;
        if (!IsOpen)
        {
            if (Open(2) == 0) return 0;
            opened = true;
        }
        int written = 0;
        if (_handle!.CanWrite)
        {
            _handle.Position = _pointer;
            _handle.Write(buffer);
            _pointer += buffer.Length;
            written = buffer.Length;
        }
        if (_biasLength != -1)
        {
            int at = EnbRawFilePointer.SetFilePointer(true, ref _pointer, _handle.Length, 0, 1);
            if (_biasStart + _biasLength < at)
                _biasLength = EnbRawFilePointer.SetFilePointer(true, ref _pointer, _handle.Length, 0, 1) - _biasStart;
        }
        if (opened) Close();
        return written;
    }

    /// <summary>vt+0x38 Close (009E79E0 -> 006843D0): the handle is closed when open; the bias stays.</summary>
    public void Close()
    {
        if (_window is not null) System.Buffers.ArrayPool<byte>.Shared.Return(_window);
        _window = null;
        _windowBytes = 0;
        if (_handle is null) return;
        _handle.Dispose();
        _handle = null;
    }

    /// <summary>vt+0x4C Bias (00684BE0): start 0 clears the bias (start 0, length -1). Otherwise the length becomes the
    /// size (Size, which sets it when unset), the start grows by <paramref name="start"/>, a given length (not -1) no
    /// larger than that size replaces it, a length below 1 becomes 0, and an open file seeks to 0 (006846C0).</summary>
    public void Bias(int start, int length)
    {
        if (start == 0)
        {
            _biasStart = 0;
            _biasLength = -1;
            return;
        }
        int size = Size();
        _biasLength = size;
        _biasStart += start;
        if (length != -1)
        {
            if (length <= size) size = length;
            _biasLength = size;
        }
        if (_biasLength < 1) _biasLength = 0;
        if (IsOpen) EnbRawFilePointer.Seek(true, ref _pointer, _handle!.Length, _biasStart, _biasLength, 0, 0);
    }

    /// <summary>vt+0xC Create (00684990): Close; Open(2) (CREATE_ALWAYS: the file made empty); when it opened, a file
    /// with a bias length (+0xC not -1) seeks to 0, the file is closed and 1 returned; else 0.</summary>
    public int Create()
    {
        Close();
        if (Open(2) == 0) return 0;
        if (_biasLength != -1) Seek(0, 0);
        Close();
        return 1;
    }

    /// <summary>vt+0x10 Delete (006849E0): Close; no name (+0x14 null) goes to Error(2, 0, null) (ENOENT) and goes on; a
    /// file that is not available (Is_Available(0)) gives 0; DeleteFileA: on failure Error(GetLastError, 0, the name) and
    /// 0, else 1.</summary>
    public int Delete()
    {
        Close();
        string? name = Path;
        if (name is null) Error(2, 0, null);
        if (!IsAvailable(0)) return 0;
        try
        {
            File.Delete(OnDisk);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error(ex.HResult & 0xFFFF, 0, Path);
            return 0;
        }
        return 1;
    }

    /// <summary>vt+0x44 Error (00683E60, thunk 0040B695): an empty body.</summary>
    public void Error(int error, int canRetry, string? name) { }

    /// <summary>vt+0x40 Set_Date_Time (00684B50): a closed file (handle -1) gives false; GetFileInformationByHandle, then
    /// DosDateTimeToFileTime(date = high word, time = low word) (false when either fails), then SetFileTime with the
    /// creation time kept and the access and write times the converted time: whether that worked. The converted FILETIME
    /// is taken as UTC, as GetDateTime's FileTimeToDosDateTime reads it. A handle opened only for reading lacks
    /// FILE_WRITE_ATTRIBUTES, so SetFileTime fails there (false). The bytes written through the FileStream are flushed
    /// first: WriteFile has put them in the file before retail's SetFileTime, so no later write may move the time.</summary>
    public bool SetDateTime(uint stamp)
    {
        if (_handle is null) return false;
        if (!DosDateTimeToFileTime((ushort)(stamp >> 16), (ushort)stamp, out DateTime utc)) return false;
        try
        {
            _handle.Flush();
            File.SetLastAccessTimeUtc(_handle.SafeFileHandle, utc);
            File.SetLastWriteTimeUtc(_handle.SafeFileHandle, utc);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>DosDateTimeToFileTime: year 1980 + date bits 9..15, month bits 5..8, day bits 0..4, hour time bits
    /// 11..15, minute bits 5..10, seconds twice bits 0..4; false when the fields make no valid time (RtlTimeFieldsToTime
    /// checks month 1..12, the day inside its month, hour &lt; 24, minute &lt; 60, second &lt; 60).</summary>
    public static bool DosDateTimeToFileTime(ushort date, ushort time, out DateTime utc)
    {
        utc = default;
        int year = 1980 + (date >> 9), month = (date >> 5) & 0xF, day = date & 0x1F;
        int hour = time >> 11, minute = (time >> 5) & 0x3F, second = (time & 0x1F) * 2;
        if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
        if (hour > 23 || minute > 59 || second > 59) return false;
        utc = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
        return true;
    }

    /// <summary>+8 / +0xC: the bias start and length (-1 = none).</summary>
    public int BiasStart => _biasStart;
    /// <summary>+0xC: the bias length (-1 = none).</summary>
    public int BiasLength => _biasLength;

    /// <summary>vt+0x3C (00684A60): the last-write time (GetFileInformationByHandle) as FileTimeToDosDateTime gives it,
    /// date in the high word and time in the low word; a file that is not open is opened (Open(1)) and closed around it.
    /// 0 when the file cannot be opened.</summary>
    public uint GetDateTime()
    {
        if (!IsOpen)
        {
            if (Open(1) == 0) return 0;
            uint stamp = DosDateTime(File.GetLastWriteTimeUtc(OnDisk));
            Close();
            return stamp;
        }
        return DosDateTime(File.GetLastWriteTimeUtc(OnDisk));
    }

    /// <summary>FileTimeToDosDateTime on a file's FILETIME (UTC, not converted to local time): the time is taken up to the next
    /// two-second step (the installed thumbnail files' recorded times are their textures' last-write times rounded up this way); date =
    /// (year - 1980) &lt;&lt; 9 | month &lt;&lt; 5 | day, time = hour &lt;&lt; 11 | minute &lt;&lt; 5 | second / 2. Outside 1980..2107
    /// FileTimeToDosDateTime fails and writes neither word: 00684A60's two stack words then hold what nothing in the call wrote,
    /// 0.</summary>
    public static uint DosDateTime(DateTime utc)
    {
        const long step = 2 * TimeSpan.TicksPerSecond;
        long ticks = (utc.Ticks + step - 1) / step * step;
        var t = new DateTime(ticks, DateTimeKind.Utc);
        if (t.Year < 1980 || t.Year > 2107) return 0;
        uint date = (uint)((t.Year - 1980) << 9 | t.Month << 5 | t.Day);
        uint time = (uint)(t.Hour << 11 | t.Minute << 5 | t.Second / 2);
        return date << 16 | time;
    }
}
