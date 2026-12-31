using System.Globalization;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The windows the chat window has for its lists. Retail gives them copies of the texts, which they free; here they take their own copy of what they keep:
/// <see cref="EnbFriendsWindow"/>, <see cref="EnbIgnoredWindow"/>, <see cref="EnbChannelMembersWindow"/>, <see cref="EnbGuildWindow"/>. Nobody makes the window of the channels.</summary>
public unsafe interface IEnbServerFriends
{
    /// <summary>005913E0(names, the texts beside them).</summary>
    void ShowList(EnbHeapVector<EnbHeapString>* names, EnbHeapVector<EnbHeapString>* texts);
    /// <summary>005916B0(name, text).</summary>
    void Add(EnbHeapString* name, EnbHeapString* text);
    /// <summary>00591880(name).</summary>
    void Remove(EnbHeapString* name);
}

/// <summary>The chat window's +0xD8: who is ignored.</summary>
public unsafe interface IEnbServerIgnored
{
    /// <summary>005DA600.</summary>
    void ShowList(EnbHeapVector<EnbHeapString>* names);
    /// <summary>005DA780.</summary>
    void Add(EnbHeapString* name);
    /// <summary>005DA8C0.</summary>
    void Remove(EnbHeapString* name);
}

/// <summary>The chat window's +0xE4: the channels, or who is in one (005E7500, 0x120 bytes). Retail has the class and makes none: nobody calls its constructor, and the chat only ever sets the place to 0. So what the server says
/// of the channels comes into the lines of the chat.</summary>
public unsafe interface IEnbServerChannels
{
    /// <summary>+0xA0: 0 the channels, 1 who is in one.</summary>
    int PageA0 { get; }
    /// <summary>005E8E30(page, names).</summary>
    void ShowList(int page, EnbHeapVector<EnbHeapString>* names);
    /// <summary>005E8FF0(page, name).</summary>
    void Add(int page, EnbHeapString* name);
    /// <summary>005E9160(page, name).</summary>
    void Remove(int page, EnbHeapString* name);
}

/// <summary>The chat window's +0xE8: who is in a private channel.</summary>
public unsafe interface IEnbServerMembers
{
    /// <summary>005E5D70.</summary>
    void ShowList(EnbHeapVector<EnbHeapString>* names);
    /// <summary>005E5EF0.</summary>
    void Add(EnbHeapString* name);
    /// <summary>005E6030.</summary>
    void Remove(EnbHeapString* name);
}

/// <summary>The chat window's +0xE0: the guild.</summary>
public unsafe interface IEnbServerGuild
{
    /// <summary>+0x7C: it is open.</summary>
    bool Open7C { get; }
    /// <summary>0081BF40: it asks the server for its list ("gc_list_all").</summary>
    void AskForList();
    /// <summary>0081C380: the members, a line each.</summary>
    void ShowMembers(EnbHeapVector<EnbHeapString>* lines);
    /// <summary>0081C1F0, or 0081C060 when its window for texts (+0xBC) is open.</summary>
    void ShowTexts(EnbHeapVector<EnbHeapString>* lines);
    /// <summary>0081C5E0(what 0xD2 says of a rank, in its order).</summary>
    void SetPermissions(uint a, uint b, uint c, uint d);
    /// <summary>0081C630: the names of the ranks.</summary>
    void SetRankNames(EnbHeapVector<EnbGuildRankName>* ranks);
}

