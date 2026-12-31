using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The client as the kernel runs it, from the login through the game into a sector and back to the login: the two tasks make each other, the test is only the servers and the clock.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientSessionTests : IDisposable
{
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbClientSessionTests() => EnbInputHandlers.State = new EnbInputState();

    public void Dispose()
    {
        EnbKernel.Instance?.Destroy();
        EnbInputHandlers.State = _state;
    }

    private struct Server
    {
        public EnbConnection Base;
        public EnbPacket* Answer;
    }

    private static readonly EnbConnectionVt* s_table = MakeTable();
    private static List<string> s_log = [];
    private static int s_open;

    private static EnbConnectionVt* MakeTable()
    {
        var table = (EnbConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbConnectionVt));
        *table = *EnbConnection.NothingTable;
        table->Receive = &Receive;
        table->SendPacket = &Take;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    private static EnbPacket* Receive(EnbConnection* self)
    {
        var packet = ((Server*)self)->Answer;
        ((Server*)self)->Answer = null;
        return packet;
    }

    private static bool Take(EnbConnection* self, EnbPacket* packet)
    {
        if (packet->Vt == EnbMasterJoinPacket.Table) s_log.Add($"asks for {((EnbMasterJoinPacket*)packet)->Join.Sector}");
        else if (packet->Vt == EnbSectorJoinPacket.Table) s_log.Add($"joins {((EnbSectorJoinPacket*)packet)->Join.Sector}");
        else if (packet->Vt == EnbGlobalConnectPacket.Table) s_log.Add("ticket");
        else if (packet->Vt == EnbVersionRequestPacket.Table) s_log.Add("version");
        return true;
    }

    private static void* Delete(EnbConnection* self, byte flags)
    {
        s_open--;
        if (((Server*)self)->Answer != null) EnbPacket.Delete(((Server*)self)->Answer);
        EnbRetailHeap.FreeMemory(self);
        return self;
    }

    private static Server* Open(string name)
    {
        s_log.Add(name);
        s_open++;
        var server = EnbRetailHeap.AllocateMemory<Server>();
        *server = default;
        EnbConnection.Construct(&server->Base);
        server->Base.Vt = s_table;
        return server;
    }

    /// <summary>What lies around the two tasks: the servers, the options' file, the system.</summary>
    private sealed class World : IEnbLoginWorld, IEnbTicketSource, IEnbGameTaskWorld, IEnbKernelSystem
    {
        IEnbNextLogin? IEnbLoginWorld.NextLogin => null;
        public bool ConnectsMeanwhile => false;
        public ReadOnlySpan<byte> WhyNotConnected => default;
        public Server* Global, Master, Sector;
        public bool Reachable = true;
        public int Now = 1000;

        public bool DealWithMessages() => false;
        public int Milliseconds => Now;
        public void Sleep(int milliseconds) => Now += milliseconds;

        public EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits) => Reachable ? &(Global = Open("global"))->Base : null;
        public IEnbTicketSource Tickets => this;
        public void Ask(byte* name, byte* password) => s_log.Add($"fetch {Marshal.PtrToStringAnsi((nint)name)} {EnbStringEditor.StrLen(password)}");
        public void Forget() { }
        public EnbTicketState Take(Span<byte> ticket, Span<byte> why)
        {
            "madeup"u8.CopyTo(ticket);
            return EnbTicketState.Given;
        }

        public void TakeScreenshot() { }
        public bool TutorialCompleted { get; set; } = true;
        public void OpenAccountPage() { }

        public EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector)
        {
            var game = new EnbGameTask(this, name, password);
            game.Start(join, (uint)sector);
            return game;
        }

        public EnbConnection* ConnectToMaster(uint address) => &(Master = Open($"master {address}"))->Base;
        public EnbConnection* ConnectTo(uint address, ushort port) => &(Sector = Open($"sector {port}"))->Base;
        public EnbOptionsManager LoadOptions(long avatar) => EnbSClientSequenceTests.OwnOptions();
        public void SessionEnds(EnbSClient client) { }
        public void SaveOptions(EnbOptionsManager options) => options.Destroy();
        public EnbKernelTask? MakeLogin(byte* name, byte* password, bool again) => EnbLoginTask.MakeAgain(this, name, password, again);
        public int Connections => s_open;
    }

    private static string Log()
    {
        string all = string.Join(", ", s_log);
        s_log.Clear();
        return all;
    }

    private static void Turns(EnbKernel kernel, World world, int count)
    {
        for (int i = 0; i < count; i++)
        {
            world.Now += 1000;
            kernel.Tick();
        }
    }

    private static void With(Action<EnbKernel, World> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        (s_log, s_open) = ([], 0);
        var world = new World();
        var kernel = new EnbKernel(world);
        try { body(kernel, world); }
        finally
        {
            if (kernel.Front04 is EnbLoginTask login) login.Quit();
            Turns(kernel, world, 1);
            kernel.Shutdown();
            kernel.Destroy();
        }

        Assert.Equal((0, 0), (kernel.Count18, s_open));
    });

    // From the first screen of the login to the frame of the sclient in the sector.
    private static EnbGameTask Enter(EnbKernel kernel, World world, EnbLoginTask login)
    {
        world.Global->Answer = EnbLoginTaskTests.List((0, 11, "Aaa", 0, 0, 0)).Make(0x70);
        login.SetMode(EnbLoginTask.ModeWaits);
        Turns(kernel, world, 2);
        Assert.Equal(EnbLoginTask.ModeCharacters, login.Mode24);
        login.Slot1080 = 0;
        login.Enter();
        world.Global->Answer = EnbLoginTaskTests.Ticket(5).Make(0x6F);
        Turns(kernel, world, 1);
        Assert.Same(login, kernel.Front04);
        Turns(kernel, world, 1);
        var game = Assert.IsType<EnbGameTask>(kernel.Front04);
        Assert.Equal(1, kernel.Count18);                     // the login has gone, with its view and its connection
        Assert.True(login.View10 is null && login.Connection2C == null && login.Kernel04 is null);
        Assert.Equal(77u, game.Client78!.Join12D8.Sector);
        Assert.EndsWith("master 1011, asks for 77", Log());       // it stands behind the login, so it has its first turn in the same frame
        world.Master->Answer = new EnbPacketTestFrame().Int(9, 0x0100007F).Short(3501).Make(0x36);
        Turns(kernel, world, 1);
        Assert.Equal(("sector 3501, joins 77", EnbGameTask.Mode.Sector), (Log(), game.Mode68));
        world.Sector->Answer = new EnbPacketTestFrame().Float(-1, 2).Make(0x2A);
        Turns(kernel, world, 1);
        Assert.Equal((-1f, 2f), (game.Client78.SectorZMin, game.Client78.SectorZMax));
        return game;
    }

    private static EnbLoginTask Begin(EnbKernel kernel, World world)
    {
        var login = new EnbLoginTask(world, EnbLoginTask.ModeLogin);
        fixed (byte* name = "ann\0"u8, password = "notreal1\0"u8)
        {
            login.SetUserName(name);
            login.SetPassword(password);
        }

        Assert.True(kernel.Add(login));
        Turns(kernel, world, 1);
        Assert.Equal(("global, version", login), (Log(), kernel.Front04));
        return login;
    }

    private static void LogOff(EnbKernel kernel, World world, EnbGameTask game, int kind)
    {
        game.Client78!.LogoffKind138C = kind;
        world.Sector->Answer = new EnbPacketTestFrame().Make(0xBA);
        Turns(kernel, world, 1);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void FromTheLoginIntoASectorAndBackToTheCharactersAndInAgain() => With((kernel, world) =>
    {
        var game = Enter(kernel, world, Begin(kernel, world));

        // Back to the characters: the new login has the name and the password, and logs in by itself.
        LogOff(kernel, world, game, 3);
        var login = Assert.IsType<EnbLoginTask>(kernel.Front04);
        Assert.Equal((1, EnbLoginTask.ModeLogsIn), (kernel.Count18, login.Mode24));
        Assert.Null(game.Client78);
        Assert.Equal("global, version", Log());
        Turns(kernel, world, 1);
        Assert.Equal(("fetch ann 8, ticket", EnbLoginTask.ModeWaits), (Log(), login.Mode24));
        var second = Enter(kernel, world, login);
        Assert.NotSame(game, second);

        // Back to the first screen, which waits for the player.
        LogOff(kernel, world, second, 2);
        login = Assert.IsType<EnbLoginTask>(kernel.Front04);
        Assert.Equal((EnbLoginTask.ModeLogin, "global, version"), (login.Mode24, Log()));       // its window connects when it is made
        Turns(kernel, world, 3);
        Assert.Equal((EnbLoginTask.ModeLogin, "", false), (login.Mode24, Log(), kernel.Ends0C));
        login.Quit();
        Turns(kernel, world, 1);
        Assert.True(kernel.Ends0C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutTheGlobalServerTheWayBackIsTheFirstScreen() => With((kernel, world) =>
    {
        var game = Enter(kernel, world, Begin(kernel, world));
        world.Reachable = false;
        LogOff(kernel, world, game, 3);
        var login = Assert.IsType<EnbLoginTask>(kernel.Front04);
        Assert.Equal(EnbLoginTask.ModeLogin, login.Mode24);
        world.Reachable = true;
    });
}
