using System.Text;

namespace EnbNext.Assets;

/// <summary>
/// Read-only index over Earth &amp; Beyond's MIX1 archives. Load() preserves the
/// historical art-only scope; LoadRetailPackages() exposes current retail's complete
/// package namespace. The archive format carries explicit resource names, so no
/// filename hash database or extraction step is required.
/// </summary>
public sealed class EnbMixResourceCatalog
{
    private const uint Mix1Magic = 0x3158494D;
    private const int HeaderLength = 16;
    private const int DirectoryEntryLength = 12;
    private const int MaximumEntryCount = 1_000_000;

    // The index is a few flat tables, as retail's resource manager keeps it: every entry's name bytes in one blob,
    // its package and range in one struct array, and an open hash over the names (ASCII, compared case-insensitively
    // as OrdinalIgnoreCase does). Location records are made only for the entries asked for, once each.
    private struct Entry
    {
        public int NameStart;
        public int NameLength;
        public int Archive;
        public long DataOffset;
        public long DataLength;
        // The next entry of the same name in package order, or -1; the next entry in the same hash bucket, or -1.
        public int NextSameName;
        public int NextInBucket;
    }
    private readonly byte[] _names;
    private readonly Entry[] _entries;
    private readonly int[] _buckets;
    private readonly string[] _archives;
    private readonly int _resourceCount;
    private readonly EnbMixResourceLocation?[] _locations;
    // The locations of one name, by the entry index of its first (winning) package.
    private readonly EnbMixResourceLocation[]?[] _nameLists;

    private EnbMixResourceCatalog(byte[] names, Entry[] entries, int[] buckets, string[] archives, int resourceCount,
        int archiveCount, int discoveredArchiveCount)
    {
        _names = names; _entries = entries; _buckets = buckets; _archives = archives; _resourceCount = resourceCount;
        _locations = new EnbMixResourceLocation?[entries.Length];
        _nameLists = new EnbMixResourceLocation[]?[entries.Length];
        ArchiveCount = archiveCount;
        DiscoveredArchiveCount = discoveredArchiveCount;
    }

    /// <summary>Number of MIX1 archives in this catalog scope whose indexes were accepted.</summary>
    public int ArchiveCount { get; }

    /// <summary>Number of package files in this catalog scope discovered before parsing.</summary>
    public int DiscoveredArchiveCount { get; }

    private EnbMixResourceLocation[]? _sortedResources, _sortedAllResources;
    /// <summary>
    /// Effective resource set: for a name carried by several packages, the package
    /// enumerated first wins (retail 004026D5 registers packages in _findfirst/_findnext
    /// order and 004E5440 inserts a name only when absent), matching TryLocateResource.
    /// Made when first asked for (audits); lookups never need it.
    /// </summary>
    public IReadOnlyList<EnbMixResourceLocation> Resources => _sortedResources ??= SortedWinners();

    /// <summary>
    /// Every indexed package entry in this catalog scope, including names shadowed
    /// by another package. Corpus audits use this rather than the effective
    /// first-registered Resources view so a shadowed retail preload source cannot
    /// be hidden by the lookup winner.
    /// </summary>
    public IReadOnlyList<EnbMixResourceLocation> AllResources => _sortedAllResources ??= SortedAll();

