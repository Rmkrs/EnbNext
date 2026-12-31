using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>AuthLogin.dll 10002100, 10008120: the ticket of the login over TLS, against a server of the test's own on this PC and no other, with certificates of the test's own that go into no store. Every name, password
/// and ticket is made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSecureTicketTests : IDisposable
{
    private const string Host = "localhost", Lines = "Valid=TRUE\r\nTicket=pilot-0123-xyz\r\n";
    private const byte Mask = EnbLoginTaskTests.Mask;
    private static readonly X509Certificate2 s_root = Root("made-up root"), s_good = Issue(Host, 0);

    private TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly EnbSecureTicketFetch _fetch;
    private readonly List<string> _told = [];
    private readonly List<string> _heard = [];
    private readonly List<Thread> _servers = [];
    private readonly ManualResetEvent _over = new(false);
    private readonly int _errands = EnbTicketErrands.Live;
    private int _connections;
    private Exception? _fault;

    public EnbSecureTicketTests()
    {
        _listener.Start();
        _fetch = new EnbSecureTicketFetch(Host, ((IPEndPoint)_listener.LocalEndpoint).Port) { TrustForTests = Trust, Failed = fault => { if (!IsOrdinary(fault)) lock (_told) _told.Add(fault.FullName!); } };
    }

    // A server that is not there, goes or does not answer.
    private static bool IsOrdinary(Type fault) => typeof(SocketException).IsAssignableFrom(fault) || typeof(IOException).IsAssignableFrom(fault) || typeof(OperationCanceledException).IsAssignableFrom(fault) || typeof(ObjectDisposedException).IsAssignableFrom(fault);

    public void Dispose()
    {
        _over.Set();
        _fetch.Dispose();
        _listener.Stop();
        foreach (var server in _servers) Assert.True(server.Join(20000));
        Assert.Null(_fault);
        Assert.Empty(_told);
        Until(() => EnbTicketErrands.Live == _errands, "every block is freed");
    }

    // ---- the certificates ----

    private static X509Certificate2 Root(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=" + name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        return Loaded(request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-3), DateTimeOffset.UtcNow.AddYears(3)));
    }

    // Good from a year before until a year after now, moved by so many years.
    private static X509Certificate2 Issue(string name, int years)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=" + name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(name);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        var now = DateTimeOffset.UtcNow.AddYears(years);
        using var bare = request.Create(s_root, now.AddDays(-300), now.AddDays(300), RandomNumberGenerator.GetBytes(8));
        return Loaded(bare.CopyWithPrivateKey(key));
    }

    // The server's side of Windows wants a key it has read itself.
    private static X509Certificate2 Loaded(X509Certificate2 made)
    {
        using (made) return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null, X509KeyStorageFlags.Exportable);
    }

    private static void Trust(SslClientAuthenticationOptions how)
    {
        how.CertificateChainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        how.CertificateChainPolicy.CustomTrustStore.Add(s_root);
    }

    // ---- the server ----

    /// <summary>The server takes one connection for each of these and does it behind the handshake; null: only the connection.</summary>
    private void Serve(X509Certificate2 certificate, params Action<SslStream>?[] turns)
    {
        var server = new Thread(() =>
        {
            foreach (var turn in turns)
            {
                try
                {
                    using var client = _listener.AcceptTcpClient();
                    Interlocked.Increment(ref _connections);
                    if (turn is null)
                    {
                        _over.WaitOne();
                        continue;
                    }
                    using var line = new SslStream(client.GetStream());
                    line.AuthenticateAsServer(certificate);
                    turn(line);
                }
                catch (Exception fault) when (fault is SocketException or IOException or AuthenticationException || fault is InvalidOperationException && _over.WaitOne(0)) { } // the client goes first now and then
                catch (Exception fault) { _fault = fault; }
            }
        }) { IsBackground = true };
        _servers.Add(server);
        server.Start();
    }

    private void Hear(SslStream from)
    {
        var text = new StringBuilder();
        var bytes = new byte[0x1000];
        while (!text.ToString().EndsWith("\r\n\r\n"))
        {
            int got = from.Read(bytes);
            if (got == 0) break;
            text.Append(Encoding.Latin1.GetString(bytes, 0, got));
        }
        lock (_heard) _heard.Add(text.ToString());
    }

    private Action<SslStream> Says(string answer, bool stays = false) => line =>
    {
        Hear(line);
        line.Write(Encoding.Latin1.GetBytes(answer));
        if (stays) _over.WaitOne();
    };

    private static string Page(string body, string status = "200 OK", string? length = null) => $"HTTP/1.1 {status}\r\nServer: made-up\r\nContent-Length: {length ?? body.Length.ToString()}\r\nContent-Type: text/plain\r\n\r\n{body}";

    // ---- the client ----

    private void Ask(string name = "madeup", string password = "notreal1")
    {
        fixed (byte* a = Encoding.Latin1.GetBytes(name + "\0"), b = Encoding.Latin1.GetBytes(password + "\0")) _fetch.Ask(a, b);
    }

    private (EnbTicketState State, string Ticket, string Why) Answer()
    {
        var (ticket, why) = (new byte[0x101], new byte[0x200]);
        var state = EnbTicketState.Waits;
        Until(() => (state = _fetch.Take(ticket, why)) != EnbTicketState.Waits, "an answer");
        return (state, Of(ticket), Of(why));
    }

    private static string Of(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);

    private static void Until(Func<bool> done, string what)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.ElapsedMilliseconds < 30000, what);
            Thread.Sleep(5);
        }
    }

    [Theory]
    [InlineData("madeup", "notreal1", "madeup", "&password=notreal1")]
    [InlineData("user name", "p+a ss%&=?/\u00E9~'()\"#", "user%20name", "&password=p%2Ba%20ss%25%26%3D%3F%2F\u00E9%7E'()%22%23")]
    [InlineData("madeup", "", "madeup", "")]
    public void The_right_one_gets_a_ticket_and_the_server_is_asked_as_the_dll_asks(string name, string password, string asked, string secret)
    {
        Serve(s_good, Says(Page(Lines), stays: true)); // it keeps the line open; the length says that the answer is whole
        Ask(name, password);
        Assert.Equal((EnbTicketState.Given, "pilot-0123-xyz", ""), Answer());
        Assert.Equal([$"GET /AuthLogin?username={asked}{secret}&serviceID=2184&version=2.5 HTTP/1.0\r\nUser-Agent: AuthLogin\r\nConnection: close\r\nHost: localhost\r\n\r\n"], _heard);
        Assert.Equal((EnbTicketState.Refused, "", ""), Answer()); // told once
    }

    [Fact]
    public void Behind_its_end_it_asks_nobody()
    {
        _fetch.Dispose();
        Ask();
        Assert.Equal(EnbTicketState.Refused, _fetch.Take(new byte[0x101], new byte[0x200]));
    }

    /// <summary>The dll's own port; the tests name another.</summary>
    [Fact]
    public void It_asks_at_443() => Assert.Equal(443, EnbSecureTicketFetch.Port);

    [Fact]
    public void An_answer_without_a_length_ends_with_the_connection_and_one_in_pieces_is_put_together()
    {
        Serve(s_good, Says("HTTP/1.0 200 OK\r\n\r\n" + Lines), line =>
        {
            Hear(line);
            foreach (char letter in Page(Lines)) line.Write([(byte)letter]);
            Assert.Equal(0, line.Read(new byte[1])); // it keeps the line open until the client goes
        }, Says(Page(Lines).Replace("Content-Length:", "content-LENGTH: ") + "Ticket=of-another\r\n", stays: true)); // more than it has said, and the line stays open
        for (int i = 0; i < 3; i++)
        {
            Ask();
            Assert.Equal((EnbTicketState.Given, "pilot-0123-xyz", ""), Answer());
        }
    }

    [Theory]
    [InlineData("Valid=FALSE\nreasoncode=INV-100\nreasontext=Not this one.\n", "200 OK", "Not this one.")]
    [InlineData("Valid=FALSE\n", "200 OK", "Your login name or password was not accepted. Please check them and try again.")]
    [InlineData("<html>nothing of it</html>", "200 OK", "INV-302")]
    [InlineData(Lines, "404 Not Found", "INV-301")]
    [InlineData(Lines, "500 Oh", "INV-301")]
    [InlineData(Lines, "302 Found\r\nLocation: https://localhost/elsewhere", "INV-301")]
    [InlineData(Lines, "20", "INV-302", "HTTP/1.1 ")]
    [InlineData(Lines, "200 OK", "INV-302", "FTP!/1.1 200 OK\r\n\r\n")]
    [InlineData(Lines, "200 OK", "INV-300", "without end")]
    [InlineData("", "", "INV-302", "HTTP/1.")]
    [InlineData("Valid=TRUE\r\n", "200 OK", "INV-302", "more than it said")]
    public void Who_is_refused_hears_why(string body, string status, string why, string? begin = null)
    {
        string page = begin switch { null => Page(body, status), "HTTP/1.1 " => "HTTP/1.1 20\r\n\r\n", "HTTP/1." => "HTTP/1.\r\n\r\n", "more than it said" => Page(body) + "Ticket=of-another\r\n", "without end" => "HTTP/1.1 200 OK\r\n\r\n" + body + new string(' ', 0x5000), _ => begin + body };
        Serve(s_good, Says(page));
        Ask();
        var got = Answer();
        Assert.Equal((EnbTicketState.Refused, ""), (got.State, got.Ticket));
        if (why.StartsWith("INV")) Assert.EndsWith($"({why})", got.Why);
        else Assert.Equal(why, got.Why);
        Thread.Sleep(50);
        Assert.Equal(1, _connections); // nobody goes where a 302 points
    }

    public static TheoryData<string> Untrusted => ["another name", "run out", "not yet", "of nobody Windows knows"];

    [Theory]
    [MemberData(nameof(Untrusted))]
    public void A_certificate_that_is_not_good_is_told_and_nothing_is_sent(string what)
    {
        using var other = what switch { "another name" => Issue("elsewhere.test", 0), "run out" => Issue(Host, -2), "not yet" => Issue(Host, 2), _ => null };
        if (other is null) _fetch.TrustForTests = null; // as in the product
        Serve(other ?? s_good, Says(Page(Lines)));
        Ask();
        var got = Answer();
        Assert.Equal((EnbTicketState.Refused, ""), (got.State, got.Ticket));
        Assert.StartsWith("The login server could not prove that it is the right one", got.Why);
        Assert.EndsWith("NOT sent.", got.Why);
        _over.Set();
        foreach (var server in _servers) Assert.True(server.Join(20000));
        Assert.All(_heard, text => Assert.Equal("", text));
        Assert.Equal(1, _connections); // and not once more in another way
    }

    [Fact]
    public void Nobody_there_and_a_server_that_cannot_speak_like_this_are_told()
    {
        int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _listener.Stop();
        Ask();
        Assert.EndsWith("(INV-300)", Answer().Why);
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        var plain = new Thread(() =>
        {
            using var client = _listener.AcceptTcpClient();
            client.GetStream().Write("HTTP/1.1 400 Speak up\r\n\r\n"u8);
            Interlocked.Increment(ref _connections);
            _over.WaitOne();
        });
        _servers.Add(plain);
        plain.Start();
        Ask();
        Assert.EndsWith("NOT sent.", Answer().Why);
        Assert.Equal(1, _connections);
    }

    [Theory]
    [InlineData(0)]  // before it says anything
    [InlineData(40)] // in the middle of its head
    [InlineData(-3)] // three letters before the end: a ticket by half is none
    public void A_server_that_goes_ends_the_wait_at_once(int bytes)
    {
        string page = Page(Lines);
        Serve(s_good, Says(bytes < 0 ? page[..^-bytes] : page[..bytes]));
        var watch = Stopwatch.StartNew();
        Ask();
        var got = Answer();
        Assert.Equal((EnbTicketState.Refused, ""), (got.State, got.Ticket));
        Assert.EndsWith("(INV-300)", got.Why);
        Assert.True(watch.ElapsedMilliseconds < 10000, "it did not wait the twenty seconds");
    }

    [Theory]
    [InlineData("nothing")]          // it takes the connection and says nothing
    [InlineData("handshake")]        // the question is heard, and nothing comes
    [InlineData("by half")]
    [InlineData("a drop at a time")] // each wait is short, all together are not
    [InlineData("without end")]
    public void A_server_that_does_not_answer_has_the_limit_for_everything(string way)
    {
        Assert.Equal(20000, _fetch.Time);
        _fetch.Time = 1500;
        Serve(s_good, way == "nothing" ? null : line =>
        {
            Hear(line);
            if (way == "by half") line.Write(Encoding.Latin1.GetBytes(Page(Lines)[..60]));
            while (way == "a drop at a time" && !_over.WaitOne(100)) line.Write("x"u8.ToArray());
            while (way == "without end") line.Write(new byte[0x400]);
            _over.WaitOne();
        });
        var watch = Stopwatch.StartNew();
        Ask();
        var (ticket, why) = (new byte[0x101], new byte[0x200]);
        if (way == "nothing") EnbAllocations.None(1000, () => Assert.True(_fetch.Take(ticket, why) == EnbTicketState.Waits)); // the game goes on
        Assert.EndsWith("(INV-300)", Answer().Why);
        if (way != "without end") Assert.InRange(watch.ElapsedMilliseconds, 1400, 12000); // at the limit, and not at once
    }

    [Fact]
    public void Who_asks_again_or_leaves_gets_nothing_of_the_one_before()
    {
        Serve(s_good, Hears, null, Says(Page("Valid=TRUE\nTicket=third-one\n")));
        Ask("first");
        Until(() => { lock (_heard) return _heard.Count == 1; }, "the first is asked");
        var watch = Stopwatch.StartNew();
        Ask("second"); // the first one's connection goes, so the server comes to the next
        Until(() => Volatile.Read(ref _connections) == 2, "the second is there");
        _fetch.Forget();
        _fetch.Forget();
        Assert.Equal(EnbTicketState.Refused, Answer().State);
        _over.Set(); // the server lets the second go
        Ask("third");
        Assert.Equal((EnbTicketState.Given, "third-one", ""), Answer());
        Assert.True(watch.ElapsedMilliseconds < 12000, "nobody waited for the twenty seconds of the ones before");

        void Hears(SslStream line)
        {
            Hear(line);
            Assert.Equal(0, line.Read(new byte[1]));
        }
    }

    [Fact]
    public void The_end_of_the_client_does_not_wait_for_it()
    {
        Serve(s_good, (Action<SslStream>?)null);
        Ask();
        Until(() => Volatile.Read(ref _connections) == 1, "it is connected");
        var watch = Stopwatch.StartNew();
        _fetch.Dispose();
        Until(() => EnbTicketErrands.Live == _errands, "its block is freed");
        Assert.True(watch.ElapsedMilliseconds < 10000);
        Ask(); // and nothing is asked any more
        Assert.Equal(EnbTicketState.Refused, Answer().State);
    }

    private sealed class Throws : EnbTicketErrands
    {
        protected override bool Fetch(Errand errand)
        {
            "Ticket"u8.CopyTo(errand.Ticket);
            throw new Exception(Encoding.Latin1.GetString(errand.Name) + Encoding.Latin1.GetString(errand.Password));
        }
    }

    /// <summary>Whatever is thrown on the errand's thread is a refusal; the log hears only what kind it was.</summary>
    [Fact]
    public void NothingThatIsThrownThereEndsTheClient()
    {
        var told = new List<string>();
        var (ticket, why) = (new byte[0x101], new byte[0x200]);
        foreach (EnbTicketErrands errands in (EnbTicketErrands[])[new Throws(), new EnbSecureTicketFetch(new string('h', 300))])
        {
            errands.Failed = fault =>
            {
                lock (told) told.Add(fault.FullName!);
                throw new InvalidOperationException("the log is full");
            };
            fixed (byte* a = "madeup\0"u8, b = "notreal1\0"u8) errands.Ask(a, b);
            var state = EnbTicketState.Waits;
            Until(() => (state = errands.Take(ticket, why)) != EnbTicketState.Waits, "an answer");
            Assert.Equal((EnbTicketState.Refused, ""), (state, Of(ticket)));
            Assert.EndsWith("(INV-300)", Of(why));
            errands.Dispose();
        }
        lock (told) Assert.Equal(["System.Exception", "System.ArgumentOutOfRangeException"], told);
    }

    /// <summary>Somebody stands in between and changes, cuts, adds or repeats what the server says, anywhere (who ran it 4,000 times): the ticket or a refusal, never another ticket, and nobody in between reads the question.</summary>
    [Fact]
    public void WhoeverStandsInBetweenGetsNothing()
    {
        int next = -1, wrong = 0, read = 0;
        var workers = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            for (int k; (k = Interlocked.Increment(ref next)) < 240;)
                if (!Between(new Random(k), ref read)) Interlocked.Increment(ref wrong);
        })).ToArray();
        foreach (var worker in workers) worker.Start();
        foreach (var worker in workers) worker.Join();
        Assert.Equal((0, 0), (wrong, read));
        lock (_told) _told.Clear(); // SslStream has no name for some of it
    }

    private static bool Between(Random random, ref int read)
    {
        using var real = new TcpListener(IPAddress.Loopback, 0);
        using var middle = new TcpListener(IPAddress.Loopback, 0);
        real.Start();
        middle.Start();
        var (realAt, middleAt) = ((IPEndPoint)real.LocalEndpoint, (IPEndPoint)middle.LocalEndpoint);
        int way = random.Next(6), place = random.Next(random.Next(3) == 0 ? 60 : 3400), seen = 0;
        void Quietly(Action work)
        {
            try { work(); }
            catch (Exception) { } // what these two run into is not the question
        }
        Thread Go(Action work)
        {
            var thread = new Thread(() => Quietly(work)) { IsBackground = true };
            thread.Start();
            return thread;
        }

        var server = Go(() =>
        {
            using var client = real.AcceptTcpClient();
            using var line = new SslStream(client.GetStream());
            line.AuthenticateAsServer(s_good);
            var bytes = new byte[4096];
            for (int count = 0, got; bytes.AsSpan(0, count).IndexOf("\r\n\r\n"u8) < 0; count += got)
                if ((got = line.Read(bytes, count, bytes.Length - count)) == 0) return;
            line.Write(Encoding.Latin1.GetBytes(Page(Lines)));
        });
        var man = Go(() =>
        {
            using var client = middle.AcceptTcpClient();
            using var other = new TcpClient();
            other.Connect(realAt);
            var (near, far) = (client.GetStream(), other.GetStream());
            var up = Go(() =>
            {
                using var both = other; // when the client goes, the server is to hear it
                var bytes = new byte[4096];
                for (int got; (got = near.Read(bytes)) > 0; far.Write(bytes, 0, got))
                    if (bytes.AsSpan(0, got).IndexOf("notreal1"u8) >= 0 || bytes.AsSpan(0, got).IndexOf("AuthLogin"u8) >= 0) Interlocked.Increment(ref seen);
            });
            var down = new byte[4096];
            for (int at = 0, got; (got = far.Read(down)) > 0; at += got)
            {
                byte[] part = down[..got];
                int here = place - at;
                if (here >= 0 && here < got)
                    switch (way)
                    {
                        case 0: part[here] ^= (byte)(1 << random.Next(8)); break;
                        case 1: near.Write(part, 0, here); return;
                        case 2: part = [.. part[..here], (byte)random.Next(256), .. part[here..]]; break;
                        case 3: part = [.. part, .. part]; break;
                        case 4: Array.Clear(part, here, Math.Min(got - here, random.Next(1, 40))); break;
                    }
                for (int i = 0; way == 5 && i < part.Length; i++)
                    if (at + i >= place && random.Next(30) == 0) part[i] = (byte)random.Next(256);
                near.Write(part);
            }
        });
        bool right;
        using (var fetch = new EnbSecureTicketFetch(Host, middleAt.Port) { Time = 4000, TrustForTests = Trust })
        {
            fixed (byte* a = "madeup\0"u8, b = "notreal1\0"u8) fetch.Ask(a, b);
            var (ticket, why) = (new byte[0x101], new byte[0x200]);
            var state = EnbTicketState.Waits;
            Until(() => (state = fetch.Take(ticket, why)) != EnbTicketState.Waits, "an answer");
            right = state == EnbTicketState.Given ? Of(ticket) == "pilot-0123-xyz" : ticket[0] == 0 && why[0] != 0;
        }
        real.Stop();
        middle.Stop();
        server.Join();
        man.Join();
        Interlocked.Add(ref read, seen);
        return right;
    }

    /// <summary>However it goes, none of the three stands anywhere in the process afterwards. The test has them only masked, and its server clears what it has read.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("given")]
    [InlineData("refused")]
    [InlineData("forgotten")]
    [InlineData("late")]             // the answer comes when nobody waits for it any more
    [InlineData("half and gone")]    // the ticket has come, but not all that the server has announced
    [InlineData("half and silent")]
    [InlineData("too large")]
    [InlineData("never taken")]
    [InlineData("twice")]
    public void Neither_the_name_nor_the_password_nor_the_ticket_stays(string way)
    {
        const int letters = 24;
        var (user, password, ticket) = (Made(), Made(), Made());
        bool right = false, given = way is "given" or "twice";
        using var asked = new ManualResetEventSlim(false);
        using var late = new ManualResetEventSlim(false);
        using var gone = new ManualResetEventSlim(false);
        if (way is "late" or "half and silent") _fetch.Time = 2000;
        Serve(s_good, line =>
        {
            byte[] bytes = GC.AllocateArray<byte>(0x1000, pinned: true);
            try
            {
                int count = 0;
                while (bytes.AsSpan(0, count).IndexOf("\r\n\r\n"u8) < 0) count += line.Read(bytes, count, bytes.Length - count);
                right = Is(bytes.AsSpan(bytes.AsSpan().IndexOf("?username="u8) + 10), user) && Is(bytes.AsSpan(bytes.AsSpan().IndexOf("&password="u8) + 10), password);
                Array.Clear(bytes);
                Lent();
                asked.Set();
                if (way == "forgotten") return;
                if (way == "late") late.Wait(20000);
                string says = way == "refused" ? "Valid=FALSE\nreasontext=" : "Valid=TRUE\nTicket=";
                int size = Encoding.Latin1.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {says.Length + letters + (way.StartsWith("half") ? 50 : way == "too large" ? 0x5000 : 0)}\r\n\r\n{says}", bytes);
                for (int i = 0; i < letters; i++) bytes[size + i] = (byte)(ticket[i] ^ Mask);
                for (int i = 0; i < (way == "twice" ? 2 : 1); i++) line.Write(bytes, 0, size + letters);
                Array.Clear(bytes);
                for (int i = 0; i < 5 && way == "too large"; i++) line.Write(bytes);
            }
            finally
            {
                Array.Clear(bytes);
                Lent();
                if (way != "half and gone") gone.Wait();
            }
        });
        byte* name = stackalloc byte[letters + 1], text = stackalloc byte[letters + 1];
        for (int i = 0; i < letters; i++) (name[i], text[i]) = ((byte)(user[i] ^ Mask), (byte)(password[i] ^ Mask));
        name[letters] = text[letters] = 0;
        _fetch.Ask(name, text);
        new Span<byte>(name, letters).Clear();
        new Span<byte>(text, letters).Clear();
        Assert.True(asked.Wait(20000));
        Nowhere(password); // as soon as it is sent, not only when somebody takes the answer
        if (way == "never taken") Thread.Sleep(600);
        if (way is "forgotten" or "never taken") _fetch.Forget();
        else
        {
            Span<byte> got = stackalloc byte[0x101], why = stackalloc byte[0x200];
            EnbTicketState state;
            while ((state = _fetch.Take(got, why)) == EnbTicketState.Waits) Thread.Sleep(5);
            Assert.Equal(given ? EnbTicketState.Given : EnbTicketState.Refused, state);
            if (given || way == "refused") Assert.True(Is(given ? got : why, ticket));
            got.Clear();
            why.Clear();
        }
        late.Set();
        Assert.True(right);
        Until(() => EnbTicketErrands.Live == _errands, "its block is freed");
        if (way == "late") Thread.Sleep(400);
        Nowhere(user);
        Nowhere(password);
        Nowhere(ticket);
        gone.Set();
        _servers[^1].Join();

        static byte[] Made() => [.. Enumerable.Range(0, letters).Select(_ => (byte)((byte)('a' + RandomNumberGenerator.GetInt32(26)) ^ Mask))];

        static bool Is(ReadOnlySpan<byte> text, byte[] masked)
        {
            bool same = true;
            for (int i = 0; i < letters; i++) same &= (text[i] ^ Mask) == masked[i];
            return same;
        }

        static void Nowhere(byte[] masked)
        {
            List<string> found = [];
            for (int i = 0; i < 5 && (i == 0 || found.Count != 0); i++)
            {
                if (i != 0) Thread.Sleep(100); // a thread may be about to clear
                found = EnbLoginTaskTests.Find(masked);
            }
            Assert.Empty(found);
        }

        // The arrays that the server's own SslStream has borrowed on this thread.
        static void Lent()
        {
            for (int size = 0x1000; size <= 0x10000; size *= 2)
            {
                byte[] first = ArrayPool<byte>.Shared.Rent(size), second = ArrayPool<byte>.Shared.Rent(size);
                ArrayPool<byte>.Shared.Return(first, true);
                ArrayPool<byte>.Shared.Return(second, true);
            }
        }
    }
}
