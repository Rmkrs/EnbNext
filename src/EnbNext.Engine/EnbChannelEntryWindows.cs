using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the two windows with a line to type into have in common: to join a private channel, and its password. Retail has both classes apart (005EAB40, 005E6290) with the same code here.</summary>
public abstract unsafe class EnbChannelEntryPanel : EnbChatPanelBase
{
    protected readonly EnbSClient Sclient;

    protected EnbChannelEntryPanel(EnbSClient sclient, uint size) : base(sclient, size) => Sclient = sclient;

    /// <summary>+0x127C of the sclient.</summary>
    protected EnbChatPanel? Chat => Sclient.ChatPanel as EnbChatPanel;

    /// <summary>vt+0 005EABC0, 005E6330.</summary>
    protected override void Destruct()
    {
        if (Open7C) CloseBase();
        base.Destruct();
    }

    /// <summary>vt+0x5C 005EAEA0, 005E66E0.</summary>
    public override void Close()
    {
        if (Open7C) CloseBase();
    }

    protected EnbTextGadget AddEntry(int length, ReadOnlySpan<byte> style, uint flags, int id)
    {
        var entry = new EnbTextGadget(this, length, style, Model84, flags, null);
        Clear(entry);
        Gadgets64.Add(entry, id, View48);
        return entry;
    }

    // 006AA570 with 00BDA908.
    protected static void Clear(EnbTextGadget? entry)
    {
        fixed (byte* empty = "\0"u8) entry?.SetText(empty, false);
    }

    /// <summary>005EB0B0, 005E6B10: another text for one of the model.</summary>
    protected void SetText(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text) => EnbAttachedTexts.Instance!.Get(name, Model84).SetTextWidgetText(text, 0);

    /// <summary>What it says, for Next's own window.</summary>
    internal string Title { get; private set; } = "";
    internal string Message { get; private set; } = "";

    internal static string StringOf(ReadOnlySpan<byte> text) => System.Text.Encoding.Latin1.GetString(text).Trim('\0', ' ');

    protected void SetTitle(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text)
    {
        Title = StringOf(text);
        SetText(name, text);
    }

    /// <summary>006D0A70 of the texts of the model.</summary>
    protected void SetLines(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text)
    {
        Message = StringOf(text);
        EnbAttachedTexts.Instance!.Peek(Model84)?.SetLines(name, text);
    }

    protected static void PlayClick() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
    protected static void PlayField() => EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8

    /// <summary>The window has done its work; the chat takes it away in its next frame, and opens that one.</summary>
    protected void Finish(int nextPage = 0)
    {
        Close();
        Value98 = 1;
        if (nextPage != 0) Chat?.SetNextPage(nextPage);
    }

    /// <summary>The packet 0xA3 with what stands in a line.</summary>
    protected void AskWith(int what, byte* channel, byte* text) => Client40!.SendChatRequest(what, null, channel, text);
}

/// <summary>To join a private channel by its number (0xBC bytes, vtable 00AF6C5C, model CHT03; ui_radio 005EAB40..005EB770): four digits. The chat opens it (<see cref="EnbChatPanel.MakePage"/>), also when the server said that there is no
/// such channel. As long as the server has not answered the last wish there is no other. Type: +0xBC.</summary>
public sealed unsafe class EnbJoinChannelWindow : EnbChannelEntryPanel
{
    private const int ExitId = 1, FieldId = 2, NewId = 3, JoinId = 4, EntryId = 6;
    private const int Join = 6, LeaveChannel = 7;
    /// <summary>00B08CAC, 00B08CA8 and 00B08C98: in the middle, digits only.</summary>
    private const uint EntryFlags = 0x80 | 0x40 | 4;

    /// <summary>+0xA0: 0 the player wants to, 1 there is no such channel.</summary>
    private readonly int _whatA0;
    /// <summary>+0xA4.</summary>
    internal EnbTextGadget? EntryA4 { get; private set; }
    /// <summary>+0xA8: the number is typed, and sent when the line is left.</summary>
    private bool _typesA8;
    /// <summary>+0xAC: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsAC = new EnbUiButtonGadget?[4];

    /// <summary>005EAB40(client, what) (RET 8).</summary>
    public EnbJoinChannelWindow(EnbSClient sclient, int what) : base(sclient, 0xBC) => _whatA0 = what;

