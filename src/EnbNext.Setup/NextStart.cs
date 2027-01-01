using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace EnbNext.Setup;

internal enum NextState { Starting, Stands, Ended }

/// <summary>An EnbNext that was just started.</summary>
internal interface INextStart : IDisposable
{
    NextState Look();

    /// <summary>What it ended with.</summary>
    int Code { get; }
}

/// <summary>A program that was started, until its window stands. The window gets the front only from this installer: who has gone to another program meanwhile stays there. To let go of it leaves the program alone.</summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class NextStart(ProcessStartInfo how) : INextStart
{
    private readonly Process _process = Process.Start(how) ?? throw new InvalidOperationException("There is no process.");
    private nint _box;

    public int Code => _process.ExitCode;

    public NextState Look()
    {
        if (_process.HasExited) return NextState.Ended;
        var seen = new Seen { Process = (uint)_process.Id };
        _ = EnumWindows(&See, &seen);
        if (seen.Window != 0)
        {
            Front(seen.Window);
            return NextState.Stands;
        }

        // A message of Windows' own says why it does not start: it is to be seen, and is not the window that is waited for.
        if (seen.Box != 0 && seen.Box != _box) Front(_box = seen.Box);
        return NextState.Starting;
    }

    public void Dispose() => _process.Dispose();

    private static void Front(nint window)
    {
        uint process = 0;
        _ = GetWindowThreadProcessId(GetForegroundWindow(), &process);
        if (process == (uint)Environment.ProcessId) _ = SetForegroundWindow(window);
    }

    private struct Seen
    {
        public uint Process;
        public nint Window, Box;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int See(nint window, Seen* seen)
    {
        uint process = 0;
        _ = GetWindowThreadProcessId(window, &process);
        if (process != seen->Process || IsWindowVisible(window) == 0) return 1;
        char* kind = stackalloc char[16];
        int length = GetClassNameW(window, kind, 16);
        if (new ReadOnlySpan<char>(kind, length).SequenceEqual("#32770")) seen->Box = window;
        else seen->Window = window;
        return 1;
    }

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int EnumWindows(delegate* unmanaged[Stdcall]<nint, Seen*, int> each, Seen* seen);

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetWindowThreadProcessId(nint window, uint* process);

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int IsWindowVisible(nint window);

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetClassNameW(nint window, char* name, int room);

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SetForegroundWindow(nint window);
}
