using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>Receives a radio station for the music player: MP3 over http or https, by itself or named in a list (.m3u, .pls), with the title of what plays. One thread asks, waits, reads and decodes; what it has goes into a ring that the mixing thread empties. <para>A station that does
/// not answer or stops is asked again, each time later. A station on the internet cannot name an address of the player's own network; he can. Nothing of the addresses or of what plays goes into the log.</para></summary>
internal sealed unsafe class NextRadio : IEnbRadioReceiver
{
    /// <summary>What the player reads.</summary>
    internal const string NoStation = "This address is not a radio station.",
        NoAnswer = "No answer.", Ended = "The station has stopped.", OwnNetwork = "This station leads to an address in your own network. Next does not go there.";

    internal static string Cannot(string format) => "This station sends " + format + ". Next can only play MP3 stations. Many stations have an MP3 address too.";

    private const int MostHops = 6, MostList = 64 * 1024, MostHead = 32 * 1024, Searches = 256 * 1024;

    /// <summary>Seconds until it is tried again; the last one from then on.</summary>
    private static readonly int[] s_again = [2, 5, 10, 30, 60];

    /// <summary>How long one place of a name may take to answer, for the next one is asked behind it.</summary>
    private static readonly TimeSpan s_each = TimeSpan.FromSeconds(5);

    /// <summary>Who has played for so long (milliseconds) is asked again soon when he stops.</summary>
    internal int Steady = 30_000;

    private sealed class Refused(string why) : Exception(why);

    private readonly Lock _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly TimeSpan _answer;
    private readonly Func<int, int> _wait;
    private Thread? _thread;
    private Socket? _socket;
    private CancellationTokenSource? _asking;
    private string? _address;
    private int _turn, _generation, _heardTurn, _heardRate;
    private long _began;                         // since when it plays; 0: it does not
    private bool _over;
    private volatile EnbRadioNow _now = EnbRadioNow.Off;

    /// <param name="answer">How long it waits for an answer and between two pieces.</param> <param name="wait">Tests: the milliseconds it waits in place of these.</param>
    public NextRadio(TimeSpan? answer = null, Func<int, int>? wait = null) => (_answer, _wait) = (answer ?? TimeSpan.FromSeconds(15), wait ?? (static it => it));

    /// <summary>Tests: what counts as the player's own network.</summary>
    internal Func<IPAddress, bool> IsOwn = IsOwnNetwork;

    /// <summary>The places of a name.</summary>
    internal Func<string, CancellationToken, Task<IPAddress[]>> Resolve = Dns.GetHostAddressesAsync;

    public EnbRadioNow Now => _now;
    public EnbRadioRing Sound { get; } = new();

    public void Tune(string? address)
    {
        lock (_gate)
        {
            if (_over || address == _address) return;
            _address = address;
            _turn++;
            _asking?.Cancel(); // whoever waits for an answer goes on
            _socket?.Dispose();
            _now = address is null ? EnbRadioNow.Off : new(EnbRadioState.Connecting);
            if (address is not null && _thread is null)
            {
                _thread = new(Run) { IsBackground = true, Name = "EnbNext radio", Priority = ThreadPriority.BelowNormal };
                _thread.Start();
            }
        }

        _wake.Set();
    }

    public void Dispose()
    {
        Tune(null);
        lock (_gate) _over = true;
        _wake.Set(); // the thread ends by itself, and nobody waits for it
    }

    private bool Is(int turn) => Volatile.Read(ref _turn) == turn;

    private void Tell(int turn, EnbRadioNow now)
    {
        lock (_gate) if (_turn == turn) _now = now;
    }

