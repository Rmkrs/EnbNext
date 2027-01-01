using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;
using EnbNext.Installation;
using Microsoft.Win32.SafeHandles;

namespace EnbNext.Net7.Tests;

/// <summary>No test writes into the player's Earth &amp; Beyond folder, whatever it does and whatever is broken in it on purpose: a test process does not know that folder. Before its first test it gets a copy, and the
/// locator finds that alone (<see cref="EnbInstallSettings.OfThisProcess"/>). What the game reads only (Data without output) is copied once for all, read-only, below the temporary folder; what a client writes into (release and
/// Data\client\output) is a copy of this process's own, made when it starts and deleted when it ends. What a killed process left goes with the next start. The places have few names, used again and again, for what
/// a client keeps on the disk by the path of the game (the light of a planet) is found again that way; of a place that nobody has only its empty folders stay. Who plays here is not in the copy: the login screen
/// shows <see cref="Player"/>, whoever is in login.ini, and what the player or the game wrote about him is left out (<see cref="IsOfTheProgram"/>). Nor is anything of what he has chosen: the keys, the options and the
/// cameras are those the game has for a new player.</summary>
public static class EnbTestInstallation
{
    private static readonly object s_gate = new();
    private static bool s_used;
    private static FileStream? s_mine; // as long as the process lives

    /// <summary>Set on the computers where every test has to run (ENBNEXT_GAME_NEEDED=1, by our own scripts): there a game that is not found makes the run red, and nothing is skipped for it. With 0 there is none for this process, though it be installed: a run as at GitHub.</summary>
    public static bool Needed { get; } = Environment.GetEnvironmentVariable("ENBNEXT_GAME_NEEDED") == "1";
    /// <summary>Why a test that needs the game is skipped; null: the game is there, or it has to be.</summary>
    public static string? Without => Real is null && !Needed ? EnbNoGameException.Reason : null;
    /// <summary>What whoever looks for the installed game gets thrown in this process; null: nothing.</summary>
    internal static Func<Exception>? NoGame { get => EnbInstallSettings.NoGame; set => EnbInstallSettings.NoGame = value; }
    /// <summary>The player's own folder, to look at; null: the game is not installed.</summary>
    public static string? Real { get; private set; }
    /// <summary>The one of this process.</summary>
    public static string? Root { get; private set; }

    /// <summary>What a client works out of the game once and keeps (the thumbnails), for the clients of the tests: beside the copy that it is made of, and there again for the next process with this place.</summary>
    public static string? Kept => Root is null ? null : Path.Combine(Root, "kept");

    /// <summary>Who logged in last, for every test: the login screen, and so a picture of it, shows this name and never the player's.</summary>
    public const string Player = "somebody";

    /// <summary>Called when the assembly of the tests is loaded.</summary>
    public static void Use()
    {
        lock (s_gate)
        {
            if (s_used) return;
            s_used = true;
            bool none = Environment.GetEnvironmentVariable("ENBNEXT_GAME_NEEDED") == "0";
            var installed = none ? null : EnbInstalledAssetLocator.TryLocate();
            // The player's file, for the last time: from here on nothing of his is asked for (EnbTestOwnPlaces).
            EnbInstallSettings.OfThisProcess = none ? new() : EnbInstallSettings.Load();
            EnbTestOwnPlaces.Refuse();
            if (installed is null)
            {
                if (!Needed) NoGame = static () => new EnbNoGameException();
                return;
            }

            Real = Path.GetFullPath(installed.RootDirectory);
            string below = Path.Combine(Path.GetTempPath(), "enbnext-tests");
            Root = Make(Real, below, out s_mine);
            string root = Root;
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Leave(root, s_mine);
            EnbInstallSettings.OfThisProcess = EnbInstallSettings.OfThisProcess with { EarthAndBeyondFolder = Root };
        }
    }