/// <summary>Process_Packet of the chat server's packets: 0xA4 its lists, 0xA5 what happens, 0xA6 what was refused. As in retail a kind that stands in no case does nothing. Not as in retail: a line longer
/// than its buffer ends there; retail reads on behind it.</summary>
internal static unsafe class EnbServerChatProcess
{
    private const int Grey = 0x17, Yellow = 0x13;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0xA4: 0073CC90. A list goes to its window, and without one into the chat. Kind 4, for which there is a headline, does nothing (0073CD36).</summary>
    public static bool ChatList(EnbPacket* packet, object to)
    {
        var self = (EnbChatListPacket*)packet;
        var sclient = SClient(to);
        if (sclient.ServerChat127C is not { } chat) return true;
        var names = &self->Texts20;
        Span<byte> line = stackalloc byte[0x200];
        switch (self->Field0C)
        {
            case 0:
                if (chat.FriendsDC is { } friends)
                {
                    friends.ShowList(names, &self->Texts30);
                    return true;
                }
                Say(sclient, Grey, "Friends:\0"u8);
                break;
            case 1:
                if (chat.IgnoredD8 is { } ignored)
                {
                    ignored.ShowList(names);
                    return true;
                }
                Say(sclient, Grey, "Ignored:\0"u8);
                break;
            case 2:
                if (chat.ChannelsE4 is { PageA0: 1 } members)
                {
                    members.ShowList(1, names);
                    return true;
                }
                if (chat.MembersE8 is { } window)
                {
                    window.ShowList(names);
                    return true;
                }
                Say(sclient, Grey, Format(line, "Members of channel %s:"u8, self->Text10.CStr()));
                break;
            case 3:
                if (chat.ChannelsE4 is { PageA0: 0 } channels)
                {
                    channels.ShowList(0, names);
                    return true;
                }
                Say(sclient, Grey, "Active channels:\0"u8);
                break;
            default: return true;
        }
        if (names->Count == 0) Say(sclient, Grey, "<none>\0"u8);
        for (var name = names->First; name != names->Last; name++) sclient.AddChatMessage(Grey, name->CStr(), false);
        return true;
    }

    /// <summary>0xA5: 0073B150. Text24 is who did it, Text14 its name for the window over a ship, Text34 to whom, Text44 the channel up to a '`', Text54 what was said or to whom.</summary>
    public static bool ChatEvent(EnbPacket* packet, object to)
    {
        var self = (EnbChatEventPacket*)packet;
        var sclient = SClient(to);
        if (self->Field0C == 3 && ShowGroupSign(sclient, self)) return true;
        if (sclient.ServerChat127C is not { } chat) return true;
        EnbHeapString channel = default;
        channel.ConstructCopy(in self->Text44);
        for (uint i = 0; i < channel.Length; i++)
        {
            if (channel.Span[(int)i] != '`') continue;
            channel.Assign(self->Text44.CStr(), i);
            break;
        }
        Event(sclient, chat, self, &channel);
        channel.Destruct();
        return true;
    }

    // A sign for the group: "<S>", 0 or 1, the name, a '`' and the text. Without a window for it it is lost. False: it is a line like any other.
    private static bool ShowGroupSign(IEnbPacketSClient sclient, EnbChatEventPacket* self)
    {
        byte* text = self->Text54.CStr();
        if (!StartsWith(self->Text44.CStr(), "group"u8) || text[0] != '<' || text[1] != 'S' || text[2] != '>' || text[3] is not ((byte)'0' or (byte)'1')) return false;
        byte* tick = text + 4;
        while (*tick is not (0 or (byte)'`')) tick++;
        if (*tick == 0) return false;
        EnbHeapString name = default;
        name.Construct();
        name.Assign(text + 4, (uint)(tick - text - 4));
        sclient.ServerGroup1D8?.ShowSign(tick + 1, name.CStr(), text[3] - '0');
        name.Destruct();
        return true;
    }

