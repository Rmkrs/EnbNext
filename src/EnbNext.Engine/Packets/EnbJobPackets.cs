using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

// The job terminal, the people in a starbase and the referral points: 0x93, 0x94, 0x95, 0x96, 0x9E, 0xA0, 0xE9. The names of the fields are those
// of retail's log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor.

/// <summary>A job of the list, a block of its own (0x40 bytes in retail): four numbers and three texts.</summary>
public unsafe struct EnbJobEntry
{
    public int Field00;                 // +0x00
    public int Field04;                 // +0x04
    public int Field08;                 // +0x08
    public int Field0C;                 // +0x0C
    public EnbHeapString Text10;        // +0x10
    public EnbHeapString Text20;        // +0x20
    public EnbHeapString Text30;        // +0x30
}

/// <summary>0x93 JobList (constructor 00895F80, table 00B0AEF4): a count and the jobs, all in the client's order. Not as in retail: a
/// count the frame cannot hold, at 0x13 bytes a job, is refused, and there are no jobs.</summary>
public unsafe struct EnbJobListPacket
{
    public EnbPacket Base;
    public int Count;                   // +0x0C
    public EnbHeapVector<nint> Jobs;    // +0x10: EnbJobEntry*

    private const int JobSize = 0x13;   // of a job without texts

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbJobListPacket), &EnbJobProcess.List, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbJobListPacket>(Table);
        self->Jobs.Construct();
        EnbPacketReader.Bytes(from, &self->Count, 4);
        self->Count = EnbPacketReader.EntriesWithin(from, self->Count, JobSize);
        self->Jobs.Reserve(self->Count);
        for (int i = 0; i < self->Count && EnbPacketReader.HasMore(from); i++)
        {
            var job = EnbRetailHeap.AllocateMemory<EnbJobEntry>();
            *job = default;             // what the frame has no bytes for is 0; retail has what the block held
            job->Text10.Construct();
            job->Text20.Construct();
            job->Text30.Construct();
            EnbPacketReader.Bytes(from, &job->Field00, 4);
            EnbPacketReader.Bytes(from, &job->Field04, 4);
            EnbPacketReader.Bytes(from, &job->Field08, 4);
            EnbPacketReader.Bytes(from, &job->Field0C, 4);
            EnbPacketReader.CStringInto(from, &job->Text10);
            EnbPacketReader.CStringInto(from, &job->Text20);
            EnbPacketReader.CStringInto(from, &job->Text30);
            nint entry = (nint)job;     // retail puts in as many nulls first and writes over them
            self->Jobs.Append(&entry);
        }
        self->Count = self->Jobs.Count;
        return &self->Base;
    }

    /// <summary>00895F50 with 008962F0. A handler that keeps a job writes a null in its place.</summary>
    private static void* Delete(EnbPacket* packet, byte flags)
    {
        var self = (EnbJobListPacket*)packet;
        for (nint* entry = self->Jobs.First; entry != self->Jobs.Last; entry++)
        {
            var job = (EnbJobEntry*)*entry;
            if (job == null) continue;
            job->Text30.Destruct();
            job->Text20.Destruct();
            job->Text10.Destruct();
            EnbRetailHeap.FreeMemory(job);
        }
        self->Jobs.Destruct();
        return EnbPacketBase.Delete(packet, flags);
    }

    /// <summary>00896600.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbJobListPacket*)packet;
        int size = 4;
        for (int i = 0; i < self->Count; i++)
        {
            var job = (EnbJobEntry*)self->Jobs.First[i];
            if (job == null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BB5234, 0x00BB523C, 0x59);
                return 0;
            }
            size += (int)job->Text30.Length + (int)job->Text20.Length + (int)job->Text10.Length + JobSize;
        }
        return size;
    }
}

/// <summary>0x94 JobDescription (constructor 008969C0, table 00B0AF24).</summary>
public unsafe struct EnbJobDescriptionPacket
{
    public EnbPacket Base;
    public int JobId;                   // +0x0C: 0 before it is read
    public byte StillAvail;             // +0x10: 0 before it is read
    public byte* Title;                 // +0x14
    public byte* Description;           // +0x18

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbJobDescriptionPacket), &EnbJobProcess.Description, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbJobDescriptionPacket>(Table);
        self->JobId = 0;
        self->Title = null;
        self->StillAvail = 0;
        self->Description = null;
        EnbPacketReader.Bytes(from, &self->JobId, 4);
        EnbPacketReader.Bytes(from, &self->StillAvail, 1);
        self->Title = EnbPacketReader.CString(from);
        self->Description = EnbPacketReader.CString(from);
        return &self->Base;
    }

    /// <summary>00896990 with 00896A90.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbJobDescriptionPacket*)self)->Title);
        EnbRetailHeap.FreeMemory(((EnbJobDescriptionPacket*)self)->Description);
        return EnbPacketBase.Delete(self, flags);
    }

    /// <summary>00896BC0.</summary>
    private static int BodySize(EnbPacket* packet)
    {
        var self = (EnbJobDescriptionPacket*)packet;
        if (self->Title == null || self->Description == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BB527C, 0x00BB523C, 0xB1);
            return 0;
        }
        return EnbPacketWriter.CStringSize(self->Description) + EnbPacketWriter.CStringSize(self->Title) + 5;
    }
}

