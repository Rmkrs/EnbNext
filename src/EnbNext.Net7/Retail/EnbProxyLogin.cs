using System.Buffers.Binary;

namespace EnbNext.Net7.Retail;

/// <summary>The client's connection to its MasterServer (0044E620 +0xB18): its frames come in without their header and without the cipher, and go out the same way. (The client's connection to the sector is an
/// <see cref="EnbClientLine"/>; the one to the global server does not come here, <see cref="EnbGlobalServerLink"/>.)</summary>
internal sealed class EnbProxyLink
{
    /// <summary>The host sets it when the other side has gone or the connection has failed: nothing is sent on it any more, and a wait for the
    /// sector's port ends.</summary>
    public bool Gone { get => Volatile.Read(ref _gone); set => Volatile.Write(ref _gone, value); }
    private bool _gone;
}

/// <summary>Sends one frame on a link of the login. The rules of <see cref="EnbProxySend"/> hold: the lock is held, only a copy is queued.</summary>
internal unsafe delegate void EnbProxyLinkSend(EnbProxyLink to, ushort opcode, byte* body, int count);

// The login side of net7proxy.exe: the client's connection to the MasterServer (004018F0). A request of the client is carried out on the thread that brings it and rests there until the server has answered, as in the proxy, whose
// connections have a thread each. The answers go through the one mailbox of the sector client. Not here: the key exchange and the cipher of that connection (00403460, 00415090), which are the host's; and the client's connection to the
// GlobalServer (00401590) with the proxy's TCP link to the server (00401480, 00401A90), over which the characters go readable: the client has a line of its own for them (EnbGlobalServerLink).
internal sealed unsafe partial class EnbProxy
{
    /// <summary>0044E620 +0xB18.</summary>
    public EnbProxyLink? MasterClient;
    internal EnbProxyLinkSend? LinkSend;

    /// <summary>0044E620 +0xAEE and 0044E640: where the client finds the proxy's sector connection.</summary>
    public uint LocalAddress;
    public ushort LocalSectorPort;

    private bool _watchingLogin;        // 0044EA86
    /// <summary>__beginthread for the one thread of the login; tests run it themselves.</summary>
    internal Action<ThreadStart>? StartThread;

    private void SendLink(EnbProxyLink? link, ushort opcode, void* body, int count)
    {
        if (_ended || link is not { Gone: false } || LinkSend is not { } send) return;
        BeforeHostSend();
        try { send(link, opcode, (byte*)body, count); }
        finally { AfterHostSend(); }
    }

    private static int Big(byte* at) => BinaryPrimitives.ReadInt32BigEndian(new ReadOnlySpan<byte>(at, 4));

    // ---- the client at the MasterServer

    /// <summary>004018F0: only 0x0035 (00401790), the way into a sector. The Master login over UDP, the sector's port asked for until it
    /// is one (0xDAD to 4000), and the client is sent on to the proxy's sector connection (00401720). Here, and only here, both UDP
    /// clients get the sector's number (+0x0C), which tells a starbase from space. The window's texts ("Master login received" and the
    /// port) have no window here.</summary>
    public void FromMasterClient(EnbProxyLink link, ushort opcode, byte* body, int count)
    {
        if (opcode != 0x35 || count < 0x18) return;
        int avatar = Big(body + 0x10), sector = Big(body + 0x14);
        using (Hold())
        {
            if (_ended) return;
            Started = true;
            MasterClient = link;
        }
        short port = MasterLogin(Sector, avatar, sector, out _);
        if (port == -1)
        {
            using (Hold())
            {
                if (_ended) return;
                Notify(EnbProxyNotice.SectorLoginFailed, sector);       // a message box, and the proxy ends (004057D0)
                End();
            }
            return;
        }
        // The proxy asks for ever, without a rest between an answer that is no port and the next request (0040185B), and whether or not the
        // client is still there. Here every such round rests, and the end of the client's link ends it. No lock is held in the rests.
        while (port is < 0xDAD or > 4000)
        {
            port = ConfirmSectorPort(Sector, sector);
            if (Volatile.Read(ref _ended) || link.Gone) return;
            if (port is < 0xDAD or > 4000) Rest(250);
        }
        using (Hold())
        {
            if (_ended) return;
            Sector.Port = (ushort)port;
            Sector.SectorId = Control.SectorId = sector;
            byte* to = stackalloc byte[10];
            BinaryPrimitives.WriteInt32BigEndian(new Span<byte>(to, 4), sector);
            BinaryPrimitives.WriteUInt32BigEndian(new Span<byte>(to + 4, 4), LocalAddress);
            *(ushort*)(to + 8) = LocalSectorPort;                       // not turned
            SendLink(link, 0x36, to, 10);
            StartLoginWatch();
        }
    }

    /// <summary>00414E20: the watch over the login on a thread of its own, one at a time.</summary>
    private void StartLoginWatch()
    {
        if (_watchingLogin) return;
        _watchingLogin = true;
        Control.LoginComplete = false;
        ThreadStart watch = () =>
        {
            try { WatchLogin(); }
            catch (Exception fault) { Fault?.Invoke(fault); }
            finally { using (Hold()) _watchingLogin = false; }      // the next login is watched whatever became of this one
        };
        bool started = false;
        try
        {
            if (StartThread != null) StartThread(watch);
            else new Thread(watch) { IsBackground = true, Name = "proxy login" }.Start();
            started = true;
        }
        finally { if (!started) _watchingLogin = false; }
    }
}
