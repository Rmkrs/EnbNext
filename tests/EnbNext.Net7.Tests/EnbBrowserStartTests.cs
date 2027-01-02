using System.Collections.Concurrent;
using System.Diagnostics;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The first page of the browser: its files come on a thread of their own, and the client goes on meanwhile. The browser itself is not started here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBrowserStartTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-browser-start-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(8), Quick = TimeSpan.FromSeconds(4);
    private static readonly Uri s_page = new("https://example.invalid/first");

    /// <summary>The browser of the program, whose files take their time.</summary>
    private sealed class Source : IEnbPageSource, IDisposable
    {
        private readonly SdlBrowserSnapshots _layers = new();
        private readonly ConcurrentQueue<Action> _said = new();
        public readonly ManualResetEventSlim There = new();
        public readonly CefBrowserService Service;
        public int Loads;
        public volatile bool Left;
        public Exception? Fault;

        public Source() => Service = new CefBrowserService(null!, _layers, _said.Enqueue)
        {
            OwnsText = false,
            Load = end =>
            {
                Interlocked.Increment(ref Loads);
                try { There.Wait(Slow, end); }
                catch (OperationCanceledException) { Left = true; throw; }
                throw Fault ?? new IOException("no browser in a test");
            },
        };

        public IEnbInventoryBrowser Create(Uri page, string profile, string query, bool clear = false) => Service.Create(page, profile, query, clear: clear);
        public Action? FocusTaken { set => Service.FocusTaken = value; }
        public bool Starts => Service.Starts;
        public Action<string, string>? Made { set => Service.Made = value; }
        public double Scale => 1;
        public bool Any => !_layers.Empty;
        public bool Over => false;
        public bool Hidden { set => Service.Hidden = value; }
        public void Draw(EnbGlApi gl, int width, int height) { }
        public void LeaveCard(bool lost) => _layers.ReleaseGpu(lost);
        public bool Handle(in SDL_Event e) => Service.Handle(e);
        public void Pump()
        {
            Service.Pump();
            while (_said.TryDequeue(out var one)) one();
        }
        public bool Close(TimeSpan limit) => Service.Close(limit);
        public void Dispose() => There.Set();
    }

    private static void Until(Func<bool> what)
    {
        for (var since = Stopwatch.StartNew(); !what(); Thread.Sleep(1)) Assert.True(since.Elapsed < TimeSpan.FromSeconds(30));
    }

    private static SDL_Event Escape(SDL_EventType type) => new() { key = new SDL_KeyboardEvent { type = type, scancode = SDL_Scancode.SDL_SCANCODE_ESCAPE, key = SDL_Keycode.SDLK_ESCAPE, down = type == SDL_EventType.SDL_EVENT_KEY_DOWN } };

    /// <summary>While they come, a page is placed, shown, sent elsewhere and closed, a second one is opened, and the end waits for nothing.</summary>
    [Fact]
    public void NobodyWaitsForTheBrowsersFiles()
    {
        using var source = new Source();
        var since = Stopwatch.StartNew();
        var first = source.Create(s_page, "store", "");
        (first.Bounds, first.IsVisible) = (new EnbUiRect(10, 20, 300, 200), true);
        first.Covered = [new EnbUiRect(0, 0, 50, 50)];
        first.Go(new("https://example.invalid/second"));
        first.Script("1");
        first.Back();
        source.LeaveCard(false);
        source.Hidden = true;
        source.Hidden = false;
        source.Pump();
        Assert.True(source.Any && source.Starts && first.IsVisible);
        Assert.Equal(new EnbUiRect(10, 20, 300, 200), first.Bounds);
        // It is not seen yet, so the mouse and the keys are the game's.
        Assert.Null(source.Service.Under(100, 100, 0));
        Assert.False(source.Handle(new SDL_Event { button = new SDL_MouseButtonEvent { type = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, button = 1, x = 100, y = 100 } }));
        Assert.False(source.Handle(Escape(SDL_EventType.SDL_EVENT_KEY_DOWN)));

        var second = source.Create(s_page, "store", "");
        first.Dispose();
        source.Pump();
        Assert.True(source.Any);
        second.Dispose();
        source.Pump();
        Assert.False(source.Any);
        source.Create(s_page, "store", "");
        Assert.True(source.Close(TimeSpan.Zero));
        Assert.False(source.Any);
        Assert.InRange(since.Elapsed, TimeSpan.Zero, Quick);
        Until(() => source.Left);
        Assert.Equal(1, source.Loads); // once for all of them
    }

    /// <summary>A browser that cannot start is told to each page that waits, in a later turn; the next page tries anew.</summary>
    [Fact]
    public void AFaultIsToldToThoseWhoWait()
    {
        using var source = new Source { Fault = new IOException("the reason") };
        List<string> told = [];
        var gone = source.Create(s_page, "store", "");
        var first = source.Create(s_page, "store", "");
        var second = source.Create(s_page, "store", "");
        gone.Failed += _ => told.Add("gone");
        first.Failed += why => told.Add("first " + why);
        second.Failed += why => { told.Add("second " + why); second.Dispose(); };
        gone.Dispose();
        source.Pump();
        Assert.Empty(told);
        source.There.Set();
        Until(() => { source.Pump(); return told.Count > 0; });
        const string Why = " not made: The browser runtime could not be initialized. the reason";
        Assert.Equal(["first" + Why, "second" + Why], told.Order(StringComparer.Ordinal));
        for (int i = 0; i < 3; i++) source.Pump();
        Assert.Equal((2, 1), (told.Count, source.Loads));

        var again = source.Create(s_page, "store", "");
        again.Failed += why => told.Add("again" + why);
        Until(() => { source.Pump(); return told.Count > 2; });
        Assert.Equal((3, 2), (told.Count, source.Loads));
        Assert.True(source.Close(TimeSpan.Zero));
    }

    /// <summary>In the whole client, in both looks: turns go on, Escape closes the window, and the end is as short as without a page.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientGoesOnWhileTheyCome() => EnbHostLoopTests.Alone(server =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(_root); // the pages of the browser have a folder there
        using var source = new Source();
        using var client = new Whole(_root, server, choices: new(ModernUi: true), pages: source);
        NextTypingTests.Enters(client, false);
        var wiki = client.Own.Things!.Modern!.Wiki;
        var since = Stopwatch.StartNew();
        Assert.True(wiki.OpenHome());
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.True(wiki.IsOpen && source.Any);
        Assert.DoesNotContain(client.Told, static line => line.StartsWith("BROWSER ", StringComparison.Ordinal)); // nothing is made, and nothing has failed
        client.Surface.Events.Enqueue(Escape(SDL_EventType.SDL_EVENT_KEY_DOWN));
        client.Surface.Events.Enqueue(Escape(SDL_EventType.SDL_EVENT_KEY_UP));
        client.Until(() => !wiki.IsOpen, "Escape"); // one event is heard with each picture
        Assert.False(source.Any);

        client.Host.Window.Change(static p => p with { QualityOfLife = new(ModernUi: false) });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        var links = IEnbBrowserLinks.Instance!;
        links.Open(3, new EnbAABoxClass { Extent = new System.Numerics.Vector3(320f, 240f, 1f) }, "https://example.invalid/page\0"u8);
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.True(source.Any);
        links.Close(3);
        Assert.True(client.Host.Turn());
        Assert.False(source.Any);
        links.Open(3, new EnbAABoxClass { Extent = new System.Numerics.Vector3(320f, 240f, 1f) }, "https://example.invalid/page\0"u8);
        Assert.True(client.Host.Turn());
        client.Host.End();
        Assert.InRange(since.Elapsed, TimeSpan.Zero, Slow / 2);
        Assert.False(source.Any);
        Assert.DoesNotContain("SHUTDOWN: the pages of the browser are left behind.", client.Told);
        Until(() => source.Left);
        Assert.Equal(1, source.Loads);
    });

    /// <summary>Another program that starts its browser is waited for, but not for ever, and not by a client that ends.</summary>
    [Fact]
    public void AnotherProgramsStartIsWaitedFor()
    {
        if (!OperatingSystem.IsWindows()) return;
        string name = @"Local\enb-test-" + Guid.NewGuid().ToString("N");
        CefBrowserFiles.AwaitOthers(name, TimeSpan.Zero, default); // there is none
        using var has = new ManualResetEventSlim();
        using var lets = new ManualResetEventSlim();
        using var other = new Mutex(false, name);
        var holder = new Thread(() => { other.WaitOne(); has.Set(); lets.Wait(); other.ReleaseMutex(); }) { IsBackground = true };
        holder.Start();
        has.Wait();
        Assert.Throws<InvalidOperationException>(() => CefBrowserFiles.AwaitOthers(name, TimeSpan.FromMilliseconds(30), default));
        using var end = new CancellationTokenSource(30);
        Assert.ThrowsAny<OperationCanceledException>(() => CefBrowserFiles.AwaitOthers(name, TimeSpan.FromSeconds(60), end.Token));
        bool free = false;
        var waits = new Thread(() => { CefBrowserFiles.AwaitOthers(name, TimeSpan.FromSeconds(60), default); Volatile.Write(ref free, true); }) { IsBackground = true };
        waits.Start();
        Assert.False(waits.Join(30));
        lets.Set();
        Assert.True(waits.Join(TimeSpan.FromSeconds(30)) && free);
        holder.Join();
        // One that ended without letting go is no hindrance, and it is free afterwards.
        var dies = new Thread(() => other.WaitOne());
        dies.Start();
        dies.Join();
        CefBrowserFiles.AwaitOthers(name, TimeSpan.FromSeconds(30), default);
        Assert.True(other.WaitOne(0));
        other.ReleaseMutex();
    }

    [Fact]
    public void OnlyWhatTheBrowserOpensIsRead()
    {
        Assert.Empty(CefBrowserFiles.Files(Path.Combine(_root, "none")));
        Directory.CreateDirectory(Path.Combine(_root, "locales"));
        foreach (string name in new[] { "libcef.dll", "resources.pak", "icudtl.dat", "CREDITS.html", "LICENSE.txt", "locales/en-US.pak", "locales/de.pak" }) File.WriteAllText(Path.Combine(_root, name), "");
        Assert.Equal(["en-US.pak", "icudtl.dat", "libcef.dll", "resources.pak"], CefBrowserFiles.Files(_root).Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
    }
}
