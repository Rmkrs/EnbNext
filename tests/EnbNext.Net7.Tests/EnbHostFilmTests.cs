using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

/// <summary>The host's films under retail's task of the films (<see cref="EnbFilmTask"/>). Nothing audible: the films are the tests' own.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostFilmTests : IDisposable
{
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly List<string> _did = [], _log = [];
    private readonly EnbKernel _kernel;

    public EnbHostFilmTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        _kernel = new EnbKernel(new Clock()) { Draws0D = true };
    }

    public void Dispose()
    {
        _kernel.Destroy();
        EnbInputHandlers.State = _state;
    }

    private sealed class Clock : IEnbKernelSystem
    {
        private int _now = 1000;
        public bool DealWithMessages() => false;
        public int Milliseconds => ++_now;
        public void Sleep(int milliseconds) => _now += milliseconds;
    }

    private sealed class Film(string name, int turns, List<string> did) : IEnbHostFilm
    {
        public Action? OnStep, OnRender;
        private int _left = turns;
        public bool Step() { did.Add(name + " step"); OnStep?.Invoke(); return _left-- > 0; }
        public void Render() { did.Add(name + " render"); OnRender?.Invoke(); }
        public void LeaveCard(bool lost) => did.Add(name + (lost ? " lost" : " leaves"));
        public void OnCard() => did.Add(name + " back");
        public void Dispose() => did.Add(name + " end");
    }

    private sealed class Login(List<string> did) : EnbKernelTask
    {
        public override bool ComeToFront() => true;
        public override int Interval => 500;
        public override bool IsKernels => false;
        public override void BeforeRun() => did.Add("login"); // only in front; behind a film it has its turns too, as in retail
    }

    private (EnbFilmTask Task, EnbHostFilms Player) Start(params Func<IEnbHostFilm?>[] films)
    {
        var player = new EnbHostFilms(name => films[int.Parse(name, System.Globalization.CultureInfo.InvariantCulture)](), _log.Add);
        var task = new EnbFilmTask(player);
        for (int i = 0; i < films.Length; i++) task.Add(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _kernel.Add(task);
        _kernel.Add(new EnbMenuTask(() => { _did.Add("behind"); return new Login(_did); }));
        return (task, player);
    }

    private void Turns(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _kernel.ProcessMessages();
            _kernel.Tick();
            if (_kernel.Front04 is EnbFilmTask films) films.Render(); // there is no device here, so the kernel draws nothing
        }
    }

    private static void Press(ushort key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        EnbInputHandlers.PutEvent(ref e);
    }

    [Fact]
    public void OneBehindTheOtherThenTheLogin()
    {
        var (task, player) = Start(() => new Film("a", 1, _did), () => null, () => new Film("b", 0, _did), () => new Film("c", 1, _did));
        Assert.Same(task, _kernel.Front04);
        Assert.True(player.Playing);
        Assert.Equal(500, task.Interval); // no device: two turns a second, as for the login
        Turns(1);
        Assert.Equal(["behind", "a step", "a render"], _did); // the login is made at once, behind the first film (0076BD70): it is there when they are over
        Assert.False(_kernel.Front04 is Login);
        Turns(1);
        Assert.True(player.IsOver && player.Playing); // its last picture is there until the next one
        Turns(5);
        Assert.Equal(["behind", "a step", "a render", "a step", "a render", "a end", "b step", "b render", "b end", "c step", "c render", "c step", "c render", "c end", "login"], _did);
        Assert.False(player.Playing);
        Assert.IsType<Login>(_kernel.Front04);
        Assert.Null(task.Kernel04);
        Assert.Empty(_log);
    }

    [Fact]
    public void AFilmThatFailsIsOver()
    {
        Start(() => throw new IOException("no codec"), () => new Film("a", 5, _did) { OnStep = () => throw new InvalidOperationException("bad picture") }, () => new Film("b", 5, _did));
        Turns(2);
        Assert.Equal(["behind", "a step", "a end", "b step", "b render"], _did);
        Assert.Equal(2, _log.Count);
        Assert.Contains("no codec", _log[0]);
        Assert.Contains("bad picture", _log[1]);
    }

    [Fact]
    public void AFilmWhosePictureFailsIsOver()
    {
        var (_, player) = Start(() => new Film("a", 5, _did) { OnRender = () => throw new InvalidOperationException("no picture") }, () => new Film("b", 5, _did));
        Turns(1);
        Assert.False(player.Playing);
        Assert.Contains("no picture", Assert.Single(_log));
        Turns(1);
        Assert.Equal(["behind", "a step", "a render", "a end", "b step", "b render"], _did);
    }

    [Fact]
    public void WhenTheLoginCannotBeMadeItIsTriedAgain()
    {
        int tries = 0;
        var menu = new EnbMenuTask(() => ++tries < 3 ? throw new InvalidOperationException() : new Login(_did));
        _kernel.Add(menu);
        for (int i = 0; i < 2; i++) Assert.Throws<InvalidOperationException>(() => Turns(1));
        Assert.Same(menu, _kernel.Front04);
        Turns(1);
        Assert.IsType<Login>(_kernel.Front04);
    }

    [Fact]
    public void TheEndOfTheClientEndsTheFilm()
    {
        var (_, player) = Start(() => new Film("a", 5, _did), () => new Film("b", 5, _did));
        Turns(1);
        _kernel.Ends0C = true;
        player.Close(); // the host's, before the kernel's end: retail's task keeps the front while a film is there (0076C1C0)
        Assert.Equal(["behind", "a step", "a render", "a end"], _did);
        Assert.False(player.Playing);
    }

    [Fact]
    public void ItsPicturesAndTheCardAreTheFilmsThatPlays()
    {
        var (_, player) = Start(() => new Film("a", 1, _did), () => new Film("b", 5, _did));
        Turns(1);
        _did.Clear();
        player.Draw();
        player.OnCard.Suspend(false);
        player.OnCard.Resume();
        player.OnCard.Suspend(true);
        Assert.Equal(["a render", "a leaves", "a back", "a lost"], _did);
        _did.Clear();
        player.Open("1");
        Assert.Equal(["a end"], _did); // the one before goes first
        player.Close();
        _did.Clear();
        player.Draw();
        player.Step();
        player.OnCard.Suspend(false);
        Assert.Empty(_did);
    }

    /// <summary>Windows has the process of the codec apart from EnbNext, and a player who had turned EnbNext down heard the next film loud. The film has the level and the mute of EnbNext from its first sound on, and no other number is in it.</summary>
    [Fact]
    public void AFilmIsAsLoudAsTheProgram()
    {
        (float, bool)? program = (0.25f, false);
        bool quiet = false;
        long now = 0;
        int asked = 0;
        var volume = new NextFilmVolume(() => { asked++; return program; }, () => quiet, () => now);
        Assert.Equal((0x2000, false), volume.Now());
        program = (0.5f, true);
        now = 49;
        Assert.Equal((0x2000, false), volume.Now());
        Assert.Equal(1, asked);
        now = 50;
        Assert.Equal((0x4000, true), volume.Now());
        program = null; // Windows has no answer: as before
        now = 200;
        Assert.Equal((0x4000, true), volume.Now());
        program = (1f, false);
        now = 300;
        Assert.Equal((0x8000, false), volume.Now());
        quiet = true;
        Assert.Equal((0x8000, true), volume.Now());

        var to = new byte[4];
        Assert.Equal("P", Said(0x4000, 0x4000, false));
        Assert.Equal("M", Said(0x4000, 0x4000, true));
        Assert.Equal("V\u0034\u0012P", Said(0x4000, 0x1234, false));
        string Said(int before, int level, bool muted) => System.Text.Encoding.Latin1.GetString(to, 0, RetailBinkDecoder.Command(to, before, level, muted));
    }

    // ---- a film of the game

    private sealed class Decoder(int frames) : IEnbRetailVideoDecoder
    {
        public readonly ManualResetEventSlim Go = new(true), Waits = new();
        public bool Ended;
        private uint _at;
        public EnbRetailVideoFrame Poll()
        {
            Waits.Set();
            Go.Wait();
            return _at == frames ? new(8, 8, _at, (uint)frames, 15, 1, null, true) : new(8, 8, ++_at, (uint)frames, 15, 1, new byte[8 * 8 * 2]) { PixelRevision = _at };
        }
        public void Dispose() => Ended = true;
    }

    private sealed class Font : IEnbVideoFont
    {
        public (EnbNext.Assets.EnbTextureImage Texture, int MeasuredWidth) Build(string? text, uint color) => throw new NotSupportedException("There are no subtitles here.");
        public void Dispose() { }
    }

    // A card that has always drawn everything already.
    private static readonly unsafe EnbGlApi Gl = new(new(EnbGlProfileType.OpenGLES, 3, 0), static name => name switch
    {
        "glFenceSync" => (nint)(delegate* unmanaged<int, int, nint>)&Fence,
        "glClientWaitSync" => (nint)(delegate* unmanaged<nint, int, ulong, int>)&Wait,
        "glGetError" => (nint)(delegate* unmanaged<int>)&NoError,
        _ => EnbOpenGlDX8NoAllocationTests.Resolve(name),
    });
    [System.Runtime.InteropServices.UnmanagedCallersOnly] private static int NoError() => 0;
    [System.Runtime.InteropServices.UnmanagedCallersOnly] private static nint Fence(int condition, int flags) => 1;
    [System.Runtime.InteropServices.UnmanagedCallersOnly] private static int Wait(nint fence, int flags, ulong time) => 0x911A;
    private uint _now = 1;
    private int _glAsked;
    private EnbVideoRenderer _renderer = null!;

    private (EnbHostVideo Film, Decoder Decoder, EnbRetailVideoRuntime Runtime) Video(int frames, Func<EnbRetailVideoEntry, IEnbRetailVideoDecoder?>? open = null)
    {
        var decoder = new Decoder(frames);
        var runtime = new EnbRetailVideoRuntime([new("one")], open ?? (_ => decoder), _ => []);
        _renderer = new EnbVideoRenderer(() => new Font());
        return (new EnbHostVideo(runtime, _renderer, () => { _glAsked++; return Gl; }, () => (640, 480), () => { _did.Add("stop"); decoder.Go.Set(); }, () => _now, _log.Add), decoder, runtime);
    }

    // Until the reading that is under way is done; each turn begins the next.
    private static bool Steps(EnbHostVideo film, Func<bool> until)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (!until())
        {
            if (!film.Step()) return false;
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(30));
            Thread.Sleep(1);
        }
        return true;
    }

    [Fact]
    public void AFilmPlaysToItsEndAndATurnNeverWaitsForAPicture()
    {
        var (film, decoder, runtime) = Video(3);
        decoder.Go.Reset();
        for (int i = 0; i < 5; i++) Assert.True(film.Step()); // the first picture is not there yet
        Assert.Null(runtime.Frame);
        film.Render();
        decoder.Go.Set();
        Assert.True(Steps(film, () => runtime.Frame is { CurrentFrame: 2 }));
        film.Render();
        Assert.False(Steps(film, () => false));
        Assert.True(decoder.Ended);
        film.Dispose();
        Assert.Empty(_log);
        Assert.Equal(["stop"], _did);
    }

    [Fact]
    public void AFilmThatCannotBeReadIsToldAndOver()
    {
        var (film, _, _) = Video(1, _ => throw new IOException("no such film"));
        Assert.False(Steps(film, () => false));
        Assert.Equal(["Video playback: no such film"], _log);
        film.Dispose();
    }

    [Fact]
    public void WhatFailedIsToldOnceAndTheFilmGoesOn()
    {
        var runtime = new EnbRetailVideoRuntime([new("one")], _ => new Decoder(1_000_000), _ => throw new IOException("no subtitles"));
        var film = new EnbHostVideo(runtime, new EnbVideoRenderer(() => new Font()), () => Gl, () => (640, 480), () => { }, () => _now, _log.Add);
        Assert.True(Steps(film, () => runtime.Frame is { CurrentFrame: > 3 }));
        Assert.Equal(["Video playback: no subtitles"], _log);
        film.Dispose();
    }

    [Fact]
    public void TheEndDoesNotWaitForAPictureThatNeverComes()
    {
        var (film, decoder, _) = Video(3);
        decoder.Go.Reset();
        film.Step();
        Assert.True(decoder.Waits.Wait(TimeSpan.FromSeconds(30))); // the reading is under way
        film.Dispose(); // it is stopped first
        Assert.True(decoder.Ended);
    }

    [Fact]
    public void TheCardMayGoAndComeBackMeanwhile()
    {
        var (film, _, runtime) = Video(1_000_000);
        film.LeaveCard(false); // it was not there yet
        film.Render();
        Assert.Equal((0, 0), (_glAsked, _renderer.FramesDrawn));
        Assert.True(Steps(film, () => runtime.Frame is { CurrentFrame: > 1 })); // the turn before gave the renderer the first
        Assert.Equal(1, _glAsked); // it came onto the card once, by itself
        film.OnCard();
        Assert.Equal(1, _glAsked);
        film.Render();
        Assert.Equal((2, 1, null), (_glAsked, _renderer.FramesDrawn, _renderer.Failure));
        film.LeaveCard(true); // a lost card is not asked for anything
        film.LeaveCard(true);
        film.LeaveCard(false);
        film.Render(); // on nothing
        Assert.Equal((2, 1), (_glAsked, _renderer.FramesDrawn));
        film.OnCard();
        film.Render();
        Assert.Equal((4, 2, null), (_glAsked, _renderer.FramesDrawn, _renderer.Failure));
        film.LeaveCard(false); // here it is asked to let go
        Assert.Equal((5, 0), (_glAsked, _renderer.TextureCount));
        uint at = runtime.Frame!.CurrentFrame;
        Assert.True(Steps(film, () => runtime.Frame!.CurrentFrame > at)); // and the next turn puts it there again
        Assert.Equal(6, _glAsked);
        film.Dispose();
        Assert.Equal(7, _glAsked);
        Assert.Empty(_log);
    }
}

