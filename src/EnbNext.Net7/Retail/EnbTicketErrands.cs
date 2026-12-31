using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>One errand for a ticket at a time, each on a thread of its own, so that the game never waits. Name, password and ticket lie outside the GC heap and are cleared before they are freed; none of them is in a text, a
/// report or an exception. How the server is asked: <see cref="EnbSecureTicketFetch"/>.</summary>
internal abstract unsafe class EnbTicketErrands : IEnbTicketSource, IDisposable
{
    public const int TicketBytes = 0x101, WhyBytes = 0x200;

    /// <summary>What was thrown on a thread of the login, from that thread: only its type, for a message could name what was asked.</summary>
    internal Action<Type>? Failed;

    private readonly object _turn = new();
    private Errand? _errand;
    private bool _ended;

    /// <summary>One question. Its block belongs to the errand's thread until <see cref="State"/> says that it is done, and then to the game's thread; who comes second frees it.</summary>
    protected sealed class Errand
    {
        internal const int Waits = 0, Given = 1, Refused = 2, Forgotten = 3;
        internal int State;
        private readonly CancellationTokenSource _stop = new();
        private byte* _block;
        private readonly int _name, _password;

        internal Errand(ReadOnlySpan<byte> name, ReadOnlySpan<byte> password)
        {
            (_name, _password) = (name.Length, password.Length);
            _block = (byte*)NativeMemory.AllocZeroed((nuint)Size);
            Interlocked.Increment(ref s_live);
            EnbSecretBytes.Copy(name, Name);
            EnbSecretBytes.Copy(password, Password);
        }

        private int Size => TicketBytes + WhyBytes + _name + _password;
        public Span<byte> Ticket => new(_block, TicketBytes);
        public Span<byte> Why => new(_block + TicketBytes, WhyBytes);
        public Span<byte> Name => new(_block + TicketBytes + WhyBytes, _name);
        public Span<byte> Password => new(_block + TicketBytes + WhyBytes + _name, _password);

        /// <summary>Nobody wants the answer any more: every wait of the errand ends with it, so the next one does not wait for this one.</summary>
        public CancellationToken Forgets => _stop.Token;

        internal void Stop()
        {
            _ = _stop.CancelAsync(); // what waits for it goes on elsewhere, not on the game's thread
        }

        internal void Free()
        {
            if (_block == null) return;
            NativeMemory.Clear(_block, (nuint)Size);
            NativeMemory.Free(_block);
            _block = null;
            Interlocked.Decrement(ref s_live);
        }
    }

    private static int s_live;
    /// <summary>For tests: the errands whose block is there.</summary>
    internal static int Live => Volatile.Read(ref s_live);

    /// <summary>Asks the server, on the errand's thread. True: the ticket is in the errand; false: why not is.</summary>
    protected abstract bool Fetch(Errand errand);

    public void Ask(byte* name, byte* password)
    {
        Forget();
        if (_ended) return;
        var errand = _errand = new Errand(EnbSecretBytes.Text(name), EnbSecretBytes.Text(password));
        new Thread(() => Run(errand)) { IsBackground = true, Name = "login ticket" }.Start();
    }

    public EnbTicketState Take(Span<byte> ticket, Span<byte> why)
    {
        if (_errand is not { } errand) return EnbTicketState.Refused;
        int state = Volatile.Read(ref errand.State);
        if (state == Errand.Waits) return EnbTicketState.Waits;
        Copy(errand.Ticket, ticket);
        Copy(errand.Why, why);
        errand.Free();
        _errand = null;
        return state == Errand.Given ? EnbTicketState.Given : EnbTicketState.Refused;

        static void Copy(ReadOnlySpan<byte> from, Span<byte> to)
        {
            to.Clear();
            EnbSecretBytes.Copy(from[..Math.Min(from.Length, to.Length - 1)], to);
        }
    }

    public void Forget()
    {
        if (_errand is not { } errand) return;
        _errand = null;
        if (Interlocked.Exchange(ref errand.State, Errand.Forgotten) != Errand.Waits) errand.Free();
        else errand.Stop();
    }

    public virtual void Dispose()
    {
        _ended = true;
        Forget();
    }

    protected void Tell(Type fault)
    {
        try { Failed?.Invoke(fault); }
        catch (Exception) { } // the log must never become the next fault
    }

    private void Run(Errand errand)
    {
        int state = Errand.Refused;
        lock (_turn) // the one before may still be on its way out
        {
            try
            {
                if (Volatile.Read(ref errand.State) == Errand.Waits && Fetch(errand)) state = Errand.Given;
            }
            catch (Exception fault) // whatever it is: what leaves this thread ends the process
            {
                errand.Why.Clear();
                EnbSecretBytes.Copy(EnbTicketAnswer.NotThere, errand.Why);
                Tell(fault.GetType());
            }
            finally
            {
                errand.Name.Clear();
                errand.Password.Clear();
                if (state != Errand.Given) errand.Ticket.Clear();
                if (Interlocked.CompareExchange(ref errand.State, state, Errand.Waits) != Errand.Waits) errand.Free();
            }
        }
    }
}
