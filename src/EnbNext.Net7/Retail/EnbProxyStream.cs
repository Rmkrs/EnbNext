using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.Net7.Gameplay;

namespace EnbNext.Net7.Retail;

// The records inside a server datagram, on their way to the client: 00412AA0 walks them, 00410CC0 translates the opcodes that are
// only the proxy's, 00412700 looks at the client's own.
internal sealed unsafe partial class EnbProxy
{
    private enum Taken : byte { No, Yes, Refused }

    /// <summary>0044EA85: 0x100A has come; no record is read any more.</summary>
    public bool Closing { get; private set; }
    /// <summary>0044E613: the server has turned gate caching on (0x202E).</summary>
    public bool GateCaching { get; private set; }
    /// <summary>0044E62C: the item texts of cdata.dat.</summary>
    public Net7CDataCatalog? CData;

    private byte* _frame = (byte*)NativeMemory.Alloc(0x10000);      // +0x63DF of the TCP side: one frame being made
    private byte* _galaxyMap;
    private int _galaxyMapBytes;

    /// <summary>The bytes of ..\database\GalaxyMap.dat, which holds whole frames. The proxy opens the file each time it sends it
    /// (00401BB0); here it is read once.</summary>
    public void SetGalaxyMap(ReadOnlySpan<byte> file)
    {
        using (Hold())
        {
            if (_ended) return;
            NativeMemory.Free(_galaxyMap);
            _galaxyMap = null;
            _galaxyMapBytes = 0;
            _galaxyMap = (byte*)NativeMemory.Alloc((nuint)Math.Max(1, file.Length));
            _galaxyMapBytes = file.Length;
            file.CopyTo(new Span<byte>(_galaxyMap, file.Length));
        }
    }

    private void FreeStream()
    {
        NativeMemory.Free(_frame);
        NativeMemory.Free(_galaxyMap);
        _frame = _galaxyMap = null;
        _galaxyMapBytes = 0;
    }

    /// <summary>004038A0: one frame, sent at once: before what a walk has collected.</summary>
    private void SendToClient(ushort opcode, void* body, int count)
    {
        if (Line == null) return;
        Meter?.Passed(opcode, new ReadOnlySpan<byte>(body, count));
        *(short*)_frame = (short)(count + 4);
        *(ushort*)(_frame + 2) = opcode;
        NativeMemory.Copy(body, _frame + 4, (nuint)count);
        Line->Append(_frame, count + 4);
        if (opcode == Logoff) EndLine();
    }

    private const ushort Logoff = 0xBA;

    /// <summary>Not as in the proxy: behind a 0xBA the connection to the client ends, once the frame is in it. The server says nothing more then, and a client that
    /// has not asked for it (no 0xB9 before) would show a dead sector for good: it only asserts (00743290). So it hears that its connection is lost. One that has
    /// asked ends its frame with where it goes, before it looks at the connection again. The host lets go of the proxy's end, as after <see
    /// cref="GiveUpLogin"/>.</summary>
    private void EndLine()
    {
        Line->Close();
        Line = null;
    }

    /// <summary>00412AA0. What is collected goes to the client when more than 5000 bytes wait, after each record while the login is
    /// not complete, and at the end. An opcode that is neither the proxy's nor 1..0xFE throws away what is collected and makes the
    /// datagram a bad one; a negative length ends the walk, and the datagram is good. Refused as bad ones: a length of 0 to 3 (0 is
    /// an endless loop in the proxy), a length past the bytes that are there, and a translated record that is too short.</summary>
    private bool ReadStream(byte* packet, int available)
    {
        EnbProxyClient c = Sector;
        if (Line == null) return true;
        int end = *(short*)packet - Header, used = 0;
        for (int done = 0; done < end && !Closing;)
        {
            byte* record = packet + Header + done;
            if (available - done < 4) return RefuseStream(c);
            int length = *(short*)record;
            ushort opcode = *(ushort*)(record + 2);
            if (length < 0)
            {
                Restart(c);
                break;
            }
            if (length < 4 || length > available - done) return RefuseStream(c);
            byte* body = record + 4;
            int count = length - 4;
            switch (Translate(c, opcode, body, count, ref used))
            {
                case Taken.Refused:
                    return RefuseStream(c);
                case Taken.No:
                    if (opcode is 0 or > 0xFE) return RefuseStream(c);
                    Meter?.Passed(opcode, new ReadOnlySpan<byte>(body, count));         // before a 0x34 gets another time
                    if (Dispatch(c, opcode, body, count) && !Collect(c, ref used, opcode, body, count)) return RefuseStream(c);
                    if (opcode != Logoff) break;
                    Flush(c, ref used);
                    EndLine();
                    return true;
            }
            if (used > 0 && (!Control.LoginComplete || used > 5000)) Flush(c, ref used);
            done += length;
        }
        if (used > 0) Flush(c, ref used);
        return true;
    }

