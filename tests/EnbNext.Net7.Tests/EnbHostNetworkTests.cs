using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Net7.Transport;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The network of the ported client against a server of the test's own on this PC (127.0.0.1 only; no other address is ever named here). The client is a line, as the ported tasks have it.</summary>
public sealed unsafe class EnbHostNetworkTests(ITestOutputHelper output) : IDisposable
{
    private const uint Avatar = 0x01020304, Sector = 1070;

    /// <summary>The server: the control port, the port of the Master login, the sector's; the ticket over TLS, the characters over the line to the global server. What comes in is kept; the answers are the test's. What comes over those two is kept, and
    /// answered, under numbers of its own: 0x2000 the question for a ticket, 0x2002 the ticket, 0x2004 the character that is chosen.</summary>
    internal sealed class Server : IDisposable
    {
        public readonly record struct Datagram(string To, ushort Opcode, uint Id, byte[] Body, EndPoint From);

        public readonly Socket Control = Udp(0), Handoff = Udp(0), Place = AnyPlace();
        public readonly BlockingCollection<Datagram> Seen = [];
        public readonly BlockingCollection<(ushort Opcode, byte[] Body)> Frames = [];
        public readonly ConcurrentDictionary<ushort, Func<byte[], (ushort Opcode, byte[] Body)?>> Answers = new();
        /// <summary>The two sockets of the network, as the server sees them.</summary>
        public EndPoint? Client, ControlClient;
        /// <summary>What comes is not kept, and nothing is made for it.</summary>
        public volatile bool Quiet;
        /// <summary>Who sends a datagram of the sector again when the client asks for it (0x2017): its number. Also while it is quiet.</summary>
        public volatile Action<int>? Again;
        private int _ticketLines;
        /// <summary>The connections for a ticket that are open.</summary>
        public int TicketLines => Volatile.Read(ref _ticketLines);
        private volatile bool _over;

        public static readonly X509Certificate2 Certificate = EnbGlobalServerLinkTests.SelfSigned();
        /// <summary>A connection is taken there, and nothing is ever said; or it is closed soon after it stands.</summary>
        public volatile bool SilentTickets, SilentGlobal, ShortGlobal;
        private int _globals;
        /// <summary>The connections of the line to the global server that have come.</summary>
        public int Globals => Volatile.Read(ref _globals);
        /// <summary>What has come over it, in its order.</summary>
        public readonly ConcurrentQueue<ushort> OverGlobal = [];
        private readonly List<Socket> _open = [];
        private Socket? _tickets, _global;
        private int _ticketPort, _globalPort;
        private volatile SslStream? _asked;
        private byte[] _list = [];

        public void OpenTickets() => Open(ref _tickets, ref _ticketPort, Ticket);
        public void OpenGlobal() => Open(ref _global, ref _globalPort, Characters);
        public void ShutTickets() => _tickets!.Dispose();
        public void ShutGlobal() => _global!.Dispose();

        // The second time at the port it had.
        private void Open(ref Socket? listener, ref int port, Action<Socket> serve)
        {
            var one = listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            one.Bind(new IPEndPoint(IPAddress.Loopback, port));
            one.Listen();
            port = PortOf(one);
            Run(() =>
            {
                while (true)
                {
                    var client = one.Accept();
                    lock (_open) _open.Add(client);
                    Run(() => serve(client));
                }
            });
        }

        /// <summary>The server has gone: its connections of the login are closed.</summary>
        public void Drop()
        {
            lock (_open)
            {
                foreach (var one in _open) one.Dispose();
                _open.Clear();
            }
        }

        private void Ticket(Socket socket)
        {
            if (SilentTickets) return;
            Interlocked.Increment(ref _ticketLines);
            try { Ticket(new SslStream(new NetworkStream(socket, true))); }
            finally { Interlocked.Decrement(ref _ticketLines); }
        }

        private void Ticket(SslStream line)
        {
            using var own = line;
            line.AuthenticateAsServer(Certificate);
            byte[] bytes = new byte[0x1000];
            int count = 0;
            while (bytes.AsSpan(0, count).IndexOf("\r\n\r\n"u8) < 0)
            {
                int got = line.Read(bytes, count, bytes.Length - count);
                if (got == 0) return;
                count += got;
            }
            _asked = line;
            if (Answer(0x2000, bytes[..count]) is var (_, body)) SendTicket(line, body);
            while (line.Read(bytes) > 0) { }
        }