    /// <summary>vt+0x54 005EAC50, with 005EB140 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("cht03\0"u8, "cht03.ini\0"u8)) return; // 00B85AEC, 00B85AF4
        // 00B85AB0
        for (int id = ExitId; id <= JoinId; id++) _buttonsAC[id - ExitId] = AddButton(id switch { ExitId => "EXIT", FieldId => "TEXT_FIELD", NewId => "BUTTON01", _ => "BUTTON03" }, id, default);
        EntryA4 = AddEntry(4, "TEXTFIELD_Cht03\0"u8, EntryFlags, EntryId); // 00B85AD8
        AddBack(false, default);
        if (_whatA0 is not (0 or 1)) return;
        SetTitle("TITLE01_Cht03\0"u8, _whatA0 == 0 ? "Join Private Channel\0"u8 : "Channel Does not exist\0"u8); // 00B85BE0, 00B85B34, 00B85BAC
        SetLines("WRAP_TITLE01_Cht03\0"u8, _whatA0 == 0 ? "Enter the channel number you wish to join.\0"u8 : "The channel you have selected does not exist. Please enter another channel.\0"u8); // 00B85BC8, 00B85B00, 00B85B50
    }

    /// <summary>vt+0x58 005EADD0.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            _buttonsAC[0]?.Undim();
            StartTyping();
        }
        finally { sort.Close(); }
    }

    private void StartTyping()
    {
        if (EntryA4 is null) return;
        EntryA4.SetActive(true);
        Clear(EntryA4);
        _typesA8 = true;
    }

    /// <summary>vt+0x60 005EAEC0: the line was left, with Enter or a click elsewhere: the number is sent.</summary>
    public override void Step()
    {
        if (EntryA4 is null) return;
        EntryA4.Update();
        if (!_typesA8 || EntryA4.Active3C) return;
        Finish();
        SendNumber();
    }

    /// <summary>vt+0x68 005EAF30(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case FieldId:
                PlayField();
                StartTyping();
                return true;
            case ExitId or NewId or JoinId:
                PlayClick();
                EntryA4?.SetActive(false);
                Finish(id == NewId ? 2 : 0);
                if (id == JoinId) SendNumber();
                return true;
            default: return false;
        }
    }

    /// <summary>005EB2F0 (raw): out of the channel the player is in (7), and into the other one (6). While the last wish has no answer (+0x225 of the chat) a line says so.</summary>
    private void SendNumber()
    {
        if (Chat is not { } chat) return;
        if (chat.AsksToJoin225)
        {
            Sclient.AddChatMessage(0x13, "Another request is pending. Cannot join a new channel. "u8, false); // 00B85BF0
            return;
        }
        if (chat.PrivateName.Length > 1)
            fixed (byte* channel = chat.PrivateName) AskWith(LeaveChannel, channel, null);
        byte* number = EntryA4!.CopyText();
        AskWith(Join, number, null);
        chat.SetPrivateChannel(EnbGadget.TextOf(number));
        chat.AsksToJoin225 = true;
        EnbRetailHeap.FreeMemory(number);
    }
}

/// <summary>The password of the private channel (0xC4 bytes, vtable 00AF683C, model CHT04; ui_radio_password.cpp 005E6290..005E7480): to come in, once more after a wrong one, or a new one for a channel of the player's own, which is
/// typed twice. Eight letters, shown as stars. The chat opens it (<see cref="EnbChatPanel.MakePage"/>). Type: +0xC4.</summary>
public sealed unsafe class EnbChannelPasswordWindow : EnbChannelEntryPanel
{
    /// <summary>00B85690: its file.</summary>
    private const uint File = 0x00B85690;
    private const int ExitId = 1, FirstFieldId = 2, SecondFieldId = 3, BackId = 4, OkId = 5, FirstEntryId = 7, SecondEntryId = 8;
    private const int Join = 6, SetPassword = 0x16, NewPassword = 2;
    /// <summary>00B08CC4.</summary>
    private const uint EntryFlags = 0x2C0;

    /// <summary>+0xA0: 0 the channel has one, 1 it was wrong, 2 a new one.</summary>
    private readonly int _whatA0;
    /// <summary>+0xA4, +0xA8: the second only for a new one.</summary>
    internal EnbTextGadget? FirstA4 { get; private set; }
    internal EnbTextGadget? SecondA8 { get; private set; }
    /// <summary>+0xAC: the last line is typed, and all is sent when it is left.</summary>
    private bool _typesAC;
    /// <summary>+0xB0: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsB0 = new EnbUiButtonGadget?[5];

    internal EnbUiButtonGadget? Button(int id) => _buttonsB0[id - ExitId];

    /// <summary>005E6290(client, what) (RET 8).</summary>
    public EnbChannelPasswordWindow(EnbSClient sclient, int what) : base(sclient, 0xC4) => _whatA0 = what;

