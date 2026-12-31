using System.Runtime.InteropServices;

namespace EnbNext.Net7.Retail;

// The sequence cache of net7proxy.exe: 004135E0 stores what arrives, 00412F10 takes one step in the order of the numbers.
internal sealed unsafe partial class EnbProxy
{
    // What stands in the packet map in place of a datagram; 0 is "not there".
    internal const nint Processed = -1, Abandoned = -2, Wanted = -3;
    private const int Header = 12;

    /// <summary>00412AA0 over a datagram: the packet, and how many of its bytes are there. False for a bad one. Tests give another.</summary>
    internal delegate bool StreamReader(byte* packet, int available);
    internal StreamReader Stream;
    /// <summary>__beginthread(00412DA0): ask for the packet with this number. Tests give another.</summary>
    internal Action<int> ReRequest;


    internal static bool IsPacket(nint entry) => entry is not (0 or Processed or Abandoned or Wanted);

    internal static void FreePacket(nint entry)
    {
        if (IsPacket(entry)) NativeMemory.Free((void*)entry);
    }

    /// <summary>004135E0: a 0x2016 (variant 0) or 0x201A (variant 1) has come in on one of the clients. Refused: an outer length
    /// that is not the datagram's, below 12 or of 0x8000 and more (the proxy asks its heap for a negative size).</summary>
    public void Arrive(EnbProxyClient to, byte* datagram, int length, byte variant)
    {
        if (length < Header || *(short*)datagram != length) return;
        using (Hold())
        {
            if (_ended) return;
            int sequence = *(int*)(datagram + 8);
            bool reset = sequence == 0 && *to.Packets.At(0) != Wanted;
            // A number near the start while the cursor is past it: the new sector's stream, without its first packet.
            if (!reset) reset = sequence <= 14 && to.Cursor >= 16 && !to.ScanMode && Sector.Transition;
            if (reset)
            {
                if (!Reset(to)) return;
            }
            else if (to.Restarting) Restart(to);

            if (!to.Forwards && !Sector.Transition) return;
            if (!Sector.Transition && to.Cursor == -1 && sequence != 0) return;     // "Expecting packet 0, wait."
            nint* entry = to.Packets.At(sequence);
            if (*entry == Processed) return;                                        // no step either
            if (*entry == 0) to.LastSeen = sequence;
            FreePacket(*entry);                                                     // the proxy leaves the old one behind
            byte* copy = (byte*)NativeMemory.Alloc((nuint)length);
            NativeMemory.Copy(datagram, copy, (nuint)length);
            *entry = (nint)copy;
            *to.Variants.At(sequence) = variant;
            if (!Reorder) Step();
        }
    }

    // "Packet header num reset". In a transition the receive thread sleeps first, and the workers go on with the old state. The
    // count of a split under way stays. False when the proxy part has ended in that time.
    private bool Reset(EnbProxyClient to)
    {
        if (Sector.Transition)
        {
            int depth = _depth;
            _depth = 0;
            Monitor.Exit(_lock);
            try { Rest(100); }
            finally
            {
                Monitor.Enter(_lock);
                _depth = depth;
            }
            if (_ended) return false;
        }
        to.Cursor = 0;
        to.LastSeen = 0;
        if (to == Sector) EndJobs(OfAStream);       // the numbers begin again
        to.ClearPackets();
        to.Restarting = false;
        to.Marker = 0;
        if (Sector.Transition) to.ScanMode = true;
        return true;
    }

    /// <summary>0040F330: asks for the login's start again (0x2022), while the login is not complete and more than 8 s after the
    /// last time. The time and the mark are written whether or not the client forwards.</summary>
    internal void Restart(EnbProxyClient client)
    {
        if (Control.LoginComplete) return;
        uint now = Now;
        if (client.RestartedAt + 8000 >= now) return;
        int zero = 0;
        SendIfForwarding(Sector, 0x2022, &zero, 4);
        client.Restarting = true;
        client.RestartedAt = Now;
        client.SplitLeft = 0;
    }

    /// <summary>00412F10: the packet at the cursor, when it is there. True when one was used.</summary>
    internal bool Step()
    {
        using (Hold()) return !_ended && StepLocked(Sector);
    }

