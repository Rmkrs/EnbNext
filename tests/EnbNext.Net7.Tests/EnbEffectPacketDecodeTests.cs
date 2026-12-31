using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>How the packets of single effects, render states and damage are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbEffectPacketDecodeTests
{
    private const int Old = 0;

    public EnbEffectPacketDecodeTests() => EnbPacketTestFrame.Dirty(0xEE);

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    [Fact]
    public void AnObjectEffectWithoutFlagsHasTheDefaults()
    {
        var packet = new EnbPacketTestFrame().Byte(0).Int(7).Short(300).Make<EnbObjectEffectPacket>(0x09);
        Assert.Equal((0, 0u, 7, (short)0, (short)300, 1f, Vector3.Zero, Old), (packet->EffectId, packet->TimeStamp, packet->GameId,
            packet->Duration, packet->Effect, packet->Scale, packet->HsvShift, packet->Slot18));
        Assert.Equal(7, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnObjectEffectWithAllFlagsReadsThemInTheirOrder()
    {
        var body = new EnbPacketTestFrame().Byte(0x7F).Int(7).Short(300).Int(11, 12).Short(-1).Float(2, 0.1f, 0.2f, 0.3f);
        var packet = body.Make<EnbObjectEffectPacket>(0x09);
        Assert.Equal((11, 12u, 7, (short)-1, (short)300, 2f, new Vector3(0.1f, 0.2f, 0.3f)), (packet->EffectId, packet->TimeStamp, packet->GameId,
            packet->Duration, packet->Effect, packet->Scale, packet->HsvShift));
        Assert.Equal(body.Length - 4, Size(packet));    // retail's slip: the third number of the shift is not counted
        EnbPacket.Delete(&packet->Base);
        packet = body.Make<EnbObjectEffectPacket>(0x09, 1 + 6 + 4);
        Assert.Equal((11, 0u, (short)0, 1f, Vector3.Zero), (packet->EffectId, packet->TimeStamp, packet->Duration, packet->Scale, packet->HsvShift));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(1 << 3, 1f, 7)]
    [InlineData(1 << 3, 0.5f, 11)]
    [InlineData(1 << 3, float.NaN, 7)]
    [InlineData(1 << 4, 0.5f, 11)]
    [InlineData(1 << 5, -0.5f, 11)]
    [InlineData(1 << 6, 0.5f, 11)]
    [InlineData(1 << 6, 0f, 7)]
    public void TheSizeOfAnObjectEffectComesFromItsFields(byte flags, float value, int size)
    {
        var packet = new EnbPacketTestFrame().Byte(flags).Int(7).Short(300).Float(value).Make<EnbObjectEffectPacket>(0x09);
        Assert.Equal(size, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void APointEffectIsReadFieldByField()
    {
        var packet = new EnbPacketTestFrame().Int(11, 12).Float(1, 2, 3).Short(400, 300).Float(2, 4, 5, 6).Make<EnbPointEffectPacket>(0x0A);
        Assert.Equal((11, 12u, new Vector3(1, 2, 3), (short)400, (short)300, 2f, new Vector3(4, 5, 6), 0x28), (packet->EffectId, packet->TimeStamp,
            packet->Location, packet->Duration, packet->Effect, packet->Scale, packet->HsvShift, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheEndOfAnEffectAndTheRenderStates()
    {
        var body = new EnbPacketTestFrame().Int(5, 6, 7);
        var end = body.Make<EnbRemoveEffectPacket>(0x0F);
        Assert.Equal((5, Old, 4), (end->EffectId, end->Slot18, Size(end)));
        EnbPacket.Delete(&end->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        var init = body.Make<EnbInitRenderStatePacket>(0x2F);
        Assert.Equal((5, 6u, 7u, Old, 0xC), (init->GameId, init->RenderStateId, init->LinkId, init->Slot18, Size(init)));
        EnbPacket.Delete(&init->Base);
        foreach (short opcode in new short[] { 0x30, 0x31, 0x32 })
        {
            EnbPacketTestFrame.Dirty(0xEE);
            var state = body.Make<EnbRenderStatePacket>(opcode);
            Assert.Equal((5, 6u, Old, 8), (state->GameId, state->RenderStateId, state->Slot18, Size(state)));
            EnbPacket.Delete(&state->Base);
        }
    }

    [Fact]
    public void ADamageIsReadFieldByField()
    {
        var body = new EnbPacketTestFrame().Float(120.5f, 0.75f).Int(1, 2, 3, 4);
        var packet = body.Make<EnbDamagePacket>(0x64);
        Assert.Equal((120.5f, 0.75f, 1, 2, 3, 4, 0x18), (packet->Damage, packet->Modifier, packet->Type, packet->Inflicted, packet->Source, packet->Victim, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbDamagePacket>(0x64, 12);
        Assert.Equal((1, Old, Old, Old), (packet->Type, packet->Inflicted, packet->Source, packet->Victim));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x09)]
    [InlineData(0x0A)]
    [InlineData(0x0F)]
    [InlineData(0x2F)]
    [InlineData(0x30)]
    [InlineData(0x31)]
    [InlineData(0x32)]
    [InlineData(0x64)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
        => new EnbPacketTestFrame().Byte(0x7F).Int(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11).EveryLengthLeavesBothHeapsAsTheyWere(opcode);
}