        /// <summary>The line the last question for a ticket came over.</summary>
        public SslStream Asked => _asked!;
        /// <summary>The answer to a question that has waited for it.</summary>
        public static void SendTicket(SslStream to, byte[] body) => to.Write([.. System.Text.Encoding.Latin1.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\n\r\n"), .. body]);

        private (ushort Opcode, byte[] Body)? Answer(ushort opcode, byte[] body)
        {
            Frames.Add((opcode, body));
            return Answers.TryGetValue(opcode, out var answer) ? answer(body) : null;
        }

        private void Characters(Socket socket)
        {
            Interlocked.Increment(ref _globals);
            if (SilentGlobal) return;
            using var own = socket;
            var peer = new EnbGlobalServerLinkTests.Peer(socket);
            if (Closes(0)) return;
            if (Closes(1))
            {
                socket.Send(new byte[30]);
                return;
            }

            void Say(byte[] bytes)
            {
                if (Delay > 0) Thread.Sleep(Delay);
                if (!Single) peer.Send(bytes);
                else
                    foreach (byte b in bytes) peer.Send([b]);
            }

            if (Delay > 0) Thread.Sleep(Delay);
            peer.Meet();
            if (Closes(2)) return;
            if (ShortGlobal)
            {
                Thread.Sleep(300);
                return;
            }

            for ((ushort Opcode, byte[] Body) one; (one = peer.Frame()).Body is not null;)
            {
                OverGlobal.Enqueue(one.Opcode);
                if (one.Opcode == 0x00 && Closes(3) || one.Opcode == 0x6D && Closes(4) || one.Opcode == 0x6E && Closes(7)) return;
                if (one.Opcode is 0x6D or 0x6E && Closes(one.Opcode == 0x6D ? 5 : 8))
                {
                    Say(new byte[] { 0x40, 0, (byte)(one.Opcode + 3), 0, 1, 2, 3 });       // by half
                    return;
                }

                switch (one.Opcode)
                {
                    case 0x00: Say(Frame(0x01, new byte[4])); break;
                    case 0x6D: // the ticket behind its length, with its 0, and a second text
                        if (Answer(0x2002, one.Body[4..Array.IndexOf(one.Body, (byte)0, 4)]) is var (_, list)) Say(Frame(0x70, _list = list));
                        if (Closes(6)) return;
                        break;
                    case 0x6E:
                        if (Answer(0x2004, one.Body) is var (_, place)) Say(Frame(0x6F, Entrance(place, one.Body[3])));
                        break;
                }
            }
        }

        /// <summary>The step of the next login at which the server closes the line, once; -1: none.</summary>
        public volatile int ClosesAt = -1;
        /// <summary>How long the global server waits before each answer, in ms; and that each byte comes by itself.</summary>
        public volatile int Delay;
        public volatile bool Single;
        private bool Closes(int step) => ClosesAt == step && (ClosesAt = -1) == -1;

        // What the client gets of the server's answer and of the character's entry in the list.
        private byte[] Entrance(byte[] place, int slot)
        {
            byte[] body = new byte[0x44];
            int entry = slot * AvatarBytes;
            place.AsSpan(0x14, 4).CopyTo(body.AsSpan(0x14));
            _list.AsSpan(entry + 4, 4).CopyTo(body.AsSpan(0x18));
            _list.AsSpan(entry + 0x20, 4).CopyTo(body.AsSpan(0x20));
            body.AsSpan(0x20, 4).Reverse();
            "MY_Avatar_Ticket"u8.CopyTo(body.AsSpan(0x30));
            return body;
        }

        /// <summary>The list of the characters: five of 0x176 bytes and what follows them.</summary>
        public const int ListBytes = 0x7FA, AvatarBytes = 0x176;

        public Server()
        {
            Run(() => Take("control", Control));
            Run(() => Take("handoff", Handoff));
            Run(() => Take("sector", Place));
            Answers[0x1000] = _ => (0x1001, new byte[4]);
            OpenTickets();
            OpenGlobal();
        }

        public static int PortOf(Socket socket) => ((IPEndPoint)socket.LocalEndPoint!).Port;

        public Net7ServerOptions Options => new() { Host = "localhost", TicketTcpPort = _ticketPort, GlobalTcpPort = _globalPort, MasterControlUdpPort = PortOf(Control), MasterHandoffUdpPort = PortOf(Handoff) };

        private static Socket Udp(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try { socket.Bind(new IPEndPoint(IPAddress.Loopback, port)); }
            catch
            {
                socket.Dispose();
                throw;
            }
            return socket;
        }

        // A sector's port is one of these.
        private static Socket AnyPlace()
        {
            for (int port = 3990; ; port--)
                try { return Udp(port); }
                catch (SocketException) when (port > 3600) { }
        }

        private static void Run(Action work) => new Thread(() =>
        {
            try { work(); }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException or IOException or AuthenticationException) { }
        }) { IsBackground = true, Name = "test server" }.Start();

        private void Take(string name, Socket socket)
        {
            byte[] buffer = new byte[0x10000];
            var sender = new SocketAddress(AddressFamily.InterNetwork);
            while (!_over)
            {
                int length;
                try { length = socket.ReceiveFrom(buffer, SocketFlags.None, sender); }
                catch (SocketException) when (!_over) { continue; }         // the other end of an earlier send has gone
                if (Again is { } again && length >= 16 && BitConverter.ToUInt16(buffer, 2) == 0x2017)
                {
                    again(BitConverter.ToInt32(buffer, 12));
                    continue;
                }

                if (Quiet) continue;
                EndPoint from = new IPEndPoint(IPAddress.Any, 0).Create(sender);
                Assert.Equal(length, BitConverter.ToInt16(buffer, 0));
                var one = new Datagram(name, BitConverter.ToUInt16(buffer, 2), BitConverter.ToUInt32(buffer, 4), buffer[12..length], from);
                if (name == "handoff") Client = from;
                if (name == "control") ControlClient = from;
                Seen.Add(one);
                if (Answers.TryGetValue(one.Opcode, out var answer) && answer(one.Body) is var (opcode, body)) Send(socket, from, 0, opcode, body);
            }
        }

        public static void Send(Socket socket, EndPoint to, uint id, ushort opcode, byte[] body, int number = 0)
        {
            byte[] all = new byte[12 + body.Length];
            BitConverter.TryWriteBytes(all, (ushort)all.Length);
            BitConverter.TryWriteBytes(all.AsSpan(2), opcode);
            BitConverter.TryWriteBytes(all.AsSpan(4), id);
            BitConverter.TryWriteBytes(all.AsSpan(8), number);
            body.CopyTo(all, 12);
            socket.SendTo(all, to);
        }

        /// <summary>The next one with that opcode; the others go.</summary>
        public Datagram Next(ushort opcode)
        {
            while (Seen.TryTake(out var one, 10_000))
                if (one.Opcode == opcode) return one;
            throw new TimeoutException($"No 0x{opcode:X} has come.");
        }

        public byte[] NextFrame(ushort opcode)
        {
            Assert.True(Frames.TryTake(out var one, 10_000));
            Assert.Equal(opcode, one.Opcode);
            return one.Body;
        }

        public void Dispose()
        {
            _over = true;
            foreach (var socket in (Socket?[])[Control, Handoff, Place, _tickets, _global]) socket?.Dispose();
            Drop();
        }
    }

