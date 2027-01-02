using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: friends, guild, group finder and the captain's log of the Modern UI, over the windows of the ported chat (<see cref="EnbChatPanel.PageF8"/>). The chat asks in each frame.</summary>
internal sealed class EnbOwnSocial(EnbOwnDesk desk, EnbSClient client)
{
    internal readonly EnbOwnFriends Friends = new(desk, client);
    internal readonly EnbOwnGuild Guild = new(desk, client);
    internal readonly EnbOwnFinder Finder = new(desk, client);
    internal readonly EnbOwnLog Log = new(desk, client);
    internal readonly EnbOwnWebPage Web = new(desk, client);

    private EnbOwnPage[]? _all;
    private EnbOwnPage[] All => _all ??= [Friends, Guild, Guild.Texts, Guild.Question, Finder, Finder.Found, Log, Web];

    public void Follow()
    {
        foreach (var page in All) page.Follow();
    }

    public void Leave()
    {
        foreach (var page in All) page.Leave();
    }
}

/// <summary>The friends: one line for each, sorted by the name or by the place, and the name to add is typed in the window itself.</summary>
internal sealed unsafe class EnbOwnFriends(EnbOwnDesk desk, EnbSClient client) : EnbOwnPage(desk)
{
    /// <summary>Its places: a friend; a button, a column and a tick by the id in the client's window; the line, and its two buttons.</summary>
    internal const int Row = 1, Press = 2, Column = 3, Seen = 4, Field = 5, EntryPress = 6;
    private const string File = "fa_tsi28a.ini", Tips = "UI_FRIENDS";
    private const int EntryCancel = 1, EntryConfirm = 3, EntryField = 4;
    private const long Twice = 500;

    private static readonly (int Id, string Label, string Other, string Tip)[] s_buttons =
        [(EnbFriendsWindow.Add, "ADD_TSI28A", "Add New", "add"), (EnbFriendsWindow.Remove, "REMOVE_TSI28A", "Remove", "remove"), (EnbFriendsWindow.AddTarget, "ADD_TARGET_TSI28A", "Add Target", "add_target"),
         (EnbFriendsWindow.AddGroup, "ADD_GROUP_TSI28A", "Add Group", "add_group"), (EnbFriendsWindow.Write, "CHAT_TSI28A", "Send Message", "send_message")];

    private readonly record struct State(EnbFriendsWindow? Page, int Changes, int Chosen, int Enabled, bool Entry);

    private readonly EnbOwnTheirLine _typed = new(0x40);
    private readonly (double X, int Row, double Width)[] _placed = new (double, int, double)[s_buttons.Length];
    // When a row of the window was pressed last, for the second click.
    private readonly uint?[] _pressedAt = new uint?[14];
    private State _state;
    private int _first, _top; // the first row; and that of the picture the player sees, which the wheel may have left already

    public override string Name => "Friends";

