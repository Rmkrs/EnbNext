using System.Diagnostics;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>A dump of a crash that leaves no exception, with --logs only. The process that crashes is this test program, started again without a window; everything it leaves is in a folder of the test.</summary>
public sealed unsafe class EnbHostDumpTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-dump-100%p-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = [];

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private string[] Names => Directory.Exists(_folder) ? [.. Directory.GetFiles(_folder).Select(p => Path.GetFileName(p)!).Order(StringComparer.Ordinal)] : [];

    // In the process that StartupHook of EnbCrashFileTests starts.
    internal static void End(string how)
    {
        if (EnbHostDump.Run(how == "unlogged" ? null : "never-made", [], _ => Environment.Exit(70), () => throw new UnreachableException()) != null) Environment.Exit(71);
        if (Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k => k == "ENBNEXT_WITH_DUMPS" || k != "DOTNET_DbgEnableMiniDump" && k.StartsWith("DOTNET_DbgMini", StringComparison.Ordinal))) Environment.Exit(72);
        if (how != "unlogged" && Environment.GetEnvironmentVariable("DOTNET_DbgEnableMiniDump") != null) Environment.Exit(73);
        if (how == "quits") Environment.Exit(5);
        if (how == "heap") Environment.Exit(unchecked((int)0xC0000374)); // as Windows ends one whose heap is broken
        string held = string.Concat("made-up", "-heap-text-", Environment.ProcessId.ToString());
        *(byte*)0x7FF123456780 = 1; // nothing is there
        GC.KeepAlive(held);
    }

    private static ProcessStartInfo Self(string how)
    {
        string program = typeof(EnbHostDumpTests).Assembly.Location;
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(program);
        start.Environment["DOTNET_STARTUP_HOOKS"] = program;
        start.Environment["ENBNEXT_TEST_END"] = "dump " + how;
        start.Environment["DOTNET_logFatalError"] = "0";
        start.Environment["DOTNET_DbgEnableMiniDump"] = "0";
        return start;
    }

    [Fact]
    public void AFaultInUnsafeCodeLeavesADumpAndAWordAboutIt()
    {
        int? exit = EnbHostDump.Run(_folder, ["--logs"], _log.Add, () => Self("faults"));
        Assert.True(exit is not (null or 0 or 5 or (>= 70 and <= 73)), "exit " + exit);
        string[] names = Names;
        Assert.Equal(2, names.Length);
        Assert.Equal(EnbHostDump.Notice, names[0]);
        Assert.Matches(@"^dump-\d{8}-\d{6}-\d{3}-\d+\.dmp$", names[1]);
        byte[] dump = File.ReadAllBytes(Path.Combine(_folder, names[1]));
        Assert.Equal("MDMP"u8, dump.AsSpan(0, 4));
        string pid = Path.GetFileNameWithoutExtension(names[1]).Split('-')[^1];
        Assert.Equal(-1, dump.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes("made-up-heap-text-" + pid))); // without the heap
        string text = File.ReadAllText(Path.Combine(_folder, EnbHostDump.Notice));
        foreach (string word in (string[])["password", "account name", "ticket", "characters", "chat", "sends it to nobody"]) Assert.Contains(word, text);
        Assert.Matches(@"^The game ended .* UTC with 0xC0000005\.$", Assert.Single(_log));
    }

    /// <summary>The end that leaves no dump at all is in the log with its number, also when a dump of another run lies there.</summary>
    [Fact]
    public void AnEndWithoutADumpIsSaid()
    {
        Directory.CreateDirectory(_folder);
        string old = Path.Combine(_folder, "dump-20200101-000000-000-1.dmp");
        File.WriteAllText(old, "x");
        File.SetLastWriteTimeUtc(old, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(unchecked((int)0xC0000374), EnbHostDump.Run(_folder, [], _log.Add, () => Self("heap")));
        Assert.EndsWith("with 0xC0000374. It was ended without a dump.", Assert.Single(_log));
    }

    [Fact]
    public void AnOrdinaryEndLeavesNothingAndItsNumberComesBack()
    {
        Assert.Equal(5, EnbHostDump.Run(_folder, [], _log.Add, () => Self("quits")));
        Assert.Empty(Names);
        Assert.EndsWith("with 0x00000005.", Assert.Single(_log));
    }

    [Fact]
    public void WithoutLogsNothingIsStartedAndNothingIsLeft()
    {
        Assert.Null(EnbHostDump.Run(null, [], _log.Add, () => throw new UnreachableException()));
        Assert.Null(EnbHostDump.Run("", [], _log.Add, () => throw new UnreachableException()));
        var start = Self("unlogged");
        start.WorkingDirectory = Directory.CreateDirectory(_folder).FullName;
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.True(process.ExitCode is not (0 or 5 or (>= 70 and <= 73)), "exit " + process.ExitCode);
        Assert.Empty(Names);
        Assert.Empty(_log);
    }

    [Fact]
    public void WhoHasDumpsOfHisOwnKeepsThem()
    {
        string? before = Environment.GetEnvironmentVariable("DOTNET_DbgEnableMiniDump");
        Environment.SetEnvironmentVariable("DOTNET_DbgEnableMiniDump", "0"); // the runtime of this process has read it long ago
        try { Assert.Null(EnbHostDump.Run(_folder, [], _log.Add, () => throw new UnreachableException())); }
        finally { Environment.SetEnvironmentVariable("DOTNET_DbgEnableMiniDump", before); }
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void AProgramThatCannotBeStartedDoesNotKeepThePlayerFromTheGame()
    {
        Assert.Null(EnbHostDump.Run(_folder, [], _log.Add, () => new ProcessStartInfo(Path.Combine(_folder, "no such program.exe"))));
        Assert.Equal(["There will be no dump of a crash: Win32Exception"], _log);
        _log.Clear();
        File.WriteAllText(Path.Combine(_folder, "a file"), "");
        Assert.Null(EnbHostDump.Run(Path.Combine(_folder, "a file"), [], _log.Add, () => throw new UnreachableException()));
        Assert.Equal(["There will be no dump of a crash: IOException"], _log);
    }

    [Fact]
    public void TheNewestThreeStayAndNothingElseIsTouched()
    {
        Directory.CreateDirectory(_folder);
        EnbHostDump.Keep(_folder, _log.Add);
        Assert.Empty(Names);
        string[] others = ["another.dmp", "dump-1.txt", "session.log"];
        foreach (string name in others) File.WriteAllText(Path.Combine(_folder, name), "x");
        for (int i = 1; i <= 5; i++) File.WriteAllText(Path.Combine(_folder, $"dump-20261224-10000{i}-000-{9 - i}.dmp"), "x");
        EnbHostDump.Keep(_folder, _log.Add);
        Assert.Equal([EnbHostDump.Notice, "another.dmp", "dump-1.txt", "dump-20261224-100003-000-6.dmp", "dump-20261224-100004-000-5.dmp", "dump-20261224-100005-000-4.dmp", "session.log"], Names);
        Assert.Empty(_log);
        EnbHostDump.Keep(Path.Combine(_folder, "gone"), _log.Add);
        Assert.Equal(["The dumps could not be looked through: DirectoryNotFoundException"], _log);
    }

    [Fact]
    public void TheGameGetsTheArgumentsAsTheyCame()
    {
        string[] args = ["--logs", "a b", "", "\"c\\"];
        var start = EnbHostDump.Again("Games/EnbNext.exe", "Games/EnbNext.dll", args);
        Assert.Equal(("Games/EnbNext.exe", false), (start.FileName, start.UseShellExecute));
        Assert.Equal(args, start.ArgumentList);
        Assert.Equal(["Games/EnbNext.dll", .. args], EnbHostDump.Again("Program Files/dotnet/DOTNET.exe", "Games/EnbNext.dll", args).ArgumentList);
        Assert.Throws<IOException>(() => EnbHostDump.Again(null, "", args));
    }
}
