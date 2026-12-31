using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO.Enumeration;

namespace EnbNext.Installation;

/// <summary>Retail data was authored for Windows, where file names are not
/// case-sensitive, and retail itself names the same files in different cases
/// (for example "Data" on disk and "../data/client" in its search list). On a
/// case-sensitive file system this resolves each path component to the entry
/// that actually exists. On Windows it returns the path unchanged.</summary>
public static class EnbPathCase
{
    private static readonly bool Sensitive = !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS();
    // The names in a folder, good for as long as the folder is not written again. Retail asks for many files that are nowhere (each search list, before the packages).
    private static readonly ConcurrentDictionary<string, (DateTime Written, string[] Names)> Listings = new(StringComparer.Ordinal);
    // Paths already walked to an existing entry, by the path asked for: asked again, the entry is only checked.
    private static readonly ConcurrentDictionary<string, string> Resolved = new(StringComparer.Ordinal);

    [return: NotNullIfNotNull(nameof(path))]
    public static string? Resolve(string? path)
    {
        if (!Sensitive || string.IsNullOrEmpty(path)) return path;
        try
        {
            if (File.Exists(path) || Directory.Exists(path)) return path;
            if (Resolved.TryGetValue(path, out string? known))
            {
                if (Exists(known)) return known;
                Resolved.TryRemove(path, out _);
            }
            string full = Path.GetFullPath(path);
            string root = Path.GetPathRoot(full) ?? "/";
            string current = root;
            // Each component in turn, read in place from the full path.
            ReadOnlySpan<char> rest = full.AsSpan(root.Length);
            while (!rest.IsEmpty)
            {
                int separator = rest.IndexOf(Path.DirectorySeparatorChar);
                ReadOnlySpan<char> part = separator < 0 ? rest : rest[..separator];
                rest = separator < 0 ? default : rest[(separator + 1)..];
                if (part.IsEmpty) continue;
                string exact = Path.Join(current.AsSpan(), part);
                if (Exists(exact)) { current = exact; continue; }
                string name = part.ToString();
                string? match = Match(current, name);
                if (match is null)
                    return rest.TrimEnd(Path.DirectorySeparatorChar).IsEmpty ? exact : Path.Join(exact.AsSpan(), rest.TrimEnd(Path.DirectorySeparatorChar));
                current = Path.Combine(current, match);
            }
            Resolved[path] = current;
            return current;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return path;
        }
    }

    /// <summary>File.Exists through <see cref="Resolve"/>.</summary>
    public static bool FileExists([NotNullWhen(true)] string? path) => File.Exists(Resolve(path));

    /// <summary>Directory.Exists through <see cref="Resolve"/>.</summary>
    public static bool DirectoryExists([NotNullWhen(true)] string? path) => Directory.Exists(Resolve(path));

    /// <summary>Directory.EnumerateFiles through <see cref="Resolve"/>. Retail
    /// relies on Windows listing order (NTFS: case-insensitive name order) where
    /// the first match wins, such as package registration. On a case-sensitive
    /// file system the pattern matches case-insensitively and the entries are
    /// returned in that same order.</summary>
    public static IEnumerable<string> EnumerateFiles(string directory,string pattern="*",SearchOption option=SearchOption.TopDirectoryOnly)
    {
        if(!Sensitive)return Directory.EnumerateFiles(directory,pattern,option);
        return Ordered(Directory.EnumerateFiles(Resolve(directory),pattern,Options(option)));
    }

    /// <summary>Directory.EnumerateDirectories with the same rules as <see cref="EnumerateFiles"/>.</summary>
    public static IEnumerable<string> EnumerateDirectories(string directory,string pattern="*",SearchOption option=SearchOption.TopDirectoryOnly)
    {
        if(!Sensitive)return Directory.EnumerateDirectories(directory,pattern,option);
        return Ordered(Directory.EnumerateDirectories(Resolve(directory),pattern,Options(option)));
    }

    private static EnumerationOptions Options(SearchOption option)=>option==SearchOption.AllDirectories?Recursive:TopOnly;
    private static readonly EnumerationOptions TopOnly=new(){MatchCasing=MatchCasing.CaseInsensitive,IgnoreInaccessible=false,AttributesToSkip=0};
    private static readonly EnumerationOptions Recursive=new(){MatchCasing=MatchCasing.CaseInsensitive,RecurseSubdirectories=true,IgnoreInaccessible=false,AttributesToSkip=0};
    // What Directory.EnumerateFileSystemEntries lists, read as names only.
    private static readonly EnumerationOptions PlainListing=new(){IgnoreInaccessible=false,AttributesToSkip=0};

    /// <summary>The names of the files in a directory that match a pattern (case-insensitively), without their
    /// paths; on a case-sensitive file system in Windows listing order.</summary>
    public static string[] FileNames(string directory,string pattern="*")
    {
        var files=new FileSystemEnumerable<string>(Resolve(directory),static (ref FileSystemEntry entry)=>entry.FileName.ToString(),PlainListing)
        {
            ShouldIncludePredicate=(ref FileSystemEntry entry)=>!entry.IsDirectory
                &&(pattern=="*"||FileSystemName.MatchesSimpleExpression(pattern,entry.FileName,ignoreCase:true)),
        };
        string[] names=[..files];
        if(Sensitive)Array.Sort(names,StringComparer.OrdinalIgnoreCase);
        return names;
    }

    private static string[] Ordered(IEnumerable<string> entries)
    {
        string[] result=entries.ToArray();
        Array.Sort(result,StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static string? Match(string directory, string name)
    {
        if (!Directory.Exists(directory)) return null;
        DateTime written = Directory.GetLastWriteTimeUtc(directory);
        if (!Listings.TryGetValue(directory, out var listing) || listing.Written != written)
        {
            listing = (written, List(directory));
            // One that was written just now may be written once more within the same tick of the disk's clock.
            if (DateTime.UtcNow - written > TimeSpan.FromSeconds(2)) Listings[directory] = listing;
        }
        foreach (string entry in listing.Names)
            if (string.Equals(entry, name, StringComparison.OrdinalIgnoreCase)) return entry;
        return null;
    }

    private static string[] List(string directory) =>
        [.. new FileSystemEnumerable<string>(directory, static (ref FileSystemEntry entry) => entry.FileName.ToString(), PlainListing)];
}
