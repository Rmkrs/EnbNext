namespace EnbNext.Engine;

/// <summary>A page of the options with a place for so many switches ("check00" and on, the ids from 5), each for an option of the player that is yes or no; a place without an option is away. They are read when it opens and written with "OK". Retail has the same
/// lines in both of its classes.</summary>
public abstract unsafe class EnbOptionSwitchWindow : EnbOptionPage
{
    internal const int Ok = 2, Cancel = 3, FirstSwitch = 5;

    private readonly EnbCheckGadget?[] _switches;
    internal EnbCheckGadget? Switch(int place) => _switches[place];
    internal int Places => _switches.Length;
    /// <summary>+0xA0 and +0xA4: it was asked for by the chat, not by the menu of the options, and does not go back to it.</summary>
    private readonly bool _fromChat;

    protected EnbOptionSwitchWindow(EnbSClient sclient, uint size, int places, bool fromChat) : base(sclient, size, Cancel)
    {
        _switches = new EnbCheckGadget?[places];
        _fromChat = fromChat;
    }

    /// <summary>The name of the option of a place; none: empty.</summary>
    protected abstract ReadOnlySpan<byte> OptionOf(int place);

    protected void LoadSwitches(ReadOnlySpan<byte> model, ReadOnlySpan<byte> file, string ok, string cancel, ReadOnlySpan<byte> tooltips)
    {
        if (!LoadModel(model, file)) return;
        AddPageButton(ExitId, "exit", null, tooltips);
        AddPageButton(Ok, "ok", ok, tooltips);
        AddPageButton(Cancel, "cancel", cancel, tooltips);
        for (int i = 0; i < _switches.Length; i++)
        {
            var check = _switches[i] = AddCheck(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"check{i:00}"), i + FirstSwitch, default); // 00B7F334
            if (check is null || !OptionOf(i).IsEmpty) continue;
            check.SetEnabled(false);
            check.SetHidden(true);
        }

        AddPageEnd();
    }

    /// <summary>vt+0x58 005C9070 and 005C9C00, on its own layer.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            for (int i = 0; i < _switches.Length; i++)
                if (Find(i) is var option && option != null) _switches[i]?.SetOn(option->Value != 0);
            OpenPanel();
        }
        finally { sort.Close(); }
    }

    private protected EnbOption<byte>* Find(int place)
    {
        var name = OptionOf(place);
        return name.IsEmpty || Options is not { } options ? null : options.FindBoolean(name);
    }

    /// <summary>vt+0x68 005C9170 and 005C9D00(id) (RET 4).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                PlayClick();
                Finish();
                return true;
            case Ok or Cancel:
                PlayClick();
                if (id == Ok) Write();
                if (_fromChat) Finish();
                else Finish(1);
                return true;
            default:
                if (id < FirstSwitch || id >= FirstSwitch + _switches.Length) return false;
                PlaySwitch();
                return true;
        }
    }

    /// <summary>"OK": what the switches say.</summary>
    protected abstract void Write();
}

/// <summary>"Set Channels" of the chat (0x104 bytes, vtable 00AF412C, model OPT06A; 005C8DB0..005C98F0): which channels are heard. A channel that is switched is told to the server at once, all others are the client's own matter. The options are not saved here.
/// Not called: 005C92D0, 005C9340. Type: +0x104.</summary>
public sealed unsafe class EnbOptionChannelsWindow : EnbOptionSwitchWindow
{
    private const int Join = 6, Leave = 7;

    /// <summary>005C8DB0(client, from the chat) (RET 8).</summary>
    public EnbOptionChannelsWindow(EnbSClient sclient, bool fromChat) : base(sclient, 0x104, 21, fromChat) { }

    /// <summary>vt+0x54 005C8EF0 (raw; the parts 00B82C94, the texts 00B82CA0).</summary>
    public override void Load() => LoadSwitches("opt06a\0"u8, "fa_opt06a.ini\0"u8, "OK_opt06a", "CANCEL_opt06a", "UI_OPTION_CHANNEL\0"u8); // 00B82D4C, 00B82D54, 00B82D34

    /// <summary>00B82CAC.</summary>
    protected override ReadOnlySpan<byte> OptionOf(int place) => place switch
    {
        0 => "Channel_Broadcast"u8, 1 => "Channel_General"u8, 2 => "Channel_Explorers"u8,
        3 => "Channel_Private"u8, 4 => "Channel_OOC"u8, 5 => "Channel_Warriors"u8,
        6 => "Channel_Group"u8, 7 => "Channel_Market"u8, 8 => "Channel_Traders"u8,
        9 => "Channel_Guild"u8, 10 => "Channel_Newbie"u8, 11 => "Channel_Sentinels"u8,
        12 => "Channel_Local"u8, 13 => "Channel_Terran"u8, 14 => "Channel_Defenders"u8,
        16 => "Channel_Jenquai"u8, 17 => "Channel_Enforcers"u8, 19 => "Channel_Progen"u8,
        _ => default,
    };

