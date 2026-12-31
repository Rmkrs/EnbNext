using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

/// <summary>What the server told the proxy itself, for the host to show (message boxes in the proxy).</summary>
internal enum EnbProxyNotice : byte
{
    None,
    WrongVersion,       // 0x1009: the value is the version that is wanted, times 100
    ServerStarting,     // 0x100B
    AccountError,       // 0x200E: the value is the number of the error for the account connection
    SectorLoginFailed,  // the server has not answered the Master login: the value is the sector
}

/// <summary>Reads out of the client what the proxy reads out of its process (0040EBC0, 0040EC60, 0040ECD0). client.exe has a text at that place
/// (00B6E5A8, a source file's name); the proxy writes over it, and patches the client's code to put there (004058D0, into the running process):
/// <para>+0x00: the pivots of a bone tree (HTreeClass +0x14), so the matrix is the first pivot's transform (+0x48): the place and heading
/// of that model in the world. Set in 0098F090 (HLodClass's update of its sub-objects) by the first tree whose name has an S as its first and an
/// H as its third letter while the pointer is 0; the client's redirect (0x0036, 00766FC0) sets it to 0 again.</para>
/// <para>+0x0C: not a time, as the notes had it, but the number the cockpit shows as the speed: the whole number 005821C0 puts at +0x130 of its
/// window (00582D3B).</para>
/// False while there is no such model.</summary>
internal unsafe delegate bool EnbProxyClientPlace(float* matrix, uint* speed);

// What net7proxy.exe sends by itself: the re-request 0x2017, the two actions it repeats until the handoff, the heartbeat 0x3005 with the
// player's position 0x1004, and the requests of the login with their one mailbox. And the switch 0040C910 all datagrams come through.
internal sealed unsafe partial class EnbProxy
{
    private const ushort ControlPort = 0xEDE, HandoffPort = 0xEE0;

    /// <summary>+0x380CC, +0x380CE and +0x380D2 of a client: the one mailbox for every answer of the login. The proxy keeps an address
    /// in its receive buffer there, which the next datagram writes over; here it is a copy.</summary>
    internal struct Mailbox
    {
        public bool Answered;
        public short Size;
        public int Count;
    }

    public EnbProxyNotice Notice { get; private set; }
    public int NoticeValue { get; private set; }

    /// <summary>0040CCB0: with the given ID; +8 keeps the number of the last <see cref="SendNumbered"/>, 0 before the first.</summary>
    private void SendFixed(EnbProxyClient from, int id, ushort opcode, void* data, int count)
    {
        byte* to = from.SendBuffer;
        *(short*)to = (short)(count + Header);
        *(ushort*)(to + 2) = opcode;
        *(int*)(to + 4) = id;
        if (count != 0) NativeMemory.Copy(data, to + Header, (nuint)count);
        Send(from, ControlPort, to, count + Header);
    }

    // ---- the re-request

    /// <summary>The thread 00412DA0: it reads the number from the cursor when it starts. The step can have moved the cursor on by then
    /// (after a gap of more than 25), which the scheduler decides; here the thread starts at once, so it asks for the missing packet.</summary>
    private void StartReRequest(int sequence)
    {
        Job* job = MakeJob(JobKind.ReRequest, sequence);
        job->Round = 6;
        SleepJob(job, 500);         // before the first request: when that one throws the next ones still come
        ReRequestRound(job);
    }

    // Six requests, 500 ms apart. After the last sleep it does not look again: a packet that came in that half second is given up too.
    // Not in the proxy: when the host could send none of the six, the connection is over.
    private bool ReRequestRound(Job* job)
    {
        if (job->Data[0] != 0) return false;
        if (job->Round == 0)
        {
            nint* entry = Sector.Packets.At(job->Id);
            FreePacket(*entry);
            *entry = Abandoned;
            if (job->Data[1] == 0) End();
            return false;
        }
        job->Round--;
        if (*Sector.Packets.At(job->Id) is not (0 or Wanted)) job->Data[0] = 1;
        else
        {
            int* body = stackalloc int[] { job->Id, 1 };
            SendIfForwarding(Sector, 0x2017, body, 8);
        }
        job->Data[1] = 1;
        return true;
    }

    // ---- the repeated actions