/// <summary>0x95 JobDelete (constructor 00896D10, table 00B0AF54).</summary>
public unsafe struct EnbJobDeletePacket
{
    public EnbPacket Base;
    public int JobId;                   // +0x0C: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbJobDeletePacket), &EnbJobProcess.Delete, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbJobDeletePacket>(Table);
        self->JobId = 0;
        EnbPacketReader.Bytes(from, &self->JobId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 00896E60
}

/// <summary>0x96 JobAcceptReply (constructor 00896F60, table 00B0AF84).</summary>
public unsafe struct EnbJobAcceptReplyPacket
{
    /// <summary>Not in retail, which reads what the heap block held: a player who had his job was told by chance that it was gone.</summary>
    public const int NotSaid = -1;

    public EnbPacket Base;
    public int JobId;                   // +0x0C
    /// <summary>+0x10: 0 he has the job, 1, 2 and 3 why not. <see cref="NotSaid"/>: the frame has the number of the job and nothing else, as the emulator sends it.</summary>
    public int AcceptStatus;
    public int SecondsRemaining;        // +0x14

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbJobAcceptReplyPacket), &EnbJobProcess.AcceptReply, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbJobAcceptReplyPacket>(Table);
        EnbPacketReader.Bytes(from, &self->JobId, 4);
        self->AcceptStatus = NotSaid;
        EnbPacketReader.Bytes(from, &self->AcceptStatus, 4);
        EnbPacketReader.Bytes(from, &self->SecondsRemaining, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 00897100
}

/// <summary>0x9E Starbase_Avatar_Change (constructor 008A3A40, table 00B0B928).</summary>
public unsafe struct EnbStarbaseAvatarUpdatePacket
{
    public EnbPacket Base;
    public int AvatarId;                // +0x0C
    public float Orient;                // +0x10
    public fixed float Position[3];     // +0x14
    public int ActionFlag;              // +0x20
    public int Room;                    // +0x24

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbStarbaseAvatarUpdatePacket), &EnbJobProcess.StationAvatar, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbStarbaseAvatarUpdatePacket>(Table);
        EnbPacketReader.Bytes(from, &self->AvatarId, 4);
        EnbPacketReader.Bytes(from, &self->Orient, 4);
        for (int i = 0; i < 3; i++) EnbPacketReader.Bytes(from, &self->Position[i], 4);
        EnbPacketReader.Bytes(from, &self->ActionFlag, 4);
        EnbPacketReader.Bytes(from, &self->Room, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x1C;   // 008A3C50
}

/// <summary>0xA0 Starbase_Room_Update (constructor 008A4020, table 00B0B988).</summary>
public unsafe struct EnbStarbaseRoomUpdatePacket
{
    public EnbPacket Base;
    public int AvatarId;                // +0x0C
    public int NewRoom;                 // +0x10
    public int OldRoom;                 // +0x14

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbStarbaseRoomUpdatePacket), &EnbJobProcess.StationRoom, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbStarbaseRoomUpdatePacket>(Table);
        EnbPacketReader.Bytes(from, &self->AvatarId, 4);
        EnbPacketReader.Bytes(from, &self->NewRoom, 4);
        EnbPacketReader.Bytes(from, &self->OldRoom, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 008A41C0
}

/// <summary>0xE9 ReferralPointsAvailable (constructor 00878030, table 00B09DAC): both in network order.</summary>
public unsafe struct EnbReferralPointsPacket
{
    public EnbPacket Base;
    public uint PointsTotal;            // +0x0C: 0 before it is read
    public uint PointsSpent;            // +0x10: 0 before it is read

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbReferralPointsPacket), &EnbJobProcess.ReferralPoints, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbReferralPointsPacket>(Table);
        self->PointsTotal = 0;
        self->PointsSpent = 0;
        EnbPacketReader.Network32(from, &self->PointsTotal);
        EnbPacketReader.Network32(from, &self->PointsSpent);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 8;      // 008781F0
}