    private static void Event(IEnbPacketSClient sclient, IEnbServerChat chat, EnbChatEventPacket* self, EnbHeapString* channelText)
    {
        byte* channel = channelText->CStr(), over = self->Text14.CStr(), who = self->Text24.CStr(), whom = self->Text34.CStr(), said = self->Text54.CStr();
        bool flag = self->Field10 != 0;
        Span<byte> line = stackalloc byte[0x400];
        line[0] = 0;
        switch (self->Field0C)
        {
            case 1: Say(sclient, 0, Format(line, "%s logged in."u8, who)); return;
            case 2: Say(sclient, 0, Format(line, "%s logged out."u8, who)); return;
            case 3:
                if (StartsWith(channel, "Sector"u8))
                {
                    sclient.AddChatMessage(2, said, false);
                    sclient.MarkSpeaker(over, 2);
                    return;
                }
                Format(line, "[%s] %s: %s"u8, channel, who, said);
                int kind = StartsWith(channel, "Group"u8) ? 4 : StartsWith(channel, "Guild"u8) ? 8 : 0;
                if (kind == 0)
                {
                    sclient.MarkSpeaker(over, KindOf(channel));
                    break;
                }
                Say(sclient, kind, line);
                sclient.MarkSpeaker(over, kind);
                return;
            case 4: Whisper(sclient, chat, self, Format(line, "%s (private): %s"u8, who, said)); return;
            case 5:
                sclient.AddChatMessage(7, said, false);
                sclient.MarkSpeaker(over, 7);
                return;
            case 6: Format(line, "[system] %s: %s"u8, who, said); break;
            case 7:
            case 8:
                if (StartsWith(channel, "Sector"u8)) return;
                bool comes = self->Field0C == 7;
                chat.ChannelChanged(self->Field0C, channelText, &self->Text14, flag);
                if (chat.MembersE8 is { } members)
                {
                    if (comes) members.Add(&self->Text14);
                    else members.Remove(&self->Text14);
                }
                else if (chat.ChannelsE4 is { } channels)
                {
                    if (comes) channels.Add(1, &self->Text14);
                    else channels.Remove(1, &self->Text14);
                }
                if (Is(channel, "guild"u8) && sclient.IsInGuild() && chat.GuildE0 is { Open7C: true } guild) guild.AskForList();
                return;
            case 9:
                EnbHeapString nobody = default;
                nobody.Construct();
                chat.ChannelChanged(9, channelText, &nobody, flag);
                nobody.Destruct();
                Format(line, "[%s] New Channel Created."u8, channel);
                if (sclient.ServerLines1280 is { } lines)
                {
                    Span<byte> joined = stackalloc byte[0x80];
                    fixed (byte* text = Format(joined, "You have joined channel %s"u8, channel), style = "MessageLine\0"u8) lines.Show(text, 3000, style, EnbMessageProcess.QueuePriority);
                }
                break;
            case 0xB: Format(line, "%s removed channel %s."u8, who, channel); break;
            case 0xC: Format(line, "[%s] %s invited %s."u8, channel, who, said); break;
            case 0xD: Format(line, "[%s] %s uninvited %s."u8, channel, who, said); break;
            case 0xE: Format(line, "[%s] %s gagged %s."u8, channel, who, said); break;
            case 0xF: Format(line, "[%s] %s ungagged %s."u8, channel, who, said); break;
            case 0x10:
                Leaves(chat, &self->Text54);
                Format(line, "[%s] %s banned %s."u8, channel, who, said);
                break;
            case 0x11: Format(line, "[%s] %s unbanned %s."u8, channel, who, said); break;
            case 0x12:
                Leaves(chat, &self->Text54);
                Format(line, "[%s] %s kicked %s."u8, channel, who, whom);        // Text34, not Text54
                break;
            case 0x13:
                chat.IgnoredD8?.Add(&self->Text54);
                Say(sclient, 0, Format(line, "%s is now ignoring %s."u8, who, said));
                return;
            case 0x14:
                chat.IgnoredD8?.Remove(&self->Text54);
                Say(sclient, 0, Format(line, "%s is no longer ignoring %s."u8, who, said));
                return;
            case 0x15:
                chat.FriendsDC?.Add(&self->Text54, &self->Text64);
                Say(sclient, 0, Format(line, "%s is now friends with %s."u8, who, said));
                return;
            case 0x16:
                chat.FriendsDC?.Remove(&self->Text54);
                Say(sclient, 0, Format(line, "%s is no longer friends with %s."u8, who, said));
                return;
            case 0x17:
                chat.ChannelChanged(0x17, channelText, &self->Text34, flag);
                if (*who != 0) Format(line, "[%s] %s added %s to the channel owner list."u8, channel, who, whom);
                else Format(line, "[%s] The system has added %s to the channel owner list."u8, channel, whom);
                break;
            case 0x18:
                chat.ChannelChanged(0x18, channelText, &self->Text34, flag);
                if (*who != 0) Format(line, "[%s] %s removed %s from the channel owner list."u8, channel, who, whom);
                else Format(line, "[%s] The system has removed %s from the channel owner list."u8, channel, whom);
                break;
            case 0x19: Say(sclient, Yellow, "Only members of your Friends List may see if you are online.\0"u8); return;
            case 0x1A: Say(sclient, Yellow, "All players may see you on their Friends List.\0"u8); return;
            case 0x1B: Say(sclient, 0, Format(line, "%s has been gagged by GM %s."u8, said, over)); return;
            case 0x1C: Say(sclient, 0, Format(line, "GM %s has removed the gag on %s."u8, over, said)); return;
            default: return;
        }
        if (line[0] != 0) Say(sclient, KindOf(channel), line);
    }

