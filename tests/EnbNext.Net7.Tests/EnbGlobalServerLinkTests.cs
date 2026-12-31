using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>00829180, 00829A30, 00829BC0: the client's own line to the global server, against a server of the test's own on this PC and no other. Keys, names and tickets are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGlobalServerLinkTests : IDisposable
{
    private static readonly RSAParameters s_rsa = MakeKey();

    private static RSAParameters MakeKey()
    {
        using var key = RSA.Create(512);
        return key.ExportParameters(true);
    }

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<Thread> _servers = [];
    private readonly List<Exception> _told = [];
    private readonly ManualResetEvent _over = new(false);
    private readonly int _rooms = EnbGlobalServerLink.LiveRooms;
    private Exception? _fault;

    public EnbGlobalServerLinkTests() => _listener.Start();

    public void Dispose()
    {
        _over.Set();
        _listener.Stop();
        foreach (var server in _servers) Assert.True(server.Join(20000));
        Assert.Null(_fault);
        Assert.Empty(_told);
        Until(() => EnbGlobalServerLink.LiveRooms == _rooms, "every room is freed");
    }

    private int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    private static void Until(Func<bool> done, string what)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.ElapsedMilliseconds < 20000, what);
            Thread.Sleep(2);
        }
    }

    // ---- the server ----

    /// <summary>The server's side of one connection, written apart from the client's: it reads the key with the private half and enciphers by the book.</summary>
    internal sealed class Peer(Socket socket)
    {
        public byte[] Key = [];
        private byte[] _in = [], _out = [];
        private int _i, _j, _k, _l;

        public static byte[] Numbers(byte[] modulus, byte[] exponent) => [.. Sized(modulus), .. Sized(exponent)];
        private static byte[] Sized(byte[] bytes) => [.. BitConverter.GetBytes(BinaryPrimitives.ReverseEndianness(bytes.Length)), .. bytes];

        /// <param name="behind">What is sent in one with the end of the numbers, before the server knows the key: what the client makes of it is the answer.</param>
        public byte[] Meet(params byte[] behind)
        {
            // In three parts; with the last one comes what the server says first.
            byte[] all = Numbers(s_rsa.Modulus!, s_rsa.Exponent!);
            socket.Send(all, 0, 2, SocketFlags.None);
            Thread.Sleep(10);
            socket.Send(all, 2, all.Length - 5, SocketFlags.None);
            Thread.Sleep(10);
            socket.Send([.. all[^3..], .. behind]);
            byte[] sent = Raw(BinaryPrimitives.ReadInt32BigEndian(Raw(4)));
            var message = BigInteger.ModPow(new BigInteger(sent, true, true), new BigInteger(s_rsa.D, true, true), new BigInteger(s_rsa.Modulus, true, true));
            Assert.InRange((int)message.GetBitLength(), 480, 511); // filled up
            Start([.. message.ToByteArray(true).Take(8)]);
            byte[] made = [.. behind];
            Turn(made, _out, ref _k, ref _l);
            return made;
        }

        public void Start(byte[] key)
        {
            Key = key;
            _in = Begin(key);
            _out = Begin(key);
        }

        private static byte[] Begin(byte[] key)
        {
            byte[] s = [.. Enumerable.Range(0, 256).Select(i => (byte)i)];
            for (int i = 0, j = 0; i < 256; i++)
            {
                j = j + s[i] + key[i % 8] & 255;
                (s[i], s[j]) = (s[j], s[i]);
            }
            return s;
        }

        private static void Turn(byte[] bytes, byte[] s, ref int i, ref int j)
        {
            for (int n = 0; n < bytes.Length; n++)
            {
                i = i + 1 & 255;
                j = j + s[i] & 255;
                (s[i], s[j]) = (s[j], s[i]);
                bytes[n] ^= s[s[i] + s[j] & 255];
            }
        }

        public byte[] Raw(int count)
        {
            byte[] all = new byte[count];
            for (int at = 0; at < count;)
            {
                int got = socket.Receive(all, at, count - at, SocketFlags.None);
                if (got == 0) return all[..at];
                at += got;
            }
            return all;
        }

        public byte[] Hear(int count)
        {
            byte[] all = Raw(count);
            Turn(all, _in, ref _i, ref _j);
            return all;
        }

        public (ushort Opcode, byte[] Body) Frame()
        {
            byte[] head = Hear(4);
            return head.Length < 4 ? default : (BitConverter.ToUInt16(head, 2), Hear(BitConverter.ToUInt16(head) - 4));
        }

        public void Send(byte[] bytes)
        {
            byte[] all = [.. bytes];
            Turn(all, _out, ref _k, ref _l);
            socket.Send(all);
        }
    }

    private void Serve(TcpListener listener, params Action<Socket>[] turns)
    {
        var server = new Thread(() =>
        {
            foreach (var turn in turns)
            {
                try
                {
                    using var client = listener.AcceptSocket();
                    turn(client);
                }
                catch (Exception fault) when (fault is SocketException or IOException or ObjectDisposedException || fault is InvalidOperationException && _over.WaitOne(0)) { }
                catch (Exception fault) { _fault = fault; }
            }
        }) { IsBackground = true };
        _servers.Add(server);
        server.Start();
    }

    private void Serve(params Action<Socket>[] turns) => Serve(_listener, turns);

    private static byte[] Frame(ushort opcode, params byte[] body) => [.. BitConverter.GetBytes((ushort)(body.Length + 4)), .. BitConverter.GetBytes(opcode), .. body];

    // ---- the client ----

    private EnbGlobalServerLink Link(int port = 0, Action? before = null) => new("127.0.0.1", port == 0 ? Port : port, before, _told.Add);

    /// <summary>The state as the login task sees it: is it known, is it there.</summary>
    private static (bool Known, bool There) State(EnbConnection* c) => (c->Vt->Connect(c, false), c->Vt->IsConnected(c));

    private static void Write(EnbConnection* c, byte[] bytes)
    {
        fixed (byte* p = bytes) Assert.Equal(bytes.Length, ((EnbTcpConnection*)c)->Line->Write(p, bytes.Length));
    }

    private static byte[] Read(EnbConnection* c, int count)
    {
        byte[] all = new byte[count];
        int at = 0;
        var watch = Stopwatch.StartNew();
        fixed (byte* p = all)
            while (at < count)
            {
                int got = ((EnbTcpConnection*)c)->Line->Read(p + at, count - at);
                if (got == 0) return all[..at];
                if (got > 0) at += got;
                else Thread.Sleep(1);
                Assert.True(watch.ElapsedMilliseconds < 20000, $"{at} of {count}");
            }
        return all;
    }

    /// <summary>What the raw code of client.exe makes of made-up numbers.</summary>
    [Theory]
    [InlineData("b6caa5559a15ea238ccfeaec7e59edba1927f73d7e61c1be9695bee96f471e27306b06c18b80c202fce70c9b543ce4dd0b27816639a2f2d15439c8f2958d4735", "11",
        "0661ddebe0cdbb1f0037529b72818cb4b15fc3444ee8ae00af10bf55e9a4a65b57b2bcdb8462232d7c7163585a1857d3d57098d0cd5ceb7c3d098c8b79763262",
        "507eb813f31da12963904fb166c0758606f7e9a838db7f1cce2f63acf4f03dc60fc2e027ff86dd4b299e2ce60851e31da98859c0942dbcfa400d22fbd3d39e86",
        "e051aba278eae406", "7d25179f4136c3670fd5b15fda637ffe0bff7a4402f6893103dce497e40c73b0ad8580ef3dfdd22f", "f4907523496b40bf1be42df1e6102e0cda0bd21ca7c77ba0fbbbec091a95ebfa64bc87eeaf57e0a6")]
    [InlineData("cef9177f166771e9d258851ea7bfd3cfd54babeafcf7e29bebc34b9487b1bd2032e2db406e3dc33bf6086e40807296b379376259d121f2e11c6b82354557bd83", "010001",
        "3285d6a226b39e5aa84124546fd217158e83c23925c1a5b5967fd40831f0ae4a507043f4c6242047f62471d007884b916649bc96095da34ad74fdb11a223bbe4",
        "19fcc1fde64017b91afbb8ee9f2b5c052378294dc0e7d5aa15150a5c46d65ea6bb38837c2f875ec20478a0053a71133f8b386c06801f8a2c9809589daa669b99",
        "c4b425a38b8c5b85", "87faaf59d2a625fb81797040ea3433cd445e95d28b51e5c0b97ed9148882faf9340ac49850661b8e", "acd7f4d910cc6cd183df1fa52ef674f92827a71ba1bfce46392ab5ebbe93318370975e29bc4ca4e1")]
    [InlineData("cf4ba5418a56af7899ed8de3108ec60bfbb71b4b05cd5419766e5cd634f153bf", "11", "1f20f2c73e2070c6ab874cf550f8ef252a2e153c5a5a01c502e7307245c38f55", "03fed101c0309e670b5f29130455af752de1efa937f86041086a3ee847f0a9cc",
        "ce131861b5797e8b", "9a81cb22f7ec238107f5930a11643fa93b64e1faa3f506cb7375d13caa4e62392d0a172380047046", "45240ba28de89243ea87cdfb0d7448b82dacd9266b04d6845e919c01a1f519f66ccab1cc19c3f94c")]
    [InlineData("d61309e98327526ec1fb71b8dd2b7ca03a1e0d9d9efed51cab473c47b8bcb470aa8d9d8fdbe00d5dab9ef4f9dfa088df", "010001", "24791f3dd2a2936020c621e9957dd86c8f313d47829c64c6b226c674f26b9d47be3df79c2e7938c124cdc5e42b358dcd",
        "00b01c220f6df8d772156896eb7bf439bbe8cefcfc3ee363eac2afdeb7ff1c004205fbf4415caf080cbde45ec7c475183c",
        "59fb6ca1bf43d39a", "bf0f1ac6597515e6be7d6e685694855d3334114f624d7dca4e9bc3472c4a9b4e661ddfb5fe15eebe", "40e4c96539a6cd16557e7e80143be951bb885c90a27ef6aac0d1307785f9ee7d07dc1ac602b852e9")]
    public void ItIsEncipheredAsInRetail(string modulus, string exponent, string message, string sent, string key, string text, string cipher)
    {
        // The message is the key in its low 8 bytes and the noise above; what of the noise is too much is cut.
        byte[] low = [.. Convert.FromHexString(message).Reverse()];
        byte[] noise = [.. low[8..], .. Enumerable.Repeat((byte)0, 0x40 - low.Length + 8)];
        Assert.Equal(sent, Convert.ToHexStringLower(EnbGlobalServerLink.Encipher(low[..8], Convert.FromHexString(modulus), Convert.FromHexString(exponent), noise)));
        byte[] bytes = Convert.FromHexString(text);
        var one = new EnbGlobalServerLink.Cipher(Convert.FromHexString(key));
        one.Apply(bytes.AsSpan(0, 1));
        one.Apply(bytes.AsSpan(1, 0));
        one.Apply(bytes.AsSpan(1));
        Assert.Equal(cipher, Convert.ToHexStringLower(bytes));
    }

    [Fact]
    public void TheNoiseIsCutAndANumberOfZeroGetsHalfTheKey()
    {
        byte[] key = [1, 2, 3, 4, 5, 6, 7, 8], full = [.. Enumerable.Repeat((byte)0xFF, 0x40)];
        var n = new BigInteger(s_rsa.Modulus, true, true);
        var back = BigInteger.ModPow(new BigInteger(EnbGlobalServerLink.Encipher(key, s_rsa.Modulus, s_rsa.Exponent, full), true, true), new BigInteger(s_rsa.D, true, true), n);
        Assert.Equal(new BigInteger(key, true) + (((BigInteger.One << 511 - 64) - 1) << 64), back); // 512 bits: 511 of the message
        Assert.Equal([4, 3, 2, 1], EnbGlobalServerLink.Encipher(key, [0], [17], full));
        Assert.Equal([4, 3, 2, 1], EnbGlobalServerLink.Encipher(key, s_rsa.Modulus, [], full));
        Assert.Equal([0, 0x84, 3, 2, 1], EnbGlobalServerLink.Encipher([1, 2, 3, 0x84, 5, 6, 7, 8], [0], [17], full));
        byte[] plain = [1, 2, 3];
        new EnbGlobalServerLink.Cipher(new byte[8]).Apply(plain); // a key of nothing: no cipher
        Assert.Equal([1, 2, 3], plain);
    }

    [Fact]
    public void WhatIsWrittenGoesToTheServerAndWhatItSaysComes()
    {
        List<byte[]> keys = [];
        void Turn(Socket socket)
        {
            var peer = new Peer(socket);
            peer.Meet();
            lock (keys) keys.Add(peer.Key);
            for ((ushort Opcode, byte[] Body) one; (one = peer.Frame()).Body is not null;) peer.Send(Frame((ushort)(one.Opcode + 1), one.Body));
        }
        Serve(Turn, Turn);
        for (int round = 0; round < 2; round++)
        {
            using var link = Link();
            var c = EnbTcpConnection.Create(link.Begin());
            Write(c, Frame(0, 1, 2, 3)); // before it stands: it waits
            Assert.Equal(Frame(1, 1, 2, 3), Read(c, 7));
            Assert.Equal((true, true), State(c));
            Assert.False(c->Vt->IsLost(c));
            byte[] large = RandomNumberGenerator.GetBytes(0x5000);
            Write(c, Frame(0x6D, large));
            Write(c, Frame(0x6E));
            Assert.Equal([.. Frame(0x6E, large), .. Frame(0x6F)], Read(c, large.Length + 8));
            EnbConnection.Delete(c);
            Until(() => link.Over, "it ends with the client's end");
        }
        // 56 bits of a key are random, the lowest 24 only by the second number; two keys are not one.
        Until(() => { lock (keys) return keys.Count == 2; }, "two keys");
        Assert.All(keys, key => Assert.Equal(0, key[7]));
        Assert.NotEqual(keys[0], keys[1]);
    }

    [Fact]
    public void WhatTheServerSaysAtOnceIsNotLost()
    {
        byte[] first = [];
        Serve(socket =>
        {
            // The numbers and the first bytes in one: they are of the stream already.
            var peer = new Peer(socket);
            first = peer.Meet(3, 1, 4, 1, 5);
            peer.Send([.. Frame(0x76, 9, 9), .. Frame(0x70)[..3]]);
            Thread.Sleep(30);
            peer.Send(Frame(0x70)[3..]);
            Assert.Equal("the end", Encoding.ASCII.GetString(peer.Hear(7)));
            Assert.Empty(peer.Raw(1)); // the client has gone
        });
        using var link = Link();
        var c = EnbTcpConnection.Create(link.Begin());
        byte[] heard = Read(c, 15);
        Assert.Equal([.. first, .. Frame(0x76, 9, 9), .. Frame(0x70)], heard);
        Write(c, Encoding.ASCII.GetBytes("the end"));
        EnbConnection.Delete(c); // what was written still goes
        Until(() => link.Over, "it is over");
        _servers[0].Join();
    }

    /// <summary>The client writes and is gone in the same moment.</summary>
    [Fact]
    public void ItsLastWordStillGoes()
    {
        const int Rounds = 40;
        int heard = 0;
        Serve([.. Enumerable.Range(0, Rounds).Select<int, Action<Socket>>(_ => socket =>
        {
            var peer = new Peer(socket);
            peer.Meet();
            if (Encoding.ASCII.GetString(peer.Hear(8)) == "the last") heard++;
            Assert.Empty(peer.Raw(1));
        })]);
        for (int i = 0; i < Rounds; i++)
        {
            using var link = Link();
            var c = EnbTcpConnection.Create(link.Begin());
            Until(() => State(c).Known, "it stands");
            Write(c, "the last"u8.ToArray());
            EnbConnection.Delete(c);
            Until(() => link.Over, "it is over");
        }
        _servers[0].Join();
        Assert.Equal(Rounds, heard);
    }

    [Theory]
    [InlineData("nobody")]
    [InlineData("silent")]
    [InlineData("goes")]
    [InlineData("too long")]
    [InlineData("negative")]
    [InlineData("second too long")]
    [InlineData("before")]
    public void AConnectionThatCannotBeIsToldAndNobodyWaits(string way)
    {
        int port = Port;
        if (way == "nobody") _listener.Stop();
        else if (way != "before")
            Serve(socket =>
            {
                if (way == "goes") socket.Send(Peer.Numbers(s_rsa.Modulus!, s_rsa.Exponent!), 0, 20, SocketFlags.None);
                if (way is "goes") return;
                if (way == "too long") socket.Send([0, 0, 2, 1]);
                if (way == "negative") socket.Send([0xFF, 0xFF, 0xFF, 0xFF]);
                if (way == "second too long") socket.Send([0, 0, 0, 1, 5, 0, 0, 2, 1]);
                Assert.Empty(new Peer(socket).Raw(1)); // it hears nothing but the end
            });
        using var link = Link(port, way == "before" ? () => throw new EnbServerRefusedException("no proxy") : null);
        Assert.Equal(20000, link.Time);
        link.Time = way == "silent" ? 500 : 10000;
        var watch = Stopwatch.StartNew();
        var c = EnbTcpConnection.Create(link.Begin());
        if (way == "silent") Assert.Equal((false, false), State(c));
        Until(() => State(c).Known, "it is known");
        Assert.Equal((true, false), State(c));
        Assert.True(c->Vt->IsLost(c));
        if (way == "silent") Assert.True(watch.ElapsedMilliseconds > 400);
        else Assert.True(watch.ElapsedMilliseconds < 8000);
        EnbConnection.Delete(c);
        Until(() => link.Over, "its threads have ended");
    }

    [Fact]
    public void AServerThatGoesClosesTheLineBehindItsLastWord()
    {
        Serve(socket =>
        {
            var peer = new Peer(socket);
            peer.Meet();
            peer.Send(Frame(0xB9, 1));
        });
        using var link = Link();
        var c = EnbTcpConnection.Create(link.Begin());
        Assert.Equal(Frame(0xB9, 1), Read(c, 5));
        Until(() => !c->Vt->IsConnected(c), "it is gone");
        Assert.Empty(Read(c, 1));
        Assert.True(c->Vt->IsLost(c));
        EnbConnection.Delete(c);
        Until(() => link.Over, "its threads have ended");
    }

    [Fact]
    public void TheClientCanGoAtAnyMoment()
    {
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        const int Rounds = 100;
        bool read = false;
        Serve([.. Enumerable.Range(0, Rounds).Select<int, Action<Socket>>(i => socket =>
        {
            var peer = new Peer(socket);
            if (i % 4 == 0) return;
            peer.Meet();
            peer.Send(Frame(0x70, new byte[100]));
            peer.Raw(1);
        })]);
        for (int i = 0; i < Rounds; i++)
        {
            var link = Link();
            var c = EnbTcpConnection.Create(link.Begin());
            if (i % 3 == 0) Until(() => State(c).Known, "it is known");
            if (i % 5 == 0 && i % 2 != 0) read |= Read(c, 104).Length == 104; // which of the server's turns it gets nobody knows
            if (i % 2 == 0) link.Dispose();     // the host ends it
            EnbConnection.Delete(c);            // or the client
            Until(() => link.Over, "its threads have ended");
            link.Dispose();
        }
        Assert.True(read);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    /// <summary>The ticket goes over it (0x6D): behind that it stands nowhere, neither in what was to be sent nor in the server's half of this test.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATicketStaysNowhere()
    {
        const int letters = 24;
        byte[] ticket = [.. Enumerable.Range(0, letters).Select(_ => (byte)((byte)('a' + RandomNumberGenerator.GetInt32(26)) ^ EnbLoginTaskTests.Mask))];
        using var heard = new ManualResetEventSlim(false);
        using var back = new ManualResetEventSlim(false);
        bool right = false;
        Serve(socket =>
        {
            var peer = new Peer(socket);
            peer.Meet();
            byte[] all = peer.Hear(letters);
            right = true;
            for (int i = 0; i < letters; i++) right &= (all[i] ^ EnbLoginTaskTests.Mask) == ticket[i];
            Array.Clear(all);
            heard.Set();
            back.Wait(20000);
            for (int i = 0; i < letters; i++) all[i] = (byte)(ticket[i] ^ EnbLoginTaskTests.Mask);
            peer.Send(all); // and it comes back
            Array.Clear(all);
            peer.Raw(1);
        });
        using var link = Link();
        var c = EnbTcpConnection.Create(link.Begin());
        byte* text = stackalloc byte[letters];
        for (int i = 0; i < letters; i++) text[i] = (byte)(ticket[i] ^ EnbLoginTaskTests.Mask);
        ((EnbTcpConnection*)c)->Line->Write(text, letters);
        new Span<byte>(text, letters).Clear();
        Assert.True(heard.Wait(20000) && right);
        for (int i = 0; i < 5 && EnbLoginTaskTests.Find(ticket).Count != 0; i++) Thread.Sleep(100); // a thread may be about to clear
        Assert.Empty(EnbLoginTaskTests.Find(ticket)); // sent, while the line still stands
        back.Set();
        int got = 0;
        while (got < letters) got += Math.Max(((EnbTcpConnection*)c)->Line->Read(text + got, letters - got), 0);
        new Span<byte>(text, letters).Clear();
        EnbConnection.Delete(c);
        Until(() => link.Over, "it is over");
        Assert.Empty(EnbLoginTaskTests.Find(ticket));
    }

    /// <summary>The key: it ciphers the ticket and the characters. While the line stands the two ciphers are all there is of it, behind its end nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeyStaysNowhere()
    {
        byte[] key = new byte[8], state = new byte[0x100];
        using var known = new ManualResetEventSlim(false);
        Serve(socket =>
        {
            socket.Send(Peer.Numbers(s_rsa.Modulus!, s_rsa.Exponent!));
            // This half has no copy of its own either: it keeps only masked ones.
            byte* block = (byte*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(0x100);
            Span<byte> size = stackalloc byte[4], sent = new(block, 0x80), message = new(block + 0x80, 0x40);
            for (int at = 0; at < 4;) at += socket.Receive(size[at..]);
            sent = sent[..BinaryPrimitives.ReadInt32BigEndian(size)];
            for (int at = 0; at < sent.Length;) at += socket.Receive(sent[at..]);
            sent.Reverse();
            EnbGlobalServerLink.Power(sent, s_rsa.Modulus, s_rsa.D, message);
            for (int i = 0; i < key.Length; i++) key[i] = (byte)(message[i] ^ EnbLoginTaskTests.Mask);
            using (var cipher = new EnbGlobalServerLink.Cipher(message[..8]))
                for (int i = 0; i < state.Length; i++) state[i] = (byte)(cipher.State[i] ^ EnbLoginTaskTests.Mask);
            new Span<byte>(block, 0x100).Clear();
            System.Runtime.InteropServices.NativeMemory.Free(block);
            known.Set();
            _ = socket.Receive(size);
        });
        using var link = Link();
        var c = EnbTcpConnection.Create(link.Begin());
        Assert.True(known.Wait(20000));
        Until(() => State(c).There, "it stands");
        Assert.True(key[4..7].Any(b => b != EnbLoginTaskTests.Mask) && key[7] == EnbLoginTaskTests.Mask); // 56 bits, of both random numbers
        Assert.Empty(EnbLoginTaskTests.Find(key));
        Assert.Equal(2 * 0x100 / 8, EnbLoginTaskTests.Find(state).Count);        // the one for each way
        EnbConnection.Delete(c);
        link.Dispose();
        Assert.Empty(EnbLoginTaskTests.Find(key));
        Assert.Empty(EnbLoginTaskTests.Find(state));
    }

    /// <summary>That arithmetic alone, before anybody else has the memory again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EncipheringLeavesNothingOfTheKey()
    {
        byte[] masked = RandomNumberGenerator.GetBytes(8), noise = RandomNumberGenerator.GetBytes(0x40);
        Span<byte> key = stackalloc byte[8];
        for (int i = 0; i < key.Length; i++) key[i] = (byte)(masked[i] ^ EnbLoginTaskTests.Mask);
        byte[] sent = EnbGlobalServerLink.Encipher(key, s_rsa.Modulus, s_rsa.Exponent, noise);
        key.Clear();
        Assert.InRange(sent.Length, 40, 65);
        Assert.Empty(EnbLoginTaskTests.Find(masked));
    }

    /// <summary>The arithmetic of the key beside that of the runtime, with made-up numbers of all lengths; a server chooses them.</summary>
    [Fact]
    public void ThePowerIsRight()
    {
        var random = new Random(288);
        for (int round = 0; round < 400; round++)
        {
            byte[] Made(int most) { byte[] all = new byte[random.Next(1, most + 1)]; random.NextBytes(all); if (round % 3 == 0) Array.Fill(all, (byte)0xFF, 0, random.Next(all.Length)); return all; }
            byte[] number = Made(80), modulus = Made(round < 10 ? 300 : 70), exponent = Made(4), result = new byte[0x40];
            var n = new BigInteger(modulus, true, true);
            if (n.IsZero) continue;
            EnbGlobalServerLink.Power(number, modulus, exponent, result);
            Assert.Equal(BigInteger.ModPow(new BigInteger(number, true), new BigInteger(exponent, true, true), n) & (BigInteger.One << 0x200) - 1, new BigInteger(result, true));
        }

        // A server with the largest numbers it may send does not hold the client longer than the limit.
        using var limit = new CancellationTokenSource(300);
        byte[] large = [.. Enumerable.Repeat((byte)0xFF, 0x200)];
        var since = Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>((Action)(() => { while (true) EnbGlobalServerLink.Encipher([1, 2, 3, 4, 5, 6, 7, 8], large, large, large.AsSpan(0, 0x40), limit.Token); }));
        Assert.InRange(since.Elapsed.TotalSeconds, 0, 20);
    }

    // ---- the host ----

    /// <summary>As the host has it now: the ticket over TLS, the characters over the line to the global server, the way into the sector over the proxy part.</summary>
    [Fact]
    public void TheWholeLoginNeedsNoOpenPort()
    {
        using var control = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var asked = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    IPEndPoint? from = null;
                    byte[] one = control.Receive(ref from);
                    if (BitConverter.ToUInt16(one, 2) != 0x1000) continue;
                    byte[] answer = new byte[16];
                    BitConverter.TryWriteBytes(answer, (ushort)16);
                    BitConverter.TryWriteBytes(answer.AsSpan(2), (ushort)0x1001);
                    control.Send(answer, 16, from);
                }
            }
            catch (Exception fault) when (fault is SocketException or ObjectDisposedException) { }
        }) { IsBackground = true };
        asked.Start();
        using var tls = new TcpListener(IPAddress.Loopback, 0);
        tls.Start();
        using var root = SelfSigned();
        Serve(tls, socket =>
        {
            using var line = new SslStream(new NetworkStream(socket));
            line.AuthenticateAsServer(root);
            byte[] bytes = new byte[0x1000];
            for (int count = 0; bytes.AsSpan(0, count).IndexOf("\r\n\r\n"u8) < 0;) count += line.Read(bytes, count, bytes.Length - count);
            line.Write("HTTP/1.1 200 OK\r\nContent-Length: 30\r\n\r\nValid=TRUE\r\nTicket=some-ticket"u8.ToArray());
        });
        List<ushort> heard = [];
        void Turn(Socket socket)
        {
            var peer = new Peer(socket);
            peer.Meet();
            for ((ushort Opcode, byte[] Body) one; (one = peer.Frame()).Body is not null;)
            {
                lock (heard) heard.Add(one.Opcode);
                if (one.Opcode is 0x6D or 0x71 or 0x72) peer.Send(Frame(0x70, one.Body));
            }
        }
        Serve(Turn, Turn);
        var options = new Net7ServerOptions
        {
            Host = "localhost", MasterControlUdpPort = ((IPEndPoint)control.Client.LocalEndPoint!).Port, MasterHandoffUdpPort = 9,
            TicketTcpPort = ((IPEndPoint)tls.LocalEndpoint).Port, GlobalTcpPort = Port,
        };
        Assert.Equal((443, 3805), (new Net7ServerOptions().TicketTcpPort, new Net7ServerOptions().GlobalTcpPort));
        using var network = new EnbHostNetwork(options) { Failed = _told.Add };
        network.SecureTickets.TrustForTests = how =>
        {
            how.CertificateChainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
            how.CertificateChainPolicy.CustomTrustStore.Add(root);
        };
        // The login screen comes: the line is asked for before the button, and before the proxy part is found.
        var c = network.ConnectToGlobal();
        Assert.True(c != null);
        Assert.Equal(1, network.Connections);
        Until(() => State(c).There, "the global server");
        Assert.False(network.IsOver);
        fixed (byte* name = "somebody\0"u8, password = "a made up one\0"u8) network.Tickets.Ask(name, password);
        byte[] ticket = new byte[0x101], why = new byte[0x200];
        var state = EnbTicketState.Waits;
        Until(() => (state = network.Tickets.Take(ticket, why)) != EnbTicketState.Waits, "the ticket");
        Assert.Equal((EnbTicketState.Given, "some-ticket"), (state, Encoding.ASCII.GetString(ticket.AsSpan(0, 11))));
        foreach (ushort opcode in (ushort[])[0x6D, 0x71, 0x72])
        {
            Write(c, Frame(opcode, 7, 7));
            Assert.Equal(Frame(0x70, 7, 7), Read(c, 6));
        }
        EnbConnection.Delete(c); // into the game
        Until(() => network.Connections == 0, "it is gone");
        c = network.ConnectToGlobal(); // and back to the characters
        Write(c, Frame(0x6D, 8));
        Assert.Equal(Frame(0x70, 8), Read(c, 5));
        lock (heard) Assert.Equal<ushort>([0x6D, 0x71, 0x72, 0x6D], heard);
        network.Dispose();
        Until(() => !c->Vt->IsConnected(c), "the end of the client closes it");
        Assert.True(network.ConnectToGlobal() == null);
        EnbConnection.Delete(c);
        control.Close();
        asked.Join();
    }

    internal static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.Exportable);
    }
}