    private bool StepLocked(EnbProxyClient c)
    {
        if (c.Cursor == -1 || c.Paused) return false;
        nint* entry = c.Packets.At(c.Cursor);
        if (*entry is 0 or Wanted)
        {
            if (c.Forwards && *entry == 0 && c.Cursor < c.LastSeen)
            {
                int missing = c.Cursor;
                *entry = Wanted;
                if (c.LastSeen > missing + 25) c.Cursor++;      // "Seem to have lost the stream of packets"
                ReRequest(missing);
            }
            return false;
        }
        if (c.Transition && c.ScanMode)
        {
            int at = c.Marker > 0 ? c.Marker : c.Cursor;
            nint packet = *c.Packets.At(at);
            if (*c.Variants.At(at) == 0) ScanGatePacket(packet);
            c.Cursor++;
            return false;
        }
        if (*entry is Abandoned or Processed)
        {
            c.Cursor++;
            return false;
        }

        byte* datagram = (byte*)*entry;
        int length = *(short*)datagram;
        bool part = *c.Variants.At(c.Cursor) != 0;
        if (part && c.SplitLeft > 0)
        {
            c.SplitLeft -= length - Header;
            if (c.SplitLeft > 0)
            {
                c.Cursor++;
                return true;
            }
            if (!JoinSplit(c)) return false;
        }
        else
        {
            c.SplitLeft = 0;
            int limit = Optimise ? 1400 : 512;
            int first = length >= Header + 2 ? *(ushort*)(datagram + Header) : 0;
            bool split = first > limit && first < 20000;
            if (split && length >= Header + limit)
            {
                // Whatever the datagram holds behind the limit is dropped, a whole record as well.
                c.SplitLeft = first - limit;
                c.SplitTotal = first - limit;
                NativeMemory.Copy(datagram, c.SplitBuffer, (nuint)(limit + Header));
                c.SplitAt = limit + Header;
                c.SplitStart = c.Cursor;
                NativeMemory.Free(datagram);
            }
            else if (part && !split) NativeMemory.Free(datagram);       // a part of nothing: skipped
            else
            {
                // Out of the map first: 0x003A in the stream clears it, and frees what is in it. A split's start that is shorter than
                // the limit is refused (the proxy copies past its end).
                *entry = Processed;
                bool good;
                try { good = !split && Stream(datagram, length - Header); }
                catch
                {
                    *c.Packets.At(c.Cursor) = Processed;        // it goes on behind this one
                    c.Cursor++;
                    throw;
                }
                finally { NativeMemory.Free(datagram); }
                if (!good) return Refuse(c);
                c.SplitStart = c.Cursor + 1;
                c.BadOnce = false;
            }
        }
        *c.Packets.At(c.Cursor) = Processed;        // after 0x003A that is number -1, and the cursor becomes 0
        c.Cursor++;
        return true;
    }

    // A bad packet is asked for again once; the second time it is skipped.
    private bool Refuse(EnbProxyClient c)
    {
        if (c.BadOnce)
        {
            c.BadOnce = false;
            *c.Packets.At(c.Cursor) = Processed;
            c.Cursor++;
            return false;
        }
        *c.Packets.At(c.Cursor) = Wanted;
        c.BadOnce = true;
        ReRequest(c.Cursor);
        return false;
    }

    // The last part is there: all of them behind the start, then the whole through the stream. False when a part was given up;
    // the cursor stays then. A number without a datagram (jumped over after a gap of more than 25, or used already) counts as
    // given up: the proxy takes its mark for an address there.
    private bool JoinSplit(EnbProxyClient c)
    {
        c.SplitLeft = c.SplitTotal;
        for (int at = c.SplitStart + 1; at <= c.Cursor; at++)
        {
            nint* entry = c.Packets.At(at);
            if (!IsPacket(*entry))
            {
                Restart(c);
                c.SplitLeft = 0;
                return false;
            }
            int bytes = *(short*)*entry - Header;
            NativeMemory.Copy((byte*)*entry + Header, c.SplitBuffer + c.SplitAt, (nuint)bytes);
            c.SplitAt += bytes;
            c.SplitLeft -= bytes;
            FreePacket(*entry);
            *entry = Processed;
            if (c.SplitLeft <= 0) break;
        }
        c.SplitLeft = 0;
        // The header is the first datagram's, so the walk stops behind the one record; the bytes there are those put together.
        if (!Stream(c.SplitBuffer, c.SplitAt - Header)) Restart(c);
        return true;
    }
}
