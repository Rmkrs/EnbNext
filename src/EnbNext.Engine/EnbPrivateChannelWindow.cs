using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The private channel (0xC4 bytes, vtable 00AF6AFC, model CHT01; 005E9410..005EAAF0): what the player is in and what he can do with it, which kind he wants, that there is none, or that his own one is made and can have a password.
/// The chat opens it (<see cref="EnbChatPanel.MakePage"/>, "Private Channel" of its first menu); each button closes it, and most open the next window. Not called: 005EB7C0 and 005EB810 behind it belong to the station. Type:
/// +0xC4.</summary>
public sealed unsafe class EnbPrivateChannelWindow : EnbChatPanelBase
{
    internal const int ExitId = 1, FirstId = 2, SecondId = 3, ThirdId = 4;
    internal const int Current = 0, Which = 1, NoneLeft = 2, Created = 3;
    private const int Create = 4, LeaveChannel = 7, SetPassword = 0x15;

    private readonly EnbSClient _sclient;
    /// <summary>+0xA0: which of the four.</summary>
    private readonly int _whatA0;
    /// <summary>+0xA4: the channel.</summary>
    private EnbHeapString _channelA4;
    /// <summary>+0xB4: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsB4 = new EnbUiButtonGadget?[4];

    internal EnbUiButtonGadget? Button(int id) => _buttonsB4[id - ExitId];

    /// <summary>What it says, for Next's own window; a button that is not there has no words.</summary>
    internal string Title { get; private set; } = "";
    internal string Message { get; private set; } = "";
    internal readonly string[] Words = ["", "", ""];

    // +0x127C of the sclient.
    private EnbChatPanel? Chat => _sclient.ChatPanel as EnbChatPanel;

    /// <summary>005E9410(client, what, the channel) (RET 0x18).</summary>
    public EnbPrivateChannelWindow(EnbSClient sclient, int what, ReadOnlySpan<byte> channel) : base(sclient, 0xC4)
    {
        _sclient = sclient;
        _whatA0 = what;
        _channelA4.Construct();
        fixed (byte* text = channel) _channelA4.Assign(text, (uint)EnbStringClass.StrLen(channel));
    }

