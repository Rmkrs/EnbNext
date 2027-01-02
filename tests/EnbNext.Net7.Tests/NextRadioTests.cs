using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The radio of the music player: a station is received from a small server on this PC. Nothing is asked outside, and nothing is heard.</summary>
public sealed class NextRadioTests : IDisposable
{
    private static readonly byte[] s_song = Song();
    private readonly List<IDisposable> _all = [];

    public void Dispose()
    {
        foreach (var one in _all) one.Dispose();
    }

    private static byte[] Song()
    {
        string? at = AppContext.BaseDirectory;
        while (at is not null && !Directory.Exists(Path.Combine(at, "src", "EnbNext.App"))) at = Path.GetDirectoryName(at);
        byte[] whole = File.ReadAllBytes(Directory.GetFiles(Path.Combine(at!, "src", "EnbNext.App", "Assets", "Audio", "CharacterCreation"), "*.mp3").Order().First());
        return whole.Length > 400_000 ? whole[..400_000] : whole;
    }

    /// <summary>Answers each question by its path, and closes the line when the answer is over.</summary>
    private sealed class Server : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly ConcurrentBag<TcpClient> _clients = [];
        private volatile bool _over;
        public readonly ConcurrentQueue<string> Asked = new();
        public readonly Dictionary<string, Action<Stream>> Pages = [];

