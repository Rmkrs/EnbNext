using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who is ignored (0x114 bytes, vtable 00AF58B0, model TSI27A; ui_playeropt.cpp 005D8C40..005DAE90): the names, one to add, the target to add, one to take off. "Ignore List" of the chat opens it (<see
/// cref="EnbChatPanel.MakePage"/>). The list belongs to the server: the window asks for it when it opens (0x17), and what is added (10) or taken off (11) comes back as a packet. Not called: 005D9A40, 005D9AC0, 005D9BB0,
/// 005D9C70, 005D9FD0, 005DA060, 005DA570, 005DAAD0, which stand in line where they are used. Type: +0x114.</summary>
public sealed unsafe class EnbIgnoredWindow : EnbNamesPanel, IEnbServerIgnored
{
    /// <summary>00B84604: ui_playeropt.cpp.</summary>
    private const uint File = 0x00B84604;
    private const int ExitId = 1, AddId = 2, RemoveId = 3, AddTargetId = 4, FirstRowId = 6, SliderId = 0xE;
    private const int Ignore = 10, NoLonger = 11, AskList = 0x17;

    /// <summary>+0xAC: the line for a name, counted.</summary>
    internal EnbTextEntryWindow? EntryAC { get; private set; }
    /// <summary>+0xCC: close, one more, the chosen one no longer, the target.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsCC = new EnbUiButtonGadget?[4];
    internal ReadOnlySpan<EnbUiButtonGadget?> ButtonsCC => _buttonsCC;

    /// <summary>005D8C40(client) (RET 4).</summary>
    public EnbIgnoredWindow(IEnbInterfaceClient? client) : base(client, 0x114) { }

    /// <summary>vt+0 005D8E60 -&gt; 005D8E90.</summary>
    protected override void Destruct()
    {
        EntryAC?.Close();
        EntryAC?.Release();
        EntryAC = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005D9100 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi27a\0"u8, "fa_tsi27a.ini\0"u8)) return; // 00B845EC, 00B845F4
        for (int i = 0; i < _buttonsCC.Length; i++)
        {
            // 00B84594.
            _buttonsCC[i] = AddButton(i switch { 0 => "exit", 1 => "button01", 2 => "button02", _ => "button03" }, i + ExitId, default);
            _buttonsCC[i]?.SetLocalizedTooltip("UI_PLAYEROPT\0"u8, i switch { 0 => "exit\0"u8, 1 => "button01\0"u8, 2 => "button02\0"u8, _ => "button03\0"u8 }); // 00B845DC
        }
        MakeRows("name", "_tsi27a", FirstRowId); // 00B7E4FC, 00B845C8
        MakeSlider(SliderId);
        EntryAC = MakeEntry("Ignore Player\0"u8); // 00B845B8
        AddBack(true, default);
    }

    /// <summary>vt+0x58 005D9410 (raw): empty, until the server's list is there.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ClearNames();
            SetCount(0);
            LayoutSlider();
            Ask(AskList);
            EnableAll(true);
            _buttonsCC[0]?.Undim();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005D9610.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        EnableAll(false);
        ClearNames();
        CloseBase();
    }

    /// <summary>vt+0x60 005D9730 (raw).</summary>
    public override void Step()
    {
        ReadSlider();
        LayoutSlider();
        LightRows();
        Enable(_buttonsCC[3], FindPlayerTarget() is not null);
        StepEntry(EntryAC, Ignore);
    }

    /// <summary>vt+0x68 005D9870(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case AddId:
                PlayClick();
                EntryAC!.Open();
                EntryAC.SetText("\0"u8);
                return true;
            case RemoveId:
                PlayClick();
                TakeOff();
                return true;
            case AddTargetId:
                PlayClick();
                AskForTarget(Ignore);
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                Choose(FirstA4 + id - FirstRowId);
                return true;
            default: return false;
        }
    }

    internal override void Choose(int entry)
    {
        PlayRow();
        if (entry >= Entries) return;
        SelectedA8 = entry;
        Enable(_buttonsCC[2], true);
    }

    /// <summary>vt+0x7C 005D99F0(view, open) (RET 8): the line for a name goes with it.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        EntryAC?.SetView(view, false);
        SetViewBase(view, open);
    }

    /// <summary>005DA340 (raw): the server is asked to take the chosen one off; nobody chosen: reported (00B7F3A0, line 0x18B).</summary>
    private void TakeOff()
    {
        if (SelectedA8 < 0 || SelectedA8 >= Entries) EnbRetailReport.ReportFailIfTriggered(0x00B7F3A0, File, 0x18B);
        else Ask(NoLonger, Selected->CStr());
    }

    protected override ReadOnlySpan<byte> Nothing => "\0"u8; // 00BDA908
    protected override void LayoutSlider() => SliderA0!.Layout(false);
    protected override void LeaveChoice() => Enable(_buttonsCC[2], false);

    protected override void EnableAll(bool on)
    {
        foreach (var button in _buttonsCC) Enable(button, on);
        base.EnableAll(on);
        if (on && SelectedA8 < 0) Enable(_buttonsCC[2], false);
    }

    /// <summary>005DA600(names) (RET 0x10): another list. All rows can be pressed then, the empty ones too (retail); a press on one does nothing.</summary>
    public void ShowList(EnbHeapVector<EnbHeapString>* names)
    {
        TakeNames(names);
        ShowRows();
        EnableAll(true);
    }
}
