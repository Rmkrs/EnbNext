using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The kernel, its tasks and the game: which task has its turn when, and the way of the client from server to server.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbKernelTests : IDisposable
{
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly IEnbBrowserLinks? _links = IEnbBrowserLinks.Instance;
    private readonly List<int> _lines = [];
    private readonly List<string> _log = [];
    private readonly Clock _system = new();

    public EnbKernelTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
    }

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        EnbInputHandlers.State = _state;
        EnbRetailReport.DiagnosticManager = _reports;
        IEnbBrowserLinks.Instance = _links;
    }

    /// <summary>Nothing opens; it hears for whom the pages are.</summary>
    private sealed class Links : IEnbBrowserLinks
    {
        public readonly List<long> Characters = [];
        public bool Open34 => false;
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page) => throw new InvalidOperationException();
        public void Close(int number) => throw new InvalidOperationException();
        public bool IsActive(int number) => false;
        public void Put(int number, int x, int y, int width, int height) => throw new InvalidOperationException();
        public bool Keep(int number, out bool failed) => throw new InvalidOperationException();
        public void Show(ReadOnlySpan<byte> page, bool always) => throw new InvalidOperationException();
        public void SetCharacter(long id) => Characters.Add(id);
    }

    /// <summary>007665A0 and 007665F0: the pages of the browser are for the character of the task in front, and for none when it leaves.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheBrowserKnowsWhoPlays()
    {
        var links = new Links();
        IEnbBrowserLinks.Instance = links;
        Play((kernel, game, _) =>
        {
            Assert.Equal([77L], links.Characters);
            Assert.True(kernel.BringToFront(game));
            links.Characters.Clear();
            Assert.True(game.LeaveFront());
            Assert.Equal([0L], links.Characters);
            IEnbBrowserLinks.Instance = null;               // without a browser it is the same
            Assert.True(game.ComeToFront() && game.LeaveFront());
            Assert.Equal([0L], links.Characters);
        });
    }

    private sealed class Clock : IEnbKernelSystem
    {
        public int Now = 1000, Messages;
        public bool Quits;
        public readonly List<int> Slept = [];
        public bool DealWithMessages() { Messages++; return Quits; }
        public int Milliseconds => Now;
        public void Sleep(int milliseconds) { Slept.Add(milliseconds); Now += milliseconds; }
    }

    private sealed class Task(string name, List<string> log, int interval = 10, bool front = true, bool kernels = true) : EnbKernelTask
    {
        public bool Front = front, Leaves = true;
        public Action? Does, Before;
        public override int Interval => interval;
        public override bool IsKernels => kernels;
        public override bool ComeToFront() => Front;
        public override bool LeaveFront() => Leaves;
        public override void BeforeRun() { log.Add(name + " before"); Before?.Invoke(); }
        public override void Run() { log.Add(name); Does?.Invoke(); }
        public override void Render() => log.Add(name + " picture");
        public override bool Shutdown() { log.Add(name + " ends"); return true; }
        public override void Destroy() => log.Add(name + " gone");
    }

    private string Log()
    {
        string all = string.Join(", ", _log);
        _log.Clear();
        return all;
    }

    private static void Key(ushort key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        EnbInputHandlers.State!.Put(ref e);
    }

    [Fact]
    public void EachTaskHasItsTurnWhenItsTimeHasCome()
    {
        var kernel = new EnbKernel(_system);
        Assert.Same(kernel, EnbKernel.Instance);
        Assert.False(kernel.IsAlive);
        Assert.True(kernel.Tick());
        Assert.Empty(_system.Slept);
        Task a = new("a", _log, 10, false), b = new("b", _log, 25), c = new("c", _log, 10);
        Assert.True(kernel.Add(a) && kernel.Add(b) && kernel.Add(c));
        Assert.Equal((3, b, true), (kernel.Count18, kernel.Front04, kernel.IsAlive));
        Assert.Same(kernel, a.Kernel04);
        kernel.Tick();                                      // none has run: at once
        Assert.Equal("a, b before, b, c", Log());
        Assert.Equal((1000, 1000), (a.LastRun08, c.LastRun08));
        kernel.Tick();
        Assert.Equal("a, c", Log());
        Assert.Equal([10], _system.Slept);
        kernel.Tick();
        _system.Now += 100;
        _log.Clear();
        kernel.Tick();                                      // late: nobody waits
        Assert.Equal("a, b before, b, c", Log());
        Assert.Equal([10, 10], _system.Slept);

        // The clock is read again after each turn.
        a.Does = () => _system.Now += 30;
        b.Does = null;
        _system.Now += 10;
        kernel.Tick();
        Assert.Equal("a, b before, b, c", Log());
        Assert.Equal((1130, 1160), (a.LastRun08, c.LastRun08));

        Assert.False(kernel.Add(b));
        Assert.Equal([0x9D], _lines);
        Assert.Equal(3, kernel.Count18);
        _ = new EnbKernel(_system);
        Assert.Equal([0x9D, 0x4A], _lines);
        kernel.Destroy();
        Assert.Null(EnbKernel.Instance);
        Assert.Equal((0, ""), (kernel.Count18, Log()));
    }

    [Fact]
    public void ATaskThatLetsGoOfItselfEndsWhenItsTurnIsOver()
    {
        var kernel = new EnbKernel(_system);
        Task a = new("a", _log), b = new("b", _log), c = new("c", _log), kept = new("kept", _log, 10, true, false);
        foreach (var task in new[] { a, b, c, kept }) kernel.Add(task);
        Assert.Same(a, kernel.Front04);
        a.Does = () =>
        {
            Assert.True(kernel.Remove(a));
            _log.Add("still here");
        };
        kernel.Tick();
        Assert.Equal("a before, a, still here, a ends, a gone, b before, b, c, kept", Log());
        Assert.Equal((3, b), (kernel.Count18, kernel.Front04));
        Assert.Null(a.Kernel04);

        // Before its turn: it has none any more.
        b.Before = () => kernel.Remove(b);
        _system.Now += 20;
        kernel.Tick();
        Assert.Equal("b before, b ends, b gone, c before, c, kept", Log());

        // Another one goes at once; the next in the list too.
        var last = new Task("last", _log);
        kernel.Add(last);
        c.Does = () => { kernel.Remove(kept); kernel.Remove(last); };
        _system.Now += 20;
        kernel.Tick();
        Assert.Equal("c before, c, last ends, last gone", Log());
        Assert.Equal((1, c), (kernel.Count18, kernel.Front04));

        // Itself and the one behind it.
        kernel.Add(last);
        kernel.Add(kept);
        c.Does = () => { kernel.Remove(c); kernel.Remove(last); };
        _system.Now += 20;
        kernel.Tick();
        Assert.Equal("c before, c, last ends, last gone, c ends, c gone, kept before, kept", Log());
        Assert.Empty(_lines);
        Assert.True(kernel.Remove(c));
        Assert.True(kernel.Remove(null));
        Assert.Equal([0xC4, 0xC4], _lines);
        kept.Leaves = false;
        Assert.False(kernel.Remove(kept));
        Assert.Equal(1, kernel.Count18);
    }

    [Fact]
    public void OneTaskIsInFront()
    {
        var kernel = new EnbKernel(_system);
        Task a = new("a", _log), b = new("b", _log, 10, false), c = new("c", _log);
        kernel.Add(b);
        Assert.Null(kernel.Front04);
        kernel.Add(a);
        kernel.Add(c);
        Assert.Same(a, kernel.Front04);
        kernel.BringNextToFront();
        Assert.Same(c, kernel.Front04);
        kernel.BringNextToFront();                          // from the first again
        Assert.Same(a, kernel.Front04);
        a.Leaves = false;
        kernel.BringNextToFront();
        Assert.False(kernel.BringToFront(c));
        Assert.Same(a, kernel.Front04);
        a.Leaves = true;
        Assert.True(kernel.BringToFront(c));
        Assert.Same(c, kernel.Front04);
        Assert.False(kernel.BringToFront(b));               // it cannot: another one comes
        Assert.Same(a, kernel.Front04);
        c.Front = false;
        kernel.BringNextToFront();                          // only itself
        Assert.Same(a, kernel.Front04);
        a.Front = false;
        kernel.BringNextToFront();
        Assert.Null(kernel.Front04);
        Assert.Empty(_lines);
        a.Front = true;
        kernel.BringToFront(new Task("x", _log));           // not there: asserted, and in front all the same
        Assert.Equal([0x1DA], _lines);
    }

    [Fact]
    public void TheKeysOfTheKernel()
    {
        var kernel = new EnbKernel(_system);
        Task a = new("a", _log), b = new("b", _log);
        kernel.Add(a);
        kernel.Add(b);
        Key(0x6A);
        Key(0x6A, 0x1000);
        Key(0x41);
        Assert.True(kernel.ProcessMessages());
        Assert.Same(b, kernel.Front04);
        kernel.ProcessMessages();                           // let go of: not the kernel's, and it stays for the task in front
        Assert.Same(b, kernel.Front04);
        Assert.True(EnbInputHandlers.PeekEvent(out var e));
        Assert.Equal((0x6A, 0x1000), (e.Key, e.Flags));
        a.Front = b.Front = false;
        kernel.BringNextToFront();
        Assert.Null(kernel.Front04);
        kernel.ProcessMessages();                           // nobody could take it
        kernel.ProcessMessages();
        Assert.False(EnbInputHandlers.PeekEvent(out _));

        // Escape is the task's; without one it ends all.
        a.Front = true;
        kernel.BringToFront(a);
        Key(0x6A);
        kernel.ProcessMessages();                           // there is no other task: the key is for the one in front
        Assert.True(EnbInputHandlers.PeekEvent(out _));
        EnbInputHandlers.GetEvent(out _);
        Key(0x1B);
        kernel.ProcessMessages();
        Assert.Equal(("", 2), (Log(), kernel.Count18));
        a.Front = false;
        kernel.BringNextToFront();
        kernel.ProcessMessages();
        Assert.Equal(("a ends, a gone, b ends, b gone", 0), (Log(), kernel.Count18));
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheClientRunsUntilItEnds()
    {
        var kernel = new EnbKernel(_system);
        kernel.RunAll();                                    // no task
        Assert.Equal(1, _system.Messages);
        int turns = 0;
        var a = new Task("a", _log);
        var b = new Task("b", _log, 10, true, false);
        a.Does = () => { if (++turns == 3) _system.Quits = true; };
        kernel.Add(a);
        kernel.Add(b);
        kernel.RunAll();
        Assert.Equal((4, true), (turns, kernel.Ends0C));    // the last message comes before the turn it still has
        Log();
        a.Leaves = false;
        Assert.False(kernel.Shutdown());
        Assert.Equal((2, ""), (kernel.Count18, Log()));
        a.Leaves = true;
        Assert.True(kernel.Shutdown());
        Assert.Equal((0, null, "a ends, a gone, b ends"), (kernel.Count18, kernel.Front04, Log()));

        kernel.Ends0C = false;
        EnbKernel.WindowIsActive(true);
        Assert.True(kernel.Draws0D);
        EnbKernel.WindowIsActive(false);
        Assert.False(kernel.Draws0D);
        kernel.Draws0D = true;
        EnbKernel.WindowIsGone();
        Assert.Equal((false, true), (kernel.Draws0D, kernel.Ends0C));
        kernel.Destroy();
        EnbKernel.WindowIsActive(true);
        EnbKernel.WindowIsGone();
        Assert.False(kernel.Draws0D);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyTheTaskInFrontIsDrawnAndOnlyWithADevice() => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var kernel = new EnbKernel(_system);
        var assets = EnbW3DAssetManager.Instance!;
        assets.AutoLoad = false;
        Task a = new("a", _log), b = new("b", _log);
        kernel.Add(a);
        kernel.Add(b);
        kernel.Start();
        Assert.Same(b, kernel.Front04);
        Assert.True(assets.AutoLoad);
        kernel.Tick();
        Assert.Equal("a, b before, b", Log());
        Assert.False(kernel.DeviceReady0E);
        kernel.Draws0D = true;
        _system.Now += 20;
        kernel.Tick();
        Assert.Equal("a, b before, b, b picture", Log());
        Assert.True(kernel.DeviceReady0E);
        var renderer = EnbWW3D.MeshRenderer;
        EnbWW3D.MeshRenderer = null;
        try
        {
            _system.Now += 20;
            kernel.Tick();
        }
        finally { EnbWW3D.MeshRenderer = renderer; }
        Assert.Equal("a, b before, b", Log());
        Assert.False(kernel.DeviceReady0E);
        b.Does = () => kernel.Remove(b);                    // gone: no picture
        _system.Now += 20;
        kernel.Tick();
        Assert.Equal("a, b before, b, b ends, b gone", Log());
    });

    // ---- the game ----

    /// <summary>A server: what is sent to it is counted, and it answers with what the test gives it. It lives on the retail heap as each connection does.</summary>
    private struct Server
    {
        public EnbConnection Base;
        public EnbPacket* Answer;
        public bool Lost, LostAfterwards;
    }

    private static int s_open;
    private static List<string> s_sent = [];
    private static readonly EnbConnectionVt* s_table = MakeTable();

    private static EnbConnectionVt* MakeTable()
    {
        var table = (EnbConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbConnectionVt));
        *table = *EnbConnection.NothingTable;
        table->Receive = &Receive;
        table->SendPacket = &Take;
        table->IsLost = &IsLost;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    private static bool Take(EnbConnection* self, EnbPacket* packet)
    {
        if (packet->Vt == EnbMasterJoinPacket.Table) s_sent.Add($"asks for {((EnbMasterJoinPacket*)packet)->Join.Sector}");
        else if (packet->Vt == EnbSectorJoinPacket.Table)
            s_sent.Add($"joins {((EnbSectorJoinPacket*)packet)->Join.Sector}{Marshal.PtrToStringAnsi((nint)((EnbSectorJoinPacket*)packet)->MasterName)}");
        return true;
    }

    private static EnbPacket* Receive(EnbConnection* self)
    {
        var server = (Server*)self;
        var packet = server->Answer;
        server->Answer = null;
        if (packet != null) server->Lost |= server->LostAfterwards;
        return packet;
    }

    private static bool IsLost(EnbConnection* self) => ((Server*)self)->Lost;

    private static void* Delete(EnbConnection* self, byte flags)
    {
        s_open--;
        if (((Server*)self)->Answer != null) EnbPacket.Delete(((Server*)self)->Answer);
        EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static Server* Open()
    {
        var server = EnbRetailHeap.AllocateMemory<Server>();
        *server = default;
        EnbConnection.Construct(&server->Base);
        server->Base.Vt = s_table;
        s_open++;
        return server;
    }

    private sealed class World(List<string> log) : IEnbGameTaskWorld
    {
        public Server* Master, Sector;
        public bool NoMaster, NoLogin;
        public long Now = 100;
        public void SessionEnds(EnbSClient client) { }
        public int Connections { get; set; } = 1;
        public long Seconds => Now;
        public bool EndsAtOnce { get; set; }
        public Task? Login;

        public EnbConnection* ConnectTo(uint address, ushort port)
        {
            log.Add($"sector {address:X}:{port}");
            return &(Sector = Open())->Base;
        }
        public EnbConnection* ConnectToMaster(uint address)
        {
            log.Add($"master {address:X}");
            return NoMaster ? null : &(Master = Open())->Base;
        }
        public EnbOptionsManager LoadOptions(long avatar)
        {
            log.Add($"options of {avatar}");
            var options = EnbSClientSequenceTests.OwnOptions();
            options.FindFloat("Sound_SFX"u8)->Value = 37f;
            return options;
        }
        public void SaveOptions(EnbOptionsManager options)
        {
            log.Add("options saved");
            options.Destroy();
        }
        public EnbKernelTask? MakeLogin(byte* name, byte* password, bool again)
        {
            log.Add($"login {Marshal.PtrToStringAnsi((nint)name)} {Marshal.PtrToStringAnsi((nint)password)} {again}");
            return NoLogin ? null : Login = new Task("login", log);
        }
    }

    private void Play(Action<EnbKernel, EnbGameTask, World> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        s_open = 0;
        s_sent = _log;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);      // the rig has its own
        var world = new World(_log);
        var kernel = new EnbKernel(_system);
        EnbGameTask game;
        fixed (byte* name = "ann\0"u8, password = "pw\0"u8) game = new EnbGameTask(world, name, password);
        EnbSectorJoinData join;
        EnbSectorJoinData.Construct(&join, 0);
        join.Sector = 1015;
        join.Id = 77;
        game.Start(&join, 0x0100007F);
        Assert.True(kernel.Add(game));
        Assert.Equal((game, "options of 77", EnbGameTask.Mode.Join), (kernel.Front04, Log(), game.Mode68));
        Assert.Equal((77L, 1015u), (game.Client78!.AvatarId, game.Client78.Join12D8.Sector));
        Assert.Same(game.Client78.Options, EnbTextStyleManager.Options);
        Assert.Equal(37f * 0.01f, EnbWWAudio.Engine->EffectVolume);
        try { body(kernel, game, world); }
        finally { if (game.Kernel04 != null) kernel.Shutdown(); }
        Assert.Equal(0, s_open);        // every connection was let go of
    });

    private void Turn(EnbKernel kernel)
    {
        _system.Now += 1000;
        kernel.Tick();
    }

    private static EnbPacket* Redirect(ushort port) => new EnbPacketTestFrame().Int(9, 0x0100007F).Short((short)port).Make(0x36);

    /// <summary>A gate leads to another sector: the packet 0x3A at the sclient, the master server asked again, its 0x36 at the task, and the sclient at the other server.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGateLeadsToAnotherServer() => Play((kernel, game, world) =>
    {
        Turn(kernel);
        Assert.Equal(("master 100007F, asks for 1015", EnbGameTask.Mode.WaitForRedirect), (Log(), game.Mode68));
        Turn(kernel);       // no answer yet
        Assert.Equal(("", EnbGameTask.Mode.WaitForRedirect), (Log(), game.Mode68));
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        Assert.Equal(("sector 100007F:3501, joins 1015", EnbGameTask.Mode.Sector, 0), (Log(), game.Mode68, game.Redirects6C));
        var client = game.Client78!;
        Assert.Equal(2, s_open);
        Assert.Equal(500, game.Interval);

        // What the sector's server says comes to the sclient, whose frame runs with each turn.
        var first = world.Sector;
        first->Answer = new EnbPacketTestFrame().Float(-1, 2).Make(0x2A);
        Turn(kernel);
        Assert.Equal((-1f, 2f), (client.SectorZMin, client.SectorZMax));
        Assert.True(client.IsLoading);

        first->Answer = EnbSessionPacketTests.Handoff(77).Make(0x3A);
        Turn(kernel);
        Assert.Equal((EnbGameTask.Mode.Join, ""), (game.Mode68, Log()));
        Assert.True(client.IsLoading);
        world.Master->Answer = Redirect(3502);
        var (arguments, count) = (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount);
        EnbCommandLineIterator.Arguments = ["client.exe\0"u8.ToArray(), "-gm_name:Bo\0"u8.ToArray()];
        EnbCommandLineIterator.ArgumentCount = 2;
        try
        {
            Turn(kernel);
            Turn(kernel);
        }
        finally { (EnbCommandLineIterator.Arguments, EnbCommandLineIterator.ArgumentCount) = (arguments, count); }
        Assert.Equal(("asks for 77, sector 100007F:3502, joins 77-gm_name:Bo", EnbGameTask.Mode.Sector), (Log(), game.Mode68));
        Assert.True(first != world.Sector && client == game.Client78);
        Assert.Equal(2, s_open);                            // the first server's connection is gone
        world.Sector->Answer = new EnbPacketTestFrame().Float(-7, 8).Make(0x2A);
        Turn(kernel);
        Assert.Equal((-7f, 8f), (client.SectorZMin, client.SectorZMax));

        Assert.NotEqual(0, EnbW3DAssetManager.Instance!.Prototypes.Count);
        // From gate to gate nothing is left on the heap: not the packets, not the connections.
        uint[] blocks = new uint[4];
        for (int i = 0; i < blocks.Length; i++)
        {
            world.Sector->Answer = EnbSessionPacketTests.Handoff(77).Make(0x3A);
            Turn(kernel);
            world.Master->Answer = Redirect(3503);
            Turn(kernel);
            Turn(kernel);
            Assert.Equal(EnbGameTask.Mode.Sector, game.Mode68);
            blocks[i] = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }

        Assert.Equal(blocks[2], blocks[3]);
        Log();
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 40));
        kernel.Shutdown();
        Assert.Null(client.FindClientObjectByObjectId(40));
        Assert.Equal(("options saved", 0), (Log(), EnbW3DAssetManager.Instance.Prototypes.Count));
        Assert.Null(game.Client78);
        Assert.Null(EnbTextStyleManager.Options);
        Assert.DoesNotContain(_lines, static l => l is 0x8F or 0x99 or 0xB2 or 0xC5 or 0xCF or 0xEE or 0x107 or 0x108 or 0x141 or 0x148 or 0x151 or 0x15F or 0x185);
    });

    private sealed class Shown : IEnbPresentedView
    {
        public int Pictures;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) { Pictures++; return 0; }
    }

    /// <summary>The loading map is drawn while the client is between two servers, the view while it has one; and the keys go to the client while its task is in front.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePicturesAndTheKeysOfTheGame() => Play((kernel, game, world) =>
    {
        var client = game.Client78!;
        var view = new Shown();
        client.IsLoading = false;
        client.ShowView(view);
        Assert.True(client.IsStateCurrent());
        kernel.Draws0D = true;
        int maps = 0;
        (int, int) Seen()
        {
            var seen = (view.Pictures, EnbWW3D.FrameCount - maps);
            (view.Pictures, maps) = (0, EnbWW3D.FrameCount);
            return seen;
        }
        Seen();
        Assert.Equal(500, game.Interval);
        Turn(kernel);                       // the master server is asked: nothing is shown yet
        Assert.Equal((0, 0), Seen());
        Assert.Equal(0, game.Interval);
        Turn(kernel);                       // while it waits
        Assert.Equal((1, 0), Seen());
        client.LoadingView!.BeginWithoutNames();
        Turn(kernel);                       // the map: while it waits, and as the picture of the task
        Assert.Equal((0, 2), Seen());
        client.LoadingView.ResetLoadedMap();
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        Assert.Equal((2, 0), Seen());
        Key(0x41);
        Turn(kernel);
        Assert.Equal((1, 0), Seen());
        Assert.False(EnbInputHandlers.PeekEvent(out _));

        // Another task is in front: the game goes on, unseen, and leaves the keys alone.
        var other = new Task("other", _log);
        kernel.Add(other);
        kernel.BringToFront(other);
        Assert.False(client.IsStateCurrent());
        Key(0x41);
        Turn(kernel);
        Assert.Equal((0, 0), Seen());
        Assert.True(EnbInputHandlers.PeekEvent(out _));
        kernel.Remove(other);
        client.ShowView(client.MainView1354);
    });

    /// <summary>The password stands in the game's own copy alone, and in no memory of the process when the game has ended: its block goes back to the heap with zeroes.</summary>
    [Fact]
    public void ThePasswordGoesWithTheGame()
    {
        if (!OperatingSystem.IsWindows()) return;       // the search asks Windows for the memory
        const int Letters = 24;
        byte* password = stackalloc byte[Letters + 1];
        password[Letters] = 0;
        var masked = new byte[Letters];
        for (int i = 0; i < Letters; i++)
        {
            password[i] = (byte)('a' + System.Security.Cryptography.RandomNumberGenerator.GetInt32(26));
            masked[i] = (byte)(password[i] ^ EnbLoginTaskTests.Mask);
        }
        EnbGameTask game;
        fixed (byte* name = "ann\0"u8) game = new EnbGameTask(new World([]), name, password);
        new Span<byte>(password, Letters).Clear();
        Assert.Equal(Letters / 8, EnbLoginTaskTests.Find(masked).Count);
        game.Destroy();
        Assert.Empty(EnbLoginTaskTests.Find(masked));
    }

    [Fact]
    public void AGameThatNeverBeganLeavesNothing()
    {
        ulong before = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        fixed (byte* name = "ann\0"u8) new EnbGameTask(new World(_log), name, null).Destroy();
        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.Equal("", Log());
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMasterServerIsAskedAgainWhenItIsLost() => Play((kernel, game, world) =>
    {
        Turn(kernel);
        Log();
        world.Master->Lost = true;
        Turn(kernel);
        Assert.Equal("master 100007F, asks for 1015", Log());
        Assert.Equal((2, 1), (game.Redirects6C, s_open));

        // Lost with its answer: the answer counts, the connection goes.
        world.Master->LostAfterwards = true;
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        Assert.Equal(("sector 100007F:3501, joins 1015", EnbGameTask.Mode.Sector), (Log(), game.Mode68));
        Assert.True(game.Master70 == null);
        Assert.Equal(1, s_open);

        // The next sector: a new one is made. Lost before it is asked: made again.
        world.Sector->Answer = EnbSessionPacketTests.Handoff(5).Make(0x3A);
        Turn(kernel);
        Turn(kernel);
        Assert.Equal("master 100007F, asks for 5", Log());
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        world.Master->Lost = true;
        world.Sector->Answer = EnbSessionPacketTests.Handoff(6).Make(0x3A);
        Turn(kernel);
        Log();
        Turn(kernel);
        Assert.Equal("master 100007F, asks for 6", Log());

        // Fifty times, then the login.
        int[] ours = [0x185];
        Assert.DoesNotContain(0x185, _lines);
        for (int i = 1; i < 50; i++)
        {
            world.Master->Lost = true;
            Turn(kernel);
        }
        Assert.Equal((50, EnbGameTask.Mode.WaitForRedirect, game), (game.Redirects6C, game.Mode68, kernel.Front04));
        Log();
        world.Master->Lost = true;
        Turn(kernel);
        Assert.Equal("master 100007F, asks for 6, login ann pw False, options saved", Log());
        Assert.Equal(ours, _lines.Where(l => l == 0x185));
        Assert.Equal((world.Login, 1), (kernel.Front04, kernel.Count18));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAMasterServerItIsSaidAndTriedAgain() => Play((kernel, game, world) =>
    {
        world.NoMaster = true;
        Turn(kernel);
        Assert.Equal("master 100007F", Log());
        Assert.Contains(0xC5, _lines);
        world.NoMaster = false;
        Turn(kernel);
        Assert.Equal("master 100007F, asks for 1015", Log());
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, "")]
    [InlineData(2, "login ann pw False, options saved")]
    [InlineData(3, "login ann pw True, options saved")]
    public void TheEndOfASession(int kind, string log) => Play((kernel, game, world) =>
    {
        Turn(kernel);
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        Log();
        game.Client78!.LogoffKind138C = kind;
        world.Sector->Answer = new EnbPacketTestFrame().Make(0xBA);
        Turn(kernel);
        Assert.Equal(log, Log());
        if (kind != 1)
        {
            Assert.Same(world.Login, kernel.Front04);
            Assert.False(kernel.Ends0C);
            Turn(kernel);
            Assert.Equal("login before, login", Log());
            return;
        }

        // Five seconds for what is still to be sent, then the client ends.
        Assert.Equal(EnbGameTask.Mode.End, game.Mode68);
        world.Now += 5;
        Turn(kernel);
        Assert.Equal((false, ""), (kernel.Ends0C, Log()));
        world.Now++;
        Turn(kernel);
        Assert.Equal((true, "options saved", 0), (kernel.Ends0C, Log(), kernel.Count18));
    });

    /// <summary>On Next's host nothing waits for the lines, one of which is the client's own to the end.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhereTheHostEndsTheLinesTheTaskEndsAtOnce() => Play((kernel, game, world) =>
    {
        world.EndsAtOnce = true;
        Turn(kernel);
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        game.Client78!.LogoffKind138C = 1;
        world.Sector->Answer = new EnbPacketTestFrame().Make(0xBA);
        Turn(kernel);
        Assert.False(kernel.Ends0C);
        Turn(kernel);
        Assert.Equal((true, 1), (kernel.Ends0C, world.Connections));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithNothingLeftToSendTheEndDoesNotWait() => Play((kernel, game, world) =>
    {
        Turn(kernel);
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        game.Client78!.LogoffKind138C = 1;
        world.Sector->Answer = new EnbPacketTestFrame().Make(0xBA);
        Turn(kernel);
        Assert.False(kernel.Ends0C);
        world.Connections = 0;
        Turn(kernel);
        Assert.True(kernel.Ends0C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeftToSendAndNoLoginComes() => Play((kernel, game, world) =>
    {
        Turn(kernel);
        world.Master->Answer = Redirect(3501);
        Turn(kernel);
        world.Connections = 0;
        world.NoLogin = true;
        Log();
        world.Sector->Lost = true;          // while it loads: the end of the session (00742B60)
        Turn(kernel);
        Assert.Equal(("login ann pw False, options saved", true), (Log(), kernel.Ends0C));
    });
}
