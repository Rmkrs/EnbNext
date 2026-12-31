using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What can be typed into the chat (0xFC bytes, vtable 00AF0B9C, model TSI29A; ui_commands 0057BAD0..0057D4F0): the commands of slash_commands.ini, seven at once, and what the chosen one does. "Commands" of the chat opens it (<see
/// cref="EnbChatPanel.MakePage"/>). It asks nobody anything. Not called: 0057C8B0, 0057C980, 0057CA20, 0057CAA0, 0057CB20, 0057CB60, 0057D000. Type: +0xFC.</summary>
public sealed unsafe class EnbCommandsWindow : EnbListPanel
{
    internal const int Exit = 1, Add = 2, FirstRow = 4, SliderId = 0xC;

    /// <summary>0x20 bytes: what is typed, and what it does.</summary>
    private struct Command
    {
        public EnbHeapString Name00;
        public EnbHeapString Text10;

        /// <summary>0057C820.</summary>
        public static void Destruct(Command* command)
        {
            command->Text10.Destruct();
            command->Name00.Destruct();
        }
    }

    /// <summary>+0xAC: "exit" and "add", which both close it.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsAC = new EnbUiButtonGadget?[2];
    /// <summary>+0xB4 and +0xD0: the rows and their texts, counted.</summary>
    private readonly EnbUiButtonGadget?[] _rowsB4 = new EnbUiButtonGadget?[Rows];
    private readonly EnbInterfaceTextElementRenderObj?[] _textsD0 = new EnbInterfaceTextElementRenderObj?[Rows];
    /// <summary>+0xEC.</summary>
    private EnbHeapVector<Command> _commandsEC;

    internal override int Entries => _commandsEC.Count;
    internal EnbUiButtonGadget? Button(int id) => _buttonsAC[id - Exit];
    internal EnbUiButtonGadget? Row(int row) => _rowsB4[row];
    internal EnbInterfaceTextElementRenderObj? RowText(int row) => _textsD0[row];

    /// <summary>0057BAD0(client) (RET 4).</summary>
    public EnbCommandsWindow(IEnbInterfaceClient? client) : base(client, 0xFC) => _commandsEC.Construct();

    /// <summary>vt+0 0057BBB0 -&gt; 0057BBE0.</summary>
    protected override void Destruct()
    {
        Close();
        LeaveSlider();
        _commandsEC.Destruct(&Command.Destruct);
        for (int i = 0; i < Rows; i++)
        {
            _textsD0[i]?.ReleaseRef();
            _textsD0[i] = null;
        }
        base.Destruct();
    }

    /// <summary>vt+0x54 0057BE50 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi29a\0"u8, "fa_tsi29a.ini\0"u8)) return; // 00B7E518, 00B7E520
        for (int id = Exit; id <= Add; id++)
        {
            // 00B7E4D4, 00B7E508
            _buttonsAC[id - Exit] = AddButton(id == Exit ? "exit" : "add", id, default);
            _buttonsAC[id - Exit]?.SetLocalizedTooltip("UI_COMMANDS\0"u8, id == Exit ? "exit\0"u8 : "add\0"u8);
        }
        for (int i = 0; i < Rows; i++)
        {
            _rowsB4[i] = AddRow($"name{i:00}", FirstRow + i); // 00B7E4FC
            _textsD0[i] = HoldText($"name{i:00}_tsi29a");     // 00B7E4E8
        }
        MakeSlider(SliderId);
        AddBack(false, default);
        ReadCommands();
    }

    /// <summary>0057C480 (raw): the sections "SLASH-000", "SLASH-001" and so on, up to the first that is not there.</summary>
    private void ReadCommands()
    {
        _commandsEC.Clear(&Command.Destruct);
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(EnbGameFiles.Factory, "slash_commands.ini")) return; // 00B7E594
        Span<byte> section = stackalloc byte[0x40];
        var text = new EnbStringClass();
        for (int i = 0; ; i++)
        {
            var name = new EnbCrtSnprintf(section, "SLASH-%03d"u8); // 00B7E584
            name.Int(i);
            section[Math.Min(name.End(), section.Length - 1)] = 0;
            var key = section[..section.IndexOf((byte)0)];
            if (ini.FindSection(key) is null) break;
            Command command = default;
            command.Name00.Construct();
            command.Text10.Construct();
            ini.GetStringClass(ref text, key, "Command"u8, "Undefined\0"u8);             // 00B7E56C, 00B7E578
            command.Name00.Assign(text.Ptr);
            ini.GetStringClass(ref text, key, "Desc"u8, "No Description available\0"u8); // 00B7E544, 00B7E54C
            command.Text10.Assign(text.Ptr);
            _commandsEC.Append(&command);
        }
        text.Free();
    }

    /// <summary>vt+0x58 0057C080 (raw): from the slider's place on; the one that was chosen stays.</summary>
    public override void Open()
    {
        if (Open7C) return;
        OpenPanel();
        SetCount(_commandsEC.Count);
        foreach (var button in _buttonsAC) Enable(button, true);
        _buttonsAC[0]?.Undim();
    }

    /// <summary>vt+0x5C 0057C1C0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        foreach (var button in _buttonsAC) Enable(button, false);
        CloseBase();
    }

    /// <summary>vt+0x60 0057C210 (raw): lit is the chosen one alone. (Retail asks where the mouse is and does nothing with it.)</summary>
    public override void Step()
    {
        ReadSlider();
        for (int i = 0; i < Rows; i++) _textsD0[i]!.SetActiveColour(FirstA4 + i == SelectedA8);
    }

    protected override void ShowRows()
    {
        for (int i = 0; i < Rows; i++)
            _textsD0[i]!.SetTextWidgetText((uint)(FirstA4 + i) < (uint)_commandsEC.Count ? TextOf(&_commandsEC.First[FirstA4 + i].Name00) : "\0"u8, 0); // 00BDA908
    }

    /// <summary>vt+0x68 0057C320(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit or Add:
                PlayClick();
                Close();
                Value98 = 1;
                return true;
            case >= FirstRow and < FirstRow + Rows:
                PlayRow();
                SelectedA8 = FirstA4 + id - FirstRow;
                if ((uint)SelectedA8 < (uint)_commandsEC.Count) EnbAttachedTexts.Instance!.Peek(Model84)?.SetLines("WRAP_DESC_TSI29A\0"u8, TextOf(&_commandsEC.First[SelectedA8].Text10)); // 00B7E530
                return true;
            default: return false;
        }
    }
}
