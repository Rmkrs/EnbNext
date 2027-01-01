using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnbNext.Installation;

namespace EnbNext.Setup;

/// <summary>Where the libraries come from that the program loads while it runs. A downloaded program lies among other downloads, so nothing is ever loaded from its own folder: what belongs to Windows comes from Windows' folder, and the two that Avalonia draws with lie packed in
/// the program, are written to a folder of the player's own, and are loaded only when their sum is the one the program was built with.</summary>
internal static unsafe partial class SetupLibraries
{
    private const uint FromSystem = 0x800;
    private static readonly Dictionary<string, nint> s_ours = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folder for them; each in one of its own that has its sum as the name.</summary>
    public static string UsualFolder => EnbOwnPlaces.Of("setup");

    /// <summary>The program can take itself away only as a copy in the temporary folder. What that one writes lies beside it, as the usual folder is to be emptied.</summary>
    public static string FolderFor(string? program) => Path.GetDirectoryName(program) is { } own && own.Equals(Path.Combine(Path.GetTempPath(), "EnbNext-Setup"), StringComparison.OrdinalIgnoreCase) ? own : UsualFolder;

    /// <summary>The first thing the program does.</summary>
    public static void Guard()
    {
        // .NET looks for what its own code and that of Avalonia ask of Windows in the folder of the program first. That folder is Windows' own from here on; where the program lies is Environment.ProcessPath.
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Environment.SystemDirectory + Path.DirectorySeparatorChar);
        // And for every library that anybody else in this process asks for by its name alone.
        if (SetDefaultDllDirectories(FromSystem) == 0) throw new InvalidOperationException("Windows does not take the folder for libraries.");
    }

    /// <summary>Before anything of Avalonia is touched.</summary>
    public static void Prepare(string folder)
    {
        var program = typeof(SetupLibraries).Assembly;
        foreach (string packed in program.GetManifestResourceNames())
        {
            // name.dll.<sum>.br
            if (!packed.EndsWith(".br", StringComparison.Ordinal)) continue;
            string sum = packed[^67..^3], name = packed[..^68];
            using var from = program.GetManifestResourceStream(packed)!;
            s_ours.Add(Path.GetFileNameWithoutExtension(name), Load(from, name, sum, folder));
        }

        foreach (var user in (Assembly[])[typeof(SkiaSharp.SKObject).Assembly, typeof(HarfBuzzSharp.Blob).Assembly]) NativeLibrary.SetDllImportResolver(user, Find);
    }

    private static nint Find(string name, Assembly by, DllImportSearchPath? path) => s_ours.GetValueOrDefault(Path.GetFileNameWithoutExtension(name));

    /// <summary>Written down when it is not there or not as it was built; then it is held so that nobody can change it, looked at, and loaded.</summary>
    internal static nint Load(Stream packed, string name, string sum, string folder)
    {
        string own = Path.Combine(folder, sum[..16]), file = Path.Combine(own, name);
        Directory.CreateDirectory(own);
        for (int turn = 0; ; turn++)
        {
            try
            {
                using var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (Convert.ToHexStringLower(SHA256.HashData(held)) == sum)
                {
                    fixed (char* p = file)
                    {
                        nint library = LoadLibraryExW(p, 0, FromSystem);
                        return library != 0 ? library : throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError(), $"{name}: {Marshal.GetLastPInvokeError()}");
                    }
                }
            }
            catch (FileNotFoundException) { }

            if (turn == 2) throw new InvalidDataException(name + " is not as it was built.");
            string written = file + "." + Environment.ProcessId;
            try
            {
                packed.Position = 0;
                using (var unpacked = new BrotliStream(packed, CompressionMode.Decompress, true))
                using (var to = new FileStream(written, FileMode.Create, FileAccess.Write, FileShare.None)) unpacked.CopyTo(to);
                File.Move(written, file, true);
            }
            catch (Exception fault) when (fault is IOException or UnauthorizedAccessException && File.Exists(file)) { } // another one of this program holds it: then it is right, or the next turn says no
            finally { File.Delete(written); }
        }
    }

    /// <summary>In a box of Windows' own, for what goes wrong before there is a window.</summary>
    public static void Say(string title, string text)
    {
        const uint Fault = 0x10;
        fixed (char* t = title, x = text) _ = MessageBoxW(0, x, t, Fault);
    }

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int MessageBoxW(nint owner, char* text, char* title, uint kind);

    [LibraryImport("kernel32", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SetDefaultDllDirectories(uint from);

    [LibraryImport("kernel32", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LoadLibraryExW(char* file, nint none, uint from);
}