    /// <summary>004107B0 with 0040FB80: the action 0x002C again and again, every 1.5 s, five times, until a 0x003A has come. One area holds
    /// the payload of the action and of the leave, and each start clears the other's: a repetition already running sends what is
    /// there then.</summary>
    private void StartActionRetry(byte* body, int count)
    {
        NativeMemory.Clear(Sector.Repeated, EnbProxyClient.RepeatedBytes);
        NativeMemory.Copy(body, Sector.Repeated + 9, (nuint)Math.Min(count, 16));
        Sector.HandoffSeen = false;
        StartJob(JobKind.RepeatAction, 1500, 0);
    }

    /// <summary>00410830 with 0040FC30: 0x004E, every second, ten times.</summary>
    private void StartLeaveRetry(byte* body, int count)
    {
        NativeMemory.Clear(Sector.Repeated, EnbProxyClient.RepeatedBytes);
        NativeMemory.Copy(body, Sector.Repeated, (nuint)Math.Min(count, 9));
        Sector.HandoffSeen = false;
        StartJob(JobKind.RepeatLeave, 1000, 0);
    }

    private bool RepeatRound(Job* job, int rounds, ushort opcode, byte* body, int count)
    {
        if (Sector.HandoffSeen || job->Round == rounds) return false;
        job->Round++;
        SendFixed(Control, Sector.Id, opcode, body, count);
        return true;
    }

    // ---- the heartbeat

    /// <summary>0044CB00: the heartbeat's sleep in steps of 250 ms; 0x1007 sets it.</summary>
    private uint _heartbeatSteps = 20;
    internal uint HeartbeatPause => _heartbeatSteps * 250;
    private uint _aliveAt;
    /// <summary>The host sets it when the client's game has ended while its connection has not (004063C0 looks at the process client.exe): the
    /// server is told with 0x1008 and the proxy part ends 2 s later.</summary>
    public bool ClientEnded { get => Volatile.Read(ref _clientEnded); set => Volatile.Write(ref _clientEnded, value); }
    private bool _clientEnded;
    /// <summary>Null: there is no client object to read.</summary>
    internal EnbProxyClientPlace? ClientPlace;
    // 0044EA60 .. 0044EA74 and 0044CB04.
    private int _placeX, _placeY, _placeZ, _headingX, _headingY, _headingZ;
    private short _placeRepeats = 3;

    /// <summary>The thread 0040EF50 ("MVAS"), of the control client. It waits first until a client has logged in (00405DC0: at most 300
    /// times 250 ms).</summary>
    private uint HeartbeatRound(Job* job)
    {
        if (!Started && job->Round < 300)
        {
            job->Round++;
            return 250;
        }
        job->Round = 300;
        uint now = Now;
        EnbProxyClient c = Control;
        if (ClientEnded)                                                // 0040EFC3
        {
            if (job->Data[0] != 0 || c.Id == 0 || !c.Forwards)
            {
                End();
                return 2000;
            }
            int id = c.Id;
            SendFixed(c, id, 0x1008, &id, 4);
            job->Data[0] = 1;
            return 2000;
        }
        if (c.Forwards && c.SectorId < 9999) SendPosition();
        if (c.Id != 0 && c.Forwards && now > _aliveAt + 30000 && Line != null)
        {
            SendNumbered(Sector, Sector.Port, 0x3005, null, 0);        // 0040F9A0: whether or not the sector client forwards
            SendFixed(c, c.Id, 0x3005, null, 0);
            _aliveAt = now;
        }
        else if (now < _aliveAt) _aliveAt = now;
        if (c.FastUntil != 0)
        {
            _heartbeatSteps = 1;
            if (c.FastUntil < now)
            {
                _heartbeatSteps = 2;
                c.FastUntil = 0;
            }
        }
        return _heartbeatSteps * 250;
    }

    /// <summary>0040ECD0: 0x1004 with the player's place, heading and speed. A new heading sends both, only a new place the place alone, and
    /// after either the whole goes out twice more. Compared as bits; a place of three zeros is none.</summary>
    private void SendPosition()
    {
        float* matrix = stackalloc float[12];
        int* body = stackalloc int[7];
        uint speed = 0;
        if (ClientPlace == null || !ClientPlace(matrix, &speed)) return;
        for (int i = 0; i < 3; i++)
        {
            body[i] = *(int*)(matrix + 4 * i + 3);
            body[3 + i] = *(int*)(matrix + 4 * i);
        }
        body[6] = (int)speed;
        if (matrix[3] == 0 && matrix[7] == 0 && matrix[11] == 0) return;
        if (body[3] != _headingX || body[4] != _headingY || body[5] != _headingZ)
        {
            SendFixed(Control, Control.Id, 0x1004, body, 0x1C);
            (_headingX, _headingY, _headingZ) = (body[3], body[4], body[5]);
        }
        else if (body[0] != _placeX || body[1] != _placeY || body[2] != _placeZ)
        {
            body[3] = (int)speed;
            SendFixed(Control, Control.Id, 0x1004, body, 0x10);
        }
        else
        {
            if (_placeRepeats <= 0) return;
            _placeRepeats--;
            SendFixed(Control, Control.Id, 0x1004, body, 0x1C);
            return;
        }
        (_placeX, _placeY, _placeZ) = (body[0], body[1], body[2]);
        _placeRepeats = 2;
    }

