using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the guild's packets, 0xC8, 0xCC, 0xD0, 0xD2, 0xD3 and 0xD8, and of the windows with texts, 0xEA and 0xEB (0xEA raw as well).</summary>
internal static unsafe class EnbGuildProcess
{
    private const uint False = 0x00B6E944;
    private const int Grey = 8, SomeText = 2, Members = 3, OnlyWithoutTheWindow = 4;
    // 00B03208: with these the guild has changed, and its open window asks for the list again.
    internal static ReadOnlySpan<int> Changes => [69, 72, 76, 97, 119, 120];

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0074E580(text, name, about): a question of dialogbox.ini in front of the view that is shown, and who or what it is about (+0x119C), for the answer.</summary>
    private static void Ask(IEnbPacketSClient sclient, string text, ReadOnlySpan<byte> name, EnbHeapString* about)
    {
        if (EnbJobProcess.Question(sclient, 0x1285) is not { } question) return;
        question.Ask(name, false, Encoding.Latin1.GetBytes(text), 0x140, false, false);
        sclient.SetQuestionAbout(about == null ? default : about->Span);
    }

    /// <summary>0xC8: 0073E720.</summary>
    public static bool RecruitConfirm(EnbPacket* packet, object to)
    {
        var self = (EnbGuildRecruitConfirmPacket*)packet;
        Ask(SClient(to), $"{self->InviterName} is inviting you to join {self->GuildName}. Do you accept?", "GUILD_RECRUIT_CONFIRM"u8, &self->InviterName);
        return true;
    }

    /// <summary>0xCC: 0073DD00. An unknown type is asserted (line 0xCCE).</summary>
    public static bool Simple(EnbPacket* packet, object to)
    {
        var self = (EnbGuildSimplePacket*)packet;
        var sclient = SClient(to);
        var about = &self->OptionalParam;
        switch (self->Type)
        {
            case 0: Ask(sclient, $"Are you sure you want to create a guild named '{*about}'?", "GUILD_LEADER_CONFIRM"u8, about); break;
            case 1: Ask(sclient, $"Are you sure you want to promote {*about}?", "GUILD_PROMOTE_CONFIRM"u8, about); break;
            case 3: Ask(sclient, $"Are you sure you want {*about} to become the guild leader?", "GUILD_NEWLEADER_CONFIRM"u8, about); break;
            case 5: Ask(sclient, $"Are you sure you want to demote {*about}?", "GUILD_DEMOTE_CONFIRM"u8, about); break;
            case 7: Ask(sclient, $"Are you sure you want to remove {*about} from the guild?", "GUILD_REMOVE_CONFIRM"u8, about); break;
            case 9: Ask(sclient, "Are you sure you want to leave the guild?", "GUILD_LEAVE_CONFIRM"u8, about); break;
            case 0xB: Ask(sclient, "Are you sure you want to disband your whole guild?", "GUILD_DISBAND_CONFIRM"u8, about); break;
            case 0xD: Ask(sclient, $"Are you sure you want to disband '{*about}'?", "GUILD_GM_DISBAND_CONFIRM"u8, about); break;
            case 0x10: Ask(sclient, $"Are you sure you want to remove '{*about}' from their guild?", "GUILD_GM_REMOVE_CONFIRM"u8, about); break;
            case 0x12: Ask(sclient, $"Are you sure you want to promote '{*about}' within their guild?", "GUILD_GM_PROMOTE_CONFIRM"u8, about); break;
            case 0x14: Ask(sclient, $"Are you sure you want to demote '{*about}' within their guild?", "GUILD_GM_DEMOTE_CONFIRM"u8, about); break;
            default: EnbRetailReport.ReportAssertionFailure(False, EnbPacketProcess.File, 0xCCE); break;
        }
        return true;
    }

