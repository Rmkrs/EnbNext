using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnbNext.Net7.Transport;

namespace EnbNext.Net7.Retail;

/// <summary>The client's own connection to the global server (00828DE0, port 3805 of network.ini), over which it has its characters, makes and deletes one and gets the ticket for the game: what the client writes into its <see
/// cref="EnbClientLine"/> goes to the server, and what the server sends into the line, behind the key exchange (00829180) and enciphered both ways (00829A30, 00829BC0). <para>The server does not prove who it is, and 56 bits of the
/// key are random: it keeps out who only listens.</para> <para>Everything is done on two threads of its own; until it stands or has failed the line says that it <see cref="EnbClientLine.Connects"/>. What it sends and receives lies
/// outside the GC heap and is cleared: a ticket goes this way.</para></summary>
internal sealed unsafe class EnbGlobalServerLink : IDisposable
{
    public const int Port = 3805;
    private const int Room = 0x1000;

    /// <summary>How long it may take until the connection stands, in ms.</summary>
    internal int Time = 20000;
    /// <summary>How long it waits before it asks, in ms: the one before did not come, or did not stay (<see cref="RestsUntil"/>).</summary>
    internal int Rests;
    /// <summary>A server that did not take this one, or let go of it before it stood as long, is left alone for as long, in ms.</summary>
    internal int Rest = 3000;
    /// <summary>Until when, by the clock of the system; 0: it may be asked at once.</summary>
    public long RestsUntil => Volatile.Read(ref _restsUntil);
    private long _restsUntil;
    private readonly ManualResetEventSlim _ended = new(false);

    private readonly string _host;
    private readonly int _port;
    private readonly Action? _before;
    private readonly Action<Exception> _fault;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
    private readonly AutoResetEvent _written = new(false);
    private readonly Thread _thread;
    private EnbClientLine* _line;
    private volatile bool _over;

    /// <summary>It has ended, and its threads with it.</summary>
    public bool Over => _over;

    /// <param name="before">What has to be there before, on this connection's thread; it throws when it cannot be.</param>
    public EnbGlobalServerLink(string host, int port, Action? before, Action<Exception> fault)
    {
        (_host, _port, _before, _fault) = (host, port, before, fault);
        _thread = new Thread(Run) { IsBackground = true, Name = "global server in" };
    }

    /// <summary>The client's end of the line.</summary>
    public EnbClientLine* Begin()
    {
        _line = EnbClientLine.Create(0x7F000001, connects: true);
        EnbLineWakes.Add(_line, _written);
        var line = _line;
        _thread.Start();
        return line;
    }

    /// <summary>For the tests: how many rooms are there.</summary>
    internal static int LiveRooms => Volatile.Read(ref s_rooms);
    private static int s_rooms;

    private static byte* TakeRoom()
    {
        Interlocked.Increment(ref s_rooms);
        return (byte*)NativeMemory.Alloc(Room);
    }

    private static void GiveBack(byte* room)
    {
        NativeMemory.Clear(room, Room);
        NativeMemory.Free(room);
        Interlocked.Decrement(ref s_rooms);
    }

    /// <summary>The connection goes, and the line with it; its threads have ended when this is back.</summary>
    public void Dispose() => Dispose(true);

    /// <param name="waits">False: its threads end by themselves.</param>
    public void Dispose(bool waits)
    {
        _ended.Set();
        _socket.Dispose();
        if (waits && _thread.IsAlive) _thread.Join();
    }

    private void Run()
    {
        byte* room = TakeRoom(), secret = TakeRoom();
        Cipher? incoming = null, outgoing = null;
        Thread? sender = null;
        long since = 0;
        try
        {
            if (Rests > 0 && _ended.Wait(Rests)) throw new OperationCanceledException();
            _before?.Invoke();
            var key = new Span<byte>(secret, KeyBytes);
            int got = Connect(room, key);
            incoming = new Cipher(key);
            var goes = outgoing = new Cipher(key);
            key.Clear();
            _line->Connected();
            since = Environment.TickCount64;
            sender = new Thread(() => Send(goes)) { IsBackground = true, Name = "global server out" };
            sender.Start();
            // What came right behind the numbers is the first of the stream.
            if (got == 0) got = _socket.Receive(new Span<byte>(room, Room));
            while (got != 0)
            {
                incoming.Apply(new Span<byte>(room, got));
                if (!_line->Append(room, got)) break;
                got = _socket.Receive(new Span<byte>(room, Room));
            }
        }
        catch (Exception fault) when (fault is SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException or IOException or EnbServerRefusedException) { } // the line says it
        catch (Exception fault) { _fault(fault); }
        finally
        {
            long now = Environment.TickCount64;
            if (!_ended.IsSet && (since == 0 || _line->IsOpen && now - since < Rest)) Volatile.Write(ref _restsUntil, now + Rest);
            // Closed first: who sees that it does not connect any more sees that it did not.
            _line->Close();
            _line->Connected();
            sender?.Join();
            _socket.Dispose();
            incoming?.Dispose();
            outgoing?.Dispose();
            GiveBack(room);
            GiveBack(secret);
            EnbLineWakes.Remove(_line);
            EnbClientLine.Release(_line);
            _over = true;
        }
    }

