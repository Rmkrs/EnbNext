using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using EnbNext.App;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The game's files are brought up to date by Next itself. All of it with a made-up server on this computer and made-up folders: nothing here asks a real server, and nothing writes into an installation.</summary>
public sealed class EnbGameUpdateTests : IDisposable
{
    private static readonly TimeSpan Brake = TimeSpan.FromSeconds(60);

    /// <summary>A server that answers GET and nothing else.</summary>
    internal sealed class Web : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        public readonly ConcurrentDictionary<string, byte[]> Pages = new(StringComparer.Ordinal);
        public readonly ConcurrentQueue<string> Asked = new();
        /// <summary>So many bytes of this page, and then: the line is cut, or stands still.</summary>
        public readonly ConcurrentDictionary<string, (int Bytes, bool Stands, int Times)> Broken = new(StringComparer.Ordinal);
        public Action<string>? Asking;
        /// <summary>What is cut is broken off by the other side, and not only over too soon.</summary>
        public bool Resets;
        /// <summary>It takes the call and says nothing, whatever it is asked over.</summary>
        public volatile bool Silent;
        /// <summary>Pages that lie at another address.</summary>
        public readonly ConcurrentDictionary<string, string> Moved = new(StringComparer.Ordinal);
        /// <summary>It speaks https alone.</summary>
        public X509Certificate2? Certificate;
        /// <summary>What something between puts into each page, another text each time: before its end, as a browser would want it.</summary>
        public Func<string>? Adds;
        public string Kind = "text/html; charset=UTF-8";
        public Func<string, bool>? Refuses;

        public Web()
        {
            _listener.Start();
            _ = Task.Run(async () =>
            {
                while (!_stop.IsCancellationRequested)
                    try
                    {
                        var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                        _ = Task.Run(() => Answer(client));
                    }
                    catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { return; }
            });
        }

        private int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        /// <summary>The same server twice: it does not speak https, so that one fails first, as Net-7's may.</summary>
        public Uri[] Addresses => [new($"https://127.0.0.1:{Port}/"), new($"http://127.0.0.1:{Port}/")];

        private async Task Answer(TcpClient client)
        {
            using (client)
                try
                {
                    if (Silent) await Task.Delay(Timeout.Infinite, _stop.Token);
                    Stream stream = client.GetStream();
                    if (Certificate is not null)
                    {
                        var secure = new SslStream(stream);
                        stream = secure;
                        await secure.AuthenticateAsServerAsync(Certificate);
                    }

                    var head = new List<byte>();
                    var one = new byte[1];
                    while (head.Count < 4000 && !(head.Count >= 4 && head[^1] == '\n' && head[^3] == '\n'))
                    {
                        if (await stream.ReadAsync(one, _stop.Token) == 0) return;
                        head.Add(one[0]);
                        if (head.Count == 1 && one[0] == 0x16) return; // somebody begins https
                    }
                    string path = Uri.UnescapeDataString(Encoding.ASCII.GetString([.. head]).Split(' ')[1]);
                    Asked.Enqueue(path);
                    Asking?.Invoke(path);
                    if (Moved.TryGetValue(path, out string? to))
                    {
                        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 302 Found\r\nLocation: {to}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), _stop.Token);
                        return;
                    }

