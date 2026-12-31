using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What a game master sees of a player: a list of lines that the server sends, one or all of them to take away. Retail has two classes with the same code (cpackethandler's 0073F2E0 and 0073F1F0 make them): what the
/// player has (<see cref="EnbPlayerPackWindow"/>) and his missions (<see cref="EnbMissionLogWindow"/>); the addresses here are those of the second. The model is the one of the ignored, TSI27A, with other texts and without its
/// fourth button. The server is told what is taken away, and the list goes on without it: no packet comes back. <para>Retail makes one for each packet and never lets go of it: closed, it lies in the view until that ends, and
/// after it. Here the view alone holds it, and it leaves the view in the frame after it was closed.</para></summary>
public abstract unsafe class EnbGameMasterWindow : EnbListPanel
{
    private const int ExitId = 1, OneId = 2, AllId = 3, FirstRowId = 6, SliderId = 0xE;

    /// <summary>+0xAC (+0xBC): close, one, all, and one that is hidden.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsAC = new EnbUiButtonGadget?[4];
    /// <summary>+0xBC (+0xCC), +0xD8 (+0xE8): the rows and their texts, counted.</summary>
    private readonly EnbUiButtonGadget?[] _rowsBC = new EnbUiButtonGadget?[Rows];
    private readonly EnbInterfaceTextElementRenderObj?[] _textsD8 = new EnbInterfaceTextElementRenderObj?[Rows];
    /// <summary>+0xF4 (+0x104): whose list it is, as the server said it.</summary>
    internal uint IdF4 { get; private set; }
    /// <summary>+0xF8 (+0x108): the lines.</summary>
    private EnbHeapVector<EnbHeapString> _linesF8;

    internal ReadOnlySpan<EnbUiButtonGadget?> ButtonsAC => _buttonsAC;
    internal ReadOnlySpan<EnbUiButtonGadget?> RowGadgets => _rowsBC;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> RowTexts => _textsD8;
    internal override int Entries => _linesF8.Count;

    /// <summary>006B2460(client) (RET 4).</summary>
    protected EnbGameMasterWindow(IEnbInterfaceClient? client, uint size) : base(client, size) => _linesF8.Construct();

    /// <summary>What stands on the buttons for one and for all, and above the list.</summary>
    private protected abstract ReadOnlySpan<byte> One { get; }
    private protected abstract ReadOnlySpan<byte> All { get; }
    private protected abstract ReadOnlySpan<byte> Title { get; }
    /// <summary>The packet that takes away: 0xED instead of 0xEC.</summary>
    private protected abstract bool Second { get; }
    /// <summary>What is shown for a line that is a heading and nothing to take away; empty: it is none.</summary>
    private protected virtual ReadOnlySpan<byte> HeadingFor(ReadOnlySpan<byte> line) => default;

    private bool IsHeading(int entry) => (uint)entry < (uint)_linesF8.Count && !HeadingFor(_linesF8[entry].Span).IsEmpty;

    /// <summary>vt+0 006B25A0 -&gt; 006B25D0.</summary>
    protected override void Destruct()
    {
        if (Open7C) Close();
        LeaveSlider();
        for (int i = 0; i < Rows; i++)
        {
            _textsD8[i]?.ReleaseRef();
            _textsD8[i] = null;
        }
        _linesF8.Destruct(&DestructText);
        base.Destruct();
    }

    /// <summary>vt+0x54 006B27E0 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi27a\0"u8, "fa_tsi27a.ini\0"u8)) return; // 00B845EC, 00B845F4
        for (int i = 0; i < _buttonsAC.Length; i++)
        {
            _buttonsAC[i] = AddButton(i switch { 0 => "exit", 1 => "button01", 2 => "button02", _ => "button03" }, i + ExitId, default); // 00B91C40
            if (i > 0) Say($"button{i:00}_tsi27a", i switch { 1 => One, 2 => All, _ => "\0"u8 }); // 00B91C24, 00BDA908
        }
        _buttonsAC[3]?.SetHidden(true);
        for (int i = 0; i < Rows; i++)
        {
            _rowsBC[i] = AddRow($"name{i:00}", FirstRowId + i); // 00B7E4FC
            _textsD8[i] = HoldText($"name{i:00}_tsi27a"); // 00B845C8
        }
        Say("ignore00_tsi27a", Title); // 00B91BF8
        MakeSlider(SliderId);
        AddBack(true, default);
    }

    private void Say(string name, ReadOnlySpan<byte> text) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model84).SetTextWidgetText(text, 0);

    /// <summary>vt+0x58 006B2AB0 (raw): empty, until <see cref="ShowLines"/>.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            Clear();
            SetCount(0);
            SliderA0!.Layout(false);
            EnableAll(true);
            _buttonsAC[0]?.Undim();
            OpenPanel();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 006B2C30.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        EnableAll(false);
        Clear();
        CloseBase();
    }

    /// <summary>vt+0x60 006B2D10 (raw): lit are the row under the mouse, the chosen one and the headings.</summary>
    public override void Step()
    {
        ReadSlider();
        SliderA0!.Layout(false);
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        for (int i = 0; i < Rows; i++)
            _textsD8[i]!.SetActiveColour(_rowsBC[i]?.HitTest(x, y) == true || FirstA4 + i == SelectedA8 || IsHeading(FirstA4 + i));
    }

    /// <summary>vt+0x64: nothing in retail. Nobody opens it again.</summary>
    public override void StepClosed() => SetView(null, false);

    /// <summary>vt+0x68 006B2DF0(id) (RET 4).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case OneId:
                PlayClick();
                TakeOne();
                return true;
            case AllId:
                PlayClick();
                Client40!.SendMasterList(Second, IdF4, null, true); // 006B3810
                Close();
                Value98 = 1;
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                PlayRow();
                int chosen = FirstA4 + id - FirstRowId;
                if (chosen >= Entries) return true;
                SelectedA8 = chosen;
                Enable(_buttonsAC[1], !IsHeading(chosen));
                return true;
            default: return false;
        }
    }

    /// <summary>006B35F0 (raw): the chosen one. Not as in retail, which takes the line as many further down as the list is scrolled for the missions (+0xA8 has that in it already: ADD EAX,EDI at 006B362A; 006B0C80 does
    /// not), so another mission than the chosen one, or what lies behind the list.</summary>
    private void TakeOne()
    {
        if (SelectedA8 < 0) return;
        Client40!.SendMasterList(Second, IdF4, _linesF8[SelectedA8].CStr(), false);
        _linesF8.Erase(SelectedA8, &DestructText);
        ShowNew();
    }

    /// <summary>SetPlayerPackDisplayData 006B09D0, 006B3340(id, lines) (RET 8).</summary>
    public void ShowLines(uint id, EnbHeapVector<EnbHeapString>* lines)
    {
        IdF4 = id;
        _linesF8.Clear(&DestructText);
        for (var line = lines->First; line != lines->Last; line++)
        {
            EnbHeapString copy = default;
            copy.ConstructCopy(in *line);
            _linesF8.Append(&copy);
        }
        ShowNew();
        EnableAll(true);
    }

    /// <summary>006B38B0: the list is another one; none is chosen.</summary>
    private void ShowNew()
    {
        SetCount(_linesF8.Count);
        SliderA0!.Layout(false);
        SelectedA8 = -1;
        Enable(_buttonsAC[1], false);
        ShowRows();
    }

    /// <summary>006B3980.</summary>
    private void Clear()
    {
        _linesF8.Clear(&DestructText);
        IdF4 = 0xFFFFFFFF;
    }

    /// <summary>006B3030, RefreshVisiblePlayerPackRows 006B0460.</summary>
    protected override void ShowRows()
    {
        for (int i = 0; i < Rows; i++)
        {
            int entry = FirstA4 + i;
            bool there = (uint)entry < (uint)_linesF8.Count;
            var heading = there ? HeadingFor(_linesF8[entry].Span) : default;
            _textsD8[i]!.SetTextWidgetText(!there ? "\0"u8 : heading.IsEmpty ? TextOf(_linesF8.First + entry) : heading, 0);
            Enable(_rowsBC[i], there && heading.IsEmpty);
        }
    }

    /// <summary>006B32B0(on) (RET 4).</summary>
    private void EnableAll(bool on)
    {
        foreach (var button in _buttonsAC) Enable(button, on);
        foreach (var row in _rowsBC) Enable(row, on);
        if (on && SelectedA8 < 0) Enable(_buttonsAC[1], false);
    }
}

