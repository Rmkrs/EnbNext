using System.Diagnostics;
using System.Runtime.InteropServices;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>No console window, and what is written there is in a file with --logs. The process that writes is this test program, started again without a window.</summary>
public sealed partial class EnbHostConsoleTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-console-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [LibraryImport("ucrtbase.dll", EntryPoint = "fputs", StringMarshalling = StringMarshalling.Utf8)] private static partial int Put(string text, nint stream);

    // In the process that StartupHook of EnbCrashFileTests starts.
    internal static void End()
    {
        string folder = Path.Combine(Environment.GetEnvironmentVariable("ENBNEXT_TEST_FOLDER")!, "logs");
        if (EnbHostConsole.Into(folder) != null) Environment.Exit(70);  // it has a place already
        if (EnbHostConsole.Take(folder) is null) Environment.Exit(71);
        Console.WriteLine("made-up line of the program");
        Put("made-up line of a library\n", EnbHostConsole.Stream(2));
        Put("made-up output of a library\n", EnbHostConsole.Stream(1));
        Console.Error.WriteLine("made-up error of the program");
        Environment.FailFast("made-up last words");
    }

    [Fact]
    public async Task WhatIsWrittenToTheConsoleIsInTheLogs()
    {
        if (!OperatingSystem.IsWindows()) return;
        string program = typeof(EnbHostConsoleTests).Assembly.Location;
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        start.ArgumentList.Add(program);
        start.Environment["DOTNET_STARTUP_HOOKS"] = program;
        start.Environment["ENBNEXT_TEST_END"] = "console";
        start.Environment["ENBNEXT_TEST_FOLDER"] = _folder;
        start.Environment["DOTNET_DbgEnableMiniDump"] = "0";
        using var process = Process.Start(start)!;
        var (one, two) = (process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode is not (0 or 70 or 71), "exit " + process.ExitCode);
        string file = Assert.Single(Directory.GetFiles(Path.Combine(_folder, "logs")));
        Assert.Matches(@"^console-\d{8}-\d{6}-\d{3}-\d+\.log$", Path.GetFileName(file));
        string text = File.ReadAllText(file);
        int at = -1;
        foreach (string line in (string[])["line of the program", "line of a library", "output of a library", "error of the program", "last words"])
        {
            int next = text.IndexOf("made-up " + line, StringComparison.Ordinal);
            Assert.True(next > at, line + ": " + text);
            at = next;
        }

        Assert.DoesNotContain("made-up", await one + await two, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutLogsNothingIsDone()
    {
        Assert.Null(EnbHostConsole.Into(null));
        Assert.False(Directory.Exists(_folder));
    }

    /// <summary>Windows gives a console window to a program of the console kind; the project makes one of the other.</summary>
    [Fact]
    public void TheProgramHasNoConsoleWindow()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        var kinds = System.Xml.Linq.XDocument.Load(Path.Combine(root!, "src", "EnbNext.App", "EnbNext.App.csproj")).Descendants("OutputType").Select(static e => e.Value);
        Assert.Equal(["WinExe"], kinds);
    }
}
