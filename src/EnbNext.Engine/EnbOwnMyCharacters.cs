using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>One of the player's characters in the panel: how the launch of his client stands ("Online", "Offline", "Starting", "Waiting", "Failed"), what went wrong with it, and where he is.</summary>
internal sealed record EnbOwnCharacterRow(string Name, string State, string Error = "", string Details = "", bool CanStart = false, bool CanInvite = false, bool CanQuit = false);

/// <summary>The characters the player has in the game with his clients, and his saved groups; the host knows them.</summary>
internal interface IEnbOwnCharacters
{
    /// <summary>The panel is this client's to show now: of several clients one has it, and the player wants it.</summary>
    bool IsShown { get; }
    /// <summary>The name of the group, or what stands there without one.</summary>
    string Title { get; }
    IReadOnlyList<EnbOwnCharacterRow> Rows { get; }
    /// <summary>Another number with each change of the three.</summary>
    int Version { get; }
    /// <summary>The client of that row is started.</summary>
    void Start(int row);
    /// <summary>He is asked into the group; -1: all who can be.</summary>
    void Invite(int row);
    /// <summary>The client of that row leaves the game by its own way out.</summary>
    void Quit(int row);

    /// <summary>The names of the saved groups of this server, as last looked for.</summary>
    IReadOnlyList<string> Groups { get; }
    /// <summary>Which of them this client plays with, from 1 on; 0: none.</summary>
    int Chosen { get; }
    void Choose(int group);
    void LookForGroups();
    /// <summary>The player has just chosen something of the panel here: from now on this client shows it.</summary>
    void Claim();
}

/// <summary>Not in the original client: "My characters", the panel with the player's clients in both looks: each by the colour of how he stands, where he is in the tooltip. In the client's own look it has buttons that invite and folds with an arrow, and "Launch" and "Quit" are on the
/// right button; in the Modern UI all of it is on the right button, and its title moves it.</summary>
internal sealed class EnbOwnMyCharacters(EnbOwnDesk desk, IEnbOwnCharacters own, Func<bool> isModern) : EnbOwnRetailWindow(desk), IDisposable
{
    internal const int Panel = 1, Row = 2, InviteOne = 3, InviteAll = 4, Fold = 5, Launch = 6, Elsewhere = 7, Leave = 8;
    private static readonly EnbRgb s_white = new(1, 1, 1);

    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private (int Version, bool Modern, bool Edited, double Meter, EnbUiRect? Chat, EnbUiRect? Frame) _state = (-1, false, false, 0, null, null);
    private int _word;
    private string? _menu; // whom it is about: the rows may change while it is open
    private EnbUiPoint _menuAt;

    public override string Name => "Characters";
    protected override bool HasSettings => _state.Modern;
    protected override bool IsGround(int part) => part == Panel;
    protected internal override int Layer => OnTheScreen;
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.Multibox;
    protected override bool ClosesWithEscape => false;

