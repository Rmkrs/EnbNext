using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the parameters of a sector, the client's mode, the starbase, the camera and the end of a logoff are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbModePacketDecodeTests : IDisposable
{
    private const uint Old = 0;
    // An empty body: retail's position is one before it, so the first read gets the last byte of the header.
    private const uint OldBehindHeader = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbModePacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        Assert.Empty(_lines);
    }

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static EnbPacketTestFrame Parameters() => new EnbPacketTestFrame().Float(1, 2).Float(3, 4).Float(5, 6).Float(7, 8).Int(9).Byte(10, 11, 12)
        .Float(13, 14, 15).Byte(16).Float(17, 18, 19).Short(20).Int(21);

    [Fact]
    public void TheParametersOfASectorAreReadFieldByField()
    {
        var packet = Parameters().Make<EnbServerParametersPacket>(0x42);
        Assert.Equal((1f, 2f, 3f, 4f, 5f, 6f, 7f), (packet->ZBandMin, packet->ZBandMax, packet->XMin, packet->YMin, packet->XMax, packet->YMax, packet->FogNear));
        Assert.Equal((8f, 9, (byte)10, (byte)11, (byte)12), (packet->FogFar, packet->DebrisMode, packet->LightBackdrop, packet->FogBackdrop, packet->SwapBackdrop));
        Assert.Equal((13f, 14f, 15f, (byte)16), (packet->BackdropFogNear, packet->BackdropFogFar, packet->MaxTilt, packet->AutoLevel));
        Assert.Equal((17f, 18f, 19f, (short)20, 21u), (packet->ImpulseRate, packet->DecayVelocity, packet->DecaySpin, packet->BackdropBaseAsset, packet->SectorNum));
        Assert.Equal((0x46, 0x46), (Parameters().Length, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void WhatAShortFrameOfParametersLeavesOutIsWhatTheBlockHeld()
    {
        var packet = Parameters().Make<EnbServerParametersPacket>(0x42, 0x46 - 5);     // one byte of the base asset
        Assert.Equal((19f, (short)0x14, Old), (packet->DecaySpin, packet->BackdropBaseAsset, packet->SectorNum));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbServerParametersPacket>(0x42);
        Assert.Equal((OldBehindHeader, Old, (byte)0), (BitConverter.SingleToUInt32Bits(packet->ZBandMin), BitConverter.SingleToUInt32Bits(packet->ZBandMax), packet->AutoLevel));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AModeIsTheSecondOfTwoNumbers()
    {
        var packet = new EnbPacketTestFrame().Int(5, 6).Make<EnbModeChangePacket>(0x4C);
        Assert.Equal((5, 6, 8), (packet->Field0C, packet->Mode, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Int(5, 6).Make<EnbModeChangePacket>(0x4C, 4);
        Assert.Equal((5, Old), (packet->Field0C, (uint)packet->Mode));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AStarbaseIsSetWithAnActionAndAWayOut()
    {
        var packet = new EnbPacketTestFrame().Int(5).Byte(6, 7).Make<EnbStarbaseSetPacket>(0x4F);
        Assert.Equal((5, (byte)6, (byte)7, 6), (packet->StarbaseId, packet->Action, packet->ExitMode, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Int(5).Byte(6, 7).Make<EnbStarbaseSetPacket>(0x4F, 5);
        Assert.Equal((5, (byte)6, (byte)0), (packet->StarbaseId, packet->Action, packet->ExitMode));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ATowHasThreeStarbasesAndThenTheirCosts()
    {
        var body = new EnbPacketTestFrame().Int(1, 2, 3, 4, 5, 6);
        var packet = body.Make<EnbStarbaseTowPacket>(0x50);
        Assert.Equal([1, 2, 3], new ReadOnlySpan<int>(packet->StarbaseIds, 3).ToArray());
        Assert.Equal([4, 5, 6], new ReadOnlySpan<int>(packet->TowCosts, 3).ToArray());
        Assert.Equal(0x18, Size(packet));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbStarbaseTowPacket>(0x50, 16);
        Assert.Equal([3, 4, unchecked((int)Old)], new ReadOnlySpan<int>(&packet->StarbaseIds[2], 3).ToArray());
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void ACameraMessageComesInNetworkOrder()
    {
        var packet = new EnbPacketTestFrame().Net(5, 6).Make<EnbCameraControlPacket>(0x92);
        Assert.Equal((5u, 6u, 8), (packet->Message, packet->GameId, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Net(5, 6).Make<EnbCameraControlPacket>(0x92, 4);
        Assert.Equal((5u, 0u), (packet->Message, packet->GameId));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Make<EnbCameraControlPacket>(0x92);
        Assert.Equal((0x00FFFFFFu, 0u), (packet->Message, packet->GameId));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheEndOfALogoffHasNothingInIt()
    {
        var packet = new EnbPacketTestFrame().Int(5).Make<EnbLogoffConfirmationPacket>(0xBA);
        Assert.Equal(0, Size(packet));
        Assert.True(packet->Base.Vt == EnbLogoffConfirmationPacket.Table);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x42)]
    [InlineData(0x4C)]
    [InlineData(0x4F)]
    [InlineData(0x50)]
    [InlineData(0x92)]
    [InlineData(0xBA)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode) => Parameters().EveryLengthLeavesBothHeapsAsTheyWere(opcode);
}
