using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.App;

/// <summary>Where a fault of the ported client ends: at one turn of the kernel. It costs that turn and is told to the session log, each kind whole once and then by its number; when there are as many as ten a second for three seconds, whatever turns go well between them, the client goes back to the login. A packet whose handler throws is dropped by the port itself, a
/// texture that cannot be read is the missing one, a job of the network comes again: those are only told here. What nobody catches ends the process, and <see cref="CrashFile"/> tells of it.</summary> <param name="log">The session log. Nothing on the way of a frame may throw: if it does, that is swallowed.</param> <param name="backToLogin">On the frame's thread, between
/// two turns.</param> <param name="explained">A fault that has its own way back (a lost device).</param> <param name="clock">Milliseconds.</param>
internal sealed class EnbHostFaults(Action<string> log, Action backToLogin, Func<Exception, bool>? explained = null, Func<long>? clock = null)
{
    internal const int Many = 30, ManyMilliseconds = 3000, Rest = 1000, Kinds = 200;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    // The times of the last ones, round and round.
    private readonly long[] _times = new long[Many];
    private int _next, _count;
    private long _since, _last;
    // Each kind (what it is and where it was thrown), with its number and how often it came.
    private readonly Dictionary<string, (int Number, long Times)> _kinds = [];

    /// <summary>One turn. False: it failed, wholly or in part; the loop goes on.</summary>
    public bool Run(Action turn)
    {
        try
        {
            turn();
            return true;
        }
        catch (Exception fault)
        {
            Contain(fault);
            return false;
        }
    }

    private void Contain(Exception fault)
    {
        if (explained?.Invoke(fault) == true) return;
        Tell(fault);
        long now = _clock();
        if (_count == 0 || now - _last > Rest) // the trouble begins
        {
            _count = 0;
            _since = now;
        }
        _last = now;
        _times[_next] = now;
        _next = (_next + 1) % Many;
        // The place that is written next has the oldest one.
        _count++;
        if (now - _times[_next] > ManyMilliseconds || now - _since < ManyMilliseconds) return;
        Say($"CONTAINED FAULT: {_count} in {now - _since} ms; returning to the login screen.");
        _count = 0;
        try { backToLogin(); }
        catch (Exception ex) { Say("FAULT RECOVERY STEP FAILED: " + ex); }      // and three seconds later once more
    }

    private void Tell(Exception fault)
    {
        string kind = KindOf(fault);
        if (!_kinds.TryGetValue(kind, out var known))
        {
            if (_kinds.Count == Kinds) return;
            _kinds[kind] = known = (_kinds.Count + 1, 1);
            Say($"CONTAINED FAULT {known.Number}: {fault}");
            if (_kinds.Count == Kinds) Say("CONTAINED FAULT: other kinds are not told any more.");
            return;
        }
        long times = known.Times + 1;
        _kinds[kind] = known with { Times = times };
        long power = 10;
        while (power < times) power *= 10;
        if (power == times) Say($"CONTAINED FAULT {known.Number}: {times} times");
    }

    /// <summary>At the end of the client: how often each kind that came more than once has come.</summary>
    public void TellNumbers()
    {
        foreach (var (number, times) in _kinds.Values)
            if (times > 1) Say($"CONTAINED FAULT {number}: {times} times in all");
    }

    // Not its text, which can have another number each time.
    private static string KindOf(Exception fault)
    {
        var kind = new System.Text.StringBuilder(fault.GetType().FullName);
        var trace = new System.Diagnostics.StackTrace(fault, false);
        for (int i = 0; i < Math.Min(trace.FrameCount, 4); i++)
            if (trace.GetFrame(i) is { } frame) kind.Append(' ').Append(frame.GetMethod()?.DeclaringType?.FullName).Append('.').Append(frame.GetMethod()?.Name).Append('+').Append(frame.GetILOffset());
        return kind.ToString();
    }

    private void Say(string text)
    {
        try { log(text); }
        catch (Exception) { }           // the log must never become the next fault
    }

    /// <summary>What the port tells by itself comes here. With <paramref name="logs"/> (--logs) also what retail reports, each place once; without it nothing is made for a report.</summary>
    public void Listen(bool logs)
    {
        EnbSClientPackets.PassFaults = false;
        EnbSClientPackets.LogFault = fault => Say("The handler of a packet failed: " + fault);
        EnbTextureLoader.LoadFailed = (name, fault) => Say($"The texture {name} could not be loaded: {fault}");
        Engine.EnbOpenGlD3D8.CompressedMissing = () => Say("The graphics driver has no compressed textures (DXT); every texture takes four to eight times the memory.");
        Engine.EnbProblemReports.Told = (what, detail) => Say($"PROBLEM ({what}): {detail}");
        EnbRetailReport.DiagnosticManager = logs ? new Reports(Say).Take : null;
    }

    /// <summary>For the host of the network (EnbProxy.Fault), from its threads: the job comes again.</summary>
    public void NetworkFailed(Exception fault) => Say("A job of the network failed: " + fault);

    public static void ListenNoMore()
    {
        EnbSClientPackets.LogFault = null;
        EnbTextureLoader.LoadFailed = null;
        Engine.EnbOpenGlD3D8.CompressedMissing = null;
        Engine.EnbProblemReports.Told = null;
        EnbRetailReport.DiagnosticManager = null;
    }

    /// <summary>Retail's reports, which it makes in many places in each frame: one line for each place, with the addresses of its texts in client.exe. A text of the game's (it can be the name of a player) is not told.</summary>
    private sealed class Reports(Action<string> say)
    {
        private const int Most = 1000;
        private readonly HashSet<(uint, int, uint)> _told = [];

        // From any thread.
        public void Take(uint channel, uint tag, uint file, int line, uint format, EnbReportArgument argument)
        {
            lock (_told)
                if (_told.Count == Most || !_told.Add((file, line, format))) return;
            say($"retail reports {file:X8}:{line}, format {format:X8}, argument {(argument.Text is null ? argument.Address.ToString("X8") : "a text")}, channel {channel:X8}, tag {tag:X8}");
        }
    }
}
