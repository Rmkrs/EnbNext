using System.Globalization;
using System.Runtime.InteropServices;

namespace EnbNext.App;

/// <summary>The game has no console window (T-W1): Windows gives one to every program of the console kind that is not started from one, so the project makes a program of the other kind (WinExe). What is written to the console has no place then:
/// the last words of the runtime, and what a driver, the browser or another library says. With --logs they go into a file beside the other logs.</summary>
internal static unsafe partial class EnbHostConsole
{
    private const int Output = -11, Error = -12;

    /// <summary>Early in Main, before anybody has written. Who started the program with a place of his own for it (a terminal by "dotnet EnbNext.dll", a file) keeps that.</summary>
    /// <param name="folder">Where the logs go; null without --logs: nothing is done.</param>
    /// <returns>The file, or null.</returns>
    public static string? Into(string? folder) => folder is null || !OperatingSystem.IsWindows() || Has(Output) || Has(Error) ? null : Take(folder);

    private static bool Has(int which) => GetStdHandle(which) is not (0 or -1);

    internal static string? Take(string folder)
    {
        string path = Path.Combine(folder, FormattableString.Invariant($"console-{DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}-{Environment.ProcessId}.log"));
        nint file;
        try
        {
            Directory.CreateDirectory(folder);
            // To append is one step for each who writes: two of them never write over one another.
            file = CreateFile(path, 0x00100004, 7, 0, 4, 0x80, 0);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { return null; }
        if (file == -1) return null; // the game matters more
        // The C library of the libraries has looked at its places when it was loaded. Behind that the process has them, for whoever looks later.
        try
        {
            for (uint which = 1; which <= 2; which++)
                if (Reopen(path, "a", Stream(which)) is not 0 and var stream) SetBuffer(stream, 0, 4, 0); // else its last lines are lost with the process
        }
        catch (Exception fault) when (fault is DllNotFoundException or EntryPointNotFoundException) { }
        SetStdHandle(Output, file);
        SetStdHandle(Error, file);
        return path;
    }

    [LibraryImport("kernel32.dll")] private static partial nint GetStdHandle(int which);
    [LibraryImport("kernel32.dll")] private static partial int SetStdHandle(int which, nint handle);
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [LibraryImport("ucrtbase.dll", EntryPoint = "__acrt_iob_func")] internal static partial nint Stream(uint which);
    [LibraryImport("ucrtbase.dll", EntryPoint = "_wfreopen", StringMarshalling = StringMarshalling.Utf16)] private static partial nint Reopen(string name, string mode, nint stream);
    [LibraryImport("ucrtbase.dll", EntryPoint = "setvbuf")] private static partial int SetBuffer(nint stream, nint buffer, int mode, nuint size);
}
