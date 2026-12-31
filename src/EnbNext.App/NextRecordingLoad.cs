using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace EnbNext.App;

/// <summary>For a recording: what the PC did beside the game, once a second, in numbers that Windows has already: how busy each logical processor was, the cycles of each thread of this program, its page faults, and the five busiest other programs by their names alone (no path, no title of a window).
/// Only on Windows. It runs on the thread that writes the recording; the game's own thread is asked nothing. Behind the first times it takes nothing from the heap.</summary>
internal sealed unsafe partial class NextRecordingLoad(uint main) : IDisposable
{
    internal const int Busiest = 5, NameSize = 32, HeadSize = 32, ProcessorSize = 5 * 8, ThreadSize = 16, ProgramSize = 16 + NameSize;
    private const int ProcessInformation = 5, ProcessorPerformance = 8, TooSmall = unchecked((int)0xC0000004);

    private struct Own
    {
        public uint Id;
        public long Created;
        public nint Handle;
        public bool There;
    }

    private struct Program
    {
        public ulong Cycles;
        public int Count, Length;
        public char* Name;
    }

    private byte* _all;
    private uint _size;
    private Own[] _threads = new Own[128];
    private int _count;
    private byte[] _out = new byte[16 << 10];
    // By the number of the process: when it began, and its cycles until the last time.
    private Dictionary<nint, (long Created, ulong Cycles)> _before = [], _now = [];
    private readonly Dictionary<ulong, Program> _programs = [];
    private long _last;

    /// <summary>What does not change: the cycles of a second, which processors are one core, which thread is the game's.</summary>
    public void Begin(Action<string> say)
    {
        ulong most = 0;
        for (int i = 0; i < 8; i++)
        {
            ulong from, to;
            long since = Stopwatch.GetTimestamp(), end = since + Stopwatch.Frequency / 1000, now;
            QueryThreadCycleTime(GetCurrentThread(), &from);
            while ((now = Stopwatch.GetTimestamp()) < end) { }
            QueryThreadCycleTime(GetCurrentThread(), &to);
            most = Math.Max(most, (ulong)((to - from) * (double)Stopwatch.Frequency / (now - since))); // one that was interrupted has fewer
        }

        uint size = 0;
        _ = GetLogicalProcessorInformation(null, &size);
        byte[] cores = new byte[size];
        string masks = "";
        fixed (byte* first = cores)
            if (size != 0 && GetLogicalProcessorInformation(first, &size) != 0)
                for (uint at = 0; at + 32 <= size; at += 32) if (*(int*)(first + at + 8) == 0) masks += " " + (*(ulong*)(first + at)).ToString("x", CultureInfo.InvariantCulture);
        say(FormattableString.Invariant($"cycles {most} main {main} cores{masks}"));
    }

    /// <summary>The numbers since the PC or the program began (the programs: since the last time), as a piece of the recording; empty when Windows gives none.
    /// <para>How many processors, threads and programs follow (4 bytes each), page faults, those from the disk, programs that ran (4 each), ticks this took (8). A processor: idle, kernel with the idle, user, deferred calls, interrupts (100 ns, 8 each). A thread: number (8), cycles (8).
    /// A program: cycles (8), how many of that name (4), 0 (4), name (32, UTF-8).</para></summary>
    public ReadOnlySpan<byte> Take(Action<string> say)
    {
        long began = Stopwatch.GetTimestamp();
        uint length;
        int failed;
        while ((failed = NtQuerySystemInformation(ProcessInformation, _all, _size, &length)) == TooSmall)
        {
            NativeMemory.Free(_all);
            _all = null;
            _all = (byte*)NativeMemory.Alloc(_size = length + (512u << 10));
        }

        if (failed != 0) return default;
        int processors = Math.Min(Environment.ProcessorCount, 64);
        byte* loads = stackalloc byte[64 * 48];
        if (NtQuerySystemInformation(ProcessorPerformance, loads, (uint)processors * 48, &length) != 0) return default;
        processors = (int)(length / 48);

        uint faults = 0, hard = 0;
        int ran = 0;
        _now.Clear();
        _programs.Clear();
        for (byte* one = _all; ; one += *(uint*)one)
        {
            nint id = *(nint*)(one + 80);
            ulong cycles = *(ulong*)(one + 24);
            long created = *(long*)(one + 32);
            if (id == Environment.ProcessId)
            {
                (faults, hard) = (*(uint*)(one + 128), *(uint*)(one + 16));
                Threads(one + 256, *(int*)(one + 4), say);
            }
            else if (id != 0)
            {
                ran++;
                _now[id] = (created, cycles);
                bool isOld = _before.TryGetValue(id, out var old) && old.Created == created;
                if (_last != 0 && cycles > (isOld ? old.Cycles : 0))
                {
                    var name = new ReadOnlySpan<char>(*(char**)(one + 64), *(ushort*)(one + 56) / 2);
                    ulong key = 14695981039346656037;
                    foreach (char c in name) key = (key ^ c) * 1099511628211;
                    ref var program = ref CollectionsMarshal.GetValueRefOrAddDefault(_programs, key, out _);
                    program.Cycles += cycles - (isOld ? old.Cycles : 0);
                    program.Count++;
                    program.Name = *(char**)(one + 64);
                    program.Length = name.Length;
                }
            }

            if (*(uint*)one == 0) break;
        }

        (_before, _now) = (_now, _before);
        int programs = _last == 0 ? 0 : Math.Min(Busiest, _programs.Count);
        int size = HeadSize + processors * ProcessorSize + _count * ThreadSize + programs * ProgramSize;
        if (_out.Length < size) _out = new byte[size * 2];
        var to = _out.AsSpan(0, size);
        to.Clear();
        fixed (byte* first = to)
        {
            int* head = (int*)first;
            (head[0], head[1], head[2], head[3], head[4], head[5]) = (processors, _count, programs, (int)faults, (int)hard, ran);
            byte* at = first + HeadSize;
            for (int i = 0; i < processors; i++, at += ProcessorSize) new ReadOnlySpan<byte>(loads + i * 48, ProcessorSize).CopyTo(new Span<byte>(at, ProcessorSize));
            for (int i = 0; i < _count; i++, at += ThreadSize)
            {
                *(ulong*)at = _threads[i].Id;
                QueryThreadCycleTime(_threads[i].Handle, (ulong*)(at + 8));
            }

            for (int i = 0; i < programs; i++, at += ProgramSize)
            {
                ulong most = 0, which = 0;
                foreach (var (key, one) in _programs) if (one.Cycles > most) (most, which) = (one.Cycles, key);
                ref var program = ref CollectionsMarshal.GetValueRefOrNullRef(_programs, which);
                (*(ulong*)at, *(int*)(at + 8)) = (program.Cycles, program.Count);
                Utf8.FromUtf16(new ReadOnlySpan<char>(program.Name, program.Length), new Span<byte>(at + 16, NameSize), out _, out _);
                program.Cycles = 0;
            }

            _last = began;
            *(long*)(first + 24) = Stopwatch.GetTimestamp() - began;
        }

        return to;
    }

