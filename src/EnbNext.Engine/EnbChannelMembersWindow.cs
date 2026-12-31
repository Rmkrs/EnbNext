using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who is in the player's private channel (0x11C bytes, vtable 00AF66DC, model CHT05; 005E4160..005E6240): the names, and for the owner of the channel what he can do with one of them: gag him or not, ban him, kick him out, or give
/// him the channel. The chat opens it (<see cref="EnbChatPanel.MakePage"/>). The list belongs to the server: the window asks for it when it opens (0x1B with the name of the channel), and who comes and goes is a packet. (005E7500..005E9160, a
/// window with the public channels and who is in one, +0xE4 of the chat, has the same code and is made by nobody.) Type: +0x11C.</summary>
public sealed unsafe class EnbChannelMembersWindow : EnbNamesPanel, IEnbServerMembers
{
    private const int ExitId = 1, GagId = 2, UngagId = 3, BanId = 4, KickId = 5, OwnerId = 6, ExitTooId = 7, FirstRowId = 9, SliderId = 0x11;
    private const int Gag = 0x10, Ungag = 0x11, Ban = 0xE, Kick = 0x14, GiveChannel = 0x12, AskList = 0x1B;

    /// <summary>+0xC8: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsC8 = new EnbUiButtonGadget?[7];
    internal EnbUiButtonGadget? Button(int id) => _buttonsC8[id - ExitId];

    /// <summary>005E4160(client) (RET 4).</summary>
    public EnbChannelMembersWindow(IEnbInterfaceClient? client) : base(client, 0x11C) { }

    // +0x127C of the sclient.
    private EnbChatPanel? Chat => (Client40?.GetSClient() as EnbSClient)?.ChatPanel as EnbChatPanel;

    // 005682C0: the name of the private channel.
    private void AskAbout(int what, byte* player)
    {
        fixed (byte* channel = Chat is { } chat ? chat.PrivateName : "\0"u8) Ask(what, player, channel);
    }

    /// <summary>vt+0x54 005E4500 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("cht05\0"u8, "cht05.ini\0"u8)) return; // 00B853B8, 00B853C0
        for (int id = ExitId; id <= ExitTooId; id++)
        {
            // 00B85344
            var button = _buttonsC8[id - ExitId] = AddButton(id switch { ExitId => "EXIT", GagId => "BUTTON01", UngagId => "BUTTON02", BanId => "BUTTON03", KickId => "BUTTON04", OwnerId => "BUTTON05", _ => "BUTTON06" }, id, default);
            button?.SetLocalizedTooltip("UI_RADIO_ADMIN\0"u8, id switch // 00B853A4
            {
                ExitId => "EXIT\0"u8, GagId => "BUTTON01\0"u8, UngagId => "BUTTON02\0"u8, BanId => "BUTTON03\0"u8, KickId => "BUTTON04\0"u8, OwnerId => "BUTTON05\0"u8, _ => "BUTTON06\0"u8,
            });
        }
        MakeRows("NAME", "_Cht05", FirstRowId); // 00B85398, 00B85384
        MakeSlider(SliderId);
        AddBack(false, default);
    }

    /// <summary>vt+0x58 005E4720: empty, until the server's list is there.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ClearNames();
            SetCount(0);
            AskAbout(AskList, null);
            EnableAll(true);
            Button(ExitId)?.Undim();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005E49A0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        EnableAll(false);
        ClearNames();
        CloseBase();
    }

    /// <summary>vt+0x60 005E4AC0 (raw).</summary>
    public override void Step()
    {
        ReadSlider();
        LightRows();
    }

    /// <summary>vt+0x68 005E4B80(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId or ExitTooId:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case >= GagId and <= OwnerId:
                PlayClick();
                // 005E5360
                if (SelectedA8 >= 0 && SelectedA8 < Entries) AskAbout(id switch { GagId => Gag, UngagId => Ungag, BanId => Ban, KickId => Kick, _ => GiveChannel }, Selected->CStr());
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                Choose(FirstA4 + id - FirstRowId);
                return true;
            default: return false;
        }
    }

    // 005E5290
    internal override void Choose(int entry)
    {
        PlayRow();
        SelectedA8 = entry;
        if (entry < Entries && Chat is { OwnsChannel224: true }) EnableChoice(true);
    }

    protected override ReadOnlySpan<byte> Nothing => " \0"u8; // 00B6E948
    protected override void LeaveChoice() => EnableChoice(false);

    private void EnableChoice(bool on)
    {
        for (int id = GagId; id <= OwnerId; id++) Enable(Button(id), on);
    }

    /// <summary>005E5A40.</summary>
    protected override void EnableAll(bool on)
    {
        foreach (var button in _buttonsC8) Enable(button, on);
        base.EnableAll(on);
        if (SelectedA8 < 0) EnableChoice(false);
    }

    /// <summary>005E5D70(names) (RET 0x10): another list.</summary>
    public void ShowList(EnbHeapVector<EnbHeapString>* names)
    {
        TakeNames(names);
        EnableAll(true);
        ShowRows();
    }
}
