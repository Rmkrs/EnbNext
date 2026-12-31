namespace EnbNext.Assets;

/// <summary>RunClient00526F4F..76 configures009D0C60's loose search before
/// 004E57A0 checks the package namespace. The working directory is the retail
/// executable directory supplied by the installation, not Next's process CWD.</summary>
public sealed class EnbRetailFileResolver(string workingDirectory, EnbMixResourceCatalog? packages, bool listLooseFiles = false)
{
    //Complete null-terminated RunClient literal00B7023C, in native order.
    private static readonly string[] SearchPaths =
    [
        ".", "../data/client/art", "../data/client/avatar", "../data/client/Font",
        "../data/client/htmldocs", "../data/client/ini", "../data/client/movie",
        "../data/client/sound", "../data/client/sound/talktree/eng", "../data/common",
        "../data/common/heightfields", "../data/client", "../data/client/output",
    ];
    private readonly string[] _workingDirectoryOnly = [Path.GetFullPath(workingDirectory)];
    private readonly string[] _searchDirectories = SearchPaths.Select(path => Path.Combine(Path.GetFullPath(workingDirectory), path)).ToArray();
    // The same without their "..", as every candidate is named.
    private readonly string[] _fullDirectories = SearchPaths.Select(path => Path.GetFullPath(Path.Combine(Path.GetFullPath(workingDirectory), path))).ToArray();

    // With listLooseFiles (the installed game): the loose files of each search directory are listed, so that a name
    // none of them holds costs no file-system calls. A listing is checked against its directory's write time (which
    // changes when a file is added, removed or renamed) at most once a second, so a file put there while the game
    // runs is found within that second. Without it every read tests the file system itself.
    // CheckedAt is renewed in place when the directory is unchanged.
    private sealed class DirectoryListing(NameSet names, DateTime writtenUtc, long checkedAt)
    {
        public readonly NameSet Names = names;
        public readonly DateTime WrittenUtc = writtenUtc;
        public long CheckedAt = checkedAt;
    }
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DirectoryListing> _listings = new(StringComparer.Ordinal);