    // ---- the login's requests. These run on the thread that calls them and rest there, without the lock; the end of the proxy
    // part ends them too.

    /// <summary>0040CD10: sends until there is an answer: up to 20 times, and after each four looks 250 ms apart. Any answer ends it,
    /// also one to another request, and one that is there already means that nothing is sent.</summary>
    internal bool Request(EnbProxyClient c, ushort opcode, void* data, int count)
    {
        for (int i = 0; i < 20; i++)
        {
            using (Hold())
            {
                if (_ended) return false;
                if (c.Mail.Answered) return true;
                SendNumbered(c, HandoffPort, opcode, data, count);
            }
            for (int look = 0; look < 4 && !Volatile.Read(ref c.Mail.Answered); look++) Rest(250);
        }
        using (Hold()) return !_ended && c.Mail.Answered;
    }

    private void EmptyMailbox(EnbProxyClient c)
    {
        using (Hold()) c.Mail = default;
    }

    /// <summary>00414B70: the Master login 0x2008 for this avatar: 4 bytes and, when a switch is on, a fifth with the switches. Answers the
    /// sector's port and its number, or -1 and 0. Either way the order waits for a packet 0 from then on.</summary>
    public short MasterLogin(EnbProxyClient c, int avatar, int value, out int sector)
    {
        byte* body = stackalloc byte[5];
        *(int*)body = value;
        body[4] = (byte)Features;
        using (Hold())
        {
            sector = 0;
            if (_ended) return -1;
            c.Id = Control.Id = avatar;
            SendNumbered(Control, 0, 0x200F, null, 0);
            c.Mail = default;
        }
        bool answered = Request(c, 0x2008, body, Features != 0 ? 5 : 4);
        using (Hold())
        {
            c.Cursor = -1;
            if (_ended || !answered || c.Mail.Count < 6) return -1;       // a shorter answer is refused
            sector = *(int*)c.MailBuffer;
            return *(short*)(c.MailBuffer + 4);
        }
    }

    /// <summary>004144C0: 0x2026, the sector's port confirmed; -1 without an answer.</summary>
    public short ConfirmSectorPort(EnbProxyClient c, int sector)
    {
        EmptyMailbox(c);
        if (!Request(c, 0x2026, &sector, 4)) return -1;
        using (Hold()) return !_ended && c.Mail.Count >= 2 ? *(short*)c.MailBuffer : (short)-1;
    }

    /// <summary>0040D2A0: 0x1000 with the proxy's version, five times a second apart, until the server has said 0x1001.</summary>
    public bool FindServer(EnbProxyClient c)
    {
        int version = 0xF6;
        for (int i = 0; i < 5 && !Volatile.Read(ref c.ServerThere); i++)
        {
            using (Hold())
            {
                if (_ended) return false;
                SendNumbered(c, ControlPort, 0x1000, &version, 4);
            }
            Rest(1000);
        }
        return Volatile.Read(ref c.ServerThere);
    }

    /// <summary>00414860: whether the login gets through: four times 50 looks 5 s apart, each time then 0x2022 to the control port. After
    /// the last one it does not look again (nor does the proxy) and the login is given up. Different: a login that is complete already as the
    /// watch begins is given up by the proxy (its answer, BL, is still 0 at 0041491E); here it counts as through. 00414E20 clears
    /// the mark just before, so the client has to be faster than the start of a thread.</summary>
    public bool WatchLogin()
    {
        for (int i = 0; i < 4; i++)
        {
            for (int look = 0; look < 50 && !Volatile.Read(ref Control.LoginComplete); look++) Rest(5000);
            if (Volatile.Read(ref Control.LoginComplete)) return true;
            using (Hold())
            {
                if (_ended) return false;
                int id = Control.Id;
                SendFixed(Control, id, 0x2022, &id, 4);
            }
        }
        GiveUpLogin(Sector);
        return false;
    }