    /// <summary>0xD0: 0073E9E0. What happened in the guild, by number, with two names in it: for its open window or a line of the chat, and with a sound. (An unknown number is reported; retail then reads through the
    /// null.)</summary>
    public static bool Message(EnbPacket* packet, object to)
    {
        var self = (EnbGuildMessagePacket*)packet;
        var sclient = SClient(to);
        if (EnbGuildMessages.TextOf(self->MessageType) is not { } text) return true;
        Tell(sclient, EnbGuildMessages.Fill(text, ("OtherName", self->OtherName.ToString()), ("GuildName", self->GuildName.ToString())), self->MessageType);
        if (EnbGuildMessages.SoundOf(self->MessageType) is { } sound) EnbRslSoundSystem.LoadAudioResource(Encoding.ASCII.GetBytes(sound + "\0"), 2);
        return true;
    }

    /// <summary>0074DFF0(8, text, number, false): line by line. The members (3) are for the open window only; with it open, 2 is a list for it too, and 4 is said nowhere.</summary>
    private static void Tell(IEnbPacketSClient sclient, string text, int number)
    {
        var guild = sclient.ServerChat127C?.GuildE0 is { Open7C: true } open ? open : null;
        if (number == (guild == null ? Members : OnlyWithoutTheWindow)) return;
        bool listed = guild != null && number is Members or SomeText;
        EnbHeapVector<EnbHeapString> lines = default;
        lines.Construct();
        EnbHeapString whole = default;
        whole.Construct();
        whole.AssignManaged(text);
        // What stands behind the last end of a line is one more line, unless it is empty.
        for (uint at = 0; at < whole.Length;)
        {
            int length = whole.Span[(int)at..].IndexOf((byte)'\n');
            if (length < 0) length = (int)(whole.Length - at);
            EnbHeapString line = default;
            line.Construct();
            line.Assign(whole.CStr() + at, (uint)length);
            at += (uint)length + 1;
            if (listed)
            {
                lines.Append(&line);
                continue;
            }
            sclient.AddChatMessage(Grey, line.CStr(), false);
            line.Destruct();
        }
        whole.Destruct();
        if (listed && number == Members) guild!.ShowMembers(&lines);
        else if (listed) guild!.ShowTexts(&lines);
        lines.Destruct(&Free);
        if (listed) return;
        if (guild != null && Changes.Contains(number) && sclient.IsInGuild()) guild.AskForList();
    }

    private static void Free(EnbHeapString* line) => line->Destruct();

    /// <summary>0xD2: 0073ED40 with 007517E0.</summary>
    public static bool Permissions(EnbPacket* packet, object to)
    {
        var self = (EnbGuildPermissionsPacket*)packet;
        OwnGuild(to)?.SetPermissions(self->Field0C, self->Field10, self->Field14, self->Field18);
        return true;
    }

    /// <summary>0xD3: 0073EE20 with 00751850.</summary>
    public static bool RankNames(EnbPacket* packet, object to)
    {
        OwnGuild(to)?.SetRankNames(&((EnbGuildRankNamesPacket*)packet)->Ranks);
        return true;
    }

    private static IEnbServerGuild? OwnGuild(object to)
    {
        var sclient = SClient(to);
        return sclient.ServerChat127C?.GuildE0 is { Open7C: true } guild && sclient.IsInGuild() ? guild : null;
    }

    /// <summary>0xD8: 0073EEF0.</summary>
    public static bool RenameConfirm(EnbPacket* packet, object to)
    {
        var self = (EnbGuildRenameConfirmPacket*)packet;
        Ask(SClient(to), $"Are you sure you want to rename '{self->OldGuildName}' to '{self->NewGuildName}'?", "GUILD_GM_RENAME_CONFIRM"u8, null);
        return true;
    }

    /// <summary>0xEA: 0073F2E0. A window of its own with these texts, in the view that is shown.</summary>
    public static bool Inventory(EnbPacket* packet, object to) => Texts(packet, to, true);

    /// <summary>0xEB: 0073F1F0. The same with another window.</summary>
    public static bool MissionLog(EnbPacket* packet, object to) => Texts(packet, to, false);

    private static bool Texts(EnbPacket* packet, object to, bool inventory)
    {
        var self = (EnbGameMasterTextsPacket*)packet;
        SClient(to).ShowGameMasterTexts(inventory, self->Field0C, &self->Texts);
        return true;
    }
}
