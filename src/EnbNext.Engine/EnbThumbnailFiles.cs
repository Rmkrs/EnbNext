using System.Security.Cryptography;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The path object the thumbnail code opens its files through (009D0C60; EnbThumbnailManager.MixfileFiles): the .mix
/// packages in the installed mixfiles folder, which are only read, and the .th6 files in a folder of the client's own user
/// files, never in the installation.
/// <para>Retail keeps a .th6 whose date and first four bytes are right (0091B310), so one that is stale or damaged stays, and
/// players let the launcher delete them all at every start (Delete TH6 Files). Here a .th6 has a small file beside it (.th6.key)
/// with what it was made from and what it holds. It is there for the client only when that agrees with the package and the
/// bytes; otherwise retail's code finds no file and builds that one again.</para>
/// <para>The client works on the bytes in memory. A written .th6 gets a name of its own and is renamed when it is complete, so
/// several clients at once and a client that ends halfway leave no half file, and one that cannot write there still has its
/// thumbnails.</para></summary>
public sealed class EnbThumbnailFiles : IEnbFileFactory
{
    // Raise it when the same package would give other thumbnails (00919300, 00919A50, 0091A220). The checksum is that of the thumbnails
    // of a fixed input (EnbThumbnailCacheFolderTests.TheFormatIsRaisedWhenTheThumbnailsChange), which turns red then.
    private const int Format = 1;
    internal const string FormatChecksum = "A7EEA8762BE10FEB";
    private const string Thumbnails = ".th6", Key = ".key", Unfinished = ".tmp";
    private readonly string _mixFiles;
    private readonly Dictionary<string, Kept> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folder is made; what belongs to no package of the mixfiles folder and what a client left unfinished is
    /// deleted from it. A folder that cannot be made is no reason not to start; without one the files are in memory only.</summary>
    public EnbThumbnailFiles(string mixFiles, string? folder)
    {
        (_mixFiles, Folder) = (mixFiles, folder);
        if (folder is null) return;
        Try(() =>
        {
            Directory.CreateDirectory(folder);
            foreach (string path in Directory.GetFiles(folder))
                if (IsLeftOver(Path.GetFileName(path))) Try(() => File.Delete(path));
        });
    }

    /// <summary>Where the .th6 files are, if anywhere.</summary>
    public string? Folder { get; }

    /// <summary>EnbNext/Thumbnails beside the other user files; none for a user without such a folder.</summary>
    public static string? DefaultFolder => FolderOf(EnbNext.Installation.EnbOwnPlaces.Local);

    // An empty name would make it a folder wherever the client was started.
    internal static string? FolderOf(string userFiles) => userFiles.Length == 0 ? null : Path.Combine(userFiles, "EnbNext", "Thumbnails");

    /// <summary>009D0C60: a .th6 of the folder, whatever directory its name has; any other file in the mixfiles folder.</summary>
    public IEnbFileClass? GetFile(string name)
    {
        if (!name.EndsWith(Thumbnails, StringComparison.OrdinalIgnoreCase))
            return new EnbRawFileClass(Path.IsPathRooted(name) ? name : Path.Combine(_mixFiles, name));
        string file = name[(name.AsSpan().LastIndexOfAny('\\', '/') + 1)..]; // a name of Windows, on Linux too
        if (!_files.TryGetValue(file, out var kept)) _files.Add(file, kept = new Kept(Folder is null ? null : Path.Combine(Folder, file), PackageOf(file)));
        return new MemoryFile(kept);
    }

    /// <summary>009D0EC0: the file closed.</summary>
    public void ReturnFile(IEnbFileClass file) => file?.Close();

    /// <summary>The bytes held in memory are let go; a file asked for again is read again.</summary>
    public void Release() => _files.Clear();

    private string PackageOf(string th6) => Path.Combine(_mixFiles, string.Concat(th6.AsSpan(0, th6.Length - 3), "mix"));

    private bool IsLeftOver(string name)
    {
        if (name.EndsWith(Unfinished, StringComparison.OrdinalIgnoreCase)) return true;
        if (name.EndsWith(Thumbnails + Key, StringComparison.OrdinalIgnoreCase)) name = name[..^Key.Length];
        return name.EndsWith(Thumbnails, StringComparison.OrdinalIgnoreCase) && !File.Exists(PackageOf(name));
    }