    private readonly Server _server = new();
    private readonly ConcurrentQueue<Exception> _told = [];
    private EnbHostNetwork? _network;
    private bool _faultsAreMeant;

    private EnbHostNetwork Network(EnbHostNetwork.ShipPlace? ship = null, byte[]? map = null, Net7ServerOptions? options = null)
    {
        _network = new EnbHostNetwork(options ?? _server.Options) { GlobalRest = 0, Failed = _told.Enqueue, Ship = ship, GalaxyMap = map };
        NextReconnectTests.Trust(_network);
        return _network;
    }

    public void Dispose()
    {
        _network?.Dispose();
        _server.Dispose();
        if (!_faultsAreMeant) Assert.Empty(_told);
    }

    private static byte[] Frame(ushort opcode, params byte[] body)
    {
        byte[] all = new byte[4 + body.Length];
        BitConverter.TryWriteBytes(all, (ushort)all.Length);
        BitConverter.TryWriteBytes(all.AsSpan(2), opcode);
        body.CopyTo(all, 4);
        return all;
    }

    private static byte[] Text(string text) => Encoding.Latin1.GetBytes(text);
    private static byte[] Little(params int[] numbers) => [.. numbers.SelectMany(BitConverter.GetBytes)];
    private static byte[] Big(params int[] numbers) => [.. numbers.SelectMany(n => BitConverter.GetBytes(BinaryPrimitives.ReverseEndianness(n)))];