    /// <summary>Only the title is seen.</summary>
    internal bool IsFolded { get; private set; }

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        bool shown = own.IsShown || Desk.Samples(EnbUiGroup.Multibox);
        if (shown == IsOpen) return;
        if (shown) Open();
        else Close();
    }

    protected override bool HasChanged()
    {
        bool modern = isModern();
        var others = modern ? Desk.OthersNow : default;
        var now = (own.Version, modern, Desk.IsEdited, modern ? Desk.MeterRoom : 0, others.Chat, others.Player);
        if (now == _state) return false;
        if (modern != _state.Modern || Meant is null) _menu = null;
        _state = now;
        return true;
    }

    private EnbOwnCharacterRow? Meant
    {
        get
        {
            if (_menu is not null)
                foreach (var its in own.Rows) if (its.Name == _menu) return its;
            return null;
        }
    }

    private static string Tells(EnbOwnCharacterRow its)
        => its.Name + ": " + its.State + (its.State != "Offline" && its.Error.Length > 0 ? "\n" + its.Error : "") + (its.Details.Length > 0 ? "\n" + its.Details : "");

    // Edit mode shows six, unfolded.
    private IReadOnlyList<EnbOwnCharacterRow> Shown()
    {
        if (!_state.Edited || own.Rows.Count >= 6) return own.Rows;
        List<EnbOwnCharacterRow> rows = [.. own.Rows];
        while (rows.Count < 6) rows.Add(new("Group member " + (rows.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "Online"));
        return rows;
    }

    private bool IsLow => IsFolded && !_state.Edited;

    // Unfolded, and with room for six: its title stays where it is when it is folded and when a row comes.
    private double _whole;
    protected override EnbUiRect WholeOf(EnbUiGroup part) => _state.Modern ? Bounds with { Height = _whole } : base.WholeOf(part);

    protected override void Build()
    {
        if (_state.Modern) BuildModern();
        else BuildClassic();
    }

    // ---- the client's own look

    private double Width(string text) => _ruler.Set(text) ? Units(_ruler.Width) : 0;

    private void Write(string text, EnbUiRect line, EnbRgb colour)
    {
        if (text.Length == 0) return;
        if (_word == _words.Count) _words.Add(new("FONT_SMALL"));
        var word = _words[_word++];
        if (word.Set(text)) PutText(word, line.X, line.Center.Y - Units(word.Height) / 2, colour, Math.Min(1, line.Width / Math.Max(1, Units(word.Width))));
    }

    private static EnbRgb ColourOf(string state) => state switch { "Online" => new(0, 1, 0), "Offline" or "Failed" => new(1, .2f, .2f), "Starting" => new(1, 1, 0), _ => new(.7f, .7f, .7f) };

    private void BuildClassic()
    {
        _word = 0;
        Bounds = default;
        if (!_ruler.Set("H")) return;
        var rows = Shown();
        const double Pad = 6;
        double line = Units(_ruler.Height) + 4, icon = line - 6, width = Width(own.Title) + icon + Pad * 4;
        foreach (var its in rows) width = Math.Max(width, Width(its.Name) + Pad * 2);
        width = Math.Min(Desk.Size.Width, Math.Max(line * 3, width + icon + Pad));
        double height = line + Pad * 2 + (IsLow ? 0 : rows.Count * line);
        double x = Math.Clamp(EnbGutterMeasures.EdgeClearance * Desk.Size.Width / 640, 0, Math.Max(0, Desk.Size.Width - width)), y = Math.Clamp(Desk.Size.Height * .26, 0, Math.Max(0, Desk.Size.Height - height));
        Bounds = new(Snap(x), Snap(y), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Panel);
        Write(own.Title, new(Bounds.X + Pad, Bounds.Y + Pad, width - icon * 2 - Pad * 4, line), s_white);
        var fold = new EnbUiRect(Bounds.Right - Pad - icon, Bounds.Y + Pad + 3, icon, icon);
        if (Desk.Models[IsLow ? "slider_dn" : "slider_up", IsLow ? "CLICK_DOWN" : "CLICK_UP"] is { } arrow) Model(arrow, fold).Lit = Hover.Part == Fold;
        Place(Fold, 0, fold);
        bool any = false;
        foreach (var its in rows) any |= its.CanInvite;
        Invites(InviteAll, 0, new(fold.X - icon - Pad, fold.Y, icon, icon), any, "Invite all");
        for (int i = 0; i < rows.Count && !IsLow; i++)
        {
            double top = Bounds.Y + Pad + line * (i + 1);
            var area = new EnbUiRect(Bounds.X + Pad, top, width - Pad * 3 - icon, line);
            if (Hover == (Row, i)) Frame(EnbOwnFrameKind.Option, area, shines: true);
            Place(Row, i, area, Tells(rows[i]));
            Write(rows[i].Name, area, ColourOf(rows[i].State));
            Invites(InviteOne, i, new(Bounds.Right - Pad - icon, top + 3, icon, icon), rows[i].CanInvite, "Invite " + rows[i].Name);
        }

        if (Meant is { } meant && !_state.Edited) BuildMenu(meant, line, Pad);
    }

    private void Invites(int part, int index, EnbUiRect area, bool can, string says)
    {
        if (Desk.Models["vb_group"] is not { } art) return;
        var button = Model(art, area, Desk.Models["vb_group", "MESH01"]?.Design);
        button.Lit = can && Hover == (part, index);
        if (!can) button.Colour = new(.33f);
        Place(part, index, area, says);
    }

    // With it open a click anywhere is its own.
    private void BuildMenu(EnbOwnCharacterRow meant, double line, double pad)
    {
        double width = Math.Max(Width("Launch"), Width("Quit")) + pad * 4, height = line * 2 + pad * 3;
        var box = new EnbUiRect(Snap(Math.Clamp(_menuAt.X, 0, Math.Max(0, Desk.Size.Width - width))), Snap(Math.Clamp(_menuAt.Y, 0, Math.Max(0, Desk.Size.Height - height))), width, height);
        Place(Elsewhere, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, box, Elsewhere);
        Entry(Launch, "Launch", box.Y + pad, meant.CanStart);
        Entry(Leave, "Quit", box.Y + pad * 2 + line, meant.CanQuit);

        void Entry(int part, string says, double top, bool can)
        {
            var action = new EnbUiRect(box.X + pad, top, width - pad * 2, line);
            Frame(EnbOwnFrameKind.Option, action, part, shines: can && Hover.Part == part);
            Write(says, action, can ? new(1, 1, 0) : new(.4f, .4f, .4f));
        }
    }

    // ---- the Modern UI

    private void BuildModern()
    {
        var rows = Shown();
        // Its sizes go by the height of the screen, from 760 on.
        double z = Desk.Zoom, pad = Math.Round(6 * z), row = Math.Round(19 * z), title = Math.Round(22 * z), name = 13 * z, head = 13.5 * z, width = Measure(own.Title, head) + title; // the gear stands beside the title
        foreach (var its in rows) width = Math.Max(width, Measure(its.Name, name));
        width = Math.Ceiling(Math.Max(120 * z, width + pad * 2 + 6 * z));
        _whole = pad + title + Math.Max(6, rows.Count) * row + pad - 2 * z;
        var first = FirstPlace(width, pad * 2 + title + 6 * row, z);
        PlaceAt(width, pad + title + (IsLow ? 0 : rows.Count * row) + pad - (IsLow ? 0 : 2 * z), first.X, first.Y);
        Frame(EnbOwnFrameKind.Window, Bounds, Panel);
        Text(own.Title, new(Bounds.X + pad + 2 * z, Bounds.Y + pad, width - pad * 2 - 2 * z, title), new(1, .85f, .3f), head);
        Place(Body, 0, new(Bounds.X, Bounds.Y, width, pad + title));
        if (ShowsGear) GearAt(new(Bounds.Right - pad - title + 3 * z, Bounds.Y + pad, title, title));
        for (int i = 0; i < rows.Count && !IsLow; i++)
        {
            var area = new EnbUiRect(Bounds.X + 3 * z, Bounds.Y + pad + title + i * row, width - 6 * z, row);
            if (Hover == (Row, i)) Picture(EnbModernIcons.Fill(new(.6f, .75f, 1), 30), area);
            EnbRgb colour = rows[i].State switch { "Online" => new(.5f, 1, .5f), "Offline" or "Failed" => new(1, .45f, .42f), "Starting" => new(1, .9f, .4f), _ => new(.72f, .75f, .82f) };
            Text(rows[i].Name, new(area.X + pad - z, area.Y, area.Width - pad * 2, area.Height), colour, name);
            Place(Row, i, area, Tells(rows[i]));
        }
    }

    // Over the damage meter and the chat: higher up when these reach so far, and beside the meter, or the chat, when there is no room over it. It counts with six rows, and the meter with its whole height, so nothing moves with who comes or goes.
    private EnbUiPoint FirstPlace(double width, double height, double z)
    {
        double left = EnbModernMeasures.GutterDesign * Desk.Size.Width / 640, top = EnbModernMeasures.GutterDesign * Desk.Size.Height / 480, gap = 6 * z, down = Math.Round(Desk.Size.Height * .26);
        if (Desk.IsAtFirst || Desk.IsPut(EnbUiGroup.Multibox)) return new(left, down);
        double Above(double x, double wide)
        {
            double edge = double.MaxValue;
            if (_state.Chat is { } lines && lines.X < x + wide && lines.Right > x) edge = lines.Y;
            if (_state.Frame is { } frame && frame.X < x + wide && frame.Right > x) edge = Math.Min(edge, frame.Y);
            return edge - gap;
        }

        double under = Above(left, width);
        if (_state.Meter > 0) under = Math.Min(Math.Round(Desk.Size.Height * .26 + 175 * z), Above(left, EnbOwnDamageMeter.WholeWidth * z) - _state.Meter) - gap;
        if (under - height >= top) return new(left, Math.Min(down, under - height));
        if (_state.Meter > 0) left += EnbOwnDamageMeter.WholeWidth * z + gap;
        if (_state.Chat is { } chat && Above(left, width) - height < top) left = Math.Max(left, chat.Right + gap);
        return new(left, Math.Clamp(Above(left, width) - height, top, Math.Max(top, down)));
    }

    private IReadOnlyList<EnbModernMenuItem> Choices(int row)
    {
        if (row >= 0)
        {
            var its = own.Rows[row];
            return [new("Launch", () => At(its, own.Start), Enabled: its.CanStart), new("Invite to group", () => At(its, own.Invite), Enabled: its.CanInvite), new("Quit", () => At(its, own.Quit), Enabled: its.CanQuit)];
        }

        bool any = false;
        foreach (var its in own.Rows) any |= its.CanInvite;
        return [new("Invite all", () => own.Invite(-1), Enabled: any), new(IsFolded ? "Expand" : "Collapse", Turn)];
    }

    // The rows may have changed while the menu was open: he is meant, and not the place he stood at.
    private void At(EnbOwnCharacterRow its, Action<int> does)
    {
        for (int i = 0; i < own.Rows.Count; i++)
            if (own.Rows[i].Name == its.Name)
            {
                does(i);
                return;
            }
    }

    private void Turn()
    {
        IsFolded = !IsFolded;
        Dirty();
    }

    // ---- the mouse

    protected override void Click(int part, int index, bool right)
    {
        Dirty();
        if (_menu is not null)
        {
            var its = Meant;
            _menu = null;
            if (right || its is null) return;
            if (part == Launch && its.CanStart) At(its, own.Start);
            else if (part == Leave && its.CanQuit) At(its, own.Quit);
            return;
        }

        if (index >= own.Rows.Count && part is Row or InviteOne) return;
        if (right && _state.Modern) Desk.Menu.Show(Name, part == Row ? own.Rows[index].Name : own.Title, Choices(part == Row ? index : -1), PressPoint);
        else if (right)
        {
            if (part == Row) (_menu, _menuAt) = (own.Rows[index].Name, PressPoint);
        }
        else if (part == Fold) Turn();
        else if (part == InviteOne && own.Rows[index].CanInvite) own.Invite(index);
        else if (part == InviteAll) own.Invite(-1);
    }

    protected override void Closed() => _menu = null;

    public void Dispose()
    {
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }
}