/// <summary>A picture of a film between two frames of the client, on the graphics card.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbHostFilmRealDriverTests(EnbRealDriver driver)
{
    [RealDriverFact]
    public void TheClientDrawsBehindAFilmAsBefore() => driver.Run(s =>
    {
        var texture = s.Texture(2, 2, EnbOpenGlDX8Texture.A8R8G8B8, [0, 0, 255, 255, 0, 255, 0, 255, 255, 0, 0, 255, 255, 255, 255, 255]);
        void Prepare()
        {
            s.State(0x1B, 1); // blended
            s.State(0x13, 5);
            s.State(0x14, 6);
            s.State(0x16, 1); // no culling
            s.ShowTexture(texture);
        }
        void World()
        {
            s.Rect(10, 10, 90, 90, 0.5f, 0x80FFFFFF);
            s.Rect(40, 40, 140, 120, 0.6f, 0xFFFFFFFF); // behind the first where they meet
        }
        Prepare();
        s.Device.Clear(7, 0xFF102030, 1f, 0);
        World();
        var before = s.Window();
        var renderer = new EnbVideoRenderer(() => throw new NotSupportedException());
        renderer.InitializeGl(s.Gl);
        byte[] green = new byte[16 * 16 * 2];
        for (int i = 0; i < green.Length; i += 2) (green[i], green[i + 1]) = (0xE0, 0x07);
        renderer.SetFrame(new(16, 16, 1, 1, 15, 1, green), null);
        int array = s.Gl.GenVertexArray();
        s.Gl.BindVertexArray(array);
        s.Device.DrawPlain(s.Gl, gl =>
        {
            renderer.RenderGl(gl, 0, s.Width, s.Height);
            gl.BindVertexArray(0);
        });
        s.Gl.GetIntegerv(0x85B5, out int arrayBehind);
        Assert.Equal(array, arrayBehind);
        s.Gl.BindVertexArray(0);
        s.Gl.DeleteVertexArray(array);
        Assert.Null(renderer.Failure);
        var film = s.Window();
        Assert.Equal(0x00FF00u, film[s.Width / 2, s.Height / 2] & 0xFFFFFF);
        s.Device.Clear(7, 0xFF102030, 1f, 0);
        World(); // no state is set anew: the client believes that they are all there
        s.CheckErrors("behind the film");
        var after = s.Window();
        for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) if (before[x, y] != after[x, y]) Assert.Fail($"{x}, {y}: {before[x, y]:X8} was, {after[x, y]:X8} is");
        renderer.DeinitializeGl(s.Gl);
        s.Device.SetTexture(0, null);
        texture.Release();
    });
}