    // Case 4. Without a name nothing. Whoever is in sight speaks with what is behind the texts, and the player's own words are no line. Else, and for a speech that does not end within its block, only the line.
    private static void Whisper(IEnbPacketSClient sclient, IEnbServerChat chat, EnbChatEventPacket* self, ReadOnlySpan<byte> line)
    {
        if (self->Text14.Ptr == null) return;
        byte* over = self->Text14.CStr();
        EnbClientAvatarObject? avatar = null;
        uint id = 0;
        if (self->DataSize != 0 && ((EnbClientBase)sclient).FindObjectByName(self->Text14.Span) is { } obj && EnbChatEditStream.IsWhole(self->Data, self->DataSize))
        {
            id = obj.ObjectId;
            avatar = sclient.FindAvatar(id);
        }
        if (avatar == null) chat.HeardFrom(over);
        else
        {
            avatar.Say(self->Data, self->DataSize, true);
            if (((EnbClientBase)sclient).PlayerObjectId == id) return;
            chat.SetSpeaker(id);
            if (!avatar.FE8.HasText()) return;
        }
        Say(sclient, 3, line);
        sclient.MarkSpeaker(over, 3);
        EnbRslSoundSystem.LoadAudioResource("private_message_beep\0"u8, 2);
        chat.HeardFrom(over);
    }

    private static void Leaves(IEnbServerChat chat, EnbHeapString* name)
    {
        if (chat.ChannelsE4 is { PageA0: 1 } channels) channels.Remove(1, name);
        chat.MembersE8?.Remove(name);
    }

    /// <summary>The colour of a public channel: General, Out of Context, Market, New Players, one with a number above 0 before its name, that of a people, any other.</summary>
    internal static int KindOf(byte* channel)
    {
        if (Is(channel, "General"u8)) return 9;
        if (Is(channel, "Out of Context"u8)) return 10;
        if (Is(channel, "Market"u8)) return 0xC;
        if (Is(channel, "New Players"u8)) return 0xB;
        if (Number(channel) > 0) return 0xD;
        return Is(channel, "Terran"u8) || Is(channel, "Jenquai"u8) || Is(channel, "Progen"u8) ? 0xE : 0xF;
    }

    // _stricmp 00A2A9A0.
    private static bool Is(byte* text, ReadOnlySpan<byte> other) => System.Text.Ascii.EqualsIgnoreCase(TextOf(text), other);
    private static ReadOnlySpan<byte> TextOf(byte* text) => System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    // atoi 00A27762: blanks, a sign, the digits; it goes round at 32 bits.
    private static int Number(byte* text)
    {
        while (*text is (byte)' ' or (>= 9 and <= 13)) text++;
        bool below = *text == '-';
        if (*text is (byte)'-' or (byte)'+') text++;
        int number = 0;
        for (; *text is >= (byte)'0' and <= (byte)'9'; text++) number = unchecked(number * 10 + (*text - '0'));
        return below ? unchecked(-number) : number;
    }