    /// <summary>00829180: the server begins with two numbers, the modulus and the exponent, each behind its length, both not longer than 0x200 (else the connection goes, "CONNECT RSA EXCH FAILED"); the client answers with its key. How much
    /// has come behind them is told; it lies at the beginning of the room.</summary>
    private int Connect(byte* room, Span<byte> key)
    {
        using var limit = new CancellationTokenSource(Time);
        var address = Net7AddressResolver.ResolveIpv4Async(_host, limit.Token).WaitAsync(limit.Token).GetAwaiter().GetResult();
        using var end = limit.Token.Register(static s => ((Socket)s!).Dispose(), _socket);
        _socket.Connect(new IPEndPoint(address, _port));
        var all = new Span<byte>(room, Room);
        int count = 0, first = 0, second = 0;
        while (count < 4 || count < 8 + (first = Length(all)) || count < 8 + first + (second = Length(all[(4 + first)..])))
        {
            int got = _socket.Receive(all[count..]);
            if (got == 0) throw new SocketException((int)SocketError.ConnectionReset);
            count += got;
        }
        MakeKey(key);
        byte[] answer = Encipher(key, all.Slice(4, first), all.Slice(8 + first, second), RandomNumberGenerator.GetBytes(NoiseBytes), limit.Token);
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, answer.Length);
        SendAll([.. size, .. answer]);
        int used = 8 + first + second;
        all[used..count].CopyTo(all);
        limit.Token.ThrowIfCancellationRequested();
        return count - used;

