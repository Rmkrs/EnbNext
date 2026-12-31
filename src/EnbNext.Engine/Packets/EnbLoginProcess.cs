using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The login task (tsk_login.cpp) as the packets of the global server write into it.</summary>
public unsafe interface IEnbServerLogin
{
    /// <summary>+0x10, +0x34: the question of its view; null: no view.</summary>
    IEnbViewQuestion? Question34 { get; }
    /// <summary>+0x10, +0x1B4, vt+0x78(packet): the screen that is shown takes the refusal itself (only the ship's, 006288C0: a name that cannot be).</summary>
    bool ScreenTakes(EnbGlobalErrorPacket* packet);
    /// <summary>+0x1D: the characters of the account have come.</summary>
    bool Answered1D { get; set; }
    /// <summary>+0x20: 1 the character is made, 2 refused; +0x1090: the number of the refusal.</summary>
    int Answer20 { get; set; }
    int Error1090 { get; set; }
    /// <summary>+0x24: the mode; 0xF is the end.</summary>
    int Mode24 { get; set; }
    /// <summary>vt+0x60(mode, second).</summary>
    void SetMode(int mode, bool second);
    /// <summary>+0x38: what the sector's server wants to see. The ticket in it goes into no text and no report.</summary>
    EnbSectorJoinData* Join38 { get; }
    /// <summary>+0x80 + the slot times 0x90.</summary>
    EnbAvatarInfo* InfoOf(int slot);
    /// <summary>+0x350 + the slot times 0x10C.</summary>
    EnbClientAvatarData LooksOf(int slot);
    /// <summary>+0xF6C.</summary>
    EnbGlobalServerList* ServersF6C { get; }
    /// <summary>+0x1098.</summary>
    EnbLoginAccount* Account1098 { get; }
}

/// <summary>The MSVC 6 library's std::list of the servers (0xC bytes in retail): the login task's (+0xF6C). It holds blocks: <see cref="Construct"/> before it is used, <see cref="Destruct"/> after.</summary>
public unsafe struct EnbGlobalServerList
{
    /// <summary>+4: the list's own node, whose server is never written.</summary>
    public EnbGlobalServerNode* Head;
    /// <summary>+8.</summary>
    public int Count;

    public void Construct()
    {
        Head = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
        Head->Next = Head;
        Head->Previous = Head;
        Count = 0;
    }

    public void Destruct()
    {
        Erase(Head->Next);
        EnbRetailHeap.FreeMemory(Head);
        Head = null;
    }

    private void Erase(EnbGlobalServerNode* node)
    {
        while (node != Head)
        {
            var next = node->Next;
            node->Previous->Next = next;
            next->Previous = node->Previous;
            EnbRetailHeap.FreeMemory(node);
            Count--;
            node = next;
        }
    }

    /// <summary>Its operator=, inline in 0076B520: what is there is written over, what is too much goes, what is missing is made.</summary>
    public void Assign(EnbGlobalServerNode* from)
    {
        if (from == Head) return;
        var to = Head->Next;
        var source = from->Next;
        for (; to != Head && source != from; to = to->Next, source = source->Next) to->Server = source->Server;
        Erase(to);
        for (; source != from; source = source->Next)
        {
            var node = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
            node->Next = Head;
            node->Previous = Head->Previous;
            Head->Previous = node;
            node->Previous->Next = node;
            node->Server = source->Server;      // 005601D0
            Count++;
        }
    }
}

/// <summary>What the global server says of the account (the login task's +0x1098 to +0x1143). It holds blocks: <see cref="Construct"/> before it is used, <see cref="Destruct"/> after. None of it goes into a text or a report.</summary>
public unsafe struct EnbLoginAccount
{
    public EnbHeapString Text1098;      // +0x1098
    public EnbHeapString Text10A8;      // +0x10A8
    public ulong Field10B8;             // +0x10B8
    public EnbHeapString Text10C0;      // +0x10C0
    public EnbHeapString Text10D0;      // +0x10D0
    public EnbHeapString Text10E0;      // +0x10E0
    public EnbHeapString Text10F0;      // +0x10F0
    public EnbHeapString EndsOn1100;    // +0x1100: the day the account ends
    public EnbHeapString Text1110;      // +0x1110
    public EnbHeapString Text1120;      // +0x1120
    public uint ServerTime1130;         // +0x1130
    public bool CanRefer1138;           // +0x1138: a friend can be referred
    public int Field113C;               // +0x113C: the difference of two numbers
    public int ReferrerAnswer1140;      // +0x1140

    public void Construct()
    {
        this = default;
        Text1098.Construct();
        Text10A8.Construct();
        Text10C0.Construct();
        Text10D0.Construct();
        Text10E0.Construct();
        Text10F0.Construct();
        EndsOn1100.Construct();
        Text1110.Construct();
        Text1120.Construct();
    }

    public void Destruct()
    {
        Text1120.Destruct();
        Text1110.Destruct();
        EndsOn1100.Destruct();
        Text10F0.Destruct();
        Text10E0.Destruct();
        Text10D0.Destruct();
        Text10C0.Destruct();
        Text10A8.Destruct();
        Text1098.Destruct();
    }
}

/// <summary>Process_Packet of 0x01, 0x6F, 0x70, 0x75, 0x76 and 0x78 (0x75's and 0x78's own, 0076B4A0 and 0076BB70, by decompile). Their client is the login task. Retail's lines of its log, among them the server's text of a refusal,
/// are left out. Not as in retail: a client that is not the task is reported, where retail writes into it.</summary>
internal static unsafe class EnbLoginProcess
{
    /// <summary>00B9BA44: tsk_login.cpp.</summary>
    private const uint File = 0x00B9BA44, UnhandledStatus = 0x00B9C640;
    private const int End = 0xF, Width = 0x140;

