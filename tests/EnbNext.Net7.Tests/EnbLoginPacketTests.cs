using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the login task does with the packets of the global server (0076B4A0 to 0076BB81).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginPacketTests : IDisposable
{
    private const string TooOld = "Error: Your client is out of date. Please run the patch utility.", ServerTooOld = "Error: Your client requires a more recent version of the server.",
        NotAllowed = "Error: You have not been authorized to play this character.", Full = "Error: This galaxy is full, please select another character.";

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];
    private readonly LoginTask _task = new();

    public EnbLoginPacketTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse("");
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        _task.Dispose();
        EnbRetailReport.DiagnosticManager = _savedManager;
        _read.Dispose();
    }

    internal sealed class LoginTask : IEnbServerLogin, IEnbViewQuestion, IDisposable
    {
        private readonly EnbClientAvatarData[] _looks = [.. Enumerable.Range(0, 5).Select(static _ => new EnbClientAvatarData())];
        public readonly List<string> Did = [];
        public bool HasView = true, Takes;

        public LoginTask()
        {
            Join38 = EnbRetailHeap.AllocateMemory<EnbSectorJoinData>();
            EnbSectorJoinData.Construct(Join38, 0);
            Infos = (EnbAvatarInfo*)EnbRetailHeap.AllocateMemory((uint)(5 * sizeof(EnbAvatarInfo)));
            for (int i = 0; i < 5; i++) EnbAvatarInfo.Construct(Infos + i);
            ServersF6C = EnbRetailHeap.AllocateMemory<EnbGlobalServerList>();
            ServersF6C->Construct();
            Account1098 = EnbRetailHeap.AllocateMemory<EnbLoginAccount>();
            Account1098->Construct();
        }

        public void Dispose()
        {
            Account1098->Destruct();
            EnbRetailHeap.FreeMemory(Account1098);
            ServersF6C->Destruct();
            EnbRetailHeap.FreeMemory(ServersF6C);
            EnbRetailHeap.FreeMemory(Infos);
            EnbRetailHeap.FreeMemory(Join38);
        }

        public EnbAvatarInfo* Infos { get; }
        public IEnbViewQuestion? Question34 => HasView ? this : null;
        public bool ScreenTakes(EnbGlobalErrorPacket* packet)
        {
            if (Takes) Did.Add("screen " + packet->Field10);
            return Takes;
        }
        public bool Answered1D { get; set; }
        public int Answer20 { get; set; }
        public int Error1090 { get; set; }
        public int Mode24 { get; set; }
        public void SetMode(int mode, bool second) => Did.Add($"mode {mode} {second}");
        public EnbSectorJoinData* Join38 { get; }
        public EnbAvatarInfo* InfoOf(int slot) => Infos + slot;
        public EnbClientAvatarData LooksOf(int slot) => _looks[slot];
        public EnbGlobalServerList* ServersF6C { get; }
        public EnbLoginAccount* Account1098 { get; }

        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Assert.Equal((0, 0), (kind[^1], text[^1]));
            Did.Add($"{Encoding.ASCII.GetString(kind[..^1])} {width}: {Encoding.Latin1.GetString(text[..^1])}");
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind) => 0;
        public void Close() => Did.Add("close");
        public string[] Took()
        {
            string[] did = [.. Did];
            Did.Clear();
            return did;
        }
    }

    private void Run(short opcode, EnbPacketTestFrame body, object? to = null)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, to ?? _task));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void AnotherVersionEndsTheClient()
    {
        Run(0x01, new EnbPacketTestFrame().Int(0));
        Assert.Equal((0, 0), (_task.Mode24, _task.Did.Count));
        Run(0x01, new EnbPacketTestFrame().Int(1));
        Assert.Equal(0xF, _task.Mode24);
        Assert.Equal(["close", "OK 320: " + TooOld], _task.Took());
        _task.Mode24 = 0;
        Run(0x01, new EnbPacketTestFrame().Int(2));
        Assert.Equal(0xF, _task.Mode24);
        Assert.Equal(["close", "OK 320: " + ServerTooOld], _task.Took());
        Assert.Empty(_lines);
        // Another number is asserted and changes nothing.
        _task.Mode24 = 0;
        Run(0x01, new EnbPacketTestFrame().Int(3));
        Run(0x01, new EnbPacketTestFrame().Int(-1));
        Assert.Equal([0x563, 0x563], _lines);
        Assert.Equal((0, 0), (_task.Mode24, _task.Did.Count));
        // Without a view it ends all the same.
        _task.HasView = false;
        Run(0x01, new EnbPacketTestFrame().Int(1));
        Assert.Equal((0xF, 0), (_task.Mode24, _task.Did.Count));
    }

    private static EnbPacketTestFrame Ticket(int number) => new EnbPacketTestFrame().Net(number, 10, 11, 12, 13, 14, 15, 20, 21, 22, 23, 24).Int(1, 2, 3, 4, 5);

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(-1)]
    public void ATicketIsKept(int number)
    {
        Run(0x6F, Ticket(number));
        var join = _task.Join38;
        Assert.Equal((10u, 11u, 12u, 15u, 20u, 24u, 1u, 5u, false), (join->Field04, join->Field08, join->Field0C, join->Sector, join->Fields1C[0], join->Fields1C[4], join->Ticket[0], join->Ticket[4], join->NoTicket));
        Assert.Equal(0x0D000000_0E000000ul, join->Id);                      // 13 and 14 as they came, each half by itself
        Assert.Equal((0, 0), (_task.Mode24, _task.Did.Count));
    }

    [Fact]
    public void WithoutATicketItIsSaidWhy()
    {
        Run(0x6F, Ticket(1000));
        Assert.Equal(0xF, _task.Mode24);
        Assert.Equal(["close", "OK 320: " + NotAllowed], _task.Took());
        _task.Mode24 = 4;
        Run(0x6F, Ticket(1002));
        Assert.Equal(["close", "OK 320: " + Full, "mode 2 True"], _task.Took());
        Run(0x6F, Ticket(1001));
        Run(0x6F, Ticket(1003));
        Assert.Empty(_task.Took());
        _task.HasView = false;
        Run(0x6F, Ticket(1002));
        Assert.Equal(["mode 2 True"], _task.Took());
        Assert.Equal((4, 0u), (_task.Mode24, _task.Join38->Sector));
        Assert.Empty(_lines);
    }

    private string Servers()
    {
        List<string> names = [];
        var before = _task.ServersF6C->Head;
        for (var node = before->Next; node != _task.ServersF6C->Head; before = node, node = node->Next)
        {
            Assert.True(node->Previous == before);
            names.Add(Encoding.Latin1.GetString(node->Server.Name, 0x40).TrimEnd('\0') + "/" + node->Server.Field48 + "/" + node->Server.Field5C);
        }
        Assert.True(_task.ServersF6C->Head->Previous == before);
        Assert.Equal(names.Count, _task.ServersF6C->Count);
        return string.Join(" ", names);
    }

    [Fact]
    public void TheServersAreThoseOfTheLastList()
    {
        const string one = "server 100/100/105", two = one + " server 200/200/205", three = two + " server 300/300/305";
        Run(0x70, EnbLoginPacketDecodeTests.List(2, 2));
        Assert.Equal(two, Servers());
        var first = _task.ServersF6C->Head->Next;
        first->Server.Field48 = -1;
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        Run(0x70, EnbLoginPacketDecodeTests.List(3, 3));
        Assert.Equal(three, Servers());
        Assert.True(first == _task.ServersF6C->Head->Next);             // written over
        Assert.Equal(blocks + 1, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Run(0x70, EnbLoginPacketDecodeTests.List(1, 1));
        Assert.Equal(one, Servers());
        Assert.Equal(blocks - 1, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Run(0x70, EnbLoginPacketDecodeTests.List(0, 0));
        Assert.Equal("", Servers());
        _task.ServersF6C->Assign(_task.ServersF6C->Head);               // itself
        Assert.Equal("", Servers());
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheCharactersAreKeptAndAFreeSlotIsAsNew()
    {
        _task.LooksOf(2).Text = [1];
        _task.LooksOf(0).Text = [1];
        Run(0x70, EnbLoginPacketDecodeTests.List(1, 1));
        Assert.Equal((true, 1), (_task.Answered1D, _task.Answer20));
        for (int n = 1; n <= 5; n++)
        {
            uint k = (uint)n * 1000;
            var info = _task.InfoOf(n - 1);
            Assert.Equal((k, k + 3, (ulong)(k + 4) << 32, k + 10, n, 0x50 + n), (info->Field08, info->Field14, info->Field18, info->Fields28[4], info->Bytes3C[0], info->Bytes3C[0x50]));
            var looks = _task.LooksOf(n - 1);
            Assert.Equal(((int)k + 11, k + 26f, 209f), (BitConverter.ToInt32(looks.Bytes, 8), BitConverter.ToSingle(looks.Bytes, 0x98), BitConverter.ToSingle(looks.Bytes, 0xD0)));
            Assert.Equal(n == 3 ? "a skeleton with a name longer than the first room" : null, looks.Text == null ? null : Encoding.Latin1.GetString(looks.Text));
        }
        // The second is free now: its number is 0.
        _task.Answered1D = false;
        var packet = EnbLoginPacketDecodeTests.List(1, 1).Make<EnbGlobalAvatarListPacket>(0x70);
        packet->Infos[1].Field18 = 0;
        packet->Infos[3].Field18 = 1ul << 63;
        packet->Avatars[1].Bytes[8] = 99;
        Assert.True(packet->Base.Vt->ProcessPacket(&packet->Base, _task));
        EnbPacket.Delete(&packet->Base);
        var free = _task.InfoOf(1);
        Assert.Equal((0u, 0u, 0ul, 0ul, 0u, 0, 0), (free->Field08, free->Field10, free->Field18, free->Field20, free->Fields28[4], free->Bytes3C[0], free->Bytes3C[0x50]));
        Assert.True(free->Vt == EnbAvatarInfo.Table);
        Assert.Equal(2011, BitConverter.ToInt32(_task.LooksOf(1).Bytes, 8));      // as they were
        Assert.Equal((4000u, true), (_task.InfoOf(3)->Field08, _task.Answered1D));
        Assert.Empty(_lines);
    }

    private static EnbPacketTestFrame Error(int number, string text) => new EnbPacketTestFrame().Net(77, number).Text(text);

    [Fact]
    public void ARefusalTheScreenTakesIsNotSaid()
    {
        _task.Takes = true;
        Run(0x75, Error(4, "no"));
        Assert.Equal(["screen 4"], _task.Took());
        Assert.Equal((0, 0, 0), (_task.Answer20, _task.Error1090, _task.Mode24));
    }

    [Fact]
    public void WhatThePlayerCanMendGoesOnAndTheRestEndsTheClient()
    {
        int[] mended = [3, 5, 8, 9, 10, 11, 12, 13, 17];
        for (int number = -1; number <= 19; number++)
        {
            (_task.Mode24, _task.Answer20) = (6, 0);
            Run(0x75, Error(number, "no"));
            Assert.Equal((2, number, mended.Contains(number) ? 6 : 0xF), (_task.Answer20, _task.Error1090, _task.Mode24));
            Assert.Equal(["close", "OK 320: no"], _task.Took());
        }
        // While a character is made it goes back to the login.
        foreach (int mode in new[] { 6, 7, 8, 9 })
        {
            _task.Mode24 = mode;
            Run(0x75, Error(3, "no"));
            Assert.Equal(mode is 7 or 8 ? ["close", "OK 320: no", "mode 1 False"] : ["close", "OK 320: no"], _task.Took());
        }
        // Without a text the question only goes; when it ends the client it is shown empty.
        _task.Mode24 = 6;
        Run(0x75, Error(3, ""));
        Assert.Equal(["close"], _task.Took());
        Run(0x75, Error(4, ""));
        Assert.Equal(["close", "OK 320: "], _task.Took());
        _task.HasView = false;
        _task.Mode24 = 7;
        Run(0x75, Error(3, "no"));
        Assert.Equal(["mode 1 False"], _task.Took());
        Run(0x75, Error(4, "no"));
        Assert.Equal((0xF, 0), (_task.Mode24, _task.Did.Count));
        Assert.Empty(_lines);
    }

    [Fact]
    public void WhatThereIsToSayOfTheAccountIsKept()
    {
        _task.Account1098->Text1098.AssignManaged("before");
        Run(0x76, EnbLoginPacketDecodeTests.Login());
        var account = _task.Account1098;
        Assert.Equal("t1|the second text, longer than the first room|t3|t4|t5|t6|t7|t8|t9", string.Join("|", account->Text1098.ToString(), account->Text10A8.ToString(), account->Text10C0.ToString(),
            account->Text10D0.ToString(), account->Text10E0.ToString(), account->Text10F0.ToString(), account->EndsOn1100.ToString(), account->Text1110.ToString(), account->Text1120.ToString()));
        var packet = EnbLoginPacketDecodeTests.Login().Make<EnbGlobalLoginPacket>(0x76);
        Assert.Equal((packet->Field30, 10u, true, -1), (account->Field10B8, account->ServerTime1130, account->CanRefer1138, account->Field113C));
        Assert.NotEqual(0ul, packet->Field30);
        packet->FieldB0 = 0;
        packet->Base.Vt->ProcessPacket(&packet->Base, _task);
        EnbPacket.Delete(&packet->Base);
        Assert.False(account->CanRefer1138);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AfterTheAnswerNoFriendCanBeReferred()
    {
        foreach (short answer in new short[] { 0, 1, 2, 3, -1 })
        {
            _task.Account1098->CanRefer1138 = true;
            Run(0x78, new EnbPacketTestFrame().NetShort(answer));
            Assert.Equal((answer, answer is not (1 or 2)), (_task.Account1098->ReferrerAnswer1140, _task.Account1098->CanRefer1138));
        }
    }

    [Fact]
    public void WhoeverIsNotTheTaskIsReported()
    {
        var body = new EnbPacketTestFrame().Int(1);
        foreach (short opcode in new short[] { 0x01, 0x6F, 0x70, 0x75, 0x76, 0x78 })
        {
            var packet = body.Make(opcode);
            _lines.Clear();                                     // what the short frame lacks
            Assert.True(packet->Vt->ProcessPacket(packet, this));
            EnbPacket.Delete(packet);
            Assert.Equal([0], _lines);
        }
    }

    [Fact]
    public void NothingStaysOnTheHeap()
    {
        void Round()
        {
            using var task = new LoginTask();
            Run(0x70, EnbLoginPacketDecodeTests.List(3, 3), task);
            Run(0x70, EnbLoginPacketDecodeTests.List(1, 1), task);
            Run(0x76, EnbLoginPacketDecodeTests.Login(), task);
            Run(0x75, Error(3, "no"), task);
        }
        Round();
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 20; i++) Round();
        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }
}
