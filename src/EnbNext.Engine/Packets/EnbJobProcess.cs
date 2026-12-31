using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The window of the jobs in a station (its view's +0x194) as the server's packets use it.</summary>
public unsafe interface IEnbServerJobs
{
    /// <summary>005A3BC0: more jobs for the list.</summary>
    void Add(EnbJobListPacket* packet);
    /// <summary>005A3F10: what the chosen job is about, or that it is gone.</summary>
    void Describe(EnbJobDescriptionPacket* packet);
    /// <summary>005A4430: a job is gone.</summary>
    void Remove(int id);
    /// <summary>005A3FB0: whether the job was given.</summary>
    void Answer(EnbJobAcceptReplyPacket* packet);
}

/// <summary>What friends one brought bring (0049EFE0, the object 00BE3518 with referral.ini, read when it is first asked for): rows of a number of points, skill points and credits.</summary>
public static class EnbReferralRewards
{
    private const int Most = 10;
    private static (int Points, int Skill, int Credits)[]? s_rows;

    /// <summary>Tests only: it is read again.</summary>
    public static void Forget() => s_rows = null;

    private static (int Points, int Skill, int Credits)[] Load()
    {
        List<(int, int, int)> rows = [];
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, "referral.ini");
        if (ini.IsLoaded)
            for (int i = 0; i < Most; i++)
            {
                byte[] section = Encoding.ASCII.GetBytes($"RewardLevel{i}\0");
                if (ini.FindSection(section) == null) continue;
                int points = ini.GetInt(section, "RewardLevel"u8, 0);
                if (points != 0) rows.Add((points, ini.GetInt(section, "SkillBoost"u8, 0), ini.GetInt(section, "CreditBoost"u8, 0)));
            }
        return [.. rows];
    }

    /// <summary>0049F300(spent, more) and the sums of 00751460: what the next points bring. Each point has the first row whose number is not below it, the points behind the last one that of the last.
    /// (Retail makes a list with an entry for each point; here they are counted, so that a senseless number takes no time. Without a row retail reads in front of the list; here they bring nothing.)</summary>
    public static (int Skill, int Credits) Of(int spent, int more)
    {
        var rows = s_rows ??= Load();
        int skill = 0, credits = 0;
        long from = (long)spent + 1, last = (long)spent + more;
        for (int i = 0; i < rows.Length && from <= last; i++)
        {
            long to = i == rows.Length - 1 ? last : Math.Min(last, rows[i].Points);
            if (to < from) continue;
            int count = (int)(to - from + 1);
            skill += rows[i].Skill * count;
            credits += rows[i].Credits * count;
            from = to + 1;
        }
        return (skill, credits);
    }
}

/// <summary>Process_Packet of 0x93 to 0x96, 0x9E, 0xA0 and 0xE9 (0x9E, 0xA0 and 0xE9 raw as well). A window that is not there hears nothing.</summary>
internal static unsafe class EnbJobProcess
{
    private const uint SClientFile = 0x00B98684, NoView = 0x00B98674, NoUi = 0x00B98668, NoQuestion = 0x00B9865C;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x93: 0073A210.</summary>
    public static bool List(EnbPacket* packet, object to)
    {
        SClient(to).ServerStation135C?.Jobs194?.Add((EnbJobListPacket*)packet);
        return true;
    }

    /// <summary>0x94: 0073A330.</summary>
    public static bool Description(EnbPacket* packet, object to)
    {
        SClient(to).ServerStation135C?.Jobs194?.Describe((EnbJobDescriptionPacket*)packet);
        return true;
    }

    /// <summary>0x95: 0073A420.</summary>
    public static bool Delete(EnbPacket* packet, object to)
    {
        SClient(to).ServerStation135C?.Jobs194?.Remove(((EnbJobDeletePacket*)packet)->JobId);
        return true;
    }

    /// <summary>0x96: 0073A510.</summary>
    public static bool AcceptReply(EnbPacket* packet, object to)
    {
        SClient(to).ServerStation135C?.Jobs194?.Answer((EnbJobAcceptReplyPacket*)packet);
        return true;
    }

    /// <summary>0x9E: 0073A9F0. Somebody in the room one is in.</summary>
    public static bool StationAvatar(EnbPacket* packet, object to)
    {
        var self = (EnbStarbaseAvatarUpdatePacket*)packet;
        if (SClient(to).ServerStation135C?.Room60 is { Open7C: true } room && room.RoomAC == self->Room)
            room.PutAvatar((uint)self->AvatarId, self->Orient, new Vector3(self->Position[0], self->Position[1], self->Position[2]), self->ActionFlag);
        return true;
    }

    /// <summary>0xA0: 0073AB50. Somebody goes to another room; from where nobody reads.</summary>
    public static bool StationRoom(EnbPacket* packet, object to)
    {
        var self = (EnbStarbaseRoomUpdatePacket*)packet;
        if (SClient(to).ServerStation135C?.Room60 is { Open7C: true } room) room.MoveAvatar((uint)self->AvatarId, self->NewRoom);
        return true;
    }

    /// <summary>0xE9: 0073F3D0 with 00751460. How many points for friends are left (+0x14F4), what they would bring, and whether they shall be spent.</summary>
    public static bool ReferralPoints(EnbPacket* packet, object to)
    {
        var self = (EnbReferralPointsPacket*)packet;
        var sclient = SClient(to);
        if (Question(sclient, 0x14F3) is not { } question) return true;
        int spent = (int)self->PointsSpent, more = (int)self->PointsTotal - spent;
        sclient.BonusPoints14F4 = more;
        var (skill, credits) = EnbReferralRewards.Of(spent, more);
        string them = more > 1 ? "them" : "it";
        question.Ask("SPEND_BUDDY_POINTS"u8, false,
            Encoding.ASCII.GetBytes($"You have {more} Bonus {(more > 1 ? "Points" : "Point")} to spend!\nSpending {them} now will earn you:\n\n+{skill} Skill Points & +{credits} Credits\n\nDo you wish to spend {them} now?"), 0x140, false, false);
        return true;
    }

    /// <summary>The question in front of the view that is shown, reported when it, its view or the view's windows are not there (lines <paramref name="line"/>, + 3 and + 6 of sclient.cpp).</summary>
    internal static IEnbServerQuestion? Question(IEnbPacketSClient sclient, int line)
    {
        if (sclient.ActiveView1350 is not { } view) EnbRetailReport.ReportFailIfTriggered(NoView, SClientFile, line);
        else if (view.GetClientViewBase() == null) EnbRetailReport.ReportFailIfTriggered(NoUi, SClientFile, line + 3);
        else if (sclient.ServerQuestion34 is { } question) return question;
        else EnbRetailReport.ReportFailIfTriggered(NoQuestion, SClientFile, line + 6);
        return null;
    }
}
