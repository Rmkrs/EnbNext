using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The packet base (00AEDE88), retail's byte buffer (004AAB60 .. 004AB460) and the readers and writers of
/// packets/pk.cpp and pkfl.cpp. A report is known by its line number.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPacketBaseTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbPacketBaseTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    /// <summary>An envelope over a frame as 008696C0 makes it: a view of one byte, then the size of the body.</summary>
    private static EnbPacketEnvelope View(byte* frame, int body, int behind = 0)
    {
        EnbPacketEnvelope envelope = default;
        envelope.Buffer.ConstructView(frame + 4, 1, 0x400, false);
        envelope.Buffer.SetSize(body);
        envelope.Buffer.BlockEnd = frame + 4 + body + behind;
        return envelope;
    }

    private static string Text(byte* text) => new((sbyte*)text);

    private struct TestPacket
    {
        public EnbPacket Base;
        public uint Value;      // +0xC
        public EnbHeapString Name;

        public static readonly EnbPacketVt* Table = MakeTable();

        private static EnbPacketVt* MakeTable()
        {
            var table = EnbRetailHeap.StaticTable<EnbPacketVt>(typeof(TestPacket));
            EnbPacketBase.FillTable(table);
            table->MakeEnvelope = &Envelope;
            table->GetBodySize = &Size;
            return table;
        }

        public static TestPacket* Make(uint value)
        {
            var self = EnbRetailHeap.AllocateMemory<TestPacket>();
            EnbPacketBase.Construct(&self->Base);
            self->Base.Vt = Table;
            self->Value = value;
            self->Name.Construct();
            return self;
        }

        private static int Size(EnbPacket* self) => 4 + EnbPacketWriter.SharedStringSize(&((TestPacket*)self)->Name);

        private static EnbPacketEnvelope* Envelope(EnbPacket* self)
        {
            var packet = (TestPacket*)self;
            var to = EnbPacketEnvelope.Create(self, 0x1234);
            EnbPacketWriter.Bytes(to, &packet->Value, 4);
            EnbPacketWriter.SharedString(to, &packet->Name);
            return to;
        }
    }

    [Fact]
    public void TheBaseTableHasTenSlotsAndReportsTheOnesAClassMustHave()
    {
        var packet = EnbRetailHeap.AllocateMemory<EnbPacket>();
        EnbPacketBase.Construct(packet);
        Assert.True(packet->Connection == null && packet->Vt == EnbPacketBase.Table);
        Assert.True(packet->Vt->MakeEnvelope(packet) == null);
        Assert.False(packet->Vt->ProcessPacket(packet, this));
        Assert.Equal(0, packet->Vt->GetBodySize(packet));
        Assert.Equal(0, packet->Vt->FormatText(packet, null, 0));
        Assert.Equal(0, packet->Vt->Slot14(packet));
        Assert.Equal([0x1E3, 0x1EA, 0x1F0, 0x1F6, 0x540], _lines);
        Assert.Equal(-1, packet->Vt->Slot18(packet));
        Assert.Equal(0, packet->Vt->Slot1C(packet));
        Assert.True(packet->Vt->Slot20(packet));
        Assert.False(packet->Vt->Slot24(packet));
        EnbPacket.Delete(packet);
        EnbPacket.Delete(null);
        Assert.Equal(5, _lines.Count);
    }

    [Fact]
    public void EveryPacketGetsTheNextIdAndItsDestructorGoesBackToTheBase()
    {
        var a = TestPacket.Make(1);
        var b = TestPacket.Make(2);
        Assert.Equal(a->Base.Id + 1, b->Base.Id);
        Assert.True(a->Base.Vt->ScalarDeletingDestructor(&a->Base, 0) == a);
        Assert.True(a->Base.Vt == EnbPacketBase.Table);     // 0052B350 writes 00AEDE88; nothing is freed without bit 0
        EnbPacket.Delete(&a->Base);
        EnbPacket.Delete(&b->Base);
    }

    [Fact]
    public void AnEnvelopeIsTheHeaderAndTheBodyThatThePacketWrote()
    {
        var packet = TestPacket.Make(0x04030201);
        packet->Name.AssignManaged("Kay");
        var envelope = packet->Base.Vt->MakeEnvelope(&packet->Base);
        Assert.Equal((13, 0x1234), (envelope->Size, envelope->Opcode));
        Assert.Equal([1, 2, 3, 4, 3, 0, (byte)'K', (byte)'a', (byte)'y'],
            new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length).ToArray());
        Assert.Equal(envelope->Buffer.Length, envelope->Buffer.Capacity);
        EnbPacketEnvelope.Delete(envelope);
        packet->Name.Destruct();
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AShortFrameLeavesTheRestOfAFieldAsItWas()
    {
        byte* frame = stackalloc byte[] { 7, 0, 9, 0, 0x11, 0x22, 0x33 };
        var e = View(frame, 3);
        uint field = 0xAABBCCDD;
        EnbPacketReader.Bytes(&e, &field, 4);
        Assert.Equal(0xAA332211, field);
        EnbPacketReader.Bytes(&e, &field, 4);       // at the length: nothing more
        Assert.Equal(0xAA332211, field);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AFrameWithoutABodyStartsAtTheHighByteOfItsOpcode()
    {
        byte* frame = stackalloc byte[] { 4, 0, 0x34, 0x12, 0x77 };
        var e = View(frame, 0);
        Assert.Equal(-1, e.Buffer.Position);
        uint field = 0xAABBCCDD;
        EnbPacketReader.Bytes(&e, &field, 4);
        Assert.Equal(0xAABBCC12, field);
    }

    [Fact]
    public void ABadReadIsReportedAndAnswersMinusOne()
    {
        byte* frame = stackalloc byte[] { 5, 0, 1, 0, 9 };
        var e = View(frame, 1);
        byte value = 0;
        Assert.Equal(-1, e.Buffer.Read(null, 1));
        Assert.Equal(-1, e.Buffer.Read(&value, -1));
        Assert.Equal(-1, e.Buffer.ReadAt(-1, &value, 1));
        Assert.Equal(1, e.Buffer.ReadAt(0, &value, 1));
        Assert.Equal(9, value);
        Assert.Equal(-1, e.Buffer.Append(null, 1));
        EnbByteBuffer none = default;
        none.ConstructView(frame, 0, 0x400, false);
        Assert.True(none.Data == null);
        Assert.Equal([0x4B, 0x4B, 0xDF, 0x8E, 0x2A], _lines);
    }

    [Fact]
    public void ACStringIsCopiedWithItsZeroAndOneMore()
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, (byte)'a', (byte)'b', 0, (byte)'c', (byte)'d' };
        var e = View(frame, 5);
        byte* first = EnbPacketReader.CString(&e);
        Assert.Equal("ab", Text(first));
        Assert.Equal(3, e.Buffer.Position);
        Assert.Empty(_lines);
        byte* second = EnbPacketReader.CString(&e);     // no 0 before the length: reported, what is there is taken
        Assert.Equal("cd", Text(second));
        Assert.Equal(5, e.Buffer.Position);
        Assert.Equal([0x76], _lines);
        EnbRetailHeap.FreeMemory(first);
        EnbRetailHeap.FreeMemory(second);
    }

    [Theory]
    [InlineData(0, 1)]      // the block ends with the frame: a 0 is read there at once
    [InlineData(3, 4)]      // three bytes behind it, none of them 0: the search ends behind the block
    public void ACStringAtTheEndOfTheFrameSearchesTheBlockAndCopiesNothing(int behind, int count)
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, 1, (byte)'x', (byte)'y', (byte)'z', (byte)'!' };
        var e = View(frame, 1, behind);
        byte skip;
        e.Buffer.Read(&skip, 1);
        byte* none = EnbPacketReader.CString(&e);           // the reader of the packets does not go past the end
        Assert.Equal((0, 1), (*none, e.Buffer.Position));
        EnbRetailHeap.FreeMemory(none);
        Assert.Empty(_lines);
        byte* text = e.Buffer.ReadCString();
        Assert.True(text != null);
        Assert.Equal(count + 1 + 4, *(int*)(text - 4));     // the heap's header: the size asked for and 4
        Assert.Equal(0, text[count]);
        Assert.Equal(1, e.Buffer.Position);
        Assert.Equal([0x82], _lines);
        EnbRetailHeap.FreeMemory(text);
        e.Buffer.Position = 2;
        Assert.True(EnbPacketReader.CString(&e) == null);   // past the length
    }

    [Fact]
    public void AppendGrowsByWholeStepsAndWritesAtThePosition()
    {
        EnbByteBuffer b = default;
        b.Construct(3, 0x10);
        byte* bytes = stackalloc byte[40];
        for (int i = 0; i < 40; i++) bytes[i] = (byte)i;
        Assert.Equal(3, b.Append(bytes, 3));
        Assert.Equal(3, b.Capacity);
        Assert.Equal(33, b.Append(bytes, 33));      // 3 + 3 * 0x10 is the first that is large enough for 36
        Assert.Equal((0x33, 36, 36), (b.Capacity, b.Length, b.Position));
        b.Position = 1;
        b.Append(bytes, 2);
        Assert.Equal(36, b.Length);
        Assert.Equal([0, 0, 1, 0, 1], new ReadOnlySpan<byte>(b.Data, 5).ToArray());
        Assert.Equal(2, b.Resize(2));
        Assert.Equal((2, 2, 2), (b.Capacity, b.Length, b.Position));
        Assert.Equal(-1, b.Resize(-1));
        Assert.Equal([299], _lines);
        b.Destruct();
    }

    [Fact]
    public void TheNetworkOrderOfEightBytesOnlySwapsTheHalves()
    {
        EnbByteBuffer b = default;
        b.Construct(0, 0x400);
        EnbPacketEnvelope e = default;
        e.Buffer = b;
        ulong wide = 0x1122334455667788;
        uint four = 0x11223344;
        ushort two = 0x1122;
        byte flag = 0x40;
        EnbPacketWriter.Network64(&e, &wide);
        EnbPacketWriter.Network32(&e, &four);
        EnbPacketWriter.Network16(&e, &two);
        EnbPacketWriter.Boolean(&e, &flag);
        Assert.Equal("4433221188776655" + "11223344" + "1122" + "01",
            Convert.ToHexString(new ReadOnlySpan<byte>(e.Buffer.Data, e.Buffer.Length)));
        e.Buffer.Position = 0;
        ulong wideBack = 0;
        uint fourBack = 0;
        ushort twoBack = 0;
        byte flagBack = 9;
        EnbPacketReader.Network64(&e, &wideBack);
        EnbPacketReader.Network32(&e, &fourBack);
        EnbPacketReader.Network16(&e, &twoBack);
        EnbPacketReader.Boolean(&e, &flagBack);
        Assert.Equal((wide, four, two, (byte)1), (wideBack, fourBack, twoBack, flagBack));
        // Past the end: the readers in place turn what the field held; the one with a local gives 0.
        EnbPacketReader.Network32(&e, &fourBack);
        Assert.Equal(0x44332211u, fourBack);
        EnbPacketReader.Network32ByLocal(&e, &fourBack);
        Assert.Equal(0u, fourBack);
        e.Buffer.Destruct();
    }

    [Theory]
    [InlineData(0x7F800001u, 0x7FC00001u)]      // a signalling NaN comes out quiet
    [InlineData(0xFFA00000u, 0xFFE00000u)]
    [InlineData(0x7FC01234u, 0x7FC01234u)]
    [InlineData(0xFF800000u, 0xFF800000u)]      // infinity
    [InlineData(0x00000001u, 0x00000001u)]      // a denormal
    public void OnlyTheReaderWithALocalMovesItsValueAsAFloat(uint sent, uint got)
    {
        byte* frame = stackalloc byte[12];
        for (int i = 0; i < 8; i++) frame[4 + i] = (byte)(sent >> (24 - i % 4 * 8));
        var e = View(frame, 8);
        uint value;
        EnbPacketReader.Network32ByLocal(&e, &value);
        Assert.Equal(got, value);
        EnbPacketReader.Network32(&e, &value);
        Assert.Equal(sent, value);
    }

    [Fact]
    public void ACountedStringGoesOverAsShortLengthAndCharacters()
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, 3, 0, (byte)'a', 0, (byte)'c', 0, 0 };
        var e = View(frame, 7);
        EnbHeapString s = default;
        s.AssignManaged("old");
        EnbPacketReader.SharedString(&e, &s);
        Assert.Equal("a", s.ToString());            // up to the first 0
        Assert.Equal(5, e.Buffer.Position);
        EnbPacketReader.SharedString(&e, &s);       // length 0
        Assert.True(s.Ptr == null);
        s.AssignManaged("old");
        EnbPacketReader.SharedString(&e, &s);       // no length left: 0 as well
        Assert.True(s.Ptr == null);
        EnbPacketReader.SharedString(&e, null);
        s.Construct(0x10001, (byte)'x');
        Assert.Equal(0x10001, EnbPacketWriter.SharedStringSize(&s));
        Assert.Equal([0x483, 0x490], _lines);
        s.Destruct();
    }

    [Fact]
    public void OfALengthTheFrameDoesNotHoldWhatIsThereIsRead()
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, 4, 0, 1, 2, 3, 0, 0, 0 };
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var e = View(frame, 5);
        EnbHeapString s = default;
        EnbPacketReader.SharedString(&e, &s);       // four characters, three there
        Assert.Equal(("\x01\x02\x03", 5), (s.ToString(), e.Buffer.Position));
        s.Destruct();
        Assert.Equal(blocks, heap->GetUsedBlocks());
        byte* block = frame;
        (frame[6], frame[7]) = (0, 0);              // a block of four, one there
        e = View(frame, 5);
        EnbPacketReader.Block(&e, &block);
        Assert.Equal((frame[8], 5), (*block, e.Buffer.Position));
        EnbRetailHeap.FreeMemory(block);
        e = View(frame, 4);                         // none there
        EnbPacketReader.Block(&e, &block);
        Assert.True(block == null);
        Assert.Equal(blocks, heap->GetUsedBlocks());
        e = View(frame, 5);
        e.Buffer.Position = 1;
        Assert.Equal((4, 4, 3, 0), (EnbPacketReader.Within(&e, 4), EnbPacketReader.Within(&e, int.MaxValue), EnbPacketReader.Within(&e, 3), EnbPacketReader.Within(&e, 0)));
        Assert.Equal((1, 2, 2, 1), (EnbPacketReader.EntriesWithin(&e, 1, 2), EnbPacketReader.EntriesWithin(&e, 9, 2), EnbPacketReader.EntriesWithin(&e, int.MaxValue, 3), EnbPacketReader.EntriesWithin(&e, 9, 4)));
        Assert.Empty(_lines);
        Assert.Equal(1, e.Buffer.Position);
        Assert.Equal((0, 5), (EnbPacketReader.Within(&e, -1), e.Buffer.Position));
        e = View(frame, 0);                         // stands at -1
        Assert.Equal((0, 0, 0, 0), (EnbPacketReader.Within(&e, 0), EnbPacketReader.Within(&e, 1), EnbPacketReader.EntriesWithin(&e, 7, 1), EnbPacketReader.EntriesWithin(&e, -7, 1)));
        Assert.Equal(-1, e.Buffer.Position);
        Assert.Equal([0x4B, 0x4B], _lines);
    }

    [Fact]
    public void ABlockNeedsAWholePositiveLength()
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, 2, 0, 0, 0, 8, 9, 0, 0, 0, 0, 1, 0 };
        var e = View(frame, 12);
        byte* block;
        EnbPacketReader.Block(&e, &block);
        Assert.True(block[0] == 8 && block[1] == 9);
        EnbRetailHeap.FreeMemory(block);
        EnbPacketReader.Block(&e, &block);          // length 0
        Assert.True(block == null);
        block = frame;
        EnbPacketReader.Block(&e, &block);          // two bytes of a length
        Assert.True(block == null);
        EnbPacketReader.Block(&e, null);
        Assert.Equal([0x4DD, 0x4D1], _lines);
    }

    [Theory]
    [InlineData(8u, 1, 0x00000011u)]
    [InlineData(9u, 2, 0x00002211u)]
    [InlineData(16u, 2, 0x00002211u)]
    [InlineData(17u, 4, 0x44332211u)]
    [InlineData(33u, 4, 0x44332211u)]
    public void TheNumberOfFlagsGivesTheirBytes(uint count, int bytes, uint expected)
    {
        byte* frame = stackalloc byte[] { 0, 0, 0, 0, 0x11, 0x22, 0x33, 0x44 };
        var e = View(frame, 4);
        uint flags = 0xEEEEEEEE;
        EnbPacketReader.Flags(&e, count, &flags);
        Assert.Equal(expected, flags);
        Assert.Equal(bytes, e.Buffer.Position);
        Assert.Equal(count > 32 ? [0x47] : Array.Empty<int>(), _lines);
        byte field = 0;
        e.Buffer.Position = 0;
        EnbPacketReader.BytesIfFlag(&e, 0b100, 1, &field, 1);
        Assert.Equal(0, field);
        EnbPacketReader.BytesIfFlag(&e, 0b100, 34, &field, 1);     // the bit number counts modulo 32
        Assert.Equal(0x11, field);
    }

    [Fact]
    public void WritingReadingAndFreeingAPacketAllocatesNothingOnTheGcHeap()
    {
        Round(100);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round(1000);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private static void Round(int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            var packet = TestPacket.Make((uint)i);
            packet->Name.Construct(12, (byte)'n');
            var envelope = packet->Base.Vt->MakeEnvelope(&packet->Base);
            envelope->Buffer.Position = 0;
            uint value;
            EnbPacketReader.Bytes(envelope, &value, 4);
            EnbPacketReader.SharedString(envelope, &packet->Name);
            EnbPacketEnvelope.Delete(envelope);
            packet->Name.Destruct();
            EnbPacket.Delete(&packet->Base);
        }
    }
}