        static int Length(ReadOnlySpan<byte> at) => BinaryPrimitives.ReadInt32BigEndian(at) is >= 0 and <= 0x200 and var length ? length : throw new SocketException((int)SocketError.ConnectionAborted);
    }

    // 008293A6: the first random number, 24 bits up, and the second one.
    private static void MakeKey(Span<byte> key)
    {
        Span<byte> first = stackalloc byte[4];
        key.Clear();
        RandomNumberGenerator.Fill(key[..4]);
        RandomNumberGenerator.Fill(first);
        for (int i = 0; i < first.Length; i++) key[3 + i] ^= first[i];
        first.Clear();
    }

    private const int KeyBytes = 8, NoiseBytes = 0x40, SentBytes = 0x40;

    /// <summary>0082953B..00829648: the key as the low 64 bits of a number, random bits above them up to the size of the modulus less one, to the power of the exponent. As 009E0770 writes a number: no more letters than it needs, a 0 before
    /// one whose first bit is set, and never more than the low 0x40 bytes of it. A server whose modulus or exponent is 0 gets the low half of the key as it is (0082968F).</summary>
    internal static byte[] Encipher(ReadOnlySpan<byte> key, ReadOnlySpan<byte> modulus, ReadOnlySpan<byte> exponent, ReadOnlySpan<byte> noise, CancellationToken limit = default)
    {
        modulus = modulus.TrimStart((byte)0);
        exponent = exponent.TrimStart((byte)0);
        if (modulus.IsEmpty || exponent.IsEmpty) return Shortest(key[..4]);
        // The key and what is made of it lie in this block alone, never in a number of the runtime's, whose copies nobody can clear.
        int bits = modulus.Length * 8 - System.Numerics.BitOperations.LeadingZeroCount((uint)modulus[0]) + 24 - 1, length = Math.Max(KeyBytes, (bits + 7) / 8);
        byte* block = (byte*)NativeMemory.AllocZeroed((nuint)(length + SentBytes));
        try
        {
            Span<byte> sent = new(block, SentBytes), message = new(block + SentBytes, length);
            for (int i = 0; i < KeyBytes; i++) message[i] = key[i];
            for (int i = KeyBytes; i < length && i - KeyBytes < noise.Length; i++) message[i] = noise[i - KeyBytes];
            if (bits > KeyBytes * 8 && bits % 8 != 0) message[^1] &= (byte)((1 << bits % 8) - 1);
            Power(message, modulus, exponent, sent, limit);
            return Shortest(sent);
        }
        finally
        {
            NativeMemory.Clear(block, (nuint)(length + SentBytes));
            NativeMemory.Free(block);
        }
    }

    // As 009E0770 writes a number that is given from its low end.
    private static byte[] Shortest(ReadOnlySpan<byte> number)
    {
        int count = number.Length;
        while (count > 1 && number[count - 1] == 0) count--;
        byte[] all = new byte[count + (number[count - 1] >> 7)];
        for (int i = 0; i < count; i++) all[^(i + 1)] = number[i];
        return all;
    }

    /// <summary>A number to the power of the exponent, what is left of it by the modulus: as many of its low bytes as there is room for. Number and result begin with their low end, the other two, neither of them 0, with their high end.
    /// Bit by bit, in one block that is cleared.</summary>
    internal static void Power(ReadOnlySpan<byte> number, ReadOnlySpan<byte> modulus, ReadOnlySpan<byte> exponent, Span<byte> result, CancellationToken limit = default)
    {
        int words = (modulus.Length + 3) / 4 + 1; // one more, for what a doubling carries
        nuint size = (nuint)words * 4 * 4;
        uint* n = (uint*)NativeMemory.AllocZeroed(size);
        try
        {
            uint* basis = n + words, power = basis + words, next = power + words;
            for (int i = 0; i < modulus.Length; i++) ((byte*)n)[i] = modulus[^(i + 1)];
            for (int bit = number.Length * 8 - 1; bit >= 0; bit--) Double(basis, n, words, (uint)number[bit / 8] >> bit % 8 & 1);
            Double(power, n, words, 1);
            for (int bit = 0; bit < exponent.Length * 8; bit++)
            {
                limit.ThrowIfCancellationRequested();
                Multiply(next, power, power, n, words);
                if ((exponent[bit / 8] >> 7 - bit % 8 & 1) != 0) Multiply(power, next, basis, n, words);
                else
                {
                    uint* one = power;
                    power = next;
                    next = one;
                }
            }
            for (int i = 0; i < result.Length; i++) result[i] = i < words * 4 ? ((byte*)power)[i] : (byte)0;
        }
        finally
        {
            NativeMemory.Clear(n, size);
            NativeMemory.Free(n);
        }
    }

    private static void Multiply(uint* to, uint* one, uint* other, uint* n, int words)
    {
        new Span<uint>(to, words).Clear();
        for (int bit = words * 32 - 1; bit >= 0; bit--)
        {
            Double(to, n, words, 0);
            if ((other[bit / 32] >> bit % 32 & 1) == 0) continue;
            ulong carry = 0;
            for (int i = 0; i < words; i++)
            {
                carry += (ulong)to[i] + one[i];
                to[i] = (uint)carry;
                carry >>= 32;
            }
            Reduce(to, n, words);
        }
    }

    // Twice the number and a bit more.
    private static void Double(uint* to, uint* n, int words, uint more)
    {
        for (int i = 0; i < words; i++)
        {
            uint high = to[i] >> 31;
            to[i] = to[i] << 1 | more;
            more = high;
        }
        Reduce(to, n, words);
    }

    // It is less than twice the modulus.
    private static void Reduce(uint* to, uint* n, int words)
    {
        int top = words - 1;
        while (top > 0 && to[top] == n[top]) top--;
        if (to[top] < n[top]) return;
        long rest = 0;
        for (int i = 0; i < words; i++)
        {
            rest += (long)to[i] - n[i];
            to[i] = (uint)rest;
            rest >>= 32;
        }
    }

    private void SendAll(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty) bytes = bytes[_socket.Send(bytes)..];
    }

    // What the client writes, until the line is closed and empty; then the server hears that there is no more.
    private void Send(Cipher outgoing)
    {
        byte* room = TakeRoom();
        try
        {
            while (true)
            {
                bool open = _line->IsOpen;
                for (int got; (got = _line->TakeWritten(room, Room)) > 0;)
                {
                    var bytes = new Span<byte>(room, got);
                    outgoing.Apply(bytes);
                    SendAll(bytes);
                }
                if (!open) break;
                _written.WaitOne();
            }
            _socket.Shutdown(SocketShutdown.Send);
        }
        catch (Exception fault) when (fault is SocketException or ObjectDisposedException) { }
        finally
        {
            _socket.Dispose(); // and whoever waits for the server hears it
            _line->Close();
            GiveBack(room);
        }
    }

    /// <summary>RC4 as 009E0290 begins it with the 8 bytes of the key and 009E0420 goes on with it, one for each direction. A key of nothing but 0: no cipher (00829A30).</summary>
    internal sealed class Cipher : IDisposable
    {
        private const int StateBytes = 0x100;
        // Outside the GC heap: who has it can read what goes over the line.
        private byte* _state = (byte*)NativeMemory.Alloc(StateBytes);
        private readonly bool _none = true;
        private byte _i, _j;

        public Cipher(ReadOnlySpan<byte> key)
        {
            foreach (byte b in key) _none &= b == 0;
            for (int i = 0; i < StateBytes; i++) _state[i] = (byte)i;
            byte j = 0;
            for (int i = 0; i < StateBytes; i++)
            {
                j += (byte)(_state[i] + key[i % key.Length]);
                (_state[i], _state[j]) = (_state[j], _state[i]);
            }
        }

        /// <summary>For tests.</summary>
        internal ReadOnlySpan<byte> State => new(_state, StateBytes);

        /// <summary>Behind the last use, on whatever thread.</summary>
        public void Dispose()
        {
            if (_state == null) return;
            NativeMemory.Clear(_state, StateBytes);
            NativeMemory.Free(_state);
            _state = null;
        }

        public void Apply(Span<byte> bytes)
        {
            if (_none) return;
            foreach (ref byte b in bytes)
            {
                _j += _state[++_i];
                (_state[_i], _state[_j]) = (_state[_j], _state[_i]);
                b ^= _state[(byte)(_state[_i] + _state[_j])];
            }
        }
    }
}