    private bool RefuseStream(EnbProxyClient c)
    {
        Restart(c);
        return false;
    }

    /// <summary>00403990: a frame behind the ones collected. False when the buffer has no room (the proxy writes on).</summary>
    private static bool Collect(EnbProxyClient c, ref int used, ushort opcode, void* body, int count)
    {
        if (used + count + 4 >= EnbProxyClient.ToClientRoom) return false;
        byte* to = c.ToClient + used;
        *(short*)to = (short)(count + 4);
        *(ushort*)(to + 2) = opcode;
        NativeMemory.Copy(body, to + 4, (nuint)count);
        used += count + 4;
        return true;
    }

    /// <summary>004039D0.</summary>
    private void Flush(EnbProxyClient c, ref int used)
    {
        if (Line != null) Line->Append(c.ToClient, used);
        used = 0;
    }

    /// <summary>00410CC0.</summary>
    private Taken Translate(EnbProxyClient c, ushort opcode, byte* body, int count, ref int used)
    {
        switch (opcode)
        {
            case 0x001B:
                return count < 4 ? Taken.Yes : Taken.No;        // "Prevented %d byte Aux"
            case 0x100A:
                Closing = true;
                int id = c.Id;
                Collect(c, ref used, 0x03, &id, 4);
                StartJob(JobKind.Quit, 1000, 0);
                return Taken.Yes;
            case 0x2011:                                        // it also sets +0x3815A, which nothing reads
                SendGalaxyMap();
                return Taken.Yes;
            case 0x2012:
                return Prospect(c, new Fields(body, count), ref used);
            case 0x2013 or 0x2014:
                return Tractor(c, opcode, new Fields(body, count), ref used);
            case 0x2018:
                return ShortCreate(c, new Fields(body, count), ref used);
            case 0x2019:
                return ShortCreateNavigation(c, new Fields(body, count), ref used);
            case 0x2020:                                        // 0040F890: a stage of the login, confirmed
                if (count < 4) return Taken.Refused;
                int stage = *(int*)body;
                SendIfForwarding(Sector, 0x2021, &stage, 4);
                return Taken.Yes;
            case 0x2025:
                return ItemText(c, new Fields(body, count), ref used);
            case 0x202A:                                        // 00410660: what it reckons is only for its log
                if (count < 36) return Taken.Refused;
                NativeMemory.Copy(body, StartJob(JobKind.EndWarp, 500, 0)->Data, 36);
                return Taken.Yes;
            case 0x202B:
                return Taken.Yes;
            case 0x202D:
                if (GateCaching) Sector.Transition = Sector.Armed = true;
                return Taken.Yes;
            case 0x202E:
                if (Reorder) GateCaching = true;
                return Taken.Yes;
            default:
                return Taken.No;
        }
    }

    /// <summary>00412700: what the proxy does itself with a frame of the client's. False keeps it from the client. A frame too short
    /// for what is read of it here goes on without that (the proxy reads what lies behind it).</summary>
    private bool Dispatch(EnbProxyClient c, ushort opcode, byte* body, int count)
    {
        switch (opcode)
        {
            case 0x04:
                if (!Optimise || count < 4) return true;
                nint* there = c.Created.At(*(int*)body);
                if (*there == 1)
                {
                    int id = *(int*)body;
                    SendToClient(0x07, &id, 4);         // the client gets rid of the old one first
                }
                *there = 1;
                return true;
            case 0x05:
                Control.LoginComplete = true;
                return true;
            case 0x07:
                if (Optimise && count >= 4) *c.Created.At(*(int*)body) = 0;
                return true;
            case 0x09 or 0x0B:
                return AdmitEffect(opcode, body, count);
            case 0x34:
                if (Sector.ClientTime != 0 && count >= 4) *(uint*)body = Sector.ClientTime;
                Sector.ClientTime = 0;
                return true;
            case 0x3A:
                Sector.Forwards = Control.Forwards = false;
                Sector.HandoffSeen = true;
                EndJobs(OfASector);
                EndEffects();
                if (!Sector.Transition)             // in one this is packet 0 of the new sector, and what is asked for is that one's
                {
                    EndJobs(OfAStream);
                    c.ClearPackets();
                    c.Cursor = -1;
                }
                c.Created.Clear(freeValues: false);
                NativeMemory.Clear(Sector.Handoff, EnbProxyClient.HandoffBytes);        // 0040C040
                NativeMemory.Copy(body, Sector.Handoff, (nuint)Math.Min(count, EnbProxyClient.HandoffBytes));
                return true;
            case Logoff:
                Sector.Forwards = Control.Forwards = false;
                Sector.Id = Control.Id = 0;
                return true;
            default:
                return true;
        }
    }