    private EnbFriendsWindow? Page => (client.ChatPanel as EnbChatPanel)?.PageF8 is EnbFriendsWindow { Open7C: true } page ? page : null;
    private static EnbTextEntryWindow? EntryOf(EnbFriendsWindow? page) => page?.EntryB0 is { Open7C: true } entry ? entry : null;

    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbFriendsWindow.Exit);
    public override bool Replaces(nuint window) => Page is { } page && (page.Key == window || page.EntryB0 is { } entry && entry.Key == window);

    protected override bool HasChanged()
    {
        var page = Page;
        int enabled = 0;
        if (page is not null) foreach (var button in s_buttons) if (page.Button(button.Id)?.IsEnabled() == true) enabled |= 1 << button.Id;
        var entry = EntryOf(page);
        var state = new State(page, page?.Changes ?? 0, page?.SelectedA8 ?? -1, enabled, entry is not null);
        if (state.Page != _state.Page)
        {
            _first = 0;
            Array.Clear(_pressedAt);
        }
        bool changed = state != _state;
        _state = state;
        return _typed.Read(entry?.LineAC) | changed;
    }

    private static string Label(string id, string other) => EnbOwnWords.Label(File, id, other);
    private static string Said(string key, string other) => EnbOwnWords.Tip(Tips, key) is { Length: > 0 } text ? text : other;

    protected override void Build()
    {
        if (Page is not { } page) return;
        double u = Unit, text = Letters, gap = Gap, pad = 10 * u, head = Head, height = RowHeight, wide = Math.Round(490 * u), names = Math.Round(200 * u);
        bool typing = EntryOf(page) is not null;
        int count = page.Entries, visible = Math.Clamp(count, 8, 14), rows = 1;
        _top = _first = Math.Clamp(_first, 0, Math.Max(0, count - visible));
        double at = 0;
        for (int i = 0; i < s_buttons.Length; i++)
        {
            double width = WidthOf(Label(s_buttons[i].Label, s_buttons[i].Other));
            if (at > 0 && at + width > wide) (at, rows) = (0, rows + 1);
            _placed[i] = (at, rows - 1, width);
            at += width + gap;
        }
        double all = pad * 2 + head + gap + head + visible * height + gap * 2 + rows * (head + gap) + gap + 2 * height + (typing ? head + gap * 2 : 0), whole = pad * 2 + wide;
        var bounds = PlaceAt(whole, all, (Desk.Size.Width - whole) / 2, (Desk.Size.Height - all) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text(Label("ignore00_TSI28A", "Friends List"), new(x, y, wide - head, head), Title, 16 * u);
        Cross(new(bounds.X + whole - pad - head, y, head, head), 1, Said("exit", "Close"));
        y += head + gap;
        double nameX = x + 8 * u, placeX = nameX + names + 12 * u, places = wide - (placeX - x) - 8 * u - (count > visible ? BarRoom : 0);
        string byName = Label("NAME_TSI28A", "Name"), byPlace = Label("STATUS_TSI28A", "Location");
        Heading(Column, EnbFriendsWindow.ByName, byName, new(nameX, y, names, head), !page.ByPlaceAC, Said("name", "Sort by " + byName.ToLowerInvariant()));
        Heading(Column, EnbFriendsWindow.ByPlace, byPlace, new(placeX, y, places, head), page.ByPlaceAC, Said("status", "Sort by " + byPlace.ToLowerInvariant()));
        y += head;
        var list = new EnbUiRect(x, y, wide, visible * height);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        if (count == 0) Text("No friends in the list.", new(nameX, y, wide - 16 * u, height), Quiet, text);
        for (int n = 0; n < visible && _first + n < count; n++)
        {
            int entry = _first + n;
            var friend = page.FriendAt(entry);
            string name = Latin(&friend->Name00), place = Latin(&friend->Place10);
            bool away = EnbFriendsWindow.IsAway(friend->Place10.Span);
            if (away) place = "Offline";
            var row = new EnbUiRect(x, Snap(y + n * height), wide, height);
            Place(Row, entry, row, $"{name}\n{place}\n\nDouble-click to send a message");
            Band(Row, entry, row, n % 2 == 1, entry == page.SelectedA8, !typing);
            Text(Cut(name, names, text), new(nameX, row.Y, names, row.Height), away ? Away : Plain, text);
            Text(Cut(place, places, text), new(placeX, row.Y, places, row.Height), away ? AwayToo : Second, text);
        }
        y += visible * height + gap;
        ScrollBar(0, list, count, visible, _first);
        y += gap;
        for (int i = 0; i < s_buttons.Length; i++)
        {
            var (id, label, other, tip) = s_buttons[i];
            Button(Press, id, Label(label, other), new(x + _placed[i].X, y + _placed[i].Row * (head + gap), _placed[i].Width, head), text, EnbOwnWords.Tip(Tips, tip), Works(page, id));
        }
        y += rows * (head + gap) + gap;
        Tick(Seen, EnbFriendsWindow.EveryoneId, Label("ANYONE_TSI28A", "Anyone can see my connection status"), new(x, y, wide, height), !page.RestrictedAD, true, one: true);
        y += height;
        Tick(Seen, EnbFriendsWindow.FriendsOnlyId, Label("FRIENDS_TSI28A", "Only Friends can see my status"), new(x, y, wide, height), page.RestrictedAD, true, one: true);
        y += height;
        if (!typing) return;
        y += gap;
        string add = Label("ADD_TSI28A", "Add New");
        double adds = WidthOf(add), cancels = WidthOf("Cancel");
        var box = new EnbUiRect(x, y, wide - adds - cancels - gap * 2, head);
        SearchFrame(box);
        Place(Field, 0, box, "Type the name of the player to add.");
        string shown = _typed.WithCaret();
        Text(shown.Length > 0 ? shown : "Player name", new(box.X + 8 * u, y, box.Width - 16 * u, head), shown.Length > 0 ? Plain : Empty, text);
        Button(EntryPress, EntryConfirm, add, new(box.Right + gap, y, adds, head), text, "Add this player to your friends list.");
        Button(EntryPress, EntryCancel, "Cancel", new(box.Right + gap * 2 + adds, y, cancels, head), text, "Do not add a player.");
    }

    private static bool Works(EnbFriendsWindow page, int id) => EntryOf(page) is null && page.Button(id)?.IsEnabled() == true;

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (EntryOf(page) is { } entry)
        {
            // Nothing else is done before the name is there.
            if (part == EntryPress) entry.OnAction(index);
            else if (part == Field) entry.OnAction(EntryField);
            return;
        }
        switch (part)
        {
            case Row:
                // The second click counts for the row of the window, and only when he was chosen already.
                ref uint? before = ref _pressedAt[index - _top];
                uint now = Desk.Clock();
                bool twice = before is { } first && now - first < Twice;
                before = twice ? null : now;
                page.Choose(index, twice && page.SelectedA8 == index);
                break;
            case Press when Works(page, index): page.OnAction(index); break;
            case Column or Seen: page.OnAction(index); break;
        }
    }

    protected override void Wheel(int part, int index, int by) => _first -= by;
    protected override void Scroll(int bar, int first) => _first = first;

    protected internal override bool Key(in EnbInputEvent e) => EntryOf(Page)?.LineAC is { Active3C: true } line ? EnbOwnTheirLine.Key(line, in e) : base.Key(in e);
}

