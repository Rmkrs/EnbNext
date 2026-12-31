using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace EnbNext.App;

/// <summary>Two ends that leave no word (one small file for every crash, also without --logs): Windows ends the process at once (a block freed twice, 0xC0000374; a stack that was written over, 0xC0000409), so that not even <see cref="EnbHostDump"/> has anything; and a
/// turn that never ends. Beside the crash files each client keeps a mark while it runs and takes it away with its ordered end. The next start that finds the mark of a process that is gone writes the crash file for it. And a thread of its own looks whether the turns go
/// on. Both only tell: nothing is ended, sent or shown.</summary>
internal sealed class EnbHostSilentEnd : IDisposable
{
    internal const int StandsStillFor = 60_000, LooksEach = 5_000, SignEach = 60_000;
    private const string Marks = "running-";

    private readonly string _mark, _folder;
    private readonly Func<long> _clock;
    private readonly Func<bool> _excused;
    private readonly ManualResetEventSlim _over = new();
    private readonly Thread? _thread;
    private long _turns, _seen = -1, _since, _looked, _signed;
    private string? _where;
    private int _packet = -1;
    private bool _told;

    private EnbHostSilentEnd(string folder, string mark, Func<bool>? excused, Func<long>? clock, bool watch)
    {
        (_folder, _mark, _excused, _clock) = (folder, mark, excused ?? (static () => false), clock ?? (static () => Environment.TickCount64));
        _since = _looked = _signed = _clock();
        if (!watch) return;
        _thread = new Thread(Watch) { IsBackground = true, Name = "looks for a client that stands still" };
        _thread.Start();
    }

    /// <summary>At the start of the client. First what others left is told, then this one's mark is there. Null: there is no folder to write in; the game goes on without.</summary>
    /// <param name="excused">A turn that takes long for a reason (the player holds the window by its title).</param>
    public static EnbHostSilentEnd? Begin(string? folder, Func<bool>? excused = null, Func<long>? clock = null, bool watch = true)
    {
        if (string.IsNullOrEmpty(folder)) return null;
        try
        {
            Directory.CreateDirectory(folder);
            foreach (string mark in Directory.GetFiles(folder, Marks + "*.txt")) TellOf(mark, folder);
            using var self = Process.GetCurrentProcess();
            string own = Path.Combine(folder, FormattableString.Invariant($"{Marks}{self.Id}-{self.StartTime.ToUniversalTime().Ticks}.txt"));
            File.WriteAllText(own, Version);
            return new EnbHostSilentEnd(folder, own, excused, clock, watch);
        }
        catch (Exception) { return null; }
    }

