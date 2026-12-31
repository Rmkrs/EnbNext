using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the windows behind the chat's settings in the look of the Modern UI: who is ignored, the private channel, who is in it, to join one, its password; and which channels and messages are heard. The client's own window (<see
/// cref="EnbChatPanel.PageF8"/>) stays open behind it and is not seen. It asks the server and hears the answers, its line is the one that is typed in, and a click here presses its button.</summary>
internal sealed unsafe class EnbOwnChatDialog(EnbOwnChat chat) : EnbOwnWindow(chat.Desk)
{
    /// <summary>Its places: the window itself, a name of the list, a button of the client's window by its id, one of the window with the line, a line, a switch by its place.</summary>
    internal const int Back = 1, Row = 2, Press = 3, EntryPress = 4, Field = 5, Switch = 6;
    private const int Rows = 10, MostTyped = 0x40;

    // The ids in the client's windows.
    private const int Exit = 1, JoinField = 2, FirstPassword = 2, EntryCancel = 1, EntryConfirm = 3, EntryField = 4;

    private static readonly EnbRgb s_title = new(1, .85f, .3f), s_plain = new(1, 1, 1), s_words = new(.9f, .93f, 1), s_hot = new(1, 1, .45f), s_quiet = new(.7f, .75f, .88f), s_accent = new(70 / 255f, 160 / 255f, 210 / 255f);

    private readonly record struct State(EnbChatPanelBase? Page, int Changes, int Enabled, bool Entry, uint On);

    private readonly EnbOwnTheirLine[] _typed = [new(MostTyped), new(MostTyped)];
    private readonly List<string> _lines = [];
    private State _state;
    private int _first;
    private bool _leaves;
    private EnbUiPoint _last;

    public override string Name => "ChatDialog";

    /// <summary>The client's window it stands for; none when that is closed, or is one that has no other look yet.</summary>
    private EnbChatPanelBase? Page => Shown(chat.Panel?.PageF8) ?? Shown(chat.Panel?.Page104); // the second: from the menu of the options

    private static EnbChatPanelBase? Shown(EnbInterfaceWindow? window) => window is EnbChatPanelBase { Open7C: true } page
        and (EnbNamesPanel or EnbPrivateChannelWindow or EnbChannelEntryPanel or EnbOptionChannelsWindow or EnbOptionMessagesWindow { What: EnbOptionMessagesWindow.Messages }) ? page : null;

    private static EnbTextEntryWindow? EntryOf(EnbChatPanelBase? page) => page is EnbIgnoredWindow { EntryAC: { Open7C: true } entry } ? entry : null;

    private static EnbTextGadget? LineOf(EnbChatPanelBase? page, int index) => page switch
    {
        EnbIgnoredWindow => index == 0 ? EntryOf(page)?.LineAC : null,
        EnbJoinChannelWindow join => index == 0 ? join.EntryA4 : null,
        EnbChannelPasswordWindow password => index == 0 ? password.FirstA4 : password.SecondA8,
        _ => null,
    };

    private static EnbGadget? ButtonOf(EnbChatPanelBase? page, int id) => page switch
    {
        EnbIgnoredWindow ignored => ignored.ButtonsCC[id - 1],
        EnbChannelMembersWindow members => members.Button(id),
        EnbPrivateChannelWindow channel => channel.Button(id),
        _ => null,
    };

    protected override object? About => Page;

    // What cannot be pressed is one of the two lists' or without words.
    private static bool IsEnabled(EnbChatPanelBase? page, int id) => ButtonOf(page, id)?.IsEnabled() != false;

    public override bool Replaces(nuint window) => Page is { } page && (page.Key == window || page is EnbIgnoredWindow { EntryAC: { } entry } && entry.Key == window);

    /// <summary>Open while the client has such a window; the chat asks in each frame.</summary>
    internal void Follow()
    {
        Desk.Following(this, true);
        if (Page is null) Close();
        else if (!IsOpen) Open();
    }

    /// <summary>The Modern UI goes, and the client's own window is seen again.</summary>
    internal void Leave()
    {
        Desk.Following(this, false);
        _leaves = true;
        Close();
        _leaves = false;
    }

    /// <summary>Closed by the player: so is the client's.</summary>
    protected override void Closed()
    {
        if (!_leaves) Page?.OnAction(Exit);
    }

    // ---- what changed

    protected override bool HasChanged()
    {
        var page = Page;
        var names = page as EnbNamesPanel;
        int enabled = 0;
        if (names is not null)
            for (int id = 2; id <= 6; id++) if ((names is EnbChannelMembersWindow || id <= 4) && IsEnabled(names, id)) enabled |= 1 << id;
        uint on = 0;
        if (page is EnbOptionSwitchWindow switches)
            for (int i = 0; i < switches.Places; i++) if (switches.Switch(i) is { On64: true }) on |= 1u << i;
        var state = new State(page, names?.Changes ?? 0, enabled, EntryOf(page) is not null, on);
        bool changed = state != _state;
        _state = state;
        for (int i = 0; i < _typed.Length; i++) changed |= _typed[i].Read(LineOf(page, i));
        return changed;
    }

    // ---- how it looks

    private double Letters => 14 * Unit;
    private double Head => 24 * Unit;
    private double Gap => 4 * Unit;
    private double RowHeight => Math.Round(22 * Unit);

    protected override void Build()
    {
        switch (Page)
        {
            case EnbIgnoredWindow ignored: Ignored(ignored); break;
            case EnbChannelMembersWindow members: Members(members); break;
            case EnbPrivateChannelWindow channel: Channel(channel); break;
            case EnbJoinChannelWindow join: Join(join); break;
            case EnbChannelPasswordWindow password: Password(password); break;
            case EnbOptionChannelsWindow channels: Channels(channels); break;
            case EnbOptionMessagesWindow messages: Messages(messages); break;
        }
    }

    /// <summary>The window round its middle, wholly on the screen, with its title and the cross. What it gives back is the room in it.</summary>
    private EnbUiRect Window(double contentWidth, double contentHeight, string title)
    {
        double pad = 10 * Unit, width = Math.Round(pad * 2 + contentWidth), height = Math.Round(pad * 2 + Head + Gap + contentHeight);
        var at = Corner(chat.DialogsAt, width, height);
        Bounds = new(at.X, at.Y, width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Back);
        Text(title, new(at.X + pad, at.Y + pad, contentWidth - Head, Head), s_title, 16 * Unit);
        double cross = (int)Math.Round(Head * Desk.Scale) / Desk.Scale;
        Cross(new(Snap(at.X + width - pad - Head), Snap(at.Y + pad), cross, cross));
        return new(at.X + pad, at.Y + pad + Head + Gap, contentWidth, contentHeight);
    }

    private EnbUiPoint Corner(EnbUiPoint middle, double width, double height) => new(
        Snap(Math.Clamp(middle.X * Desk.Size.Width - width / 2, 0, Math.Max(0, Desk.Size.Width - width))),
        Snap(Math.Clamp(middle.Y * Desk.Size.Height - height / 2, 0, Math.Max(0, Desk.Size.Height - height))));

    private double ButtonWidth(string label) => Math.Ceiling(Measure(label, Letters) + 24 * Unit);

    private void Ignored(EnbIgnoredWindow page)
    {
        const string Add = "Add Player", Remove = "Remove Player", Target = "Ignore Target", Confirm = "Confirm", Cancel = "Cancel";
        bool typing = EntryOf(page) is not null;
        double width = Math.Max(Math.Round(320 * Unit), ButtonWidth(Add) + ButtonWidth(Remove) + ButtonWidth(Target) + Gap * 2);
        var room = Window(width, Rows * RowHeight + Gap * 2 + Head + (typing ? Gap * 2 + Head : 0), "Ignore Players");
        Names(page, room, page.Heard ? "No players are ignored." : "Requesting the list of ignored players.");
        double x = room.X, y = room.Y + Rows * RowHeight + Gap * 2;
        PressOf(page, 2, Add, ref x, y);
        PressOf(page, 3, Remove, ref x, y);
        PressOf(page, 4, Target, ref x, y);
        if (!typing) return;
        y += Head + Gap * 2;
        double confirm = ButtonWidth(Confirm), cancel = ButtonWidth(Cancel);
        LineIn(0, new(room.X, y, room.Width - confirm - cancel - Gap * 2, Head));
        Button(EntryPress, EntryConfirm, Confirm, new(room.Right - confirm - cancel - Gap, y, confirm, Head), Letters, null);
        Button(EntryPress, EntryCancel, Cancel, new(room.Right - cancel, y, cancel, Head), Letters, null);
    }

    private static string MemberButton(int id) => id switch { 2 => "Gag", 3 => "Ungag", 4 => "Ban", 5 => "Kick", _ => "Transfer" };

    private void Members(EnbChannelMembersWindow page)
    {
        double all = Gap * 4;
        for (int id = 2; id <= 6; id++) all += ButtonWidth(MemberButton(id));
        var room = Window(Math.Max(Math.Round(320 * Unit), all), Rows * RowHeight + Gap * 2 + Head, "Channel Members");
        Names(page, room, page.Heard ? "No members." : "Requesting the channel members.");
        double x = room.X;
        for (int id = 2; id <= 6; id++) PressOf(page, id, MemberButton(id), ref x, room.Y + Rows * RowHeight + Gap * 2);
    }

    private void PressOf(EnbChatPanelBase page, int id, string label, ref double x, double y)
    {
        double width = ButtonWidth(label);
        Button(Press, id, label, new(x, y, width, Head), Letters, null, IsEnabled(page, id));
        x += width + Gap;
    }

    private void Names(EnbNamesPanel page, EnbUiRect room, string none)
    {
        double u = Unit, height = RowHeight, scale = Desk.Scale;
        int count = page.Entries;
        var list = new EnbUiRect(room.X, room.Y, room.Width, Rows * height);
        _first = Math.Clamp(_first, 0, Math.Max(0, count - Rows));
        Frame(EnbOwnFrameKind.Info, list);
        if (count == 0) Text(none, new(list.X + 8 * u, list.Y, list.Width - 16 * u, height), s_quiet, Letters);
        Span<char> name = stackalloc char[MostTyped];
        for (int n = 0; n < Rows && _first + n < count; n++)
        {
            int entry = _first + n;
            var row = new EnbUiRect(list.X, Snap(list.Y + n * height), list.Width, height);
            Place(Row, entry, row);
            var band = new EnbUiRect(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height);
            bool chosen = entry == page.SelectedA8;
            if (n % 2 == 1) Picture(EnbModernIcons.Fill(new(0, 0, 0), 56), band);
            if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 46), band);
            if (chosen || Hover == (Row, entry)) Picture(EnbModernIcons.SlotHighlight((int)Math.Round(row.Width * scale), (int)Math.Round(row.Height * scale)), row);
            var letters = page.Entry(entry)->Span;
            if (letters.Length > name.Length) letters = letters[..name.Length];
            Encoding.Latin1.GetChars(letters, name);
            Text(name[..letters.Length], new(list.X + 8 * u, row.Y, list.Width - 16 * u, row.Height), s_plain, Letters);
        }
        ScrollBar(0, list, count, Rows, _first);
    }

    // What the switches are for, by their place on the client's page; none: there is no such switch. On the page of the channels each third one is one of the chat's own.
    private static readonly string?[] s_channels =
    [
        "Broadcast", "General Chat", "Explorers", "Private Channel", "Out of Context", "Warriors", "Group", "Market", "Tradesman", "Guild", "New Players", "Sentinels", "Local", "Terran", "Defenders",
        null, "Jenquai", "Enforcers", null, "Progen", null,
    ];
    private static readonly string[] s_messages = ["Player Tells", "NPC Messages", "Game Tips", "Computer (General)", "Computer (Warnings)", "Computer (Errors)", "Attention"];
    private const int OwnChannels = 5, GlobalRows = 7;

    private void Channels(EnbOptionChannelsWindow page)
    {
        double u = Unit, column = Math.Round(170 * u);
        var room = Window(column * 3 + Gap * 4, Head + GlobalRows * RowHeight + Gap * 3 + Head, "Set Channels To Monitor");
        double others = room.X + column + Gap * 4;
        Text("Chat Channels", new(room.X + 4 * u, room.Y, column, Head), s_quiet, Letters);
        Text("Global Channels", new(others + 4 * u, room.Y, column * 2, Head), s_quiet, Letters);
        for (int n = 0; n < OwnChannels; n++) SwitchOf(page, n * 3, s_channels[n * 3]!, new(room.X, room.Y + Head + n * RowHeight, column, RowHeight));
        for (int i = 0, n = 0; i < s_channels.Length; i++)
        {
            if (i % 3 == 0 || s_channels[i] is not { } label) continue;
            SwitchOf(page, i, label, new(others + n / GlobalRows * (column + Gap), room.Y + Head + n % GlobalRows * RowHeight, column, RowHeight));
            n++;
        }

        Decide(room);
    }

    private void Messages(EnbOptionMessagesWindow page)
    {
        double column = Math.Round(190 * Unit);
        int rows = (s_messages.Length + 1) / 2;
        var room = Window(column * 2 + Gap, rows * RowHeight + Gap * 3 + Head, "Set Message Filters");
        for (int i = 0; i < s_messages.Length; i++) SwitchOf(page, i, s_messages[i], new(room.X + i / rows * (column + Gap), room.Y + i % rows * RowHeight, column, RowHeight));
        Decide(room);
    }

    private void SwitchOf(EnbOptionSwitchWindow page, int place, string label, EnbUiRect row)
    {
        double u = Unit, scale = Desk.Scale;
        int box = (int)Math.Round(14 * u * scale);
        Place(Switch, place, row);
        bool hot = Hover == (Switch, place);
        Picture(EnbModernIcons.Check(box, page.Switch(place) is { On64: true }, hot), new(Snap(row.X + 4 * u), Snap(row.Center.Y - box / scale / 2), box / scale, box / scale));
        Text(label, new(row.X + 4 * u + box / scale + 8 * u, row.Y, row.Width, row.Height), hot ? s_hot : s_words, Letters);
    }

    // OK and Cancel, as wide as the wider one.
    private void Decide(EnbUiRect room)
    {
        double width = Math.Max(ButtonWidth("OK"), ButtonWidth("Cancel")), y = room.Bottom - Head;
        Button(Press, EnbOptionSwitchWindow.Ok, "OK", new(room.Right - width * 2 - Gap, y, width, Head), Letters, null);
        Button(Press, EnbOptionSwitchWindow.Cancel, "Cancel", new(room.Right - width, y, width, Head), Letters, null);
    }

    // Some lines of text, and the buttons below them at the right.
    private EnbUiRect Message(string title, string message, double more)
    {
        double width = Math.Round(380 * Unit);
        Wrap(message, width);
        var room = Window(width, _lines.Count * RowHeight + Gap * 2 + more + Head, title);
        for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(room.X, room.Y + i * RowHeight, room.Width, RowHeight), s_words, Letters);
        return room;
    }

    private void Wrap(string message, double width)
    {
        _lines.Clear();
        string line = "";
        foreach (string word in message.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Measure(next, Letters) > width)
            {
                _lines.Add(line);
                line = word;
            }
            else line = next;
        }
        if (line.Length > 0) _lines.Add(line);
    }

    // From the right one to the left one.
    private void MessageButton(int id, string label, EnbUiRect room, ref double right)
    {
        double width = Math.Max(Math.Round(90 * Unit), ButtonWidth(label));
        Button(Press, id, label, new(right - width, room.Bottom - Head, width, Head), Letters, null);
        right -= width + Gap;
    }

    private void Channel(EnbPrivateChannelWindow page)
    {
        var room = Message(page.Title, page.Message, 0);
        double right = room.Right;
        for (int i = 2; i >= 0; i--) if (page.Words[i].Length != 0) MessageButton(i + 2, page.Words[i], room, ref right);
    }

    private void Join(EnbJoinChannelWindow page)
    {
        var room = Message(page.Title, page.Message, Head + Gap * 2);
        double right = room.Right;
        MessageButton(4, "Confirm", room, ref right);
        MessageButton(3, "Cancel", room, ref right);
        LineIn(0, new(room.X, room.Y + _lines.Count * RowHeight + Gap, Math.Round(160 * Unit), Head));
    }

    private void Password(EnbChannelPasswordWindow page)
    {
        bool twice = page.SecondA8 is not null;
        double labels = Math.Round(140 * Unit);
        var room = Message(page.Title, page.Message, (twice ? 2 : 1) * (Head + Gap) + Gap);
        double right = room.Right, y = room.Y + _lines.Count * RowHeight + Gap;
        MessageButton(5, "Confirm", room, ref right);
        MessageButton(4, "Cancel", room, ref right);
        for (int i = 0; i < (twice ? 2 : 1); i++, y += Head + Gap)
        {
            Text(i != 0 ? "Verify Password" : twice ? "Enter Password" : "Password", new(room.X, y, labels, Head), s_quiet, Letters);
            LineIn(i, new(room.X + labels, y, room.Width - labels, Head));
        }
    }

    /// <summary>The client's line, as much of it before the caret as there is room for (only a name can be longer than its box, and there the caret is always at the end: the client writes it anew in each frame).</summary>
    private void LineIn(int index, EnbUiRect box)
    {
        double u = Unit;
        var typed = _typed[index];
        Frame(EnbOwnFrameKind.Info, box, Field, index);
        var inner = new EnbUiRect(box.X + 8 * u, box.Y, box.Width - 16 * u, box.Height);
        Span<char> room = stackalloc char[MostTyped];
        var text = typed.Write(room);
        int start = 0;
        while (start < typed.Caret && Measure(text[start..typed.Caret], Letters) > inner.Width - 4 * u) start++;
        Text(text[start..], inner, s_plain, Letters);
        if (!typed.Active) return;
        double height = Math.Round(Letters * 1.15);
        Next().Show(EnbTextureImage.WhiteTexel, new(Snap(inner.X + Measure(text[start..typed.Caret], Letters)), Snap(inner.Center.Y - height / 2), Math.Max(1, Math.Round(u * Desk.Scale)) / Desk.Scale, height), s_accent, 1);
    }

    // ---- the mouse and the keys

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        switch (part)
        {
            case Row: (page as EnbNamesPanel)?.Choose(index); break;
            case Press when IsEnabled(page, index): page.OnAction(index); break;
            case EntryPress: EntryOf(page)?.OnAction(index); break;
            // As the client's own switch does it: the page is told first, then it changes.
            case Switch when page is EnbOptionSwitchWindow switches && switches.Switch(index) is { } one:
                page.OnAction(EnbOptionSwitchWindow.FirstSwitch + index);
                one.SetOn(!one.On64);
                break;
            // In the client's window a press on the line empties it; one that is typed in stays as it is.
            case Field when LineOf(page, index) is { Active3C: false }:
                if (EntryOf(page) is { } entry) entry.OnAction(EntryField);
                else page.OnAction(page is EnbJoinChannelWindow ? JoinField : FirstPassword + index);
                break;
        }
    }

    protected override void Wheel(int part, int index, int by) => _first -= by;
    protected override void Scroll(int bar, int first) => _first = first;

    protected override void Down(int part, int index, bool right) => _last = PressPoint;

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part != Back) return;
        var (middle, size) = (chat.DialogsAt, Desk.Size);
        // It does not go on beyond the edge, so it comes back at once.
        var at = Corner(new(middle.X + (to.X - _last.X) / size.Width, middle.Y + (to.Y - _last.Y) / size.Height), Bounds.Width, Bounds.Height);
        chat.DialogsAt = new((at.X + Bounds.Width / 2) / size.Width, (at.Y + Bounds.Height / 2) / size.Height);
        _last = to;
        Dirty();
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (part == Back) chat.Save();
        return false;
    }

    /// <summary>While a line of the client's window is typed in, all keys are that line's: Enter, Tab and Escape do there what they do in retail.</summary>
    protected internal override bool Key(in EnbInputEvent e)
    {
        var page = Page;
        var line = LineOf(page, 0) is { Active3C: true } first ? first : LineOf(page, 1) is { Active3C: true } second ? second : null;
        return line is null ? base.Key(in e) : EnbOwnTheirLine.Key(line, in e);
    }
}