/// <summary>The guild: its members at the left, what the player may do by his rank at the right, and below both what is typed or asked.</summary>
internal sealed unsafe class EnbOwnGuild : EnbOwnPage
{
    internal const int Row = 1, Press = 2, Field = 3, EntryPress = 4, Answer = 5;
    private const string File = "fa_tsi35a.ini", Tips = "UI_GUILD", LineTips = "UI_STRINGENTRY";
    private const int EntryCancel = 1, EntryConfirm = 3, EntryField = 4;

    private static readonly (int Id, string Label, string Other, string Tip)[] s_buttons =
    [
        (EnbGuildWindow.ShowStats, "SHOWSTATS", "Stats", "STATS"), (EnbGuildWindow.Contributions, "CONTRIBUTIONS", "Contributions", "CONTRIBUTION"), (EnbGuildWindow.Leave, "LEAVE", "Leave", "LEAVE"),
        (EnbGuildWindow.Recruit, "RECRUIT", "Recruit", "RECRUIT"), (EnbGuildWindow.Kick, "REMOVE", "Remove", "REMOVE"), (EnbGuildWindow.Promote, "PROMOTE", "Promote", "PROMOTE"), (EnbGuildWindow.Demote, "DEMOTE", "Demote", "DEMOTE"),
        (EnbGuildWindow.Disband, "DISBAND", "Disband", "DISBAND"), (EnbGuildWindow.Tag, "TAG", "Tag", "TAG"), (EnbGuildWindow.Message, "MESSAGE", "Message", "MESSAGE"), (EnbGuildWindow.Public, "PUBLIC", "Public", "MAKE_PUBLIC"),
        (EnbGuildWindow.Private, "PRIVATE", "Private", "MAKE_PRIVATE"),
    ];

    private readonly record struct State(EnbGuildWindow? Page, int Changes, int Enabled, int Questions);

    private readonly EnbSClient _client;
    private readonly EnbOwnTheirLine _typed = new(0x100);
    private readonly List<string> _lines = [];
    private State _state;
    private int _first;

    internal readonly EnbOwnGuildTexts Texts;
    internal readonly EnbOwnGuildQuestion Question;

    public EnbOwnGuild(EnbOwnDesk desk, EnbSClient client) : base(desk)
    {
        _client = client;
        Texts = new(desk, this);
        Question = new(desk, client, this);
    }

    public override string Name => "Guild";

    internal EnbGuildWindow? Page => (_client.ChatPanel as EnbChatPanel)?.PageF8 is EnbGuildWindow { Open7C: true } page ? page : null;
    private static EnbTextEntryWindow? EntryOf(EnbGuildWindow? page) => page?.ShortC4 is { Open7C: true } name ? name : page?.LongC0 is { Open7C: true } text ? text : null;

    protected override bool Stands => Page is not null;
    // Another question is another window.
    protected override object? About => Question.Theirs is null ? Page : Question.Which;
    protected override void CloseTheirs() => Page!.OnAction(EnbGuildWindow.Exit);
    public override bool Replaces(nuint window) => Page is { } page && (page.Key == window || page.ShortC4 is { } name && name.Key == window || page.LongC0 is { } text && text.Key == window);

    internal static string Label(string id, string other) => EnbOwnWords.Label(File, id + "_TSI35a", other);

    protected override bool HasChanged()
    {
        var page = Page;
        int enabled = 0;
        if (page is not null) foreach (var button in s_buttons) if (Works(page, button.Id)) enabled |= 1 << button.Id;
        var entry = EntryOf(page);
        var state = new State(page, page?.Changes ?? 0, enabled, Question.Now);
        if (state.Page != _state.Page) _first = 0;
        bool changed = state != _state;
        _state = state;
        return _typed.Read(entry?.LineAC) | changed;
    }