    private void Run()
    {
        int turn = 0, tries = 0;
        while (true)
        {
            string? address;
            lock (_gate)
            {
                if (_over) return;
                if (_turn != turn) tries = 0;
                (turn, address, _began) = (_turn, _address, 0);
            }

            if (address is null)
            {
                _wake.WaitOne();
                continue;
            }

            string problem;
            try
            {
                if (EnbRadioStation.Refuses(address) is { } no) throw new Refused(no);
                Receive(new Uri(address), turn);
                problem = Ended;
            }
            catch (Refused fault) when (_heardTurn != turn) // one that has played comes back, whatever its server says meanwhile
            {
                Tell(turn, new(EnbRadioState.Refused, Problem: fault.Message));
                while (Is(turn) && !_over) _wake.WaitOne();
                continue;
            }
            catch (Exception) { problem = NoAnswer; } // the thread has nobody who would hear of it; the player reads that there is no answer
            finally { Close(); }

            if (!Is(turn)) continue;
            if (_began != 0 && Environment.TickCount64 - _began > Steady) tries = 0;
            int seconds = s_again[Math.Min(tries++, s_again.Length - 1)];
            Tell(turn, new(EnbRadioState.Waiting, Problem: problem, Again: seconds));
            _wake.WaitOne(_wait(seconds * 1000));
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            _socket?.Dispose();
            _socket = null;
        }
    }

    // ---- the way there

    private void Receive(Uri address, int turn)
    {
        bool typed = true;                       // by the player himself: it may be in his own network
        for (int hop = 0; hop < MostHops; hop++)
        {
            bool own = Open(address, turn, typed, out var line);
            using (line)
            {
                var head = Ask(line, address);
                if (head.Status is 301 or 302 or 303 or 307 or 308 && head.Location is { } there)
                {
                    address = Next(address, there);
                    typed &= own;                // his own server may name another place at home
                    continue;
                }

                if (head.Status is 400 or 401 or 403 or 404 or 405 or 410) throw new Refused(NoStation);
                if (head.Status != 200) throw new IOException("status");
                string type = head.Type;
                if (type.Contains("aac", StringComparison.Ordinal) || type is "audio/mp4" or "audio/x-m4a") throw new Refused(Cannot("AAC"));
                if (type.Contains("ogg", StringComparison.Ordinal) || type.Contains("opus", StringComparison.Ordinal) || type.Contains("vorbis", StringComparison.Ordinal)) throw new Refused(Cannot("Ogg"));
                if (type.Contains("flac", StringComparison.Ordinal)) throw new Refused(Cannot("FLAC"));
                if (type == "application/vnd.apple.mpegurl") throw new Refused(Cannot("HLS"));
                if (type.Contains("mpegurl", StringComparison.Ordinal) || type.Contains("scpls", StringComparison.Ordinal) || type is not ("audio/mpeg" or "audio/mp3") && IsListName(address))
                {
                    address = Next(address, FirstOf(line));
                    typed &= own;
                    continue;
                }

                if (type.StartsWith("text/", StringComparison.Ordinal) || type.StartsWith("image/", StringComparison.Ordinal)) throw new Refused(NoStation);
                Play(line, head.Every, turn);
                return;
            }
        }

        throw new Refused(NoStation);
    }

    private static Uri Next(Uri from, string to)
    {
        if (!Uri.TryCreate(from, to, out var next) || EnbRadioStation.Refuses(next.AbsoluteUri) is not null) throw new Refused(NoStation);
        return next;
    }

