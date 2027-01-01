using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using EnbNext.App;
using EnbNext.Installation;
using Microsoft.Win32;

namespace EnbNext.Setup;

/// <summary>What the installer takes from the PC and from the world. The tests have places of their own for all of it, so that none of them touches the player's files, his registry or his desktop, or asks a real server.</summary>
internal sealed class SetupPlaces
{
    /// <summary>The player's local files (%LOCALAPPDATA%).</summary>
    public required string Local { get; init; }
    public required string Desktop { get; init; }
    public required string StartMenu { get; init; }
    public required string DefaultGame { get; init; }
    /// <summary>Folders where a game can be, the best first.</summary>
    public required Func<IEnumerable<string>> Games { get; init; }
    /// <summary>The folder of Net-7's launcher, when it is there.</summary>
    public required Func<string?> Launcher { get; init; }
    /// <summary>Another place where the original client has written the files of a game that lies where it may not write.</summary>
    public required Func<string, string?> Shadow { get; init; }
    /// <summary>The entry in Windows' list of apps; null: it goes.</summary>
    public required Action<IReadOnlyDictionary<string, object>?> Entry { get; init; }
    /// <summary>A shortcut: its file, the program, and what it says.</summary>
    public required Action<string, string, string> Shortcut { get; init; }
    public required Func<HttpMessageHandler> Handler { get; init; }
    public required Func<Net7SiteAccounts> Site { get; init; }
    public required Uri[] Updates { get; init; }
    public required Uri DemoAddress { get; init; }
    public required Uri Release { get; init; }
    public required DemoPackage Demo { get; init; }
    public required Func<bool> HasNetwork { get; init; }
    /// <summary>A program runs out of that folder.</summary>
    public required Func<string, bool> Runs { get; init; }
    /// <summary>Starts a program; what comes of it is asked of the answer.</summary>
    public required Func<string, INextStart> Start { get; init; }
    /// <summary>So long a window of EnbNext is waited for, and so often it is looked for.</summary>
    public TimeSpan StartsWithin { get; init; } = TimeSpan.FromMinutes(2);
    public TimeSpan LooksEach { get; init; } = TimeSpan.FromMilliseconds(100);
    /// <summary>That file, which is there, may be written. It is only asked.</summary>
    public Func<string, bool> MayWrite { get; init; } = CanWrite;
    /// <summary>The first piece of a client.exe that is not as EnbNext needs it; null: it fits.</summary>
    public Func<string, string?> Missing { get; init; } = EnbNext.RetailRender.EnbClientPieces.Missing;
    /// <summary>A saved password is forgotten, by its key.</summary>
    public required Action<string> Forget { get; init; }
    /// <summary>This program itself, for the entry; null: there is none.</summary>
    public string? Program { get; init; }
    /// <summary>A package of EnbNext on this PC in place of the one on the net.</summary>
    public string? Package { get; init; }
    /// <summary>How long an answer may take to begin, and between two pieces of one.</summary>
    public TimeSpan Answer { get; init; } = TimeSpan.FromSeconds(30);
    public Func<string, string> DriveOf { get; init; } = static path => Path.GetPathRoot(Path.GetFullPath(path))!;
    /// <summary>The bytes that are free for the player on that drive.</summary>
    public Func<string, long> FreeOn { get; init; } = static drive => new DriveInfo(drive).AvailableFreeSpace;
    public TimeSpan Again { get; init; } = TimeSpan.FromSeconds(2);

    public string Own => Path.Combine(Local, "EnbNext");
    /// <summary>The log, what is downloaded, and this program for the entry.</summary>
    public string Setup => Path.Combine(Own, "setup");
    /// <summary>It is there when the player has said that the game account is known. It goes with EnbNext, as all in that folder.</summary>
    public string Skips => Path.Combine(Setup, "account-known");
    public string Next => Path.Combine(Local, "Programs", "EnbNext");
    /// <summary>In place of the launcher's folder, where there is none: its list, its version and its two files of data.</summary>
    public string Net7 => Path.Combine(Own, "Net-7");
    public string Settings => Path.Combine(Own, "install.json");
    public string Preferences => Path.Combine(Own, "startup.json");
    public string Accounts => Path.Combine(Own, "accounts.json");

    private const string EntryKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\EnbNext";