    // Those of this program: each has a handle from the time it is seen first; its name, or where it begins, is said then.
    private void Threads(byte* first, int count, Action<string> say)
    {
        for (int i = 0; i < _count; i++) _threads[i].There = false;
        for (int i = 0; i < count; i++)
        {
            uint id = (uint)*(nint*)(first + i * 80 + 48);
            long created = *(long*)(first + i * 80 + 16);
            int at = 0;
            while (at < _count && (_threads[at].Id != id || _threads[at].Created != created)) at++;
            if (at == _count)
            {
                nint handle = OpenThread(0x0840, 0, id); // to ask, no more
                if (handle == 0) continue;
                if (_count == _threads.Length) Array.Resize(ref _threads, _count * 2);
                _threads[_count++] = new() { Id = id, Created = created, Handle = handle };
                say(FormattableString.Invariant($"thread {id} {NameOf(handle)}"));
            }

            _threads[at].There = true;
        }

        int left = 0;
        for (int i = 0; i < _count; i++)
            if (_threads[i].There) _threads[left++] = _threads[i];
            else _ = CloseHandle(_threads[i].Handle);
        _count = left;
    }

    private static string NameOf(nint thread)
    {
        char* name = null;
        if (GetThreadDescription(thread, &name) >= 0 && name != null)
        {
            string text = new(name);
            LocalFree((nint)name);
            if (text.Length > 0) return text;
        }

        nint start = 0, module;
        char* path = stackalloc char[512];
        uint length;
        if (NtQueryInformationThread(thread, 9, &start, (uint)sizeof(nint), null) != 0 || start == 0) return "?";
        if (GetModuleHandleEx(6, start, &module) == 0 || (length = GetModuleFileName(module, path, 512)) == 0) return start.ToString("x", CultureInfo.InvariantCulture);
        return Path.GetFileName(new string(path, 0, (int)length)) + "+" + (start - module).ToString("x", CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        for (int i = 0; i < _count; i++) _ = CloseHandle(_threads[i].Handle);
        _count = 0;
        NativeMemory.Free(_all);
        _all = null;
        _size = 0;
    }

    /// <summary>Behind each picture, on the game's thread: its cycles until now, and the processor it is on.</summary>
    internal static (ulong Cycles, uint Processor) Here()
    {
        ulong cycles;
        QueryThreadCycleTime(GetCurrentThread(), &cycles);
        return (cycles, GetCurrentProcessorNumber());
    }

    [LibraryImport("kernel32.dll")] internal static partial uint GetCurrentThreadId();
    [LibraryImport("kernel32.dll")] private static partial nint GetCurrentThread();
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentProcessorNumber();
    [LibraryImport("kernel32.dll")] private static partial int QueryThreadCycleTime(nint thread, ulong* cycles);
    [LibraryImport("kernel32.dll")] private static partial int GetLogicalProcessorInformation(byte* to, uint* size);
    [LibraryImport("kernel32.dll")] private static partial nint OpenThread(uint access, int inherit, uint id);
    [LibraryImport("kernel32.dll")] private static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32.dll")] private static partial int GetThreadDescription(nint thread, char** name);
    [LibraryImport("kernel32.dll")] private static partial nint LocalFree(nint memory);
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleExW")] private static partial int GetModuleHandleEx(uint flags, nint address, nint* module);
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleFileNameW")] private static partial uint GetModuleFileName(nint module, char* path, uint size);
    [LibraryImport("ntdll.dll")] private static partial int NtQuerySystemInformation(int what, void* to, uint size, uint* length);
    [LibraryImport("ntdll.dll")] private static partial int NtQueryInformationThread(nint thread, int what, void* to, uint size, uint* length);
}
