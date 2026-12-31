using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the windows with a list of seven rows have in common; each has these functions of its own in retail, with the same code (the ignored 005D9A40, 005D9AC0, the friends 00590480, 00590500, the members of a
/// channel 005E4C60, 005E4CD0). The server is asked for the list when the window opens, and tells each change of it.</summary>
public abstract unsafe class EnbListPanel : EnbChatPanelBase
{
    protected const int Rows = 7;

    /// <summary>+0xA0: the slider.</summary>
    internal EnbSliderGadget? SliderA0 { get; private set; }
    /// <summary>+0xA4: which entry stands in the first row.</summary>
    internal int FirstA4 { get; private protected set; }
    /// <summary>+0xA8: the entry that was chosen; -1 none.</summary>
    internal int SelectedA8 { get; private protected set; } = -1;

    protected EnbListPanel(IEnbInterfaceClient? client, uint size) : base(client, size) { }

    protected abstract void ShowRows();

    /// <summary>How many entries the window shows.</summary>
    internal abstract int Entries { get; }

    protected void MakeSlider(int id)
    {
        SliderA0 = AddSlider(id, false);
        SliderA0.Attach(Model84, false, 0);
    }

    // The slider's gadget goes with the window's others.
    protected void LeaveSlider()
    {
        SliderA0?.Attach(null, false, 0);
        SliderA0 = null;
    }

    /// <summary>005D9AC0 without its last call: the rows anew when the slider stands at another entry.</summary>
    protected void ReadSlider()
    {
        int first = (int)SliderA0!.Value_D4; // __ftol 00A264EC
        if (FirstA4 == first) return;
        FirstA4 = first;
        ShowRows();
    }

    /// <summary>005D9A40(count) without its last call. The rows are shown whatever stood there: +0xA4 is -1 before it.</summary>
    protected void SetCount(int count)
    {
        FirstA4 = -1;
        SliderA0!.SetRange(count, Rows, true);
        ReadSlider();
    }

    protected static void Enable(EnbGadget? gadget, bool on) => gadget?.SetEnabled(on);

    protected static void PlayClick() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
    protected static void PlayRow() => EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8

    /// <summary>The packet 0xA3, its texts empty where they are null.</summary>
    protected void Ask(int what, byte* player = null, byte* channel = null, byte* text = null) => Client40!.SendChatRequest(what, player, channel, text);

    /// <summary>A line to type a name into, 0x14 letters (00649890).</summary>
    protected EnbTextEntryWindow MakeEntry(ReadOnlySpan<byte> title)
    {
        var entry = new EnbTextEntryWindow(Client40!.GetSClient(), EnbTextEntryWindow.Name, 0x14);
        entry.Load();
        entry.AsNameCD = true;
        entry.SetTitle(title);
        return entry;
    }

    /// <summary>005DA0D0, 00590E50 (the same code): a name that was typed goes to the server; the line goes with a yes and with a no.</summary>
    protected void StepEntry(EnbTextEntryWindow? entry, int what)
    {
        if (entry is not { Open7C: true } || entry.ResultC0 == 0) return;
        if (entry.ResultC0 == 2)
        {
            byte* typed = entry.CopyText();
            if (*typed != 0) Ask(what, typed);
            EnbRetailHeap.FreeMemory(typed);
        }
        entry.Close();
    }

    /// <summary>005DAD50, 00592150 (the same code): in space, and the main view's target is a player.</summary>
    protected EnbClientGameObject? FindPlayerTarget()
        => Client40!.GetSClient() is { IsStationShown: false } sclient && sclient.GetMainViewTarget() is { } target && target.IsActivePlayerType() ? target : null;

    /// <summary>005DAB50, 00591A30 (the same code): the target's name, without a title, goes to the server.</summary>
    protected void AskForTarget(int what)
    {
        if (FindPlayerTarget() is not { } target) return;
        EnbHeapString name = default;
        name.Construct();
        target.GetPlainName(ref name);
        Ask(what, name.CStr());
        name.Destruct();
    }

    /// <summary>A row's button, which does not dim (0x400).</summary>
    protected EnbUiButtonGadget? AddRow(string part, int id)
    {
        var row = AddButton(part, id, default);
        if (row is not null) row.Flags2C |= 0x400;
        return row;
    }

    protected EnbInterfaceTextElementRenderObj HoldText(string name) => EnbAttachedTexts.Instance!.Hold(Encoding.ASCII.GetBytes(name + "\0"), Model84);

    /// <summary>strcoll 00A297A7 as the client has it: in the C locale it is strcmp, and nothing calls setlocale.</summary>
    protected static int Compare(byte* a, byte* b)
    {
        for (; *a == *b; a++, b++)
            if (*a == 0) return 0;
        return *a - *b;
    }

    protected static ReadOnlySpan<byte> TextOf(EnbHeapString* text) => new(text->CStr(), (int)text->Length + 1);

    protected static void DestructText(EnbHeapString* text) => text->Destruct();
}

/// <summary>A list of names, sorted: who is ignored, and who is in the private channel. Retail has both classes apart with the same code; the addresses are those of the ignored (005D9xxx, 005DAxxx) and of the
/// members (005Exxxx).</summary>
public abstract unsafe class EnbNamesPanel : EnbListPanel
{
    /// <summary>The names as they are shown (+0xB0, +0xAC), and as they came (+0xC0, +0xBC).</summary>
    private EnbHeapVector<EnbHeapString> _shown;
    private EnbHeapList<EnbHeapString> _names;
    /// <summary>The rows (+0xDC, +0xE4) and their texts (+0xF8, +0x100), counted.</summary>
    private readonly EnbUiButtonGadget?[] _rows = new EnbUiButtonGadget?[Rows];
    private readonly EnbInterfaceTextElementRenderObj?[] _texts = new EnbInterfaceTextElementRenderObj?[Rows];

    internal override int Entries => _shown.Count;
    /// <summary>Counts the lists there were, for Next's own window; 0 until the server has said who is in it.</summary>
    internal int Changes { get; private set; }
    internal bool Heard => Changes != 0;
    /// <summary>That entry is chosen now: a press on its row.</summary>
    internal abstract void Choose(int entry);
    internal ReadOnlySpan<EnbUiButtonGadget?> RowGadgets => _rows;
    internal ReadOnlySpan<EnbInterfaceTextElementRenderObj?> RowTexts => _texts;
    internal EnbHeapString* Entry(int i) => _shown.First + i;
    protected EnbHeapString* Selected => _shown.First + SelectedA8;

    protected EnbNamesPanel(IEnbInterfaceClient? client, uint size) : base(client, size)
    {
        _shown.Construct();
        _names.Construct();
    }

    /// <summary>In 005D8E90, 005E4300: what is left when the window goes.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            EnableAll(false);
            ClearNames();
            CloseBase();
        }
        LeaveSlider();
        for (int i = 0; i < Rows; i++)
        {
            _texts[i]?.ReleaseRef();
            _texts[i] = null;
        }
        _names.Destruct(&DestructText);
        _shown.Destruct(&DestructText);
        base.Destruct();
    }

    protected void MakeRows(string part, string text, int id)
    {
        for (int i = 0; i < Rows; i++)
        {
            _rows[i] = AddRow($"{part}{i:00}", id + i);
            _texts[i] = HoldText($"name{i:00}{text}");
        }
    }

    protected void ClearNames()
    {
        _shown.Clear(&DestructText);
        _names.Clear(&DestructText);
    }

    /// <summary>What stands in a row without a name.</summary>
    protected abstract ReadOnlySpan<byte> Nothing { get; }

    /// <summary>005D9B10, 005E4D10.</summary>
    protected override void ShowRows()
    {
        for (int i = 0; i < Rows; i++)
        {
            bool there = (uint)(FirstA4 + i) < (uint)_shown.Count;
            _texts[i]!.SetTextWidgetText(there ? TextOf(_shown.First + FirstA4 + i) : Nothing, 0);
            Enable(_rows[i], there);
        }
    }

    /// <summary>005D9FD0, 005E5200: lit are the row under the mouse and the chosen one.</summary>
    protected void LightRows()
    {
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        for (int i = 0; i < Rows; i++) _texts[i]!.SetActiveColour(_rows[i]?.HitTest(x, y) == true || FirstA4 + i == SelectedA8);
    }

    /// <summary>005DA2B0, 005E5A40.</summary>
    protected virtual void EnableAll(bool on)
    {
        foreach (var row in _rows) Enable(row, on);
    }

    /// <summary>005D9D10, 005E4F10: all of them sorted, each before the first that is greater; nobody is chosen any more.</summary>
    protected void Sort()
    {
        _shown.Clear(&DestructText);
        for (var node = _names.First; node != _names.Head; node = node->Next)
        {
            EnbHeapString name = default;
            name.ConstructCopy(in node->Value);
            int at = 0;
            while (at < _shown.Count && Compare(name.CStr(), _shown.First[at].CStr()) >= 0) at++;
            _shown.Insert(at, &name);
        }
        SetCount(_shown.Count);
        LayoutSlider();
        SelectedA8 = -1;
        LeaveChoice();
        Changes++;
    }

    /// <summary>The slider follows the window (0066FD80) where the class has it.</summary>
    protected virtual void LayoutSlider() { }
    /// <summary>The buttons for the one who is chosen.</summary>
    protected abstract void LeaveChoice();

    /// <summary>Begins 005DA600, 005E5D70.</summary>
    protected void TakeNames(EnbHeapVector<EnbHeapString>* names)
    {
        _names.Clear(&DestructText);
        for (var name = names->First; name != names->Last; name++) _names.Append()->ConstructCopy(in *name);
        Sort();
    }

    /// <summary>005DA780, 005E5EF0(name).</summary>
    public void Add(EnbHeapString* name)
    {
        _names.Append()->ConstructCopy(in *name);
        Sort();
        ShowRows();
    }

    /// <summary>005DA8C0, 005E6030(name) (raw): the first that is called so, to the letter.</summary>
    public void Remove(EnbHeapString* name)
    {
        for (var node = _names.First; node != _names.Head; node = node->Next)
        {
            if (Compare(node->Value.CStr(), name->CStr()) != 0) continue;
            _names.Erase(node, &DestructText);
            break;
        }
        Sort();
        ShowRows();
    }
}
