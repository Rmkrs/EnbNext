using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what can be typed into the chat, in the Modern UI on the ported client: all commands of slash_commands.ini with what they do, a line to find one, and beside the list the whole text of the chosen one with a button that puts it
/// into the line of the chat. The client's own window of them (<see cref="EnbCommandsWindow"/>), a page of its chat, closes when it is opened, and this one stands there instead; it stays when another page comes.</summary>
internal sealed unsafe class EnbOwnCommands : EnbOwnPage
{
    /// <summary>Its places: a command, by its number; the pane beside the list, its cross and its button.</summary>
    internal const int Row = 1, Pane = 2, PaneCross = 3, Chat = 4;

    private readonly EnbSClient _client;
    private readonly EnbOwnTextBox _search;
    private readonly List<(string Command, string About)> _all = [];
    private readonly List<int> _rows = [];
    private readonly List<string> _lines = [];
    private bool _read, _wanted;
    private int _first, _chosen = -1;

    public EnbOwnCommands(EnbOwnDesk desk, EnbSClient client) : base(desk)
    {
        _client = client;
        _search = MakeLine(32);
        _search.Changed = () => _first = 0;
        // Escape clears it, Enter and Tab keep it; the keys go to the game again.
        _search.OtherKey = key =>
        {
            if (key is not (EnbInventoryKeys.Enter or EnbInventoryKeys.Escape or EnbInventoryKeys.Tab)) return;
            if (key == EnbInventoryKeys.Escape) _search.Editor.Text = "";
            Desk.Type(null);
            Dirty();
        };
    }

    public override string Name => "Commands";
    protected override bool IsGround(int part) => part is Body or Pane;
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernCommands;
    internal string SearchText => _search.Text;
    internal int Count => _rows.Count;

    /// <summary>The command that stands beside the list, -1 none.</summary>
    public int Chosen => _chosen;

    private EnbCommandsWindow? Theirs => (_client.ChatPanel as EnbChatPanel)?.PageF8 as EnbCommandsWindow;

    protected override bool Stands => _wanted;
    protected override void CloseTheirs() => _wanted = false;
    public override bool Replaces(nuint window) => Theirs is { Open7C: true } theirs && theirs.Key == window;

    /// <summary>Once a frame.</summary>
    internal new void Follow()
    {
        if (Theirs is { Open7C: true })
        {
            (_client.ChatPanel as EnbChatPanel)!.ClosePage();
            Want(true);
        }
        base.Follow();
    }

    internal new void Leave()
    {
        _wanted = false;
        base.Leave();
    }

    /// <summary>The menu of the help has it.</summary>
    public void Show()
    {
        if (_wanted) return;
        Want(true);
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    /// <summary>Its key.</summary>
    public void Toggle()
    {
        Want(!_wanted);
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    private void Want(bool open)
    {
        if (_wanted == open) return;
        _wanted = open;
        (_chosen, _first) = (-1, 0);
        _search.Editor.Text = "";
    }

    protected override void Crossed() => Desk.Sound?.Invoke("TextClick03.wav");

    protected override void Closed()
    {
        base.Closed();
        _chosen = -1;
    }

    protected internal override bool Key(in EnbInputEvent e)
    {
        // Who types in the line of the chat leaves that first.
        if (_client.ChatPanel is EnbChatPanel { Window138.IsTyping: true }) return false;
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || _chosen < 0) return base.Key(in e);
        _chosen = -1;
        Dirty();
        return true;
    }

    // The list goes under a mouse that rests: about a line that is gone nothing is said.
    protected override string? Says(int part, int index)
    {
        for (int i = Hits.Count - 1; i >= 0; i--) if (Hits[i].Part == part && Hits[i].Index == index) return Hits[i].Tip;
        return "";
    }

    // ---- the commands

    // As the client reads them (0057C480): the sections "SLASH-000", "SLASH-001" and so on, up to the first that is not there.
    private void Read()
    {
        if (_read) return;
        _read = true;
        using var ini = new EnbIniClass();
        if (EnbGameFiles.Factory is not { } files || !ini.LoadFile(files, "slash_commands.ini")) return;
        for (int i = 0; ini.FindSection(Encoding.ASCII.GetBytes("SLASH-" + i.ToString("000", CultureInfo.InvariantCulture))) is { } section; i++)
            _all.Add((Of(section, "Command"u8, "Undefined"), Of(section, "Desc"u8, "No Description available").Replace("\\n", "\n", StringComparison.Ordinal)));

        static string Of(EnbIniSection section, ReadOnlySpan<byte> entry, string none) => EnbIniClass.FindEntry(section, entry) is { } found ? Encoding.Latin1.GetString(found.Value).Trim() : none;
    }

    // What is typed of it: up to the first thing the player has to say, with the blank before that.
    private static string Typed(string command) => command.IndexOf('<') is var at and >= 0 ? command[..at] : command;

    // ---- how it looks

    protected override void Build()
    {
        Read();
        string wanted = _search.Text.Trim();
        _rows.Clear();
        for (int i = 0; i < _all.Count; i++)
            if (wanted.Length == 0 || _all[i].Command.Contains(wanted, StringComparison.OrdinalIgnoreCase) || _all[i].About.Contains(wanted, StringComparison.OrdinalIgnoreCase)) _rows.Add(i);
        double u = Unit, text = 14 * u, gap = 4 * u, pad = 10 * u, head = 24 * u, rowHeight = RowHeight, commands = Math.Round(230 * u), abouts = Math.Round(460 * u), column = Math.Round(12 * u);
        double content = 8 * u + commands + column + abouts + 8 * u, around = pad * 2 + head + gap + head + gap + Math.Round(18 * u) + gap;
        int visible = Math.Clamp((int)((Desk.Size.Height * .6 - around) / rowHeight), 6, Math.Max(6, _all.Count));
        double width = pad * 2 + content, height = around + visible * rowHeight;
        var at = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, at, Body);
        double x = at.X + pad, y = at.Y + pad;
        Text("Commands", new(x, y, content - head, head), Title, 16 * u);
        Cross(new(at.X + width - pad - head, y, head, head));
        y += head + gap;
        var search = new EnbUiRect(x, y, Math.Round(300 * u), head);
        SearchBox(_search, search, text, "Find a command", "Type part of a command or of what it does.");
        Text(wanted.Length == 0 ? _all.Count + " commands" : _rows.Count + " of " + _all.Count + " commands", new(search.Right + gap * 2, y, x + content - search.Right - gap * 2, head), new(.65f, .7f, .85f), 12 * u, 2);
        y += head + gap;
        var list = new EnbUiRect(x, y, content, visible * rowHeight);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        _first = Math.Clamp(_first, 0, Math.Max(0, _rows.Count - visible));
        if (_rows.Count == 0) Text(_all.Count == 0 ? "The game's command list is not available." : "No command matches.", new(x + 8 * u, y, content - 16 * u, rowHeight), new(.75f, .8f, .92f), text);
        double commandX = x + 8 * u, aboutX = commandX + commands + column;
        for (int n = 0; n < visible && _first + n < _rows.Count; n++)
        {
            int index = _rows[_first + n];
            var row = new EnbUiRect(x, Snap(y + n * rowHeight), content, rowHeight);
            Place(Row, index, row, _all[index].Command + "\n\nClick for details");
            Band(Row, index, row, (_first + n) % 2 == 1, index == _chosen, true);
            Text(Cut(_all[index].Command, commands, text), new(commandX, row.Y, commands, row.Height), new(1, .92f, .55f), text);
            Text(Cut(_all[index].About, abouts - BarRoom, text), new(aboutX, row.Y, abouts, row.Height), new(.85f, .88f, .95f), text);
        }
        ScrollBar(0, list, _rows.Count, visible, _first);
        if (_chosen >= 0) BuildPane(_all[_chosen]);
    }