    /// <summary>Those of this PC.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static SetupPlaces Real(string? package = null)
    {
        static string Of(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        string system = Path.GetPathRoot(Environment.SystemDirectory)!;
        return new()
        {
            Local = EnbOwnPlaces.Local,
            Desktop = Of(Environment.SpecialFolder.DesktopDirectory),
            StartMenu = Of(Environment.SpecialFolder.Programs),
            DefaultGame = Path.Combine(system, "Games", "Earth & Beyond"),
            Games = () => [.. EnbInstallDiscovery.DetectRetailRoots(), Path.Combine(Of(Environment.SpecialFolder.ProgramFilesX86), "EA GAMES", "Earth & Beyond"), Path.Combine(Of(Environment.SpecialFolder.ProgramFiles), "EA GAMES", "Earth & Beyond")],
            Launcher = static () => EnbInstallDiscovery.FindLauncher(new EnbInstallSettings()),
            Shadow = static folder => Path.IsPathRooted(folder) ? Path.Combine(EnbOwnPlaces.Local, "VirtualStore", Path.GetRelativePath(Path.GetPathRoot(folder)!, folder)) : null,
            Entry = static values =>
            {
                if (values is null)
                {
                    Registry.CurrentUser.DeleteSubKeyTree(EntryKey, false);
                    return;
                }

                using var key = Registry.CurrentUser.CreateSubKey(EntryKey);
                foreach (var (name, value) in values) key.SetValue(name, value);
            },
            Shortcut = ShellLink.Write,
            Handler = static () => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10), UseCookies = false, AutomaticDecompression = DecompressionMethods.None },
            Site = static () => new Net7SiteAccounts(),
            Updates = EnbUpdateServer.Addresses,
            DemoAddress = DemoPackage.Address,
            Release = new("https://api.github.com/repos/Rmkrs/EnbNext/releases/latest"),
            Demo = DemoPackage.Known,
            HasNetwork = NetworkInterface.GetIsNetworkAvailable,
            Runs = RunsIn,
            Start = static program => new NextStart(new ProcessStartInfo(program) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program)! }),
            Forget = static key => new AccountSecretStore().DeleteAsync(key).GetAwaiter().GetResult(),
            Program = Environment.ProcessPath,
            Package = package,
        };
    }

    // One that is in use could be written otherwise.
    private static bool CanWrite(string file)
    {
        try
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) return true;
        }
        catch (UnauthorizedAccessException) { return (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0; }
        catch (IOException) { return true; }
    }

    private static bool RunsIn(string folder)
    {
        string below = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        bool runs = false;
        foreach (var process in Process.GetProcesses())
            using (process)
                try { runs |= process.MainModule?.FileName.StartsWith(below, StringComparison.OrdinalIgnoreCase) == true; }
                catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { } // one of Windows', or it has just ended
        return runs;
    }
}

/// <summary>A shortcut of Windows (IShellLinkW, IPersistFile), called by the places of their methods.</summary>
internal static unsafe partial class ShellLink
{
    public static void Write(string file, string program, string says)
    {
        int began = CoInitializeEx(null, 2);
        void*** link = null, keep = null;
        try
        {
            Guid kind = new("00021401-0000-0000-C000-000000000046"), face = new("000214F9-0000-0000-C000-000000000046"), persist = new("0000010B-0000-0000-C000-000000000046");
            Check(CoCreateInstance(&kind, null, 1, &face, &link));
            fixed (char* path = program, folder = Path.GetDirectoryName(program), text = says)
            {
                Check(((delegate* unmanaged<void*, char*, int>)(*link)[20])(link, path));
                Check(((delegate* unmanaged<void*, char*, int>)(*link)[9])(link, folder));
                Check(((delegate* unmanaged<void*, char*, int>)(*link)[7])(link, text));
                Check(((delegate* unmanaged<void*, char*, int, int>)(*link)[17])(link, path, 0));
            }

            Check(((delegate* unmanaged<void*, Guid*, void*, int>)(*link)[0])(link, &persist, &keep));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            fixed (char* to = file) Check(((delegate* unmanaged<void*, char*, int, int>)(*keep)[6])(keep, to, 1));
        }
        finally
        {
            if (keep != null) ((delegate* unmanaged<void*, uint>)(*keep)[2])(keep);
            if (link != null) ((delegate* unmanaged<void*, uint>)(*link)[2])(link);
            if (began >= 0) CoUninitialize();
        }
    }

    private static void Check(int answer)
    {
        if (answer < 0) throw new IOException($"The shortcut could not be made (0x{answer:X8}).");
    }

    [System.Runtime.InteropServices.LibraryImport("ole32.dll")] private static partial int CoInitializeEx(void* reserved, uint how);
    [System.Runtime.InteropServices.LibraryImport("ole32.dll")] private static partial void CoUninitialize();
    [System.Runtime.InteropServices.LibraryImport("ole32.dll")] private static partial int CoCreateInstance(Guid* kind, void* outer, uint context, Guid* face, void* made);
}