    /// <summary>A folder of the game for one process: the shared copy with folders of its own for what is written. <paramref name="mine"/> holds the place until it is closed.</summary>
    internal static string Make(string real, string below, out FileStream mine)
    {
        Directory.CreateDirectory(below);
        // One process copies and sweeps, the others wait for it.
        using var turn = Turn(Path.Combine(below, "copying"));
        string shared = Patiently(() => Share(real, below));
        Sweep(below, shared);
        for (int slot = 0; ; slot++)
        {
            if (slot == 100) throw new IOException("Every place for a test process below " + below + " is taken.");
            string root = shared + "-" + slot;
            Directory.CreateDirectory(root);
            try { mine = new FileStream(Path.Combine(root, "taken"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { continue; }
            string client = Path.Combine(root, "Data", "client");
            Directory.CreateDirectory(client);
            foreach (string folder in Directory.GetDirectories(Path.Combine(shared, "Data"))) if (!Is(folder, "client")) Link(Path.Combine(root, "Data", Path.GetFileName(folder)), folder);
            foreach (string folder in Directory.GetDirectories(Path.Combine(shared, "Data", "client"))) Link(Path.Combine(client, Path.GetFileName(folder)), folder);
            Own(real, root);
            return root;
        }
    }

    /// <summary>The two folders that a client writes into, for one process.</summary>
    internal static void Own(string real, string root)
    {
        string output = Path.Combine(root, "Data", "client", "output");
        Renew(Path.Combine(real, "release"), Path.Combine(root, "release"), IsOfTheProgram);
        // All else there is the player's: keymap.ini, his options, his cameras. The light of a sector is worked out of the game's own files.
        Renew(Path.Combine(real, "Data", "client", "output"), output, static file => Path.GetExtension(file).Equals(".pld", StringComparison.OrdinalIgnoreCase));
        File.WriteAllText(Path.Combine(output, "login.ini"), "[LOGIN_DATA]\r\nName=" + Player + "\r\n\r\n");
    }

    /// <summary>The process ends: what it had for itself goes, and the place is free.</summary>
    internal static void Leave(string root, FileStream? mine)
    {
        try { Empty(root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // still open: the next start does it
        mine?.Dispose();
    }

    // The two folders of a process; they are never links.
    private static void Empty(string root)
    {
        foreach (string folder in new[] { Path.Combine(root, "release"), Path.Combine(root, "Data", "client", "output") }) Erase(folder);
    }

    // A folder with all in it. A link in it goes as a link: nothing behind one is looked at.
    internal static void Erase(string folder)
    {
        var at = new DirectoryInfo(folder);
        if (!at.Exists) return;
        if (at.LinkTarget is null)
        {
            foreach (string inner in Directory.GetDirectories(folder)) Erase(inner);
            foreach (string file in Directory.GetFiles(folder))
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
        }
        Directory.Delete(folder);
    }

    // What processes that were killed left, and the copies of a game that is not like that any more; only what has a name of ours, and nothing that a living process has. The caller has the turn.
    private static void Sweep(string below, string shared)
    {
        foreach (string place in Directory.GetDirectories(below, "game-*-*"))
        {
            try
            {
                using (new FileStream(Path.Combine(place, "taken"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) Empty(place);
                if (!place.StartsWith(shared + "-", StringComparison.OrdinalIgnoreCase)) Erase(place);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // somebody has it
        }
        foreach (string copy in Directory.GetDirectories(below, "game-*"))
            if (!Path.GetFileName(copy)[5..].Contains('-') && !copy.Equals(shared, StringComparison.OrdinalIgnoreCase) && Directory.GetDirectories(below, Path.GetFileName(copy) + "-*").Length == 0)
                try { Erase(copy); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static bool Is(string path, string name) => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The program of the game and its libraries. What else lies beside them comes from the player or is about the player: logs, pictures, reports of crashes, what the game was started with, and that the tutorial was played.</summary>
    internal static bool IsOfTheProgram(string file) => Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".dll" or ".asi" or ".m3d";

    private static void Renew(string from, string to, Predicate<string> copies)
    {
        Erase(to);
        Directory.CreateDirectory(to);
        if (!Directory.Exists(from)) return;
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            if (!copies(file)) continue;
            string copy = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            // The game may run: what it has deleted since the list was made is not there, what it writes is held for a moment.
            if (!Patiently(() => Copied(file, copy))) continue;
            File.SetAttributes(copy, FileAttributes.Normal);
        }
    }

    private static bool Copied(string from, string to)
    {
        if (!File.Exists(from)) return false;
        File.Copy(from, to, true);
        return true;
    }

    // Five seconds, for a file that the game writes or deletes at this moment (its options, global.th6).
    private static T Patiently<T>(Func<T> what)
    {
        for (int i = 0; ; i++)
        {
            try { return what(); }
            catch (IOException) when (i < 50) { Thread.Sleep(100); }
        }
    }

    // Data without client\output, named by what the player's has: another game, or a patch, gets another copy. The caller has the turn.
    private static string Share(string real, string below)
    {
        string data = Path.Combine(real, "Data"), output = Path.Combine(data, "client", "output") + Path.DirectorySeparatorChar;
        var files = new DirectoryInfo(data).GetFiles("*", SearchOption.AllDirectories).Where(file => !file.FullName.StartsWith(output, StringComparison.OrdinalIgnoreCase)).OrderBy(static file => file.FullName, StringComparer.Ordinal).ToArray();
        var text = new StringBuilder(real).Append('\n');
        foreach (var file in files) text.Append(Path.GetRelativePath(data, file.FullName)).Append('|').Append(file.Length).Append('|').Append(file.LastWriteTimeUtc.Ticks).Append('\n');
        string shared = Path.Combine(below, "game-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..12]);
        foreach (var file in files)
        {
            var copy = new FileInfo(Path.Combine(shared, "Data", Path.GetRelativePath(data, file.FullName)));
            if (copy.Exists && copy.Length == file.Length && copy.LastWriteTimeUtc == file.LastWriteTimeUtc) continue;
            Directory.CreateDirectory(copy.DirectoryName!);
            if (copy.Exists) copy.Attributes = FileAttributes.Normal;
            string part = copy.FullName + ".part";
            if (File.Exists(part))
            {
                File.SetAttributes(part, FileAttributes.Normal);
                File.Delete(part);
            }
            File.Copy(file.FullName, part);
            File.SetAttributes(part, FileAttributes.Normal);
            File.Move(part, copy.FullName, true);
            File.SetAttributes(copy.FullName, FileAttributes.ReadOnly);
        }
        return shared;
    }

    private static FileStream Turn(string path)
    {
        for (int i = 0; ; i++)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (i < 6000) { Thread.Sleep(100); }
        }
    }

    // ---- a folder that is another one ----

    private static void Link(string path, string target)
    {
        if (Directory.Exists(path)) return; // the name of the shared copy is in the name of the place, so it is the right one
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(path, target);
            return;
        }
        // A junction: a symbolic link takes a right that a player's account does not have.
        Directory.CreateDirectory(path);
        try
        {
            byte[] name = Encoding.Unicode.GetBytes(@"\??\" + Path.GetFullPath(target));
            byte[] data = new byte[16 + name.Length + 4];
            BitConverter.TryWriteBytes(data.AsSpan(0), 0xA0000003u);
            BitConverter.TryWriteBytes(data.AsSpan(4), (ushort)(data.Length - 8));
            BitConverter.TryWriteBytes(data.AsSpan(10), (ushort)name.Length);
            BitConverter.TryWriteBytes(data.AsSpan(12), (ushort)(name.Length + 2));
            name.CopyTo(data, 16);
            using var folder = CreateFile(path, 0x40000000, 0, 0, 3, 0x02200000, 0);
            if (folder.IsInvalid || !DeviceIoControl(folder, 0x000900A4, data, data.Length, 0, 0, out _, 0)) throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        catch
        {
            Directory.Delete(path);
            throw;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint how, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle file, uint code, byte[] input, int inputSize, nint output, int outputSize, out int returned, nint overlapped);

    // ---- what changed ----

    /// <summary>The names, sizes and times of all files in it. It only looks.</summary>
    public static Dictionary<string, string> Look(string root)
    {
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories)) seen[Path.GetRelativePath(root, file.FullName)] = file.Length + " bytes, " + file.LastWriteTimeUtc.ToString("O");
        return seen;
    }

    /// <summary>The files that are new, gone or changed.</summary>
    public static string[] Changes(Dictionary<string, string> before, Dictionary<string, string> after)
        => [.. after.Where(file => !before.TryGetValue(file.Key, out string? was) || was != file.Value).Select(static file => file.Key).Concat(before.Keys.Where(name => !after.ContainsKey(name))).Order(StringComparer.OrdinalIgnoreCase)];
}

/// <summary>A test asked for the installed game, and there is none. It is a kind of its own, so that the run knows it again behind whatever it comes out of, and skips that test (<see cref="EnbTestRun"/>).</summary>
public sealed class EnbNoGameException() : Exception(Reason)
{
    public const string Reason = "Earth & Beyond is not installed; configure EnbNext/install.json or ENBNEXT_EB_ROOT.";
}