    private void BuildPane((string Command, string About) one)
    {
        double u = Unit, text = 14 * u, title = 16 * u, gap = 4 * u, pad = 12 * u, head = 24 * u, line = Math.Round(18 * u), width = Math.Round(380 * u), wide = width - pad * 2;
        Wrap(one.About, wide, text, _lines);
        double lines = Math.Max(1, _lines.Count) * line, height = pad * 2 + head + gap + lines + gap * 3 + head;
        var pane = new EnbUiRect(Snap(Bounds.Right + gap <= Desk.Size.Width - width ? Bounds.Right + gap : Math.Max(0, Bounds.X - gap - width)), Snap(Math.Clamp(Bounds.Y, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Frame(EnbOwnFrameKind.Window, pane, Pane);
        double x = pane.X + pad, y = pane.Y + pad;
        Text(Cut(one.Command, wide - head - gap, title), new(x, y, wide - head, head), new(1, .92f, .55f), title);
        var cross = new EnbUiRect(pane.Right - pad - head, y, head, head);
        Place(PaneCross, 0, cross, "Close");
        int pixels = (int)Math.Round(head * Desk.Scale);
        Picture(EnbModernIcons.CloseButton(pixels, Hover.Part == PaneCross), new(Snap(cross.X), Snap(cross.Y), pixels / Desk.Scale, pixels / Desk.Scale));
        y += head + gap;
        for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(x, y + i * line, wide, line), Plain, text);
        Button(Chat, 0, "Type in chat", new(x, y + lines + gap * 3, WidthOf("Type in chat"), head), text, "Put " + Typed(one.Command).TrimEnd() + " in the chat line, to finish and send.");
    }

    // ---- what a click does

    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Wheel(int part, int index, int by)
    {
        if (part is not (Nothing or Pane or PaneCross or Chat)) _first = Math.Max(0, _first - 3 * by);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        switch (part)
        {
            case PaneCross:
                _chosen = -1;
                Desk.Sound?.Invoke("Roll_Select02b.wav");
                break;
            case Row:
                _chosen = _chosen == index ? -1 : index;
                Desk.Sound?.Invoke("fontclick.wav");
                break;
            case Chat when _chosen >= 0:
                Desk.Sound?.Invoke("TextClick03.wav");
                TypeInChat(Typed(_all[_chosen].Command));
                break;
        }
    }

    // The line of the client's chat opens, and what was typed in it goes.
    private void TypeInChat(string text)
    {
        if (_client.ChatPanel is not EnbChatPanel { Window138: { } window, Input140: { } line }) return;
        window.OpenInput(false);
        if (!line.Active3C) return;
        fixed (byte* letters = Encoding.Latin1.GetBytes(text + "\0"))
        {
            line.Text30->Clear();
            line.Text30->InsertText(letters);
        }
        line.Changed38 = true;
    }
}
