using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>How the jobs, the people in a starbase and the referral points are read.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbJobPacketDecodeTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbJobPacketDecodeTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbPacketTestFrame.Dirty(0xEE);
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private static int Size(void* packet) => ((EnbPacket*)packet)->Vt->GetBodySize((EnbPacket*)packet);
    private static string? Text(byte* text) => Marshal.PtrToStringAnsi((nint)text);

    private static EnbPacketTestFrame Jobs(int said) => new EnbPacketTestFrame().Int(said).Int(1, 2, 3, 4).Text("Trade").Text("").Text("Bring this to somebody who is far away from here")
        .Int(5, 6, 7, 8).Text("").Text("x").Text("");

    [Fact]
    public void AJobIsFourNumbersAndThreeTexts()
    {
        var body = Jobs(2);
        var packet = body.Make<EnbJobListPacket>(0x93);
        Assert.Equal((2, 2, body.Length), (packet->Count, packet->Jobs.Count, Size(packet)));
        Assert.True(packet->Jobs.End == packet->Jobs.Last);
        var (first, second) = ((nint)packet->Jobs.First[0], (nint)packet->Jobs.First[1]);
        var job = (EnbJobEntry*)first;
        Assert.Equal((1, 2, 3, 4, "Trade", "", "Bring this to somebody who is far away from here"),
            (job->Field00, job->Field04, job->Field08, job->Field0C, job->Text10.ToString(), job->Text20.ToString(), job->Text30.ToString()));
        job = (EnbJobEntry*)second;
        Assert.Equal((5, 8, "", "x", ""), (job->Field00, job->Field0C, job->Text10.ToString(), job->Text20.ToString(), job->Text30.ToString()));
        EnbPacket.Delete(&packet->Base);
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(6, 2, 0)]          // 0x13 bytes a job, and the frame has 109
    [InlineData(-1, 0, 1)]
    [InlineData(int.MaxValue, 2, 0)]
    public void NoJobsOrMoreThanTheFrameHolds(int said, int read, int refused)
    {
        var packet = Jobs(said).Make<EnbJobListPacket>(0x93);
        Assert.Equal((read, read, refused), (packet->Count, packet->Jobs.Count, _lines.Count));
        EnbPacket.Delete(&packet->Base);
    }

    /// <summary>A job the frame has only a part of: what is not there is 0, whatever the heap held.</summary>
    [Fact]
    public void AJobThatIsCutOffHasNothingOfTheHeap()
    {
        EnbPacketTestFrame.Dirty(0xEE);
        var packet = new EnbPacketTestFrame().Int(3, 7, 8).Make<EnbJobListPacket>(0x93);
        var job = (EnbJobEntry*)packet->Jobs.First[0];
        Assert.Equal((1, 1, 7, 8, 0, 0, ""), (packet->Count, packet->Jobs.Count, job->Field00, job->Field04, job->Field08, job->Field0C, job->Text30.ToString()));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AsManyJobsAsTheFrameCanHoldAreRead()
    {
        var packet = new EnbPacketTestFrame().Int(3).Byte(new byte[3 * 0x13]).Make<EnbJobListPacket>(0x93);
        Assert.Equal((3, 0), (packet->Jobs.Count, _lines.Count));
        Assert.True(packet->Jobs.End == packet->Jobs.Last);         // room for three, not for the four of a vector that grew
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AJobThatSomebodyTookIsNotFreedAndHasNoSize()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var packet = new EnbPacketTestFrame().Int(2).Byte(new byte[2 * 0x13]).Make<EnbJobListPacket>(0x93);
        nint taken = packet->Jobs.First[0];
        packet->Jobs.First[0] = 0;
        Assert.Equal(0, Size(packet));
        Assert.Equal([0x59], _lines);
        EnbPacket.Delete(&packet->Base);
        Assert.Equal(blocks + 1, heap->GetUsedBlocks());
        EnbRetailHeap.FreeMemory((void*)taken);
    }

    [Fact]
    public void ADescriptionIsANumberAByteAndTwoTexts()
    {
        var body = new EnbPacketTestFrame().Int(77).Byte(1).Text("Title").Text("What there is to do");
        var packet = body.Make<EnbJobDescriptionPacket>(0x94);
        Assert.Equal((77, (byte)1, "Title", "What there is to do", body.Length), (packet->JobId, packet->StillAvail, Text(packet->Title), Text(packet->Description), Size(packet)));
        byte* title = packet->Title;
        packet->Title = null;
        Assert.Equal(0, Size(packet));
        Assert.Equal([0xB1], _lines);
        packet->Title = title;
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = body.Make<EnbJobDescriptionPacket>(0x94, 0);
        Assert.Equal((0, (byte)0), (packet->JobId, packet->StillAvail));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void TheShortOnesAreReadInTheirOrder()
    {
        var delete = new EnbPacketTestFrame().Int(77).Make<EnbJobDeletePacket>(0x95);
        Assert.Equal((77, 4), (delete->JobId, Size(delete)));
        EnbPacket.Delete(&delete->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        delete = new EnbPacketTestFrame().Make<EnbJobDeletePacket>(0x95);
        Assert.Equal(0, delete->JobId);
        EnbPacket.Delete(&delete->Base);
        var reply = new EnbPacketTestFrame().Int(1, 2, 3).Make<EnbJobAcceptReplyPacket>(0x96);
        Assert.Equal((1, 2, 3, 12), (reply->JobId, reply->AcceptStatus, reply->SecondsRemaining, Size(reply)));
        EnbPacket.Delete(&reply->Base);
        var room = new EnbPacketTestFrame().Int(0x04030201, 0x14131211, 0x24232221).Make<EnbStarbaseRoomUpdatePacket>(0xA0);
        Assert.Equal((0x04030201, 0x14131211, 0x24232221, 12), (room->AvatarId, room->NewRoom, room->OldRoom, Size(room)));
        EnbPacket.Delete(&room->Base);
        var avatar = new EnbPacketTestFrame().Int(7).Float(1, 2, 3, 4).Int(8, 9).Make<EnbStarbaseAvatarUpdatePacket>(0x9E);
        Assert.Equal((7, 1f, 2f, 3f, 4f, 8, 9), (avatar->AvatarId, avatar->Orient, avatar->Position[0], avatar->Position[1], avatar->Position[2], avatar->ActionFlag, avatar->Room));
        Assert.Equal(28, Size(avatar));
        EnbPacket.Delete(&avatar->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ThePointsAreInNetworkOrder()
    {
        var packet = new EnbPacketTestFrame().Net(77, 88).Make<EnbReferralPointsPacket>(0xE9);
        Assert.Equal((77u, 88u, 8), (packet->PointsTotal, packet->PointsSpent, Size(packet)));
        EnbPacket.Delete(&packet->Base);
        EnbPacketTestFrame.Dirty(0xEE);
        packet = new EnbPacketTestFrame().Make<EnbReferralPointsPacket>(0xE9);
        Assert.Equal((0u, 0u), (packet->PointsTotal, packet->PointsSpent));
        EnbPacket.Delete(&packet->Base);
    }

    [Theory]
    [InlineData(0x93)]
    [InlineData(0x94)]
    [InlineData(0x95)]
    [InlineData(0x96)]
    [InlineData(0x9E)]
    [InlineData(0xA0)]
    [InlineData(0xE9)]
    public void MakingAndFreeingLeavesTheHeapsAsTheyWere(short opcode)
    {
        EnbRetailReport.DiagnosticManager = null;
        var body = opcode switch
        {
            0x93 => Jobs(2),
            0x94 => new EnbPacketTestFrame().Int(77).Byte(1).Text("Title").Text("What there is to do"),
            _ => new EnbPacketTestFrame().Int(1, 2, 3, 4, 5, 6, 7),
        };
        body.EveryLengthLeavesBothHeapsAsTheyWere(opcode);
    }
}
