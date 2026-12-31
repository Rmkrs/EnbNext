using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the linked effects, the decals and the colours of an object are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLinkedEffectPacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;

    public EnbLinkedEffectPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = null;
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static string[] Names(EnbBoneNameChain* chain)
    {
        var names = new string[chain->Names.Count];
        for (int i = 0; i < names.Length; i++) names[i] = chain->Names.First[i].ToString();
        return names;
    }

    [Theory]
    [InlineData("", new string[0], "")]
    [InlineData("root", new[] { "root" }, "root")]
    [InlineData("root/arm/hand", new[] { "root", "arm", "hand" }, "root/arm/hand")]
    [InlineData("root/arm/", new[] { "root", "arm" }, "root/arm")]          // none behind a separator at the end
    [InlineData("/root", new[] { "", "root" }, "/root")]
    [InlineData("a//b", new[] { "a", "", "b" }, "a//b")]
    [InlineData("/", new[] { "" }, "")]
    public void AChainIsATextWithSlashes(string text, string[] names, string again)
    {
        EnbBoneNameChain chain = default;
        chain.Construct();
        EnbHeapString from = default, to = default;
        from.AssignManaged("old/names/first/of/five");
        chain.Assign(in from);
        from.AssignManaged(text);
        chain.Assign(in from);
        Assert.Equal(names, Names(&chain));
        chain.ToText(&to);
        Assert.Equal(again, to.ToString());
        to.Destruct();
        from.Destruct();
        chain.Destruct();
        // The managed split the effects use gives the same names.
        var managed = new EnbStdVector<string>();
        EnbLegoFactory.Split(managed, text, "/");
        Assert.Equal(names, Enumerable.Range(0, managed.Count).Select(i => managed[i]));
    }

    [Fact]
    public void AnObjectToObjectEffectWithoutFlagsHasTheDefaults()
    {
        var body = new EnbPacketTestFrame().Short(0).Int(1, 2).Short(300).Text("root/arm");
        var packet = body.Make<EnbObjectToObjectEffectPacket>(0x0B);
        Assert.Equal((0, 0u, 1, 2, (short)0, (short)300, (short)0, (short)0, false), (packet->EffectId, packet->TimeStamp, packet->SourceId, packet->TargetId,
            packet->Duration, packet->Effect, packet->Field34, packet->Field36, packet->OutsideTargetRadius));
        Assert.Equal((Vector3.Zero, 1f, Vector3.Zero, 1f, Old), (packet->TargetOffset, packet->Scale, packet->HsvShift, packet->Speedup, packet->Slot18));
        Assert.Equal(["root", "arm"], Names(&packet->Bones));
        Assert.Equal(body.Length, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnObjectToObjectEffectWithAllFlagsReadsTheOffsetBeforeTheTwoShorts()
    {
        var body = new EnbPacketTestFrame().Short(0xFFF).Int(1, 2).Short(300).Text("").Int(11, 12).Short(400).Float(1, 2, 3).Short(5, 6).Float(2, 7, 8, 9, 0.5f);
        var packet = body.Make<EnbObjectToObjectEffectPacket>(0x0B);
        Assert.Equal((11, 12u, (short)400, new Vector3(1, 2, 3), (short)5, (short)6, true), (packet->EffectId, packet->TimeStamp, packet->Duration,
            packet->TargetOffset, packet->Field34, packet->Field36, packet->OutsideTargetRadius));
        Assert.Equal((2f, new Vector3(7, 8, 9), 0.5f, 0), (packet->Scale, packet->HsvShift, packet->Speedup, packet->Bones.Names.Count));
        Assert.Equal(body.Length, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheSizeOfAnObjectToObjectEffectComesFromItsFields()
    {
        // Every field is there and holds its default: only the parts that are always there count, and flag 5 has no bytes.
        var packet = new EnbPacketTestFrame().Short(0xFFF).Int(1, 2).Short(300).Text("a/").Int(0, 0).Short(0).Float(0, 0, 0).Short(0, 0).Float(1, 0, 0, 0, 1)
            .Make<EnbObjectToObjectEffectPacket>(0x0B);
        Assert.Equal(2 + 10 + 2, Size(packet));     // the chain is written without the separator at the end
        packet->TargetOffset.Z = 1;
        packet->HsvShift.Z = float.NaN;             // retail's comparison: does not differ
        Assert.Equal(2 + 10 + 2 + 12, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    private static EnbPacketTestFrame ToEffect() => new EnbPacketTestFrame().Int(1, 2, 3).Text("a/b").Int(4).Short(5, 6).Float(7, 8, 9).Short(10, 11)
        .Float(12, 13, 14, 15, 16);

    [Fact]
    public void AnObjectToEffectEffectIsReadFieldByField()
    {
        var packet = ToEffect().Make<EnbObjectToEffectEffectPacket>(0x0C);
        Assert.Equal((1, 2u, 3, 4, (short)5, (short)6, new Vector3(7, 8, 9), (short)10, (short)11), (packet->EffectId, packet->TimeStamp, packet->SourceId,
            packet->TargetId, packet->Duration, packet->Effect, packet->TargetOffset, packet->Field34, packet->Field36));
        Assert.Equal((12f, new Vector3(13, 14, 15), 16f, Old, ToEffect().Length), (packet->Scale, packet->HsvShift, packet->Speedup, packet->Slot18, Size(packet)));
        Assert.Equal(["a", "b"], Names(&packet->Bones));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = ToEffect().Make<EnbObjectToEffectEffectPacket>(0x0C, 12 + 4 + 4);
        Assert.Equal((4, (short)0, Old), (packet->TargetId, packet->Duration, BitConverter.SingleToInt32Bits(packet->Speedup)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnObjectToPointEffectIsReadFieldByField()
    {
        var body = new EnbPacketTestFrame().Int(1, 2, 3).Text("a").Float(4, 5, 6).Short(7, 8).Float(9, 10, 11, 12, 13);
        var packet = body.Make<EnbObjectToPointEffectPacket>(0x0D);
        Assert.Equal((1, 2u, 3, new Vector3(4, 5, 6), (short)7, (short)8, 9f, new Vector3(10, 11, 12), 13f), (packet->EffectId, packet->TimeStamp,
            packet->SourceId, packet->TargetPoint, packet->Duration, packet->Effect, packet->Scale, packet->HsvShift, packet->Speedup));
        Assert.Equal((Old, body.Length), (packet->Slot18, Size(packet)));
        Assert.Equal(["a"], Names(&packet->Bones));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ADurationLinkedEffectIsReadFieldByField()
    {
        var body = new EnbPacketTestFrame().Int(1, 2, 3).Text("a").Int(4).Short(5, 6).Float(7, 8, 9).Short(10, 11).Byte(200).Float(12, 13, 14, 15, 16);
        var packet = body.Make<EnbDurationLinkedEffectPacket>(0x0E);
        Assert.Equal((1, 2u, 3, 4, (short)5, (short)6), (packet->EffectId, packet->TimeStamp, packet->SourceId, packet->TargetId, packet->DurationEffect, packet->Effect));
        Assert.Equal((new Vector3(7, 8, 9), (short)10, (short)11, (byte)200, 12f, new Vector3(13, 14, 15), 16f), (packet->TargetOffset, packet->Field34,
            packet->Field36, packet->OutsideTargetRadius, packet->Scale, packet->HsvShift, packet->Speedup));
        Assert.Equal((Old, body.Length), (packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void DecalsAreCountedAndTheLastOneIsRepeatedPastTheFrame()
    {
        var body = new EnbPacketTestFrame().Int(7).Short(3).Int(1, 2).Float(3, 4, 5, 6).Int(11);
        var packet = body.Make<EnbDecalPacket>(0x10);
        Assert.Equal((7, 3, 3 * 0x18 + 6, Old), (packet->GameId, packet->Decals.Count, Size(packet), packet->Slot18));
        var decals = packet->Decals.First;
        Assert.Equal((1, 2, new Vector4(3, 4, 5, 6)), (decals[0].Field00, decals[0].Field04, decals[0].Field08));
        Assert.Equal((11, 2, new Vector4(3, 4, 5, 6)), (decals[1].Field00, decals[1].Field04, decals[1].Field08));      // only its first number came
        Assert.Equal((11, 2, new Vector4(3, 4, 5, 6)), (decals[2].Field00, decals[2].Field04, decals[2].Field08));
        Assert.Equal(3, packet->Decals.End - packet->Decals.First);         // room for exactly the count
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbDecalPacket>(0x10, 6);
        Assert.Equal((3, 0, 0), (packet->Decals.Count, packet->Decals.First[2].Field00, packet->Decals.First[2].Field04));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ColoursAreTwoPairsInEachEntry()
    {
        var body = new EnbPacketTestFrame().Int(7).Short(2).Int(1).Float(2, 3, 4).Int(5).Float(6, 7, 8).Int(9).Float(10, 11, 12).Int(13).Float(14, 15, 16);
        var packet = body.Make<EnbColorizationPacket>(0x11);
        Assert.Equal((7, 2, body.Length, Old), (packet->GameId, packet->Regions.Count, Size(packet), packet->Slot18));
        var regions = packet->Regions.First;
        Assert.Equal((1, new Vector3(2, 3, 4), 5, new Vector3(6, 7, 8)), (regions[0].Field00, regions[0].Field04, regions[0].Field10, regions[0].Field14));
        Assert.Equal((9, new Vector3(10, 11, 12), 13, new Vector3(14, 15, 16)), (regions[1].Field00, regions[1].Field04, regions[1].Field10, regions[1].Field14));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x10)]
    [InlineData(0x11)]
    public void ANegativeCountHasNoEntries(short opcode)
    {
        var packet = new EnbPacketTestFrame().Int(7).Short(-5).Int(1, 2, 3, 4, 5, 6, 7, 8).Make(opcode);
        Assert.Equal(6, Size(packet));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void TheSizeOfALinkedEffectLeavesTheHeapAsItWas()
    {
        var packet = new EnbPacketTestFrame().Short(0).Int(1, 2).Short(300).Text("root/a_name_that_is_longer_than_the_first_room_of_a_text").Make(0x0B);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks(), bytes = heap->GetUsedBytes();
        for (int i = 0; i < 20; i++) Size(packet);
        Assert.Equal((blocks, bytes), (heap->GetUsedBlocks(), heap->GetUsedBytes()));
        EnbPacket.Delete(packet);
    }

    [Fact]
    public void RoomIsMadeOnlyWhenThereIsLessAndTheOldBlockGoesBack()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        EnbHeapVector<int> vector = default;
        for (int i = 0; i < 3; i++) vector.Append(&i);
        int* block = vector.First;
        vector.Reserve(4);
        Assert.True(vector.First == block);             // there is room for exactly four
        vector.Reserve(9);
        Assert.Equal((3, 9), (vector.Count, vector.End - vector.First));
        Assert.Equal([0, 1, 2], new ReadOnlySpan<int>(vector.First, 3).ToArray());
        Assert.Equal(before + 1, heap->GetUsedBlocks());
        vector.Destruct();
        vector.Reserve(-2);                             // compared as unsigned: a block of no bytes
        Assert.Equal((0, -2), (vector.Count, vector.End - vector.First));
        Assert.Equal(before + 1, heap->GetUsedBlocks());
        vector.Destruct();
        Assert.Equal(before, heap->GetUsedBlocks());
    }

    [Fact]
    public void ANameDecalHas32BytesAsTheyCome()
    {
        string name = new('n', 32);
        var body = new EnbPacketTestFrame().Int(7).Chars(name).Float(1, 2, 3);
        var packet = body.Make<EnbNameDecalPacket>(0xB2);
        Assert.Equal((7, name, new Vector3(1, 2, 3), Old, 0x30), (packet->GameId, Encoding.Latin1.GetString(packet->Name, 0x20), packet->Rgb, packet->Slot18, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x0B)]
    [InlineData(0x0C)]
    [InlineData(0x0D)]
    [InlineData(0x0E)]
    [InlineData(0x10)]
    [InlineData(0x11)]
    [InlineData(0xB2)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        var body = new EnbPacketTestFrame();
        if (opcode == 0x0B) body.Short(0xFFF).Int(1, 2).Short(3);
        else if (opcode is 0x10 or 0x11) body.Int(1).Short(4);
        else body.Int(1, 2, 3);
        body.Text("a/bone/name/that/is/longer/than_thirty_one_characters_of_the_first_room/");
        for (int i = 0; i < 10; i++) body.Int(i);
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
