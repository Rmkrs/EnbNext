using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A fault costs one turn of the kernel, and is told.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostFaultTests : IDisposable
{
    private readonly (bool, Action<Exception>?, Action<string, Exception>?, EnbRetailReport.DiagnosticQueue?) _was =
        (EnbSClientPackets.PassFaults, EnbSClientPackets.LogFault, EnbTextureLoader.LoadFailed, EnbRetailReport.DiagnosticManager);
    private readonly List<string> _log = [];
    private int _logins;
    private long _now = 5000;
    private EnbKernel? _kernel;

    public void Dispose()
    {
        _kernel?.Destroy();
        EnbOpenGlD3D8.CompressedMissing = null;
        (EnbSClientPackets.PassFaults, EnbSClientPackets.LogFault, EnbTextureLoader.LoadFailed, EnbRetailReport.DiagnosticManager) = _was;
    }

    private EnbHostFaults Faults(Action? login = null, Func<Exception, bool>? explained = null) => new(_log.Add, login ?? (() => _logins++), explained, () => _now);

    private sealed class System1 : IEnbKernelSystem
    {
        public int Now;
        public bool DealWithMessages() => false;
        public int Milliseconds => Now += 10;
        public void Sleep(int milliseconds) { }
    }

    private sealed class Job(Action run) : EnbKernelTask
    {
        public int Runs, Ends;
        public override int Interval => 0;
        public override bool IsKernels => true;
        public override void Run() { Runs++; run(); }
        public override void Destroy() => Ends++;
    }

    [Fact]
    public void AFaultCostsOneTurnAndTheTasksGoOn()
    {
        var kernel = _kernel = new EnbKernel(new System1());
        bool fails = false;
        var first = new Job(() => { if (fails) throw new InvalidOperationException("made by the test"); });
        var second = new Job(() => { });
        kernel.Add(first);
        kernel.Add(second);
        var faults = Faults();
        Action turn = () => kernel.Tick();
        Assert.True(faults.Run(turn));
        fails = true;
        Assert.False(faults.Run(turn));
        Assert.Equal((2, 1), (first.Runs, second.Runs));        // what stands behind it has its turn in the next
        fails = false;
        Assert.True(faults.Run(turn));
        Assert.Equal((3, 2), (first.Runs, second.Runs));
        Assert.Contains("made by the test", Assert.Single(_log));
        Assert.StartsWith("CONTAINED FAULT 1: System.InvalidOperationException", _log[0]);
    }

    [Fact]
    public void ATaskThatLetGoOfItselfAndThenFailedStillEndsOnce()
    {
        var kernel = _kernel = new EnbKernel(new System1());
        Job? gone = null;
        gone = new Job(() => { kernel.Remove(gone); throw new InvalidOperationException(); });
        var other = new Job(() => { });
        kernel.Add(gone);
        kernel.Add(other);
        var faults = Faults();
        Assert.False(faults.Run(() => kernel.Tick()));
        for (int i = 0; i < 3; i++) Assert.True(faults.Run(() => kernel.Tick()));
        Assert.Equal((1, 1, 3, 1), (gone.Runs, gone.Ends, other.Runs, kernel.Count18));
    }

    [Fact]
    public void EachKindIsToldOnceAndThenByItsNumber()
    {
        var faults = Faults();
        static void One() => throw new InvalidOperationException("one " + Guid.NewGuid()); // another text each time
        static void Two() => throw new InvalidOperationException("two");
        for (int i = 0; i < 100; i++)
        {
            _now += 2000;
            Assert.False(faults.Run(One));
            Assert.True(faults.Run(static () => { }));
            if (i < 2) Assert.False(faults.Run(Two)); // the same type from another place
        }
        Assert.Equal(4, _log.Count);
        Assert.StartsWith("CONTAINED FAULT 1: System.InvalidOperationException: one", _log[0]);
        Assert.StartsWith("CONTAINED FAULT 2: System.InvalidOperationException: two", _log[1]);
        Assert.Equal(["CONTAINED FAULT 1: 10 times", "CONTAINED FAULT 1: 100 times"], _log[2..]);
        Assert.False(faults.Run(static () => throw new IOException("three")));
        static void Either(bool first)
        {
            if (first) throw new IOException("four");
            throw new IOException("five"); // another place in the same method
        }
        foreach (bool first in (bool[])[true, false]) Assert.False(faults.Run(() => Either(first)));
        faults.TellNumbers();
        Assert.Equal(["CONTAINED FAULT 1: 100 times in all", "CONTAINED FAULT 2: 2 times in all"], _log[7..]);
        Assert.Equal(0, _logins);
    }

    [Fact]
    public void ThereIsAnEndOfTheKinds()
    {
        var faults = Faults();
        // Each depth has other frames: the four on top are the same from the fourth on, so each is thrown by a type of its own.
        for (int i = 0; i < EnbHostFaults.Kinds + 50; i++)
        {
            _now += 2000;
            var fault = (Exception)Activator.CreateInstance(Nested(i))!;
            Assert.False(faults.Run(() => throw fault));
        }
        Assert.Equal(EnbHostFaults.Kinds + 1, _log.Count);
        Assert.Contains("not told any more", _log[^1]);
    }

    private sealed class Kind<T> : Exception;
    private static Type Nested(int i)
    {
        var type = typeof(int);
        for (int bit = 0; bit < 8; bit++) type = (i >> bit & 1) == 0 ? typeof(List<>).MakeGenericType(type) : typeof(HashSet<>).MakeGenericType(type);
        return typeof(Kind<>).MakeGenericType(type);
    }

    /// <summary>Milliseconds from one fault to the next, how many, and whether the login comes; between two of them a turn goes well.</summary>
    [Theory]
    [InlineData(33, 92, 1)]         // every second picture, for ever
    [InlineData(33, 90, 0)]         // not yet three seconds
    [InlineData(100, 31, 1)]        // ten a second
    [InlineData(110, 300, 0)]       // fewer
    [InlineData(1, 500, 0)]         // very many in a moment, and then no more
    [InlineData(1001, 300, 0)]
    public void ManyForThreeSecondsGoBackToTheLogin(int apart, int count, int logins)
    {
        var faults = Faults();
        for (int i = 0; i < count; i++)
        {
            Assert.False(faults.Run(static () => throw new InvalidOperationException()));
            Assert.True(faults.Run(static () => { }));
            _now += apart;
        }
        Assert.Equal(logins, _logins);
        Assert.Equal(logins, _log.Count(l => l.Contains("returning to the login")));
        // As many in a moment, and long afterwards again: two moments, and no trouble that goes on.
        for (int burst = 0; burst < 2; burst++)
        {
            _now += 100000;
            for (int i = 0; i < 2 * EnbHostFaults.Many; i++) faults.Run(static () => throw new InvalidOperationException());
        }
        Assert.Equal(logins, _logins);
        // One, long afterwards, is one.
        _now += 100000;
        faults.Run(static () => throw new InvalidOperationException());
        Assert.Equal(logins, _logins);
    }

    [Fact]
    public void AWayBackThatFailsIsToldAndTriedAgain()
    {
        var faults = Faults(() => { _logins++; throw new IOException("no way"); });
        for (int i = 0; i < 62; i++)
        {
            _now += 100;
            faults.Run(static () => throw new InvalidOperationException());
        }
        Assert.Equal(2, _logins);
        Assert.Equal(2, _log.Count(l => l.StartsWith("FAULT RECOVERY STEP FAILED", StringComparison.Ordinal) && l.Contains("no way")));
    }

    [Fact]
    public void ALostDeviceIsNoFaultAndALogThatFailsIsNone()
    {
        var faults = Faults(explained: f => f is TimeoutException);
        for (int i = 0; i < 100; i++)
        {
            _now += 100;
            Assert.False(faults.Run(static () => throw new TimeoutException()));
        }
        Assert.Empty(_log);
        Assert.Equal(0, _logins);
        var silent = new EnbHostFaults(static _ => throw new IOException(), () => _logins++, null, () => _now += 100);
        for (int i = 0; i < 31; i++) Assert.False(silent.Run(static () => throw new InvalidOperationException()));
        Assert.Equal(1, _logins);
    }

    [Fact]
    public void ATurnThatGoesWellMakesNothing()
    {
        var faults = Faults();
        Action turn = static () => { };
        faults.Run(turn);
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => faults.Run(turn));
    }

    [Fact]
    public void WhatThePortTellsByItselfReachesTheLog()
    {
        var faults = Faults();
        EnbSClientPackets.PassFaults = true;
        faults.Listen(logs: false);
        Assert.False(EnbSClientPackets.PassFaults);
        Assert.Null(EnbRetailReport.DiagnosticManager);
        EnbSClientPackets.LogFault!(new InvalidOperationException("one"));
        EnbTextureLoader.LoadFailed!("a.tga", new IOException("two"));
        var proxy = new EnbProxy(false, false, null!) { Fault = faults.NetworkFailed };
        proxy.Fault(new IOException("three"));
        Assert.Equal(3, _log.Count);
        Assert.Contains("one", _log[0]);
        Assert.Contains("a.tga", _log[1]);
        Assert.Contains("two", _log[1]);
        Assert.Contains("three", _log[2]);
        EnbOpenGlD3D8.CompressedMissing!();
        Assert.Contains("no compressed textures", _log[3]);
        // A sound that cannot be played, from a thread of the sound: once, however often it is tried.
        for (int i = 0; i < 3; i++) EnbProblemReports.Report("Sound file", "b.mp3 is broken");
        EnbProblemReports.Report("Sound file", "c.mp3 is broken");
        Assert.Equal(["PROBLEM (Sound file): b.mp3 is broken", "PROBLEM (Sound file): c.mp3 is broken"], _log[4..].Select(static line => line[line.IndexOf("PROBLEM", StringComparison.Ordinal)..]));
        EnbHostFaults.ListenNoMore();
        Assert.True(EnbSClientPackets.LogFault is null && EnbTextureLoader.LoadFailed is null && EnbRetailReport.DiagnosticManager is null && EnbOpenGlD3D8.CompressedMissing is null && EnbProblemReports.Told is null);
    }

    [Fact]
    public void ReportsAreToldOnceForEachPlaceAndMakeNothingAfterThat()
    {
        Faults().Listen(logs: true);
        EnbRetailReport.ReportAssertionFailure(0x00B70000, 0x00B6FAA8, 0x4A);
        EnbRetailReport.ReportAssertionFailure(0x00B70000, 0x00B6FAA8, 0x4A);
        EnbRetailReport.ReportAssertionFailure(0x00B70000, 0x00B6FAA8, 0x4B);
        Assert.Equal(2, _log.Count);
        Assert.Contains("00B6FAA8:74,", _log[0]);
        byte[] name = [.. "A Player\0"u8];
        EnbRetailReport.LogErrorMessage(1, 2, 3, 4, 5, name);
        Assert.DoesNotContain("Player", _log[2]);
        Assert.Contains("argument a text", _log[2]);
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => EnbRetailReport.ReportAssertionFailure(0x00B70000, 0x00B6FAA8, 0x4A));
        for (int i = 0; i < 5000; i++) EnbRetailReport.ReportAssertionFailure(0x00B70000, 0x00B6FAA8, 10000 + i);
        Assert.Equal(1000, _log.Count);         // and no more
    }
}
