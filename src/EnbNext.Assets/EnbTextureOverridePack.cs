using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace EnbNext.Assets;

/// <summary>An optional, session-stable source pair ahead of installed texture files.</summary>
public sealed class EnbTextureOverridePack
{
    private sealed record Entry(byte[] Tga, byte[] Dds, string TgaPath, string DdsPath,
        EnbCurrentRetailTextureThumbnail Thumbnail);
    // A pair: its pictures, which stay in memory, or only its two files, when their heads are right.
    private sealed record Pair(Lazy<Entry?> Pictures, Lazy<(string Tga, string Dds)?> Files);
    private readonly KeyValuePair<string, Pair>[] entries = [];
    private readonly ConcurrentQueue<string> diagnostics = new();
    public string DirectoryPath { get; }
    public IReadOnlyList<string> Diagnostics => diagnostics.ToArray();
    public static string DefaultDirectory => EnbNext.Installation.EnbOwnPlaces.Of("TextureOverrides");
    public static string? ConfiguredDirectory
    {
        get
        {
            string? value = Environment.GetEnvironmentVariable("ENBNEXT_TEXTURE_OVERRIDES");
            return string.Equals(value, "off", StringComparison.OrdinalIgnoreCase) ? null
                : string.IsNullOrWhiteSpace(value) ? DefaultDirectory : value;
        }
    }