    /// <summary>00BE5CB8, filled by 005C8CC0: the names of those the server has.</summary>
    private static ReadOnlySpan<byte> ChannelOf(int place) => place switch
    {
        1 => "General\0"u8, 2 => "Explorers\0"u8, 4 => "Out of Context\0"u8, 5 => "Warriors\0"u8, 7 => "Market\0"u8, 8 => "Tradesmen\0"u8, 10 => "New Players\0"u8, 11 => "Sentinels\0"u8, 13 => "Terran\0"u8, 14 => "Defenders\0"u8,
        16 => "Jenquai\0"u8, 17 => "Enforcers\0"u8, 19 => "Progen\0"u8,
        _ => default,
    };

    /// <summary>005C93B0, with 005C9580 (0xA3, 6) and 005C9740 (7); the menu of the channels in the chat is made anew.</summary>
    protected override void Write()
    {
        for (int i = 0; i < 21; i++)
        {
            var option = Find(i);
            if (option == null || Switch(i) is not { } check || option->Value != 0 == check.On64) continue;
            option->Value = check.On64 ? (byte)1 : (byte)0;
            var channel = ChannelOf(i);
            if (channel.IsEmpty) continue;
            fixed (byte* name = channel, text = " \0"u8) Client40!.SendChatRequest(check.On64 ? Join : Leave, null, name, check.On64 ? text : null); // 00B6E948
        }

        (Sclient.ChatPanel as EnbChatPanel)?.FillChannels();
    }
}

/// <summary>"Set Messages" of the chat, and the cameras (0xE4 bytes, vtable 00AF428C, model OPT03A; 005C9910..005C9FF0): which kinds of lines are seen, or which films. Saved at once. Not called: 005C9E40, 005C9EB0. Type: +0xE4.</summary>
public sealed unsafe class EnbOptionMessagesWindow : EnbOptionSwitchWindow
{
    internal const int Messages = 0, Cameras = 1;

    /// <summary>+0xA0.</summary>
    private readonly int _whatA0;
    internal int What => _whatA0;

    /// <summary>005C9910(client, what, from the chat) (RET 0xC).</summary>
    public EnbOptionMessagesWindow(EnbSClient sclient, int what, bool fromChat) : base(sclient, 0xE4, 12, fromChat) => _whatA0 = what;

    /// <summary>vt+0x54 005C9A50 (raw; the parts 00B82D68, the files 00B82D78, the texts 00B82D80).</summary>
    public override void Load()
        => LoadSwitches("opt03a\0"u8, _whatA0 == Messages ? "fa_opt03a-chat.ini\0"u8 : "fa_opt03a-camera.ini\0"u8, "ok_opt03a", "cancel_opt03a", "UI_OPTION_CHECK\0"u8); // 00B82F4C, 00B82F38

    /// <summary>00B82D98.</summary>
    protected override ReadOnlySpan<byte> OptionOf(int place) => (_whatA0, place) switch
    {
        (Messages, 0) => "Chat_Tell"u8, (Messages, 1) => "Chat_NPC"u8, (Messages, 2) => "Chat_Tips"u8, (Messages, 3) => "Chat_Status_IC"u8, (Messages, 4) => "Chat_Warnings"u8, (Messages, 5) => "Chat_Errors_IC"u8,
        (Messages, 6) => "Chat_Attention"u8,
        (Cameras, 0) => "Camera_Ship"u8, (Cameras, 1) => "Camera_Warp"u8, (Cameras, 2) => "Camera_Loot"u8, (Cameras, 3) => "Camera_Gate"u8, (Cameras, 4) => "Camera_Land"u8, (Cameras, 5) => "Camera_Dock"u8,
        (Cameras, 6) => "Camera_Bridge"u8,
        _ => default,
    };

    /// <summary>005C9F20.</summary>
    protected override void Write()
    {
        for (int i = 0; i < 12; i++)
            if (Find(i) is var option && option != null && Switch(i) is { } check) option->Value = check.On64 ? (byte)1 : (byte)0;
        SaveOptions();
        if (_whatA0 == Messages) (Sclient.ChatPanel as EnbChatPanel)?.FillChannels();
    }
}