    /// <summary>vt+0x54 005E63C0, with 005E6BA0 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("cht04\0"u8, "cht04.ini\0"u8)) return; // 00B85440, 00B85448
        // 00B853D0
        for (int id = ExitId; id <= OkId; id++)
            _buttonsB0[id - ExitId] = AddButton(id switch { ExitId => "EXIT", FirstFieldId => "TEXT_FIELD00", SecondFieldId => "TEXT_FIELD01", BackId => "BUTTON02", _ => "BUTTON03" }, id, default);
        FirstA4 = AddEntry(8, "TEXTFIELD00_Cht04\0"u8, EntryFlags, FirstEntryId); // 00B85428
        FirstA4.AsStars5C = true;
        if (_whatA0 == NewPassword)
        {
            SecondA8 = AddEntry(8, "TEXTFIELD01_Cht04\0"u8, EntryFlags, SecondEntryId); // 00B85410
            SecondA8.AsStars5C = true;
        }
        else if (Button(SecondFieldId) is { } second)
        {
            second.SetHidden(true);
            second.SetEnabled(false);
        }
        AddBack(false, default);
        if (_whatA0 is < 0 or > NewPassword) return;
        // 00B85578 with 00B85518, 00B854EC, 00B85540; 00B8552C with 00B85454, 00B85488, 00B6E948; 00B85564 with 00B8547C, 00B85518; 00B85554 with 00B6E948, 00B85504.
        SetTitle("TITLE01_Cht04\0"u8, _whatA0 switch { 0 => "Enter Password\0"u8, 1 => "Password Incorrect\0"u8, _ => "Create Password\0"u8 });
        SetLines("WRAP_MAIN_Cht04\0"u8, _whatA0 switch { 0 => "This Channel Requires a password.\0"u8, 1 => "The password you entered is not correct. Please try reentering the password again.\0"u8, _ => " \0"u8 });
        // (The installed cht04.ini has no PASSWORD_Cht04: its STR-2 has the name of another one. Retail asserts that too and does not show it.)
        SetText("PASSWORD_Cht04\0"u8, _whatA0 == NewPassword ? "Enter Password\0"u8 : "Password\0"u8);
        SetText("VARIFY_Cht04\0"u8, _whatA0 == NewPassword ? "Verify Password\0"u8 : " \0"u8);
    }

    /// <summary>vt+0x58 005E6610.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            Button(ExitId)?.Undim();
            FirstA4?.SetActive(true);
            Clear(FirstA4);
            if (_whatA0 != NewPassword) _typesAC = true;
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x60 005E6700: Tab goes from the first line to the second one, and out of that; a line that was left sends what was typed.</summary>
    public override void Step()
    {
        if (FirstA4 is { } first)
        {
            first.Update();
            if (_whatA0 == NewPassword && first.Tab39)
            {
                first.Tab39 = false;
                first.SetActive(false);
                SecondA8?.SetActive(true);
                Clear(SecondA8);
                _typesAC = true;
            }
        }
        if (SecondA8 is { } second)
        {
            second.Update();
            if (second.Tab39)
            {
                second.Tab39 = false;
                second.SetActive(false);
            }
        }
        if (!_typesAC || (_whatA0 == NewPassword ? SecondA8 : FirstA4) is not { Active3C: false }) return;
        LeaveBoth();
        _typesAC = false;
        Do(OkId);
    }

    private void LeaveBoth()
    {
        FirstA4?.SetActive(false);
        SecondA8?.SetActive(false);
    }

    /// <summary>vt+0x68 005E6840(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                PlayClick();
                LeaveBoth();
                Finish();
                return true;
            case FirstFieldId:
                PlayField();
                SecondA8?.SetActive(false);
                FirstA4?.SetActive(true);
                Clear(FirstA4);
                _typesAC = _whatA0 != NewPassword;
                return true;
            case SecondFieldId when SecondA8 is not null:
                PlayField();
                FirstA4?.SetActive(false);
                SecondA8.SetActive(true);
                Clear(SecondA8);
                _typesAC = true;
                return true;
            case BackId or OkId:
                PlayClick();
                LeaveBoth();
                Do(id);
                return true;
            default: return false;
        }
    }

    /// <summary>005E6A20(id) (RET 4).</summary>
    private void Do(int id)
    {
        if (id == BackId) Finish(_whatA0 == NewPassword ? 8 : 3);
        else if (_whatA0 != NewPassword)
        {
            Finish();
            Send(Join); // 005E6EC0
        }
        else SendNew();
    }

    private void Send(int what)
    {
        byte* password = FirstA4!.CopyText();
        fixed (byte* channel = Chat is { } chat ? chat.PrivateName : "\0"u8) AskWith(what, channel, password);
        Forget(password);
    }

    // Not as in retail, which frees them as they are: a password does not stay behind in memory that is free.
    private static void Forget(byte* password)
    {
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(new Span<byte>(password, EnbStringEditor.StrLen(password)));
        EnbRetailHeap.FreeMemory(password);
    }

    /// <summary>005E70A0 (raw): both have to be the same, and something; else the window says so, and both are typed again. A line that is missing: reported (00B85668, line 0x12D).</summary>
    private void SendNew()
    {
        if (FirstA4 is null || SecondA8 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B85668, File, 0x12D);
            return;
        }
        byte* first = FirstA4.CopyText(), second = SecondA8.CopyText();
        bool same = EnbGadget.TextOf(first).SequenceEqual(EnbGadget.TextOf(second)), any = *first != 0;
        Forget(first);
        Forget(second);
        if (same && any)
        {
            Send(SetPassword);
            Finish();
            return;
        }
        SetTitle("TITLE01_Cht04\0"u8, any ? "Passwords do not match\0"u8 : "Invalid Passwords entered\0"u8); // 00B8564C, 00B855E0
        SetLines("WRAP_MAIN_Cht04\0"u8, any ? "The passwords did not match. Please try re-entering them again.\0"u8 : "You have entered invalid passwords. Please try re-entering them again.\0"u8); // 00B85600, 00B85588
        Clear(FirstA4);
        Clear(SecondA8);
        EnbRslSoundSystem.LoadAudioResource("cost.wav"u8, 2); // 00B7C134
    }
}
