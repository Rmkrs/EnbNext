using System.Diagnostics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using TestHost = EnbNext.Net7.Tests.EnbClientStartTests.Host;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;

namespace EnbNext.Net7.Tests;

/// <summary>The client as it starts by itself, with the network of the host and a server of the tests on this PC: from the first picture to the login, the characters, a sector, and back. Names and passwords are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientWorldTests
{
    /// <summary>The number in the name of the options' file: the made-up ticket is for character 14.</summary>
    internal const int Avatar = 234881024;
    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static byte[] Little(params int[] numbers) => [.. numbers.SelectMany(BitConverter.GetBytes)];

    internal static void AnswerAll(Server server)
    {
        ushort place = (ushort)Server.PortOf(server.Place);
        byte[] list = EnbLoginTaskTests.List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)).ToArray(), way = EnbLoginTaskTests.Ticket(5, 1070).ToArray();
        server.Answers[0x2000] = _ => (0x2001, Encoding.Latin1.GetBytes("Valid=TRUE\r\nTicket=some-made-up-ticket\r\n"));
        server.Answers[0x2002] = _ => (0x70, list);
        server.Answers[0x2004] = _ => (0x6F, way);
        server.Answers[0x200F] = _ => null;
        server.Answers[0x2008] = _ => (0x2009, [.. Little(1070), .. BitConverter.GetBytes(place)]);
        server.Answers[0x2026] = _ => (0x2027, BitConverter.GetBytes(place));
    }

    private sealed class Client : IDisposable
    {
        public readonly TestHost Host;
        public readonly EnbClientStart Start;
        public readonly EnbHostNetwork Network;
        public readonly EnbClientWorld World;
        public readonly List<EnbSClient> Sessions = [];
        public readonly List<string> Told = [];
        public EnbLoginTask? Login;
        public bool Breaks;

        public Client(TestHost host, Server server)
        {
            Host = host;
            Network = new EnbHostNetwork(server.Options) { GlobalRest = 0, Failed = fault => { lock (Told) Told.Add(fault.ToString()); } };
            NextReconnectTests.Trust(Network);
            World = new EnbClientWorld(Network)
            {
                NextLogin = null,
                LoginMade = login => { Login = login; if (Breaks) throw new InvalidOperationException("Next's own"); },
                SessionMade = client => { Sessions.Add(client); if (Breaks) throw new InvalidOperationException("Next's own"); },
                Failed = (what, fault) =>
                {
                    lock (Told) Told.Add(what);
                    if (Breaks) throw new InvalidOperationException("the log fails too");
                },
            };
            host.Login = () => World.MakeLogin(EnbLoginTask.ModeLogin);
            Start = new EnbClientStart(host);
            Start.Start();
        }

        public void Turn()
        {
            Host.Now += 20;
            Start.Kernel!.ProcessMessages();
            Start.Kernel.Tick();
            World.Ship.Write((Start.Kernel.Front04 as EnbGameTask)?.Client78);
        }

        // The network has threads of its own; the limit is an emergency brake.
        public void Until(Func<bool> done, string what)
        {
            for (var since = Stopwatch.StartNew(); !done(); Thread.Sleep(1))
            {
                Assert.True(since.Elapsed < TimeSpan.FromSeconds(60), what + ": " + string.Join(" / ", Told));
                Turn();
            }
        }

        public EnbSClient Enter()
        {
            Until(() => Start.Kernel!.Front04 is EnbLoginTask { Connected30: true }, "the login and its connection");
            fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
            {
                Login!.SetUserName(name);
                Login.SetPassword(password);
            }

            Login.SetMode(EnbLoginTask.ModeLogsIn);
            Until(() => Login.Mode24 == EnbLoginTask.ModeCharacters, "the characters");
            Assert.True(Login.HasCharacter(0) && Login.HasCharacter(3) && !Login.HasCharacter(1));
            Login.Slot1080 = 0;
            Login.Enter();
            Until(() => Start.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector }, "the sector's server");
            return ((EnbGameTask)Start.Kernel!.Front04!).Client78!;
        }

        public void Dispose()
        {
            Start.End();
            Network.Dispose();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void FromTheStartIntoASectorAndToTheEnd()
    {
        uint before = 0;
        for (int round = 0; round < 3; round++)
        {
            using var server = new Server();
            AnswerAll(server);
            var host = new TestHost();
            EnbClientStartTests.Alone(host, () =>
            {
                if (round == 2) before = Blocks;
                using (var client = new Client(host, server))
                {
                    client.Until(() => client.Start.Kernel!.Front04 is EnbLoginTask, "the login");
                    Assert.Equal(0, EnbClientStart.Options!.Player78);
                    Assert.Equal(EnbLoginTask.ModeLogin, client.Login!.Mode24);
                    int pictures = EnbWW3D.FrameCount;
                    var session = client.Enter();
                    Assert.Same(session, Assert.Single(client.Sessions));
                    Assert.True(session.HasParts);
                    Assert.Same(session.Options, EnbClientStart.Options);
                    Assert.Equal(Avatar, EnbClientStart.Options!.Player78);
                    Assert.Equal("sector", server.Next(0x02).To);
                    Assert.Equal(1, client.Start.Kernel!.Count18);
                    Assert.True(client.Network.Connections > 0 && ((IEnbGameTaskWorld)client.World).Connections == client.Network.Connections);
                    for (int i = 0; i < 20; i++) client.Turn();
                    Assert.True(EnbWW3D.FrameCount > pictures);
                    Assert.Empty(client.Told);
                }

                Assert.Equal(["graphics", "sound", "login", "no sound", "no graphics"], host.Did);
                if (round == 2) Assert.Equal(before, Blocks);
            });
        }
    }

    /// <summary>Behind the game the login is there again with the name, and the options are still the player's (as in retail).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void BackToTheCharactersAndInAgain()
    {
        using var server = new Server();
        AnswerAll(server);
        var host = new TestHost();
        EnbClientStartTests.Alone(host, () =>
        {
            using var client = new Client(host, server);
            var session = client.Enter();
            var first = client.Login;
            _ = server.Next(0x02);
            session.LogoffKind138C = 3;
            session.Connection1124->Base.Base.Vt->Disconnect(&session.Connection1124->Base.Base);
            client.Start.Kernel!.Remove(client.Start.Kernel.Front04);
            Assert.Equal(Avatar, EnbClientStart.Options!.Player78);
            fixed (byte* name = "madeup\0"u8, password = "notreal1\0"u8)
            {
                var again = (EnbLoginTask)((IEnbGameTaskWorld)client.World).MakeLogin(name, password, true)!;
                Assert.Equal(EnbLoginTask.ModeLogsIn, again.Mode24);
                Assert.Equal("madeup", System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)again.UserName1084));
                client.Start.Kernel.Add(again);
                client.Until(() => again.Mode24 == EnbLoginTask.ModeCharacters, "the characters again");
            }

            Assert.Empty(client.Told);
        });
    }

    /// <summary>What Next does with a new login or a new session may fail; the player does not notice.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatNextAddsMayFail()
    {
        using var server = new Server();
        AnswerAll(server);
        var host = new TestHost();
        EnbClientStartTests.Alone(host, () =>
        {
            using var client = new Client(host, server) { Breaks = true };
            client.Enter();
            Assert.Equal(["What Next does with a new login failed.", "What Next does with a new session failed."], client.Told);
        });
    }

    /// <summary>A session that cannot be made (here: the file of the character's options) leaves nothing, and the login tries it again with its next turn.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ASessionThatCannotBeMadeLeavesNothing()
    {
        using var server = new Server();
        AnswerAll(server);
        var files = new EnbClientStartTests.Mine(new TestHost().Files);
        var host = new TestHost { OwnFiles = files };
        EnbClientStartTests.Alone(host, () =>
        {
            using var client = new Client(host, server);
            files.Throws = "player" + Avatar + "_options.ini";
            uint[] blocks = new uint[4];
            int failed = 0;
            for (bool entered = false; !entered;)
            {
                try
                {
                    client.Enter();
                    entered = true;
                }
                catch (IOException)
                {
                    // The login is where it was; its turn makes the session again.
                    for (; failed < blocks.Length; failed++)
                    {
                        Assert.Throws<IOException>(client.Turn);
                        blocks[failed] = Blocks;
                    }

                    files.Throws = null;
                    client.Until(() => client.Start.Kernel!.Front04 is EnbGameTask { Mode68: EnbGameTask.Mode.Sector }, "the sector's server");
                    entered = true;
                }
            }

            Assert.Equal(blocks.Length, failed);
            Assert.Equal(blocks[1], blocks[3]);
            Assert.True(Assert.Single(client.Sessions).HasParts);
        });
    }

    private sealed class Pictures : IEnbScreenshots
    {
        public (string, float, int) Taken;
        public void Take(string name, float gamma, int format) => Taken = (name, gamma, format);
    }

    [Fact]
    public void WhatTheLoginAsksOfTheHost()
    {
        using var network = new EnbHostNetwork(new EnbNext.Net7.Net7ServerOptions { Host = "127.0.0.1" });
        bool done = false;
        int pages = 0;
        var world = new EnbClientWorld(network) { NextLogin = null, HasDoneTutorial = () => done, KeepTutorial = value => done = value, AccountPage = () => pages++ };
        Assert.False(world.TutorialCompleted);
        world.TutorialCompleted = true;
        world.OpenAccountPage();
        Assert.Equal((true, true, 1), (world.TutorialCompleted, done, pages));
        Assert.Same(network.Tickets, world.Tickets);
        Assert.True(((IEnbLoginWorld)world).ConnectsMeanwhile); // with a wrong answer here the login gives up at once
        var before = EnbSClient.Screenshots;
        var pictures = new Pictures();
        EnbSClient.Screenshots = pictures;
        try { world.TakeScreenshot(); }
        finally { EnbSClient.Screenshots = before; }
        Assert.Equal(("ScreenShot", 1.3f, 1), pictures.Taken);
    }

    [Fact]
    public void ThePlaceOfTheShipIsReadWhole()
    {
        var board = new EnbShipPlaceBoard();
        float* matrix = stackalloc float[12];
        uint speed = 7;
        Assert.False(board.Read(matrix, &speed));
        Assert.Equal(7u, speed);
        bool over = false;
        int torn = 0, seen = 0;
        var reader = new Thread(() =>
        {
            float* m = stackalloc float[12];
            uint s;
            while (!Volatile.Read(ref over))
            {
                if (!board.Read(m, &s)) continue;
                seen++;
                for (int i = 0; i < 12; i++) if (m[i] != s) torn++;
            }
        });
        reader.Start();
        try
        {
            for (uint i = 1; i < 300_000 || (Volatile.Read(ref seen) == 0 && i < 100_000_000); i++)
            {
                EnbMatrix3D now = default;
                for (int k = 0; k < 12; k++) ((float*)&now)[k] = i & 0xFFFF;
                board.Write(now, i & 0xFFFF);
            }
        }
        finally
        {
            Volatile.Write(ref over, true);
            reader.Join();
        }

        Assert.True(seen > 0);
        Assert.Equal(0, torn);
        Assert.True(board.Read(matrix, &speed));
        Assert.Equal(speed, matrix[11]);
        board.Write(null);
        Assert.False(board.Read(matrix, &speed));
    }
}
