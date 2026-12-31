using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>One of the player's characters in the panel: how the launch of his client stands ("Online", "Offline", "Starting", "Waiting", "Failed"), what went wrong with it, and where he is.</summary>
internal sealed record EnbOwnCharacterRow(string Name, string State, string Error = "", string Details = "", bool CanStart = false, bool CanInvite = false);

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

    /// <summary>The names of the saved groups of this server, as last looked for.</summary>
    IReadOnlyList<string> Groups { get; }
    /// <summary>Which of them this client plays with, from 1 on; 0: none.</summary>
    int Chosen { get; }
    void Choose(int group);
    void LookForGroups();
    /// <summary>The player has just chosen something of the panel here: from now on this client shows it.</summary>
    void Claim();
}

/// <summary>Not in the original client: "My characters", the panel with the player's clients in both looks: each by the colour of how he stands, where he is in the tooltip. In the client's own look it has buttons that invite and folds with an arrow, and "Launch" is on the
/// right button; in the Modern UI all of it is on the right button, and its title moves it.</summary>
internal sealed class EnbOwnMyCharacters(EnbOwnDesk desk, IEnbOwnCharacters own, Func<bool> isModern) : EnbOwnRetailWindow(desk), IDisposable
{
    internal const int Panel = 1, Row = 2, InviteOne = 3, InviteAll = 4, Fold = 5, Launch = 6, Elsewhere = 7;
    private static readonly EnbRgb s_white = new(1, 1, 1);

    private readonly List<EnbOwnRetailText> _words = [];
    private readonly EnbOwnRetailText _ruler = new("FONT_SMALL");
    private (int Version, bool Modern, bool Edited) _state = (-1, false, false);
    private int _word, _menu = -1;
    private EnbUiPoint _menuAt;

    public override string Name => "Characters";
    protected internal override int Layer => OnTheScreen;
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
        var now = (own.Version, isModern(), Desk.IsEdited);
        if (now == _state) return false;
        if (now.Item2 != _state.Modern || _menu >= own.Rows.Count) _menu = -1;
        _state = now;
        return true;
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

    protected override void Build()
    {
        Group = EnbUiGroup.Multibox;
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

        if (_menu >= 0 && !_state.Edited) BuildMenu(line, Pad);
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
    private void BuildMenu(double line, double pad)
    {
        double width = Width("Launch") + pad * 4;
        var box = new EnbUiRect(Snap(Math.Clamp(_menuAt.X, 0, Math.Max(0, Desk.Size.Width - width))), Snap(Math.Clamp(_menuAt.Y, 0, Math.Max(0, Desk.Size.Height - line - pad * 2))), width, line + pad * 2);
        Place(Elsewhere, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, box, Elsewhere);
        var action = new EnbUiRect(box.X + pad, box.Y + pad, width - pad * 2, line);
        bool can = own.Rows[_menu].CanStart;
        Frame(EnbOwnFrameKind.Option, action, Launch, shines: can && Hover.Part == Launch);
        Write("Launch", action, can ? new(1, 1, 0) : new(.4f, .4f, .4f));
    }

    // ---- the Modern UI

    private void BuildModern()
    {
        var rows = Shown();
        // Its sizes go by the height of the screen, from 760 on.
        double z = Math.Max(1, Desk.Size.Height / 760), pad = Math.Round(6 * z), row = Math.Round(19 * z), title = Math.Round(22 * z), name = 13 * z, head = 13.5 * z, width = Measure(own.Title, head);
        foreach (var its in rows) width = Math.Max(width, Measure(its.Name, name));
        width = Math.Ceiling(Math.Max(120 * z, width + pad * 2 + 6 * z));
        PlaceAt(width, pad + title + (IsLow ? 0 : rows.Count * row) + pad - (IsLow ? 0 : 2 * z), EnbModernMeasures.GutterDesign * Desk.Size.Width / 640, Math.Round(Desk.Size.Height * .26));
        Frame(EnbOwnFrameKind.Window, Bounds, Panel);
        Text(own.Title, new(Bounds.X + pad + 2 * z, Bounds.Y + pad, width - pad * 2 - 2 * z, title), new(1, .85f, .3f), head);
        Place(Body, 0, new(Bounds.X, Bounds.Y, width, pad + title));
        for (int i = 0; i < rows.Count && !IsLow; i++)
        {
            var area = new EnbUiRect(Bounds.X + 3 * z, Bounds.Y + pad + title + i * row, width - 6 * z, row);
            if (Hover == (Row, i)) Picture(EnbModernIcons.Fill(new(.6f, .75f, 1), 30), area);
            EnbRgb colour = rows[i].State switch { "Online" => new(.5f, 1, .5f), "Offline" or "Failed" => new(1, .45f, .42f), "Starting" => new(1, .9f, .4f), _ => new(.72f, .75f, .82f) };
            Text(rows[i].Name, new(area.X + pad - z, area.Y, area.Width - pad * 2, area.Height), colour, name);
            Place(Row, i, area, Tells(rows[i]));
        }
    }

    private IReadOnlyList<EnbModernMenuItem> Choices(int row)
    {
        if (row >= 0)
        {
            var its = own.Rows[row];
            return [new("Launch", () => At(its, own.Start), Enabled: its.CanStart), new("Invite to group", () => At(its, own.Invite), Enabled: its.CanInvite)];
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
        if (_menu >= 0)
        {
            int row = _menu;
            _menu = -1;
            if (part == Launch && !right && row < own.Rows.Count && own.Rows[row].CanStart) own.Start(row);
            return;
        }

        if (index >= own.Rows.Count && part is Row or InviteOne) return;
        if (right && _state.Modern) Desk.Menu.Show(Name, part == Row ? own.Rows[index].Name : own.Title, Choices(part == Row ? index : -1), PressPoint);
        else if (right)
        {
            if (part == Row) (_menu, _menuAt) = (index, PressPoint);
        }
        else if (part == Fold) Turn();
        else if (part == InviteOne && own.Rows[index].CanInvite) own.Invite(index);
        else if (part == InviteAll) own.Invite(-1);
    }

    protected override void Closed() => _menu = -1;

    public void Dispose()
    {
        foreach (var word in _words) word.Dispose();
        _words.Clear();
        _ruler.Dispose();
    }
}
