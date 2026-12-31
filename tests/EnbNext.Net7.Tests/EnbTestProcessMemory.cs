using System.Diagnostics;
using System.Runtime.CompilerServices;
using EnbNext.Assets;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>What the client's frame loop does for the memory of the process (SdlApplication.Loop), for the tests, which have none: the blocks of
/// native stores that nobody can reach any more are freed at a boundary. Without it a whole run kept all of them, about 9 GB. With
/// ENB_TEST_MEMORY it also writes what the process holds into that file, one line a second, so that a run can print its peak and its end.
/// A process that takes too much ends here (<see cref="RetailRender.Tests.EnbTestProcessLimit"/>).</summary>
internal static unsafe class EnbTestProcessMemory
{
#pragma warning disable CA2255 // it has to run before the first test of any collection
    [ModuleInitializer]
    internal static void Start()
#pragma warning restore CA2255
        => new Thread(Run) { IsBackground = true, Name = "test frame boundary" }.Start();

    /// <summary>MB of the retail heap that may be in use when the last test has ended: what stands in the line of the file, and the tools that print it turn red above it. A test that leaves its
    /// client, its trees or a document behind brings it there.</summary>
    private const int MostAtTheEnd = 300;

    private static void Run()
    {
        string? file = Environment.GetEnvironmentVariable("ENB_TEST_MEMORY");
        using var process = Process.GetCurrentProcess();
        uint most = 0; // of the readings, one a second
        // Whose file it is, for a tool that looks into the process while it runs.
        if (!string.IsNullOrEmpty(file)) File.WriteAllText(file + ".pid", FormattableString.Invariant($"{Environment.ProcessId}"));
        // A boundary a second: in the client it is a few milliseconds, and a retired store waits for two of them either way.
        for (; ; Thread.Sleep(1000))
        {
            EnbNativeStore.CollectRetired();
            RetailRender.Tests.EnbTestProcessLimit.Look(process); // reads it anew
            if (string.IsNullOrEmpty(file)) continue;
            var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
            // What is used, and what is taken: the pages of small blocks never go back, as in retail, and a large block goes back at once.
            uint used = heap->GetUsedBytes();
            most = Math.Max(most, used);
            try
            {
                File.AppendAllText(file, FormattableString.Invariant(
                    $"private {process.PrivateMemorySize64 >> 20} MB, stores {EnbNativeStore.HeldBytes >> 20} (unreachable {EnbNativeStore.RetiredBytes >> 20}), retail heap used {used >> 20} (most {most >> 20}, taken {heap->GetHeapSize() >> 20}), managed {GC.GetGCMemoryInfo().TotalCommittedBytes >> 20} (live {GC.GetTotalMemory(false) >> 20}), retail heap at the end at most {MostAtTheEnd}, commit free {CommitFree() >> 20} of {s_commit >> 20}\n"));
            }
            catch (IOException) { }
        }
    }

    // What Windows can still promise to all processes together: "Out of memory" comes when that is over, however much RAM is free.
    private static ulong s_commit;

    private static ulong CommitFree()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var status = new CommitStatus { Length = (uint)sizeof(CommitStatus) };
        if (!GlobalMemoryStatusEx(ref status)) return 0;
        s_commit = status.TotalPageFile;
        return status.AvailPageFile;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct CommitStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref CommitStatus status);
}
