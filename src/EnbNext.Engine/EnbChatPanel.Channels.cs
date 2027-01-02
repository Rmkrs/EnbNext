using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The windows <see cref="EnbChatPanel"/> opens (<see cref="EnbChatPanel.MakePage"/>), each with its constructor and what it is told.</summary>
public enum EnbChatPage
{
    /// <summary>005C8DB0(sclient, from the chat): which channels are heard (<see cref="EnbOptionChannelsWindow"/>).</summary>
    Channels,
    /// <summary>005C9910(sclient, what, from the chat): 0 the messages, 1 the camera (<see cref="EnbOptionMessagesWindow"/>).</summary>
    Messages,
    /// <summary>005CEDD0(sclient, what, from the chat): 0 the graphics, 1 the sound, 2 the interface (<see cref="EnbOptionSliderWindow"/>).</summary>
    Options,
    /// <summary>005CA010(sclient, from the chat): the keys (<see cref="EnbOptionKeysWindow"/>).</summary>
    Controls,
    /// <summary>005CE240(sclient): the menu of the options (<see cref="EnbOptionsMenuWindow"/>).</summary>
    OptionsMenu,
    /// <summary>005CE700(sclient, 1): the way out (<see cref="EnbQuitWindow"/>).</summary>
    OptionsMenu2,
    /// <summary>005C8870(sclient, 0 or 1) (<see cref="EnbOptionsQuestionWindow"/>).</summary>
    OptionsQuestion,
    /// <summary>005CC350(sclient, names, texts, "Chat Font Settings"): the fonts "FONT_CHAT_LINE_00" and, with two rectangles of lines, "FONT_CHAT_LINE_01" (<see cref="EnbOptionFontsWindow"/>).</summary>
    Fonts,
    /// <summary>005D8C40(sclient): who is ignored (<see cref="EnbIgnoredWindow"/>).</summary>
    Ignored,
    /// <summary>0058F210(sclient) (<see cref="EnbFriendsWindow"/>).</summary>
    Friends,
    /// <summary>00819420(sclient) (<see cref="EnbGuildWindow"/>).</summary>
    Guild,
    /// <summary>005E4160(sclient): who is in the private channel (<see cref="EnbChannelMembersWindow"/>).</summary>
    Members,
    /// <summary>005E9410(sclient, what, the channel) (<see cref="EnbPrivateChannelWindow"/>).</summary>
    PrivateChannel,
    /// <summary>005EAB40(sclient, 0 or 1) (<see cref="EnbJoinChannelWindow"/>).</summary>
    JoinChannel,
    /// <summary>005E6290(sclient, 0..2): the password of a channel (<see cref="EnbChannelPasswordWindow"/>).</summary>
    ChannelPassword,
    /// <summary>ConstructGroupFinderWindow(sclient) (<see cref="EnbGroupFinderWindow"/>).</summary>
    GroupFinder,
    /// <summary>0057BAD0(sclient): the commands (<see cref="EnbCommandsWindow"/>).</summary>
    Commands,
    /// <summary>005D33B0(sclient): to call for help (<see cref="EnbHelpWindow"/>).</summary>
    Help,
    /// <summary>005AAE40(sclient) (<see cref="EnbCaptainsLogWindow"/>).</summary>
    CaptainsLog,
    /// <summary>005DAE90(sclient, what, its title, 0): the browser with 0 "Knowledgebase", 5 "Credits", 6 "Online Manual" (<see cref="EnbPopupBrowserWindow"/>).</summary>
    Browser,
    /// <summary>Not in the original client: a page of its options (<see cref="EnbOptionNextWindow"/>).</summary>
    Own,
}

/// <summary>Hears the lines of the chat beside retail's own window (<see cref="EnbSClient.ChatListener"/>).</summary>
public interface IEnbChatListener
{
    /// <summary>A line with its head, on the retail heap; it is gone after the call.</summary>
    void Add(int kind, ref readonly EnbHeapString line);
}

/// <summary>The channels, the menus and the lines that come in (raw 00567760, 0056B700, 005689D0 and 00569A00 at their calls).</summary>
public unsafe partial class EnbChatPanel
{
    private const int ChannelMenu = 0, OptionsMenu = 2, HelpMenu = 3, EmoteMenu = 4;
    private const int LastNames = 3, Writers = 5;
    /// <summary>The kinds of the lines the panel itself says.</summary>
    private const int Error = 0x11, Notice = 0x13;
    /// <summary>Where a line can go: one of the first of these, the private channel, a public one, one of the three last names (6..8), who wrote last.</summary>
    private const int PrivateChannel = 4, PublicChannel = 5, FirstName = 6, Reply = 9;

    /// <summary>+0xC0..+0xD0: the menus, and +0xD4 the one that was touched last.</summary>
    private readonly EnbComboBox?[] _menusC0 = new EnbComboBox?[Menus];
    internal ReadOnlySpan<EnbComboBox?> MenusC0 => _menusC0;
    private EnbComboBox? _openD4;
    /// <summary>+0xF8: the window that is open beside the chat, and +0xFC the one that comes next.</summary>
    internal EnbInterfaceWindow? PageF8 { get; private set; }
    internal int NextPageFC { get; private set; }
    /// <summary>+0x104: the window of the options, when they were not opened here, and +0x108 the next one; +0x10C they came from their menu.</summary>
    internal EnbInterfaceWindow? Page104 { get; private set; }
    internal int NextPage108 { get; private set; }
    private bool _fromMenu10C;
    /// <summary>+0x10D: the open window is that of the fonts.</summary>
    private bool _fontsOpen10D;
    private static readonly EnbSignalHandler<EnbFontChangedEvent> s_onFonts = static (object target, ref EnbFontChangedEvent _, nuint _, object? _) => ((EnbChatPanel)target).Window138?.FontChanged();
    /// <summary>+0x144: where a line goes when nothing else is said, and +0x148 where it goes now.</summary>
    internal int DefaultChannel144 { get; private set; }
    internal int Channel148 { get; private set; }
    /// <summary>+0x14C: the last name that was chosen, 6..8; +0x150 which of the five who wrote.</summary>
    private int _lastName14C = FirstName;
    internal int Writer150 { get; private set; }
    /// <summary>+0x158: the last three to whom a word went; +0x188 the last five who wrote; +0x1D8 the last of them.</summary>
    private readonly EnbHeapString[] _names158 = new EnbHeapString[LastNames], _writers188 = new EnbHeapString[Writers];
    private EnbHeapString _lastWriter1D8;
    /// <summary>+0x1F0: no button is pressed since the menu of the answers came.</summary>
    private bool _released1F0;
    /// <summary>+0x1F4: the name of the place +0x144; +0x204 the public channel.</summary>
    private EnbHeapString _label1F4, _public204;
    /// <summary>+0x214: the private channel; empty without one. +0x224: it belongs to the player.</summary>
    private EnbHeapString _private214;
    internal bool OwnsChannel224 { get; private set; }
    /// <summary>+0x225: the server has not yet answered the wish for a channel; the windows for them set it, and there is no other wish as long.</summary>
    internal bool AsksToJoin225 { get; set; }
    /// <summary>+0x227: the channels were asked for.</summary>
    private bool _joined227;
    /// <summary>+0x228: where a line can go now, with how many. The table of retail grows; it holds the 17 places and the private channel.</summary>
    private readonly EnbHeapString[] _destinations228 = new EnbHeapString[Places + 1];
    internal int Destinations { get; private set; }
    /// <summary>+0x238: the name of the place +0x148; +0x248 the name of the player it is.</summary>
    private EnbHeapString _place238, _player248;
    private bool _inGroup265, _inGuild266;

