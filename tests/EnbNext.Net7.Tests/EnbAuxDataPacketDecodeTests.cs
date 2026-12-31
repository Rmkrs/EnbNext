using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the data of objects and items and the relationships are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataPacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbAuxDataPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Theory]
    [InlineData(0x1B)]
    [InlineData(0x1C)]
    public void AuxDataIsAnIdAndACountedBlock(short opcode)
    {
        var packet = new EnbPacketTestFrame().Int(7).Short(5).Byte(1, 2, 3, 4, 5, 6).Make<EnbAuxDataPacket>(opcode);
        Assert.Equal((7, (short)5, Old, 11), (packet->GameId, packet->DataSize, packet->Slot18, Size(packet)));
        Assert.Equal([1, 2, 3, 4, 5, 0xEE], new ReadOnlySpan<byte>(packet->Data, 6).ToArray());
        Assert.True(packet->Base.Vt == (opcode == 0x1B ? EnbAuxDataPacket.Table : EnbAuxDataPacket.PlayerVarTable));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(11)]        // as the server says it: with the 6 bytes in front of the data
    [InlineData(0x7FFF)]
    public void AuxDataLongerThanItsFrameIsWhatTheFrameHas(short length)
    {
        var packet = new EnbPacketTestFrame().Int(7).Short(length).Byte(1, 2, 3, 4, 5).Make<EnbAuxDataPacket>(0x1B);
        Assert.Equal((7, (short)5, 11), (packet->GameId, packet->DataSize, Size(packet)));
        Assert.Equal([1, 2, 3, 4, 5], new ReadOnlySpan<byte>(packet->Data, 5).ToArray());
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(short.MinValue, 5)]
    [InlineData(6, 0)]
    public void AuxDataOfANegativeLengthOrWithoutAByteHasNoBlock(short length, int there)
    {
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Int(7).Short(length).Byte(new byte[there]).Make<EnbAuxDataPacket>(0x1B);
        Assert.Equal((7, (short)0, 6, blocks + 1), (packet->GameId, packet->DataSize, Size(packet), EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
        Assert.True(packet->Data == null);
        Assert.Equal(length < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ARelationshipKeepsItsDefaultsForWhatIsMissing()
    {
        var body = new EnbPacketTestFrame().Net(0x01020304).Int(3).Byte(200);
        var packet = body.Make<EnbRelationshipPacket>(0x89);
        Assert.Equal((0x01020304u, 3, (byte)200, -63, -1, 9), (packet->GameId, packet->Reaction, packet->IsAttacking, packet->Slot1C, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbRelationshipPacket>(0x89, 4);
        Assert.Equal((0x01020304u, 1, (byte)0), (packet->GameId, packet->Reaction, packet->IsAttacking));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ReactionsAreCountedInNetworkOrderAndEndWithTheFrame()
    {
        var body = new EnbPacketTestFrame().Net(3, 11).Int(4).Net(12).Int(5).Net(13).Int(6);
        var packet = body.Make<EnbReactionUpdatePacket>(0x8A);
        Assert.Equal([(11u, 4), (12u, 5), (13u, 6)], Entries(packet));
        Assert.Equal((body.Length, 4, Old), (Size(packet), packet->Updates.End - packet->Updates.First, packet->Slot1C));       // the room doubles
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbReactionUpdatePacket>(0x8A, 16);
        Assert.Equal([(11u, 4), (12u, 4)], Entries(packet));        // the second one came without its number
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(-1, 11).Make<EnbReactionUpdatePacket>(0x8A);  // the count has no sign
        Assert.Equal([(11u, 1)], Entries(packet));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Net(0, 11, 12).Make<EnbReactionUpdatePacket>(0x8A);
        Assert.Equal((0, 4), (packet->Updates.Count, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    private static (uint, int)[] Entries(EnbReactionUpdatePacket* packet)
    {
        var all = new (uint, int)[packet->Updates.Count];
        for (int i = 0; i < all.Length; i++) all[i] = (packet->Updates.First[i].GameId, packet->Updates.First[i].Reaction);
        return all;
    }

    [Fact]
    public void AttackersHaveOneStateForAll()
    {
        var body = new EnbPacketTestFrame().Byte(9).Net(3, 11, 12, 13);
        var packet = body.Make<EnbAttackingUpdatePacket>(0x8B);
        Assert.Equal((9, body.Length, Old), (packet->IsAttacking, Size(packet), packet->Slot1C));
        Assert.Equal([11u, 12u, 13u], new ReadOnlySpan<uint>(packet->GameIds.First, packet->GameIds.Count).ToArray());
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbAttackingUpdatePacket>(0x8B, 13);
        Assert.Equal(2, packet->GameIds.Count);
        EnbPacket.Delete(&packet->Base);
    }

    // Two effects in the first list, none in the second.
    private static EnbPacketTestFrame Effects(EnbPacketTestFrame body) => body.Net(2)
        .Shared("shield").Shared("adds %1").Shared("tip").Net(2).NetFloat(1.5f, 2.5f).Net(1).NetFloat(3.5f).Int(21, 22)
        .Shared("").Shared("b").Shared("").Net(0).Net(3).NetFloat(4, 5, 6).Int(23, 24)
        .Net(-5000).NetFloat(0.25f).Net(31, 32)
        .Net(0);

    private static EnbPacketTestFrame Item() => Effects(new EnbPacketTestFrame().Net(1001).Int(1002, 1003, 1004)
            .Byte(4).Int(2, 77).Int(0).Float(1.25f).Int(1).Short(6).Text("Laser").Int(37).Float(9))
        .NetShort(41, -42, 43).Net(51, 52, 53).Int(54).Shared("Name").Shared("Description").Shared("Maker");

    [Fact]
    public void AnItemIsReadFieldByField()
    {
        var packet = Item().Make<EnbItemBasePacket>(0x25);
        Assert.Equal((Old, 1001u, 1002, 1003, 1004), (packet->Slot18, packet->ItemId, packet->Field14, packet->Field18, packet->ItemType));
        Assert.Equal(((short)41, (short)-42, (short)43, 51, 52, 53, 54), (packet->Field58, packet->Field5A, packet->Field5C, packet->Field50, packet->Field54,
            packet->Field60, packet->Field64));
        Assert.Equal(("Name", "Description", "Maker"), (packet->Name.ToString(), packet->Text30.ToString(), packet->Text40.ToString()));
        Assert.Equal(Item().Length, Size(packet));

        var info = packet->Info;
        Assert.Equal((1, 4, 4), (info->Counted.RefCount, info->Fields.Count, info->Fields.End - info->Fields.First));
        var fields = info->Fields.First;
        Assert.Equal((2, 77, 0, 1.25f), (fields[0].Field, fields[0].Number, fields[1].Field, BitConverter.Int32BitsToSingle(fields[1].Number)));
        Assert.Equal((1, "Laser", 37, 9f), (fields[2].Field, System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)fields[2].Text), fields[3].Field,
            BitConverter.Int32BitsToSingle(fields[3].Number)));
        var index = new byte[EnbItemInfo.FieldCount];
        Array.Fill(index, (byte)0xFF);
        (index[2], index[0], index[1], index[37]) = (0, 1, 2, 3);
        Assert.Equal(index, new ReadOnlySpan<byte>(info->FieldIndex, EnbItemInfo.FieldCount).ToArray());

        ref var list = ref info->Effects40;
        Assert.Equal((2, -5000L, 0.25f, 31, 32), (list.Effects.Count, list.Time, list.Field18, list.Field1C, list.Field20));
        var effect = list.Effects.First;
        Assert.Equal(("shield", "adds %1", "tip", 21, 22), (effect->Text00.ToString(), effect->Text10.ToString(), effect->Text20.ToString(), effect->Field50, effect->Field54));
        Assert.Equal([1.5f, 2.5f], new ReadOnlySpan<float>(effect->Values30.First, effect->Values30.Count).ToArray());
        Assert.Equal([3.5f], new ReadOnlySpan<float>(effect->Values40.First, effect->Values40.Count).ToArray());
        effect++;
        Assert.Equal(("", "b", "", 23, 24, 0), (effect->Text00.ToString(), effect->Text10.ToString(), effect->Text20.ToString(), effect->Field50, effect->Field54, effect->Values30.Count));
        Assert.Equal([4f, 5f, 6f], new ReadOnlySpan<float>(effect->Values40.First, effect->Values40.Count).ToArray());
        Assert.Equal((0, 0L, 0f, 0, 0), (info->Effects68.Effects.Count, info->Effects68.Time, info->Effects68.Field18, info->Effects68.Field1C, info->Effects68.Field20));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheSecondListOfEffectsIsItsOwn()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        var body = Effects(new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(0).Net(0));
        var packet = body.Make<EnbItemBasePacket>(0x25);
        Assert.Equal((0, 2, 31), (packet->Info->Effects40.Effects.Count, packet->Info->Effects68.Effects.Count, packet->Info->Effects68.Field1C));
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void AListThatIsReadAgainHoldsTheNewEffectsOnly()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        EnbItemEffectList list = default;
        list.Construct();
        byte* frame = stackalloc byte[256];
        for (int round = 0; round < 3; round++)
        {
            // One effect: a text, no numbers, two words; then the four numbers of the list.
            new Span<byte>(frame, 256).Clear();
            byte[] body = [0, 0, 0, 1, 3, 0, (byte)'a', (byte)'b', (byte)('0' + round), 0, 0, 0, 0, .. new byte[4 + 4 + 8 + 16]];
            body.CopyTo(new Span<byte>(frame + 4, 200));
            *(short*)frame = (short)(body.Length + 4);
            var from = EnbPacketFactory.View(frame);
            list.Read(&from);
            Assert.Equal((1, body.Length), (list.Effects.Count, from.Buffer.Position));
            Assert.Equal("ab" + round, list.Effects.First->Text00.ToString());
        }
        list.Effects.Destruct(&EnbItemEffect.Destruct);
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void AnItemStaysForTheOneWhoSharesItsInfo()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        var packet = Item().Make<EnbItemBasePacket>(0x25);
        var info = packet->Info;
        EnbHeapRefCountClass.AddRef(&info->Counted);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal((1, 4), (info->Counted.RefCount, info->Fields.Count));
        EnbHeapRefCountClass.ReleaseRef(&info->Counted);
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void AFieldThatDoesNotExistIsReportedAndLeftOut()
    {
        var packet = new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(3).Int(38).Int(-1).Int(2, 77).Net(0, 0).Make<EnbItemBasePacket>(0x25);
        Assert.Equal((1, 2, 77, 0), (packet->Info->Fields.Count, packet->Info->Fields.First->Field, packet->Info->Fields.First->Number, packet->Info->FieldIndex[2]));
        Assert.Equal([0x143, 0x143], _lines);
        Assert.Equal(3, packet->Info->Fields.End - packet->Info->Fields.First);       // room for as many as the count says, at once
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x7FFF, "Laser")]
    [InlineData(-2, "")]
    public void ATextLongerThanItsFrameTakesTheRestAndANegativeOneIsEmpty(short length, string read)
    {
        var packet = new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(2).Int(1).Short(length).Text("Laser").Make<EnbItemBasePacket>(0x25);
        Assert.Equal((1, read), (packet->Info->Fields.Count, System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)packet->Info->Fields.First->Text)));
        Assert.Equal(((short)0, Old, 0, Old), (packet->Field58, packet->Field50, packet->Field60, packet->Field64));     // nothing left for them
        Assert.Equal(length < 0 ? [0x4B] : [], _lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnItemWhoseFirstFieldIsATextLeavesNothing()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(2).Int(1).Short(6).Text("Laser").Int(11).Short(6).Text("Maker").Net(0, 0).Make<EnbItemBasePacket>(0x25);
        Assert.Equal(2, packet->Info->Fields.Count);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void AnItemThatEndsBeforeItsEffectsHasNone()
    {
        var packet = new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(1).Int(2, 77).Make<EnbItemBasePacket>(0x25);
        foreach (var list in new[] { packet->Info->Effects40, packet->Info->Effects68 })
            Assert.Equal((0, 0L, 0f, 0, 0), (list.Effects.Count, list.Time, list.Field18, list.Field1C, list.Field20));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ATextWithoutItsClosing0GetsOne()
    {
        var packet = new EnbPacketTestFrame().Net(1).Int(2, 3, 4).Byte(1).Int(27).Short(3).Chars("abc").Net(0, 0).Make<EnbItemBasePacket>(0x25);
        Assert.Equal([(byte)'a', (byte)'b', (byte)'c', 0], new ReadOnlySpan<byte>(packet->Info->Fields.First->Text, 4).ToArray());
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheKindsOfTheFieldsAreRetails()
        => Assert.Equal("24111111122414111111221212241111112122", string.Concat(EnbItemInfo.FieldTypes.ToArray()));     // 0083F320

    [Theory]
    [InlineData(0x1B)]
    [InlineData(0x1C)]
    [InlineData(0x25)]
    [InlineData(0x89)]
    [InlineData(0x8A)]
    [InlineData(0x8B)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x25 => Item(),
            0x8B => new EnbPacketTestFrame().Byte(1).Net(5, 1, 2, 3, 4, 5),
            0x8A => new EnbPacketTestFrame().Net(5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10),
            _ => new EnbPacketTestFrame().Int(1).Short(30).Byte(new byte[30]),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
