using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The file factory retail reaches through PTR_00BC77DC (vt+4 Get_File, vt+8 Return_File), over the installed
/// game's files in RunClient's search order (EnbRetailFileResolver: the loose search 009D0C60 over the RunClient paths
/// 00B7023C, then the packages 004E57A0). <c>readOnly</c>, not in retail: no file of it can be opened to be written, made, deleted or
/// given another date.</summary>
public sealed class EnbRetailFileFactory(EnbRetailFileResolver files, bool readOnly = false) : IEnbFileFactory
{
    /// <summary>vt+4 Get_File: a file of that name.</summary>
    public IEnbFileClass? GetFile(string name) => new EnbRetailFileClass(files, name, readOnly);
    /// <summary>vt+8 Return_File: the file is dropped.</summary>
    public void ReturnFile(IEnbFileClass file) { }
}

/// <summary>A file the factory returns. 004E57A0 hands out one of two raw files (vtable 00B154C0): the loose search's
/// (009D0C60: the first search directory holding the name, else named by the last directory it tried) when that one
/// is available, else the package's: MixFileFactoryClass (vtable 00B14A30) Get_File 009D8030 asks its base factory for
/// the package file itself and biases it to the member (vt+0x4C Bias 00684BE0: start = the member's offset, length =
/// the member's size). A loose or missing name is an EnbRawFileClass here; a package member is read from the package
/// catalog, its slots those of the biased raw file of the package.</summary>
public sealed class EnbRetailFileClass(EnbRetailFileResolver files, string name, bool readOnly = false) : IEnbFileClass
{
    private bool _resolved;
    private EnbRawFileClass? _raw;
    private EnbMixResourceLocation? _package;
    private byte[]? _window;
    private int _windowAt, _windowBytes;
    private bool _open;
    private int _pointer;
    private int _biasStart;
    private int _biasLength = -1;

    // 004E57A0 picks the file once: the loose one when the search finds it, else the package member, else the loose
    // search's file (not available). The loose search only locates (009D0C60 / Is_Available 006842E0): the loose
    // content is read through the raw handle, a member's from its package.
    private void Resolve()
    {
        if (_resolved) return;
        _resolved = true;
        if (files.TryLocate(name, out var package, out var loosePath))
        {
            if (loosePath is not null) { _raw = new EnbRawFileClass(loosePath); return; }
            _package = package;
            // Bias(offset, size) on the package's raw file: Size gives the package's length, the length becomes the
            // smaller of it and the member's size (the catalog only keeps members inside their package), at least 0.
            _biasStart = (int)package!.DataOffset;
            _biasLength = Math.Max(0, (int)package.DataLength);
            return;
        }
        _raw = new EnbRawFileClass(files.UnfoundLoosePath(name));
    }

    /// <summary>vt+4 File_Name (00683DF0): the raw file's name: the loose path found, the package's path for a member,
    /// or the loose search's last candidate.</summary>
    public string FileName()
    {
        Resolve();
        return _raw?.FileName() ?? _package!.ArchivePath;
    }

    /// <summary>vt+0x14 Is_Available (006842E0): the package of a member opens for reading.</summary>
    public bool IsAvailable(int forced)
    {
        Resolve();
        return _raw?.IsAvailable(forced) ?? true;
    }

    /// <summary>vt+0x18 Is_Open (00683E40).</summary>
    public bool IsOpen => _raw?.IsOpen ?? _open;

    /// <summary>vt+0x1C Open (006841D0). A member's package opens for reading (mode 1) and then seeks to the member's
    /// start. Modes 2 and 3 would open the installed package itself for writing (2 recreates it empty): the port leaves
    /// a member closed for them, as for any other mode. Accepted as it is, since no caller opens a member in mode 2 / 3
    /// (unreachable); retail would open the .mix for writing.</summary>
    public int Open(int mode)
    {
        Resolve();
        if (readOnly && mode != 1)
        {
            Close();
            return 0;
        }
        if (_raw is not null) return _raw.Open(mode);
        Close();
        _open = mode == 1;
        _pointer = 0;
        Seek(0, 0);
        return _open ? 1 : 0;
    }

    /// <summary>vt+0x24 Read (00684420) on a member: a closed member is opened for the read and closed after it; at most
    /// the bias length less the position is read.</summary>
    public int Read(Span<byte> buffer)
    {
        Resolve();
        if (_raw is not null) return _raw.Read(buffer);
        bool opened = false;
        if (!_open)
        {
            if (Open(1) == 0) return 0;
            opened = true;
        }
        int count = buffer.Length;
        int left = _biasLength - Seek(0, 1);
        if (left <= count) count = left;
        int total = 0;
        if (count > 0)
        {
            // Straight from the package's file (its handle stays open, as retail's does) into the caller's memory.
            if (ReadMember(buffer[..count])) total = count;
            _pointer += total;
        }
        if (opened) Close();
        return total;
    }