/// <summary>The missions of a player for a game master (0x108 bytes, vtable 00AFDDCC; 006B2460..006B3A40), made when packet 0xEB comes. Type: +0x108.</summary>
public sealed class EnbMissionLogWindow(IEnbInterfaceClient? client) : EnbGameMasterWindow(client, 0x108)
{
    private protected override ReadOnlySpan<byte> One => "Reset\0"u8; // 00B91C74
    private protected override ReadOnlySpan<byte> All => "Reset All\0"u8; // 00B91C68
    private protected override ReadOnlySpan<byte> Title => "Mission Log\0"u8; // 00B91C58
    private protected override bool Second => true;
}

/// <summary>What a player has, for a game master (0x118 bytes, ConstructPlayerPackWindow 006AF220, vtable 00AFDC6C; 006AF220..006B2450), made when packet 0xEA comes: three of the lines are headings (retail keeps them in a
/// map at +0xA0). Type: +0x118.</summary>
public sealed class EnbPlayerPackWindow(IEnbInterfaceClient? client) : EnbGameMasterWindow(client, 0x118)
{
    private protected override ReadOnlySpan<byte> One => "Remove\0"u8; // 00B91C1C
    private protected override ReadOnlySpan<byte> All => "Remove All\0"u8; // 00B91C0C
    private protected override ReadOnlySpan<byte> Title => "Inventory\0"u8; // 00B91BEC
    private protected override bool Second => false;

    private protected override ReadOnlySpan<byte> HeadingFor(ReadOnlySpan<byte> line)
        => line.SequenceEqual("InvShipEquipped"u8) ? "Equipped:\0"u8 // 00B91BD8, 00B91BCC
        : line.SequenceEqual("InvShipCargo"u8) ? "Cargo:\0"u8 // 00B91BBC, 00B91BB4
        : line.SequenceEqual("InvPlayerSecure"u8) ? "Vault:\0"u8 : default; // 00B91BA0, 00B91B98
}