    private static bool Try(Action action)
    {
        try { action(); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    // One .th6: its bytes when it is there, and its date.
    private sealed class Kept
    {
        private readonly string _path = "";
        // The package as it was before the thumbnails were made from it; none for global.th6, which belongs to no package. That one
        // is never on the disk: retail does not check its entries when it reads them (0091B840), and they are made when asked for.
        private readonly string? _package;

        internal byte[]? Data;
        internal uint Stamp;

        internal Kept(string? path, string package)
        {
            if (path is null) return;
            _path = path;
            string? from = null;
            uint date = 0;
            Try(() =>
            {
                var mix = new FileInfo(package);
                if (mix.Exists)
                    (from, date) = ($"{Format}\n{mix.FullName}\n{mix.Length}\n{mix.LastWriteTimeUtc.Ticks}\n", EnbRawFileClass.DosDateTime(mix.LastWriteTimeUtc));
            });
            _package = from;
            if (from is null) return;
            Try(() =>
            {
                byte[] data = File.ReadAllBytes(path);
                if (File.ReadAllBytes(path + Key).AsSpan().SequenceEqual(Description(data))) (Data, Stamp) = (data, date);
            });
        }

        private byte[] Description(byte[] data) => Encoding.UTF8.GetBytes($"{_package}{data.Length}\n{Convert.ToHexString(SHA256.HashData(data))}\n");

        // The .th6 first: a client that ends between the two leaves a description that does not agree.
        internal void Save()
        {
            if (_package is not null && Data is { } data && Replace(_path, data)) Replace(_path + Key, Description(data));
        }

        // Windows does not replace a file that another client is reading; that client makes its own then, or the next start does.
        private static bool Replace(string path, byte[] data)
        {
            string unfinished = $"{path}.{Guid.NewGuid():N}{Unfinished}";
            if (Try(() =>
                {
                    File.WriteAllBytes(unfinished, data);
                    File.Move(unfinished, path, true);
                })) return true;
            Try(() => File.Delete(unfinished));
            return false;
        }
    }

    // A .th6 as the thumbnail code uses it (0091B310, 00919DD0, 0091A220), over the bytes in memory.
    private sealed class MemoryFile(Kept kept) : IEnbFileClass
    {
        private MemoryStream? _written;
        private int _at;

        public bool IsOpen { get; private set; }
        public bool IsAvailable(int forced) => IsOpen || kept.Data is not null;

        public int Open(int mode)
        {
            Close();
            if (mode == 2) (_written, kept.Data, kept.Stamp) = (new MemoryStream(), [], 0);
            else if (mode != 1 || kept.Data is null) return 0;
            (IsOpen, _at) = (true, 0);
            return 1;
        }

        public int Read(Span<byte> buffer)
        {
            bool opened = !IsOpen;
            if (opened && Open(1) == 0) return 0;
            int count = Math.Min(buffer.Length, kept.Data!.Length - _at);
            kept.Data.AsSpan(_at, count).CopyTo(buffer);
            _at += count;
            if (opened) Close();
            return count;
        }

        public int Write(ReadOnlySpan<byte> buffer)
        {
            if (_written is null) return 0;
            _written.Write(buffer);
            return buffer.Length;
        }

        public void Close()
        {
            IsOpen = false;
            if (_written is not { } written) return;
            _written = null;
            kept.Data = written.ToArray();
            if (written.Length != 0) kept.Save(); // Create alone writes nothing
        }

        public int Create()
        {
            Open(2);
            Close();
            return 1;
        }

        public int Delete()
        {
            Close();
            if (kept.Data is null) return 0;
            kept.Data = null;
            return 1;
        }

        public uint GetDateTime() => kept.Stamp;

        public bool SetDateTime(uint stamp)
        {
            if (_written is null) return false;
            kept.Stamp = stamp;
            return true;
        }

        public int Size() => kept.Data?.Length ?? 0;
        public void Error(int error, int canRetry, string? name) { }

        // The thumbnail code calls none of these on a .th6.
        public string FileName() => throw new NotSupportedException();
        public int Seek(int offset, int origin) => throw new NotSupportedException();
        public int Tell() => throw new NotSupportedException();
        public void Bias(int start, int length) => throw new NotSupportedException();
    }
}
