using System.Globalization;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The picture at the start of the client, the films, and the task that brings the login.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStartTaskTests : IDisposable
{
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly Player _player = new();
    private readonly Clock _clock = new();
    private uint _now = 1000;

    public EnbStartTaskTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds();
    }

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        EnbTimerOrigin.Reset();
        EnbInputHandlers.State = _state;
        EnbRetailReport.DiagnosticManager = _reports;
    }

    private sealed class Clock : IEnbKernelSystem
    {
        public bool DealWithMessages() => false;
        public int Milliseconds { get; private set; } = 1000;
        public void Sleep(int milliseconds) => Milliseconds += milliseconds;
    }

    private sealed class Player : IEnbFilmPlayer
    {
        public readonly List<string> Log = [];
        public bool IsOver { get; set; } = true;
        public void Open(string name) { Log.Add(name); IsOver = false; }
        public void Step() => Log.Add("step");
        public void Draw() => Log.Add("draw");
        public void Close() { Log.Add("close"); IsOver = true; }
    }

    private sealed class Login : EnbKernelTask
    {
        public int Turns;
        public override int Interval => 0;
        public override bool IsKernels => true;
        public override bool ComeToFront() => true;
        public override void Run() => Turns++;
    }

    private static void Key(ushort key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        EnbInputHandlers.State!.Put(ref e);
    }

    /// <summary>One film after the other, then the next task; the task is in front as long as there is one.</summary>
    [Fact]
    public void TheFilmsOneAfterTheOther()
    {
        var kernel = new EnbKernel(_clock);
        var films = new EnbFilmTask(_player);
        Assert.Equal("..//data//client//mixfiles//eb_sizzle.bik", EnbFilmTask.First);
        films.Add("one");
        films.Add("two");
        films.Add(null);
        Assert.Equal([0x57], _lines);
        var next = new Login();
        Assert.True(kernel.Add(films) && kernel.Add(next));
        Assert.Same(films, kernel.Front04);
        Assert.Equal(["one"], _player.Log);
        Assert.Equal(500, films.Interval);          // no picture: twice a second
        Assert.False(kernel.BringToFront(next));
        kernel.Tick();
        Assert.Equal(["one"], _player.Log);
        _player.IsOver = true;
        Assert.False(films.LeaveFront());
        films.Run();
        Assert.Equal(["one", "close", "two"], _player.Log);
        _player.IsOver = true;
        films.Run();
        Assert.Equal((1, next), (kernel.Count18, kernel.Front04));
        Assert.True(films.LeaveFront());
        Assert.Equal(["one", "close", "two", "close"], _player.Log); // the task lets go of its player
    }

    /// <summary>A key ends the film, but not in its first three seconds, and not one that is let go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyEndsIt() => Rig.With(_ =>
    {
        EnbInputHandlers.State = new EnbInputState();
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds();
        var kernel = new EnbKernel(_clock) { Draws0D = true };
        var films = new EnbFilmTask(_player);
        films.Add("one");
        kernel.Add(films);
        kernel.Add(new Login());
        _now += 5000;
        Key(0x20);
        films.BeforeRun();              // no picture was there yet
        Assert.False(_player.IsOver);
        Assert.False(EnbInputHandlers.PeekEvent(out var none));
        kernel.DeviceReady0E = true;
        Assert.Equal(0, films.Interval);
        films.Render();
        Assert.Equal(["one", "step", "draw"], _player.Log);
        _now += 2999;
        films.Render();
        Key(0x20);
        films.BeforeRun();
        Assert.False(_player.IsOver);
        _now += 1;
        Key(0x20, 0x1000);
        films.BeforeRun();
        Assert.False(_player.IsOver);
        Key(0x20);
        films.BeforeRun();
        Assert.True(_player.IsOver);
        Assert.Same(films, kernel.Front04);         // it goes with its next turn
        _player.Log.Clear();
        films.Render();
        Assert.Empty(_player.Log);              // over: no picture
        films.Run();
        Assert.NotSame(films, kernel.Front04);
        _player.Log.Clear();
        films.Render();
        Assert.Empty(_player.Log);
        kernel.Destroy();
    });

    [Fact]
    public void TheLoginComesByItself()
    {
        var kernel = new EnbKernel(_clock);
        var login = new Login();
        int made = 0;
        var menu = new EnbMenuTask(() => { made++; return login; });
        kernel.Add(menu);
        var other = new Login();
        kernel.Add(other);              // the next in the line: not he comes to the front
        Assert.Same(menu, kernel.Front04);
        Assert.False(menu.LeaveFront());
        Assert.Equal(0, menu.Interval);
        kernel.Tick();
        Assert.Equal((1, 2, login), (made, kernel.Count18, kernel.Front04));
        Assert.True(menu.IsKernels && new EnbFilmTask(_player).IsKernels);
    }

    /// <summary>Seven pictures, one for each second in turn, and the one behind a session; each is drawn twice, and nothing stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void ThePicture() => Rig.With(rig =>
    {
        Assert.Equal(["install00a", "install01a", "install06a", "install00a"], new long[] { 0, 1, 6, 7 }.Select(EnbSplashScreen.ModelAt));
        for (int i = 0; i < 7; i++)
        {
            var one = new EnbSplashScreen(false, i);
            Assert.Equal($"install{i.ToString("00", CultureInfo.InvariantCulture)}a", one.Model08!.GetName(), ignoreCase: true);
            Assert.NotNull(one.Model08.PeekScene());
            one.Release();
        }

        rig.Assets.AutoLoad = false;
        var splash = new EnbSplashScreen(true, 3);
        Assert.True(rig.Assets.AutoLoad);
        Assert.Equal("starmap00a", splash.Model08!.GetName(), ignoreCase: true);
        int frame = EnbWW3D.FrameCount;
        splash.Render();
        Assert.Equal(frame + 2, EnbWW3D.FrameCount);
        var model = splash.Model08;
        model.AddRef();
        splash.Release();
        Assert.Equal((1, null), (model.RefCount, model.PeekScene()));
        model.ReleaseRef();
        for (int i = 0; i < 10; i++) EnbSplashScreen.Show(true);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 100; i++) EnbSplashScreen.Show(true);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    });

    /// <summary>RunClient looks for moviescript1.txt (005274A1) and makes a task for scripted films when it is there: the installed game has none, so there is none here.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NoScriptOfFilmsIsInstalled() => Rig.With(rig =>
    {
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(rig.Files, "dynawin.ini"));
        Assert.False(ini.LoadFile(rig.Files, "moviescript1.txt"));
    });
}