    // _strnicmp 00A3EE70 over the length of the second.
    private static bool StartsWith(byte* text, ReadOnlySpan<byte> start) => TextOf(text) is var all && all.Length >= start.Length && System.Text.Ascii.EqualsIgnoreCase(all[..start.Length], start);

    /// <summary>What 00BF3188 has for each error (written at the start by 00830AA0's file; as Next's DecodeChatErrorReason has them).</summary>
    private static ReadOnlySpan<byte> Reason(uint error)
    {
        switch (error)
        {
            case 0: return "ok\0"u8;
            case 1: return "unknown_error\0"u8;
            case 2: return "invalid channel\0"u8;
            case 3: return "invalid parameter\0"u8;
            case 4: return "invalid person\0"u8;
            case 5: return "duplicate name\0"u8;
            case 6: return "not a member\0"u8;
            case 7: return "already\0"u8;
            case 8: return "is ignored\0"u8;
            case 9: return "is gagged\0"u8;
            case 10: return "is banned\0"u8;
            case 11: return "is system channel\0"u8;
            case 12: return "need password\0"u8;
            case 13: return "wrong password\0"u8;
            case 14: return "no permission\0"u8;
            case 15: return "bad name\0"u8;
            case 16: return "no memory\0"u8;
            case 17: return "yourself\0"u8;
            case 18: return "reached max limit\0"u8;
        }
        EnbRetailReport.ReportFailIfTriggered(0x00BA91C8, 0x00BA9030, 0x90);
        return "bad chat error\0"u8;
    }

    /// <summary>0xA6: 0073D170. Text14 is who, Text24 the channel, Text34 a value. Error 0: what was done; else what the request (+0x10) could not do and why. The chat window hears itself why a channel stays
    /// closed (00567DF0). The reason "is_gagged" that two requests ask for is none of the list's ("is gagged"), so their other line is said.</summary>
    public static bool ChatError(EnbPacket* packet, object to)
    {
        var self = (EnbChatErrorPacket*)packet;
        var sclient = SClient(to);
        if (sclient.ServerChat127C is not { } chat) return true;
        byte* who = self->Text14.CStr(), channel = self->Text24.CStr();
        Span<byte> line = stackalloc byte[0x100];
        line[0] = 0;
        int error = self->Field0C;
        if (error == 0)
        {
            switch (self->Field10)
            {
                case 3: Format(line, "Message sent to all users."u8); break;
                case 5: Format(line, "Removed channel %s."u8, channel); break;
                case 0x14: Format(line, "Kicked %s from channel %s."u8, who, channel); break;
                case 0x15: Format(line, "Set channel %s access to %s."u8, channel, self->Text34.CStr()); break;
                case 0x16:
                    Format(line, "A password has been set for channel %s."u8, channel);
                    EnbRslSoundSystem.LoadAudioResource("success_1.wav\0"u8, 2);
                    break;
            }
        }
        else
        {
            fixed (byte* why = Reason((uint)error)) Refused(chat, self->Field10, error, line, who, channel, self->Text34.CStr(), why);
        }
        if (line[0] != 0) Say(sclient, Yellow, line);
        return true;
    }