        public Server(string place = "127.0.0.1")
        {
            _listener = new(IPAddress.Parse(place), 0);
            _listener.Start();
            _ = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        var client = await _listener.AcceptTcpClientAsync();
                        _clients.Add(client);
                        new Thread(() => Answer(client)) { IsBackground = true }.Start();
                    }
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
            });
            Address = $"http://{place}:{((IPEndPoint)_listener.LocalEndpoint).Port}";
        }

        public string Address { get; }

        private void Answer(TcpClient client)
        {
            try
            {
                using (client)
                {
                    var line = client.GetStream();
                    using var words = new StreamReader(line, Encoding.ASCII, leaveOpen: true);
                    string first = words.ReadLine() ?? "";
                    while (words.ReadLine() is { Length: > 0 }) { }
                    string path = first.Split(' ') is { Length: > 1 } w ? w[1] : "";
                    Asked.Enqueue(path);
                    if (Pages.TryGetValue(path, out var page)) page(line);
                    else Say(line, "404 Not Found", "text/html", "nothing");
                }
            }
            catch (Exception) { } // whoever asked has gone
        }

        public static void Head(Stream to, string status, string type, params string[] more) => to.Write(Encoding.ASCII.GetBytes($"HTTP/1.0 {status}\r\nContent-Type: {type}\r\n{string.Concat(more.Select(static m => m + "\r\n"))}\r\n"));

        public static void Say(Stream to, string status, string type, string text, params string[] more)
        {
            Head(to, status, type, more);
            to.Write(Encoding.UTF8.GetBytes(text));
        }

        /// <summary>The song, so often, with a title between its bytes now and then.</summary>
        public void Station(string path, int times = int.MaxValue, string? title = null, int every = 8000) => Pages[path] = to =>
        {
            if (title is null) Head(to, "200 OK", "audio/mpeg");
            else Head(to, "200 OK", "audio/mpeg", "icy-name: one", "icy-metaint: " + every);
            byte[] words = new byte[1 + (title is null ? 0 : (title.Length + 15 + 15) / 16 * 16)];
            words[0] = (byte)(words.Length / 16);
            if (title is not null) Encoding.Latin1.GetBytes("StreamTitle='" + title + "';").CopyTo(words, 1);
            long sent = 0;
            for (int i = 0; i < times && !_over; i++)
                for (int at = 0; at < s_song.Length && !_over;)
                {
                    int count = title is null ? Math.Min(4096, s_song.Length - at) : (int)Math.Min(s_song.Length - at, every - sent % every);
                    to.Write(s_song, at, count);
                    (at, sent) = (at + count, sent + count);
                    if (title is not null && sent % every == 0) to.Write(words);
                }
        };

        public void Dispose()
        {
            _over = true;
            _listener.Stop();
            foreach (var client in _clients) client.Dispose();
        }
    }

    private Server Serve(string place = "127.0.0.1")
    {
        var server = new Server(place);
        _all.Add(server);
        return server;
    }

    private NextRadio Receive(Func<int, int>? wait = null)
    {
        var radio = new NextRadio(TimeSpan.FromSeconds(5), wait);
        _all.Add(radio);
        return radio;
    }

    private static EnbRadioNow Until(NextRadio radio, Func<EnbRadioNow, bool> what)
    {
        for (long end = Environment.TickCount64 + 20_000; Environment.TickCount64 < end; Thread.Sleep(5)) if (radio.Now is var now && what(now)) return now;
        throw new TimeoutException("It is " + radio.Now);
    }

    private static EnbRadioNow Plays(NextRadio radio) => Until(radio, static n => n.State == EnbRadioState.Playing);

    // So much of it as the mixing thread would take; how much of that is no silence.
    private static int Hear(NextRadio radio, EnbRadioNow now, int frames)
    {
        var file = new EnbRadioFile(radio.Sound, now.Generation, now.Rate);
        var bytes = new byte[4096];
        file.Seek(44, 0);
        int loud = 0;
        for (long end = Environment.TickCount64 + 20_000; frames > 0 && Environment.TickCount64 < end;)
        {
            if (radio.Sound.Waiting < 1024)
            {
                Thread.Sleep(1);
                continue;
            }

            file.Read(bytes);
            if (!radio.Sound.IsRunning)
            {
                Thread.Sleep(1);
                continue;
            }

            frames -= 1024;
            foreach (byte b in bytes) if (b != 0) loud++;
        }

        Assert.True(frames <= 0, "nothing came");
        return loud;
    }

    [Fact]
    public void AStationPlaysWithTheNameOfItsSong()
    {
        var server = Serve();
        server.Station("/live", title: "Ein K\u00fcnstler - Ein Lied");
        var radio = Receive();
        Assert.Equal(EnbRadioNow.Off, radio.Now);
        radio.Tune(server.Address + "/live");
        var now = Until(radio, static n => n is { State: EnbRadioState.Playing, Title: not null });
        Assert.Equal("Ein K\u00fcnstler - Ein Lied", now.Title);
        Assert.InRange(now.Rate, 8000, 48000);
        Assert.True(Hear(radio, now, now.Rate * 20) > now.Rate * 20);
        // It waits for whoever listens, in memory that does not grow.
        for (int i = 0; i < 200 && radio.Sound.Room > 2304; i++) Thread.Sleep(10);
        Assert.InRange(radio.Sound.Room, 0, 2304);
        radio.Tune(null);
        Assert.Equal(EnbRadioNow.Off, radio.Now);
    }

    [Fact]
    public void ListsAndRedirectsLeadToIt()
    {
        var server = Serve();
        server.Station("/live");
        server.Pages["/a.m3u"] = to => Server.Say(to, "200 OK", "audio/x-mpegurl", "#EXTM3U\n#EXTINF:-1,One\n" + server.Address + "/live\n");
        server.Pages["/b.pls"] = to => Server.Say(to, "200 OK", "text/plain", "[playlist]\r\nNumberOfEntries=1\r\nFile1=" + server.Address + "/live\r\nTitle1=One\r\n");
        server.Pages["/moved"] = to => Server.Say(to, "302 Found", "text/html", "", "Location: /a.m3u");
        server.Pages["/chunks"] = to =>
        {
            Server.Head(to, "200 OK", "audio/mpeg", "Transfer-Encoding: chunked");
            for (int i = 0; i < 40; i++)
                for (int at = 0; at < s_song.Length; at += 3001)
                {
                    int count = Math.Min(3001, s_song.Length - at);
                    to.Write(Encoding.ASCII.GetBytes(count.ToString("x") + "\r\n"));
                    to.Write(s_song, at, count);
                    to.Write("\r\n"u8);
                }
        };
        var radio = Receive();
        foreach (string path in (string[])["/a.m3u", "/b.pls", "/moved", "/chunks"])
        {
            radio.Tune(server.Address + path);
            Assert.True(Hear(radio, Plays(radio), 20_000) > 0, path);
        }
    }

    [Fact]
    public void WhatCannotBePlayedIsSaidOnceAndNotTriedAgain()
    {
        var server = Serve();
        server.Pages["/aac"] = static to => Server.Say(to, "200 OK", "audio/aacp", "x");
        server.Pages["/ogg"] = static to => Server.Say(to, "200 OK", "application/ogg", "x");
        server.Pages["/flac"] = static to => Server.Say(to, "200 OK", "audio/flac", "x");
        server.Pages["/hls"] = static to => Server.Say(to, "200 OK", "application/x-mpegURL", "#EXTM3U\n#EXT-X-TARGETDURATION:6\nhttp://127.0.0.1/a.ts\n");
        server.Pages["/page"] = static to => Server.Say(to, "200 OK", "text/html; charset=utf-8", "<html>");
        server.Pages["/short"] = static to => Server.Say(to, "200 OK", "application/json", "{\"error\":\"nobody of that name\"}");
        server.Pages["/round"] = static to => Server.Say(to, "302 Found", "text/html", "", "Location: /round");
        server.Pages["/file"] = static to => Server.Say(to, "302 Found", "text/html", "", "Location: file:///C:/Windows/win.ini");
        server.Pages["/noise"] = static to =>
        {
            Server.Head(to, "200 OK", "audio/mpeg");
            var noise = new byte[400_000];
            new Random(1).NextBytes(noise);
            for (int i = 0; i < noise.Length; i++) if (noise[i] == 0xFF) noise[i] = 0;
            to.Write(noise);
        };
        var radio = Receive();
        string Said(string address)
        {
            radio.Tune(null);
            radio.Tune(address);
            return Until(radio, static n => n.State is EnbRadioState.Refused or EnbRadioState.Waiting) is { State: EnbRadioState.Refused } now ? now.Problem! : "it waits";
        }

        Assert.Equal("This station sends AAC. Next can only play MP3 stations. Many stations have an MP3 address too.", Said(server.Address + "/aac"));
        Assert.Contains(" Ogg.", Said(server.Address + "/ogg"));
        Assert.Contains(" FLAC.", Said(server.Address + "/flac"));
        Assert.Contains(" HLS.", Said(server.Address + "/hls"));
        foreach (string path in (string[])["/page", "/short", "/round", "/file", "/noise", "/nowhere"]) Assert.Equal("This address is not a radio station.", Said(server.Address + path));
        Assert.Equal(EnbRadioStation.NotHttp, Said("ftp://127.0.0.1/live"));
        Assert.Equal(EnbRadioStation.WithName, Said(server.Address.Replace("://", "://me:word@") + "/live"));
        int asked = server.Asked.Count;
        Thread.Sleep(150);
        Assert.Equal(asked, server.Asked.Count);
    }

    // Frames of silence, 128 kbit and two channels, at 44100 or 48000.
    private static byte[] Silence(int rate, int frames)
    {
        int length = 144 * 128000 / rate;
        var all = new byte[length * frames];
        for (int i = 0; i < frames; i++) (all[i * length], all[i * length + 1], all[i * length + 2]) = (0xFF, 0xFB, (byte)(rate == 48000 ? 0x94 : 0x90));
        return all;
    }

    /// <summary>Who comes to a station comes into the middle of a frame, and what looks like a head there is none.</summary>
    [Fact]
    public void ItBeginsAnywhere()
    {
        var server = Serve();
        server.Station("/whole");
        var radio = Receive();
        radio.Tune(server.Address + "/whole");
        int rate = Plays(radio).Rate;
        var wrong = new List<string>();
        for (int i = 1; i <= 400; i++)
        {
            int from = i * 211 % (s_song.Length / 2);
            server.Pages["/from"] = to =>
            {
                Server.Head(to, "200 OK", "audio/mpeg");
                // Every tenth time something that looks like a head of 48000 stands before it.
                if (i % 10 == 0) to.Write([1, 2, 3, 0xFF, 0xFB, 0x94, 0, 4, 5]);
                to.Write(s_song, from, Math.Min(60_000, s_song.Length - from));
            };
            radio.Tune(null);
            radio.Tune(server.Address + "/from");
            if (Until(radio, static n => n.State != EnbRadioState.Connecting) is var now && now.State == EnbRadioState.Playing && now.Rate != rate) wrong.Add($"{from}: {now.Rate}");
        }

        Assert.Empty(wrong);
    }

    /// <summary>A station goes over to another rate: its sound begins anew with that.</summary>
    [Fact]
    public void AnotherRateIsFollowed()
    {
        var server = Serve();
        using var over = new ManualResetEventSlim();
        server.Pages["/live"] = to =>
        {
            Server.Head(to, "200 OK", "audio/mpeg");
            to.Write(Silence(44100, 100));
            to.Write(Silence(48000, 100));
            over.Wait(20_000);
        };
        var radio = Receive();
        radio.Tune(server.Address + "/live");
        var now = Until(radio, static n => n is { State: EnbRadioState.Playing, Rate: 48000 });
        Assert.Equal(2, now.Generation);
        over.Set();
    }

    /// <summary>A tag before the sound, as long as one with a picture is.</summary>
    [Fact]
    public void ALongTagIsPassedOver()
    {
        var server = Serve();
        server.Pages["/live"] = to =>
        {
            Server.Head(to, "200 OK", "audio/mpeg");
            var tag = new byte[10 + 100_000];
            new Random(5).NextBytes(tag);
            "ID3"u8.CopyTo(tag);
            (tag[3], tag[4], tag[5], tag[6], tag[7], tag[8], tag[9]) = (3, 0, 0, 0, 100_000 >> 14, 100_000 >> 7 & 0x7F, 100_000 & 0x7F);
            to.Write(tag);
            to.Write(s_song);
        };
        var radio = Receive();
        radio.Tune(server.Address + "/live");
        Assert.True(Hear(radio, Plays(radio), 20_000) > 0);
    }

    /// <summary>One that has played for a while is asked again soon each time, also when its line breaks, or when its server says for a moment that it is not there.</summary>
    [Fact]
    public void AfterGoodPlayTheWaitingBeginsAnew()
    {
        var server = Serve();
        int lives = 0;
        server.Pages["/live"] = to =>
        {
            if (++lives % 3 == 0)
            {
                Server.Say(to, "404 Not Found", "text/html", "nothing");
                return;
            }

            Server.Head(to, "200 OK", "audio/mpeg");
            to.Write(Silence(44100, 50));
            Thread.Sleep(60);
            ((NetworkStream)to).Socket.LingerState = new(true, 0);
            to.Dispose();
        };
        var waits = new List<int>();
        var radio = Receive(it =>
        {
            lock (waits) waits.Add(it);
            return 5;
        });
        radio.Steady = 20;
        radio.Tune(server.Address + "/live");
        Until(radio, _ => lives >= 9);
        lock (waits) Assert.Equal([2000, 2000, 5000, 2000, 2000, 5000], waits.Take(6));
    }

    [Fact]
    public void TheNextPlaceOfANameIsAsked()
    {
        var server = Serve();
        server.Station("/live");
        var radio = Receive();
        radio.Resolve = static (name, _) => Task.FromResult<IPAddress[]>(name == "radio.test" ? [IPAddress.Parse("127.0.0.3"), IPAddress.Loopback] : []);
        radio.Tune(server.Address.Replace("127.0.0.1", "radio.test") + "/live");
        Plays(radio);
    }

    /// <summary>A station may not send the client to an address at the player's home: only he names one. 127.0.0.2 is that home here.</summary>
    [Fact]
    public void AStationDoesNotLeadIntoTheOwnNetwork()
    {
        Server outside = Serve(), home = Serve("127.0.0.2");
        home.Station("/live");
        outside.Pages["/moved"] = to => Server.Say(to, "302 Found", "text/html", "", "Location: " + home.Address + "/live");
        outside.Pages["/list.m3u"] = to => Server.Say(to, "200 OK", "audio/x-mpegurl", home.Address + "/live\n");
        var radio = Receive();
        radio.IsOwn = static a => a.Equals(IPAddress.Parse("127.0.0.2"));
        foreach (string path in (string[])["/moved", "/list.m3u"])
        {
            radio.Tune(outside.Address + path);
            Assert.Equal(NextRadio.OwnNetwork, Until(radio, static n => n.State == EnbRadioState.Refused).Problem);
        }

        Assert.Empty(home.Asked);
        radio.Tune(home.Address + "/live");
        Plays(radio);
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.169.254", true)]
    [InlineData("100.64.0.1", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("224.0.0.1", true)]
    [InlineData("93.184.216.34", false)]
    [InlineData("::1", true)]
    [InlineData("::", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("::ffff:192.168.1.1", true)]
    [InlineData("2606:2800:220:1::1", false)]
    public void TheOwnNetworkIsKnown(string address, bool own) => Assert.Equal(own, NextRadio.IsOwnNetwork(IPAddress.Parse(address)));

    /// <summary>One that stops, and one that is not there: tried again later and later; when it comes back its sound goes on.</summary>
    [Fact]
    public void AStationThatStopsIsTriedAgain()
    {
        var server = Serve();
        int lives = 0;
        server.Station("/twice", 1);
        var song = server.Pages["/twice"];
        server.Station("/always");
        var always = server.Pages["/always"];
        server.Pages["/live"] = to =>
        {
            int life = ++lives;
            if (life == 1) song(to);
            else if (life < 9) Server.Say(to, "503 Busy", "text/plain", "busy");
            else always(to);
        };
        var waits = new List<int>();
        var waiting = new HashSet<string>();
        NextRadio? radio = null;
        radio = Receive(it =>
        {
            lock (waits)
            {
                waits.Add(it);
                waiting.Add(radio!.Now.Problem + radio.Now.Again);
            }

            return 20;
        });
        radio.Tune(server.Address + "/live");
        var first = Plays(radio);
        Hear(radio, first, 2048);
        for (long end = Environment.TickCount64 + 20_000; lives < 9 && Environment.TickCount64 < end;)
        {
            // Whoever mixes goes on.
            if (radio.Sound.Waiting > 0) radio.Sound.Take(first.Generation, new byte[16384]);
            else Thread.Sleep(1);
        }

        var again = Until(radio, n => n.State == EnbRadioState.Playing && lives == 9);
        Assert.Equal(first.Generation, again.Generation);
        lock (waits) Assert.Equal([2000, 5000, 10000, 30000, 60000, 60000, 60000, 60000], waits.Take(8));
        lock (waits) Assert.Equal(["No answer.10", "No answer.30", "No answer.5", "No answer.60", "The station has stopped.2"], waiting.Order(StringComparer.Ordinal));
        // Nobody is there at all.
        var gone = Serve();
        gone.Dispose();
        radio.Tune(gone.Address + "/live");
        Assert.Equal(NextRadio.NoAnswer, Until(radio, static n => n.State == EnbRadioState.Waiting).Problem);
    }

    /// <summary>Another station, or none, while one is asked that does not answer: at once.</summary>
    [Fact]
    public void AnotherOneIsChosenWhileOneIsAwaited()
    {
        var server = Serve();
        using var never = new ManualResetEventSlim();
        server.Pages["/silent"] = _ => never.Wait(10_000);
        server.Station("/live");
        var radio = Receive();
        radio.Tune(server.Address + "/silent");
        for (int i = 0; i < 1000 && server.Asked.IsEmpty; i++) Thread.Sleep(5);
        Assert.Equal(EnbRadioState.Connecting, radio.Now.State);
        var time = System.Diagnostics.Stopwatch.StartNew();
        radio.Tune(server.Address + "/live");
        Plays(radio);
        Assert.InRange(time.ElapsedMilliseconds, 0, 3000);
        radio.Tune(server.Address + "/silent");
        time.Restart();
        radio.Dispose();
        Assert.InRange(time.ElapsedMilliseconds, 0, 1500);
        never.Set();
    }

    [Fact]
    public void ATitleIsOnlyLetters()
    {
        Assert.Equal("K\u00fc - \u00e9", NextRadio.Clean("K\u00fc - \u00e9"u8));
        Assert.Equal("K\u00fc", NextRadio.Clean(new byte[] { (byte)'K', 0xFC }));
        Assert.Equal("ab", NextRadio.Clean("a\n\u0007b\0 "u8));
        Assert.Equal(120, NextRadio.Clean(Encoding.ASCII.GetBytes(new string('x', 4000))).Length);
    }

    /// <summary>The ring: in order over its end, silence where nothing is and until enough is there again, nothing for an earlier generation, and no garbage where it is mixed.</summary>
    [Fact]
    public void TheRingKeepsTheOrder()
    {
        var ring = new EnbRadioRing();
        ring.Restart(1, 1000);
        var samples = new float[2000];
        var bytes = new byte[2000];
        int put = 0, taken = 0;
        void Put()
        {
            for (int i = 0; i < 1000; i++) (samples[i * 2], samples[i * 2 + 1]) = ((put + i) % 30000 / 32768f, -((put + i) % 30000) / 32768f);
            put += ring.Put(samples, 2);
        }

        ring.Take(1, bytes);
        Assert.False(ring.IsRunning);
        Put();
        for (int round = 0; round < 1500; round++)
        {
            Put();
            for (int half = 0; half < 2; half++)
            {
                ring.Take(1, bytes);
                for (int i = 0; i < 500; i++, taken++) Assert.Equal((taken % 30000, -(taken % 30000)), (BitConverter.ToInt16(bytes, i * 4), BitConverter.ToInt16(bytes, i * 4 + 2)));
            }
        }

        Assert.Equal(1000, ring.Waiting);
        ring.Take(1, bytes);
        ring.Take(1, bytes);
        ring.Take(1, bytes);
        Assert.False(ring.IsRunning);
        Assert.Equal(-1, bytes.AsSpan().IndexOfAnyExcept((byte)0));
        for (int i = 0; i < 2000; i++) Put();
        Assert.Equal(0, ring.Room);
        ring.Restart(2, 1000);
        Put();
        ring.Take(1, bytes);
        Assert.Equal(-1, bytes.AsSpan().IndexOfAnyExcept((byte)0));
        ring.Take(2, bytes);
        Assert.NotEqual(-1, bytes.AsSpan().IndexOfAnyExcept((byte)0));
        var file = new EnbRadioFile(ring, 2, 44100);
        EnbAllocations.None(200, () => file.Read(bytes));
    }

    /// <summary>The stations stand in a file of their own that all clients share: what each has added is there, and one that somebody took away stays away.</summary>
    [Fact]
    public void AllClientsShareTheStations()
    {
        string folder = Directory.CreateTempSubdirectory("enbnext-radio-").FullName;
        try
        {
            NextRadioFile one = new(folder, static _ => { }), two = new(folder, static _ => { });
            EnbRadioStation a = new(Guid.NewGuid(), "A", "http://a/"), b = new(Guid.NewGuid(), "B", "http://b/");
            one.Keep([a]);
            two.Keep([b]);
            one.Look();
            Assert.Equal(["A", "B"], one.Now.Select(static s => s.Name).Order());
            one.Keep([b]);
            two.Look();
            Assert.Equal([b], two.Now);
            var same = two.Now;
            two.Look();
            Assert.Same(same, two.Now);
            Assert.Equal([b], new NextRadioFile(folder, static _ => { }).Now);
        }
        finally { Directory.Delete(folder, true); }
    }
}

/// <summary>The stations of a player, in memory.</summary>
internal sealed class NextRadioStations(params EnbRadioStation[] first) : IEnbRadioStations
{
    public IReadOnlyList<EnbRadioStation> Now { get; private set; } = first;
    public int Looked;
    public void Look() => Looked++;
    public void Keep(IReadOnlyList<EnbRadioStation> all) => Now = all;
}

/// <summary>A radio that receives what a test says.</summary>
internal sealed class NextRadioFake : IEnbRadioReceiver
{
    private readonly float[] _sound = new float[4410];
    public string? Address;
    public readonly List<string?> Tuned = [];
    public EnbRadioNow Now { get; set; } = EnbRadioNow.Off;
    public EnbRadioRing Sound { get; } = new();
    public bool IsGone;

    public void Tune(string? address)
    {
        if (address == Address) return;
        Tuned.Add(Address = address);
        Now = address is null ? EnbRadioNow.Off : new(EnbRadioState.Connecting);
    }

    public void Plays(int generation)
    {
        Sound.Restart(generation, 4410);
        Now = new(EnbRadioState.Playing, generation, 44100, "A song");
        Send(20);
    }

    /// <summary>So many twentieths of a second.</summary>
    public void Send(int times)
    {
        _sound.AsSpan().Fill(.25f);
        for (int i = 0; i < times; i++) Sound.Put(_sound, 2);
    }

    public void Dispose() => IsGone = true;
}