    private static string TitleOf(int asked) => asked switch
    {
        EnbGuildWindow.Recruit => "Recruit Member",
        EnbGuildWindow.Tag => "Set Member Tag",
        EnbGuildWindow.Message => "Enter Guild Message",
        EnbGuildWindow.ShowStats => "Enter Guild Name",
        _ => "Create a new Guild",
    };

    protected override void Build()
    {
        if (Page is not { } page) return;
        var asks = Question.Theirs;
        bool typing = EntryOf(page) is not null, held = typing || asks is not null;
        double u = Unit, text = Letters, small = Small, gap = Gap, pad = 10 * u, head = Head, section = 18 * u, height = RowHeight, lists = Math.Round(460 * u), between = Math.Round(12 * u), side = Math.Round(170 * u);
        double wide = lists + between + side, names = Math.Round(150 * u), ranks = Math.Round(110 * u), line = Math.Round(18 * u);
        int count = page.Entries, visible = Math.Clamp(count, 12, 18);
        _first = Math.Clamp(_first, 0, Math.Max(0, count - visible));
        double body = Math.Max(section + head + visible * height + Math.Round(16 * u), section + s_buttons.Length * (head + gap) - gap);
        _lines.Clear();
        if (held) Wrap(asks is null ? TitleOf(page.Asked) : Question.Asks, wide, text, _lines);
        double all = pad * 2 + head + gap + body + (held ? gap * 2 + _lines.Count * line + gap + head : 0), whole = pad * 2 + wide;
        var bounds = PlaceAt(whole, all, (Desk.Size.Width - whole) / 2, (Desk.Size.Height - all) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text(Label("ignore00", "Guild Information"), new(x, y, wide - head, head), Title, 16 * u);
        Cross(new(bounds.X + whole - pad - head, y, head, head), 1, EnbOwnWords.Tip(Tips, "EXIT") is { Length: > 0 } tip ? tip : "Close");
        y += head + gap;
        double top = y;
        Text(Label("MEMBER_TITLE", "All Members"), new(x, y, lists, section), Section, small);
        y += section;
        double nameX = x + 8 * u, rankX = nameX + names + 12 * u, placeX = rankX + ranks + 12 * u, places = lists - (placeX - x) - 8 * u - (count > visible ? BarRoom : 0);
        Text(Label("NAME", "Name"), new(nameX, y, names, head), Quiet, text);
        Text(Label("STATUS", "Rank"), new(rankX, y, ranks, head), Quiet, text);
        Text(EnbOwnWords.Label("fa_tsi28a.ini", "STATUS_TSI28A", "Location"), new(placeX, y, places, head), Quiet, text);
        y += head;
        var list = new EnbUiRect(x, y, lists, visible * height);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        for (int n = 0; n < visible && _first + n < count; n++)
        {
            int entry = _first + n;
            page.MemberAt(entry, out var nameOf, out var textOf);
            string name = Encoding.Latin1.GetString(nameOf), status = Encoding.Latin1.GetString(textOf);
            var (rank, place, away) = StatusOf(status);
            var row = new EnbUiRect(x, Snap(y + n * height), lists, height);
            Place(Row, entry, row, name + (status.Length > 0 ? "\n" + status : "") + (away ? "\nOffline" : ""));
            Band(Row, entry, row, n % 2 == 1, entry == page.SelectedA8, !held);
            Text(Cut(name, names, text), new(nameX, row.Y, names, row.Height), away ? Away : Plain, text);
            Text(Cut(rank, ranks, text), new(rankX, row.Y, ranks, row.Height), away ? AwayToo : Second, text);
            Text(Cut(place, places, text), new(placeX, row.Y, places, row.Height), away ? AwayToo : Second, text);
        }
        ScrollBar(0, list, count, visible, _first);
        if (count > 0) Text(count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " member" : " members"), new(x, y + list.Height, lists, Math.Round(16 * u)), new(.6f, .65f, .8f), small, 2);
        double right = x + lists + between, down = top;
        Text(Label("LEADER_TITLE", "Rank Abilities"), new(right, down, side, section), Section, small);
        down += section;
        foreach (var (id, label, other, about) in s_buttons)
        {
            Button(Press, id, Label(label, other), new(right, down, side, head), text, EnbOwnWords.Tip(Tips, about), !held && Works(page, id));
            down += head + gap;
        }
        if (!held) return;
        y = top + body + gap * 2;
        for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(x, y + i * line, wide, line), Title, text);
        y += _lines.Count * line + gap;
        if (asks is not null)
        {
            Question.Answers(out string yes, out string no);
            double yeses = WidthOf(yes);
            Button(Answer, 0, yes, new(x, y, yeses, head), text, "");
            Button(Answer, 1, no, new(x + yeses + gap, y, WidthOf(no), head), text, "");
            return;
        }
        double confirms = WidthOf("Confirm"), cancels = WidthOf("Cancel");
        var box = new EnbUiRect(x, y, wide - confirms - cancels - gap * 2, head);
        SearchFrame(box);
        Place(Field, 0, box, EnbOwnWords.Tip(LineTips, "VALUE_BUTTON"));
        Text(Cut(_typed.WithCaret(), box.Width - 16 * u, text), new(box.X + 8 * u, y, box.Width - 16 * u, head), Plain, text);
        Button(EntryPress, EntryConfirm, "Confirm", new(box.Right + gap, y, confirms, head), text, EnbOwnWords.Tip(LineTips, "CONFIRM"));
        Button(EntryPress, EntryCancel, "Cancel", new(box.Right + gap * 2 + confirms, y, cancels, head), text, EnbOwnWords.Tip(LineTips, "CANCEL"));
    }

    /// <summary>What the server says of a member: his rank between two ", and where he is or "(offline)". Of one who is online it says no place at times, of the player himself for one: then that he is.</summary>
    internal static (string Rank, string Place, bool Away) StatusOf(string status)
    {
        status = status.Trim();
        bool away = status.Contains("(offline)", StringComparison.Ordinal);
        string rank = status, place = "";
        if (status.StartsWith('"') && status.IndexOf('"', 1) is > 0 and var end) (rank, place) = (status[1..end], status[(end + 1)..].Trim());
        return (rank, away ? "Offline" : place.Length > 0 ? place : "Online", away);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (Question.Theirs is not null)
        {
            if (part == Answer) Question.Say(index);
            return;
        }
        if (EntryOf(page) is { } entry)
        {
            if (part == EntryPress) entry.OnAction(index);
            else if (part == Field) entry.OnAction(EntryField);
            return;
        }
        if (part == Row) page.Choose(index);
        else if (part == Press && Works(page, index)) page.OnAction(index);
    }

    // Retail lets one whose rank nobody knows be removed and promoted; the Modern UI does not.
    private static bool Works(EnbGuildWindow page, int id) => page.Button(id)?.IsEnabled() == true && (id is not (EnbGuildWindow.Kick or EnbGuildWindow.Promote or EnbGuildWindow.Demote) || page.KnowsRank);

    protected override void Wheel(int part, int index, int by) => _first -= by;
    protected override void Scroll(int bar, int first) => _first = first;

    protected internal override bool Key(in EnbInputEvent e) => EntryOf(Page)?.LineAC is { Active3C: true } line ? EnbOwnTheirLine.Key(line, in e) : base.Key(in e);
}