    // Many readers take a few bytes at a time (chunk heads, an MP3's frames): those come from a window of the package that is lent while the member is open. Larger
    // pieces go straight to the caller.
    private bool ReadMember(Span<byte> into)
    {
        const int Window = 8192;
        string package = _package!.ArchivePath;
        if (into.Length > Window / 4) return EnbMixResourceCatalog.TryReadArchiveRange(package, _pointer, into);
        if (_window is null || _pointer < _windowAt || _pointer + into.Length > _windowAt + _windowBytes)
        {
            _window ??= System.Buffers.ArrayPool<byte>.Shared.Rent(Window);
            _windowAt = _pointer;
            _windowBytes = Math.Min(Window, _biasStart + _biasLength - _pointer);
            if (!EnbMixResourceCatalog.TryReadArchiveRange(package, _windowAt, _window.AsSpan(0, _windowBytes)))
            {
                _windowBytes = 0;
                return false;
            }
        }
        _window.AsSpan(_pointer - _windowAt, into.Length).CopyTo(into);
        return true;
    }

    /// <summary>vt+0x28 Seek (009E7B40 over 006846C0) on a member: the biased seek (EnbRawFilePointer); the position
    /// stays inside 0 .. the member's size. The package's length is never asked: a biased seek turns origin 2 into 0.</summary>
    public int Seek(int offset, int origin)
    {
        Resolve();
        if (_raw is not null) return _raw.Seek(offset, origin);
        return EnbRawFilePointer.Seek(_open, ref _pointer, (long)_biasStart + _biasLength, _biasStart, _biasLength, offset, origin);
    }

    /// <summary>vt+0x2C Tell (00683D20): Seek(0, 1).</summary>
    public int Tell() => Seek(0, 1);

    /// <summary>vt+0x30 Size (006848F0): a member's bias length.</summary>
    public int Size()
    {
        Resolve();
        return _raw?.Size() ?? _biasLength;
    }

    /// <summary>vt+0x34 Write (009E7B20 -> 00684540). An open member's package is open only for reading, so WriteFile
    /// fails and 0 bytes are written; a closed one would be opened with Open(2), which the port refuses (Open): 0.</summary>
    public int Write(ReadOnlySpan<byte> buffer)
    {
        Resolve();
        if (readOnly) return 0;
        if (_raw is not null) return _raw.Write(buffer);
        if (!_open && Open(2) == 0) return 0;
        return 0;
    }

    /// <summary>vt+0x38 Close (009E79E0 -> 006843D0): the handle is closed; the bias stays.</summary>
    public void Close()
    {
        Resolve();
        if (_raw is not null) { _raw.Close(); return; }
        _open = false;
        if (_window is null) return;
        System.Buffers.ArrayPool<byte>.Shared.Return(_window);
        _window = null;
        _windowBytes = 0;
    }

    /// <summary>vt+0xC Create (00684990): Close, Open(2): a member's Open(2) is refused (Open), so a member gives
    /// 0.</summary>
    public int Create()
    {
        Resolve();
        if (readOnly) return 0;
        if (_raw is not null) return _raw.Create();
        Close();
        if (Open(2) == 0) return 0;
        Seek(0, 0);
        Close();
        return 1;
    }

    /// <summary>vt+0x10 Delete (006849E0) on the raw file. A member's raw file is its package: retail would DeleteFileA
    /// the installed .mix. No caller reaches it (0091A220 deletes the .th6 from the loose search 009D0C60, never a
    /// member), so, as for Open(2) / Open(3) on a member, the port leaves the package and gives 0.</summary>
    public int Delete()
    {
        Resolve();
        if (readOnly) return 0;
        if (_raw is not null) return _raw.Delete();
        Close();
        return 0;
    }

    /// <summary>vt+0x4C Bias (00684BE0) on the raw file. A member is already its package biased to it (004E57A0 through
    /// 009D8030); no caller biases a member again (009D8030 biases the files of its own base factory, the loose search),
    /// so the port leaves a member as it is.</summary>
    public void Bias(int start, int length)
    {
        Resolve();
        _raw?.Bias(start, length);
    }

    /// <summary>vt+0x40 Set_Date_Time (00684B50). A member's package handle is closed (false) or open only for reading,
    /// where SetFileTime fails for want of FILE_WRITE_ATTRIBUTES: false either way.</summary>
    public bool SetDateTime(uint stamp)
    {
        Resolve();
        if (readOnly) return false;
        if (_raw is not null) return _raw.SetDateTime(stamp);
        return false;
    }

    /// <summary>vt+0x3C (00684A60): the raw file's date; a member's is its package's last-write time.</summary>
    public uint GetDateTime()
    {
        Resolve();
        if (_raw is not null) return _raw.GetDateTime();
        return EnbRawFileClass.DosDateTime(File.GetLastWriteTimeUtc(_package!.ArchivePath));
    }
}