    /// <summary>00413550: a datagram that is itself one frame for the client. It goes out first, so a second Create's 0x0007 comes
    /// after the Create here, and nothing keeps the frame back or changes it.</summary>
    private void PassDirect(EnbProxyClient c, ushort opcode, byte* body, int count)
    {
        SendToClient(opcode, body, count);
        Dispatch(c, opcode, body, count);
    }

    /// <summary>00401BB0.</summary>
    private void SendGalaxyMap()
    {
        if (Line != null && _galaxyMapBytes is > 0 and <= 0x1FFFF) Line->Append(_galaxyMap, _galaxyMapBytes);
    }

    /// <summary>The fields of a record one after another (0040F1A0..0040F200). Past the end: <see cref="Short"/>.</summary>
    private ref struct Fields(byte* at, int left)
    {
        private byte* _at = at;
        private int _left = left;
        public bool Short;

        private byte* Take(int count)
        {
            if (_left < count) { Short = true; return null; }
            byte* here = _at;
            _at += count;
            _left -= count;
            return here;
        }

        public int Int() => Take(4) is var p && p != null ? *(int*)p : 0;
        public ushort UShort() => Take(2) is var p && p != null ? *(ushort*)p : (ushort)0;
        public byte Byte() => Take(1) is var p && p != null ? *p : (byte)0;

        /// <summary>0040F200: through FLD and FSTP, so a signalling NaN comes out quiet.</summary>
        public int Float()
        {
            int bits = Int();
            return (bits & 0x7F800000) == 0x7F800000 && (bits & 0x7FFFFF) != 0 ? bits | 0x400000 : bits;
        }

        /// <summary>0040F1A0: a 2-byte length and the characters, into 0x80 bytes with a 0 behind them. More than 127 or a negative
        /// length does not fit there.</summary>
        public void Name(byte* to)
        {
            int count = (short)UShort();
            byte* from = count is < 0 or > 127 ? null : Take(count);
            if (from == null) { Short = true; return; }
            NativeMemory.Copy(from, to, (nuint)count);
            to[count] = 0;
        }
    }

    private static int TextLength(byte* text) => MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length;

    // ntohl of the ids that go into network-order fields.
    private static int Net(int value) => BinaryPrimitives.ReverseEndianness(value);

    private static uint AtLeast200(int milliseconds) => (uint)Math.Max(200, milliseconds);

    /// <summary>0040FFC0.</summary>
    private Taken Prospect(EnbProxyClient c, Fields f, ref int used)
    {
        int source = f.Int(), target = f.Int(), effect = f.Int(), time = f.Int(), duration = f.Int();
        if (f.Short) return Taken.Refused;
        if (Line == null) return Taken.Yes;
        if (source == c.Id)
        {
            AddSkillStart(c, ref used, time);
            AddMessage(c, ref used, "Prospect ability activated."u8, 0);
        }
        AddLinkedEffect(c, ref used, source, target, default, 0xBF, effect, time, 0);
        Flush(c, ref used);
        StartJob(JobKind.RemoveEffect, AtLeast200(duration), effect);
        return Taken.Yes;
    }

    /// <summary>004100C0 (0x2013) and 004103B0 (0x2014), which has the frames in another order and not the skill's.</summary>
    private Taken Tractor(EnbProxyClient c, ushort opcode, Fields f, ref int used)
    {
        byte* name = stackalloc byte[0x80];
        int* position = stackalloc int[3];
        int source = f.Int(), item = f.Int(), effect = f.Int();
        ushort asset = f.UShort();
        int time = f.Int();
        f.Name(name);
        int duration = f.Int(), speed = f.Float();
        for (int i = 0; i < 3; i++) position[i] = f.Float();
        if (f.Short || TextLength(name) > 0x80 - 10) return Taken.Refused;      // 004020D0's buffer
        if (Line == null) return Taken.Yes;
        bool own = source == c.Id, first = opcode == 0x2013;
        const int One = 0x3F800000;
        if (first && own)
        {
            AddSkillValid(c, ref used);
            AddCamera(c, ref used, item);
        }
        AddCreate(c, ref used, item, One, asset, 4, 0, 0, 0);
        if (own) AddCamera(c, ref used, item);
        AddLinkedEffect(c, ref used, source, item, "TRACTOR"u8, 2, effect, time, duration);
        AddRelationship(c, ref used, item, 2);
        if (first) AddItemName(c, ref used, item, name);
        AddComponentPosition(c, ref used, item, time, position, speed, source, effect);
        if (!first)
        {
            AddItemName(c, ref used, item, name);
            if (own) AddCamera(c, ref used, item);
        }
        Flush(c, ref used);
        StartJob(JobKind.RemoveObject, AtLeast200(duration), item);
        return Taken.Yes;
    }

