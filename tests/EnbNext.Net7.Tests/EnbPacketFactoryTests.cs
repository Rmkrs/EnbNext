using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The factory 00869790 with 008696C0, the client stubs, and the loop SClientProcessPackets 007427C0 (the switch tables read
/// from client.exe).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPacketFactoryTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly delegate*<byte*, EnbPacket*> _savedFactory = EnbStreamConnection.PacketFromFrame;
    private readonly List<int> _lines = [];

    public EnbPacketFactoryTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbStreamConnection.PacketFromFrame = _savedFactory;
    }

    private static EnbPacket* Make(short opcode, int body)
    {
        byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)(body + 4));
        *(short*)frame = (short)(body + 4);
        *(short*)(frame + 2) = opcode;
        try { return EnbPacketFactory.FromFrame(frame); }
        finally { EnbRetailHeap.FreeMemory(frame); }
    }

    /// <summary>The handled classes the factory makes so far: the opcode and its class by its table.</summary>
    private static readonly (short Opcode, nint Table)[] s_classes =
    [
        (0x04, (nint)EnbCreatePacket.Table),
        (0x05, (nint)EnbStartPacket.Table),
        (0x07, (nint)EnbRemovePacket.Table),
        (0x26, (nint)EnbChangeBaseAssetPacket.Table),
        (0x37, (nint)EnbClientAvatarPacket.Table),
        (0x38, (nint)EnbSplinePacket.Table),
        (0x47, (nint)EnbClientShipPacket.Table),
        (0x4A, (nint)EnbCreateAttachmentPacket.Table),
        (0x08, (nint)EnbSimplePositionPacket.Table),
        (0x3E, (nint)EnbAdvancedPositionPacket.Table),
        (0x3F, (nint)EnbPlanetPositionPacket.Table),
        (0x40, (nint)EnbConstantPositionPacket.Table),
        (0x41, (nint)EnbFormationPositionPacket.Table),
        (0x46, (nint)EnbComponentPositionPacket.Table),
        (0x61, (nint)EnbAvatarDescriptionPacket.Table),
        (0xB4, (nint)EnbSubPartsPacket.Table),
        (0x09, (nint)EnbObjectEffectPacket.Table),
        (0x0A, (nint)EnbPointEffectPacket.Table),
        (0x0F, (nint)EnbRemoveEffectPacket.Table),
        (0x2F, (nint)EnbInitRenderStatePacket.Table),
        (0x30, (nint)EnbRenderStatePacket.ActivateTable),
        (0x31, (nint)EnbRenderStatePacket.ActivateNextOnceTable),
        (0x32, (nint)EnbRenderStatePacket.DeactivateTable),
        (0x64, (nint)EnbDamagePacket.Table),
        (0x0B, (nint)EnbObjectToObjectEffectPacket.Table),
        (0x0C, (nint)EnbObjectToEffectEffectPacket.Table),
        (0x0D, (nint)EnbObjectToPointEffectPacket.Table),
        (0x0E, (nint)EnbDurationLinkedEffectPacket.Table),
        (0x10, (nint)EnbDecalPacket.Table),
        (0x11, (nint)EnbColorizationPacket.Table),
        (0xB2, (nint)EnbNameDecalPacket.Table),
        (0x1B, (nint)EnbAuxDataPacket.Table),
        (0x1C, (nint)EnbAuxDataPacket.PlayerVarTable),
        (0x25, (nint)EnbItemBasePacket.Table),
        (0x89, (nint)EnbRelationshipPacket.Table),
        (0x8A, (nint)EnbReactionUpdatePacket.Table),
        (0x8B, (nint)EnbAttackingUpdatePacket.Table),
        (0x19, (nint)EnbSetTargetPacket.Table),
        (0x97, (nint)EnbGalaxyMapPacket.Table),
        (0x99, (nint)EnbNavigationPacket.Table),
        (0x9A, (nint)EnbNavigationDeletePacket.Table),
        (0x9C, (nint)EnbWarpIndexPacket.Table),
        (0x1D, (nint)EnbMessageStringPacket.Table),
        (0x1E, (nint)EnbMessageStringPacket.GroupTable),
        (0x20, (nint)EnbMessageLinePacket.PriorityTable),
        (0x21, (nint)EnbMessageLinePacket.QueueTable),
        (0x22, (nint)EnbMessageLinePacket.PushTable),
        (0x23, (nint)EnbSuperLinePacket.Table),
        (0x24, (nint)EnbClearMessageLinePacket.Table),
        (0x5F, (nint)EnbMessageChatPacket.Table),
        (0x60, (nint)EnbMessageTimePacket.Table),
        (0x62, (nint)EnbDialogPacket.Table),
        (0xA2, (nint)EnbNotifyEmotePacket.Table),
        (0xA5, (nint)EnbChatEventPacket.Table),
        (0xB7, (nint)EnbNoteListPacket.Table),
        (0xB8, (nint)EnbNoteContentPacket.Table),
        (0xA4, (nint)EnbChatListPacket.Table),
        (0xA6, (nint)EnbChatErrorPacket.Table),
        (0xBD, (nint)EnbCtaResponsePacket.Table),
        (0xBE, (nint)EnbConfirmedActionOfferPacket.Table),
        (0xBF, (nint)EnbConfirmedActionTimeoutPacket.Table),
        (0x2A, (nint)EnbSetZBandPacket.Table),
        (0x2B, (nint)EnbSetBBoxPacket.Table),
        (0x34, (nint)EnbSetClientTimePacket.Table),
        (0x36, (nint)EnbClientRedirectPacket.Table),
        (0x3A, (nint)EnbServerHandoffPacket.Table),
        (0x3C, (nint)EnbSetClientTypePacket.Table),
        (0x42, (nint)EnbServerParametersPacket.Table),
        (0x4C, (nint)EnbModeChangePacket.Table),
        (0x4F, (nint)EnbStarbaseSetPacket.Table),
        (0x50, (nint)EnbStarbaseTowPacket.Table),
        (0x92, (nint)EnbCameraControlPacket.Table),
        (0xBA, (nint)EnbLogoffConfirmationPacket.Table),
        (0x1F, (nint)EnbTradePacket.Table),
        (0x52, (nint)EnbLoungeNpcPacket.Table),
        (0x53, (nint)EnbFindMemberPacket.Table),
        (0x54, (nint)EnbTalkTreePacket.Table),
        (0x56, (nint)EnbTalkTreeActionPacket.Table),
        (0x59, (nint)EnbHullUpgradePacket.Table),
        (0x5B, (nint)EnbVerbListPacket.Table),
        (0x5C, (nint)EnbVerbUpdatePacket.Table),
        (0x66, (nint)EnbOpenInterfacePacket.Table),
        (0x67, (nint)EnbGadgetPacket.Table),
        (0x69, (nint)EnbClickIndicatorPacket.Table),
        (0x6A, (nint)EnbSoundPacket.Table),
        (0x6B, (nint)EnbSoundCommandPacket.Table),
        (0x7F, (nint)EnbManufactureSetPacket.Table),
        (0x8C, (nint)EnbLootHulkPermissionPacket.Table),
        (0x91, (nint)EnbRescueConfirmationPacket.Table),
        (0x81, (nint)EnbRecustomizeShipStartPacket.Table),
        (0x83, (nint)EnbRecustomizeAvatarStartPacket.Table),
        (0x85, (nint)EnbRecustomizeAvatarUpdatePacket.Table),
        (0x90, (nint)EnbIncapacitanceDetailsPacket.Table),
        (0x93, (nint)EnbJobListPacket.Table),
        (0x94, (nint)EnbJobDescriptionPacket.Table),
        (0x95, (nint)EnbJobDeletePacket.Table),
        (0x96, (nint)EnbJobAcceptReplyPacket.Table),
        (0x9E, (nint)EnbStarbaseAvatarUpdatePacket.Table),
        (0xA0, (nint)EnbStarbaseRoomUpdatePacket.Table),
        (0xE9, (nint)EnbReferralPointsPacket.Table),
        (0xC8, (nint)EnbGuildRecruitConfirmPacket.Table),
        (0xCC, (nint)EnbGuildSimplePacket.Table),
        (0xD0, (nint)EnbGuildMessagePacket.Table),
        (0xD2, (nint)EnbGuildPermissionsPacket.Table),
        (0xD3, (nint)EnbGuildRankNamesPacket.Table),
        (0xD8, (nint)EnbGuildRenameConfirmPacket.Table),
        (0xEA, (nint)EnbGameMasterTextsPacket.InventoryTable),
        (0xEB, (nint)EnbGameMasterTextsPacket.MissionLogTable),
        (0x01, (nint)EnbVersionResponsePacket.Table),
        (0x6F, (nint)EnbGlobalTicketPacket.Table),
        (0x70, (nint)EnbGlobalAvatarListPacket.Table),
        (0x75, (nint)EnbGlobalErrorPacket.Table),
        (0x76, (nint)EnbGlobalLoginPacket.Table),
        (0x78, (nint)EnbSetReferrerResponsePacket.Table),
    ];

    [Fact]
    public void EveryOpcodeThatIsReadHasItsOwnClass()
    {
        foreach (var (opcode, table) in s_classes)
        {
            var packet = Make(opcode, 4);
            Assert.Equal((opcode, table), (opcode, (nint)packet->Vt));
            EnbPacket.Delete(packet);
        }
        Assert.Equal(s_classes.Length, s_classes.Select(entry => entry.Table).Distinct().Count());
    }

    [Fact]
    public void EveryOpcodeOfTheThreeSwitchesHasItsClassAndTheOthersAreReported()
    {
        int stubs = 0, ported = 0, none = 0;
        for (int opcode = short.MinValue; opcode <= short.MaxValue; opcode++)
        {
            _lines.Clear();
            var packet = Make((short)opcode, 1);
            if (packet == null)
            {
                none++;
                Assert.Equal([0x436], _lines);
            }
            else if (packet->Vt == EnbClientStubPacket.Table) stubs++;
            else ported++;
            EnbPacket.Delete(packet);
        }
        Assert.Equal((149, 114, 65536 - 149 - 114), (stubs, ported, none));
        Assert.Equal(s_classes.Length, ported);
        Assert.Equal(149, EnbClientStubPacket.Count);
    }

    [Theory]
    [InlineData(0x02, 5, 14, 5)]        // the size of its body comes from its fields
    [InlineData(0x16, 1, 41, 5)]        // 5 by its class, whatever the frame had
    [InlineData(0xDF, 9, 416, 9)]
    [InlineData(0x1388, 0, 164, 528)]
    [InlineData(0x754B, 0, 152, 0)]
    public void AStubReportsItsLineAndIsDropped(short opcode, int body, int line, int size)
    {
        var packet = Make(opcode, body);
        Assert.Equal(size, packet->Vt->GetBodySize(packet));
        Assert.Empty(_lines);
        Assert.True(packet->Vt->ProcessPacket(packet, this));
        Assert.Equal([line], _lines);
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void EveryStubReportsRetailsLine()
    {
        // The opcodes and the lines their functions push, read from client.exe, as one sum.
        uint sum = 0;
        for (int opcode = 0; opcode < short.MaxValue; opcode++)
        {
            if (EnbClientStubPacket.Find((short)opcode) == null) continue;
            _lines.Clear();
            var packet = Make((short)opcode, 0);
            packet->Vt->ProcessPacket(packet, this);
            EnbPacket.Delete(packet);
            sum = unchecked(sum * 31 + (uint)opcode * 1000 + (uint)Assert.Single(_lines));
        }
        Assert.Equal(0x822F9322u, sum);
    }

    [Fact]
    public void AFrameIsSeenFromBehindItsHeader()
    {
        byte* frame = stackalloc byte[] { 7, 0, 0x34, 0x12, 0xA1, 0xA2, 0xA3 };
        var envelope = EnbPacketFactory.View(frame);
        Assert.Equal((7, 0x1234, 3, 0), (envelope.Size, envelope.Opcode, envelope.Buffer.Length, envelope.Buffer.Position));
        byte* body = stackalloc byte[4];
        Assert.Equal(3, envelope.Buffer.Read(body, 4));
        Assert.Equal([0xA1, 0xA2, 0xA3], new ReadOnlySpan<byte>(body, 3).ToArray());
    }

    [Theory]
    [InlineData(4, 12)]         // total 8: a block of 16, 4 of them the header
    [InlineData(11, 12)]
    [InlineData(12, 28)]        // total 16: the next class
    [InlineData(0x7FB, 0x7FC)]
    [InlineData(0x7FC, 0x7FC)]  // from the C runtime: its size and no more
    public void TheViewKnowsWhereTheHeapBlockOfItsFrameEnds(uint size, int expected)
    {
        var method = typeof(EnbPacketFactory).GetMethod("BlockBytes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        Assert.Equal((uint)expected, method.Invoke(null, [size]));
    }

    /// <summary>A packet whose handler looks at the client.</summary>
    private struct Probe
    {
        public EnbPacket Base;
        public short Opcode;
        public static readonly EnbPacketVt* Table = MakeTable();

        private static EnbPacketVt* MakeTable()
        {
            var table = EnbRetailHeap.StaticTable<EnbPacketVt>(typeof(Probe));
            EnbPacketBase.FillTable(table);
            table->ProcessPacket = &Process;
            table->ScalarDeletingDestructor = &Delete;
            return table;
        }

        public static EnbPacket* FromFrame(byte* frame)
        {
            if (*(short*)(frame + 2) == 0x39) return null;
            var self = EnbRetailHeap.AllocateMemory<Probe>();
            EnbPacketBase.Construct(&self->Base);
            self->Base.Vt = Table;
            self->Opcode = *(short*)(frame + 2);
            return &self->Base;
        }

        private static bool Process(EnbPacket* self, object client) => ((Client)client).Handle(((Probe*)self)->Opcode);

        private static void* Delete(EnbPacket* self, byte flags)
        {
            Client.Current!.Calls.Add("free " + ((Probe*)self)->Opcode);
            return EnbPacketBase.Delete(self, flags);
        }
    }

    private sealed class Client : IEnbPacketLoopClient
    {
        public static Client? Current;
        public readonly List<string> Calls = [];
        public short Refused;
        public Action<short>? OnPacket;
        public EnbPacketCacheConnection* Connection1124 { get; set; }

        public Client() => Current = this;

        public void RenderStalledView() => Calls.Add("draw");

        public bool Handle(short opcode)
        {
            Calls.Add("process " + opcode);
            OnPacket?.Invoke(opcode);
            return opcode != Refused;
        }
    }

    private static EnbClientLine* Connect(Client client, params short[] opcodes)
    {
        var line = EnbClientLine.Create(0);
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbTcpConnection.Create(line));
        byte* frame = stackalloc byte[4];
        foreach (short opcode in opcodes)
        {
            *(short*)frame = 4;
            *(short*)(frame + 2) = opcode;
            line->Append(frame, 4);
        }
        return line;
    }

    [Fact]
    public void TheLoopDrawsProcessesAndFreesEachPacketAndARefusedOneIsTheFirstOfTheNextFrame()
    {
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        var client = new Client { Refused = 2 };
        var line = Connect(client, 1, 2, 3);
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal(["draw", "process 1", "free 1", "draw", "process 2"], client.Calls);
        client.Calls.Clear();
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal(["draw", "process 2"], client.Calls);
        client.Calls.Clear();
        client.Refused = 0;
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal(["draw", "process 2", "free 2", "draw", "process 3", "free 3"], client.Calls);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        EnbClientLine.Release(line);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandlerThatThrowsHasHadItsPacket(bool pass)
    {
        var savedManager = EnbRetailReport.DiagnosticManager;
        var lines = new List<int>();
        var faults = new List<string>();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        EnbSClientPackets.LogFault = fault => faults.Add(fault.Message);
        EnbSClientPackets.PassFaults = pass;
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        var client = new Client { OnPacket = static opcode => { if (opcode is 2 or 3) throw new InvalidOperationException("fault " + opcode); } };
        var line = Connect(client, 1, 2, 3, 4);
        try
        {
            if (pass)
            {
                Assert.Equal("fault 2", Assert.Throws<InvalidOperationException>(() => EnbSClientPackets.ProcessPackets(client)).Message);
                Assert.Equal(["draw", "process 1", "free 1", "draw", "process 2", "free 2"], client.Calls);
                Assert.Throws<InvalidOperationException>(() => EnbSClientPackets.ProcessPackets(client));
                Assert.Empty(faults);
            }
            EnbSClientPackets.ProcessPackets(client);
            Assert.Equal(["draw", "process 1", "free 1", "draw", "process 2", "free 2", "draw", "process 3", "free 3", "draw", "process 4", "free 4"], client.Calls);
            if (!pass) Assert.Equal((0, "fault 2"), (Assert.Single(lines), Assert.Single(faults)));       // once for the class
        }
        finally
        {
            EnbSClientPackets.PassFaults = true;
            EnbSClientPackets.LogFault = null;
            EnbRetailReport.DiagnosticManager = savedManager;
            EnbConnection.Delete(&client.Connection1124->Base.Base);
            EnbClientLine.Release(line);
        }
    }

    private static EnbPacket* Unmade(byte* frame) => *(short*)(frame + 2) == 2 ? throw new NotSupportedException("no class yet") : Probe.FromFrame(frame);

    [Fact]
    public void AFrameItsPacketCannotBeMadeOfLeavesNothingAndStopsNothing()
    {
        EnbStreamConnection.PacketFromFrame = &Unmade;
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        for (int round = 0; round < 2; round++)
        {
            if (round == 1) blocks = heap->GetUsedBlocks();     // the first round makes the tables
            var client = new Client();
            var line = Connect(client, 1, 2, 3, 2, 2, 4);
            try
            {
                Assert.Throws<NotSupportedException>(() => EnbSClientPackets.ProcessPackets(client));
                Assert.Equal(["draw", "process 1", "free 1"], client.Calls);
                EnbSClientPackets.PassFaults = false;
                EnbSClientPackets.ProcessPackets(client);
                Assert.Equal(["draw", "process 3", "free 3", "draw", "process 4", "free 4"], client.Calls[3..]);
            }
            finally
            {
                EnbSClientPackets.PassFaults = true;
                EnbConnection.Delete(&client.Connection1124->Base.Base);
                EnbClientLine.Release(line);
            }
        }
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }

    [Fact]
    public void AHandlerThatTakesAnotherConnectionAndThrowsLeavesItsPacketsAlone()
    {
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        var client = new Client();
        var first = Connect(client, 1, 2);
        var old = client.Connection1124;
        EnbClientLine* second = null;
        client.OnPacket = opcode =>
        {
            if (opcode != 1) return;
            second = Connect(client, 7);
            throw new InvalidOperationException();
        };
        Assert.Throws<InvalidOperationException>(() => EnbSClientPackets.ProcessPackets(client));
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal(["draw", "process 1", "draw", "process 7", "free 7"], client.Calls);
        EnbConnection.Delete(&old->Base.Base);
        Assert.Equal("free 1", client.Calls[^1]);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        EnbClientLine.Release(first);
        EnbClientLine.Release(second);
    }

    [Fact]
    public void AFrameWithoutAClassEndsTheLoopForThisFrame()
    {
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        var client = new Client();
        var line = Connect(client, 1, 0x39, 2);
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal(["draw", "process 1", "free 1"], client.Calls);
        EnbSClientPackets.ProcessPackets(client);
        Assert.Equal("process 2", client.Calls[4]);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        EnbClientLine.Release(line);
    }

    [Fact]
    public void AfterAHandlerTheLoopTakesTheClientsConnectionAgain()
    {
        // A redirect: the handler deletes the connection, and with it the packet it is in; the loop goes on with the new one.
        EnbStreamConnection.PacketFromFrame = &Probe.FromFrame;
        var client = new Client();
        var first = Connect(client, 1, 2);
        EnbClientLine* second = null;
        client.OnPacket = opcode =>
        {
            if (opcode != 1) return;
            var old = client.Connection1124;
            second = Connect(client, 7);
            EnbConnection.Delete(&old->Base.Base);
        };
        EnbSClientPackets.ProcessPackets(client);
        // The new connection's first packet is taken for the one just handled: freed, never processed (0074284C).
        Assert.Equal(["draw", "process 1", "free 1", "free 7"], client.Calls);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        EnbClientLine.Release(first);
        EnbClientLine.Release(second);
    }

    [Fact]
    public void TheInstalledFactoryServesTheConnectionAndAllocatesNothingOnTheGcHeap()
    {
        EnbPacketFactory.Install();
        EnbRetailReport.DiagnosticManager = null;
        var client = new QuietClient();
        var line = EnbClientLine.Create(0);
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbTcpConnection.Create(line));
        Round(client, line, 50);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round(client, line, 1000);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(1050 * 3, client.Drawn);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        EnbClientLine.Release(line);
    }

    private sealed class QuietClient : IEnbPacketLoopClient
    {
        public int Drawn;
        public EnbPacketCacheConnection* Connection1124 { get; set; }
        public void RenderStalledView() => Drawn++;
    }

    private static void Round(QuietClient client, EnbClientLine* line, int rounds)
    {
        byte* frame = stackalloc byte[] { 6, 0, 0x16, 0, 1, 2 };
        for (int i = 0; i < rounds; i++)
        {
            for (int k = 0; k < 3; k++) line->Append(frame, 6);
            EnbSClientPackets.ProcessPackets(client);
        }
    }
}