                    if (Refuses?.Invoke(path) == true)
                    {
                        await stream.WriteAsync("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), _stop.Token);
                        return;
                    }

                    bool there = Pages.TryGetValue(path, out byte[]? page);
                    if (Adds is not null && page is not null && Path.GetExtension(path) is ".htm" or ".html")
                    {
                        string text = Encoding.Latin1.GetString(page!);
                        page = Encoding.Latin1.GetBytes(text.Insert(text.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase) is var end and >= 0 ? end : text.Length, Adds!()));
                    }

                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(there ? "200 OK" : "404 Not Found")}\r\nContent-Type: {Kind}\r\nContent-Length: {page?.Length ?? 0}\r\nConnection: close\r\n\r\n"), _stop.Token);
                    if (page is null) return;
                    if (Broken.TryGetValue(path, out var broken) && broken.Times > 0)
                    {
                        Broken[path] = broken with { Times = broken.Times - 1 };
                        await stream.WriteAsync(page.AsMemory(0, broken.Bytes), _stop.Token);
                        if (broken.Stands) await Task.Delay(Timeout.Infinite, _stop.Token);
                        if (Resets)
                        {
                            client.LingerState = new LingerOption(true, 0);
                            client.Client.Close(); // the stream would say goodbye first
                        }

                        return;
                    }
                    await stream.WriteAsync(page, _stop.Token);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException or ObjectDisposedException or System.Security.Authentication.AuthenticationException) { }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
        }
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-update-" + Guid.NewGuid().ToString("N"));
    private readonly Web _web = new();
    private readonly List<EnbGameUpdate> _clients = [];
    private readonly ConcurrentQueue<string> _log = new();
    private Func<bool> _retail = static () => false;
    private Func<string, long> _room = static _ => long.MaxValue;
    private Func<string, string?> _missing = static _ => null;
    private Action<string>? _placing;
    private TimeSpan _answer = TimeSpan.FromSeconds(20);
    private int _limits;
    private TimeSpan _check = TimeSpan.FromSeconds(60);
    private TimeSpan _patience = TimeSpan.FromSeconds(60);
    private DateTime _now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

    private string Game => Path.Combine(_root, "Earth & Beyond");
    private string Launcher => Path.Combine(_root, "Net-7");
    private string Own => Path.Combine(_root, "own");

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.End(Brake);
            client.Dispose();
        }
        _web.Dispose();
        foreach (string link in Directory.Exists(Game) ? Directory.GetDirectories(Game) : []) if (new DirectoryInfo(link).LinkTarget is not null) Directory.Delete(link);
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static byte[] B(string text) => Encoding.Latin1.GetBytes(text);
    private static string Line(string path, byte[] bytes) => $"./{path}\t{EnbUpdateFile.CrcOf(bytes):X8}\t{bytes.Length}";
    private static byte[] ListOf(params (string Path, string Text)[] files) => B(string.Join("\r\n", files.Select(f => Line(f.Path, B(f.Text)))) + "\r\n");

    private void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, B(text));
    }

    private string Has(string path) => File.Exists(Path.Combine(Game, path)) ? Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Game, path))) : "nothing";
    private string? Version => File.Exists(Path.Combine(Launcher, "Client-Version.txt")) ? File.ReadAllText(Path.Combine(Launcher, "Client-Version.txt")) : null;

    private void Serve(string version, params (string Path, string Text)[] files)
    {
        _web.Pages["/Client/Version.txt"] = B(version);
        _web.Pages["/Client/Files.txt"] = ListOf(files);
        foreach (var (path, text) in files) _web.Pages["/Client/Files/" + path] = B(text);
    }

    // As the launcher leaves it.
    private void Install(string version, params (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files) Put(Path.Combine(Game, path), text);
        Put(Path.Combine(Launcher, "Client-Version.txt"), version);
        File.WriteAllBytes(Path.Combine(Launcher, "Client-FileList.txt"), ListOf(files));
    }

    /// <param name="loaded">Its login screen is there.</param>
    private EnbGameUpdate Client(bool loaded = true)
    {
        var client = new EnbGameUpdate(new EnbUpdatePlaces
        {
            Game = Game, Launcher = Launcher, Own = Own, Server = () => new EnbUpdateServer(_web.Addresses, EnbUpdateServer.Handler(), () =>
            {
                _limits++;
                return _answer;
            }, _log.Enqueue),
            RetailRuns = () => _retail(), Room = f => _room(f), Missing = f => _missing(f), KnownClient = Convert.ToHexStringLower(SHA256.HashData("known"u8)), Placing = f => _placing?.Invoke(f), Patience = _patience, Check = _check, Now = () => _now,
        }, _log.Enqueue);
        lock (_clients) _clients.Add(client);
        if (loaded) client.Loaded();
        return client;
    }

    private static void Until(Func<bool> done, string what)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(since.Elapsed < Brake, "waits for good: " + what);
            Thread.Sleep(2);
        }
    }

    private EnbUpdateResult End(EnbGameUpdate client, bool start = true)
    {
        if (start) client.Start();
        Until(() => client.Result is not null, string.Join(" | ", _log));
        return client.Result!;
    }

    // One start of the client, to its end.
    private EnbUpdateResult Once()
    {
        var client = Client();
        var result = End(client);
        client.Dispose();
        return result;
    }

    private int Asked(string part) => _web.Asked.Count(a => a.Contains(part, StringComparison.Ordinal));
    private string[] Beside() => Directory.Exists(_root) ? [.. Directory.GetFiles(_root, "*.enbnext-*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f))] : [];

    private static readonly (string, string)[] s_first = [("Data/client/ini/a.ini", "first a"), ("Data/client/mixfiles/one.mix", "first mix"), ("release/readme.txt", "first text"), ("news/old.htm", "news")];
    private static readonly (string, string)[] s_second = [("Data/client/ini/a.ini", "second a, longer"), ("Data/client/mixfiles/one.mix", "FIRST MIX"), ("release/readme.txt", "first text"), ("news/old.htm", "news"), ("Data/new folder/b.tga", "a new one")];

    [Fact]
    public void WhatIsNewIsFetchedAndTheVersionStands()
    {
        Install("320", s_first);
        Put(Path.Combine(Game, "Data/client/output/mine.ini"), "the player's own");
        Serve("321", s_second);
        var client = Client();
        Assert.False(client.MayLogIn());
        var result = End(client);
        Assert.Equal((EnbUpdateEnd.Placed, true), (result.End, result.StartAnew));
        Assert.False(client.MayLogIn()); // it has read the old files
        client.Dispose();
        foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
        Assert.Equal("the player's own", Has("Data/client/output/mine.ini"));
        Assert.Equal("321", Version);
        Assert.Equal(_web.Pages["/Client/Files.txt"], File.ReadAllBytes(Path.Combine(Launcher, "Client-FileList.txt")));
        Assert.Equal((3, 0), (Asked("/Client/Files/"), Asked("readme")));
        Assert.Equal((3, 3), client.Files);
        Assert.Empty(Beside());
        Assert.Contains(_log, l => l.Contains("https gives no version")); // tried first
        Assert.Contains(_log, l => l.Contains("asked over http."));
        // A slow line may take as long as it needs: each answer has the limit before it begins, before its bytes and before its end.
        Assert.True(_limits >= 3 * (_web.Asked.Count - 1), $"{_limits} limits for {_web.Asked.Count} answers");

        // The next start has nothing to do and shows nothing.
        _web.Asked.Clear();
        client = Client();
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), End(client));
        Assert.Equal((0, 0), (Asked("Files"), client.Files.Of));
        Assert.True(client.MayLogIn());
    }

    [Fact]
    public void WithoutTheLaunchersVersionAllIsLookedAt()
    {
        foreach (var (path, text) in s_first) Put(Path.Combine(Game, path), text);
        Serve("320", s_first);
        File.Delete(Path.Combine(Game, "news/old.htm"));
        Assert.Equal((EnbUpdateEnd.Placed, false), (Once() is var r ? r.End : 0, r.StartAnew)); // the news are nothing the client reads
        Assert.Equal((1, "news", "320"), (Asked("/Client/Files/"), Has("news/old.htm"), Version));
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
    }

    [Fact]
    public void WhatTheLauncherWritesItselfStays()
    {
        Install("1", ("Data/client/ini/Auth.ini", "net-7"), ("Data/common/Network.ini", "net-7"), ("Data/client/ini/rg_regdata.ini.orig", "net-7"));
        foreach (string file in new[] { "Data/client/ini/Auth.ini", "Data/common/Network.ini", "Data/client/ini/rg_regdata.ini.orig" }) Put(Path.Combine(Game, file), "the server he chose");
        Serve("2", ("Data/client/ini/Auth.ini", "net-7, new"), ("Data/common/Network.ini", "net-7, new"), ("Data/client/ini/rg_regdata.ini.orig", "net-7, new"));
        Assert.Equal((EnbUpdateEnd.Nothing, "2"), (Once().End, Version));
        Assert.Equal("the server he chose", Has("Data/client/ini/Auth.ini"));
        // But one that is not there is fetched.
        File.Delete(Path.Combine(Game, "Data/common/Network.ini"));
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal(("net-7, new", "the server he chose"), (Has("Data/common/Network.ini"), Has("Data/client/ini/Auth.ini")));
    }

    [Fact]
    public void OfTwoAtTheSameMomentOneUpdatesAndTheOtherWaits()
    {
        Install("320", s_first);
        Serve("321", s_second);
        using var gate = new ManualResetEventSlim();
        using var reached = new ManualResetEventSlim();
        _placing = _ =>
        {
            reached.Set();
            gate.Wait(Brake);
        };
        EnbGameUpdate one = Client(), two = Client();
        try
        {
            one.Start();
            Assert.True(reached.Wait(Brake));
            two.Start();
            Until(() => two.Doing == EnbGameUpdate.Work.Waits, "the second one waits");
            Assert.Equal(EnbGameUpdate.Work.Places, one.Doing);
            Assert.False(two.MayLogIn());
            Assert.False(two.Play()); // not even the way back to the server, while files are exchanged
            Assert.Null(two.Result);
        }
        finally { gate.Set(); }
        Assert.Equal(EnbUpdateEnd.Placed, End(one, false).End);
        // The other one has read the old files by now.
        var result = End(two, false);
        Assert.Equal((EnbUpdateEnd.Placed, true), (result.End, result.StartAnew));
        Assert.False(two.MayLogIn());
        Assert.Equal(1, Asked("/Client/Files/Data/client/ini/a.ini"));
    }

    [Fact]
    public void WhereSomebodyPlaysNothingIsLookedAt()
    {
        Install("320", s_first);
        Serve("320", s_first);
        var player = Client();
        End(player);
        Assert.True(player.MayLogIn());
        Serve("321", s_second);
        _web.Asked.Clear();
        var second = Client();
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Skipped), End(second));
        // Who has decided to skip counts as well, also before he logs in.
        player.Dispose();
        Assert.Equal(EnbUpdateEnd.Skipped, Once().End);
        Assert.True(second.MayLogIn());
        Assert.Empty(_web.Asked);
        second.Dispose();
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
    }

    [Fact]
    public void WhoWaitsAtTheLoginDoesNotCountAndStartsAnew()
    {
        Install("320", s_first);
        Serve("320", s_first);
        var waits = Client();
        Assert.Equal(EnbUpdateEnd.Nothing, End(waits).End);
        Serve("321", s_second);
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.False(waits.MayLogIn());
        Assert.Equal((EnbUpdateEnd.Placed, true), (waits.Result!.End, waits.Result.StartAnew));
        // It has let go: the next one may update again.
        Serve("322", s_first);
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
    }

    [Fact]
    public void RetailsClientIsLeftAlone()
    {
        Install("320", s_first);
        Serve("321", s_second);
        _retail = static () => true;
        Assert.Equal(EnbUpdateEnd.Skipped, Once().End);
        Assert.Empty(_web.Asked);
        // It is started while the files are fetched: what came is kept for the next start.
        int asked = 0;
        _retail = () => ++asked > 1;
        Assert.Equal(EnbUpdateEnd.Skipped, Once().End);
        Assert.Equal(("first a", "320", 3), (Has("Data/client/ini/a.ini"), Version, Beside().Length));
        _retail = static () => false;
        _web.Asked.Clear();
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal((0, "second a, longer", "321"), (Asked("/Client/Files/"), Has("Data/client/ini/a.ini"), Version));
        Assert.Empty(Beside());
    }

    // ---- the repair (the launcher's "Reset Updates")

    private static readonly (string Path, string Text)[] s_launchers = [("bin/net7proxy.exe", "a proxy"), ("bin/cdata.dat", "the items"), ("database/GalaxyMap.dat", "the map")];

    // All in order, the launcher's too, and a client whose start is over.
    private EnbGameUpdate InOrder()
    {
        Install("321", [.. s_second, ("Data/client/ini/Auth.ini", "net-7")]);
        Serve("321", [.. s_second, ("Data/client/ini/Auth.ini", "net-7")]);
        _web.Pages["/Net7/Version.txt"] = B("545");
        _web.Pages["/Net7/Files.txt"] = ListOf(s_launchers);
        foreach (var (path, text) in s_launchers)
        {
            _web.Pages["/Net7/Files/" + path] = B(text);
            Put(Path.Combine(Launcher, path), text);
        }
        Put(Path.Combine(Launcher, "Net7-Version.txt"), "545");
        File.WriteAllBytes(Path.Combine(Launcher, "Net7-FileList.txt"), ListOf(s_launchers));
        var client = Client();
        Assert.False(client.CanRepair); // its start is not over
        Assert.False(client.Repair());
        Assert.Equal(EnbUpdateEnd.Nothing, End(client).End);
        _web.Asked.Clear();
        return client;
    }

    private EnbUpdateResult Repair(EnbGameUpdate client)
    {
        Assert.True(client.Repair());
        return End(client, false);
    }

    /// <summary>Broken with the same length, half written, too long, missing, empty, and one of the launcher's: all are as in the list behind it. What is the player's or the launcher's own stays.</summary>
    [Fact]
    public void ARepairBringsBackEveryFileThatIsNotAsInTheList()
    {
        var client = InOrder();
        Assert.True(client.MayLogIn()); // he has played, and is back at the login
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "second a, l0nger");
        Put(Path.Combine(Game, "Data/client/mixfiles/one.mix"), "FIRST");
        Put(Path.Combine(Game, "release/readme.txt"), "first text and more");
        File.Delete(Path.Combine(Game, "news/old.htm"));
        Put(Path.Combine(Game, "Data/new folder/b.tga"), "");
        Put(Path.Combine(Launcher, "bin/cdata.dat"), "the it");
        (string, string)[] his = [("Data/client/ini/Auth.ini", "the server he chose"), ("Data/client/output/mine.ini", "his options"), ("release/Screenshots/one.jpg", "his picture"), ("release/chat.log", "his log")];
        foreach (var (path, text) in his) Put(Path.Combine(Game, path), text);
        Put(Path.Combine(Launcher, "bin/net7proxy.exe"), "another proxy");

        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Placed, StartAnew: true, ReadAgain: true, Repaired: 6), Repair(client));
        Assert.Equal((6, 6), client.Files);
        Assert.False(client.MayLogIn()); // it has read the broken ones
        Assert.False(client.CanRepair);
        client.Dispose();
        foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
        foreach (var (path, text) in his) Assert.Equal(text, Has(path));
        Assert.Equal(("the items", "another proxy"), (File.ReadAllText(Path.Combine(Launcher, "bin/cdata.dat")), File.ReadAllText(Path.Combine(Launcher, "bin/net7proxy.exe"))));
        Assert.Equal((1, 1, 5, 1), (Asked("/Client/Files.txt"), Asked("/Net7/Files.txt"), Asked("/Client/Files/"), Asked("/Net7/Files/")));
        Assert.Empty(Beside());

        // The next one finds all in order, and says so.
        client = Client();
        End(client);
        Assert.Equal(EnbUpdateEnd.Nothing, Repair(client).End);
        Assert.Equal((0, (8, 8)), (client.Result!.Repaired, client.Files));
        Assert.True(client.MayLogIn());
    }

    /// <summary>What the client does not read needs no new start; the launcher's two are read again.</summary>
    [Fact]
    public void ARepairOfTheLaunchersFileAloneNeedsNoNewStart()
    {
        var client = InOrder();
        Put(Path.Combine(Launcher, "database/GalaxyMap.dat"), "tha map");
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Placed, ReadAgain: true, Repaired: 1), Repair(client));
        Assert.Equal("the map", File.ReadAllText(Path.Combine(Launcher, "database/GalaxyMap.dat")));
        Assert.True(client.MayLogIn());
    }

    [Fact]
    public void ARepairCanBeStoppedAsLongAsItExamines()
    {
        var client = InOrder();
        Assert.True(client.MayLogIn());
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "broken");
        using var gate = new ManualResetEventSlim();
        using var reached = new ManualResetEventSlim();
        string at = "/Net7/Version.txt"; // behind the files of the game
        _web.Asking = path =>
        {
            if (path != at) return;
            reached.Set();
            gate.Wait(Brake);
        };
        try
        {
            Assert.True(client.Repair());
            Assert.False(client.Repair());
            Assert.True(reached.Wait(Brake));
            Assert.Equal((EnbGameUpdate.Work.Examines, (6, 8)), (client.Doing, client.Files));
            Assert.Equal((false, false), (client.MayLogIn(), client.CanRepair));
            client.CancelRepair();
            Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Cancelled), End(client, false));
            Assert.Equal(("broken", 0), (Has("Data/client/ini/a.ini"), Asked("/Client/Files/")));
            Assert.True(client.MayLogIn());

            // While it fetches it goes to its end.
            gate.Set();
            Until(() => client.CanRepair, "it is over");
            gate.Reset();
            reached.Reset();
            at = "/Client/Files/Data/client/ini/a.ini";
            Until(client.Repair, "once more");
            Assert.True(reached.Wait(Brake));
            Assert.Equal(EnbGameUpdate.Work.Fetches, client.Doing);
            client.CancelRepair();
        }
        finally { gate.Set(); }
        Assert.Equal((EnbUpdateEnd.Placed, 1), (End(client, false).End, client.Result!.Repaired));
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
    }

    [Fact]
    public void NothingIsRepairedWhileSomebodyElsePlays()
    {
        var client = InOrder();
        var player = Client();
        End(player);
        Assert.True(player.MayLogIn());
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "broken");
        _web.Asked.Clear();
        var others = new EnbUpdateResult(EnbUpdateEnd.Held, Why: "Another client is still open.", Fault: EnbUpdateFault.Plays);
        Assert.Equal(others, Repair(client));
        player.Dispose();
        _retail = static () => true;
        Assert.Equal(others, Repair(client));
        Assert.Empty(_web.Asked);
        // Retail is started while the file is fetched.
        int asked = 0;
        _retail = () => ++asked > 1;
        Assert.Equal(others, Repair(client));
        Assert.Equal("broken", Has("Data/client/ini/a.ini"));
        Assert.True(client.MayLogIn());
        _retail = static () => false;
        Assert.Equal(1, Repair(client).Repaired);

        var without = Client();
        without.AsksTheServer = false;
        End(without);
        Assert.False(without.CanRepair);
        Assert.False(without.Repair());
    }

    private const string Page = "<html><body>\r\nThe people who made it. </BODY> is a word too.\r\n</body></html>\r\n";

    /// <summary>A proxy before the server may put a script of its own into every page, another one each time. The page that the list means is what is left without it, and the list's checksum is the proof.</summary>
    [Theory]
    [InlineData(Page)]
    [InlineData("no end of a body")]
    public void WhatSomethingBetweenPutsIntoAPageIsTakenOut(string page)
    {
        int times = 0;
        _web.Adds = () => $"<script>(function(){{var n='{++times}';var e='</body>'}})();</script>";
        (string, string)[] now = [.. s_second, ("Data/client/text/credits.htm", page), ("news/more.html", "<body></body>")];
        Install("320", s_first);
        Serve("321", now);
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (Once().End, Version));
        foreach (var (path, text) in now) Assert.Equal(text, Has(path));
        Assert.Equal(1, Asked("credits.htm"));
        Assert.Empty(Beside());
    }

    /// <summary>Only a page, only where such a thing stands, and no more of it than that.</summary>
    [Theory]
    [InlineData("credits.htm", "text/plain", 50)]
    [InlineData("credits.htm", "text/html", 70_000)]
    [InlineData("credits.txt", "text/html", 50)]
    public void NothingElseIsTakenOut(string name, string kind, int length)
    {
        string path = "/Client/Files/Data/client/text/" + name;
        Install("320", s_first);
        Serve("321", [.. s_second, ("Data/client/text/" + name, Page)]);
        _web.Kind = kind;
        _web.Pages[path] = B(Page.Insert(Page.LastIndexOf("</body>", StringComparison.Ordinal), new string('x', length)));
        Once();
        Assert.Equal("nothing", Has("Data/client/text/" + name));
    }

    /// <summary>A file that the server has not as its list says is named, and nothing is changed: a game that is old in parts would be worse. What came right is there for the next time.</summary>
    [Theory]
    [InlineData("FIRST M")]
    [InlineData("FIRST MIX and more")]
    [InlineData("first mix")]
    [InlineData(null)]
    public void AFileThatIsNotRightIsNamed(string? sent)
    {
        const string mix = "/Client/Files/Data/client/mixfiles/one.mix";
        var client = InOrder();
        string[] broken = ["Data/client/ini/a.ini", "Data/client/mixfiles/one.mix", "release/readme.txt"];
        foreach (string path in broken) Put(Path.Combine(Game, path), "broken");
        if (sent is null) _web.Pages.TryRemove(mix, out _);
        else _web.Pages[mix] = B(sent);
        var result = Repair(client);
        Assert.Equal((EnbUpdateEnd.Failed, EnbUpdateFault.Wrong, "one.mix", 0, false), (result.End, result.Fault, result.File, result.Repaired, result.StartAnew));
        foreach (string path in broken) Assert.Equal("broken", Has(path));
        Assert.Equal(("321", 3, true), (Version, Asked(mix), client.MayLogIn()));
        _web.Pages[mix] = B("FIRST MIX");
        Assert.Equal((EnbUpdateEnd.Placed, 3), (Repair(client).End, client.Result!.Repaired));
        Assert.Equal(1, Asked("a.ini")); // it was there already
        Assert.Empty(Beside());
    }

    /// <summary>A server that refuses, or gives the same page for everything, has no answer: no file is blamed for it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AServerThatHasOnlyOtherAnswersIsNoneThatAnswers(bool refuses)
    {
        var client = InOrder();
        foreach (string path in new[] { "Data/client/ini/a.ini", "release/readme.txt" }) Put(Path.Combine(Game, path), "broken");
        if (refuses) _web.Refuses = static path => path.StartsWith("/Client/Files/", StringComparison.Ordinal);
        else
            _web.Asking = asked =>
            {
                if (asked.StartsWith("/Client/Files/", StringComparison.Ordinal)) foreach (string page in _web.Pages.Keys) _web.Pages[page] = B("<html>We are back soon, and everything will be better.</html>");
            };
        Assert.Equal((EnbUpdateEnd.Failed, EnbUpdateFault.Line, null), (Repair(client).End, client.Result!.Fault, client.Result!.File));
        Assert.Equal(("broken", "321", true), (Has("release/readme.txt"), Version, client.MayLogIn()));
        Assert.InRange(Asked("/Client/Files/"), 1, 3);
    }

    /// <summary>A page is nothing the game needs: an update goes on without it, and stays with the one that is there.</summary>
    [Fact]
    public void AnUpdateDoesNotWaitForAPage()
    {
        Install("320", s_first);
        Serve("321", [.. s_second[..3], ("news/old.htm", "newer news"), s_second[4]]);
        _web.Pages["/Client/Files/news/old.htm"] = B("something else");
        Assert.Equal((EnbUpdateEnd.Placed, "321", "news", "a new one"), (Once().End, Version, Has("news/old.htm"), Has("Data/new folder/b.tga")));
        Assert.Contains(_log, static l => l.Contains("news/old.htm", StringComparison.Ordinal));
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
        _web.Pages["/Net7/Version.txt"] = B("545");
        _web.Pages["/Net7/Files.txt"] = ListOf(s_launchers[0]);
        var client = Client();
        End(client);
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "broken");
        Assert.Equal((EnbUpdateEnd.Placed, 1, null, "news", "321"), (Repair(client).End, client.Result!.Repaired, client.Result!.File, Has("news/old.htm"), Version));
    }

    /// <summary>No answer, a file that does not come, and one that cannot take its place: he is told why, all is as it was before, and he may play or try again.</summary>
    [Fact]
    public void ARepairThatDoesNotSucceedChangesNothing()
    {
        var client = InOrder();
        (string, string)[] broken = [("Data/client/ini/a.ini", "broken"), ("Data/client/mixfiles/one.mix", "half")];
        foreach (var (path, text) in broken) Put(Path.Combine(Game, path), text);
        void AllAsBefore()
        {
            foreach (var (path, text) in broken) Assert.Equal(text, Has(path));
            Assert.False(client.IsBroken);
            Assert.True(client.MayLogIn());
        }

        foreach (string page in new[] { "/Client/Version.txt", "/Client/Files.txt", "/Net7/Files.txt" })
        {
            Assert.True(_web.Pages.TryRemove(page, out byte[]? said));
            Assert.Equal((EnbUpdateEnd.Unreachable, "The update server did not answer. Nothing was changed."), (Repair(client).End, client.Result!.Why));
            _web.Pages[page] = said!;
            AllAsBefore();
        }

        _web.Broken["/Client/Files/Data/client/mixfiles/one.mix"] = (2, false, 3);
        Assert.Equal((EnbUpdateEnd.Failed, EnbUpdateFault.Line), (Repair(client).End, client.Result!.Fault));
        AllAsBefore();

        int placed = 0;
        _placing = _ => { if (++placed == 2) throw new IOException("held"); };
        Assert.Equal((EnbUpdateEnd.Failed, 0), (Repair(client).End, client.Result!.Repaired));
        _placing = null;
        AllAsBefore();
        Assert.Equal((EnbUpdateEnd.Placed, 2), (Repair(client).End, client.Result!.Repaired));
        Assert.Empty(Beside());
    }

    /// <summary>As with the launcher: what he changed stays as long as the server has nothing new for it, whatever its length, also with a new version. Has it something new, his is written over, and nothing of it is kept or said.</summary>
    [Fact]
    public void WhatThePlayerChangedStaysUntilTheServerHasANewOne()
    {
        Install("320", s_first);
        Serve("320", s_first);
        (string, string)[] his = [("Data/client/ini/a.ini", "his own a, longer"), ("Data/client/mixfiles/one.mix", "his 9 let"), ("news/old.htm", "his own news")];
        foreach (var (path, text) in his) Put(Path.Combine(Game, path), text);
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), Once());
        foreach (var (path, text) in his) Assert.Equal(text, Has(path));
        Assert.Equal((0, 0), (Asked("/Client/Files.txt"), Asked("/Client/Files/")));

        // Two of them are new, and one that lies where the old list had none.
        Serve("321", s_second);
        Put(Path.Combine(Game, "Data/new folder/b.tga"), "his own b");
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Placed, StartAnew: true), Once());
        foreach (var (path, text) in s_second) Assert.Equal(path == "news/old.htm" ? "his own news" : text, Has(path));
        Assert.Equal(3, Asked("/Client/Files/"));
        Assert.Empty(Beside());
        Assert.DoesNotContain(Directory.GetFiles(_root, "*", SearchOption.AllDirectories), static f => File.ReadAllText(f) is "his own a, longer" or "his 9 let" or "his own b");
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), Once());
    }

    /// <summary>Cut off anywhere before the new files count, his is back; behind that moment it goes with the other old ones.</summary>
    [Fact]
    public void WhatHeChangedIsBackWhenTheUpdateIsCutOff()
    {
        Install("320", s_first);
        Serve("321", s_second);
        string mine = Path.Combine(Game, "Data/client/ini/a.ini");
        Put(mine, "his own a, longer");
        for (int at = 1; at <= 6; at++) // three files, the list, the version, and the moment before they count
        {
            CutOff(at);
            var back = Client();
            Assert.Equal("his own a, longer", Has("Data/client/ini/a.ini"));
            back.Dispose();
        }

        CutOff(7);
        Client().Dispose();
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        Assert.Empty(Beside());
    }

    /// <summary>Without the launcher's list (it is gone, it cannot be read, "Reset Updates") each file is held against its checksum, as the launcher does it.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("no list")]
    public void WithoutTheListEveryFileIsHeldAgainstItsChecksum(string? list)
    {
        Install("320", s_first);
        Serve("320", s_first);
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "his own a, longer");
        Put(Path.Combine(Game, "news/old.htm"), "NEWS"); // as long as the one of the list
        string at = Path.Combine(Launcher, "Client-FileList.txt");
        if (list is null) File.Delete(at);
        else File.WriteAllText(at, list);
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal(("first a", "news"), (Has("Data/client/ini/a.ini"), Has("news/old.htm")));
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), Once());
    }

    [Fact]
    public void WhatIsMissingOrEmptyIsFetchedAtAnyTime()
    {
        Install("320", s_first);
        Serve("320", s_first);
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
        _web.Asked.Clear();
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "");
        File.Delete(Path.Combine(Game, "release/readme.txt"));
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true });
        Assert.Equal(("first a", "first text", 2, 0), (Has("Data/client/ini/a.ini"), Has("release/readme.txt"), Asked("/Client/Files/"), Asked("/Client/Files.txt")));
    }

    [Fact]
    public void AClientExeThatDoesNotFitIsToldOnceAndNothingIsReplaced()
    {
        Install("320", [.. s_first, ("release/client.exe", "known")]);
        Serve("321", [.. s_second, ("release/client.exe", "another one")]);
        string? looked = null;
        _missing = f =>
        {
            looked = File.ReadAllText(f);
            return "the letter-group table";
        };
        var client = Client();
        Assert.Equal((EnbUpdateEnd.TooNew, true), (End(client).End, client.Result!.Tell));
        Assert.Equal("another one", looked); // the fetched one was asked, before anything was replaced
        Assert.Equal(("known", "first a", "320"), (Has("release/client.exe"), Has("Data/client/ini/a.ini"), Version));
        Assert.True(client.MayLogIn()); // with the files he has
        client.Told();
        Assert.False(client.Result!.Tell);
        client.Dispose();
        // Looked at again at each start, told once.
        looked = null;
        _web.Asked.Clear();
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.TooNew), Once());
        Assert.Equal(("another one", 0), (looked, Asked("/Client/Files/")));
        Serve("322", [.. s_second, ("release/client.exe", "yet another one")]);
        Assert.True(Once().Tell);
        // A newer Next knows it.
        _missing = static _ => null;
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal(("yet another one", "second a, longer", "322"), (Has("release/client.exe"), Has("Data/client/ini/a.ini"), Version));
    }

    // What a process leaves that is ended at that moment: the exception is none that the update knows, so nothing is put right by it.
    private sealed class PowerGone : Exception;

    [Fact]
    public void CutOffAtAnyFileAllIsAsBeforeAndTheNextStartEndsIt()
    {
        // Three files, the list, the version, and the moment before all of it counts.
        for (int at = 1; at <= 6; at++)
        {
            Install("320", s_first);
            Put(Path.Combine(Game, "Data/new folder/b.tga"), "");
            File.Delete(Path.Combine(Game, "Data/new folder/b.tga"));
            Serve("321", s_second);
            int n = 0;
            _placing = _ =>
            {
                if (++n == at) throw new PowerGone();
            };
            Once();
            Assert.Equal(at, n);
            _placing = null;
            if (at > 1) Assert.Equal("second a, longer", Has("Data/client/ini/a.ini")); // half an update lies there
            // The next start finds no server: the player has the old files, all of them.
            byte[] said = _web.Pages["/Client/Version.txt"];
            _web.Pages.TryRemove("/Client/Version.txt", out _);
            Assert.Equal(EnbUpdateEnd.Unreachable, Once().End);
            foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
            Assert.Equal(("nothing", "320"), (Has("Data/new folder/b.tga"), Version));
            // And with a server it is done, with what was fetched.
            _web.Pages["/Client/Version.txt"] = said;
            _web.Asked.Clear();
            Assert.Equal(EnbUpdateEnd.Placed, Once().End);
            foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
            Assert.Equal(("321", 0), (Version, Asked("/Client/Files/")));
            Assert.Empty(Beside());
        }
    }

    // An exchange that is ended at that moment, as by the power: 1 the first file, 6 the moment before all counts, 7 the one behind it (of three files, the list and the version).
    private void CutOff(int at)
    {
        int n = 0;
        _placing = _ =>
        {
            if (++n == at) throw new PowerGone();
        };
        Once();
        _placing = null;
        Assert.Equal(at, n);
    }

    /// <summary>Nobody logs in with half an update, not he who stood at the login while another client was ended in the middle of it, and not on the way back to the server.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void AnExchangeThatAnotherClientBrokeOffIsPutRightBeforeAnybodyPlays(int at)
    {
        Install("320", s_first);
        Serve("320", s_first);
        EnbGameUpdate waits = Client(), back = Client();
        Assert.Equal(EnbUpdateEnd.Nothing, End(waits).End);
        Serve("321", s_second);
        CutOff(at);
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        Assert.False(waits.MayLogIn());
        Until(waits.MayLogIn, "it is put right");
        foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        Assert.Equal(("nothing", "320"), (Has("Data/new folder/b.tga"), Version));
        waits.Dispose();
        CutOff(at);
        Assert.False(back.Play());
        Until(back.Play, "it is put right for the way back");
        foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        back.Dispose();
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (Once().End, Version));
    }

    /// <summary>MEDIUM 2: what is put back is not noted as done, and what is done is noted, wherever it is cut off.</summary>
    [Fact]
    public void TheNotesSayWhatLiesThere()
    {
        (string, string)[] files = [.. s_first, ("Data/client/ini/c.ini", "whole")];
        Install("319", [.. s_first, ("Data/client/ini/c.ini", "cut")]);
        Serve("320", files);
        CutOff(4); // the one file, the list, the version, and then the moment before they count
        byte[] said = _web.Pages["/Client/Version.txt"];
        _web.Pages.TryRemove("/Client/Version.txt", out _);
        Assert.Equal((EnbUpdateEnd.Unreachable, "cut"), (Once().End, Has("Data/client/ini/c.ini")));
        _web.Pages["/Client/Version.txt"] = said;
        Assert.Equal((EnbUpdateEnd.Placed, "whole"), (Once().End, Has("Data/client/ini/c.ini")));

        // Behind that moment the new files stay, and the next start notes it.
        Serve("321", s_second);
        var waits = Client();
        CutOff(7);
        Assert.Equal(("321", "second a, longer"), (Version, Has("Data/client/ini/a.ini")));
        Assert.True(End(waits).StartAnew); // it was made before, and has read the old ones
        waits.Dispose();
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "the player's own, of another length");
        Assert.Equal((EnbUpdateEnd.Nothing, "the player's own, of another length"), (Once().End, Has("Data/client/ini/a.ini")));
        Assert.Empty(Beside());
    }

    /// <summary>MEDIUM 3: an old file that could not be deleted costs no file of the next update.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnOldFileThatStaysCostsNoOther()
    {
        Install("320", s_first);
        Serve("321", s_second);
        _placing = target =>
        {
            // The old a.ini cannot be deleted: a folder of its name with something in it stands for a file that is held.
            if (Path.GetFileName(target) != "old.txt") return;
            string old = Directory.GetFiles(_root, "a.ini.enbnext-old*", SearchOption.AllDirectories).Single();
            File.Move(old, old + ".kept");
            _held = new FileStream(old, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
        };
        try
        {
            Assert.Equal(EnbUpdateEnd.Placed, Once().End);
            Serve("322", s_first);
            CutOff(2);
            _web.Pages.TryRemove("/Client/Version.txt", out _);
            Assert.Equal(EnbUpdateEnd.Unreachable, Once().End);
            foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
            Serve("322", s_first);
            Assert.Equal(EnbUpdateEnd.Placed, Once().End);
            foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        }
        finally { _held!.Dispose(); }
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
        Assert.Equal(["a.ini"], Beside().Select(static n => n.Split('.')[0] + ".ini")); // only what this test laid aside
    }

    private FileStream? _held;

    /// <summary>LOW 4 and 5.</summary>
    [Fact]
    public void AListWithAFileTwiceAndOneThatIsNotThere()
    {
        Install("320", s_first);
        Serve("321", s_second);
        _web.Pages["/Client/Files.txt"] = [.. B(Line("Data/client/INI/A.INI", B("an older line")) + "\n"), .. _web.Pages["/Client/Files.txt"]];
        Assert.Equal((EnbUpdateEnd.Placed, "second a, longer"), (Once().End, Has("Data/client/ini/a.ini")));
        foreach (string? list in new[] { null, "no list" })
        {
            string at = Path.Combine(Launcher, "Client-FileList.txt");
            if (list is null) File.Delete(at);
            else File.WriteAllText(at, list);
            Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
            Assert.Equal(_web.Pages["/Client/Files.txt"], File.ReadAllBytes(at));
            _web.Asked.Clear();
            Assert.Equal((EnbUpdateEnd.Nothing, 0), (Once().End, Asked("Files")));
        }
    }

    /// <summary>He is told which of the two it is, plays with what he has, and the next start tries again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFolderThatCannotBeWrittenIsSaidAndKeepsNobodyOut()
    {
        Install("320", s_first);
        Serve("321", s_second);
        string inTheWay = Path.Combine(Game, "Data/client/ini/a.ini.enbnext-new");
        Directory.CreateDirectory(inTheWay); // what Windows answers then is what it answers without the right to write
        foreach (var fault in new[] { EnbUpdateFault.Rights, EnbUpdateFault.Space })
        {
            var client = Client();
            var result = End(client);
            Assert.Equal((EnbUpdateEnd.Failed, fault), (result.End, result.Fault));
            Assert.False(string.IsNullOrEmpty(result.Why));
            Assert.True(client.MayLogIn());
            client.Dispose();
            foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
            Assert.Equal("320", Version);
            if (Directory.Exists(inTheWay)) Directory.Delete(inTheWay);
            _room = static _ => 0;
        }
        _room = static _ => long.MaxValue;
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (Once().End, Version));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AFileThatSomebodyHoldsKeepsNobodyOut()
    {
        Install("320", s_first);
        Serve("321", s_second);
        using (new FileStream(Path.Combine(Game, "Data/client/mixfiles/one.mix"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var client = Client();
            Assert.Equal(EnbUpdateEnd.Held, End(client).End);
            foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
            Assert.Equal(("nothing", "320"), (Has("Data/new folder/b.tga"), Version));
            Assert.True(client.MayLogIn());
            client.Dispose();
        }
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal("321", Version);
        // The client itself has its mixes open for the whole run, in a way that lets them be exchanged.
        Serve("322", s_first);
        using (var mix = new FileStream(Path.Combine(Game, "Data/client/mixfiles/one.mix"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            Assert.Equal(EnbUpdateEnd.Placed, Once().End);
            Assert.Equal(("first mix", (int)'F'), (Has("Data/client/mixfiles/one.mix"), mix.ReadByte()));
        }
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
        Assert.Empty(Beside());
    }

    [Fact]
    public void WithoutAnAnswerThePlayerPlays()
    {
        Install("320", s_first);
        void Plays(string what, EnbUpdateEnd end = EnbUpdateEnd.Unreachable)
        {
            var client = Client();
            Assert.True(End(client).End == end, what + ": " + client.Result!.End);
            Assert.Equal(end == EnbUpdateEnd.Unreachable, client.Result.Why == "The update server did not answer. Nothing was changed.");
            Assert.NotNull(client.Result.Why);
            Assert.True(client.MayLogIn(), what);
            client.Dispose();
            Assert.Equal(("320", "first a"), (Version, Has("Data/client/ini/a.ini")));
        }
        Plays("no such page");
        Serve("321", s_second);
        foreach (string page in new[] { "<html>Please log in to the network of the hotel</html>", "<html>", "3 2 1", " " })
        {
            _web.Pages["/Client/Version.txt"] = B(page);
            Plays("another page: " + page);
        }
        _web.Pages.TryRemove("/Client/Files.txt", out _);
        _web.Pages["/Client/Version.txt"] = [];
        Plays("nothing");
        _web.Pages["/Client/Version.txt"] = B("321");
        Plays("no list", EnbUpdateEnd.Failed); // there is an update, and he is told that it did not come
        foreach (string list in new[] { "<html>", "./a.ini\t00000000", "./a.ini\t0000000\t1", "./a.ini\t00000000\t-1", "./../a.ini\t00000000\t1", "" })
        {
            _web.Pages["/Client/Files.txt"] = B(Line("news/old.htm", B("news")) + "\n" + list);
            if (list.Length == 0) _web.Pages["/Client/Files.txt"] = [];
            Plays("the list " + list, EnbUpdateEnd.Failed);
        }
        // One that takes the call and says nothing: the check has a limit.
        _answer = TimeSpan.FromMilliseconds(300);
        using var silent = new ManualResetEventSlim();
        _web.Asking = _ => silent.Wait(Brake);
        try { Plays("silence"); }
        finally { silent.Set(); }
        _web.Dispose();
        Plays("no server");
    }

    /// <summary>A server that takes the call and says nothing holds a login for as long as <see cref="EnbUpdatePlaces.Check"/>, counted from its first question; one that nobody waits for may take its time, and so may a file.</summary>
    [Fact]
    public void ASilentServerHoldsALoginNoLongerThanTheCheckMay()
    {
        Assert.Equal(TimeSpan.FromSeconds(8), new EnbUpdatePlaces { Game = Game, Own = Own, Server = static () => throw new InvalidOperationException() }.Check);
        Install("320", s_first);
        Serve("321", s_second);
        _check = TimeSpan.FromMilliseconds(400);
        _answer = TimeSpan.FromSeconds(50);
        _web.Silent = true;
        var client = Client();
        client.Start();
        Thread.Sleep(900);
        Assert.Null(client.Result); // nobody waits for it
        var since = System.Diagnostics.Stopwatch.StartNew();
        Until(client.MayLogIn, "a silent server");
        Assert.True(since.Elapsed < TimeSpan.FromSeconds(20), $"{since.Elapsed}"); // https alone would take 25
        Assert.Equal((EnbUpdateEnd.Unreachable, "320", "first a"), (client.Result!.End, Version, Has("Data/client/ini/a.ini")));
        client.Dispose();

        // He presses at once: not before that time, for a server may think for a moment.
        client = Client();
        since.Restart();
        client.Start();
        Until(client.MayLogIn, "a silent server");
        Assert.True(since.Elapsed >= _check);
        client.Dispose();

        // The list of the launcher's files does not come: what is known of the game's is fetched all the same.
        _web.Silent = false;
        using var gate = new ManualResetEventSlim();
        _web.Asking = path => { if (path.StartsWith("/Net7/", StringComparison.Ordinal)) gate.Wait(Brake); else if (path.EndsWith("a.ini", StringComparison.Ordinal)) Thread.Sleep(900); };
        client = Client();
        client.Start();
        Until(() =>
        {
            Assert.False(client.MayLogIn());
            return client.Result is not null;
        }, "a file");
        gate.Set();
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (client.Result!.End, Version));
    }

    /// <summary>The first address takes the call and says nothing: it is given up in time for the second one (4 seconds, EnbUpdateServer.Handler).</summary>
    [Fact]
    public void ASilentAddressLeavesTimeToTheNext()
    {
        using var silent = new Web { Silent = true };
        Serve("320", s_first);
        using var server = new EnbUpdateServer([silent.Addresses[0], _web.Addresses[1]], EnbUpdateServer.Handler(), static () => TimeSpan.FromSeconds(40), _log.Enqueue);
        var since = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(B("320"), server.Version("Client", default));
        Assert.InRange(since.Elapsed.TotalSeconds, 3, 20);
    }

    /// <summary>The server may point to another address, as the launcher follows it; but never from https to http.</summary>
    [Fact]
    public void NoAddressLeadsFromHttpsToHttp()
    {
        using var key = RSA.Create(2048);
        using var made = new CertificateRequest("CN=made up", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null);
        using var secure = new Web { Certificate = certificate };
        Serve("320", s_first);
        EnbUpdateServer Server(Uri address)
        {
            var handler = (SocketsHttpHandler)EnbUpdateServer.Handler();
            handler.SslOptions.RemoteCertificateValidationCallback = static (_, _, _, _) => true; // made up, as the server
            return new EnbUpdateServer([address], handler, static () => TimeSpan.FromSeconds(30), _log.Enqueue);
        }

        secure.Moved["/Client/Version.txt"] = new Uri(_web.Addresses[1], "Client/Version.txt").AbsoluteUri;
        using (var server = Server(secure.Addresses[0])) Assert.Null(server.Version("Client", default));
        Assert.Equal(["/Client/Version.txt"], secure.Asked);
        Assert.Empty(_web.Asked);
        // From https to https, and from http to another address.
        secure.Moved["/Client/Version.txt"] = new Uri(secure.Addresses[0], "there").AbsoluteUri;
        secure.Pages["/there"] = B("321");
        using (var server = Server(secure.Addresses[0])) Assert.Equal(B("321"), server.Version("Client", default));
        using var other = new Web();
        other.Pages["/there"] = B("322");
        _web.Moved["/Client/Version.txt"] = new Uri(other.Addresses[1], "there").AbsoluteUri;
        using (var server = Server(_web.Addresses[1])) Assert.Equal(B("322"), server.Version("Client", default));
        // And one whose certificate nobody knows is not asked at all.
        using (var server = new EnbUpdateServer([secure.Addresses[0]], EnbUpdateServer.Handler(), static () => TimeSpan.FromSeconds(30), _log.Enqueue)) Assert.Null(server.Version("Client", default));
        Assert.Equal(3, secure.Asked.Count);
    }

    [Fact]
    public void AFileThatDoesNotComeEndsInAReasonAndIsTriedAgain()
    {
        Install("320", s_first);
        Serve("321", s_second);
        const string page = "/Client/Files/Data/client/ini/a.ini";
        // Once cut off, and it goes on; once broken off by the server or something between, and it goes on.
        _web.Broken[page] = (4, false, 1);
        var client = Client();
        Assert.Equal(EnbUpdateEnd.Placed, End(client).End);
        Assert.Equal((client.Bytes.Of, 2), (client.Bytes.Done, Asked(page)));
        client.Dispose();
        _web.Resets = true;
        const string large = "/Client/Files/Data/large.tga";
        Serve("321b", [.. s_second, ("Data/large.tga", new string('l', 900_000))]);
        _web.Broken[large] = (700_000, false, 1);
        Assert.Equal((EnbUpdateEnd.Placed, 2), (Once().End, Asked(large)));
        _web.Resets = false;
        Serve("321", s_second);
        Assert.Equal((EnbUpdateEnd.Nothing, "321"), (Once().End, Version)); // what is no longer in the list stays
        // Other bytes each time than the list says.
        Serve("322", s_first);
        foreach (var (wrong, why) in new[] { ("first", "shorter"), ("first a and more", "longer") })
        {
            _web.Pages[page] = B(wrong);
            client = Client();
            Assert.Contains(why, End(client).Why);
            client.Dispose();
        }
        _web.Pages[page] = B("FIRST A");
        client = Client();
        var result = End(client);
        Assert.Contains("checksum", result.Why);
        Assert.Equal(EnbUpdateEnd.Failed, result.End);
        Assert.Contains("a.ini", result.Why);
        Assert.True(client.MayLogIn()); // with the files he has, all of them
        foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
        Assert.Equal("321", Version);
        client.Dispose();
        // The next start tries again.
        _web.Pages[page] = B("first a");
        Assert.Equal((EnbUpdateEnd.Placed, "322"), (Once().End, Version));
        // One that stands still is given up.
        Serve("323", s_second);
        _web.Broken[page] = (4, true, 99);
        var patient = _answer;
        _web.Asking = asked => _answer = asked == page ? TimeSpan.FromMilliseconds(100) : patient; // the others may take as long as they need on a busy computer
        Assert.Equal((EnbUpdateEnd.Failed, "322"), (Once().End, Version));
    }

    [Fact]
    public void WithoutRoomNothingIsFetched()
    {
        Install("320", s_first);
        Serve("321", s_second);
        _room = static _ => 64 << 20;
        var result = Once();
        Assert.Equal((EnbUpdateEnd.Failed, 0, "320"), (result.End, Asked("/Client/Files/"), Version));
        Assert.Contains("not enough room", result.Why);
        Assert.Empty(Beside());
    }

    [Fact]
    public void OfTheLaunchersOwnFilesOnlyTwoAreNexts()
    {
        Install("320", s_first);
        Serve("320", s_first);
        (string Path, string Text)[] files = [("bin/net7proxy.exe", "a new proxy"), ("bin/cdata.dat", "new items"), ("database/GalaxyMap.dat", "the map")];
        _web.Pages["/Net7/Version.txt"] = B("546");
        _web.Pages["/Net7/Files.txt"] = ListOf(files);
        foreach (var (path, text) in files) _web.Pages["/Net7/Files/" + path] = B(text);
        Put(Path.Combine(Launcher, "bin/net7proxy.exe"), "the proxy");
        Put(Path.Combine(Launcher, "bin/cdata.dat"), "old items");
        Put(Path.Combine(Launcher, "database/GalaxyMap.dat"), "the map");
        Put(Path.Combine(Launcher, "Net7-Version.txt"), "545");
        byte[] old = ListOf(("bin/net7proxy.exe", "the proxy"), ("bin/cdata.dat", "old items"), ("database/GalaxyMap.dat", "the map"));
        File.WriteAllBytes(Path.Combine(Launcher, "Net7-FileList.txt"), old);
        var other = Client();
        var client = Client();
        Assert.Equal((EnbUpdateEnd.Placed, false, true), (End(client).End, client.Result!.StartAnew, client.Result.ReadAgain));
        Assert.True(client.MayLogIn()); // it reads the two again, and that is all
        client.Dispose();
        Assert.Equal(("new items", "the proxy", "545"), (File.ReadAllText(Path.Combine(Launcher, "bin/cdata.dat")), File.ReadAllText(Path.Combine(Launcher, "bin/net7proxy.exe")), File.ReadAllText(Path.Combine(Launcher, "Net7-Version.txt"))));
        Assert.Equal(old, File.ReadAllBytes(Path.Combine(Launcher, "Net7-FileList.txt")));
        // One that has gone or is empty is fetched, though the number is the same.
        File.Delete(Path.Combine(Launcher, "bin/cdata.dat"));
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: false, ReadAgain: true });
        Assert.Equal("new items", File.ReadAllText(Path.Combine(Launcher, "bin/cdata.dat")));
        // One that was started before that has read the old ones too.
        Assert.Equal((EnbUpdateEnd.Nothing, true), (End(other).End, other.Result!.ReadAgain));
        Assert.Equal(2, Asked("/Net7/Files/"));
        Assert.Equal(2, Asked("/Net7/Files.txt"));

        // And so has one that stands at the login, with nothing to do, while another one brings them.
        _web.Pages["/Net7/Version.txt"] = B("547");
        files[1].Text = "newer items";
        _web.Pages["/Net7/Files.txt"] = ListOf(files);
        _web.Pages["/Net7/Files/bin/cdata.dat"] = B("newer items");
        other.Dispose();
        var waits = Client();
        _web.Pages.TryRemove("/Net7/Version.txt", out byte[]? said);
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), End(waits));
        _web.Pages["/Net7/Version.txt"] = said!;
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.True(waits.MayLogIn());
        Assert.True(waits.Result!.ReadAgain);
        waits.Dispose();

        // One he changed stays while the list says the same of it, and is written over when that has a new one.
        Put(Path.Combine(Launcher, "bin/cdata.dat"), "his own items");
        _web.Pages["/Net7/Version.txt"] = B("548");
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
        Assert.Equal("his own items", File.ReadAllText(Path.Combine(Launcher, "bin/cdata.dat")));
        files[1].Text = "the newest items";
        _web.Pages["/Net7/Version.txt"] = B("549");
        _web.Pages["/Net7/Files.txt"] = ListOf(files);
        _web.Pages["/Net7/Files/bin/cdata.dat"] = B("the newest items");
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.Equal("the newest items", File.ReadAllText(Path.Combine(Launcher, "bin/cdata.dat")));
    }

    // ---- who reads while files are exchanged

    /// <summary>A start reads hundreds of files, his own as well as another client's: none is exchanged before all of them have.</summary>
    [Fact]
    public void NothingIsExchangedWhileAClientReads()
    {
        Install("320", s_first);
        Serve("321", s_second);
        int placed = 0;
        _placing = _ => Interlocked.Increment(ref placed);
        EnbGameUpdate own = Client(false), other = Client(false);
        own.Start();
        Until(() => own.Doing == EnbGameUpdate.Work.Places, "it has fetched");
        Assert.False(SpinWait.SpinUntil(() => placed > 0, 200));
        own.Loaded();
        Assert.False(SpinWait.SpinUntil(() => placed > 0, 200));
        Assert.Equal("first a", Has("Data/client/ini/a.ini"));
        other.Loaded();
        Assert.Equal(EnbUpdateEnd.Placed, End(own, false).End);
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        // One that quits before its login screen is there is in nobody's way.
        var quits = Client(false);
        quits.Dispose();
        Serve("322", s_first);
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
    }

    /// <summary>One that starts in the middle of an exchange begins to read behind it, so it has the new files and need not start anew.</summary>
    [Fact]
    public void WhoStartsWhileFilesAreExchangedReadsTheNewOnes()
    {
        Install("320", s_first);
        Serve("321", s_second);
        using var gate = new ManualResetEventSlim();
        using var reached = new ManualResetEventSlim();
        int n = 0;
        _placing = _ =>
        {
            if (++n != 2) return;
            reached.Set();
            gate.Wait(Brake);
        };
        var one = Client();
        string read = "";
        EnbGameUpdate? two = null;
        var start = new Thread(() =>
        {
            two = Client(false);
            read = Has("Data/client/ini/a.ini") + ", " + Has("Data/client/mixfiles/one.mix");
        }) { IsBackground = true };
        try
        {
            one.Start();
            Assert.True(reached.Wait(Brake));
            start.Start();
            Assert.False(start.Join(200));
        }
        finally { gate.Set(); }
        Assert.True(start.Join(Brake));
        Assert.Equal(EnbUpdateEnd.Placed, End(one, false).End);
        Assert.Equal("second a, longer, FIRST MIX", read);
        two!.Loaded();
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), End(two));
        Assert.True(two.MayLogIn());
    }

    /// <summary>The start behind an update that was cut off reads the old files, all of them, and not what lies there.</summary>
    [Fact]
    public void WhatWasCutOffIsPutRightBeforeAnythingIsRead()
    {
        Install("320", s_first);
        Serve("321", s_second);
        CutOff(3);
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        var client = Client(false);
        foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        client.Loaded();
        _web.Pages.TryRemove("/Client/Version.txt", out _);
        Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Unreachable, Why: "The update server did not answer. Nothing was changed."), End(client));
        Assert.True(client.MayLogIn());
    }

    /// <summary>One that had to read half an update, for it could not be put right, never plays with what it read.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoHasReadHalfAnUpdateStartsAnew(bool atTheLogin)
    {
        Install("320", s_first);
        Serve("321", s_second);
        CutOff(3);
        _patience = TimeSpan.Zero;
        EnbGameUpdate client;
        EnbUpdateResult result;
        using (new FileStream(Directory.GetFiles(_root, "one.mix.enbnext-old*", SearchOption.AllDirectories).Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            client = Client();
            if (atTheLogin)
            {
                result = End(client);
                Assert.Equal((EnbUpdateEnd.Held, true, false), (result.End, client.IsBroken, result.StartAnew));
                Assert.False(client.MayLogIn());
            }
        }

        if (atTheLogin) Until(() => !client.MayLogIn() && client.Result!.StartAnew, "it is put right, and he is not let in");
        else Assert.True(End(client).StartAnew);
        Assert.False(client.MayLogIn());
        Assert.False(client.IsBroken);
        foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        client.Dispose();
        _patience = Brake;
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (Once().End, Version));
    }

    /// <summary>A scanner takes files that were fetched from beside their places: what was not reached yet is the player's old file, and stays.</summary>
    [Fact]
    public void AnOldFileWhoseNewOneIsGoneStays()
    {
        (string, string)[] now = [("Data/client/ini/a.ini", "second a, longer"), ("Data/client/mixfiles/one.mix", "FIRST MIX"), ("release/readme.txt", "second text"), ("news/old.htm", "news")];
        Install("320", s_first);
        Serve("321", now);
        int n = 0;
        _placing = _ =>
        {
            if (++n != 1) return;
            foreach (string path in new[] { "Data/client/mixfiles/one.mix", "release/readme.txt" }) File.Delete(Path.Combine(Game, path) + EnbGameUpdate.Fetched);
        };
        var client = Client();
        var result = End(client);
        Assert.Equal((EnbUpdateEnd.Failed, false), (result.End, string.IsNullOrEmpty(result.Why)));
        foreach (var (path, text) in s_first) Assert.Equal(text, Has(path));
        Assert.Equal("320", Version);
        Assert.True(client.MayLogIn());
        client.Dispose();
        _placing = null;
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        foreach (var (path, text) in now) Assert.Equal(text, Has(path));
    }

    /// <summary>A file that something takes away each time it is there does not make the client start anew for ever.</summary>
    [Fact]
    public void AFileThatIsGoneAgainAndAgainKeepsNobodyOut()
    {
        Install("320", s_first);
        Serve("320", s_first);
        Once();
        string file = Path.Combine(Game, "Data/client/ini/a.ini");
        File.Delete(file);
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true });
        File.Delete(file);
        File.Delete(Path.Combine(Game, "release/readme.txt"));
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true }); // another one is fetched all the same
        Assert.Equal(("nothing", "first text"), (Has("Data/client/ini/a.ini"), Has("release/readme.txt")));
        // Two that go by turns.
        File.Delete(Path.Combine(Game, "release/readme.txt"));
        Assert.Equal((EnbUpdateEnd.Nothing, "nothing", "nothing"), (Once().End, Has("Data/client/ini/a.ini"), Has("release/readme.txt")));
        // Not for ever: he may have told that program meanwhile.
        _now += EnbGameUpdate.GoneAgain;
        Once();
        Assert.Equal(("first a", "first text"), (Has("Data/client/ini/a.ini"), Has("release/readme.txt")));
        // And a new version brings it at once.
        File.Delete(file);
        Serve("321", s_second);
        Assert.Equal((EnbUpdateEnd.Placed, "second a, longer"), (Once().End, Has("Data/client/ini/a.ini")));
    }

    /// <summary>A damaged disk: nobody can say what was there before, so nobody plays with it until the server's list has said what is right, and nothing falls over.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("\0\0\0\0")]
    [InlineData("{\"Own\":\"1\"}")]
    public void AJournalThatCannotBeReadLetsNobodyIn(string text)
    {
        Install("320", s_first);
        Put(Path.Combine(Own, "placing.txt"), text);
        var waits = System.Diagnostics.Stopwatch.StartNew();
        var client = Client();
        Assert.True(waits.Elapsed < TimeSpan.FromSeconds(20), waits.Elapsed.ToString()); // not as long as for another client
        Assert.True(End(client) is { End: EnbUpdateEnd.Failed, StartAnew: false, Fault: EnbUpdateFault.Line });
        for (int i = 0; i < 20; i++)
        {
            Assert.False(client.MayLogIn());
            Thread.Sleep(5);
        }

        File.Delete(Path.Combine(Own, "placing.txt"));
        Until(() => client.MayLogIn() || client.Result is { StartAnew: true }, "it is gone");
        Assert.True(client.Result!.StartAnew);
    }

    /// <summary>What is noted of an update that was cut off cannot be read, before (placing) or behind (placed) the moment from which the new files count: some files are old and some new. The server's list puts it right, and then everybody plays.</summary>
    [Theory]
    [InlineData("placing.txt", true)]
    [InlineData("placing.txt", false)]
    [InlineData("placed.txt", true)]
    [InlineData("placed.txt", false)]
    public void TheListPutsRightWhatNobodyCanRead(string journal, bool mixed)
    {
        Install(mixed ? "320" : "321", mixed ? s_first : s_second);
        var before = Client(); // stands at its login since all was whole
        before.AsksTheServer = false;
        Serve("321", s_second);
        if (!mixed) File.WriteAllBytes(Path.Combine(Launcher, "Client-FileList.txt"), ListOf(s_first)); // the version is right, the list is not
        if (mixed)
        {
            Put(Path.Combine(Game, "Data/client/ini/a.ini"), "second a, longer");
            File.Delete(Path.Combine(Game, "Data/client/mixfiles/one.mix")); // taken away, and the new one not there yet
            File.WriteAllBytes(Path.Combine(Launcher, "Client-FileList.txt"), ListOf(s_second)); // the list says that all is new
            Put(Path.Combine(Game, "news/old.htm"), "NEWS"); // as long as the one of the list
        }

        Put(Path.Combine(Own, journal), "[{");
        var stands = Client();
        Assert.False(stands.Play());
        var off = Client();
        off.AsksTheServer = false;
        Assert.Equal((EnbUpdateEnd.Failed, EnbUpdateFault.Other), (End(off).End, off.Result!.Fault));
        off.Dispose();
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true });
        foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
        Assert.Equal("321", Version);
        Assert.Equal(ListOf(s_second), File.ReadAllBytes(Path.Combine(Launcher, "Client-FileList.txt")));
        Assert.False(File.Exists(Path.Combine(Own, "placing.txt")) || File.Exists(Path.Combine(Own, "placed.txt")));
        Assert.True(End(before).StartAnew);
        before.Dispose();
        Assert.Equal("[{", File.ReadAllText(Path.Combine(Own, journal + ".damaged")));
        // It has read what was there before. (The look that Play began may still run.)
        Until(() =>
        {
            if (stands.Result is { StartAnew: true }) return true;
            stands.Start();
            return false;
        }, "the other client");
        stands.Dispose();
        var next = Client();
        Assert.Equal(EnbUpdateEnd.Nothing, End(next).End);
        Assert.True(next.MayLogIn());
    }

    /// <summary>A repair that fails halfway leaves the files mixed, and the sign of it: nobody plays, at the next start neither, until one has succeeded.</summary>
    [Theory]
    [InlineData("placing.txt")]
    [InlineData("placed.txt")]
    public void ARepairThatFailsLetsNobodyIn(string journal)
    {
        Install("320", s_first);
        Serve("321", s_second);
        Put(Path.Combine(Game, "Data/client/ini/a.ini"), "second a, longer");
        Put(Path.Combine(Own, journal), "[{");
        int placed = 0;
        _placing = _ =>
        {
            if (++placed == 2) throw new IOException("held");
        };
        var client = Client();
        Assert.Equal(EnbUpdateEnd.Failed, End(client).End);
        Assert.False(client.MayLogIn() || client.Play());
        client.End(Brake);
        client.Dispose();
        _placing = null;
        var next = Client();
        next.AsksTheServer = false;
        Assert.Equal(EnbUpdateEnd.Failed, End(next).End);
        Assert.False(next.MayLogIn() || next.Play());
        next.End(Brake);
        next.Dispose();
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true });
        foreach (var (path, text) in s_second) Assert.Equal(text, Has(path));
        Assert.True(End(Client()).LetsIn);
    }

    /// <summary>All files of the game are the new ones already, and only one is missing that no client reads. Who stood at the login since before has read the old ones all the same.</summary>
    [Fact]
    public void WhoReadBeforeAnUnknownExchangeStartsAnew()
    {
        Install("320", s_first);
        var before = Client();
        before.AsksTheServer = false;
        Install("321", s_second);
        File.Delete(Path.Combine(Game, "news/old.htm"));
        Serve("321", s_second);
        Put(Path.Combine(Own, "placed.txt"), "[{");
        Assert.True(Once() is { End: EnbUpdateEnd.Placed, StartAnew: true });
        Assert.Equal("news", Has("news/old.htm"));
        Assert.True(End(before).StartAnew);
    }

    /// <summary>The disk of Next's own folder gets full while files are exchanged: what has to be written behind that has its room already, and gives it back.</summary>
    [Fact]
    public void TheNotesBehindAnExchangeHaveTheirRoom()
    {
        Install("320", s_first);
        Serve("321", s_second);
        string room = Path.Combine(Own, "room.tmp");
        List<long> sizes = [];
        _placing = _ => sizes.Add(File.Exists(room) ? new FileInfo(room).Length : 0);
        Assert.Equal(EnbUpdateEnd.Placed, Once().End);
        Assert.True(sizes.Count > 3 && sizes.TrueForAll(static k => k >= 1 << 20), string.Join(' ', sizes));
        Assert.False(File.Exists(room));
        // Without that room nothing is begun, and he plays with what he has.
        Serve("322", s_first);
        _placing = null;
        Directory.CreateDirectory(room);
        var client = Client();
        Assert.Equal(EnbUpdateEnd.Failed, End(client).End);
        Assert.True(client.MayLogIn());
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        client.Dispose();
        Directory.Delete(room);
        // One that was cut off leaves none behind.
        _placing = file => { if (file.EndsWith("placed.txt", StringComparison.Ordinal)) throw new IOException("held"); };
        Assert.Equal(EnbUpdateEnd.Failed, Once().End);
        Assert.False(File.Exists(room));
    }

    /// <summary>A group that is started together while nobody plays: one updates, the others wait and start anew; then all of them play, and who comes to them skips. The way back to the server asks nobody.</summary>
    [Fact]
    public void AGroupThatIsStartedTogether()
    {
        Install("320", s_first);
        Serve("321", s_second);
        var group = Enumerable.Range(0, 6).Select(_ => Client(false)).ToArray();
        foreach (var client in group) client.Start();
        foreach (var client in group) client.Loaded();
        foreach (var client in group) Assert.Equal((EnbUpdateEnd.Placed, true, false), (End(client, false).End, client.Result!.StartAnew, client.MayLogIn()));
        Assert.Equal(3, Asked("/Client/Files/"));
        Assert.Equal(1, Asked("/Client/Files.txt"));
        foreach (var client in group) client.Dispose();

        _web.Asked.Clear();
        group = [.. Enumerable.Range(0, 6).Select(_ => Client(false))];
        foreach (var client in group) client.Start();
        foreach (var client in group) client.Loaded();
        foreach (var client in group) Assert.Equal(new EnbUpdateResult(EnbUpdateEnd.Nothing), End(client, false));
        foreach (var client in group) Assert.True(client.MayLogIn());
        Assert.Equal(0, Asked("Files"));

        Serve("322", s_first);
        _web.Asked.Clear();
        Assert.Equal(EnbUpdateEnd.Skipped, Once().End);
        foreach (var client in group) Assert.True(client.Play() && client.MayLogIn());
        Assert.Empty(_web.Asked);
        Assert.Equal("second a, longer", Has("Data/client/ini/a.ini"));
        foreach (var client in group.Skip(1)) client.Dispose();
        Assert.Equal(EnbUpdateEnd.Skipped, Once().End); // one of them still plays
        group[0].Dispose();
        Assert.Equal((EnbUpdateEnd.Placed, "322"), (Once().End, Version));
    }

    [Fact]
    public void TheEndOfTheClientWaitsForNoServer()
    {
        Install("320", s_first);
        Serve("321", s_second);
        _web.Broken["/Client/Files/Data/client/ini/a.ini"] = (4, true, 99);
        var client = Client();
        client.Start();
        Until(() => client.Doing == EnbGameUpdate.Work.Fetches && client.Bytes.Done >= 4, "it fetches");
        client.End(Brake);
        Assert.Equal(EnbUpdateEnd.Stopped, client.Result!.End);
        Assert.False(client.MayLogIn());
        client.Dispose();
        _web.Broken.Clear();
        Assert.Equal((EnbUpdateEnd.Placed, "321"), (Once().End, Version));
    }

    /// <summary>Only what stands there: nobody is asked.</summary>
    [Fact]
    public void TheServerIsTheLaunchersAndIsAskedWithACertificateFirst() => Assert.Equal(["https://patch.net-7.org/", "http://patch.net-7.org/"], EnbUpdateServer.Addresses.Select(static a => a.AbsoluteUri));

    [Theory]
    [InlineData("./Data/a.ini", "Data/a.ini")]
    [InlineData("news/a b (c).htm", "news/a b (c).htm")]
    [InlineData("Data/comet.ini", "Data/comet.ini")]
    [InlineData("./../a", null)]
    [InlineData("./Data/../../a", null)]
    [InlineData("./Data/.. /a", null)]
    [InlineData("./Data/./a", null)]
    [InlineData("C:/a", null)]
    [InlineData("/a", null)]
    [InlineData("//server/share/a", null)]
    [InlineData("./Data\\..\\..\\a", null)]
    [InlineData("./Data/a.", null)]
    [InlineData("./Data/a.ini:hidden", null)]
    [InlineData("./Data//a", null)]
    [InlineData("./nul.txt", null)]
    [InlineData("./Data/COM1", null)]
    [InlineData("", null)]
    public void NoPathLeadsOutOfTheFolder(string path, string? plain) => Assert.Equal(plain, EnbUpdateFile.Plain(path));

    [InstalledRetailFact(windowsOnly: true)]
    public void BehindALinkNothingIsWrittenAndNobodyIsKeptOut()
    {
        Install("320", s_first);
        string elsewhere = Path.Combine(_root, "elsewhere");
        Directory.Move(Path.Combine(Game, "Data"), elsewhere);
        using (var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", ["/c", "mklink", "/J", Path.Combine(Game, "Data"), elsewhere]) { CreateNoWindow = true, RedirectStandardOutput = true })!) made.WaitForExit();
        Assert.Equal("first a", Has("Data/client/ini/a.ini"));
        Serve("321", s_second);
        var client = Client();
        Assert.Equal((EnbUpdateEnd.Held, "320", "first a"), (End(client).End, Version, Has("Data/client/ini/a.ini")));
        Assert.True(client.MayLogIn());
        // Nothing new there: nothing is said.
        client.Dispose();
        Serve("320", s_first);
        Assert.Equal(EnbUpdateEnd.Nothing, Once().End);
    }

    [Fact]
    public void AFrameThatAsksMakesNothing()
    {
        Install("320", s_first);
        Serve("320", s_first);
        var client = Client();
        End(client);
        Assert.True(client.MayLogIn());
        long sum = 0;
        EnbAllocations.None(300, () => sum += client.MayLogIn() && client.Result!.End == EnbUpdateEnd.Nothing && client.Doing != EnbGameUpdate.Work.Places ? client.Files.Of + client.Bytes.Of : 1);
        Assert.Equal(0, sum);
    }

    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    /// <summary>Every piece that src reads from client.exe is in the one list (each has its hash there), the list has none that nobody reads, and the installed client.exe has them all.</summary>
    [InstalledRetailFact]
    public void TheListOfThePiecesHasEveryPiece()
    {
        string src = Path.Combine(Root(), "src");
        var hash = new System.Text.RegularExpressions.Regex("\"([0-9a-f]{64})\"");
        var listed = EnbClientPieces.All.ToArray().Select(p => p.Sha256).ToHashSet();
        var readers = new List<string>();
        var read = new HashSet<string>();
        foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(file);
            if (name is "EnbClientPieces.cs" or "EnbClientImage.cs" || file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
            string text = File.ReadAllText(file);
            if (!text.Contains("EnbClientImage.Read(")) continue;
            readers.Add(name);
            foreach (System.Text.RegularExpressions.Match m in hash.Matches(text))
            {
                read.Add(m.Groups[1].Value);
                Assert.True(listed.Contains(m.Groups[1].Value), $"{name} reads a piece that EnbClientPieces does not have: {m.Groups[1].Value}");
            }
        }
        Assert.Empty(EnbClientPieces.All.ToArray().Where(p => !read.Contains(p.Sha256)).Select(static p => p.What));
        Assert.True(readers.Count >= 8, string.Join(' ', readers));
        Assert.Null(EnbClientPieces.Missing(EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
        string other = Path.Combine(_root, "client.exe");
        Directory.CreateDirectory(_root);
        byte[] bytes = File.ReadAllBytes(EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath);
        Assert.Equal(EnbClientPieces.TracedSha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        int at = bytes.AsSpan().IndexOf(EnbClientImage.Read(EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath, 0x00B9D668, 5, EnbClientPieces.All.ToArray().Single(p => p.Va == 0x00B9D668).Sha256, ""));
        Assert.True(at > 0);
        bytes[at] ^= 1;
        File.WriteAllBytes(other, bytes);
        Assert.NotNull(EnbClientPieces.Missing(other));
    }
}