    private void ConstructTexts()
    {
        foreach (ref var text in _names158.AsSpan()) text.Construct();
        foreach (ref var text in _writers188.AsSpan()) text.Construct();
        foreach (ref var text in _destinations228.AsSpan()) text.Construct();
        _lastWriter1D8.Construct();
        _label1F4.Construct();
        _public204.Construct();
        _private214.Construct();
        _place238.Construct();
        _player248.Construct();
    }

    private void DestructTexts()
    {
        foreach (ref var text in _names158.AsSpan()) text.Destruct();
        foreach (ref var text in _writers188.AsSpan()) text.Destruct();
        foreach (ref var text in _destinations228.AsSpan()) text.Destruct();
        _lastWriter1D8.Destruct();
        _label1F4.Destruct();
        _public204.Destruct();
        _private214.Destruct();
        _place238.Destruct();
        _player248.Destruct();
    }

    private static void Set(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* characters = text)
        {
            if (text.IsEmpty) to.Erase(0, EnbHeapString.Npos);
            else to.Assign(characters, (uint)text.Length);
        }
    }

    // With the 0 at its end.
    private static ReadOnlySpan<byte> TextOf(ref readonly EnbHeapString text) => new(text.CStr(), (int)text.Length + 1);

    // SnprintfToBuffer 00A26513 with one "%s" into 0x40 bytes. Not as in retail: a longer text ends there; retail leaves it without its 0 and reads on.
    private static ReadOnlySpan<byte> Format(Span<byte> to, ReadOnlySpan<byte> format, ReadOnlySpan<byte> argument)
    {
        int end = argument.IndexOf((byte)0);
        var text = new EnbCrtSnprintf(to[..^1], format);
        text.Str(end < 0 ? argument : argument[..end]);
        text.End();
        to[^1] = 0;
        return to[..(to.IndexOf((byte)0) + 1)];
    }

    private void Say(int kind, ReadOnlySpan<byte> text) => _sclient.AddChatMessage(kind, text[^1] == 0 ? text[..^1] : text, false);

    // ---- the places ----

    /// <summary>00B7C530, and what 00568700 fills in when the client starts: the names, their options and their numbers.</summary>
    internal const int Places = 17;

    internal static ReadOnlySpan<byte> PlaceName(int i) => i switch
    {
        0 => "Broadcast"u8,
        1 => "Local"u8,
        2 => "Guild"u8,
        3 => "Group"u8,
        4 => "General"u8, // 00BA8C20 and on
        5 => "Out of Context"u8,
        6 => "Market"u8,
        7 => "New Players"u8,
        8 => "Terran"u8,
        9 => "Jenquai"u8,
        10 => "Progen"u8,
        11 => "Explorers"u8,
        12 => "Warriors"u8,
        13 => "Tradesmen"u8,
        14 => "Sentinels"u8,
        15 => "Defenders"u8,
        _ => "Enforcers"u8,
    };

    internal static ReadOnlySpan<byte> PlaceOption(int i) => i switch
    {
        0 => "Channel_Broadcast"u8,
        1 => "Channel_Local"u8,
        2 => "Channel_Guild"u8,
        3 => "Channel_Group"u8,
        4 => "Channel_General"u8, // 00B7D0C8
        5 => "Channel_OOC"u8,
        6 => "Channel_Market"u8,
        7 => "Channel_Newbie"u8,
        8 => "Channel_Terran"u8,
        9 => "Channel_Jenquai"u8,
        10 => "Channel_Progen"u8,
        11 => "Channel_Explorers"u8,
        12 => "Channel_Warriors"u8,
        13 => "Channel_Traders"u8,
        14 => "Channel_Sentinels"u8,
        15 => "Channel_Defenders"u8,
        _ => "Channel_Enforcers"u8, // 00B7CFCC
    };

    private static int PlaceNumber(int i) => i < PublicChannel - 1 ? i : PublicChannel;

    // The option is on, and the player is in a guild or a group when the place asks for it.
    private bool IsPlaceOpen(int i) => Options!.GetBoolean(PlaceOption(i)) && (i != 2 || _sclient.HasOwnGuild()) && (i != 3 || _sclient.IsInGroup());

    private void SetDefault(int channel)
    {
        DefaultChannel144 = channel;
        var option = Options!.FindInteger("Chat_Default_Channel"u8); // 00B7CC8C
        if (option != null) option->Value = channel;
    }

    private void KeepLabel()
    {
        var option = Options!.FindString("Channel_Label"u8); // 00B7CC7C
        if (option != null) option->Value.Assign(in _label1F4);
    }

    // In 005629E0.
    private void LoadChannel()
    {
        DefaultChannel144 = Options!.GetInteger("Chat_Default_Channel"u8);
        Options.GetString("Channel_Label"u8, ref _label1F4);
    }

    /// <summary>MainHudRebuildChatDestinationList 00565120: the places that are open, and the private channel.</summary>
    public void RebuildDestinations()
    {
        Destinations = 0;
        for (int i = 0; i < Places; i++)
        {
            if (IsPlaceOpen(i)) Set(ref _destinations228[Destinations++], PlaceName(i));
        }
        if (_private214.Length != 0) _destinations228[Destinations++].Assign(in _private214);
    }

    /// <summary>00565390(back) (RET 4): the next of the places, or the one before. A place that is no longer among them counts as the first. It is the place for all lines from then on.</summary>
    public void NextDestination(bool back)
    {
        if (Destinations == 0) return;
        int at = 0;
        for (int i = 0; i < Destinations; i++)
        {
            if (!_destinations228[i].Span.SequenceEqual(_place238.Span)) continue;
            at = i;
            break;
        }
        at = back ? (at < 1 ? Destinations : at) - 1 : at + 1 >= Destinations ? 0 : at + 1;
        _place238.Assign(in _destinations228[at]);
        bool found = false;
        for (int i = 0; i < Places && !found; i++)
        {
            if (!PlaceName(i).SequenceEqual(_place238.Span)) continue;
            Channel148 = PlaceNumber(i);
            found = true;
        }
        if (!found && _private214.Span.SequenceEqual(_place238.Span)) Channel148 = PrivateChannel;
        if (Window138 is { } window)
        {
            Span<byte> line = stackalloc byte[0x40];
            scoped ReadOnlySpan<byte> shown = default;
            switch (Channel148)
            {
                case PublicChannel:
                    _public204.Assign(in _place238);
                    window.SetDestination(shown = Format(line, "%s:"u8, _place238.Span)); // 00B7CEE8
                    break;
                case PrivateChannel:
                    window.SetDestination(shown = Format(line, "Private %s:"u8, _place238.Span)); // 00B7CEA8
                    break;
                case >= 0 and < PrivateChannel:
                    window.SetDestination(PlaceTitle(Channel148));
                    break;
            }
            if (Channel148 < FirstName)
            {
                SetDefault(Channel148);
                // With the ':' too, so that the menu does not find it among its texts (retail).
                if (Channel148 == PrivateChannel) Set(ref _label1F4, shown[..^1]);
                else _label1F4.Assign(in _place238);
                KeepLabel();
                OpenMenu(ChannelMenu);
            }
        }
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
    }

    // 00B7C2B8.
    private static ReadOnlySpan<byte> PlaceTitle(int channel) => channel switch { 0 => "Broadcast:\0"u8, 1 => "Local:\0"u8, 2 => "To Guild:\0"u8, _ => "To Group\0"u8 };

    /// <summary>SelectChatInputChannel 005646A0(channel) (RET 4): where the line that is typed goes. False, with a line that says why, when there is nobody or no such place; without a guild or a group the one before
    /// stays. A channel that is none is refused and reported; retail reads through a null.</summary>
    public bool SelectChannel(int channel)
    {
        int before = Channel148;
        Channel148 = channel;
        if (Window138 is not { } window) return true;
        Span<byte> line = stackalloc byte[0x40];
        switch (channel)
        {
            case Reply or >= FirstName and < Reply:
                _player248.Assign(in channel == Reply ? ref _lastWriter1D8 : ref _names158[channel - FirstName]);
                if (_player248.Length == 0)
                {
                    Say(Error, channel == Reply ? "No one to reply to."u8 : "No one to talk to."u8); // 00B7CF84, 00B7CF64
                    return false;
                }
                window.SetDestination(Format(line, "To %s:"u8, _player248.Span)); // 00B7CF7C
                _place238.Assign(in _player248);
                break;
            case 0 or 1 or 2 or 3:
                if (channel == 2 && !_sclient.HasOwnGuild() || channel == 3 && !_sclient.IsInGroup())
                {
                    Say(Error, channel == 2 ? "Not in a guild."u8 : "Not in a group."u8); // 00B7CF2C, 00B7CF18
                    Channel148 = before;
                    return false;
                }
                Set(ref _place238, PlaceName(channel));
                window.SetDestination(PlaceTitle(channel));
                break;
            case PrivateChannel:
                if (_private214.Length == 0)
                {
                    Say(Error, "Not subscribed to any private channel."u8); // 00B7CEB8
                    return false;
                }
                _place238.Assign(in _private214);
                window.SetDestination(Format(line, "Private %s:"u8, _private214.Span));
                break;
            case PublicChannel:
                if (_label1F4.Length == 0)
                {
                    Say(Error, "Not monitoring any public channel."u8); // 00B7CEEC
                    return false;
                }
                _place238.Assign(in _label1F4);
                window.SetDestination(Format(line, "%s:"u8, _label1F4.Span));
                break;
            case -1:
                Say(Error, "No valid default channel set."u8); // 00B7CF40
                return false;
            default:
                EnbRetailReport.ReportFailIfTriggered(0x00B7CD30, File, 0x7BC);
                Channel148 = before;
                return false;
        }
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
        return true;
    }

    /// <summary>00564F50: the place for all lines again.</summary>
    public bool SelectLastChannel()
    {
        _public204.Assign(in _label1F4);
        return SelectChannel(DefaultChannel144);
    }

    /// <summary>005658B0(name) (RET 4): a word to that player, who is among the last three from then on.</summary>
    public void SelectPlayer(byte* name)
    {
        for (int i = 0; i < LastNames; i++)
        {
            if (_names158[i].Compare(name) != 0) continue;
            _lastName14C = i + FirstName;
            SelectChannel(_lastName14C);
            return;
        }
        for (int i = LastNames - 1; i > 0; i--) _names158[i].Assign(in _names158[i - 1]);
        _names158[0].Assign(name);
        _lastName14C = FirstName;
        SelectChannel(FirstName);
    }

    /// <summary>00565BA0: the name of the player the line goes to, with its 0; 00568440: of the public channel; 005682C0: of the private one.</summary>
    public ReadOnlySpan<byte> Player => TextOf(in _player248);
    public ReadOnlySpan<byte> PublicName => TextOf(in _public204);
    public ReadOnlySpan<byte> PrivateName => TextOf(in _private214);
    /// <summary>+0x1D8: who wrote last.</summary>
    internal ReadOnlySpan<byte> LastWriter => TextOf(in _lastWriter1D8);
    /// <summary>Not in the original client: counts the private messages that came.</summary>
    internal int TimesHeard { get; private set; }
    internal ReadOnlySpan<byte> Writer(int i) => _writers188[i].Span;
    internal ReadOnlySpan<byte> Place => TextOf(in _place238);
    internal ReadOnlySpan<byte> Label => TextOf(in _label1F4);
    internal ReadOnlySpan<byte> PersonName => TextOf(in _name124);

    // ---- who can be answered ----

    /// <summary>00565D80(name) (RET 4): that player wrote. One more goes to the front of the five; the menu, when it is open, comes again.</summary>
    public void HeardFrom(byte* name)
    {
        _lastWriter1D8.Assign(name);
        TimesHeard++;
        for (int i = 0; i < Writers; i++)
        {
            if (_writers188[i].Compare(name) != 0) continue;
            Writer150 = i;
            return;
        }
        for (int i = Writers - 1; i > 0; i--) _writers188[i].Assign(in _writers188[i - 1]);
        _writers188[0].Assign(name);
        if (Reply1E8 is not { Open7C: true } menu) return;
        menu.Close();
        OpenReplyMenu(true);
    }

    /// <summary>00567540(on) (RET 4): the menu of those who wrote; none: a line says so.</summary>
    public void OpenReplyMenu(bool on)
    {
        if (Reply1E8!.Open7C || !on) return;
        _released1F0 = false;
        int count = 0;
        while (count < Writers && _writers188[count].Length != 0) count++;
        if (count == 0)
        {
            Say(Error, "Unable to reply - no one to reply to."u8); // 00B7CF9C
            return;
        }
        Reply1E8.SetNames(_writers188.AsSpan(0, count));
        Reply1E8.Open();
    }

    /// <summary>00567760 (raw): the one who was chosen is spoken to; a press beside the menu shuts it.</summary>
    private void StepReply()
    {
        var menu = Reply1E8!;
        if (!menu.Open7C) return;
        int chosen = menu.TakeChosen();
        if (chosen != 0)
        {
            if (chosen > 0)
            {
                Channel148 = Reply;
                Writer150 = chosen - 1;
                _player248.Assign(in _writers188[Writer150]);
                if (Window138 is { } window)
                {
                    window.SetDestination(Format(stackalloc byte[0x40], "To %s:"u8, _player248.Span));
                    EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2);
                }
                ((IEnbInterfaceClient)_sclient).OpenTell00744E70(true);
            }
            menu.Close();
        }
        if (!EnbInputHandlers.KeyboardQuery(1, 0) && !EnbInputHandlers.KeyboardQuery(2, 0)) _released1F0 = true;
        else if (_released1F0 && !EnbOwnSmallMenus.PressWaits)
        {
            _released1F0 = false;
            menu.Close();
        }
    }

    // ---- the private channel ----

    /// <summary>005680B0(name) (RET 4), in line in the two below: another private channel, or none.</summary>
    public void SetPrivateChannel(ReadOnlySpan<byte> name)
    {
        if (_private214.Span.SequenceEqual(name)) return;
        Set(ref _private214, name);
        OwnsChannel224 = false;
        OpenMenu(ChannelMenu);
    }

    /// <summary>005679A0(what, channel, who, it is the player) (RET 0x10): 7 somebody came into a channel, 8 left it, 9 a channel is made, 0x17 and 0x18 it has an owner more or less.</summary>
    public void ChannelChanged(int what, EnbHeapString* channel, EnbHeapString* who, bool isPlayer)
    {
        bool own = channel->Span.SequenceEqual(_private214.Span);
        switch (what)
        {
            case 7:
                if (!own) OwnsChannel224 = false;
                if (!isPlayer) break;
                EnbRslSoundSystem.LoadAudioResource("success_1.wav"u8, 2); // 00B79A4C
                AsksToJoin225 = false;
                break;
            case 8 when own && isPlayer:
                SetPrivateChannel(default);
                OwnsChannel224 = false;
                EnbRslSoundSystem.LoadAudioResource("success_1.wav"u8, 2);
                break;
            case 9:
                SetPrivateChannel(channel->Span);
                NextPageFC = 8;
                EnbRslSoundSystem.LoadAudioResource("success_1.wav"u8, 2);
                OwnsChannel224 = true;
                AsksToJoin225 = false;
                break;
            case 0x17 when own && isPlayer: OwnsChannel224 = true; break;
            case 0x18 when own && isPlayer: OwnsChannel224 = false; break;
        }
    }

    /// <summary>00567DF0(why) (RET 4): the channel is shut for the player; the window that asks again comes. Anything but 2, 10, 12 and 13 does nothing.</summary>
    public void ChannelRefused(int why)
    {
        switch (why)
        {
            case 2:
                NextPageFC = 4;
                SetPrivateChannel(default);
                break;
            case 10:
                NextPageFC = 3;
                SetPrivateChannel(default);
                break;
            case 0xC:
                NextPageFC = 6;
                AsksToJoin225 = false;
                return; // the only one without a sound
            case 0xD: NextPageFC = 7; break;
            default: return;
        }
        EnbRslSoundSystem.LoadAudioResource("cost.wav"u8, 2); // 00B7C134
        AsksToJoin225 = false;
    }

    // ---- the windows beside it ----

    /// <summary>What every place that opens a window makes; <paramref name="fromChat"/>: it lies beside the chat, not in the middle. Each comes with its chunk (<see cref="EnbChatPage"/>); until then nothing opens.</summary>
    internal virtual EnbInterfaceWindow? MakePage(EnbChatPage page, int what, bool fromChat) => page switch
    {
        EnbChatPage.Channels => new EnbOptionChannelsWindow(_sclient, fromChat),
        EnbChatPage.Messages => new EnbOptionMessagesWindow(_sclient, what, fromChat),
        EnbChatPage.Options => new EnbOptionSliderWindow(_sclient, what, fromChat),
        EnbChatPage.Controls => new EnbOptionKeysWindow(_sclient, fromChat),
        EnbChatPage.OptionsMenu => new EnbOptionsMenuWindow(_sclient),
        EnbChatPage.OptionsMenu2 => new EnbQuitWindow(_sclient, what != 0),
        EnbChatPage.OptionsQuestion => new EnbOptionsQuestionWindow(_sclient, what),
        // 00B7D2C8, 00B7D2B0; 00B6E948, 00B7D29C, 00B7D284; 00B7D26C
        EnbChatPage.Fonts => new EnbOptionFontsWindow(_sclient, what == 1 ? ["FONT_CHAT_LINE_00"] : ["FONT_CHAT_LINE_00", "FONT_CHAT_LINE_01"],
            what == 1 ? [" "] : ["Player Chat Font", "Game Message Font"], "Chat Font Settings"),
        EnbChatPage.Ignored => new EnbIgnoredWindow(_sclient),
        EnbChatPage.Friends => new EnbFriendsWindow(_sclient),
        EnbChatPage.Guild => new EnbGuildWindow(_sclient),
        EnbChatPage.Members => new EnbChannelMembersWindow(_sclient),
        EnbChatPage.PrivateChannel => new EnbPrivateChannelWindow(_sclient, what, PrivateName),
        EnbChatPage.JoinChannel => new EnbJoinChannelWindow(_sclient, what),
        EnbChatPage.ChannelPassword => new EnbChannelPasswordWindow(_sclient, what),
        EnbChatPage.GroupFinder => new EnbGroupFinderWindow(_sclient),
        EnbChatPage.Commands => new EnbCommandsWindow(_sclient),
        EnbChatPage.Help => new EnbHelpWindow(_sclient),
        EnbChatPage.CaptainsLog => new EnbCaptainsLogWindow(_sclient),
        EnbChatPage.Browser => new EnbPopupBrowserWindow(_sclient, what, what switch { EnbWebLinks.News => "Knowledgebase\0"u8, EnbWebLinks.Credits => "Credits\0"u8, _ => "Online Manual\0"u8 }, default), // 00B7D1C4, 00B7CA70, 00B7CD94
        EnbChatPage.Own => what == EnbOptionsMenuWindow.Advanced ? _sclient.OwnDisplay is { } display ? new EnbOptionDisplayWindow(_sclient, display, fromChat) : null : _sclient.OwnOptions is { } own ? new EnbOptionNextWindow(_sclient, own, what, fromChat) : null,
        _ => null,
    };

    // The same at each of the places: what was open goes, the new one is loaded and opens.
    private void OpenPage(EnbChatPage page, int what = 0, bool fromChat = true)
    {
        ClosePage();
        PageF8 = MakePage(page, what, fromChat);
        PageF8?.Load();
        PageF8?.SetView(View48, true);
    }

    /// <summary>005685C0: what is open beside the chat goes (with the names retail has for some of them, +0xD8..+0xEC; here the window itself says what it is).</summary>
    public void ClosePage()
    {
        if (PageF8 is not { } page) return;
        page.SetView(null, false);
        if (_fontsOpen10D) EnbSignalMap.Windows.Disconnect(page.Key, this, s_onFonts); // retail lets the entry stay
        _fontsOpen10D = false;
        page.Release();
        PageF8 = null;
    }

    /// <summary>00568690: the window of the options that did not come from here goes.</summary>
    public void CloseOptionsPage()
    {
        if (Page104 is not { } page) return;
        page.SetView(null, false);
        page.Release();
        Page104 = null;
    }

    /// <summary>00565F60(page) (RET 4): that window comes in the next frame, when none is open: 1 the private channel, 2 a new one, 3 and 4 to join, 5 its name again, 6, 7 and 9 the password, 8 what can be done with it,
    /// 10 who is in it.</summary>
    public void SetNextPage(int page) => NextPageFC = page;

    /// <summary>Not in the original client: the pages of its options, from this number on.</summary>
    internal const int OwnPages = 0x20;

    /// <summary>00565F30(page) (RET 4): the same for the options: 1 their menu (from there they know the way back), 2..11 the pages, 12 the fonts.</summary>
    public void SetNextOptionsPage(int page)
    {
        NextPage108 = page;
        if (page == 1) _fromMenu10C = true;
    }

    /// <summary>00694AA0 on +0x104, in line in the player's windows (00693E70): the window of the options closes, and has done its work (+0x98), so the next step lets it go.</summary>
    bool IEnbChatPanel.ShutMenu()
    {
        if (Page104 is not { } page) return false;
        page.Close();
        if (page is EnbChatPanelBase own) own.Value98 = 1;
        return true;
    }

    void IEnbChatPanel.OpenMenu(int menu) => SetNextOptionsPage(menu);

    /// <summary>00566AF0: a window that has done its work (+0x98) goes, and the next one comes.</summary>
    private void StepPage()
    {
        if (PageF8 is EnbChatPanelBase { Value98: not 0 }) ClosePage();
        if (PageF8 is not null || NextPageFC == 0) return;
        var (page, what) = NextPageFC switch
        {
            1 => (EnbChatPage.PrivateChannel, 0),
            2 => (EnbChatPage.PrivateChannel, 1),
            3 => (EnbChatPage.JoinChannel, 0),
            4 => (EnbChatPage.JoinChannel, 1),
            5 => (EnbChatPage.PrivateChannel, 2),
            6 => (EnbChatPage.ChannelPassword, 0),
            7 => (EnbChatPage.ChannelPassword, 1),
            8 => (EnbChatPage.PrivateChannel, 3),
            9 => (EnbChatPage.ChannelPassword, 2),
            10 => (EnbChatPage.Members, 0),
            _ => (EnbChatPage.PrivateChannel, -1),
        };
        if (what >= 0) OpenPage(page, what);
        NextPageFC = 0;
    }

    /// <summary>00565F80: the same for the options; with one of them the windows of the player go (00695F40 of the sclient's +0x1284).</summary>
    private void StepOptionsPage()
    {
        if (Page104 is EnbChatPanelBase { Value98: not 0 }) CloseOptionsPage();
        if (Page104 is not null || NextPage108 == 0) return;
        if (NextPage108 == 12)
        {
            OpenFonts();
            NextPage108 = 0;
            return;
        }
        var (page, what, fromChat) = NextPage108 switch
        {
            1 => (EnbChatPage.OptionsMenu, 0, false),
            2 => (EnbChatPage.OptionsMenu2, 1, false),
            3 => (EnbChatPage.Messages, 0, false),
            4 => (EnbChatPage.Messages, 1, false),
            5 => (EnbChatPage.Options, 0, !_fromMenu10C),
            6 => (EnbChatPage.Options, 1, false),
            7 => (EnbChatPage.Options, 2, false),
            8 => (EnbChatPage.Controls, 0, false),
            9 => (EnbChatPage.OptionsQuestion, 0, false),
            10 => (EnbChatPage.OptionsQuestion, 1, false),
            11 => (EnbChatPage.Browser, BrowserIsOpen ? -1 : EnbWebLinks.Credits, false),
            >= OwnPages and <= OwnPages + EnbOptionsMenuWindow.Advanced => (EnbChatPage.Own, NextPage108 - OwnPages, false),
            _ => (EnbChatPage.OptionsMenu, -1, false),
        };
        if (what >= 0) Page104 = MakePage(page, what, fromChat);
        if (Page104 is { } window)
        {
            window.Load();
            window.SetView(View48, true);
            ((IEnbInterfaceClient)_sclient).ClosePlayerWindows00695F40();
        }
        NextPage108 = 0;
    }

    /// <summary>0056C7E0: the fonts of the lines. While they are open the lines follow each change (0056C7B0: <see cref="EnbChatWindow.FontChanged"/>; its event).</summary>
    private void OpenFonts()
    {
        _fromMenu10C = false;
        OpenPage(EnbChatPage.Fonts, Kind134 == 1 ? 1 : 2);
        if (PageF8 is not { } page) return;
        _fontsOpen10D = true;
        EnbSignalMap.Windows.Connect(page.Key, this, s_onFonts);
    }

    private static bool BrowserIsOpen => IEnbBrowserLinks.Instance?.Open34 == true;

    // 0x10 of 00563280 and two of the menus: not while there is a page of the browser already.
    private void OpenBrowser(int what)
    {
        if (!BrowserIsOpen) OpenPage(EnbChatPage.Browser, what);
    }

    // ---- the menus ----

    /// <summary>005689D0(0), from the pages of the channels and of the messages.</summary>
    internal void FillChannels() => OpenMenu(ChannelMenu);

    /// <summary>MainHudOpenCommandMenuCategory 005689D0(which) (RET 4): a menu is made; the one of the channels and the one of the emotes are filled again each time. When the place for all lines is no longer there the first
    /// one that is takes its place, and a line says so.</summary>
    private void OpenMenu(int which)
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            bool filled = _menusC0[which] is not null;
            if (filled && which is not (ChannelMenu or EmoteMenu or OptionsMenu or HelpMenu)) return;
            var menu = _menusC0[which];
            if (menu is null)
            {
                // 00B7D190..00B7D0E4: the bones.
                string bone = which switch { 0 => "b00", 1 => "b01", 2 => "b02", 3 => "b03", _ => "b04" };
                // Of the options retail has seven, of the help four; the others are Next's own.
                int most = which switch { ChannelMenu => 0x20, 1 => 3, OptionsMenu => 14, 3 => 6, _ => EmoteCount };
                menu = _menusC0[which] = new EnbComboBox(this, _sclient, Model84!, bone, ChoiceId, which + MenuId, which == ChannelMenu ? 0x14 : 0x12, most, "Combo01"); // 00B7D194
                menu.JoinWindow(this);
                menu.Load();
            }
            else
            {
                menu.Shut();
                menu.Close();
                menu.Clear();
            }
            int commands;
            switch (which)
            {
                case ChannelMenu: // 00B7C2F4
                    menu.AddAll("Set Channels\0Set Messages\0Ignore List\0Reply List\0Private Channel\0---------------------\0-send to:-\0"u8);
                    commands = 7;
                    break;
                case 1: // 00B7C314
                    menu.AddAll("Find / Leave\0Friends List\0Guild Info\0"u8);
                    commands = 3;
                    break;
                case OptionsMenu: // 00B7C324
                    if (_sclient.AskSetup is not null) menu.Add(EnbOwnParts.Named(EnbNextQuickSetup.Title)); // Next's own, first, so that it is found
                    menu.AddAll("Camera\0Control\0Interface\0Graphics\0Sound\0Chat Font\0Credits\0"u8);
                    commands = _sclient.AskSetup is null ? 7 : 8;
                    // Not in the original client: its pages, in the order of the buttons of the menu of the options.
                    for (int i = -1; i < EnbOptionNextWindow.Pages.Length; i++)
                    {
                        int page = i < 0 ? EnbOptionsMenuWindow.Advanced : i;
                        if (!HasOwnPage(page)) continue;
                        menu.Add(EnbOwnParts.Named(OwnPageName(page)));
                        commands++;
                    }

                    break;
                case 3: // 00B7C344
                    menu.AddAll("Commands\0Get Help\0Self Help\0Captain's Log\0"u8);
                    commands = 4;
                    if (_sclient.OwnReport is null) break;
                    menu.AddAll("Send a report\0Save black box\0"u8); // Next's own
                    commands += 2;
                    break;
                default:
                    commands = AddEmotes(menu);
                    break;
            }
            menu.SetCommands(0, commands);
            menu.SetMenu(true);
            menu.SetTitle(which switch { ChannelMenu => "Chat"u8, 1 => "Group"u8, 2 => "Options"u8, 3 => "Help"u8, _ => "Emote"u8 });
            if (which != ChannelMenu) return;
            AddPlaces(menu);
            menu.SetView(View48, true);
        }
        finally { sort.Close(); }
    }

    // The second half of the first case.
    private void AddPlaces(EnbComboBox menu)
    {
        Span<byte> line = stackalloc byte[0x40];
        Span<byte> first = stackalloc byte[0x40];
        int firstNumber = -1, firstLength = 0;
        bool lost = false;
        for (int i = 0; i < Places; i++)
        {
            var name = PlaceName(i);
            if (IsPlaceOpen(i))
            {
                menu.Add(name);
                if (firstNumber >= 0) continue;
                name.CopyTo(first);
                (firstNumber, firstLength) = (PlaceNumber(i), name.Length);
            }
            else if (System.Text.Ascii.EqualsIgnoreCase(name, _label1F4.Span)) lost = true;
        }
        if (_private214.Length != 0 && Options!.GetBoolean("Channel_Private"u8)) // 00B7D174
        {
            var text = Format(line, "Private %s"u8, _private214.Span); // 00B7D164
            menu.Add(text);
            if (firstNumber < 0)
            {
                text.CopyTo(first);
                (firstNumber, firstLength) = (PrivateChannel, text.Length - 1);
            }
        }
        else if (_label1F4.Span.StartsWith("Private"u8)) lost = true; // 00B7D158
        if (!lost && (firstNumber < 0 || _label1F4.Length != 0)) return;
        if (firstNumber >= 0)
        {
            Say(Notice, Format(line, "Defaulting chat channel to %s."u8, first[..firstLength])); // 00B7D130
            SetDefault(firstNumber);
        }
        else
        {
            Say(Notice, "No default destination available for chat."u8); // 00B7D0FC
            SetDefault(-1);
        }
        Set(ref _label1F4, first[..firstLength]);
        KeepLabel();
    }

    /// <summary>00B7C398: the emotes of a person, for a man and for a woman, with their commands.</summary>
    private const int EmoteCount = 0x21, FlightCount = 6;

    internal static ReadOnlySpan<byte> Emote(int i, bool woman) => i switch
    {
        0 => "Agree"u8, 1 => "Bored"u8, 2 => "Bow"u8, 3 => "Celebrate"u8, 4 => "Chuckle"u8, 5 => "Clap"u8, 6 => "Crash"u8, 7 => "Crazy"u8, 8 => "Give"u8, 9 => "No"u8, 10 => "No Way!"u8,
        11 => "Point"u8, 12 => "Rude"u8, 13 => "Shocked"u8, 14 => "Shoot"u8, 15 => "Shrug"u8, 16 => "Sick"u8, 17 => "Sleep"u8, 18 => "Smash"u8, 19 => "Take"u8, 20 => "Threaten"u8,
        21 => "Thumbs"u8, 22 => "Wave"u8, 23 => "Mime"u8, 24 => "Disco"u8, 25 => "Robot"u8, 26 => "Drunk"u8, 27 => "Drink"u8, 28 => "Sneak"u8, 29 => "Salute"u8,
        30 => woman ? "Flip"u8 : "Doh"u8, 31 => woman ? "Pirouette"u8 : "Judo"u8, _ => woman ? "Rumpshake"u8 : "Moonwalk"u8,
    };

    internal static ReadOnlySpan<byte> EmoteCommand(int i) => i switch
    {
        0 => "/agree\0"u8, 1 => "/bored\0"u8, 2 => "/bow\0"u8, 3 => "/celebrate\0"u8, 4 => "/chuckle\0"u8, 5 => "/clap\0"u8, 6 => "/crash\0"u8, 7 => "/crazy\0"u8, 8 => "/give\0"u8, 9 => "/no\0"u8, 10 => "/noway\0"u8,
        11 => "/point\0"u8, 12 => "/rude\0"u8, 13 => "/shocked\0"u8, 14 => "/shoot\0"u8, 15 => "/shrug\0"u8, 16 => "/sick\0"u8, 17 => "/sleep\0"u8, 18 => "/smash\0"u8, 19 => "/take\0"u8, 20 => "/threaten\0"u8,
        21 => "/thumbs\0"u8, 22 => "/handwave\0"u8, 23 => "/mime\0"u8, 24 => "/disco\0"u8, 25 => "/robot\0"u8, 26 => "/drunk\0"u8, 27 => "/drink\0"u8, 28 => "/sneak\0"u8, 29 => "/salute\0"u8,
        30 => "/gender1\0"u8, 31 => "/gender2\0"u8, _ => "/gender3\0"u8,
    };

    /// <summary>00B7C358: what a ship can do.</summary>
    internal static ReadOnlySpan<byte> Flight(int i) => i switch { 0 => "Loop"u8, 1 => "Dive"u8, 2 => "Barrel Left"u8, 3 => "Barrel Right"u8, 4 => "Spin Left"u8, 5 => "Spin Right"u8, _ => "Wing Wave"u8 };

    internal static ReadOnlySpan<byte> FlightCommand(int i)
        => i switch { 0 => "/loop\0"u8, 1 => "/dive\0"u8, 2 => "/leftroll\0"u8, 3 => "/rightroll\0"u8, 4 => "/leftspin\0"u8, 5 => "/rightspin\0"u8, _ => "/wave\0"u8 };

    private EnbClientAvatarObject? FindPlayer() => _sclient.FindAvatar(_sclient.PlayerObjectId);

    // +0x110 of the person: 0 a man, 1 a woman; without a person 0. Another number is a woman's; retail reads behind the text.
    private static bool IsWoman(EnbClientAvatarObject? person) => person is not null && person.AvatarData.ReadInt32(0x18) != 0;

    /// <summary>The emotes there are now: those of a person, or what a ship can do.</summary>
    internal int EmotesNow => _sclient.IsInAvatarPresentation ? EmoteCount : FlightCount + 1;
    internal ReadOnlySpan<byte> EmoteNow(int i) => _sclient.IsInAvatarPresentation ? Emote(i, IsWoman(FindPlayer())) : Flight(i);

    private int AddEmotes(EnbComboBox menu)
    {
        if (!_sclient.IsInAvatarPresentation)
        {
            for (int i = 0; i <= FlightCount; i++) menu.Add(Flight(i));
            return FlightCount + 1;
        }
        bool woman = IsWoman(FindPlayer());
        for (int i = 0; i < EmoteCount; i++) menu.Add(Emote(i, woman));
        return EmoteCount;
    }

    /// <summary>MainHudHandleCommandMenuSelection 00569A00: what was chosen in the menu that was touched last, by its text; a text that is none of them does nothing. "Font Size", which no menu has, says that it is not there
    /// yet (retail).</summary>
    private void OnChoice()
    {
        if (_openD4 is not { } menu) return;
        var chosen = menu.GetText(menu.SelectedE0);
        Choose(chosen[..^1]);
    }

    /// <summary>An entry of one of the menus, by its text (Next's own menus have the same ones).</summary>
    internal void Choose(ReadOnlySpan<byte> chosen)
    {
        if (Is(chosen, "Set Channels"u8)) OpenPage(EnbChatPage.Channels);
        else if (Is(chosen, "Set Messages"u8)) OpenPage(EnbChatPage.Messages, 0);
        else if (Is(chosen, "Ignore List"u8)) OpenPage(EnbChatPage.Ignored);
        else if (Is(chosen, "Reply List"u8)) OpenReplyMenu(true);
        else if (Is(chosen, "Private Channel"u8)) OpenPage(EnbChatPage.PrivateChannel, 0);
        else if (Is(chosen, "Font Size"u8)) Say(Notice, "Not implemented at this time"u8); // 00B7D1D4
        else if (Is(chosen, "Find / Leave"u8)) OpenPage(EnbChatPage.GroupFinder);
        else if (Is(chosen, "Friends List"u8)) OpenPage(EnbChatPage.Friends);
        else if (Is(chosen, "Guild Info"u8)) OpenPage(EnbChatPage.Guild);
        else if (_sclient.AskSetup is { } setup && System.Text.Ascii.Equals(chosen, EnbNextQuickSetup.Title)) setup();
        else if (Is(chosen, "Camera"u8)) OpenPage(EnbChatPage.Messages, 1);
        else if (Is(chosen, "Control"u8)) OpenOptions(EnbChatPage.Controls, 0);
        else if (Is(chosen, "Interface"u8)) OpenOptions(EnbChatPage.Options, 2);
        else if (Is(chosen, "Graphics"u8)) OpenOptions(EnbChatPage.Options, 0);
        else if (Is(chosen, "Sound"u8)) OpenOptions(EnbChatPage.Options, 1);
        else if (Is(chosen, "Chat Font"u8)) OpenFonts();
        else if (Is(chosen, "Credits"u8)) OpenBrowser(5);
        else if (Is(chosen, "Self Help"u8)) OpenBrowser(0);
        else if (Is(chosen, "Commands"u8)) OpenPage(EnbChatPage.Commands);
        else if (Is(chosen, "Get Help"u8)) OpenPage(EnbChatPage.Help);
        else if (Is(chosen, "Captain's Log"u8)) OpenPage(EnbChatPage.CaptainsLog);
        else if (_sclient.OwnReport is { } report && Is(chosen, "Send a report"u8)) report();
        else if (_sclient.OwnReport is not null && Is(chosen, "Save black box"u8)) _sclient.OwnCommands?.Run("/blackbox"u8);
        else if (FindOwnPage(chosen) is >= 0 and var own) OpenOptions(EnbChatPage.Own, own);
        else if (!ChoosePlace(chosen)) ChooseEmote(chosen);
    }

    private static bool Is(ReadOnlySpan<byte> text, ReadOnlySpan<byte> other) => text.SequenceEqual(other);

    // Next's own pages of the options in the menu: the one of the display is there only with a window to change.
    private bool HasOwnPage(int page) => page == EnbOptionsMenuWindow.Advanced ? _sclient.OwnOptions is not null && _sclient.OwnDisplay is not null : _sclient.OwnOptions is not null;
    private static string OwnPageName(int page) => page == EnbOptionsMenuWindow.Advanced ? "Advanced Graphics" : EnbOptionNextWindow.Pages[page].Button;

    private int FindOwnPage(ReadOnlySpan<byte> chosen)
    {
        for (int page = 0; page <= EnbOptionsMenuWindow.Advanced; page++)
            if (HasOwnPage(page) && System.Text.Ascii.Equals(chosen, OwnPageName(page))) return page;
        return -1;
    }

    private void OpenOptions(EnbChatPage page, int what)
    {
        _fromMenu10C = false;
        OpenPage(page, what);
    }

    // From 00569F9E: the place for all lines; for the private channel its name is not kept in the options.
    private bool ChoosePlace(ReadOnlySpan<byte> chosen)
    {
        Span<byte> line = stackalloc byte[0x40];
        int number = -1;
        for (int i = 0; i < Places && number < 0; i++)
        {
            if (Is(chosen, PlaceName(i))) number = PlaceNumber(i);
        }
        if (number >= 0)
        {
            Set(ref _label1F4, chosen);
            KeepLabel();
        }
        else
        {
            if (!Is(chosen, Format(line, "Private %s"u8, _private214.Span)[..^1])) return false;
            number = PrivateChannel;
            Set(ref _label1F4, chosen);
        }
        SetDefault(number);
        Say(Notice, Format(line, "Setting chat channel to %s."u8, _label1F4.Span)); // 00B7D1A0
        return true;
    }

    // In space what a ship can do, unless the camera has the ship (0079B600); in a station an emote.
    internal void ChooseEmote(ReadOnlySpan<byte> chosen)
    {
        if (!_sclient.IsInAvatarPresentation)
        {
            // 0079B600: it is with a landing, a dock or a take off, and the player has no hand on the ship.
            if (_sclient.Camera is null || ((IEnbInterfaceClient)_sclient).IsCameraAway) return;
            for (int i = 0; i <= FlightCount; i++)
            {
                if (!Is(chosen, Flight(i))) continue;
                fixed (byte* command = FlightCommand(i)) ((IEnbInterfaceClient)_sclient).RunCommand34(command);
                return;
            }
            return;
        }
        if (FindPlayer() is not { } person) return;
        bool woman = IsWoman(person);
        for (int i = 0; i < EmoteCount; i++)
        {
            if (!Is(chosen, Emote(i, woman))) continue;
            fixed (byte* command = EmoteCommand(i)) ((IEnbInterfaceClient)_sclient).PlayEmote00781760(person, command);
            return;
        }
    }

    // ---- what comes in and goes out ----

    /// <summary>0056B700 (raw), in the first frame: the server is asked for the public channels the player hears (6, the name, " "), and is told whether he is found by others (0x1C or 0x1D).</summary>
    private void JoinChannels()
    {
        if (Options is not { } options) return;
        IEnbInterfaceClient sclient = _sclient;
        for (int i = PublicChannel - 1; i < Places; i++)
        {
            if (!options.GetBoolean(PlaceOption(i))) continue;
            fixed (byte* name = PlaceName(i), text = " \0"u8) sclient.SendChatRequest(6, null, name, text); // 00B6E948; a name of this table has its 0 behind it
        }
        sclient.SendChatRequest(options.GetBoolean("RestrictedStatus"u8) ? 0x1C : 0x1D, null, null, null); // 00B7D204
    }

    /// <summary>WriteChatMessageToLogAndUi 00563760(kind, text) (RET 8), from 0074D990: a line comes into the chat. Retail always writes it into the file "chat.log" in the folder of the game too, with the time; the port does not.</summary>
    public void AddMessage(int kind, ref readonly EnbHeapString text)
    {
        if (text.Length == 0) return;
        Log13C!.Add(kind, in text);
        Window138?.ShowNewest();
    }

    /// <summary>005638E0(command) (RET 4): "/chat ..." to the lines; false always, so the server gets it as well.</summary>
    public bool Command(ReadOnlySpan<byte> command) => Window138?.Command(command) ?? false;
}
