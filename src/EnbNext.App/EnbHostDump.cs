using System.ComponentModel;
using System.Diagnostics;

namespace EnbNext.App;

/// <summary>A fault in unsafe code, or in a driver, ends the process at once: no handler of ours runs, and <see cref="CrashFile"/> writes nothing. The runtime can leave a dump of the process then, but only when its environment says so
/// before it starts. So with --logs, and only then, the client starts itself a second time with that environment and waits; afterwards it keeps the newest few dumps and says beside them what they are. Nothing is sent anywhere. The dump
/// is the smallest kind: the threads with their stacks, without the heap.</summary>
internal static class EnbHostDump
{
    internal const int Newest = 3;
    internal const string Notice = "READ BEFORE YOU SHARE A DUMP.txt";
    internal const string NoticeText = "The files dump-*.dmp beside this one were left by EnbNext when it crashed. Such a file is a copy of a part of the memory the game worked with.\r\n"
        + "It can hold your account name and password, the ticket of your login, the names of your characters and what was said in the chat.\r\n"
        + "EnbNext sends it to nobody. Give it only to somebody whom you trust with all of that, and delete it when nobody needs it any more.\r\n";

    private const string Started = "ENBNEXT_WITH_DUMPS", Enable = "DOTNET_DbgEnableMiniDump", Type = "DOTNET_DbgMiniDumpType", Name = "DOTNET_DbgMiniDumpName";

    /// <summary>First of all in Main. Null: this process is the game, go on. A number: the game has run in a process of its own and this was its exit code.</summary>
    /// <param name="folder">Where the logs go; null without --logs: then nothing is done.</param>
    /// <param name="args">All arguments as they came, --logs too.</param>
    /// <param name="start">For tests: how the process is started.</param>
    public static int? Run(string? folder, string[] args, Action<string> log, Func<ProcessStartInfo>? start = null)
    {
        if (Environment.GetEnvironmentVariable(Started) != null)
        {
            // The runtime has read them. A program that the game starts (another client, the codec, a browser) is no business of theirs.
            foreach (string name in (string[])[Started, Enable, Type, Name]) Environment.SetEnvironmentVariable(name, null);
            return null;
        }
        if (string.IsNullOrEmpty(folder) || Environment.GetEnvironmentVariable(Enable) != null) return null; // who has set it has a place of his own for them
        Process process;
        var began = DateTime.UtcNow;
        try
        {
            Directory.CreateDirectory(folder); // the runtime does not make it
            process = Process.Start(With(start?.Invoke() ?? Again(Environment.ProcessPath, Environment.GetCommandLineArgs()[0], args), folder, DateTime.UtcNow)) ?? throw new IOException("no process");
        }
        catch (Exception fault) when (fault is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            log("There will be no dump of a crash: " + fault.GetType().Name);
            return null; // the game matters more
        }
        using (process)
        {
            process.WaitForExit();
            bool dump = Keep(folder, log, began);
            // Windows says it as a number that begins with C, 0xC0000374 for a block freed twice.
            log(FormattableString.Invariant($"The game ended {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC with 0x{process.ExitCode:X8}.") + (process.ExitCode < 0 && !dump ? " It was ended without a dump." : ""));
            return process.ExitCode;
        }
    }

    /// <summary>This program once more, also when it was started as "dotnet EnbNext.dll".</summary>
    internal static ProcessStartInfo Again(string? program, string assembly, string[] args)
    {
        var start = new ProcessStartInfo(program ?? throw new IOException("no path of the program")) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) start.ArgumentList.Add(assembly);
        foreach (string arg in args) start.ArgumentList.Add(arg);
        return start;
    }

    internal static ProcessStartInfo With(ProcessStartInfo start, string folder, DateTime now)
    {
        start.Environment[Started] = "1";
        start.Environment[Enable] = "1";
        start.Environment[Type] = "1";
        // The names sort by time; %p is the process, and a % of the folder's own is doubled.
        start.Environment[Name] = Path.Combine(folder, "dump-" + now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture)).Replace("%", "%%") + "-%p.dmp";
        return start;
    }

    /// <summary>The newest few stay, with the notice as long as there is one. True: there is one of this run.</summary>
    internal static bool Keep(string folder, Action<string> log, DateTime began = default)
    {
        try
        {
            string[] dumps = [.. Directory.GetFiles(folder, "dump-*.dmp").OrderByDescending(Path.GetFileName, StringComparer.Ordinal)];
            if (dumps.Length == 0) return false;
            File.WriteAllText(Path.Combine(folder, Notice), NoticeText);
            bool own = File.GetLastWriteTimeUtc(dumps[0]) >= began;
            foreach (string old in dumps.Skip(Newest)) File.Delete(old);
            return own;
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException)
        {
            log("The dumps could not be looked through: " + fault.GetType().Name);
            return false;
        }
    }
}