/// <summary>Not in the original client: who can be answered, over the chat's first window, while the client's menu of them (<see cref="EnbChatReplyMenu"/>) is open.</summary>
internal sealed unsafe class EnbOwnChatReplies(EnbOwnChat chat) : EnbOwnWindow(chat.Desk)
{
    internal const int Back = 1, Person = 2;
    private const int Most = 5, Longest = 0x40;
    private const string Title = "Reply to";

    private readonly byte[][] _names = [new byte[Longest], new byte[Longest], new byte[Longest], new byte[Longest], new byte[Longest]];
    private readonly int[] _lengths = new int[Most];
    private int _count;
    private bool _leaves;
    private EnbUiRect _chatAt;

    public override string Name => "ChatReplies";

    protected internal override bool IsMenu => true;

    // As the client's own menus here (EnbOwnSmallMenus): the press beside it is for it alone.
    internal override bool PressedBeside(EnbUiPoint point)
    {
        Close();
        return true;
    }

    private EnbChatReplyMenu? Menu => chat.Panel?.Reply1E8 is { Open7C: true } menu ? menu : null;

    public override bool Replaces(nuint window) => Menu?.Key == window;

    internal void Follow()
    {
        Desk.Following(this, true);
        if (Menu is null) Close();
        else if (!IsOpen) Open();
    }