    private static void Until(Func<bool> done, string what)
    {
        var since = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(10), what);
            Thread.Sleep(2);
        }
    }

    /// <summary>The client's side of a connection: what the ported tasks do with it, frame by frame.</summary>
    private sealed class Client(EnbConnection* connection)
    {
        private readonly List<byte> _have = [];
        public EnbTcpConnection* Tcp => (EnbTcpConnection*)connection;

        public void Write(byte[] bytes)
        {
            fixed (byte* at = bytes) Assert.Equal(bytes.Length, Tcp->Line->Write(at, bytes.Length));
        }

        /// <summary>The next frame, or null when the connection has ended.</summary>
        public (ushort Opcode, byte[] Body)? Read(int seconds = 10)
        {
            var since = Stopwatch.StartNew();
            byte* block = stackalloc byte[0x1000];
            while (true)
            {
                if (_have.Count >= 4 && _have[0] + (_have[1] << 8) is var size && _have.Count >= size)
                {
                    byte[] all = [.. _have.Take(size)];
                    _have.RemoveRange(0, size);
                    return (BitConverter.ToUInt16(all, 2), all[4..]);
                }
                int got = Tcp->Line->Read(block, 0x1000);
                if (got > 0) _have.AddRange(new ReadOnlySpan<byte>(block, got));
                else if (got == 0) return null;
                else if (since.Elapsed.TotalSeconds > seconds) throw new TimeoutException("No frame has come.");
                else Thread.Sleep(1);
            }
        }

        public byte[] Next(ushort opcode)
        {
            var one = Read();
            Assert.Equal(opcode, one?.Opcode);
            return one!.Value.Body;
        }

        public void Delete() => EnbConnection.Delete(connection);
    }

    private static bool Ticket(EnbHostNetwork network, string name, string password, out string ticket, out string why)
    {
        byte* a = stackalloc byte[0x200], b = stackalloc byte[0x200];
        Text(name + "\0").CopyTo(new Span<byte>(a, 0x200));
        Text(password + "\0").CopyTo(new Span<byte>(b, 0x200));
        Span<byte> got = stackalloc byte[0x101], reason = stackalloc byte[0x200];
        network.Tickets.Ask(a, b);
        var state = EnbTicketState.Waits;
        for (var since = Stopwatch.StartNew(); (state = network.Tickets.Take(got, reason)) == EnbTicketState.Waits; Thread.Sleep(2)) Assert.True(since.Elapsed.TotalSeconds < 40);
        bool good = state == EnbTicketState.Given;
        ticket = Encoding.Latin1.GetString(got[..got.IndexOf((byte)0)]);
        why = Encoding.Latin1.GetString(reason[..reason.IndexOf((byte)0)]);
        return good;
    }

    private static bool Stands(Client client) => ((EnbConnection*)client.Tcp)->Vt->IsConnected((EnbConnection*)client.Tcp);

    /// <summary>The line to the global server does not come: what the player reads of it.</summary>
    private static string WhyNotConnected(EnbHostNetwork network)
    {
        var global = new Client(network.ConnectToGlobal());
        Assert.Null(global.Read(40));
        Assert.False(Stands(global));
        global.Delete();
        return network.WhyNotConnected;
    }

    /// <summary>No thread of the network ends the process, also when what hears of the fault fails itself.</summary>
    [Fact]
    public void A_name_that_no_host_can_have_and_a_log_that_fails_cost_only_the_login()
    {
        int told = 0;
        using var network = new EnbHostNetwork(_server.Options with { Host = new string('a', 300) }) { GlobalRest = 0, Failed = _ => { Interlocked.Increment(ref told); throw new InvalidOperationException("the log is full"); } };
        for (int i = 1; i <= 2; i++)
        {
            Assert.False(Ticket(network, "madeup", "notreal1", out string ticket, out string why));
            Assert.Equal("", ticket);
            Assert.EndsWith("(INV-300)", why);
            Assert.Equal("The server is not responding. It may be offline or busy. Please try again shortly.", WhyNotConnected(network));
            Assert.Equal(2 * i, told);
        }
    }

    /// <summary>The thread that sends looks after the lines too: when it ends by a fault they are closed, and the end of the session waits for nobody.</summary>
    [Fact]
    public void AFaultOfTheThreadThatSendsEndsTheSession()
    {
        _faultsAreMeant = true;
        AnswerLogin();
        var network = Network();
        var global = Characters(network);
        var session = network.Session!;
        session.Looking = () => throw new ArithmeticException("made up");
        Until(() => session.Over, "the session is over");
        Assert.Null(global.Read());
        Assert.IsType<ArithmeticException>(Assert.Single(_told));
        Assert.True(network.IsOver);
        var end = new Thread(session.Dispose) { IsBackground = true };
        end.Start();
        Assert.True(end.Join(10000), "the end waits for good");
        global.Delete();
        Characters(network).Delete(); // and the player can go on
    }

    /// <summary>In a process of the tests the player's own settings are nobody's to write.</summary>
    [InstalledRetailFact]
    public void TheSettingsOfThePlayerAreNotWrittenFromATest()
        => Assert.Equal((null, "a place"), (EnbNext.Installation.EnbInstallSettings.PlaceFor(null), EnbNext.Installation.EnbInstallSettings.PlaceFor("a place")));

    private void AnswerLogin()
    {
        _server.Answers[0x2000] = _ => (0x2001, Text("Valid=TRUE\r\nTicket=some-made-up-ticket\r\n"));
        _server.Answers[0x2002] = _ => (0x70, new byte[Server.ListBytes]);
        _server.Answers[0x2004] = _ => (0x6F, new byte[0x18]);
        _server.Answers[0x200F] = _ => null;
        _server.Answers[0x2008] = _ => (0x2009, [.. Little((int)Sector), .. BitConverter.GetBytes((ushort)Server.PortOf(_server.Place))]);
        _server.Answers[0x2026] = _ => (0x2027, BitConverter.GetBytes((ushort)Server.PortOf(_server.Place)));
    }

    /// <summary>To the characters: the ticket, and the line to the global server with it.</summary>
    private Client Characters(EnbHostNetwork network)
    {
        Assert.True(Ticket(network, "somebody", "a made up one", out string ticket, out string why), why);
        var global = new Client(network.ConnectToGlobal());
        global.Write(Frame(0x6D, [.. new byte[4], .. Text(ticket + "\0")]));
        global.Next(0x70);
        return global;
    }

    /// <summary>A character is chosen, and the line to the global server is let go of.</summary>
    private void Login(EnbHostNetwork network)
    {
        var global = Characters(network);
        global.Write(Frame(0x6E, Big(0)));
        global.Next(0x6F);
        global.Delete();
        Until(() => network.Connections == 0, "the line to the global server has gone");
        network.Session!.Proxy.CheckHostSends = true;            // no send of the host waits
    }

    /// <summary>From the ticket into the sector, as the ported tasks go; answers the sector's connection.</summary>
    private Client Enter(EnbHostNetwork network)
    {
        AnswerLogin();
        Login(network);
        return EnterSector(network);
    }

    private Client EnterSector(EnbHostNetwork network)
    {
        var master = new Client(network.ConnectToMaster());
        master.Write(Frame(0x35, [.. new byte[0x10], .. Big((int)Avatar, (int)Sector)]));
        byte[] way = master.Next(0x36);
        Assert.Equal([.. Big((int)Sector), 127, 0, 0, 1], way[..8]);
        master.Delete();
        var sector = new Client(network.ConnectToSector());
        sector.Write(Frame(0x02, new byte[0x44]));
        var login = _server.Next(0x02);
        Assert.Equal(("sector", Avatar), (login.To, login.Id));
        return sector;
    }

    // ---- the login

    [Fact]
    public void TheTicketComesOverALinkOfItsOwn()
    {
        AnswerLogin();
        var network = Network();
        network.Begin();
        Assert.True(Ticket(network, "some body", "p@ss-wörd", out string ticket, out string why));
        Assert.Equal(("some-made-up-ticket", ""), (ticket, why));
        Assert.Equal(0xF6, BitConverter.ToInt32(_server.Next(0x1000).Body));
        Assert.StartsWith("GET /AuthLogin?username=some%20body&password=p%40ss-w\u00F6rd&", Encoding.Latin1.GetString(_server.NextFrame(0x2000)));
        // Back at the login: another link, for the first one has served.
        Assert.True(Ticket(network, "another", "", out _, out _));
        _server.NextFrame(0x2000);
        Until(() => _server.TicketLines == 0, "both are closed");
        Until(() => !network.IsOver, "the proxy part");
        network.Dispose();
        // Behind the end nothing begins any more.
        while (_server.Seen.TryTake(out _)) { }
        network.Begin();
        Thread.Sleep(300);
        Assert.Empty(_server.Seen);
    }

    [Fact]
    public void ALoginThatIsRefusedSaysWhy()
    {
        _server.Answers[0x2000] = _ => (0x2001, Text("Valid=FALSE\nreasoncode=INV-100\nreasontext= The name or the password is wrong. \n"));
        var network = Network();
        Assert.False(Ticket(network, "somebody", "x", out string ticket, out string why));
        Assert.Equal(("", "The name or the password is wrong."), (ticket, why));
    }

    [Fact]
    public void AnAddressThatDoesNotAnswerIsToldAndTriedAgain()
    {
        _server.Answers.TryRemove(0x1000, out _);
        var network = Network();
        var since = Stopwatch.StartNew();
        Assert.Equal("The server is not responding. It may be offline or busy. Please try again shortly.", WhyNotConnected(network));
        Assert.InRange(since.Elapsed.TotalSeconds, 4, 9);
        Assert.Equal(5, _server.Seen.Count);
        Assert.True(network.IsOver);
        Assert.True(network.ConnectToMaster() == null && network.ConnectToSector() == null);
        // It is there now, and the player tries again.
        AnswerLogin();
        _server.Answers[0x1000] = _ => (0x1001, new byte[4]);
        Characters(network).Delete();
    }

    [Fact]
    public void AServerThatGoesDuringTheLoginDoesNotHoldTheClient()
    {
        _faultsAreMeant = true;
        _server.Answers[0x2000] = _ =>
        {
            _server.Drop();
            return null;
        };
        var network = Network();
        network.Begin();
        Until(() => !network.IsOver, "the proxy part");
        var since = Stopwatch.StartNew();
        Assert.False(Ticket(network, "somebody", "x", out _, out string why));
        Assert.EndsWith("(INV-300)", why);
        Assert.True(since.Elapsed.TotalSeconds < 5);
        // Nobody listens for the question at all.
        _server.ShutTickets();
        Assert.False(Ticket(network, "somebody", "x", out _, out why));
        Assert.EndsWith("(INV-300)", why);
        Assert.False(network.IsOver);
        // Told by its type alone.
        Assert.All(_told, fault => Assert.Matches("^The login's link to the server: System\\.[A-Za-z.]+$", fault.Message));
        Assert.EndsWith(" System.Net.Sockets.SocketException", _told.Last().Message);
    }

    /// <summary>The game goes on while the server is looked for and while it does not answer.</summary>
    [Fact]
    public void TheGamesThreadNeverWaits()
    {
        _server.Answers.TryRemove(0x1000, out _);
        _server.SilentTickets = true;
        _faultsAreMeant = true;                  // the two questions that nobody waits for
        var network = Network();
        var since = Stopwatch.StartNew();
        byte* text = stackalloc byte[2];
        (text[0], text[1]) = ((byte)'x', 0);
        network.Tickets.Ask(text, text);
        Assert.Equal(EnbTicketState.Waits, network.Tickets.Take(new byte[0x101], new byte[0x200]));
        EnbConnection.Delete(network.ConnectToGlobal());
        network.Tickets.Forget();
        network.Tickets.Ask(text, text);
        network.Dispose();
        Assert.True(since.Elapsed.TotalSeconds < 2);
    }

    [Fact]
    public void AServerThatStartsSaysSo()
    {
        _server.Answers[0x1000] = _ => (0x100B, []);
        var network = Network();
        Assert.Equal("Server is still starting up - should be online within 5 minutes", WhyNotConnected(network));
        _server.Answers[0x1000] = _ => (0x1009, Little(251));
        Assert.Equal("The server requires a different client version (2.51). Please check for an EnbNext update.", WhyNotConnected(network));
    }

    [Fact]
    public void TheCharactersComeToTheClientsGlobalServer()
    {
        AnswerLogin();
        byte[] list = new byte[Server.ListBytes];
        new Random(1).NextBytes(list);
        _server.Answers[0x2002] = _ => (0x70, list);
        var network = Network();
        var global = new Client(network.ConnectToGlobal());
        // The version and the ticket in one write, and the ticket's frame cut in two.
        byte[] both = [.. Frame(0, Big(42, 0)), .. Frame(0x6D, [.. new byte[4], .. Text("some-ticket\0")])];
        global.Write(both[..20]);
        Assert.Equal(new byte[4], global.Next(1));
        global.Write(both[20..]);
        Assert.Equal(list, global.Next(0x70));
        Assert.Equal(Text("some-ticket"), _server.NextFrame(0x2002));
        global.Write(Frame(0x6E, Big(3)));
        global.Next(0x6F);
        Assert.Equal(Big(3), _server.NextFrame(0x2004));
        global.Delete();
        // The next one is served as well.
        global = new Client(network.ConnectToGlobal());
        global.Write(Frame(0, Big(42, 0)));
        global.Next(1);
        global.Delete();
        // A frame shorter than its header: there is no next one, and the client hears of it.
        var master = new Client(network.ConnectToMaster());
        master.Write([2, 0, 1, 0]);
        Assert.Null(master.Read());
        master.Delete();
    }

    // ---- the sector

    [Fact]
    public void WhatTheClientWritesGoesToTheSectorAndBack()
    {
        var network = Network(map: Frame(0x97, 1, 2, 3));
        var sector = Enter(network);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2011, []);
        Assert.Equal([1, 2, 3], sector.Next(0x97));
        for (int i = 0; i < 300; i++) sector.Write(Frame(0x33, Little(i)));
        for (int i = 0; i < 300; i++) Assert.Equal(Little(i), _server.Next(0x33).Body);
        for (int i = 0; i < 300; i++)
        {
            Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(i)));
            if (i % 50 == 49) for (int k = i - 49; k <= i; k++) Assert.Equal(Little(k), sector.Next(0x1D));
        }
        // At once, not with the next look of the thread that sends: ten one behind the other, the best of three.
        double best = double.MaxValue;
        for (int k = 0; k < 3; k++)
        {
            var since = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++)
            {
                sector.Write(Frame(0x33, Little(i)));
                _server.Next(0x33);
            }
            best = Math.Min(best, since.Elapsed.TotalMilliseconds);
        }
        Assert.True(best < 500, $"{best} ms");
        // From another address of the server's own PC, another avatar's, a length that is not its own: nobody's.
        Server.Send(_server.Place, _server.Client!, Avatar + 1, 0x2010, Frame(0x1D, Little(-1)));
        _server.Place.SendTo(new byte[7], _server.Client!);
        _server.Place.SendTo([13, 0, 0x10, 0x20, 0, 0, 0, 0, 0, 0, 0, 0], _server.Client!);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(-2)));
        Assert.Equal(Little(-2), sector.Next(0x1D));
        sector.Delete();
    }

    [Fact]
    public void AnotherSectorIsAnotherConnection()
    {
        var network = Network();
        var first = Enter(network);
        var second = EnterSector(network);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(5)));
        Assert.Equal(Little(5), second.Next(0x1D));
        // The first one is still the client's until it lets go of it; what it writes last is not lost.
        first.Write(Frame(0x33, Little(77)));
        Assert.Equal(Little(77), _server.Next(0x33).Body);
        first.Delete();
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(6)));
        Assert.Equal(Little(6), second.Next(0x1D));
        Until(() => network.Connections == 1, "the host has let go of the first one's end"); // it does so on its own thread, behind Delete
        second.Delete();
        // With the client's end gone the proxy part has none to write to: the line is freed.
        Until(() => network.Connections == 0, "the host has let go of its end");
        Assert.True(network.Session!.Proxy.Line == null);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(7)));
        Assert.False(network.IsOver);
    }

    [Fact]
    public void BehindALogoffTheConnectionEndsAndTheNextOneIsServed()
    {
        var network = Network();
        var sector = Enter(network);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0xBA, Little(1)));
        Assert.Equal(Little(1), sector.Next(0xBA));
        Assert.Null(sector.Read());
        Until(() => network.Session!.Lines == 0, "the host has let go of its end");
        Assert.False(EnbLineWakes.Has(sector.Tcp->Line));       // nobody waits for it; the next line can have its place
        // To the characters and in again.
        var again = Enter(network);
        Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(5)));
        Assert.Equal(Little(5), again.Next(0x1D));
        sector.Delete();
        again.Delete();
    }

    [Fact]
    public void AServerThatEndsTheSessionClosesTheClientsConnections()
    {
        var network = Network();
        var sector = Enter(network);
        var global = Characters(network);
        var old = network.Session!;
        Server.Send(_server.Control, _server.ControlClient!, 0, 0x100B, []);
        Assert.Null(sector.Read());
        Assert.Null(global.Read());
        Until(() => network.IsOver, "it is over");
        Assert.Equal("Server is still starting up - should be online within 5 minutes", network.Notice);
        Until(() => network.Connections == 0, "all have gone");
        sector.Delete();
        global.Delete();
        // The next login begins with a new proxy part, and of the old one nothing is left.
        var again = Enter(network);
        Until(() => old.Threads == 0 && old.Proxy.IsFreed, "the old one has ended");
        Assert.False(network.IsOver);
        again.Delete();
    }

    [Fact]
    public void TheClientCanGoWhileTheServerHasNotAnswered()
    {
        AnswerLogin();
        _server.Answers.TryRemove(0x2008, out _);
        var network = Network();
        Login(network);
        var master = new Client(network.ConnectToMaster());
        master.Write(Frame(0x35, [.. new byte[0x10], .. Big((int)Avatar, (int)Sector)]));
        _server.Next(0x2008);
        // The answer is no port of a sector: it is asked for until the client goes.
        _server.Answers[0x2026] = _ => (0x2027, [1, 0]);
        _server.Answers[0x2008] = _ => (0x2009, [.. Little((int)Sector), 1, 0]);
        _server.Next(0x2026);
        _server.Next(0x2026);
        master.Delete();
        Until(() => network.Session!.Lines == 0, "the thread of the connection has ended");
        while (_server.Seen.TryTake(out _)) { }
        Thread.Sleep(600);
        Assert.DoesNotContain(_server.Seen, d => d.Opcode == 0x2026);
    }

    // ---- threads

    [Fact]
    public void AFaultOnAThreadIsToldAndTheThreadGoesOn()
    {
        _faultsAreMeant = true;
        int asked = 0;
        var network = Network(ship: (_, _) => Interlocked.Increment(ref asked) <= 3 ? throw new InvalidOperationException("ship") : false);
        var sector = Enter(network);
        for (int i = 0; i < 5; i++) sector.Write(Frame(0x9B, Little(i)));           // each one asks for the ship's place
        Until(() => !_told.IsEmpty, "it is told");
        sector.Write(Frame(0x33, Little(9)));
        Assert.Equal(Little(9), _server.Next(0x33).Body);
        Assert.All(_told, ex => Assert.Equal("ship", ex.Message));
        Assert.False(network.IsOver);
        // One that never works ends the connection, not the process.
        asked = int.MinValue;
        // It can be over before the last one is written.
        for (int i = 0; i < 25; i++)
            fixed (byte* at = Frame(0x9B, Little(i)))
                if (sector.Tcp->Line->Write(at, 8) == 0) break;
        Assert.Null(sector.Read(3));            // by this thread; the one of the proxy part, which asks for the ship too, needs longer
        sector.Delete();
    }

    [Fact]
    public void AReceiverThatFailsTimeAfterTimeEndsTheConnection()
    {
        _faultsAreMeant = true;
        var network = Network();
        var sector = Enter(network);
        var global = Characters(network);
        // The server's 0x2005 is answered with a 0x200F at once, on the receiving thread; here that send fails.
        var proxy = network.Session!.Proxy;
        var way = typeof(EnbProxy).GetField("_send", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var send = (EnbProxySend)way.GetValue(proxy)!;
        EnbProxySend fails = (from, port, datagram, length) =>
        {
            if (*(ushort*)(datagram + 2) == 0x200F) throw new InvalidOperationException("send");
            send(from, port, datagram, length);
        };
        way.SetValue(proxy, fails);
        void Error() => Server.Send(_server.Place, _server.Client!, Avatar, 0x2005, Little(1));
        // Nineteen, one that is good, and nineteen again: it goes on.
        for (int i = 0; i < 38; i++)
        {
            Error();
            Until(() => _told.Count == i + 1, "it is told");
            if (i != 18) continue;
            Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, Little(5)));
            Assert.Equal(Little(5), sector.Next(0x1D));
        }
        Assert.False(network.IsOver);
        Error();
        Assert.Null(sector.Read());
        Until(() => network.IsOver, "it is over");
        sector.Delete();
        global.Delete();
    }

    [Fact]
    public void TheEndComesWhileEverythingArrives()
    {
        for (int round = 0; round < 6; round++)
        {
            var network = Network();
            var sector = Enter(network);
            var session = network.Session!;
            bool over = false;
            var server = new Thread(() =>
            {
                for (int i = 0; !Volatile.Read(ref over); i++)
                {
                    Server.Send(_server.Place, _server.Client!, Avatar, 0x2010, Frame(0x1D, new byte[400]));
                    Server.Send(_server.Place, _server.Client!, Avatar, 0x2016, Frame(0x1D, new byte[100]), i);
                }
            });
            var client = new Thread(() =>
            {
                byte[] frame = Frame(0x33, new byte[200]);
                fixed (byte* at = frame)
                    while (!Volatile.Read(ref over)) sector.Tcp->Line->Write(at, frame.Length);
            });
            server.Start();
            client.Start();
            Thread.Sleep(30 * round);
            var since = Stopwatch.StartNew();
            network.Dispose();
            network.Dispose();
            // All that the flood has left goes out first (up to 25,000 datagrams, which no client makes): half a second as a rule, some seconds on a PC under load.
            Assert.True(since.Elapsed.TotalSeconds < 20);
            Assert.Equal(0, session.Threads);
            Assert.Equal(0, session.Lines);
            Assert.True(session.Proxy.IsFreed);
            Assert.False(sector.Tcp->Line->IsOpen);
            Volatile.Write(ref over, true);
            server.Join();
            client.Join();
            sector.Delete();
            Assert.True(network.ConnectToSector() == null);
            Assert.False(Ticket(network, "somebody", "x", out _, out _));
            while (_server.Seen.TryTake(out _)) { }
        }
    }

    [Fact]
    public void WhatWasSentBeforeTheEndStillGoes()
    {
        var network = Network();
        var sector = Enter(network);
        for (int i = 0; i < 100; i++) sector.Write(Frame(0x33, Little(i)));
        for (int i = 0; i < 100; i++) _server.Next(0x33);
        network.Session!.Proxy.SendIfForwarding(network.Session.Proxy.Sector, 0x34, null, 0);
        network.Dispose();
        _server.Next(0x34);
        sector.Delete();
    }

    /// <summary>Several clients on this PC that quit in the same moment: each server hears what its client sent last, and none waits for another.</summary>
    [Fact]
    public void SeveralThatEndAtOnceAllSaySo()
    {
        var all = Enumerable.Range(0, 4).Select(_ => new EnbHostNetworkTests(output)).ToArray();
        try
        {
            var networks = all.Select(one => one.Network()).ToArray();
            var sectors = all.Select((one, i) => one.Enter(networks[i])).ToArray();
            using var together = new Barrier(all.Length);
            var took = new TimeSpan[all.Length];
            var ends = networks.Select((network, i) => new Thread(() =>
            {
                together.SignalAndWait();
                var since = Stopwatch.StartNew();
                network.Session!.Proxy.SendIfForwarding(network.Session.Proxy.Sector, 0x34, null, 0);
                network.Dispose();
                took[i] = since.Elapsed;
            })).ToArray();
            foreach (var end in ends) end.Start();
            foreach (var end in ends) end.Join();
            foreach (var one in all) one._server.Next(0x34);
            Assert.All(took, time => Assert.True(time < TimeSpan.FromSeconds(2), time.ToString()));
            foreach (var sector in sectors) sector.Delete();
        }
        finally { foreach (var one in all) one.Dispose(); }
    }

    [Fact]
    public void PlayingMakesNoGarbage()
    {
        var network = Network();
        var sector = Enter(network);
        byte[] frame = Frame(0x33, new byte[40]), datagram = [64, 0, 0x10, 0x20, .. BitConverter.GetBytes(Avatar), 0, 0, 0, 0, .. Frame(0x1D, new byte[48])];
        byte* block = stackalloc byte[0x1000];
        var to = _server.Client!.Serialize();
        _server.Quiet = true;
        void Round()
        {
            fixed (byte* at = frame) sector.Tcp->Line->Write(at, frame.Length);
            _server.Place.SendTo(datagram, SocketFlags.None, to);
            for (int got = 0; got < 52;)
            {
                int n = sector.Tcp->Line->Read(block, 0x1000);
                if (n > 0) got += n;
                else Thread.Sleep(0);
            }
        }
        for (int i = 0; i < 300; i++) Round();
        // All threads of the process, so other tests can be in it: the quietest of many.
        long made = long.MaxValue;
        for (int k = 0; k < 40; k++)
        {
            long before = GC.GetTotalAllocatedBytes(true);
            for (int i = 0; i < 100; i++) Round();
            made = Math.Min(made, GC.GetTotalAllocatedBytes(true) - before);
        }
        output.WriteLine($"{made} bytes in 100 rounds");
        Assert.InRange(made, 0, 1000);
        sector.Delete();
    }

    [Fact]
    public void TheOutboxKeepsTheOrderAndTheRoom()
    {
        var box = new EnbHostOutbox();
        var got = new List<(object, ushort, int)>();
        var failed = new List<Exception>();
        object a = new(), b = new();
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 500; i++) box.Put(i % 3 == 0 ? a : b, (ushort)i, Enumerable.Repeat((byte)i, i).ToArray());
            box.Send((to, number, bytes) =>
            {
                if (number == 100) throw new IOException("one");
                Assert.True(bytes.IndexOfAnyExcept((byte)number) < 0);
                got.Add((to, number, bytes.Length));
            }, failed.Add);
        }
        Assert.True(box.IsClear);
        Assert.Equal(3, failed.Count);
        Assert.Equal(3 * 499, got.Count);
        Assert.Equal(Enumerable.Range(0, 500).Where(i => i != 100).Select(i => (i % 3 == 0 ? a : b, (ushort)i, i)), got.Take(499));
        box.Send((_, _, _) => Assert.Fail("nothing is there"), failed.Add);
        box.Put(a, 1, [1, 2, 3]);
        Assert.False(box.IsClear);
        box.Dispose();
        box.Put(a, 1, [1, 2, 3]);           // behind the end: nothing
    }

    // ---- what the server really sent

    /// <summary>The datagrams of the recorded sessions, sent by the test's server: through the sockets the client gets the same frames as without them.</summary>
    [Fact]
    [Trait("Category", "Heavy")]
    public void TheRecordedSessionsComeThroughTheSockets()
    {
        string[] files = EnbRecordedSessions.Files();
        if (files.Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }
        int played = 0;
        var options = _server.Options with { ProxyFeatures = Net7FeatureFlags.None };
        foreach (string file in files.OrderByDescending(f => new FileInfo(f).Length).Take(3))
        {
            // The longest row without a gap, each number once; the recordings were made without /POPT.
            List<SortedDictionary<int, byte[]>> stays = [new()];
            foreach (var frame in EnbWireFile.ReadFrames(file))
            {
                if (frame.Direction != EnbWireDirection.Inbound || frame.Transport != EnbWireTransport.Udp || frame.WireBytes.Length < 12 || BitConverter.ToUInt16(frame.WireBytes, 2) != 0x2016) continue;
                byte[] wire = [.. frame.WireBytes];
                int number = BitConverter.ToInt32(wire, 8);
                if (stays[^1].Count != 0 && number < stays[^1].Keys.Last() - 200) stays.Add(new());
                // A whole frame of more than 512 bytes would be the start of a split there (EnbRecordedSessions).
                if (wire.Length > 12 + 512 && BitConverter.ToInt16(wire, 12) == wire.Length - 12) wire = [12, 0, .. wire.AsSpan(2, 10)];
                BitConverter.TryWriteBytes(wire.AsSpan(4), Avatar);
                stays[^1].TryAdd(number, wire);
            }
            List<byte[]> row = [], datagrams = [];
            int start = 0, before = -2;
            foreach (var (number, wire) in stays.SelectMany(s => s))
            {
                if (number != before + 1) row = [];
                row.Add(wire);
                before = number;
                if (row.Count <= datagrams.Count) continue;
                (datagrams, start) = (row, number - row.Count + 1);
            }
            if (datagrams.Count == 0) continue;
            played += datagrams.Count;

            List<int> direct;
            var line = EnbClientLine.Create(0);
            using (var proxy = new EnbProxy(options, static (_, _, _, _) => { }) { Line = line })
            {
                proxy.Sector.Id = proxy.Control.Id = (int)Avatar;
                proxy.Sector.Forwards = true;
                proxy.Sector.Cursor = start;
                foreach (byte[] wire in datagrams)
                {
                    fixed (byte* at = wire) proxy.Arrive(proxy.Sector, at, wire.Length, 0);
                    while (proxy.Step()) { }
                }
                direct = Opcodes(line, 0);
            }
            EnbClientLine.Release(line);
            EnbClientLine.Release(line);

            var network = Network(options: options);
            var sector = Enter(network);
            network.Session!.Proxy.Sector.Cursor = start;
            for (int i = 0; i < datagrams.Count; i++)
            {
                _server.Place.SendTo(datagrams[i], _server.Client!);
                // Not more than a socket holds: UDP itself loses the rest.
                if (i % 16 == 15) Until(() => network.Session.Proxy.Sector.LastSeen >= start + i - 16, "the datagrams come");
            }
            var got = Opcodes(sector.Tcp->Line, direct.Count);
            Assert.Equal(direct, got);
            sector.Delete();
            network.Dispose();
            output.WriteLine($"{datagrams.Count} datagrams, {direct.Count} frames");
        }
        Assert.True(played > 0);
    }

    // The frames by opcode and length; without those that the proxy part makes at a time of its own: the ends of effects and objects.
    private static List<int> Opcodes(EnbClientLine* line, int wanted)
    {
        var all = new List<int>();
        var have = new List<byte>();
        byte* block = stackalloc byte[0x1000];
        var since = Stopwatch.StartNew();
        while (true)
        {
            int got = line->Read(block, 0x1000);
            if (got > 0) have.AddRange(new ReadOnlySpan<byte>(block, got));
            int at = 0;
            while (have.Count - at >= 4 && have[at] + (have[at + 1] << 8) is var size && have.Count - at >= size)
            {
                int opcode = have[at + 2] + (have[at + 3] << 8);
                if (opcode is not (0x07 or 0x0F)) all.Add(opcode << 16 | size);
                at += size;
            }
            have.RemoveRange(0, at);
            if (got > 0) continue;
            if (all.Count >= wanted || since.Elapsed.TotalSeconds > 20) return all;
            Thread.Sleep(1);
        }
    }
}