    /// <summary>004147C0: back to the login screen. The mailbox is not emptied before 0x3006, so an answer still in it means that the
    /// request is not sent. The connection to the client ends; its host lets go of the proxy's end.</summary>
    public void GiveUpLogin(EnbProxyClient c)
    {
        int id = c.Id;
        Request(c, 0x3006, &id, 4);
        using (Hold())
        {
            if (_ended) return;
            id = c.Id;
            SendFixed(Control, id, 0x1008, &id, 4);
            Line = null;
        }
    }

    private static void Answer(EnbProxyClient c, byte* body, int count)
    {
        EnbSecretBytes.Copy(body, c.MailBuffer, count);
        c.Mail.Count = count;
        Volatile.Write(ref c.Mail.Answered, true);
    }

    // ---- what comes in

    /// <summary>0040C910: one datagram, from this address (in the order the socket has it). Taken when its length is its header's, it is from
    /// the client's server and its ID is 0 or the avatar's. The control and the sector client both come through here. Refused: 0x8000
    /// bytes and more, and a control datagram without the field that is read.</summary>
    public void Receive(EnbProxyClient c, byte* datagram, int length, uint sender)
    {
        if (length is < Header or > 0x7FFF || *(short*)datagram != length || sender != c.ServerAddress) return;
        byte* body = datagram + Header;
        int count = length - Header, none = 0;
        ushort opcode = *(ushort*)(datagram + 2);
        if (opcode is 0x2016 or 0x201A)
        {
            if (Admitted(datagram)) Arrive(c, datagram, length, opcode == 0x201A ? (byte)1 : (byte)0);     // it takes the lock itself, and lets go of it to sleep
            return;
        }
        using (Hold())
        {
            if (_ended || !Admitted(datagram)) return;
            switch (opcode)
            {
                case 0x1001:
                    c.ServerThere = true;
                    break;
                case 0x1007:                                            // 0040EED0
                    if (count < 4) break;
                    uint steps = *(uint*)body;
                    _heartbeatSteps = steps is 0 or > 20 ? 2 : steps;
                    break;
                case 0x1009:                                            // 0040BE70; the client's receiving ends
                    c.Closed = true;
                    Notify(EnbProxyNotice.WrongVersion, BodyInt(body, count, 0));
                    break;
                case 0x100A:                                            // 0040EB30: at once, unlike the one inside a stream
                    if (count >= 4 && *(int*)body == c.Id) End();
                    break;
                case 0x100B:                                            // 0040EB60
                    Notify(EnbProxyNotice.ServerStarting, 0);
                    End();
                    break;
                case 0x2001:                                            // 00414340
                    Answer(c, body, count);
                    c.Mail.Size = (short)length;
                    break;
                case 0x2003 or 0x2009 or 0x200C or 0x2027:
                    Answer(c, body, count);
                    break;
                case 0x2005:                                            // 00414A00: the ID of the header is the avatar's from now on
                    Answer(c, body, count);
                    c.Id = Control.Id = *(int*)(datagram + 4);
                    SendNumbered(Control, 0, 0x200F, null, 0);          // 00414460
                    break;
                case 0x3007:                                            // 004147B0: the mark alone
                    Volatile.Write(ref c.Mail.Answered, true);
                    break;
                case 0x200E:                                            // 00414430
                    if (count < 4) break;
                    Notify(EnbProxyNotice.AccountError, *(int*)body);
                    break;
                case 0x2010:                                            // 0040F2D0: one whole frame inside
                    if (Line == null || count < 4) break;
                    int inner = *(short*)body;
                    if (*(ushort*)(body + 2) == 0x97) SendGalaxyMap();
                    else if (inner >= 4 && inner <= count) SendToClient(*(ushort*)(body + 2), body + 4, inner - 4);
                    break;
                case 0x2011:
                    SendGalaxyMap();
                    break;
                case 0x2012:
                    Prospect(c, new Fields(body, count), ref none);
                    break;
                case 0x2013 or 0x2014:
                    Tractor(c, opcode, new Fields(body, count), ref none);
                    break;
                case 0x2018:                                            // 0040F3C0 makes its frames and nothing sends them
                case 0x3005:
                    break;
                default:
                    PassDirect(c, opcode, body, count);
                    break;
            }
        }
    }

    private bool Admitted(byte* datagram) => *(int*)(datagram + 4) is var id && (id == 0 || id == Control.Id);

    private void Notify(EnbProxyNotice notice, int value)
    {
        Notice = notice;
        NoticeValue = value;
    }

    private void End()
    {
        Quit = true;
        Monitor.PulseAll(_lock);
    }
}