/// <summary>What the server tells about a guild (its numbers, who gave what), beside the guild's window.</summary>
internal sealed unsafe class EnbOwnGuildTexts(EnbOwnDesk desk, EnbOwnGuild guild) : EnbOwnPage(desk)
{
    internal const int Back = 1;
    private EnbGuildTextsWindow? _page;
    private int _changes, _first;
    private EnbUiRect _beside;

    public override string Name => "GuildTexts";
    protected override bool IsGround(int part) => part == Back;
    private EnbGuildTextsWindow? Page => guild.Page?.TextsBC is { Open7C: true } page ? page : null;
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(1);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        var page = Page;
        bool changed = page != _page || (page?.Changes ?? 0) != _changes || guild.Bounds != _beside;
        if (page != _page) _first = 0;
        (_page, _changes, _beside) = (page, page?.Changes ?? 0, guild.Bounds);
        return changed;
    }

    protected override void Build()
    {
        if (Page is not { } page) return;
        double u = Unit, text = Letters, gap = Gap, pad = 12 * u, head = Head, line = Math.Round(18 * u), width = Math.Round(420 * u), room = width - pad * 2;
        int count = page.Count, visible = Math.Clamp(count, 6, 24);
        _first = Math.Clamp(_first, 0, Math.Max(0, count - visible));
        double height = pad * 2 + head + gap + visible * line, x = _beside.Right + gap <= Desk.Size.Width - width ? _beside.Right + gap : Math.Max(0, _beside.X - gap - width);
        Bounds = new(Snap(x), Snap(Math.Clamp(_beside.Y, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Back);
        double cx = Bounds.X + pad, cy = Bounds.Y + pad;
        Text(EnbOwnWords.Label("fa_tsi36a.ini", "TITLE_TSI36a", "Guild Display"), new(cx, cy, room - head, head), Title, 16 * u);
        Cross(new(Bounds.Right - pad - head, cy, head, head));
        cy += head + gap;
        for (int i = 0; i < visible && _first + i < count; i++)
            Text(Cut(Encoding.Latin1.GetString(page.TextAt(_first + i)), room - (count > visible ? BarRoom : 0), text), new(cx, cy + i * line, room, line), Plain, text);
        ScrollBar(0, new(cx, cy, room + pad / 2, visible * line), count, visible, _first);
    }

    protected override void Wheel(int part, int index, int by) => _first -= by;
    protected override void Scroll(int bar, int first) => _first = first;
}

/// <summary>A question of the server about a guild (to join one, to leave it, a new leader): in the guild's window while that is open, else in a small one of its own.</summary>
internal sealed unsafe class EnbOwnGuildQuestion(EnbOwnDesk desk, EnbSClient client, EnbOwnGuild guild) : EnbOwnPage(desk)
{
    private readonly List<string> _lines = [];
    private int _seen;

    public override string Name => "GuildQuestion";
    protected override bool HasSettings => false;

    /// <summary>The client's window with that question.</summary>
    internal EnbQuestionWindow? Theirs => client.ShownQuestion is { Open7C: true } question && question.Name18C.StartsWith("GUILD_"u8) ? question : null;

    /// <summary>Which question that is; 0 none.</summary>
    internal int Now => Theirs?.Changes ?? 0;

    /// <summary>That question, and no other one: the client's window is the same for all.</summary>
    internal object Which
    {
        get
        {
            if (_which == Now) return _one;
            _which = Now;
            return _one = new();
        }
    }
    private object _one = new();
    private int _which;

    protected override object? About => Which;
    protected override bool Stands => Theirs is not null && guild.Page is null;
    protected override void CloseTheirs() { }
    protected override bool ClosesWithEscape => false;
    public override bool Replaces(nuint window) => Theirs?.Key == window;

    internal string Asks
    {
        get
        {
            var text = new StringBuilder();
            for (int i = 0; i < 16; i++)
            {
                if (Theirs?.Line(i)?.RenderObject08 is not EnbInterfaceTextElementRenderObj line) continue;
                string words = WordsOf(line);
                if (words.Length == 0) continue;
                if (text.Length > 0) text.Append(' ');
                text.Append(words);
            }
            return text.ToString();
        }
    }

    private static string WordsOf(EnbInterfaceTextElementRenderObj text) => Encoding.Latin1.GetString(text.Text.Text).TrimEnd('\0').Trim();

    internal void Answers(out string yes, out string no)
    {
        yes = Theirs?.AnswerText(0)?.RenderObject08 is EnbInterfaceTextElementRenderObj first && WordsOf(first) is { Length: > 0 } a ? a : "Accept";
        no = Theirs?.AnswerText(1)?.RenderObject08 is EnbInterfaceTextElementRenderObj second && WordsOf(second) is { Length: > 0 } b ? b : "Reject";
    }

    internal void Say(int answer)
    {
        if (Theirs is { } question && answer < question.AnswerCountAC) question.OnAction(answer + 1);
    }

    protected override bool HasChanged()
    {
        int now = Now;
        bool changed = now != _seen;
        _seen = now;
        return changed;
    }

    protected override void Build()
    {
        if (Theirs is null) return;
        double u = Unit, text = Letters, gap = Gap, pad = 12 * u, head = Head, line = Math.Round(18 * u), width = Math.Round(420 * u), room = width - pad * 2;
        Wrap(Asks, room, text, _lines);
        double height = pad * 2 + head + gap + _lines.Count * line + gap * 2 + head;
        Bounds = new(Snap((Desk.Size.Width - width) / 2), Snap((Desk.Size.Height - height) * .4), width, height);
        // Nothing behind it can be pressed before it is answered.
        Place(EnbOwnGuildTexts.Back, 1, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, Bounds, EnbOwnGuildTexts.Back);
        double x = Bounds.X + pad, y = Bounds.Y + pad;
        Text(EnbOwnGuild.Label("ignore00", "Guild Information"), new(x, y, room, head), Title, 16 * u);
        y += head + gap;
        for (int i = 0; i < _lines.Count; i++) Text(_lines[i], new(x, y + i * line, room, line), Plain, text);
        y += _lines.Count * line + gap * 2;
        Answers(out string yes, out string no);
        double yeses = WidthOf(yes);
        Button(EnbOwnGuild.Answer, 0, yes, new(x, y, yeses, head), text, "");
        Button(EnbOwnGuild.Answer, 1, no, new(x + yeses + gap, y, WidthOf(no), head), text, "");
    }

    protected override void Click(int part, int index, bool right)
    {
        if (!right && part == EnbOwnGuild.Answer) Say(index);
    }
}

/// <summary>To look for a group, and its rules.</summary>
internal sealed class EnbOwnFinder : EnbOwnPage
{
    internal const int Press = 1, Rule = 2;
    private const string File = "fa_tsi24a.ini", Tips = "UI_FIND_LEAVE";

    private static readonly (int Id, string Label)[] s_rules =
        [(EnbGroupFinderWindow.InvitesId, "INVITES_opt00"), (EnbGroupFinderWindow.SplitId, "AUTO_SPLIT_opt00"), (EnbGroupFinderWindow.LootingId, "LOOTING_opt00"), (EnbGroupFinderWindow.ReleaseId, "AUTO_RELEASE_LOOTING_opt00")];

    private readonly record struct State(EnbGroupFinderWindow? Page, bool Looks, bool Lists, int Enabled, int On, bool Grouped);

    private readonly EnbSClient _client;
    private State _state;
    internal readonly EnbOwnFound Found;

    public EnbOwnFinder(EnbOwnDesk desk, EnbSClient client) : base(desk)
    {
        _client = client;
        Found = new(desk, this);
    }

    public override string Name => "Finder";
    internal EnbGroupFinderWindow? Page => (_client.ChatPanel as EnbChatPanel)?.PageF8 is EnbGroupFinderWindow { Open7C: true } page ? page : null;
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbGroupFinderWindow.Exit);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        var page = Page;
        int enabled = 0, on = 0;
        if (page is not null)
        {
            for (int id = EnbGroupFinderWindow.Look; id <= EnbGroupFinderWindow.Disband; id++) if (Works(page, id)) enabled |= 1 << id;
            for (int id = EnbGroupFinderWindow.InvitesId; id <= EnbGroupFinderWindow.ReleaseId; id++)
            {
                if (page.Check(id)?.IsEnabled() == true) enabled |= 1 << id;
                if (page.Check(id)?.On64 == true) on |= 1 << id;
            }
        }
        var state = new State(page, page?.LooksA0 ?? false, page?.FoundA8 is { Open7C: true }, enabled, on, _client.IsInGroup());
        bool changed = state != _state;
        _state = state;
        return changed;
    }

    protected override void Build()
    {
        if (Page is not { } page) return;
        double u = Unit, gap = Gap, pad = 10 * u, head = Head, row = RowHeight, wide = Math.Round(340 * u);
        int rules = _state.Grouped ? 4 : 2;
        double height = pad * 2 + head + gap + 4 * (head + gap) + gap + rules * row, width = pad * 2 + wide;
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad;
        Text("Group Finder", new(x, y, wide - head, head), Title, 16 * u);
        Cross(new(bounds.X + width - pad - head, y, head, head), 1, EnbOwnWords.Tip(Tips, "EXIT") is { Length: > 0 } tip ? tip : "Close");
        y += head + gap;
        Wide(page, EnbGroupFinderWindow.Look, _state.Looks ? "Stop Looking" : EnbOwnWords.Label(File, "LOOKING_opt00", "Looking for new Group"), _state.Looks ? "STOP_LOOKING" : "LOOK_FOR_GROUP", _state.Looks, x, ref y, wide);
        Wide(page, EnbGroupFinderWindow.Find, _state.Lists ? "Close List" : EnbOwnWords.Label(File, "FIND_opt00", "Available Recruits"), _state.Lists ? "CLOSE_LIST" : "AVAILABLE_RECRUITS", _state.Lists, x, ref y, wide);
        Wide(page, EnbGroupFinderWindow.Leave, EnbOwnWords.Label(File, "LEAVE_opt00", "Leave Group"), "LEAVE_GROUP", false, x, ref y, wide);
        Wide(page, EnbGroupFinderWindow.Disband, EnbOwnWords.Label(File, "DISBAND_opt00", "Disband Group"), "DISBAND_GROUP", false, x, ref y, wide);
        y += gap;
        foreach (var (id, label) in s_rules)
        {
            // Two of them are only for a group.
            if ((id is EnbGroupFinderWindow.SplitId or EnbGroupFinderWindow.LootingId) && !_state.Grouped) continue;
            Tick(Rule, id, EnbOwnWords.Label(File, label, ""), new(x, y, wide, row), page.Check(id)?.On64 == true, page.Check(id)?.IsEnabled() == true, one: false);
            y += row;
        }
    }

    private void Wide(EnbGroupFinderWindow page, int id, string label, string tip, bool active, double x, ref double y, double width)
    {
        var bounds = new EnbUiRect(x, y, width, Head);
        Button(Press, id, label, bounds, Letters, EnbOwnWords.Tip(Tips, tip), Works(page, id));
        if (active) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 40), bounds);
        y += Head + Gap;
    }

    // Retail shows everybody in a group that he can disband it; the Modern UI only who leads it.
    private bool Works(EnbGroupFinderWindow page, int id) => page.Button(id)?.IsEnabled() == true && (id != EnbGroupFinderWindow.Disband || _client.IsGroupLeader());

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (part == Press && Works(page, index)) page.OnAction(index);
        else if (part == Rule && page.Check(index) is { } rule && rule.IsEnabled())
        {
            // The client's box turns itself before its window hears of it.
            rule.SetOn(!rule.On64);
            page.OnAction(index);
        }
    }
}