    // A directory's file names as one text with end offsets and a case-insensitive hash over them: the names are
    // only tested, so none is kept as its own string.
    private sealed class NameSet
    {
        private readonly string _text;
        private readonly int[] _ends;
        private readonly int[] _buckets;
        private readonly int[] _next;
        public NameSet(List<int> ends, string text)
        {
            _text = text; _ends = ends.ToArray();
            _buckets = new int[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(8, _ends.Length))];
            Array.Fill(_buckets, -1);
            _next = new int[_ends.Length];
            for (int i = _ends.Length - 1; i >= 0; i--)
            {
                ref int head = ref _buckets[string.GetHashCode(Name(i), StringComparison.OrdinalIgnoreCase) & (_buckets.Length - 1)];
                _next[i] = head; head = i;
            }
        }
        private ReadOnlySpan<char> Name(int i) => _text.AsSpan(i == 0 ? 0 : _ends[i - 1], _ends[i] - (i == 0 ? 0 : _ends[i - 1]));
        public bool Contains(ReadOnlySpan<char> name)
        {
            for (int i = _buckets[string.GetHashCode(name, StringComparison.OrdinalIgnoreCase) & (_buckets.Length - 1)]; i >= 0; i = _next[i])
                if (name.Equals(Name(i), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    private NameSet Listing(string directory)
    {
        long now = Environment.TickCount64;
        if (_listings.TryGetValue(directory, out var listing) && now - Volatile.Read(ref listing.CheckedAt) < 1000) return listing.Names;
        string resolved = EnbNext.Installation.EnbPathCase.Resolve(directory);
        DateTime written = default;
        try { if (Directory.Exists(resolved)) written = Directory.GetLastWriteTimeUtc(resolved); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (listing is not null && listing.WrittenUtc == written)
        {
            Volatile.Write(ref listing.CheckedAt, now);
            return listing.Names;
        }
        var text = new System.Text.StringBuilder();
        var ends = new List<int>();
        if (written != default)
            try { foreach (string file in EnbNext.Installation.EnbPathCase.FileNames(resolved)) { text.Append(file); ends.Add(text.Length); } }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        var names = new NameSet(ends, text.ToString());
        _listings[directory] = new(names, written, now);
        return names;
    }

    // A name that is exactly one file-name component as a directory lists it. Anything else (a path, or a name the
    // file system would normalise or expand) is tested against the file system itself.
    private static bool PlainName(ReadOnlySpan<char> name)
    {
        if (name.Length == 0 || name[^1] is ' ' or '.') return false;
        foreach (char c in name)
            if (c is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|' or '~' || c < ' ') return false;
        return true;
    }

    public bool TryRead(string name, out byte[] bytes, out EnbMixResourceLocation? packageLocation, out string? loosePath)
    {
        packageLocation = null;
        if (TryReadLoose(name, out bytes, out loosePath)) return true;
        if (packages is not null && packages.TryReadResource(name,out bytes,out var location))
        {
            packageLocation = location;
            return true;
        }
        bytes = [];
        return false;
    }

    /// <summary>009D0C60's search as 004E57A0 uses it: the first search directory holding the name (Is_Available
    /// 006842E0 on each candidate), else the package member. The content of neither is read.</summary>
    public bool TryLocate(string name, out EnbMixResourceLocation? packageLocation, out string? loosePath)
    {
        packageLocation = null;
        if (TryReadLooseCore(name, rent: false, read: false, out _, out _, out loosePath)) return true;
        if (packages is null || !packages.TryLocateResource(name, out var location)) return false;
        packageLocation = location;
        return true;
    }

    /// <summary>The name 009D0C60 leaves on its raw file when no search directory holds the file: a direct name (a drive
    /// or a UNC prefix) as it is, otherwise the last candidate it tried, the last search directory and the name.</summary>
    public string UnfoundLoosePath(string name)
    {
        string nativeName = name.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        bool direct = name.Length >= 2 && (name[1] == ':' || name[0] == '\\' && name[1] == '\\')
            || !OperatingSystem.IsWindows() && Path.IsPathRooted(nativeName);
        if (direct) return name;
        return _searchDirectories[^1] + Path.DirectorySeparatorChar + nativeName;
    }

    private bool TryReadLoose(string name, out byte[] bytes, out string? loosePath)
        => TryReadLooseCore(name, rent: false, read: true, out bytes, out _, out loosePath);

    private static byte[] ReadRented(string path, out int length)
    {
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long size = RandomAccess.GetLength(handle);
        if (size > Array.MaxLength) throw new IOException($"The file '{path}' is too long to read.");
        length = (int)size;
        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(Math.Max(1, length));
        try
        {
            int read = 0;
            while (read < length)
            {
                int count = RandomAccess.Read(handle, buffer.AsSpan(read, length - read), read);
                if (count == 0) break;
                read += count;
            }
            // A file that shrank while it was read gives the bytes that were there, as a whole-file read does.
            length = read;
            return buffer;
        }
        catch { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); throw; }
    }

    private bool TryReadLooseCore(string name, bool rent, bool read, out byte[] bytes, out int length, out string? loosePath)
    {
        bytes = []; length = 0; loosePath = null;
        string nativeName = name.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        //009D0D7D..9F: a drive prefix or leading double backslash bypasses
        //the configured semicolon list. Other names retain their directories.
        bool direct = name.Length >= 2 && (name[1] == ':' || name[0] == '\\' && name[1] == '\\')
            // A rooted path on a Unix file system is the same kind of direct name.
            || !OperatingSystem.IsWindows() && Path.IsPathRooted(nativeName);
        // A plain name is checked against each directory listing before any candidate path is made.
        bool plain = !direct && PlainName(nativeName), listedPlain = listLooseFiles && plain;
        foreach (string directory in direct ? _workingDirectoryOnly : _fullDirectories)
        {
            if (listedPlain)
                try { if (!Listing(directory).Contains(nativeName)) continue; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            string candidate;
            try { candidate = plain ? directory + Path.DirectorySeparatorChar + nativeName
                : direct ? Path.GetFullPath(nativeName,directory)
                : Path.GetFullPath(directory + Path.DirectorySeparatorChar + nativeName); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { continue; }
            try
            {
                //009D0E38..63 tests successful read-open for each candidate.
                // Nearly every name is a package member: a candidate that is not there is passed over without the
                // failed open (and its exception) that would reach the same result.
                // A relative name with directories of its own (the lazy loader's "..\\name.w3d" retry) is checked
                // against the listing of the directory it lands in, as a plain name is against its search directory.
                if (listLooseFiles && !direct)
                {
                    if (!listedPlain && Path.GetDirectoryName(candidate) is { Length: > 0 } landing && Path.GetFileName(candidate) is { } leaf &&
                        PlainName(leaf) && !Listing(landing).Contains(leaf)) continue;
                }
                string resolved = EnbNext.Installation.EnbPathCase.Resolve(candidate);
                if (!File.Exists(resolved)) continue;
                if (!read) { }
                else if (rent) bytes = ReadRented(resolved, out length);
                else { bytes = File.ReadAllBytes(resolved); length = bytes.Length; }
                loosePath = candidate;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        bytes = [];
        return false;
    }
}