    /// <summary>0040F3C0 (0x2018): one record for a Create, its relationship, its place and its name.</summary>
    private Taken ShortCreate(EnbProxyClient c, Fields f, ref int used)
    {
        byte* name = stackalloc byte[0x80];
        int* place = stackalloc int[7];
        int id = f.Int();
        byte type = f.Byte();
        ushort asset = f.UShort();
        int scale = f.Float(), h = f.Float(), s = f.Float(), v = f.Float();
        byte relation = f.Byte();
        f.Byte();
        for (int i = 0; i < 7; i++) place[i] = f.Float();
        int signature = f.Float();
        byte flags = f.Byte();
        f.Name(name);
        if (f.Short) return Taken.Refused;
        if (Line == null) return Taken.Yes;
        AddCreate(c, ref used, id, scale, asset, type, h, s, v);
        AddRelationship(c, ref used, id, relation);
        AddConstantPosition(c, ref used, id, place);
        AddObjectName(c, ref used, id, name, signature, type, flags);
        return Taken.Yes;
    }

    /// <summary>0040F600 (0x2019).</summary>
    private Taken ShortCreateNavigation(EnbProxyClient c, Fields f, ref int used)
    {
        byte* name = stackalloc byte[0x80];
        int* place = stackalloc int[7];
        int id = f.Int();
        ushort asset = f.UShort();
        int scale = f.Float(), h = f.Float(), s = f.Float();
        for (int i = 0; i < 7; i++) place[i] = f.Float();
        f.Name(name);
        if (f.Short) return Taken.Refused;
        if (Line == null) return Taken.Yes;
        AddCreate(c, ref used, id, scale, asset, 0x26, h, s, 0);
        AddRelationship(c, ref used, id, 2);
        AddConstantPosition(c, ref used, id, place);
        AddObjectName(c, ref used, id, name, 0, 0x26, 0);
        return Taken.Yes;
    }

    /// <summary>0040F7D0 (0x2025): an item's text from cdata.dat, instead of from the server. A text of more than 0x7FC bytes does not
    /// fit the proxy's buffer; none is sent then, as when there is none.</summary>
    private Taken ItemText(EnbProxyClient c, Fields f, ref int used)
    {
        int item = f.Int();
        if (f.Short) return Taken.Refused;
        if (Line == null || CData == null || !CData.TryGetRecordLength((uint)item, out int length) || length > 0x7FC) return Taken.Yes;
        byte* text = stackalloc byte[0x7FC];
        if (!CData.TryDecodeRecord((uint)item, new Span<byte>(text, 0x7FC), out length)) return Taken.Yes;
        Collect(c, ref used, 0x25, text, length);
        Flush(c, ref used);
        return Taken.Yes;
    }

    /// <summary>0040FA60, 500 ms after 0x202A: the last position of a warp, as an AdvancedPositionalUpdate 0x003E. The proxy gives this one
    /// frame straight to the socket (00403930): past the frames that still wait in its queue, and without the cipher every other byte
    /// of that connection goes through (004037B0), so a retail client behind it could not read it, nor anything after it. There is
    /// no cipher here, and it goes out in its turn. No recording has a 0x202A.</summary>
    private void EndWarp(uint* data)
    {
        byte* body = stackalloc byte[0x36];
        new Span<byte>(body, 0x36).Clear();
        *(ushort*)body = 0x103;
        *(int*)(body + 2) = Control.Id;
        *(uint*)(body + 6) = data[8];
        NativeMemory.Copy(data, body + 0x0A, 7 * 4);        // place and turn
        *(uint*)(body + 0x26) = data[7];
        *(int*)(body + 0x32) = 100;
        SendToClient(0x3E, body, 0x36);
    }
}