    /// <summary>vt+0 005E9600.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            EnableAll(false);
            CloseBase();
        }
        _channelA4.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0x54 005E96F0.</summary>
    public override void Load()
    {
        if (!LoadModel("cht01\0"u8, "cht01.ini\0"u8)) return; // 00B8579C, 00B857A4
        for (int id = ExitId; id <= ThirdId; id++)
        {
            // 00B85774, in "UI_RADIO_MAIN" 00B8578C.
            _buttonsB4[id - ExitId] = AddButton(id switch { ExitId => "EXIT", FirstId => "BUTTON01", SecondId => "BUTTON02", _ => "BUTTON03" }, id, default);
            Button(id)?.SetLocalizedTooltip("UI_RADIO_MAIN\0"u8, id switch { ExitId => "EXIT\0"u8, FirstId => "BUTTON01\0"u8, SecondId => "BUTTON02\0"u8, _ => "BUTTON03\0"u8 });
        }
        AddBack(false, default);
        Write();
    }

    /// <summary>005E9BB0 (raw).</summary>
    private void Write()
    {
        switch (_whatA0)
        {
            case Current when _channelA4.Length != 0:
                Write("Channel %s"u8, "You are currently monitoring Channel %s."u8, "Leave\0"u8, "Members\0"u8, "Change\0"u8); // 00B859CC, 00B85998, 00B85978, 00B8596C, 00B85964
                break;
            case Current:
                Write("No Channel"u8, "You are not monitoring a Channel. Click 'join' to join or create a Channel."u8, "Cancel\0"u8, " \0"u8, "Join\0"u8); // 00B85954, 00B858F8, 00B858F0, 00B6E948, 00B85708
                break;
            case Which:
                Write("Private Channels"u8, "Which Channel do you wish to join?"u8, "Existing\0"u8, " \0"u8, "New\0"u8); // 00B858DC, 00B858B0, 00B858A4, 00B858A0
                break;
            case NoneLeft:
                Write("No Channels Available"u8, "Sorry, there are no private channels available. Please try again later."u8, "OK\0"u8, " \0"u8, " \0"u8); // 00B85884, 00B8582C, 00B7BBD0
                break;
            case Created:
                Write("Channel %s Created!"u8, "You are the first person in channel %s. Do you wish to create a password?"u8, "No\0"u8, " \0"u8, "Yes\0"u8); // 00B85814, 00B857BC, 00B7C8F0, 00B857B8
                break;
        }
    }

    private void Write(ReadOnlySpan<byte> title, ReadOnlySpan<byte> message, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third)
    {
        Span<byte> line = stackalloc byte[0x100];
        Title = EnbChannelEntryPanel.StringOf(Format(line, title));
        Message = EnbChannelEntryPanel.StringOf(Format(line, message));
        var texts = EnbAttachedTexts.Instance!;
        texts.Get("title_Cht01\0"u8, Model84).SetTextWidgetText(Format(line, title), 0); // 00B85A18
        texts.Peek(Model84)?.SetLines("WRAP_MESSAGE_Cht01\0"u8, Format(line, message)); // 00B85980
        SetButton(FirstId, "BUTTON01_CHT01\0"u8, first); // 00B85A04
        SetButton(SecondId, "BUTTON02_CHT01\0"u8, second); // 00B859F0
        SetButton(ThirdId, "BUTTON03_CHT01\0"u8, third); // 00B859DC
    }

    // With the channel where there is a %s, and a 0.
    private ReadOnlySpan<byte> Format(Span<byte> line, ReadOnlySpan<byte> format)
    {
        var text = new EnbCrtSnprintf(line, format);
        if (format.Contains((byte)'%')) text.Str(_channelA4.Span);
        int end = Math.Min(text.End(), line.Length - 1);
        line[end] = 0;
        return line[..(end + 1)];
    }

    /// <summary>005E9AD0(text, words, button) (RET 0xC): the words are the name of the tooltip too; without any it is "EMPTY" (00B857B0).</summary>
    private void SetButton(int id, ReadOnlySpan<byte> text, ReadOnlySpan<byte> words)
    {
        Words[id - FirstId] = EnbChannelEntryPanel.StringOf(words);
        EnbAttachedTexts.Instance!.Get(text, Model84).SetTextWidgetText(words, 0);
        Button(id)?.SetLocalizedTooltip("UI_RADIO_MAIN\0"u8, words[0] is 0 or (byte)' ' ? "EMPTY\0"u8 : words);
    }

    /// <summary>vt+0x58 005E97C0.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            EnableAll(true);
            Button(ExitId)?.Undim();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005E9860.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        EnableAll(false);
        CloseBase();
    }

    /// <summary>005EA260 (raw): a button without words is hidden.</summary>
    private void EnableAll(bool on)
    {
        foreach (var button in _buttonsB4) button?.SetEnabled(on);
        if (_whatA0 is Which or Created || _channelA4.Length == 0) Hide(Button(SecondId));
        if (_whatA0 == NoneLeft) Hide(Button(ThirdId));
    }

    private static void Hide(EnbUiButtonGadget? button)
    {
        button?.SetHidden(true);
        button?.SetEnabled(false);
    }

    /// <summary>vt+0x68 005E9890(id) (RET 4), with 005E9910: each closes the window (of the third kind only the first one, which is the only one that is there).</summary>
    public override bool OnAction(int id)
    {
        if (id is < ExitId or > ThirdId) return false;
        EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
        if (id != ExitId && (_whatA0 is < Current or > Created || _whatA0 == NoneLeft && id != FirstId)) return true;
        Close();
        Value98 = 1;
        switch (_whatA0, id)
        {
            case (Current, FirstId): Leave(); break;
            case (Current, SecondId): Chat?.SetNextPage(10); break;
            case (Current, ThirdId): Chat?.SetNextPage(2); break;
            case (Which, FirstId): Chat?.SetNextPage(3); break;
            case (Which, ThirdId):
                Leave();
                Make();
                break;
            case (NoneLeft, FirstId): Chat?.SetNextPage(2); break;
            case (Created, FirstId): AskAbout(SetPassword, "none\0"u8); break; // 005EA550, 00B75DC8
            case (Created, ThirdId): Chat?.SetNextPage(9); break;
        }
        return true;
    }

    private void AskAbout(int what, ReadOnlySpan<byte> text)
    {
        fixed (byte* channel = Chat is { } chat ? chat.PrivateName : "\0"u8, words = text) Client40!.SendChatRequest(what, null, channel, text.IsEmpty ? null : words);
    }

    /// <summary>005EA7F0 (raw): out of the channel, when there is one. While the last wish has no answer a line says so.</summary>
    private void Leave()
    {
        if (Chat is not { } chat) return;
        if (chat.AsksToJoin225) _sclient.AddChatMessage(0x13, "Another request is pending. Cannot leave the channel."u8, false); // 00B85A6C
        else if (chat.PrivateName.Length > 1) AskAbout(LeaveChannel, default);
    }

    /// <summary>005EA370 (raw): a new one; the server says its number.</summary>
    private void Make()
    {
        if (Chat is not { } chat) return;
        if (chat.AsksToJoin225)
        {
            _sclient.AddChatMessage(0x13, "Another request is pending. Cannot create a new channel."u8, false); // 00B85A28
            return;
        }
        Client40!.SendChatRequest(Create, null, null, null);
        chat.AsksToJoin225 = true;
    }
}