    private static bool IsListName(Uri address) => address.AbsolutePath.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) || address.AbsolutePath.EndsWith(".pls", StringComparison.OrdinalIgnoreCase) || address.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);

    /// <summary>This PC, or a network that nobody reaches from outside.</summary>
    internal static bool IsOwnNetwork(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast || address.Equals(IPAddress.IPv6Any)) return true;
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        Span<byte> b = stackalloc byte[4];
        address.TryWriteBytes(b, out _);
        return b[0] is 0 or 10 or 127 or >= 224 || b[0] == 100 && b[1] is >= 64 and < 128 || b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 192 && b[1] == 168;
    }

    // True: it is in the player's own network.
    private bool Open(Uri address, int turn, bool typed, out Body line)
    {
        using var limit = new CancellationTokenSource(_answer);
        lock (_gate)
        {
            if (_turn != turn) throw new IOException("another one");
            _asking = limit;
        }

        IPAddress[] places;
        try { places = Resolve(address.DnsSafeHost, limit.Token).WaitAsync(limit.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { throw new IOException("no name"); }
        finally { lock (_gate) _asking = null; }
        if (!typed) places = [.. places.Where(p => !IsOwn(p))];
        if (places.Length == 0) throw typed ? new IOException("no place") : new Refused(OwnNetwork);
        Exception? last = null;
        foreach (var place in places)
        {
            var socket = new Socket(place.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            using var each = new CancellationTokenSource(_answer < s_each ? _answer : s_each);
            lock (_gate)
            {
                if (_turn != turn || _over)
                {
                    socket.Dispose();
                    throw new IOException("another one");
                }

                (_socket, _asking) = (socket, each);
            }

            try
            {
                socket.ConnectAsync(new IPEndPoint(place, address.Port), each.Token).AsTask().GetAwaiter().GetResult();
                socket.ReceiveTimeout = socket.SendTimeout = (int)_answer.TotalMilliseconds;
                Stream stream = new NetworkStream(socket, ownsSocket: true);
                if (address.Scheme == "https")
                {
                    var secure = new SslStream(stream);
                    secure.AuthenticateAsClient(address.DnsSafeHost);
                    stream = secure;
                }

                line = new(stream);
                return IsOwn(place);
            }
            catch (Exception fault) when (fault is SocketException or IOException or OperationCanceledException)
            {
                last = fault;
                socket.Dispose();
            }
            finally { lock (_gate) _asking = null; }
        }

        throw new IOException("no answer", last);
    }

    private readonly record struct Head(int Status, string Type, string? Location, int Every);

    private static Head Ask(Body line, Uri address)
    {
        string host = address.IsDefaultPort ? address.IdnHost : address.IdnHost + ":" + address.Port.ToString(CultureInfo.InvariantCulture);
        if (address.HostNameType == UriHostNameType.IPv6) host = "[" + address.DnsSafeHost + "]" + (address.IsDefaultPort ? "" : ":" + address.Port.ToString(CultureInfo.InvariantCulture));
        line.Stream.Write(Encoding.ASCII.GetBytes("GET " + address.PathAndQuery + " HTTP/1.0\r\nHost: " + host + "\r\nUser-Agent: EnbNext\r\nAccept: */*\r\nIcy-MetaData: 1\r\nConnection: close\r\n\r\n"));
        string first = line.ReadLine(MostHead);
        string[] words = first.Split(' ', 3);
        if (words.Length < 2 || !(words[0].StartsWith("HTTP/", StringComparison.Ordinal) || words[0] == "ICY") || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out int status)) throw new Refused(NoStation);
        string type = words[0] == "ICY" ? "audio/mpeg" : "";
        string? location = null;
        int every = 0;
        for (int left = MostHead; line.ReadLine(left) is { Length: > 0 } text; left -= text.Length)
        {
            int at = text.IndexOf(':');
            if (at <= 0) continue;
            string name = text[..at].Trim().ToLowerInvariant(), value = text[(at + 1)..].Trim();
            if (name == "content-type") type = value.Split(';')[0].Trim().ToLowerInvariant();
            else if (name == "location") location = value;
            else if (name == "icy-metaint") _ = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out every);
            else if (name == "transfer-encoding" && value.Contains("chunked", StringComparison.OrdinalIgnoreCase)) line.IsChunked = true;
        }

        return new(status, type, location, every);
    }

    // The first address a list names.
    private static string FirstOf(Body line)
    {
        var bytes = new byte[MostList];
        int count = 0;
        for (int got; count < bytes.Length && (got = line.Read(bytes.AsSpan(count))) > 0;) count += got;
        bool segments = false;
        foreach (string one in Encoding.UTF8.GetString(bytes, 0, count).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            segments |= one.StartsWith("#EXT-X-", StringComparison.Ordinal);
            if (one[0] is '#' or '[' or '\uFEFF') continue;
            if (segments) throw new Refused(Cannot("HLS"));
            int at = one.IndexOf('=');
            if (one.StartsWith("File", StringComparison.OrdinalIgnoreCase) && at > 0) return one[(at + 1)..].Trim();
            if (one.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || one.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return one;
        }

        throw new Refused(segments ? Cannot("HLS") : NoStation);
    }

    /// <summary>What comes behind the question, by a buffer of its own.</summary>
    private sealed class Body(Stream stream) : IDisposable
    {
        private readonly byte[] _buffer = new byte[16 * 1024];
        private int _at, _end;
        private long _chunk;

        public Stream Stream => stream;
        public bool IsChunked { get; set; }

        private bool Fill()
        {
            if (_at < _end) return true;
            (_at, _end) = (0, stream.Read(_buffer.AsSpan()));
            return _end > 0;
        }

        private int Plain(Span<byte> to)
        {
            if (to.IsEmpty || !Fill()) return 0;
            int count = Math.Min(to.Length, _end - _at);
            _buffer.AsSpan(_at, count).CopyTo(to);
            _at += count;
            return count;
        }

        public int Read(Span<byte> to)
        {
            if (!IsChunked) return Plain(to);
            if (_chunk == 0)
            {
                // The end of the piece before, then the length of the next one.
                long length = 0;
                bool any = false;
                while (Fill())
                {
                    byte b = _buffer[_at++];
                    int digit = b switch { >= (byte)'0' and <= (byte)'9' => b - '0', >= (byte)'a' and <= (byte)'f' => b - 'a' + 10, >= (byte)'A' and <= (byte)'F' => b - 'A' + 10, _ => -1 };
                    if (digit >= 0 && length < int.MaxValue) (length, any) = (length * 16 + digit, true);
                    else if (b == (byte)'\n' && any) break;
                    else if (b is (byte)';' or (byte)' ') while (Fill() && _buffer[_at] != (byte)'\n') _at++;
                }

                if (!any || length == 0) return 0;
                _chunk = length;
            }

            int got = Plain(to[..(int)Math.Min(to.Length, _chunk)]);
            _chunk -= got;
            return got;
        }

        /// <summary>A line of the head; of more than so many letters none.</summary>
        public string ReadLine(int most)
        {
            var text = new StringBuilder();
            while (Fill())
            {
                char c = (char)_buffer[_at++];
                if (c == '\n') return text.ToString();
                if (c == '\r') continue;
                if (text.Length >= most) break;
                text.Append(c);
            }

            throw new Refused(NoStation);
        }

        public void Dispose() => stream.Dispose();
    }

    // ---- the sound

    // The bytes of the station for the decoder, which looks back a little; the titles between them are taken out.
    private sealed class Feed(Body line, int every, Action<string> title) : IDisposable
    {
        private const int Kept = 1 << 17;
        private readonly byte* _kept = (byte*)NativeMemory.Alloc(Kept);
        private readonly byte[] _text = new byte[255 * 16];
        private long _got, _at, _base, _good;
        private readonly int _every = every;
        private int _untilTitle = every;

        public long Got => _got - _base;

        /// <summary>So much came without any sound in it that there is none.</summary>
        public bool IsNoSound => _got - _good > Searches;

        /// <summary>What came until now was sound.</summary>
        public void Good() => _good = _got;

        /// <summary>The decoder begins anew with what comes now.</summary>
        public void Rebase() => (_base, _at) = (_got, 0);

        public int Seek(int offset, uint origin)
        {
            if (origin == 2) return int.MaxValue;
            _at = offset;
            return offset;
        }

        public int Read(Span<byte> to)
        {
            long from = _base + _at;
            if (to.IsEmpty) return 0;
            while (from >= _got) if (!More()) return 0; // also over a tag that nobody reads
            if (from < _got - Kept) return 0;
            int count = (int)Math.Min(Math.Min(to.Length, _got - from), Kept - (from & (Kept - 1)));
            new ReadOnlySpan<byte>(_kept + (from & (Kept - 1)), count).CopyTo(to);
            _at += count;
            return count;
        }

        private bool More()
        {
            if (IsNoSound) return false;
            if (_every > 0 && _untilTitle == 0)
            {
                if (!Title()) return false;
                _untilTitle = _every;
            }

            int room = (int)Math.Min(4096, Kept - (_got & (Kept - 1)));
            if (_every > 0) room = Math.Min(room, _untilTitle);
            int got = line.Read(new Span<byte>(_kept + (_got & (Kept - 1)), room));
            _got += got;
            _untilTitle -= got;
            return got > 0;
        }

        private bool Whole(Span<byte> to)
        {
            for (int got; !to.IsEmpty; to = to[got..]) if ((got = line.Read(to)) <= 0) return false;
            return true;
        }

        private bool Title()
        {
            Span<byte> length = stackalloc byte[1];
            if (!Whole(length)) return false;
            var text = _text.AsSpan(0, length[0] * 16);
            if (!Whole(text)) return false;
            if (text.IndexOf("StreamTitle='"u8) is var at and >= 0)
            {
                text = text[(at + 13)..];
                int end = text.IndexOf("';"u8);
                if (end < 0) end = text.IndexOf((byte)0);
                title(Clean(end < 0 ? text : text[..end]));
            }

            return true;
        }

        public void Dispose() => NativeMemory.Free(_kept);
    }

    private static readonly UTF8Encoding s_strict = new(false, true);

    /// <summary>A title as the station has it, in UTF-8 or Latin-1, without what is no letter; 120 at most.</summary>
    internal static string Clean(ReadOnlySpan<byte> title)
    {
        string text;
        try { text = s_strict.GetString(title); }
        catch (DecoderFallbackException) { text = Encoding.Latin1.GetString(title); }
        var clean = new StringBuilder();
        foreach (char c in text) if (!char.IsControl(c) && !char.IsSurrogate(c) && clean.Length < 120) clean.Append(c);
        return clean.ToString().Trim();
    }

    private static uint ReadFeed(nint feed, void* to, uint count) => (uint)((Feed)GCHandle.FromIntPtr(feed).Target!).Read(new Span<byte>(to, (int)count));
    private static int SeekFeed(nint feed, int offset, uint origin) => ((Feed)GCHandle.FromIntPtr(feed).Target!).Seek(offset, origin);

    private void Play(Body line, int every, int turn)
    {
        string? name = null;
        EnbRadioNow? told = null;
        void Title(string now)
        {
            name = now.Length == 0 ? null : now;
            if (told is not null && told.Title != name) Tell(turn, told = told with { Title = name });
        }

        using var feed = new Feed(line, every, Title);
        var handle = GCHandle.Alloc(feed);
        var decoder = (EnbMp3Layer3*)NativeMemory.Alloc((nuint)sizeof(EnbMp3Layer3));
        try
        {
            while (Is(turn))
            {
                var file = EnbMilesFile.Of(GCHandle.ToIntPtr(handle), null, &SeekFeed, &ReadFeed);
                file.Measure();
                if (!EnbMp3Layer3.Start(decoder, &file, live: true))
                {
                    if (feed.IsNoSound || feed.Got > 0 && _heardTurn != turn) throw new Refused(NoStation);
                    return;
                }

                feed.Good();
                int rate = decoder->SampleRate, channels = decoder->Channels;
                if (told is null || told.Rate != rate)
                {
                    // The same station again after a break: its sound goes on where it stopped. One that goes over to another rate is heard to the end of the first.
                    for (int i = 0; i < 240 && _heardTurn == turn && _heardRate != rate && Sound.IsRunning && Is(turn); i++) _wake.WaitOne(50);
                    if (_heardTurn != turn || _heardRate != rate) Sound.Restart(++_generation, rate * 3 / 2);
                    (_heardTurn, _heardRate) = (turn, rate);
                    if (_began == 0) _began = Environment.TickCount64;
                    Tell(turn, told = new(EnbRadioState.Playing, _generation, rate, name));
                }

                Span<float> samples = decoder->Output;
                samples = samples[..(1152 * channels)];
                while (Is(turn) && feed.Got < 1 << 30)
                {
                    int got = decoder->ReadSamples(samples);
                    if (got == 0) return;
                    if (decoder->RateNow != rate || decoder->ChannelsNow != channels) break;
                    feed.Good();
                    for (int put = 0; put < got && Is(turn);)
                    {
                        int count = Sound.Put(samples[put..got], channels) * channels;
                        put += count;
                        if (put < got) _wake.WaitOne(100); // nobody takes it that fast
                    }
                }

                feed.Rebase();
            }
        }
        finally
        {
            NativeMemory.Free(decoder);
            handle.Free();
        }
    }
}