    private static void Refused(IEnbServerChat chat, int request, int error, Span<byte> line, byte* who, byte* channel, byte* value, byte* why)
    {
        switch (request)
        {
            case 0:
                if (Is(why, "is_gagged"u8)) Format(line, "Chat disabled. You have been gagged by a GM"u8);
                else Format(line, "Could not speak on %s. (%s)"u8, channel, why);
                break;
            case 1:
                if (error == 4) Format(line, "%s is not online at this time."u8, who);
                else Format(line, "Could not broadcast to %s. (%s)"u8, who, why);
                break;
            case 2:
                if (Is(why, "is_gagged"u8)) Format(line, "Chat disabled. You have been gagged by a GM"u8);
                else Format(line, "Could not speak locally. (%s)"u8, why);
                break;
            case 3: Format(line, "Could not broadcast to all. (%s)"u8, why); break;
            case 4: Format(line, "Could not insert channel %s. (%s)"u8, channel, why); break;
            case 5: Format(line, "Could not remove channel %s. (%s)"u8, channel, why); break;
            case 6:
                if (error is 10 or 12 or 13)
                {
                    chat.ChannelRefused(error);
                    if (error == 10) Format(line, "You have been banned from entering channel: %s"u8, channel);
                }
                else if (!StartsWith(channel, "Sector"u8))
                {
                    chat.ChannelRefused(2);
                    Format(line, "Could not enter channel %s. (%s)"u8, channel, why);
                }
                break;
            case 7: Format(line, "Could not exit channel %s. (%s)"u8, channel, why); break;
            case 8:
                if (error == 7) Format(line, "%s is already on your friend list."u8, who);
                else if (error == 0x11) Format(line, "You cannot add yourself to the friend list."u8);
                else Format(line, "Could not add %s to your friend list. (%s)"u8, who, why);
                break;
            case 9: Format(line, "Could not remove %s from your friend list. (%s)"u8, who, why); break;
            case 0xA:
                if (error == 7) Format(line, "%s is already on your ignore list."u8, who);
                else if (error == 0x11) Format(line, "You cannot ignore yourself."u8);
                else Format(line, "Could not add %s to your ignore list. (%s)"u8, who, why);
                break;
            case 0xB: Format(line, "Could not remove %s from your ignore list. (%s)"u8, who, why); break;
            case 0xC:
            case 0xD: Format(line, "Could not invite %s to %s. (%s)"u8, who, channel, why); break;
            case 0xE: Format(line, "Could not ban %s from %s. (%s)"u8, value, channel, why); break;         // Text34, as in the next one; Text14 in all others
            case 0xF: Format(line, "Could not unban %s from %s. (%s)"u8, value, channel, why); break;
            default: Moderated(request, line, who, channel, why); break;
        }
    }

    private static void Moderated(int request, Span<byte> line, byte* who, byte* channel, byte* why)
    {
        switch (request)
        {
            case 0x10:
                if (Is(why, "already"u8)) Format(line, "That person is already gagged on %s."u8, channel);
                else Format(line, "Could not gag %s on %s. (%s)"u8, who, channel, why);
                break;
            case 0x11: Format(line, "That person is not gagged on %s"u8, channel); break;
            case 0x12: Format(line, "Could not add %s as owner of channel %s. (%s)"u8, who, channel, why); break;
            case 0x13: Format(line, "Could not remove %s as owner of channel %s. (%s)"u8, who, channel, why); break;
            case 0x14: Format(line, "Could not kick %s from %s. (%s)"u8, who, channel, why); break;
            case 0x15: Format(line, "Could not set access on channel %s. (%s)"u8, channel, why); break;
            case 0x16: Format(line, "Could not set password on channel %s. (%s)"u8, channel, why); break;
            case 0x1F: Format(line, "You do not have permission to GM Gag"u8); break;
            case 0x20: Format(line, "You do not have permission to GM Ungag"u8); break;
            default:
                Span<byte> number = stackalloc byte[12];
                request.TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                number[length] = 0;
                fixed (byte* text = number) Format(line, "ERROR: error handling unknown request %s (%s)"u8, text, why);      // %d in retail
                break;
        }
    }

    private static void Say(IEnbPacketSClient sclient, int kind, ReadOnlySpan<byte> line)
    {
        fixed (byte* text = line) sclient.AddChatMessage(kind, text, false);
    }

    /// <summary>_snprintf 00A26513 with "%s" alone; the line has a 0 at its end whatever comes.</summary>
    internal static ReadOnlySpan<byte> Format(Span<byte> to, ReadOnlySpan<byte> format, byte* a = null, byte* b = null, byte* c = null)
    {
        int at = 0, most = to.Length - 1;
        for (int i = 0; i < format.Length && at < most; i++)
        {
            if (format[i] != '%')
            {
                to[at++] = format[i];
                continue;
            }
            i++;                        // the s
            for (byte* text = a; *text != 0 && at < most; text++) to[at++] = *text;
            a = b;
            b = c;
        }
        to[at] = 0;
        return to[..(at + 1)];
    }
}
