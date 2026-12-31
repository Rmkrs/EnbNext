using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the packets that move objects are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPositionPacketDecodeTests : IDisposable
{
    private const int Old = 0;

    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbPositionPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);

    private static EnbPacketTestFrame Simple() => new EnbPacketTestFrame().Int(7, 123456).Float(1, 2, 3, 0.1f, 0.2f, 0.3f, 0.9f, 10, 20, 30);

    [Fact]
    public void ASimplePositionIsReadFieldByField()
    {
        var packet = Simple().Make<EnbSimplePositionPacket>(0x08);
        Assert.Equal((7, 123456u, new Vector3(1, 2, 3), new Quaternion(0.1f, 0.2f, 0.3f, 0.9f), new Vector3(10, 20, 30)),
            (packet->GameId, packet->TimeStamp, packet->Position, packet->Orientation, packet->Velocity));
        Assert.Equal((Old, Old, 0x30), (packet->Slot18, packet->Slot1C, Size(packet)));
        Assert.Empty(_lines);
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0, 0x5F)]
    [InlineData(2, 0x5F)]
    [InlineData(3, 0x60)]
    [InlineData(6, 0x60)]
    [InlineData(7, 0x61)]
    [InlineData(9, 0x61)]
    public void ANumberThatIsNotFiniteIsReportedOncePerField(int at, int line)
    {
        foreach (float bad in new[] { float.NaN, float.NegativeInfinity })
        {
            _lines.Clear();
            float[] numbers = [1, 2, 3, 0, 0, 0, 1, 4, 5, 6];
            numbers[at] = bad;
            var packet = new EnbPacketTestFrame().Int(7, 8).Float(numbers).Make<EnbSimplePositionPacket>(0x08);
            Assert.Equal([line], _lines);
            Assert.Equal(BitConverter.SingleToInt32Bits(bad), ((int*)&packet->Position)[at]);
            EnbPacket.Delete(&packet->Base);
        }
    }

    [Fact]
    public void AComponentPositionIsASimpleOneWithFourFieldsMore()
    {
        var body = Simple().Float(0.5f, 90f).Int(11, 12);
        var packet = body.Make<EnbComponentPositionPacket>(0x46);
        Assert.Equal((7, new Vector3(10, 20, 30), 0.5f, 90f, 11, 12, 0x40),
            (packet->Simple.GameId, packet->Simple.Velocity, packet->ImpartedDecay, packet->TractorSpeed, packet->TractorId, packet->TractorEffectId, Size(packet)));
        EnbPacket.Delete((EnbPacket*)packet);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbComponentPositionPacket>(0x46, 0x34);
        Assert.Equal((0.5f, Old, Old), (packet->ImpartedDecay, BitConverter.SingleToInt32Bits(packet->TractorSpeed), packet->TractorId));
        EnbPacket.Delete((EnbPacket*)packet);
        packet = new EnbPacketTestFrame().Int(7, 8).Float(float.NaN, 0, 0, 0, 0, 0, 1, 0, 0, 0).Make<EnbComponentPositionPacket>(0x46);
        Assert.Equal([0x5F], _lines);       // the checks are those of 0x08
        EnbPacket.Delete((EnbPacket*)packet);
    }

    // The part of 0x3E that is always there: flags, id, time, position, orientation, movement.
    private static EnbPacketTestFrame Advanced(short flags) => new EnbPacketTestFrame().Short(flags).Int(7, 99).Float(1, 2, 3, 0, 0, 0, 1).Int(55);

    [Fact]
    public void AnAdvancedPositionWithoutFlagsHasTheDefaults()
    {
        var packet = Advanced(0).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal((7, 99u, new Vector3(1, 2, 3), Quaternion.Identity, 55u),
            (packet->GameId, packet->TimeStamp, packet->Position, packet->Orientation, packet->MovementId));
        Assert.Equal((0f, 0f, 0f, 0f, -MathF.PI, 0f, -1000f), (packet->CurrentSpeed, packet->SetSpeed, packet->Acceleration, packet->RotY,
            packet->DesiredY, packet->RotZ, packet->DesiredZ));
        Assert.Equal((Vector3.Zero, 0f, 0f, 0f, 500u, 0, 0), (packet->ImpartedVelocity, packet->ImpartedSpin, packet->ImpartedRoll,
            packet->ImpartedPitch, packet->UpdatePeriod, packet->Slot18, packet->Slot1C));
        Assert.Equal(0x2A, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAdvancedPositionWithAllFlagsReadsThemInTheirOrder()
    {
        var body = Advanced(0x1FF).Float(10, 20, 30, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10).Int(250);
        var packet = body.Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal((10f, 20f, 30f, 1f, 2f, 3f, 4f), (packet->CurrentSpeed, packet->SetSpeed, packet->Acceleration, packet->RotY,
            packet->DesiredY, packet->RotZ, packet->DesiredZ));
        Assert.Equal((new Vector3(5, 6, 7), 8f, 9f, 10f, 250u), (packet->ImpartedVelocity, packet->ImpartedSpin, packet->ImpartedRoll,
            packet->ImpartedPitch, packet->UpdatePeriod));
        Assert.Equal(body.Length, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void WithoutTheirFlagsTheWantedValuesFollowTheOthers()
    {
        // Flags 0, 3 and 5: the speed, a turn to the right and one down.
        var packet = Advanced(0b101001).Float(80, 0.5f, -0.5f).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal((80f, 80f, 0.5f, MathF.PI, -0.5f, -1000f), (packet->CurrentSpeed, packet->SetSpeed, packet->RotY, packet->DesiredY,
            packet->RotZ, packet->DesiredZ));
        Assert.Equal(0x2A + 12, Size(packet));
        EnbPacket.Delete(&packet->Base);
        packet = Advanced(0b101000).Float(-0.5f, 0.5f).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal((-MathF.PI, 1000f, 0x2A + 8), (packet->DesiredY, packet->DesiredZ, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0b000000010, 0f, 0x2A)]                 // a set speed that is the current one is not written again
    [InlineData(0b000000010, 0.00005f, 0x2A)]
    [InlineData(0b000000010, 0.001f, 0x2E)]
    [InlineData(0b000000100, 5f, 0x2A)]                 // an acceleration counts only with a speed to reach
    [InlineData(0b000001000, 0.0000001f, 0x2A)]
    [InlineData(0b000001000, float.NaN, 0x2E)]          // retail's comparisons: a turn that is no number counts
    [InlineData(0b000010000, 2f, 0x2A)]                 // a wanted turn without a turn does not
    [InlineData(0b000000001, float.NaN, 0x2A)]          // a speed that is no number does not
    [InlineData(0b100000000, 0f, 0x2E)]
    public void TheSizeIsThatOfThePacketWrittenAgain(short flags, float value, int size)
    {
        var packet = Advanced(flags).Float(value).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal(size, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void EachOfTheSixImpartedNumbersBringsAllSix()
    {
        for (int i = 0; i < 6; i++)
        {
            var numbers = new float[6];
            numbers[i] = -0.5f;
            var packet = Advanced(1 << 7).Float(numbers).Make<EnbAdvancedPositionPacket>(0x3E);
            Assert.Equal(0x2A + 24, Size(packet));
            EnbPacket.Delete(&packet->Base);
        }
        var still = Advanced(1 << 7).Float(new float[6]).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal(0x2A, Size(still));
        EnbPacket.Delete(&still->Base);
    }

    [Theory]
    [InlineData(2f, 8)]
    [InlineData(-2f, 8)]
    [InlineData(0f, 4)]
    [InlineData(float.NaN, 4)]          // an acceleration that is no number does not count
    public void AnAccelerationCountsWithASpeedToReach(float acceleration, int size)
    {
        var packet = Advanced(0b110).Float(5, acceleration).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal(0x2A + size, Size(packet));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AWantedTurnCountsWhenItIsNotTheOneOfItsSign()
    {
        foreach (var (turn, wanted, size) in new[] { (1f, MathF.PI, 4), (1f, -MathF.PI, 8), (-1f, -MathF.PI, 4), (-1f, MathF.PI, 8), (float.NaN, -MathF.PI, 4) })
        {
            var packet = Advanced(0b11000).Float(turn, wanted).Make<EnbAdvancedPositionPacket>(0x3E);
            Assert.Equal(0x2A + size, Size(packet));
            EnbPacket.Delete(&packet->Base);
        }
    }

    [Fact]
    public void EveryFieldOfAnAdvancedPositionHasItsReport()
    {
        var body = Advanced(0x1FF);
        for (int i = 0; i < 13; i++) body.Float(float.NaN);
        var packet = body.Int(1).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal([0x115, 0x116, 0x117, 0x118, 0x119, 0x11A, 0x11B, 0x11C, 0x11D], _lines);
        EnbPacket.Delete(&packet->Base);
        _lines.Clear();
        packet = Advanced(1).Float(float.PositiveInfinity).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal([0x11C, 0x11D], _lines);       // the set speed took it over; position and orientation are not looked at
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AShortAdvancedPositionKeepsItsZeros()
    {
        var packet = Advanced(0x1FF).Float(10, 20).Make<EnbAdvancedPositionPacket>(0x3E);
        Assert.Equal((10f, 20f, 0f, 0f, 0f, 500u), (packet->CurrentSpeed, packet->SetSpeed, packet->Acceleration, packet->DesiredY,
            packet->DesiredZ, packet->UpdatePeriod));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void APlanetPositionIsReadFieldByField()
    {
        var packet = new EnbPacketTestFrame().Int(7, 8).Float(1, 2, 3).Int(9).Float(10, 11, 12, 13, 14, 15).Make<EnbPlanetPositionPacket>(0x3F);
        Assert.Equal((7, 8u, new Vector3(1, 2, 3), 9), (packet->GameId, packet->TimeStamp, packet->Position, packet->OrbitId));
        Assert.Equal((10f, 11f, 12f, 13f, 14f, 15f, 0x30), (packet->OrbitDistance, packet->OrbitAngle, packet->OrbitRate, packet->RotateAngle,
            packet->RotateRate, packet->TiltAngle, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AConstantPositionHasNoTime()
    {
        var packet = new EnbPacketTestFrame().Int(7).Float(1, 2, 3, 0, 0, 1, 0).Make<EnbConstantPositionPacket>(0x40);
        Assert.Equal((7, new Vector3(1, 2, 3), new Quaternion(0, 0, 1, 0), Old, Old, 0x20),
            (packet->GameId, packet->Position, packet->Orientation, packet->Slot18, packet->Slot1C, Size(packet)));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AFormationPositionIsZeroBeforeItIsRead()
    {
        var body = new EnbPacketTestFrame().Int(7, 8).Float(1, 2, 3);
        var packet = body.Make<EnbFormationPositionPacket>(0x41);
        Assert.Equal((7, 8, new Vector3(1, 2, 3), Old, 0x14), (packet->GameId, packet->LeaderId, packet->Offset, packet->Field20, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbFormationPositionPacket>(0x41, 4);
        Assert.Equal((7, 0, Vector3.Zero), (packet->GameId, packet->LeaderId, packet->Offset));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x08)]
    [InlineData(0x3E)]
    [InlineData(0x3F)]
    [InlineData(0x40)]
    [InlineData(0x41)]
    [InlineData(0x46)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        var body = new EnbPacketTestFrame().Short(0x1FF);
        for (int i = 0; i < 26; i++) body.Float(i);
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