    internal void Leave()
    {
        Desk.Following(this, false);
        _leaves = true;
        Close();
        _leaves = false;
    }

    protected override void Closed()
    {
        if (!_leaves) Menu?.Close();
    }

    protected override bool HasChanged()
    {
        int count = Menu?.Count ?? 0;
        bool changed = _chatAt != chat.Windows[0].Bounds; // another number has other names too
        (_count, _chatAt) = (count, chat.Windows[0].Bounds);
        for (int i = 0; i < count; i++) changed |= EnbOwnChat.Keep(chat.Panel!.Writer(i), _names[i], ref _lengths[i]);
        return changed;
    }

    protected override void Build()
    {
        double u = Unit, letters = 14 * u, pad = 10 * u, head = 28 * u, rowHeight = Math.Round(24 * u), widest = Measure(Title, letters);
        Span<char> name = stackalloc char[Longest];
        for (int i = 0; i < _count; i++) widest = Math.Max(widest, Measure(NameOf(i, name), letters));
        double width = Math.Ceiling(Math.Max(Math.Round(160 * u), widest + pad * 2 + 24 * u)), height = Math.Round(pad * 2 + head + _count * rowHeight);
        Bounds = new(Snap(_chatAt.X), Snap(Math.Max(0, _chatAt.Y - height - 4 * u)), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Back);
        Text(Title, new(Bounds.X + pad, Bounds.Y + pad, width - pad * 2, head - 6 * u), new(1, .85f, .3f), letters);
        for (int i = 0; i < _count; i++)
        {
            var row = new EnbUiRect(Bounds.X + pad / 2, Snap(Bounds.Y + pad + head + i * rowHeight), width - pad, rowHeight);
            Place(Person, i, row);
            Light(Person, i, row);
            Text(NameOf(i, name), new(row.X + pad, row.Y, row.Width - pad * 2, row.Height), Hover == (Person, i) ? new(1, 1, .45f) : new(1, 1, 1), letters);
        }
    }

    private ReadOnlySpan<char> NameOf(int i, Span<char> to) => to[..Encoding.Latin1.GetChars(_names[i].AsSpan(0, _lengths[i]), to)];

    // With the press and not with the release: the client shuts its menu when a button goes down, and asks before that who was chosen.
    protected override void Down(int part, int index, bool right)
    {
        if (part == Person && !right) Menu?.OnAction(index + 1);
    }
}