    private EnbMixResourceLocation[] SortedWinners()
    {
        var winners = new List<EnbMixResourceLocation>(_resourceCount);
        for (int bucket = 0; bucket < _buckets.Length; bucket++)
            for (int entry = _buckets[bucket]; entry >= 0; entry = _entries[entry].NextInBucket)
                winners.Add(Location(entry));
        return winners.OrderBy(static resource => resource.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private EnbMixResourceLocation[] SortedAll()
    {
        var all = new EnbMixResourceLocation[_entries.Length];
        for (int entry = 0; entry < all.Length; entry++) all[entry] = Location(entry);
        return all.OrderBy(static resource => resource.ArchiveName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static resource => resource.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private EnbMixResourceLocation Location(int entry)
    {
        var made = Volatile.Read(ref _locations[entry]);
        if (made is not null) return made;
        ref readonly var e = ref _entries[entry];
        made = new EnbMixResourceLocation(Encoding.ASCII.GetString(_names, e.NameStart, e.NameLength), _archives[e.Archive],
            e.DataOffset, e.DataLength);
        return Interlocked.CompareExchange(ref _locations[entry], made, null) ?? made;
    }

    /// <summary>
    /// Current retail constructs its package search manager by enumerating *.MIX in
    /// Data/client/mixfiles, not only mixfile_art_*.mix. This broader catalog is
    /// kept separate from Load() so historical art-only audits retain their
    /// established census while exact resource-manager lookups can use retail scope.
    /// </summary>
    public static EnbMixResourceCatalog? LoadRetailPackages(string mixFilesDirectory)
        => LoadCore(mixFilesDirectory, static _ => true);

    private sealed class Builder
    {
        public byte[] Names = new byte[1 << 16];
        public int NameLength;
        public Entry[] Entries = new Entry[1024];
        public int Count;
        public readonly List<string> Archives = [];
        public void Add(ReadOnlySpan<byte> name, int archive, long offset, long length)
        {
            while (NameLength + name.Length > Names.Length) Array.Resize(ref Names, Names.Length * 2);
            if (Count == Entries.Length) Array.Resize(ref Entries, Entries.Length * 2);
            name.CopyTo(Names.AsSpan(NameLength));
            Entries[Count++] = new Entry { NameStart = NameLength, NameLength = name.Length, Archive = archive,
                DataOffset = offset, DataLength = length, NextSameName = -1, NextInBucket = -1 };
            NameLength += name.Length;
        }
    }

    private static EnbMixResourceCatalog? LoadCore(
        string mixFilesDirectory,
        Func<string, bool> includeArchive)
    {
        if (string.IsNullOrWhiteSpace(mixFilesDirectory) || !EnbNext.Installation.EnbPathCase.DirectoryExists(mixFilesDirectory))
            return null;

        ArgumentNullException.ThrowIfNull(includeArchive);

        string[] archivePaths;

        try
        {
            // Retail 004026D5 registers packages in the directory's own
            // _findfirst/_findnext order without sorting; EnumerateFiles
            // returns the same file-system order (NTFS name order on Linux too).
            var accepted = new List<string>();
            foreach (string path in EnbNext.Installation.EnbPathCase.EnumerateFiles(mixFilesDirectory, "*", SearchOption.TopDirectoryOnly))
                if (string.Equals(Path.GetExtension(path), ".mix", StringComparison.OrdinalIgnoreCase) && includeArchive(path))
                    accepted.Add(path);
            archivePaths = accepted.ToArray();
        }
        catch (Exception ex) when (ex is
            IOException or
            UnauthorizedAccessException or
            System.Security.SecurityException)
        {
            return null;
        }

        var builder = new Builder();
        int acceptedArchives = 0;
        foreach (string archivePath in archivePaths)
        {
            int before = builder.Count, namesBefore = builder.NameLength;
            try
            {
                ReadArchiveIndex(archivePath, builder.Archives.Count, builder);
                builder.Archives.Add(archivePath);
                acceptedArchives++;
            }
            catch (Exception ex) when (ex is
                IOException or
                UnauthorizedAccessException or
                InvalidDataException)
            {
                // Retail 009D7A60/009D7E20: a package that cannot be opened or has a
                // bad header registers no names; enumeration continues.
                builder.Count = before; builder.NameLength = namesBefore;
            }
        }

        if (builder.Count == 0)
            return null;

        // Chain every entry to its name: the first entry of a name (in package order) heads the bucket chain and is
        // the lookup winner (retail 004E5440 inserts a name only when absent); later ones follow it.
        var entries = builder.Entries.AsSpan(0, builder.Count).ToArray();
        var names = builder.Names.AsSpan(0, builder.NameLength).ToArray();
        var buckets = new int[(int)Math.Min(1 << 30, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(16, entries.Length)))];
        Array.Fill(buckets, -1);
        var lastOfName = new int[entries.Length];
        int winners = 0;
        for (int index = 0; index < entries.Length; index++)
        {
            ref var entry = ref entries[index];
            var name = names.AsSpan(entry.NameStart, entry.NameLength);
            int bucket = (int)(Hash(name) & (uint)(buckets.Length - 1));
            int found = -1;
            for (int other = buckets[bucket]; other >= 0; other = entries[other].NextInBucket)
                if (SameName(names, entries[other], name)) { found = other; break; }
            if (found < 0)
            {
                entry.NextInBucket = buckets[bucket]; buckets[bucket] = index; lastOfName[index] = index; winners++;
            }
            else
            {
                entries[lastOfName[found]].NextSameName = index; lastOfName[found] = index;
            }
        }
        return new EnbMixResourceCatalog(names, entries, buckets, builder.Archives.ToArray(), winners, acceptedArchives, archivePaths.Length);
    }

    // OrdinalIgnoreCase compares the invariant upper case of each character; names are ASCII.
    private static uint Hash(ReadOnlySpan<byte> name)
    {
        uint hash = 2166136261;
        foreach (byte b in name) hash = (hash ^ (uint)(b is >= (byte)'a' and <= (byte)'z' ? b - 32 : b)) * 16777619;
        return hash;
    }
    private static uint Hash(ReadOnlySpan<char> name)
    {
        uint hash = 2166136261;
        foreach (char c in name) hash = (hash ^ char.ToUpperInvariant(c)) * 16777619;
        return hash;
    }
    private static bool SameName(byte[] names, in Entry entry, ReadOnlySpan<byte> name)
    {
        if (entry.NameLength != name.Length) return false;
        var stored = names.AsSpan(entry.NameStart, entry.NameLength);
        for (int i = 0; i < name.Length; i++)
        {
            byte a = stored[i], b = name[i];
            if (a == b) continue;
            if ((a | 0x20) != (b | 0x20) || (a | 0x20) is < (byte)'a' or > (byte)'z') return false;
        }
        return true;
    }
    private bool SameName(in Entry entry, ReadOnlySpan<char> name)
    {
        if (entry.NameLength != name.Length) return false;
        var stored = _names.AsSpan(entry.NameStart, entry.NameLength);
        for (int i = 0; i < name.Length; i++)
        {
            byte a = stored[i];
            char upper = a is >= (byte)'a' and <= (byte)'z' ? (char)(a - 32) : (char)a;
            if (char.ToUpperInvariant(name[i]) != upper) return false;
        }
        return true;
    }

    // The winning entry of a name, or -1. Retail W3D references may keep a .tga name whose installed art is stored
    // under the same name with .dds: that is looked up second.
    private int Find(string logicalResourceName)
    {
        if (string.IsNullOrWhiteSpace(logicalResourceName)) return -1;
        var trimmed = logicalResourceName.AsSpan().Trim();
        int found = FindExact(trimmed);
        if (found >= 0) return found;
        // Path.GetExtension: the text after the last '.' that follows the last directory separator.
        int dot = trimmed.LastIndexOf('.');
        if (dot < 0 || trimmed[(dot + 1)..].IndexOfAny('/', '\\') >= 0 || !trimmed[dot..].Equals(".tga", StringComparison.OrdinalIgnoreCase))
            return -1;
        Span<char> dds = trimmed.Length <= 256 ? stackalloc char[trimmed.Length] : new char[trimmed.Length];
        trimmed.CopyTo(dds); ".dds".AsSpan().CopyTo(dds[dot..]);
        return FindExact(dds);
    }
    private int FindExact(ReadOnlySpan<char> name)
    {
        for (int entry = _buckets[(int)(Hash(name) & (uint)(_buckets.Length - 1))]; entry >= 0; entry = _entries[entry].NextInBucket)
            if (SameName(_entries[entry], name)) return entry;
        return -1;
    }

    public bool TryLocateResource(string logicalResourceName, out EnbMixResourceLocation location)
    {
        int entry = Find(logicalResourceName);
        if (entry < 0) { location = default!; return false; }
        location = Location(entry);
        return true;
    }

    // Each archive is opened once and read by position (thread-safe), as the game keeps its MIX files open.
    private static readonly Dictionary<string, Microsoft.Win32.SafeHandles.SafeFileHandle> s_archives = new(StringComparer.OrdinalIgnoreCase);
    private static Microsoft.Win32.SafeHandles.SafeFileHandle Archive(string archivePath)
    {
        lock (s_archives)
        {
            if (s_archives.TryGetValue(archivePath, out var open) && !open.IsClosed) return open;
            open = File.OpenHandle(EnbNext.Installation.EnbPathCase.Resolve(archivePath), FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            s_archives[archivePath] = open;
            return open;
        }
    }
    /// <summary>Reads <paramref name="into"/> from an archive kept open by path; false when the range is outside it.</summary>
    public static bool TryReadArchiveRange(string archivePath, long offset, Span<byte> into)
    {
        var archive = Archive(archivePath);
        if (offset < 0 || offset > RandomAccess.GetLength(archive) - into.Length) return false;
        return ReadExactly(archive, into, offset);
    }

    private static bool ValidRange(Microsoft.Win32.SafeHandles.SafeFileHandle archive, EnbMixResourceLocation location)
    {
        long length = RandomAccess.GetLength(archive);
        return location.DataOffset >= 0 && location.DataLength > 0 && location.DataOffset <= length - location.DataLength &&
            location.DataLength <= int.MaxValue;
    }
    private static bool ReadExactly(Microsoft.Win32.SafeHandles.SafeFileHandle archive, Span<byte> into, long offset)
    {
        int done = 0;
        while (done < into.Length)
        {
            int read = RandomAccess.Read(archive, into[done..], offset + done);
            if (read <= 0) return false;
            done += read;
        }
        return true;
    }

    public bool TryReadResource(EnbMixResourceLocation location, out byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(location);
        bytes = [];

        try
        {
            var archive = Archive(location.ArchivePath);
            if (!ValidRange(archive, location)) return false;
            var read = new byte[(int)location.DataLength];
            if (!ReadExactly(archive, read, location.DataOffset)) return false;
            bytes = read;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            bytes = [];
            return false;
        }
    }

    public bool TryReadResource(
        string logicalResourceName,
        out byte[] bytes,
        out EnbMixResourceLocation location)
    {
        bytes = [];
        location = default!;

        if (!TryLocateResource(logicalResourceName, out EnbMixResourceLocation resolved))
            return false;
        if (!TryReadResource(resolved, out bytes)) return false;
        location = resolved;
        return true;
    }

    private static void ReadArchiveIndex(string archivePath, int archive, Builder builder)
    {
        using var stream = new FileStream(
            EnbNext.Installation.EnbPathCase.Resolve(archivePath),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);

        if (stream.Length < HeaderLength || reader.ReadUInt32() != Mix1Magic)
            throw new InvalidDataException("The archive is not an Earth & Beyond MIX1 file.");

        uint directoryOffset = reader.ReadUInt32();
        uint filenameTableOffset = reader.ReadUInt32();
        _ = reader.ReadUInt32();

        if (directoryOffset > stream.Length - sizeof(uint) ||
            filenameTableOffset > stream.Length - sizeof(uint))
        {
            throw new InvalidDataException("The MIX1 index offsets are outside the archive.");
        }

        stream.Position = directoryOffset;
        uint entryCount = reader.ReadUInt32();

        if (entryCount > MaximumEntryCount ||
            (long)directoryOffset + sizeof(uint) + ((long)entryCount * DirectoryEntryLength) > stream.Length)
        {
            throw new InvalidDataException("The MIX1 directory count is invalid.");
        }

        var entries = new EnbMixDirectoryEntry[checked((int)entryCount)];
        for (int index = 0; index < entries.Length; index++)
        {
            _ = reader.ReadUInt32(); // Explicit names make the archive entry ID unnecessary here.
            uint dataOffset = reader.ReadUInt32();
            uint dataLength = reader.ReadUInt32();
            entries[index] = new EnbMixDirectoryEntry(dataOffset, dataLength);
        }

        stream.Position = filenameTableOffset;
        uint filenameCount = reader.ReadUInt32();
        if (filenameCount != entryCount)
            throw new InvalidDataException("The MIX1 filename table does not match its directory.");

        Span<byte> storedName = stackalloc byte[255];
        for (int index = 0; index < entries.Length; index++)
        {
            int storedLength = reader.ReadByte();
            if (storedLength == 0)
                throw new InvalidDataException("A MIX1 filename has zero length.");

            var stored = storedName[..storedLength];
            if (reader.Read(stored) != storedLength)
                throw new EndOfStreamException("The MIX1 filename table ended unexpectedly.");

            int nullIndex = stored.IndexOf((byte)0);
            var name = nullIndex >= 0 ? stored[..nullIndex] : stored;
            EnbMixDirectoryEntry entry = entries[index];

            if (name.Length == 0 ||
                entry.DataLength == 0 ||
                entry.DataOffset > stream.Length - entry.DataLength)
            {
                continue;
            }

            // Encoding.ASCII decodes a byte above 0x7F as '?': store the name as the decoded text reads.
            for (int i = 0; i < name.Length; i++) if (name[i] > 0x7F) name[i] = (byte)'?';
            builder.Add(name, archive, entry.DataOffset, entry.DataLength);
        }
    }

    private readonly record struct EnbMixDirectoryEntry(long DataOffset, long DataLength);
}

public sealed record EnbMixResourceLocation(
    string Name,
    string ArchivePath,
    long DataOffset,
    long DataLength)
{
    public string ArchiveName => Path.GetFileName(ArchivePath);
}