/// <summary>Who looks for a group, beside the finder's window; a click takes him as the target.</summary>
internal sealed unsafe class EnbOwnFound(EnbOwnDesk desk, EnbOwnFinder finder) : EnbOwnPage(desk)
{
    internal const int Back = 1, Person = 2, Column = 3;
    private const string File = "fa_tsi25a.ini";
    private EnbFoundPlayersWindow? _page;
    private int _changes, _first;
    private EnbUiRect _beside;

    public override string Name => "FinderList";
    protected override bool IsGround(int part) => part == Back;
    private EnbFoundPlayersWindow? Page => finder.Page?.FoundA8 is { Open7C: true } page ? page : null;
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbFoundPlayersWindow.Exit);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        var page = Page;
        bool changed = page != _page || (page?.Changes ?? 0) != _changes || finder.Bounds != _beside;
        if (page != _page) _first = 0;
        (_page, _changes, _beside) = (page, page?.Changes ?? 0, finder.Bounds);
        return changed;
    }

    protected override void Build()
    {
        if (Page is not { } page) return;
        double u = Unit, text = Letters, gap = Gap, pad = 12 * u, head = Head, height = RowHeight, width = Math.Round(440 * u), room = width - pad * 2;
        int count = page.Entries, visible = Math.Clamp(count, 8, 16);
        _first = Math.Clamp(_first, 0, Math.Max(0, count - visible));
        double all = pad * 2 + head + gap + head + visible * height + gap, x = _beside.Right + gap <= Desk.Size.Width - width ? _beside.Right + gap : Math.Max(0, _beside.X - gap - width);
        Bounds = new(Snap(x), Snap(Math.Clamp(_beside.Y, 0, Math.Max(0, Desk.Size.Height - all))), width, all);
        Frame(EnbOwnFrameKind.Window, Bounds, Back);
        double cx = Bounds.X + pad, cy = Bounds.Y + pad;
        Text(EnbOwnWords.Label(File, "SEARCH_opt01", "Search Results"), new(cx, cy, room - head, head), Title, 16 * u);
        Cross(new(Bounds.Right - pad - head, cy, head, head));
        cy += head + gap;
        double nameX = cx + 8 * u, names = Math.Round(200 * u), kindX = nameX + names + 8 * u, kinds = Math.Round(130 * u), levelX = kindX + kinds + 8 * u, levels = cx + room - 8 * u - levelX;
        Over(page, EnbFoundPlayersWindow.ByName, "NAME_opt01", "Name", new(nameX, cy, names, head));
        Over(page, EnbFoundPlayersWindow.ByKind, "RC_opt01", "R/C", new(kindX, cy, kinds, head));
        Over(page, EnbFoundPlayersWindow.ByLevel, "LEVEL_opt01", "Level", new(levelX, cy, levels, head));
        cy += head;
        var list = new EnbUiRect(cx, cy, room, visible * height);
        Frame(EnbOwnFrameKind.Info, list, ListPart);
        if (count == 0) Text("No players found yet.", new(nameX, cy, room - 16 * u, height), Quiet, text);
        string tip = EnbOwnWords.Tip("UI_FIND_LEAVE", "CLICK_TARGET");
        for (int n = 0; n < visible && _first + n < count; n++)
        {
            int entry = _first + n;
            var player = page.PlayerAt(entry);
            var row = new EnbUiRect(cx, Snap(cy + n * height), room, height);
            Place(Person, entry, row, tip);
            Band(Person, entry, row, n % 2 == 1, false, true);
            Text(Cut(Encoding.Latin1.GetString(EnbGadget.TextOf(player->Name00)), names, text), new(nameX, row.Y, names, row.Height), Plain, text);
            Text(Cut(Encoding.Latin1.GetString(EnbGadget.TextOf(player->Kind04)), kinds, text), new(kindX, row.Y, kinds, row.Height), Second, text);
            Text(player->Level08.ToString(CultureInfo.InvariantCulture), new(levelX, row.Y, levels, row.Height), Second, text);
        }
        ScrollBar(0, list, count, visible, _first);
    }

    private void Over(EnbFoundPlayersWindow page, int id, string label, string other, EnbUiRect bounds)
    {
        string words = EnbOwnWords.Label(File, label, other);
        Heading(Column, id, words, bounds, page.SortedBy == id, "Sort by " + words.ToLowerInvariant());
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (part == Column) page.OnAction(index);
        else if (part == Person) page.Choose(index);
    }

    protected override void Wheel(int part, int index, int by) => _first -= by;
    protected override void Scroll(int bar, int first) => _first = first;
}