    public EnbTextureOverridePack(string directory)
    {
        DirectoryPath = Path.GetFullPath(directory);
        if (!EnbNext.Installation.EnbPathCase.DirectoryExists(DirectoryPath)) return;
        try
        {
            var index = new List<KeyValuePair<string, Pair>>();
            var files = EnbNext.Installation.EnbPathCase.EnumerateFiles(DirectoryPath).Where(p =>
                Path.GetExtension(p).Equals(".tga", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(p).Equals(".dds", StringComparison.OrdinalIgnoreCase));
            foreach (var group in files.GroupBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase))
            {
                var tga = group.Where(p => Path.GetExtension(p).Equals(".tga", StringComparison.OrdinalIgnoreCase)).ToArray();
                var dds = group.Where(p => Path.GetExtension(p).Equals(".dds", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (tga.Length != 1 || dds.Length != 1)
                { diagnostics.Enqueue($"Ignored texture override '{group.Key}': exactly one TGA/DDS pair is required."); continue; }
                string key = group.Key!;
                index.Add(new(key, new(new(() => Load(key, tga[0], dds[0]), true), new(() => Check(key, tga[0], dds[0]), true))));
            }
            entries = index.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { diagnostics.Enqueue($"Texture override folder unavailable: {ex.Message}"); }
    }

    /// <summary>The names of the packs in the folder that holds them: "" for none, null for the files beside the folders, and the folders.</summary>
    public static string?[] NamesIn(string? root)
    {
        var names = new List<string?> { "" };
        if (root is null || !EnbNext.Installation.EnbPathCase.DirectoryExists(root)) return names.ToArray();
        try
        {
            if (EnbNext.Installation.EnbPathCase.EnumerateFiles(root).Any(IsDds)) names.Add(null);
            names.AddRange(EnbNext.Installation.EnbPathCase.EnumerateDirectories(root).Where(p => !IsLink(p)).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return names.ToArray();
    }

    /// <summary>The folder of a pack of <see cref="NamesIn"/>. Null when it is not there, or "" was asked; the name is "" then.</summary>
    public static string? FolderOf(string? root, ref string? name)
    {
        if (name is { Length: > 0 } && (name is "." or ".." || name.IndexOfAny(['/', '\\', ':']) >= 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new ArgumentException("Expected a texture pack folder name.", nameof(name));
        string? path = root is null || name == "" ? null : name is null ? root : Path.Combine(root, name);
        try
        {
            if (path is not null && (!EnbNext.Installation.EnbPathCase.DirectoryExists(path) || IsLink(path) || name is null && !EnbNext.Installation.EnbPathCase.EnumerateFiles(path).Any(IsDds))) path = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { path = null; }
        if (path is null) name = "";
        return path;
    }

    private static bool IsDds(string path) => Path.GetExtension(path).Equals(".dds", StringComparison.OrdinalIgnoreCase);
    private static bool IsLink(string path) => (File.GetAttributes(EnbNext.Installation.EnbPathCase.Resolve(path)) & FileAttributes.ReparsePoint) != 0;

    /// <summary>The path of the pack's file of that name, .tga or .dds, or null. The two files of a pair were compared by their heads and lengths; their pictures are not read, and nothing stays in memory.</summary>
    public string? Locate(string name)
    {
        int at = IndexOf(name);
        if (at < 0 || entries[at].Value.Files.Value is not { } files) return null;
        return IsCompressed(name) ? files.Dds : files.Tga;
    }

    /// <summary>For the log: a pair whose picture could not be read after all.</summary>
    public void Refuse(string name) => diagnostics.Enqueue($"Ignored texture override '{name}': its picture cannot be read.");

    private static bool IsCompressed(string name)
    {
        int end = name.IndexOf('\0');
        return name.AsSpan(0, end >= 0 ? end : name.Length).EndsWith(".dds", StringComparison.OrdinalIgnoreCase);
    }

    private (string, string)? Check(string name, string tgaPath, string ddsPath)
    {
        try
        {
            tgaPath = EnbNext.Installation.EnbPathCase.Resolve(tgaPath);
            ddsPath = EnbNext.Installation.EnbPathCase.Resolve(ddsPath);
            Span<byte> tga = stackalloc byte[18], dds = stackalloc byte[128];
            long tgaLength = Head(tgaPath, tga), ddsLength = Head(ddsPath, dds);
            static int Word(ReadOnlySpan<byte> at) => BinaryPrimitives.ReadUInt16LittleEndian(at);
            static uint Double(ReadOnlySpan<byte> at) => BinaryPrimitives.ReadUInt32LittleEndian(at);
            uint width = Double(dds[16..]), height = Double(dds[12..]), kind = Double(dds[84..]);
            long plain = tga[2] is 1 or 2 or 3 ? (long)Word(tga[12..]) * Word(tga[14..]) * ((tga[16] + 7) / 8) : tga[2] is 9 or 10 or 11 ? 1 : long.MaxValue / 2;
            long palette = tga[1] == 0 ? 0 : Word(tga[5..]) * ((tga[7] + 7) / 8);
            // DXT1, DXT3 and DXT5, as Load has it.
            if (width is 0 or > 0xFFFF || height is 0 or > 0xFFFF || width != Word(tga[12..]) || height != Word(tga[14..]) || tgaLength < 18 + tga[0] + palette + plain ||
                Double(dds) != 0x20534444 || Double(dds[4..]) != 124 || kind is not (0x31545844 or 0x33545844 or 0x35545844) ||
                ddsLength < 128 + (long)((width + 3) / 4) * ((height + 3) / 4) * (kind == 0x31545844 ? 8 : 16))
                throw new InvalidDataException("Pair must be whole, of the same dimensions, with legacy DXT1, DXT3 or DXT5 DDS storage.");
            return (tgaPath, ddsPath);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { diagnostics.Enqueue($"Ignored texture override '{name}': {ex.Message}"); return null; }
    }

    private static long Head(string path, Span<byte> into)
    {
        using var file = File.OpenRead(path);
        file.ReadExactly(into);
        return file.Length;
    }

    private Entry? Find(string name) => IndexOf(name) is >= 0 and var at ? entries[at].Value.Pictures.Value : null;

    // The pair of a texture's name, whatever the case and whichever of the two endings; -1.
    private int IndexOf(string name)
    {
        int terminator = name.IndexOf('\0');
        var all = terminator >= 0 ? name.AsSpan(0, terminator) : name;
        // Logical texture names are flat; never interpret a name as a filesystem path.
        if (all.IndexOfAny('/', '\\', ':') >= 0 ||
            !(all.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) || all.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))) return -1;
        var key=all[..^4];
        int low=0, high=entries.Length-1;
        while(low<=high)
        {
            int mid=low+(high-low)/2;
            int order=MemoryExtensions.CompareTo(entries[mid].Key.AsSpan(),key,StringComparison.OrdinalIgnoreCase);
            if(order==0)return mid;
            if(order<0)low=mid+1;else high=mid-1;
        }
        return -1;
    }
    public EnbCurrentRetailTextureThumbnail? ResolveThumbnail(string name) => Find(name)?.Thumbnail;
    public bool TryRead(string name, bool compressed, out byte[] bytes, out EnbMixResourceLocation location)
    {
        var entry = Find(name); bytes = []; location = null!;
        if (entry is null) return false;
        bytes = compressed ? entry.Dds : entry.Tga;
        string path = compressed ? entry.DdsPath : entry.TgaPath;
        location = new(Path.GetFileName(path), path, 0, bytes.Length);
        return true;
    }
    private Entry? Load(string name, string tgaPath, string ddsPath)
    {
        try
        {
            // Bound optional input before allocating or invoking the existing decoders.
            if (new FileInfo(EnbNext.Installation.EnbPathCase.Resolve(tgaPath)).Length > 128 * 1024 * 1024 || new FileInfo(EnbNext.Installation.EnbPathCase.Resolve(ddsPath)).Length > 128 * 1024 * 1024)
                throw new InvalidDataException("File exceeds the supported texture size.");
            byte[] tga = File.ReadAllBytes(EnbNext.Installation.EnbPathCase.Resolve(tgaPath)), dds = File.ReadAllBytes(EnbNext.Installation.EnbPathCase.Resolve(ddsPath));
            if (!EnbRetailTextureDecoder.TryDecode(tga, name + ".tga", out var a) ||
                !EnbRetailTextureDecoder.TryDecode(dds, name + ".dds", out var b) ||
                a.Width != b.Width || a.Height != b.Height ||
                !EnbCurrentRetailDdsSourceState.TryRead(dds, 0, out var source) || source!.Format is not (20 or 22 or 24))
                throw new InvalidDataException("Pair must have matching dimensions and legacy DXT1, DXT3 or DXT5 DDS storage.");
            var thumbnail = EnbCurrentRetailTextureThumbnailGenerator.Create(name + ".tga",
                n => new EnbCurrentRetailThumbnailSource(n.EndsWith("dds", StringComparison.OrdinalIgnoreCase) ? dds : tga, 0));
            if (thumbnail is null || thumbnail.Width != a.Width || thumbnail.Height != a.Height)
                throw new InvalidDataException("Replacement creation metadata is invalid.");
            return new(tga, dds, tgaPath, ddsPath, thumbnail);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or OverflowException)
        { diagnostics.Enqueue($"Ignored texture override '{name}': {ex.Message}"); return null; }
    }
}
