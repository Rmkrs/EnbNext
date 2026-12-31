using System.Runtime.InteropServices;

namespace EnbNext.Net7.Transport;

/// <summary>What the proxy part sends, copied in the order it came: it calls with its lock held, so nothing here waits (a send to a socket could). One thread takes it out. The bytes lie outside the GC heap and are cleared when they are out or
/// move, for a ticket can be among them; once the room is there nothing is made.</summary>
internal sealed unsafe class EnbHostOutbox : IDisposable
{
    internal delegate void Sender(object to, ushort number, ReadOnlySpan<byte> bytes);

    private struct Entry
    {
        public object To;
        public ushort Number;
        public int At, Length;
    }

    private sealed class Pile
    {
        public Entry[] Entries = new Entry[64];
        public byte* Bytes = (byte*)NativeMemory.AllocZeroed(0x4000);
        public int Count, Used, Room = 0x4000;

        public void Grow(int room)
        {
            byte* more = (byte*)NativeMemory.AllocZeroed((nuint)room);
            NativeMemory.Copy(Bytes, more, (nuint)Used);
            Free();
            Bytes = more;
            Room = room;
        }

        public void Free()
        {
            if (Bytes == null) return;
            NativeMemory.Clear(Bytes, (nuint)Room);
            NativeMemory.Free(Bytes);
            Bytes = null;
        }
    }

    private Pile _filling = new(), _sending = new();
    private int _lock;
    private bool _ended;
    private readonly AutoResetEvent _there = new(false);

    /// <summary>For tests: whether every byte of its room is 0.</summary>
    internal bool IsClear
    {
        get
        {
            foreach (var pile in (Pile[])[_filling, _sending])
                if (pile.Bytes != null && new ReadOnlySpan<byte>(pile.Bytes, pile.Room).ContainsAnyExcept((byte)0)) return false;
            return true;
        }
    }

    /// <summary>A copy for this one (a socket with its port, a link with its opcode). From any thread; behind the end nothing.</summary>
    public void Put(object to, ushort number, ReadOnlySpan<byte> bytes)
    {
        Enter();
        try
        {
            if (_ended) return;
            var pile = _filling;
            if (pile.Count == pile.Entries.Length) Array.Resize(ref pile.Entries, 2 * pile.Count);
            if (pile.Room - pile.Used < bytes.Length) pile.Grow(Math.Max(2 * pile.Room, pile.Used + bytes.Length));
            bytes.CopyTo(new Span<byte>(pile.Bytes + pile.Used, bytes.Length));
            pile.Entries[pile.Count++] = new Entry { To = to, Number = number, At = pile.Used, Length = bytes.Length };
            pile.Used += bytes.Length;
        }
        finally { Volatile.Write(ref _lock, 0); }
        _there.Set();
    }

    /// <summary>Wakes the thread that waits.</summary>
    public void Wake() => _there.Set();

    /// <summary>Until something is there, or so long.</summary>
    public void Wait(int milliseconds) => _there.WaitOne(milliseconds);

    /// <summary>All there is, in its order; one thread only. A send that throws goes to <paramref name="failed"/>, and the next one follows.</summary>
    public void Send(Sender send, Action<Exception> failed)
    {
        Enter();
        (_filling, _sending) = (_sending, _filling);
        Volatile.Write(ref _lock, 0);
        var pile = _sending;
        for (int i = 0; i < pile.Count; i++)
        {
            ref Entry entry = ref pile.Entries[i];
            try { send(entry.To, entry.Number, new ReadOnlySpan<byte>(pile.Bytes + entry.At, entry.Length)); }
            catch (Exception ex) { failed(ex); }
            entry.To = null!;
        }
        NativeMemory.Clear(pile.Bytes, (nuint)pile.Used);
        pile.Count = pile.Used = 0;
    }

    /// <summary>By the thread that sends, behind its last <see cref="Send"/>.</summary>
    public void Dispose()
    {
        Enter();
        _ended = true;
        _filling.Free();
        _sending.Free();
        Volatile.Write(ref _lock, 0);
    }

    private void Enter()
    {
        var wait = new SpinWait();
        while (Interlocked.Exchange(ref _lock, 1) != 0) wait.SpinOnce();
    }
}
