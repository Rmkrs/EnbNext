using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The chat window (the sclient's +0x127C, EnbSClient.ChatPanel) as the server's packets use it.</summary>
public unsafe interface IEnbServerChat
{
    /// <summary>00563910(id, false): that player speaks.</summary>
    void SetSpeaker(uint id);
    /// <summary>00565D80(name): one more who wrote in private, for the answer.</summary>
    void HeardFrom(byte* name);
    /// <summary>005679A0(what, channel, who, flag): 7 somebody comes, 8 goes, 9 a new channel, 0x17 and 0x18 an owner more and less.</summary>
    void ChannelChanged(int what, EnbHeapString* channel, EnbHeapString* who, bool flag);
    /// <summary>00567DF0(why): a channel stays closed; 10, 12 and 13 are the errors banned, need password and wrong password, 2 any other.</summary>
    void ChannelRefused(int why);
    /// <summary>+0xDC.</summary>
    IEnbServerFriends? FriendsDC { get; }
    /// <summary>+0xD8.</summary>
    IEnbServerIgnored? IgnoredD8 { get; }
    /// <summary>+0xE4.</summary>
    IEnbServerChannels? ChannelsE4 { get; }
    /// <summary>+0xE8.</summary>
    IEnbServerMembers? MembersE8 { get; }
    /// <summary>+0xE0.</summary>
    IEnbServerGuild? GuildE0 { get; }
    /// <summary>+0xF8, the window to look for a group, its vt+0x90 and there +0xA8: who was found (<see cref="EnbFoundPlayersWindow"/>).</summary>
    IEnbServerFound? FoundF8 => null;
}

/// <summary>The window of the group (MainView +0x1D8, <see cref="EnbGroupWindow"/>) as the server's packets use it.</summary>
public unsafe interface IEnbServerGroup
{
    /// <summary>005981B0.</summary>
    void StopLooking();
    /// <summary>00598200(1).</summary>
    void StartLooking();
    /// <summary>005982A0(avatar): that one looks for a group.</summary>
    void OfferPlayer(int avatarId);
    /// <summary>00597080(text, name, kind): the sign a member of the group sends (0xA5).</summary>
    void ShowSign(byte* text, byte* name, int kind);
}

/// <summary>Process_Packet of what others say and do, of the notes, of the calls for a group and of the actions to confirm: 0x5F, 0xA2, 0xB7, 0xB8, 0xBD, 0xBE, 0xBF.</summary>
internal static unsafe class EnbSocialProcess
{
    private const int NoteColour = 6, Private = 3, Group = 4, NameSize = 0x14, TitleSize = 0x41;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x5F: 00736F10. The person of that ship speaks (nobody there: nothing happens). A private word and one to the group come from somebody else than the player as a line of the chat too, with
    /// the name before it and a sound, when there is a text in what was said. Not as in retail: entries that do not end within the packet are refused and reported; retail walks on behind them.</summary>
    public static bool ChatStream(EnbPacket* packet, object to)
    {
        var self = (EnbMessageChatPacket*)packet;
        var sclient = SClient(to);
        if (sclient.FindAvatar((uint)self->ShipId) is not { } avatar) return true;
        if (!EnbChatEditStream.IsWhole(self->Text, self->TextSize))
        {
            EnbPacketProcess.ReportMissing();
            return true;
        }
        avatar.Say(self->Text, self->TextSize, true);
        if (self->Colour is not (Private or Group) || (uint)self->ShipId == ((EnbClientBase)to).PlayerObjectId) return true;
        sclient.ServerChat127C?.SetSpeaker((uint)self->ShipId);
        if (!avatar.FE8.HasText()) return true;
        byte* name = stackalloc byte[2 * NameSize + 2];
        int length = EnbClientAvatarData.FullName(avatar.AvatarData, name);
        var after = self->Colour == Private ? " (private): "u8 : " (group): "u8;
        byte* line = (byte*)EnbRetailHeap.AllocateMemory((uint)(self->TextSize + 0x10 + length));
        new ReadOnlySpan<byte>(name, length).CopyTo(new Span<byte>(line, length));
        after.CopyTo(new Span<byte>(line + length, after.Length));
        line[length + after.Length] = 0;
        if (self->Colour == Private) sclient.ServerChat127C?.HeardFrom(name);
        avatar.FE8.AppendTexts(line);
        sclient.AddChatMessage(self->Colour, line, false);
        EnbRetailHeap.FreeMemory(line);
        EnbRslSoundSystem.LoadAudioResource("private_message_beep\0"u8, 2);
        return true;
    }

    /// <summary>0xA2: 0073A8E0. The emote waits behind those of the object (0079DC90, 007E6650). Reported: no such object (0x902). The report 0x906, that no list could be made, does not come:
    /// the heap gives a block or ends the game.</summary>
    public static bool NotifyEmote(EnbPacket* packet, object to)
    {
        var self = (EnbNotifyEmotePacket*)packet;
        if (((EnbClientBase)to).FindClientObjectByObjectId(self->GameId) is not { } obj) EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, EnbPacketProcess.File, 0x902);
        else EnbEmoteData.FindOrCreate(obj, true)->Queue(self->Emote);
        return true;
    }

    /// <summary>0xB7: 0073AE40. A line for every note with its number, its title and its time, then how to read one. The last letter of a line is cut: it is ctime's line end (of "(null)" the bracket).</summary>
    public static bool NoteList(EnbPacket* packet, object to)
    {
        var self = (EnbNoteListPacket*)packet;
        var sclient = SClient(to);
        Span<byte> time = stackalloc byte[EnbCTime.Size];
        Span<byte> line = stackalloc byte[0x80];
        for (var node = self->Head->Next; node != self->Head; node = node->Next)
        {
            int number = (int)node->Note.Field00;
            int digits = 1;
            for (int rest = number / 10; rest != 0; rest /= 10) digits++;
            if (number < 0) digits++;
            int at = Math.Max(0, 3 - digits);           // %3d
            line[..at].Fill((byte)' ');
            number.TryFormat(line[at..], out int written, default, System.Globalization.CultureInfo.InvariantCulture);
            at += written;
            at += Put(line[at..], " : "u8);
            at += Put(line[at..], Title(node->Note.Title));
            at += Put(line[at..], " : "u8);
            at += Put(line[at..], EnbCTime.Format((int)node->Note.Field04, time));
            Add(sclient, line, at - 1);
        }
        Add(sclient, "Usage: /mail read X or /mail delete X\0"u8);
        return true;
    }

    /// <summary>0xB8: 0073AF80. Who wrote it (the title), when, and each line of the text; empty lines are left out (008B7C60 with "\r\n").</summary>
    public static bool NoteContent(EnbPacket* packet, object to)
    {
        var self = (EnbNoteContentPacket*)packet;
        var sclient = SClient(to);
        Span<byte> line = stackalloc byte[0x80];
        Span<byte> time = stackalloc byte[EnbCTime.Size];
        int at = Put(line, "From: "u8);
        at += Put(line[at..], Title(self->Title));
        Add(sclient, line, at);
        at = Put(line, "Sent: "u8);
        at += Put(line[at..], EnbCTime.Format((int)self->Field0C, time));
        Add(sclient, line, at - 1);
        // The packet's own text: a 0 for the line end while its line is shown.
        for (byte* text = self->Text; ;)
        {
            while (*text is (byte)'\r' or (byte)'\n') text++;
            if (*text == 0) return true;
            byte* end = text;
            while (*end is not ((byte)'\r' or (byte)'\n' or 0)) end++;
            byte kept = *end;
            *end = 0;
            sclient.AddChatMessage(NoteColour, text, false);
            *end = kept;
            text = end;
        }
    }

    // A title without a 0 ends with its 0x41 bytes; retail reads on.
    private static ReadOnlySpan<byte> Title(byte* title)
    {
        var text = new ReadOnlySpan<byte>(title, TitleSize);
        int end = text.IndexOf((byte)0);
        return end < 0 ? text : text[..end];
    }

    private static int Put(Span<byte> to, ReadOnlySpan<byte> text)
    {
        text.CopyTo(to);
        return text.Length;
    }

    private static void Add(IEnbPacketSClient sclient, Span<byte> line, int length)
    {
        line[length] = 0;
        Add(sclient, line);
    }

    private static void Add(IEnbPacketSClient sclient, ReadOnlySpan<byte> line)
    {
        fixed (byte* text = line) sclient.AddChatMessage(NoteColour, text, false);
    }

    /// <summary>0xBD: 0073DAA0. What came of a call for a group. In a station nothing. Whether the player looks for one stands at +0x13C0; the window hears of it unless the player leads the group. Reported:
    /// no main view (0xC3D), no such window (0xC40), an unknown kind (0xC61).</summary>
    public static bool CallForGroup(EnbPacket* packet, object to)
    {
        var self = (EnbCtaResponsePacket*)packet;
        var sclient = SClient(to);
        if (IEnbPacketSClient.IsInAvatarPresentationMode(sclient)) return true;
        if (sclient.MainView1354 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B97A04, EnbPacketProcess.File, 0xC3D);
            return true;
        }
        if (sclient.ServerGroup1D8 is not { } window)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B979F0, EnbPacketProcess.File, 0xC40);
            return true;
        }
        switch (self->RequestType)
        {
            case 0xD: break;
            case 0xE:
                sclient.LooksForGroup13C0 = false;
                if (!sclient.IsGroupLeader()) window.StopLooking();
                break;
            case 0xF:
                sclient.LooksForGroup13C0 = true;
                if (!sclient.IsGroupLeader()) window.StartLooking();
                break;
            case 0x11: window.OfferPlayer(self->AvatarId); break;
            default: EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, EnbPacketProcess.File, 0xC61); break;
        }
        return true;
    }

    /// <summary>0xBE: 0073DC60 with 0074E710.</summary>
    public static bool OfferAction(EnbPacket* packet, object to)
    {
        var self = (EnbConfirmedActionOfferPacket*)packet;
        SClient(to).OfferAction(self->Message.CStr(), self->Id, (int)self->Type);
        return true;
    }

    /// <summary>0xBF: 0073DCB0 with 0074EB00.</summary>
    public static bool EndAction(EnbPacket* packet, object to)
    {
        var self = (EnbConfirmedActionTimeoutPacket*)packet;
        SClient(to).EndAction((int)self->Type, self->Id);
        return true;
    }
}