    private static string Version => typeof(EnbHostSilentEnd).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    // Of a process that lives nothing is touched. One start tells it: who has the mark for itself; with the end of that it is gone.
    private static void TellOf(string mark, string folder)
    {
        try
        {
            string[] parts = Path.GetFileNameWithoutExtension(mark).Split('-');
            if (parts.Length != 3 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int id) || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)) return;
            if (ticks > DateTime.MaxValue.Ticks || Lives(id, ticks)) return;
            using var mine = new FileStream(mark, FileMode.Open, FileAccess.Read, FileShare.None, 256, FileOptions.DeleteOnClose);
            if (HasItsWord(folder, id, new DateTime(ticks, DateTimeKind.Utc))) return; // an exception nobody caught, or a fatal error: its file tells more
            string version = new StreamReader(mine).ReadToEnd();
            DateTime sign = File.GetLastWriteTimeUtc(mine.SafeFileHandle);
            CrashFile.Write(NoWord, new CrashFile.Facts(
            [
                "Started: " + Time(new DateTime(ticks, DateTimeKind.Utc)),
                "Last sign of life: " + Time(sign) + ", at most a minute before its end",
                "Version: " + (version.Length > 200 ? version[..200] : version).ReplaceLineEndings(" "),
                "Windows ended the process itself, or somebody else did; or the computer went off.",
            ]), folder);
        }
        catch (Exception) { } // another start has it, or nobody can
    }

    // Its end is told already: a crash file of that process, by the number in its name, since it began. That it stood still once is no end, and what it told of one before it neither.
    private static bool HasItsWord(string folder, int id, DateTime began)
    {
        foreach (string file in Directory.GetFiles(folder, "crash-*.txt"))
        {
            if (Path.GetFileName(file).Split('-') is not [_, _, _, _, var its, _] || its != id.ToString(CultureInfo.InvariantCulture) || File.GetLastWriteTimeUtc(file) < began) continue;
            string text = File.ReadAllText(file);
            if (!text.Contains(StandsStill, StringComparison.Ordinal) && !text.Contains(NoWord, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private const string StandsStill = "nothing yet: it stands still", NoWord = "something that left no word (found by the next start)";

    internal static bool Lives(int id, long ticks)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return Math.Abs(process.StartTime.ToUniversalTime().Ticks - ticks) < TimeSpan.TicksPerSecond; // the number alone can be another one's by now
        }
        catch (ArgumentException) { return false; }         // there is none
        catch (InvalidOperationException) { return false; } // it has just ended
        catch (Exception) { return true; }                  // it is there and says nothing
    }

    private static string Time(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";

    /// <summary>At the begin of each turn: who has it, and the number of the last packet.</summary>
    public void Turn(string? where, int packet)
    {
        _where = where;
        _packet = packet;
        Volatile.Write(ref _turns, _turns + 1);
    }

    /// <summary>For tests.</summary>
    internal (string? Where, int Packet, long Turns) Last => (_where, _packet, _turns);

    private void Watch()
    {
        while (!_over.Wait(LooksEach)) Look();
    }

    /// <summary>One look of the thread.</summary>
    internal void Look()
    {
        long now = _clock(), turns = Volatile.Read(ref _turns);
        // A computer that slept, or a program that was held as a whole: this thread did not look either.
        bool slept = now - _looked > 3 * LooksEach;
        _looked = now;
        if (now - _signed >= SignEach)
        {
            _signed = now;
            try { File.SetLastWriteTimeUtc(_mark, DateTime.UtcNow); }
            catch (Exception) { }
        }

        if (turns != _seen || slept || Debugger.IsAttached || Excused())
        {
            (_seen, _since) = (turns, now);
            return;
        }

        if (_told || now - _since < StandsStillFor) return;
        _told = true;
        CrashFile.Write(StandsStill, new CrashFile.Facts(
        [
            FormattableString.Invariant($"No turn has ended for {(now - _since) / 1000} seconds; the client was not ended."),
            "The turn is that of: " + (_where ?? "nobody"),
            "Turns before: " + turns.ToString(CultureInfo.InvariantCulture),
            "Last packet: " + (_packet < 0 ? "none" : "0x" + _packet.ToString("X2", CultureInfo.InvariantCulture)),
            "Version: " + Version,
        ]), _folder);
    }

    private bool Excused()
    {
        try { return _excused(); }
        catch (Exception) { return false; }
    }

    /// <summary>With the ordered end. The mark goes last, so that an end that stands still or breaks off is found too.</summary>
    public void Dispose()
    {
        _over.Set();
        _thread?.Join(1000);
        try { File.Delete(_mark); }
        catch (Exception) { }
    }

    /// <summary>Windows: the thread moves or sizes a window or has a menu of it open, in a loop of Windows' own.</summary>
    internal static unsafe bool IsHeldByTheTitle(uint thread)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var info = new GuiThread { Size = (uint)sizeof(GuiThread) };
        return GetGUIThreadInfo(thread, &info) != 0 && (info.Flags & 0x1E) != 0; // GUI_INMOVESIZE, INMENUMODE, SYSTEMMENUMODE, POPUPMENUMODE
    }

    internal static uint ThisThread => OperatingSystem.IsWindows() ? GetCurrentThreadId() : 0;

    private struct GuiThread
    {
        public uint Size, Flags;
        public nint Active, Focus, Capture, Menu, Moves, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)] private static extern unsafe int GetGUIThreadInfo(uint thread, GuiThread* info);
    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern uint GetCurrentThreadId();
}
