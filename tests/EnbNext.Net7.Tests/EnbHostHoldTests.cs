using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>A click on the title bar must not hold the game. Windows holds the window in a loop of its own then; the client has its turns from inside it. In the whole client that loop is the test's own; Windows' real ones run on a desktop that nobody sees.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe partial class EnbHostHoldTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-hold-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // One turn, whose question for the messages does not come back before all of this is done.
    private static bool Hold(Whole client, Action inside)
    {
        client.Surface.OnPoll = () =>
        {
            client.Surface.OnPoll = null;
            inside();
        };
        return client.Host.Turn();
    }

    private static void Until(Whole client, Func<bool> done, string what)
    {
        for (var since = Stopwatch.StartNew(); !done(); client.Surface.Held!()) Assert.True(since.Elapsed < TimeSpan.FromSeconds(60), what + ": " + string.Join(" / ", client.Told));
    }

    private static void HasNoFault(Whole client) => Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));

    /// <summary>He plays on: pictures, the size as he pulls it, a card that is lost and comes back, and what the server says, up to the way back to the login. No question for messages comes from inside, and no turn inside a turn.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HePlaysOnWhileTheWindowIsHeld() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        var surface = client.Surface;
        var login = client.Login();
        for (int i = 0; i < 20; i++) Assert.True(client.Host.Turn());
        int polls = surface.Polls, x = client.Host.Window.Preferences.X ?? -1;
        Assert.True(Hold(client, () =>
        {
            int shown = surface.Presented, behinds = client.Feature.Behinds;
            client.Feature.OnBehind = () => surface.Held!(); // Windows asks again while one is on its way
            for (int i = 0; i < 50; i++) surface.Held!();
            Assert.Equal((50, 50), (surface.Presented - shown, client.Feature.Behinds - behinds));
            client.Feature.OnBehind = null;

            surface.Size = 1600;
            surface.Position = (300, 200);
            surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_MOVED });
            for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromMilliseconds(400);) surface.Held!();
            Assert.Equal((1600, 1200), (EnbRetailHost.Current!.Dx8.ResolutionWidth, EnbRetailHost.Current.Dx8.ResolutionHeight));
            Assert.Equal(x, client.Host.Window.Preferences.X ?? -1); // only the place where he leaves it

            surface.Lost = true;
            Until(client, () => !surface.Lost, "another device");
            shown = surface.Presented;
            Until(client, () => surface.Presented > shown + 3, "pictures again");
            Assert.Same(login, client.Host.Kernel!.Front04);
        }));
        Assert.Equal(polls + 1, surface.Polls);
        client.Until(() => client.Host.Window.Preferences.X == 300, "the place");

        // "Quit to Login": the server lets him go while he holds it.
        var session = client.Enter();
        Hold(client, () =>
        {
            session.LogoffKind138C = 2;
            EnbHostNetworkTests.Server.Send(server.Place, server.Client!, (uint)client.Host.Network.Session!.Proxy.Sector.Id, 0x2010, [8, 0, 0xBA, 0, 1, 0, 0, 0]);
            Until(client, () => client.Host.Kernel!.Front04 is EnbLoginTask { Mode24: EnbLoginTask.ModeLogin }, "the login");
            for (int i = 0; i < 10; i++) surface.Held!();
        });
        Assert.Equal(0, surface.LetsGo);
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        HasNoFault(client);
    });

    /// <summary>The client ends while the window is held: the loop is asked to end, and nothing has a turn any more.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheEndComesWhileTheWindowIsHeld() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        client.Enter();
        Assert.False(Hold(client, () =>
        {
            client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED });
            Until(client, () => client.Surface.LetsGo != 0, "the end");
            int shown = client.Surface.Presented, behinds = client.Feature.Behinds;
            for (int i = 0; i < 5; i++) client.Surface.Held!();
            Assert.Equal((shown, behinds, 6), (client.Surface.Presented, client.Feature.Behinds, client.Surface.LetsGo)); // asked until it is over
        }));
        HasNoFault(client);
    });

    /// <summary>In the middle of a turn nothing has another one; what a fault would end it ends behind the loop; and who waits for the card asks for messages only when that takes long.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyWhereNothingIsHalfDone() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server);
        client.Login();
        int behinds = client.Feature.Behinds;
        client.Surface.OnPresent = () => client.Surface.Held!();
        for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        Assert.Equal(5, client.Feature.Behinds - behinds);
        client.Surface.OnPresent = null;

        const BindingFlags Own = BindingFlags.NonPublic | BindingFlags.Instance;
        var closing = (Func<bool>)typeof(EnbHostClient).GetField("_closing", Own)!.GetValue(client.Host)!;
        var since = typeof(EnbHostClient).GetField("_waitsSince", Own)!;
        since.SetValue(client.Host, Environment.TickCount64);
        int asked = client.Surface.AsksToClose;
        closing();
        Assert.Equal(asked, client.Surface.AsksToClose);
        since.SetValue(client.Host, Environment.TickCount64 - 1000);
        closing();
        Assert.Equal(asked + 1, client.Surface.AsksToClose);

        var fault = Assert.Throws<InvalidOperationException>(() => Hold(client, () =>
        {
            client.Surface.OnRest = static () => throw new InvalidOperationException("made up");
            client.Surface.Held!();
            client.Surface.OnRest = null;
            client.Surface.Held!();
            Assert.Equal(1, client.Surface.LetsGo);
        }));
        Assert.Equal("made up", fault.Message);
        Assert.True(client.Host.Turn());
    });

    // ---- Windows' own loops

    /// <summary>The title that is held, an edge and the menu: each keeps the question for the messages, there are turns from inside, and each can be ended from there. A question that takes long for another reason has none.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WindowsAsksForTurnsInItsOwnLoops()
    {
        Exception? failed = null;
        var thread = new Thread(() =>
        {
            try { OnADesktopOfItsOwn(); }
            catch (Exception fault) { failed = fault; }
        });
        thread.Start();
        thread.Join();
        if (failed is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
    }

    private static void OnADesktopOfItsOwn()
    {
        nint desktop = CreateDesktop("enb-test-" + Environment.ProcessId, 0, 0, 0, 0x10000000, 0), window = 0;
        Assert.True(desktop != 0 && SetThreadDesktop(desktop) != 0, "a desktop that nobody sees");
        WindowsHold? hold = null;
        try
        {
            window = CreateWindowEx(0, "STATIC", "held", 0x10CF0000, 100, 100, 600, 400, 0, 0, 0, 0);
            Assert.NotEqual(0, window);
            _ = SetWindowLongPtr(window, -4, NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"));
            int turns = 0, most = 0;
            hold = new WindowsHold(window, () =>
            {
                Assert.True(hold!.IsHeld);
                if (++turns >= most) hold.LetGo(); // Windows does not hear it in the first half second of a title that is held
            });
            void Ask()
            {
                hold.Begin();
                while (PeekMessage(out var message, 0, 0, 0, 1) != 0) DispatchMessage(in message);
                hold.End();
            }

            byte* keys = stackalloc byte[256];
            void Try(string what, int hit, int x, int y)
            {
                (turns, most) = (0, 40);
                _ = GetKeyboardState(keys);
                keys[1] = 0x80; // the left button is down, for this thread
                _ = SetKeyboardState(keys);
                Assert.NotEqual(0, PostMessage(window, 0xA1, hit, (y << 16) | x));
                Assert.NotEqual(0, PostMessage(window, 0x200, 1, 0)); // as SDL does: before the mouse moves Windows does not begin
                var since = Stopwatch.StartNew();
                string stands = "";
                uint me = GetCurrentThreadId();
                bool over = false;
                var other = new Thread(() =>
                {
                    _ = SetThreadDesktop(desktop);
                    uint* info = stackalloc uint[18];
                    info[0] = 72;
                    for (int i = 1; !Volatile.Read(ref over); i++)
                    {
                        Thread.Sleep(50);
                        if (i % 20 != 0) continue;
                        stands += $" [{turns} turns, told {(GetGUIThreadInfo(me, info) != 0 ? info[1] : 0xFFFF):x}]";
                        if (since.ElapsedMilliseconds < 5000) continue;
                        _ = PostMessage(window, 0x202, 0, 0); // whatever fails here, it does not stand still for good
                        _ = PostMessage(window, 0x100, 0x1B, 1);
                    }
                });
                other.Start();
                Ask();
                Volatile.Write(ref over, true);
                other.Join();
                Assert.True(turns >= 40, $"{what}: {turns} turns in {since.ElapsedMilliseconds} ms{stands}");
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(4), what + " goes on" + stands);
                keys[1] = 0;
                _ = SetKeyboardState(keys);
                Ask();
            }

            Ask();
            Try("the title", 2, 400, 110);
            Try("an edge", 11, 698, 300);
            (turns, most) = (0, 40);
            hold.Begin();
            _ = TrackPopupMenu(GetSystemMenu(window, 0), 0x100, 200, 200, 0, window, 0);
            hold.End();
            Assert.True(turns >= 40, $"the menu: {turns} turns");

            // Something else that takes long, and lets others in: no loop of the window.
            (turns, most) = (0, 40);
            hold.Begin();
            for (var since = Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromMilliseconds(300);)
            {
                while (PeekMessage(out var message, 0, 0, 0, 1) != 0) DispatchMessage(in message);
                Thread.Sleep(5);
            }

            hold.End();
            Assert.Equal(0, turns);
        }
        finally
        {
            hold?.Dispose();
            if (window != 0) _ = DestroyWindow(window);
        }
    }

    private struct Message
    {
        public nint Window;
        public uint Number;
        public nint W, L;
        public uint Time;
        public int X, Y, Rest;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateDesktopW", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateDesktop(string name, nint device, nint mode, uint flags, uint access, nint security);
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
    [LibraryImport("user32.dll")] private static partial int GetGUIThreadInfo(uint thread, uint* info);
    [LibraryImport("user32.dll")] private static partial int SetThreadDesktop(nint desktop);
    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateWindowEx(uint more, string type, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint data);
    [LibraryImport("user32.dll")] private static partial int DestroyWindow(nint window);
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static partial nint SetWindowLongPtr(nint window, int index, nint value);
    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")] private static partial int PeekMessage(out Message message, nint window, uint first, uint last, uint takes);
    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")] private static partial nint DispatchMessage(in Message message);
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")] private static partial int PostMessage(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll")] private static partial int GetKeyboardState(byte* keys);
    [LibraryImport("user32.dll")] private static partial int SetKeyboardState(byte* keys);
    [LibraryImport("user32.dll")] private static partial nint GetSystemMenu(nint window, int back);
    [LibraryImport("user32.dll")] private static partial int TrackPopupMenu(nint menu, uint flags, int x, int y, int zero, nint window, nint none);
}
