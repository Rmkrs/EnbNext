namespace EnbNext.Net7.Retail;

// Gate caching of net7proxy.exe (/EXREORDER, once the server has sent 0x202E). From the player's action on, the next sector's packets
// are kept and only looked through, until the server's marker 0x202B says that all of them are there; then the client gets its
// handoff, and with its 0x0002 the kept packets are processed from number 1 on.
internal sealed unsafe partial class EnbProxy
{
    /// <summary>004141F0: with /EXREORDER the thread 00414180 takes the ordered steps, not the arrivals.</summary>
    private void StartOrderedSteps()
    {
        if (Reorder) StartJob(JobKind.OrderedStep, 0, 0);
    }

    /// <summary>One pass of 00414180; answers its Sleep: 100 ms less the time the pass took, at least 1.</summary>
    private uint OrderedPass()
    {
        uint begin = Now;
        Step();
        GateStep();
        return (uint)Math.Clamp((int)(begin - Now) + 100, 1, 100);
    }

    /// <summary>004125B0: looks through at most eleven records of a kept packet for the marker 0x202B. The first marker's number stays;
    /// when no number before it is missing the server gets 0x202C, once. Refused: a mark in the packet's place (the proxy takes it
    /// for an address), and a record shorter than its header, which ends the search.</summary>
    private void ScanGatePacket(nint packet)
    {
        EnbProxyClient c = Sector;
        if (c.CacheComplete || !IsPacket(packet)) return;
        byte* body = (byte*)packet + Header;
        int end = *(short*)packet - Header, records = 0;
        for (int done = 0; done + 4 <= end && !Closing;)
        {
            int length = *(short*)(body + done);
            records++;
            if (*(ushort*)(body + done + 2) == 0x202B)
            {
                if (c.Marker == 0) c.Marker = c.Cursor;
                bool complete = true;
                for (int i = 0; i < c.Marker; i++)
                    if (*c.Packets.At(i) is 0 or Wanted) complete = false;
                if (complete)
                {
                    int zero = 0;
                    SendIfForwarding(c, 0x202C, &zero, 4);
                    c.CacheComplete = true;
                }
            }
            if (length < 4 || records > 10) return;
            done += length;
        }
    }

    /// <summary>00412E60. All packets are there and the action has been sent: packet 0, with the handoff in it, goes to the client, and
    /// the order pauses. When the client has answered with 0x0002, it goes on at number 1. Without a packet 0 there (the proxy takes the
    /// mark for an address) the release waits.</summary>
    private void GateStep()
    {
        EnbProxyClient c = Sector;
        if (!c.Transition) return;
        if (c.CacheComplete && c.Armed)
        {
            nint first = *c.Packets.At(0);
            if (IsPacket(first))
            {
                try { Stream((byte*)first, *(short*)first - Header); }      // its answer is not looked at
                finally
                {
                    c.CacheComplete = false;
                    c.ScanMode = false;
                    c.Armed = false;
                    c.Paused = true;
                }
            }
        }
        if (!c.ClientReady) return;
        c.Paused = false;
        c.Transition = false;
        c.Cursor = 1;
        c.ClientReady = false;      // the proxy writes the word 0x100 there: +0x38171 becomes 1, and nothing reads it
    }

    /// <summary>+0xCFAC and +0xCFA8 of the client's connection: when a turn (0x0012) and a tilt (0x0013) went out last.</summary>
    private uint _turnedAt, _tiltedAt;

    /// <summary>00402820: a frame of the client on the sector connection. Most go on to the sector as they are. A field past the
    /// end of a short one is 0.</summary>
    public void FromClient(ushort opcode, byte* body, int count)
    {
        using (Hold())
        {
            if (_ended) return;
            switch (opcode)
            {
                case 0x02:
                    Started = true;
                    _turnedAt = _tiltedAt = 0;                      // a new connection
                    Sector.Forwards = Control.Forwards = true;
                    Sector.LoginComplete = false;
                    if (!Sector.Transition) break;
                    // On the other side of the gate: the sector does not get this one, its packets are here already.
                    Sector.ClientReady = true;
                    Sector.ClientTime = (uint)BodyInt(body, count, 0x40);
                    return;
                case 0x06:
                    SendIfForwarding(Sector, opcode, body, count);
                    int id = Control.Id;
                    SendIfForwarding(Sector, Control.SectorId > 9999 ? (ushort)0x3008 : (ushort)0x3004, &id, 4);
                    Control.LoginComplete = true;
                    Sector.LoginComplete = true;
                    return;
                case 0x12:
                    Steer(opcode, body, count, ref _turnedAt);
                    return;
                case 0x13:
                    Steer(opcode, body, count, ref _tiltedAt);
                    return;
                case 0x14:
                    SendIfForwarding(Sector, opcode, body, count);
                    SendPosition();
                    return;
                case 0x2C:
                    Action(body, count);
                    break;
                case 0x4E:
                    if (count > 8 && body[8] == 1) StartLeaveRetry(body, count);        // 00402770
                    break;
                case 0x9B:
                    SendPosition();
                    break;
                case 0xB9:
                    Started = true;
                    break;
            }
            SendIfForwarding(Sector, opcode, body, count);
        }
    }

    private static int BodyInt(byte* body, int count, int at) => at + 4 <= count ? *(int*)(body + at) : 0;

    // At most one in 250 ms, but a stop (0) always; for two seconds the heartbeat goes twice as fast (0040EB10).
    private void Steer(ushort opcode, byte* body, int count, ref uint sentAt)
    {
        uint now = Now;
        if (now <= sentAt + 250 && BitConverter.Int32BitsToSingle(BodyInt(body, count, 4)) != 0) return;
        Control.FastUntil = Now + 2000;
        SendIfForwarding(Sector, opcode, body, count);
        sentAt = now;
    }

    /// <summary>004025C0: the actions that can end in another sector. Each sets only its own marks.</summary>
    private void Action(byte* body, int count)
    {
        switch (BodyInt(body, count, 4))
        {
            case 0x07 or 0x08:              // dock, land
                StartActionRetry(body, count);
                Sector.Armed = true;
                break;
            case 0x12:                      // the gate is asked for
                if (GateCaching) Sector.Transition = Sector.Armed = true;
                break;
            case 0x13:                      // the gate
                if (GateCaching) Sector.Armed = true;
                StartActionRetry(body, count);
                break;
            case 0x1C or 0x1D:              // docking, landing is asked for
                if (GateCaching) Sector.Transition = true;
                break;
        }
    }
}