    private static IEnbServerLogin? Task(object to)
    {
        if (to is IEnbServerLogin task) return task;
        EnbPacketProcess.ReportMissing();
        return null;
    }

    private static void Tell(IEnbServerLogin task, ReadOnlySpan<byte> text)
    {
        if (task.Question34 is not { } question) return;
        question.Close();
        question.Ask("OK\0"u8, text, Width);
    }

    /// <summary>0x01: 0076B8A0. 0 is the version the server wants; 1: the client is too old, 2: the server is; both end the client. Any other is asserted (line 0x563).</summary>
    public static bool Version(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        switch (((EnbVersionResponsePacket*)packet)->Status)
        {
            case 0: return true;
            case 1: Tell(task, "Error: Your client is out of date. Please run the patch utility.\0"u8); break;
            case 2: Tell(task, "Error: Your client requires a more recent version of the server.\0"u8); break;
            default:
                EnbRetailReport.ReportAssertionFailure(UnhandledStatus, File, 0x563);
                return true;
        }
        task.Mode24 = End;
        return true;
    }

    /// <summary>0x6F: 0076B730. Below 1000 the ticket for the sector's server; 1000: the player may not play this character, which ends the client; 1002: the galaxy is full, back to the characters. Any other says nothing.</summary>
    public static bool Ticket(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        var self = (EnbGlobalTicketPacket*)packet;
        switch ((int)self->Field0C)
        {
            case < 1000: *task.Join38 = self->Join; break;      // CopySectorJoinClientData
            case 1000:
                Tell(task, "Error: You have not been authorized to play this character.\0"u8);
                task.Mode24 = End;
                break;
            case 1002:
                Tell(task, "Error: This galaxy is full, please select another character.\0"u8);
                task.SetMode(2, true);
                break;
        }
        return true;
    }

    /// <summary>0x70: 0076B520 with 00768CB0. The servers and the five characters. A slot without a character (its number is 0) is as new and keeps its looks. Left out: 0078D480 then looks for a character that EA's separate program
    /// for making characters at home left on the disk (Avatar1 to Avatar5 below the application data, by that program's own key of the registry).</summary>
    public static bool Avatars(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        var self = (EnbGlobalAvatarListPacket*)packet;
        task.Answer20 = 1;
        task.ServersF6C->Assign(self->Head);
        for (int i = 0; i < EnbGlobalAvatarListPacket.AvatarCount; i++)
        {
            var info = task.InfoOf(i);
            if (self->Infos[i].Field18 == 0)
            {
                EnbAvatarInfo none = default;
                EnbAvatarInfo.Construct(&none);
                *info = none;
                continue;
            }
            *info = self->Infos[i];
            var from = self->Avatars + i;
            var looks = task.LooksOf(i);
            new ReadOnlySpan<byte>(from->Bytes, 0xFC)[8..].CopyTo(looks.Bytes.AsSpan(8));
            looks.Text = from->Text.Length == 0 ? null : from->Text.Span.ToArray();
        }
        task.Answered1D = true;
        return true;
    }

    /// <summary>0x75: 0076B4A0 with 0076B000. What is refused: the screen takes it, or it is said. 3, 5, 8 to 13 and 17 are things the player can mend (from the modes 7 and 8 it goes back to 1); any other ends the client.</summary>
    public static bool Error(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        var self = (EnbGlobalErrorPacket*)packet;
        if (task.ScreenTakes(self)) return true;
        int number = (int)self->Field10;
        task.Answer20 = 2;
        task.Error1090 = number;
        byte* text = self->Text.CStr();
        var said = new ReadOnlySpan<byte>(text, MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length + 1);
        if (number is not (3 or 5 or (>= 8 and <= 13) or 17))
        {
            Tell(task, said);
            task.Mode24 = End;
            return true;
        }
        if (said.Length > 1) Tell(task, said);
        else task.Question34?.Close();
        if (task.Mode24 is 7 or 8) task.SetMode(1, false);
        return true;
    }

    /// <summary>0x76: 0076B9C0. What there is to say of the account. Left out: with the trial version's key in the registry nobody can be referred.</summary>
    public static bool Account(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        var self = (EnbGlobalLoginPacket*)packet;
        var account = task.Account1098;
        account->Text1098.Assign(in self->Text10);
        account->Text10A8.Assign(in self->Text20);
        account->Field10B8 = self->Field30;
        account->Text10C0.Assign(in self->Text38);
        account->Text10D0.Assign(in self->Text48);
        account->Text10E0.Assign(in self->Text58);
        account->Text10F0.Assign(in self->Text68);
        account->EndsOn1100.Assign(in self->Text78);
        account->Text1110.Assign(in self->Text88);
        account->Text1120.Assign(in self->Text98);
        account->ServerTime1130 = self->FieldA8;
        account->CanRefer1138 = self->FieldB0 != 0;
        account->Field113C = (int)(self->FieldB4 - self->FieldB8);
        return true;
    }

    /// <summary>0x78: 0076BB70. 1 and 2: no friend can be referred any more.</summary>
    public static bool Referrer(EnbPacket* packet, object to)
    {
        if (Task(to) is not { } task) return true;
        int answer = (short)((EnbSetReferrerResponsePacket*)packet)->Result;
        task.Account1098->ReferrerAnswer1140 = answer;
        if (answer is 1 or 2) task.Account1098->CanRefer1138 = false;
        return true;
    }
}
