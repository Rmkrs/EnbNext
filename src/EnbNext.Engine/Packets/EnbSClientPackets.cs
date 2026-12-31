using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

/// <summary>What the packet loop needs of the client.</summary>
public unsafe interface IEnbPacketLoopClient
{
    /// <summary>+0x1124. A handler may put another connection there.</summary>
    EnbPacketCacheConnection* Connection1124 { get; }

    /// <summary>The render step of the loop, <see cref="EnbSClient.RenderStalledView"/> with +0x1384 and +0x1368: while the
    /// client is held back (loading), the loading view is drawn before every packet.</summary>
    void RenderStalledView();
}

/// <summary>SClientProcessPackets.</summary>
public static unsafe class EnbSClientPackets
{
    /// <summary>Whether an exception of a handler goes on to the caller of the loop, after its packet is gone: in debug builds and in the tests.</summary>
    public static bool PassFaults =
#if DEBUG
        true;
#else
        false;
#endif

    /// <summary>Hears of the first exception of each class of packets, when it does not go on.</summary>
    public static Action<Exception>? LogFault;

    // The tables of the classes whose handler has thrown. A packet does not know its opcode; its table stands for it.
    private static readonly HashSet<nint> s_faults = [];

    /// <summary>007427C0 (sclient vt+0xC, once a frame): every packet there is, in order. A packet whose handler answers false stays the next one and
    /// ends the loop until the next frame; the others are freed after their handler. The connection is read from the client again at each step.
    /// <para>Not in retail: a handler that throws has had its packet. It leaves the queue and is freed, the first of its class is reported, and the
    /// packets behind it are carried out. So does a frame its packet cannot be made of.</para></summary>
    public static void ProcessPackets(IEnbPacketLoopClient client)
    {
        for (int unmade = 0; ;)
        {
            EnbPacket* packet;
            try { packet = Peek(client); }
            catch (Exception fault)
            {
                if (PassFaults) throw;
                Report(0, fault);
                if (++unmade == 1000) return;       // the frame is gone each time; if it should not be, the next frame of the game goes on
                continue;
            }
            if (packet == null) return;
            client.RenderStalledView();
            var from = client.Connection1124;
            var table = packet->Vt;
            try
            {
                if (!table->ProcessPacket(packet, client)) return;
            }
            catch (Exception fault)
            {
                // With another connection there now the packet is the old one's, which frees it.
                if (client.Connection1124 == from && Peek(client) == packet) EnbPacket.Delete(from->Base.Base.Vt->Receive(&from->Base.Base));
                if (PassFaults) throw;
                Report((nint)table, fault);
                continue;
            }
            var connection = &client.Connection1124->Base.Base;
            EnbPacket.Delete(connection->Vt->Receive(connection));
        }
    }

    private static void Report(nint table, Exception fault)
    {
        if (!s_faults.Add(table)) return;
        EnbPacketProcess.ReportMissing();
        LogFault?.Invoke(fault);
    }

    private static EnbPacket* Peek(IEnbPacketLoopClient client)
    {
        var connection = client.Connection1124;
        return ((EnbPacketCacheConnectionVt*)connection->Base.Base.Vt)->Peek(connection);
    }
}
