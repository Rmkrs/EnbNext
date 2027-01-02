using System.Globalization;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: every item the game knows (<see cref="EnbNextCatalogue"/>) in a window of the Modern UI on the ported client; retail has none. Above, a line to search in, the kinds of the hold's filter and the levels; below, at the left what was
/// found, at the right the card of the one the mouse is on, or of the one that was clicked, and beside the window what of its kind is on the ship. The server hears of none of it.</summary>
internal sealed class EnbOwnCatalogueWindow : EnbOwnPage
{
    /// <summary>Its places: the button of the kinds, what they lie on, one of them; a level; the heads of the names and of the levels; a row by its place in the window; the pane of the card; its page in the wiki.</summary>
    internal const int KindButton = 1, KindList = 2, Kind = 3, Level = 4, ByName = 5, ByLevel = 6, Row = 7, Card = 8, Wiki = 10, Database = 11;

    private const int TheList = 0, TheCard = 1, Levels = 9;

    private static readonly EnbRgb s_dim = new(.65f, .7f, .85f), s_words = new(.92f, .94f, 1);
    private static readonly string[] s_levels = [.. Enumerable.Range(0, Levels + 1).Select(i => i.ToString(CultureInfo.InvariantCulture))];
    private static readonly string[] s_show = [.. s_levels.Select(l => "Show level " + l + " items\n(with no level chosen, every level shows)")], s_hide = [.. s_levels.Select(l => "Hide level " + l + " items\n(with no level chosen, every level shows)")];

    private readonly IEnbInterfaceClient _client;
    private readonly Func<EnbNextCatalogue?> _all;
    private readonly EnbOwnTextBox _search;
    private readonly EnbOwnCards _cards;
    private readonly EnbModernTooltip _layout = new();
    private readonly EnbModernTooltip[] _besides = [new(), new()];
    private readonly List<int> _found = [];
    private readonly List<string> _words = [];
    private (string Search, int Kind, int Levels, bool ByLevel, bool Descends, int Count) _foundFor = ("", -1, 0, false, false, -1);
    private (int Found, int All, string Text) _count = (-1, -1, "");
    private bool _wanted, _kindsOpen, _byLevel, _descends, _wasReady;
    private string? _error;
    private int _kind, _levels, _first, _firstLine, _selected = -1, _shown = -1, _pressed = -1;
    private EnbTooltipCard? _card;
    private int _cardOf = -1;
    private readonly char[] _letters = new char[12];

    public EnbOwnCatalogueWindow(EnbOwnDesk desk, IEnbInterfaceClient client, Func<EnbNextCatalogue?> all) : base(desk)
    {
        (_client, _all, _cards) = (client, all, new(desk));
        _search = MakeLine(40);
        _search.Changed = () => _first = 0;
        _search.OtherKey = key =>
        {
            if (key is not (0xD or 0x1B or 9)) return;
            // Escape clears it, Enter and Tab keep it.
            if (key == 0x1B)
            {
                _search.Editor.Text = "";
                _first = 0;
            }
            Desk.Type(null);
        };
    }

    public override string Name => "Items";
    protected internal override EnbUiGroup AsAWhole => EnbUiGroup.ModernItems;
    protected override EnbUiPoint LeastSize => new(700, 420);

    /// <summary>The page of an item in the wiki; none: there is no button for it.</summary>
    public Action<string>? OpenWiki;
    /// <summary>The page of an item in the database of Net-7; none: there is no button for it.</summary>
    public Action<string>? OpenDatabase;

    internal EnbOwnTextBox Search => _search;
    internal IReadOnlyList<int> Found => _found;
    internal int First => _first;
    internal int ShownIndex => _shown;
    internal EnbTooltipCard? ShownCard => _card;

    protected override bool Stands => _wanted && _client is not EnbSClient { IsLoading: true };
    protected override void CloseTheirs() => _wanted = false;

    /// <summary>Its button: opened (true) or closed.</summary>
    public bool Toggle()
    {
        _wanted = !IsOpen;
        if (_wanted)
        {
            _kindsOpen = false;
            _all()?.Begin();
        }
        Follow();
        Desk.Sound?.Invoke(IsOpen ? "SR_scifielectronic40.wav" : "SR_scifielectronic42.wav");
        return IsOpen;
    }

    /// <summary>In each frame: it does not come back by itself.</summary>
    internal new void Follow()
    {
        if (!Stands) _wanted = false;
        base.Follow();
    }

    internal new void Leave()
    {
        _wanted = false;
        base.Leave();
    }

    protected override void Closed()
    {
        base.Closed();
        _wanted = _kindsOpen = false;
        // It opens clean: nothing searched for, nothing chosen.
        _search.Editor.Text = "";
        (_selected, _first) = (-1, 0);
        _cards.Pictures.Begin();
        (_card, _cardOf) = (null, -1);
    }

    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    protected override bool HasChanged()
    {
        var all = _all();
        bool changed = (all?.IsReady ?? false) != _wasReady || all?.Error != _error;
        if (changed && all is { IsReady: false }) (_selected, _first) = (-1, 0); // another installation has other items
        (_wasReady, _error) = (all?.IsReady ?? false, all?.Error);
        // The card compares with what is on the ship.
        if (_card is not null && EnbOwnCards.IsNew(_client))
        {
            _cardOf = -1;
            changed = true;
        }
        return changed;
    }

    // ---- what was looked for

    private void Look(EnbNextCatalogue all)
    {
        var wanted = (_search.Text, _kind, _levels, _byLevel, _descends, all.Count);
        if (wanted == _foundFor) return;
        _foundFor = wanted;
        _found.Clear();
        _words.Clear();
        _words.AddRange(_search.Text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        for (int i = 0; i < all.Count; i++)
        {
            if (_kind != 0 && !all.Matches(i, _kind)) continue;
            int level = all.Level(i);
            if (_levels != 0 && (level is < 1 or > Levels || (_levels & 1 << level - 1) == 0)) continue;
            bool says = true;
            foreach (string word in _words) says = says && all.Says(i, word);
            if (says) _found.Add(i);
        }
        // They come in the order of their names, then of their levels.
        if (_byLevel) _found.Sort((a, b) => all.Level(a).CompareTo(all.Level(b)) is var n and not 0 ? n : a.CompareTo(b));
        if (_descends) _found.Reverse();
    }

    // ---- laid out

    protected override void Build()
    {
        double u = Unit, text = Letters, gap = 6 * u, pad = 10 * u, head = Head, height = Math.Round(26 * u);
        var all = _all() is { IsReady: true } ready ? ready : null;
        var size = SizeOr(new(900, 640));
        double width = Math.Round(size.X * u), whole = Math.Round(size.Y * u);
        var bounds = PlaceAt(width, whole, (Desk.Size.Width - width) / 2, (Desk.Size.Height - whole) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad, wide = width - pad * 2;
        Text("Item catalogue", new(x, y, wide - head, head), Title, 16 * u);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;

        var kinds = EnbItemInformation.Filters;
        double kindWidth = 0;
        foreach (string kind in kinds) kindWidth = Math.Max(kindWidth, Measure(kind, text));
        kindWidth = Math.Ceiling(kindWidth + 40 * u);
        double searchWidth = wide - kindWidth - gap;
        SearchBox(_search, new(x, y, searchWidth, head), text, "Search", "Find items by name, type, special or description\n(every word must be found)");
        var kindArea = new EnbUiRect(x + searchWidth + gap, y, kindWidth, head);
        Button(KindButton, 0, kinds[_kind], kindArea, text, "Choose the kind of item to show");
        y += head + gap;

        // None chosen shows every level.
        double chip = Math.Round(28 * u);
        Text("Level", new(x, y, 60 * u, head), s_dim, text);
        for (int level = 1; level <= Levels; level++)
        {
            bool on = (_levels & 1 << level - 1) != 0, hot = Hover == (Level, level);
            var r = new EnbUiRect(Snap(x + 60 * u + (level - 1) * (chip + 4 * u)), y, chip, head);
            Place(Level, level, r, on ? s_hide[level] : s_show[level]);
            if (on || hot) Picture(EnbModernIcons.Pill((int)Math.Round(r.Width * Desk.Scale), (int)Math.Round(r.Height * Desk.Scale), on ? new(.35f, .55f, .95f) : new(.35f, .45f, .7f), (byte)(on ? 200 : 110)), r);
            Text(s_levels[level], r, on || hot ? new(1, 1, .6f) : s_words, text, 1);
        }
        if (all is not null) Look(all);
        else _found.Clear();
        if (all is not null && (_count.Found != _found.Count || _count.All != all.Count)) _count = (_found.Count, all.Count, _found.Count.ToString("#,0", CultureInfo.InvariantCulture) + " of " + all.Count.ToString("#,0", CultureInfo.InvariantCulture) + " items");
        if (all is not null) Text(_count.Text, new(x, y, wide, head), s_dim, Small, 2);
        y += head + gap;

        double cardWidth = Math.Round(360 * u), paneWidth = cardWidth + BarRoom + 4 * u, listWidth = wide - paneWidth - gap, bottom = bounds.Y + whole - pad - 14 * u;
        var pane = new EnbUiRect(x + listWidth + gap, y, paneWidth, bottom - y);
        BuildList(all, new(x, y, listWidth, 0), bottom, height, text);
        BuildCard(all, pane, cardWidth, text);
        Corner();
        if (_kindsOpen) BuildKinds(kinds, kindArea, text);
    }

    private void BuildList(EnbNextCatalogue? all, EnbUiRect at, double bottom, double height, double text)
    {
        double u = Unit, x = at.X, y = at.Y, wide = at.Width, small = Small, head = Head;
        double levelWidth = Math.Round(54 * u), typeWidth = Math.Round(150 * u), icon = Math.Round(22 * u), nameX = x + 8 * u + icon + 6 * u, nameWidth = wide - BarRoom - (nameX - x) - typeWidth - levelWidth - 8 * u;
        HeadOf(ByName, "Name", new(nameX, y, nameWidth, head), !_byLevel, small, 0, "name");
        HeadOf(ByLevel, "Level", new(x + wide - BarRoom - levelWidth - 4 * u, y, levelWidth, head), _byLevel, small, 2, "level");
        Text("Type", new(nameX + nameWidth, y, typeWidth, head), s_dim, small);
        y += head;
        var list = new EnbUiRect(x, y, wide, Math.Max(height, bottom - y));
        Frame(EnbOwnFrameKind.Info, list);
        Place(ListPart, 0, list);
        int visible = Math.Max(1, (int)(list.Height / height));
        _first = Math.Clamp(_first, 0, Math.Max(0, _found.Count - visible));
        if (all is null) Text(_error ?? "Reading the item catalogue...", new(x + 8 * u, y, wide - 16 * u, height), _error is null ? s_dim : new(1, .45f, .45f), text);
        else if (_found.Count == 0) Text("No items found.", new(x + 8 * u, y, wide - 16 * u, height), s_dim, text);
        for (int n = 0; all is not null && n < visible && _first + n < _found.Count; n++)
        {
            int index = _found[_first + n];
            var row = new EnbUiRect(x, Snap(y + n * height), wide - BarRoom, height);
            bool chosen = index == _selected;
            // No tooltip: the card at the right shows it.
            Place(Row, n, row);
            if (chosen) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 46), new(row.X + 2 * u, row.Y, row.Width - 4 * u, row.Height));
            Light(Row, n, row);
            if (all.Item(index)?.GetIconTexture() is { } picture)
            {
                Icon(picture, new(Snap(row.X + 8 * u), Snap(row.Center.Y - icon / 2), icon, icon));
                picture.ReleaseRef();
            }
            Fitted(all.Name(index), new(nameX, row.Y, nameWidth, row.Height), nameWidth - 4 * u, chosen ? new(1, 1, .6f) : s_words, text);
            Fitted(all.Type(index), new(nameX + nameWidth, row.Y, typeWidth, row.Height), typeWidth - 4 * u, s_dim, small);
            if (all.Level(index) is > 0 and var level && level.TryFormat(_letters, out int length, default, CultureInfo.InvariantCulture)) Text(_letters.AsSpan(0, length), new(row.Right - levelWidth - 4 * u, row.Y, levelWidth, row.Height), s_words, text, 2);
        }
        ScrollBar(TheList, list, _found.Count, visible, _first);
    }

    // What does not fit ends with dots, without a string of its own.
    private void Fitted(string words, EnbUiRect area, double room, EnbRgb colour, double size)
    {
        if (Desk.Font is { } font) Text(Upcoming().TextStorage.Fit(font, words, (float)(size * Desk.Scale), room * Desk.Scale, "…"), area, colour, size);
    }

    private void HeadOf(int part, string label, EnbUiRect area, bool active, double size, int align, string by)
    {
        Place(part, 0, area, !active ? "Sort by " + by : "Sorted by " + by + (_descends ? "\nSorted the other way round. Click to sort it back." : "\nClick again to sort the other way round."));
        Text(label, area, Hover.Part == part ? Hot : active ? new(.9f, .93f, 1) : s_dim, size, align);
    }

    private void BuildCard(EnbNextCatalogue? all, EnbUiRect pane, double cardWidth, double text)
    {
        double u = Unit, gap = 6 * u;
        // The one the mouse is on, else the one that was clicked.
        int shown = Hover.Part == Row && _first + Hover.Index < _found.Count ? _found[_first + Hover.Index] : _selected;
        if (shown != _shown) (_shown, _firstLine) = (shown, 0);
        if (all is not null && OpenDatabase is not null && _selected >= 0 && _selected < all.Count && all.Name(_selected).Trim() is { Length: > 0 } entry)
        {
            double high = Math.Round(24 * u);
            Button(Database, 0, "Look up in database", new(pane.X, pane.Bottom - high, cardWidth, high), text, "Open the Net-7 Database page of " + entry + ".");
            pane = pane with { Height = pane.Height - high - gap };
        }
        if (all is not null && OpenWiki is not null && _selected >= 0 && _selected < all.Count && all.Name(_selected).Trim() is { Length: > 0 } name)
        {
            double high = Math.Round(24 * u);
            Button(Wiki, 0, "Look up on wiki", new(pane.X, pane.Bottom - high, cardWidth, high), text, "Open the Net-7 Wiki page of " + name + ".");
            pane = pane with { Height = pane.Height - high - gap };
        }
        Place(Card, 0, pane);
        if (all is not null && shown >= 0 && shown < all.Count && all.Item(shown) is { } item)
        {
            if (_cardOf != shown) (_card, _cardOf) = (_cards.Item(item, all.Nothing, EnbInventoryPeek.NoSlot, null, client: _client), shown);
        }
        else (_card, _cardOf) = (null, -1);
        (_layout.Factor, _layout.Share) = (Desk.Factor, Share);
        foreach (var other in _besides) (other.Factor, other.Share) = (Desk.Factor, Share);
        if (_card is null || _layout.CardLayout(_card, Desk.Size, Desk.Scale) is not { } card)
        {
            Frame(EnbOwnFrameKind.Info, pane);
            if (all is not null) Text("Hover or click any item.", new(pane.X + 12 * u, pane.Y + 12 * u, pane.Width - 24 * u, Head), s_dim, text);
            return;
        }

        double line = Math.Round(18 * u);
        int more = (int)Math.Ceiling(Math.Max(0, card.Height - pane.Height) / line);
        _firstLine = Math.Clamp(_firstLine, 0, more);
        Lay(card, pane.X, Snap(pane.Y - _firstLine * line), new EnbUiRect(pane.X, pane.Y, cardWidth, pane.Height));

        // What of its kind is on the ship stands beside the window.
        double side = Math.Round(6 * u), beside = 0;
        int count = Math.Min(_besides.Length, _card.Compare.Length);
        for (int i = 0; i < count; i++) if (_besides[i].CardLayout(_card.Compare[i], Desk.Size, Desk.Scale) is { } other) beside += other.Width + side;
        double x = Bounds.Right + beside <= Desk.Size.Width ? Bounds.Right + side : Math.Max(0, Bounds.X - beside);
        for (int i = 0; i < count; i++)
        {
            if (_besides[i].CardLayout(_card.Compare[i], Desk.Size, Desk.Scale) is not { } other) continue;
            Lay(other, Snap(x), Snap(Math.Clamp(pane.Y, 0, Math.Max(0, Desk.Size.Height - other.Height))), null);
            x += other.Width + side;
        }
        if (more > 0) ScrollBar(TheCard, new(pane.X, pane.Y, cardWidth + BarRoom, pane.Height), more + 1, 1, _firstLine);
    }

    // A card with its corner there, cut at the edge of that.
    private void Lay((IReadOnlyList<EnbInterfaceTextElement> Lines, EnbTextureImage? Background, double Width, double Height) card, double x, double y, EnbUiRect? clip)
    {
        if (card.Background is { } panel) Next().Show(panel, new(x, y, card.Width, card.Height), clip: clip);
        for (int i = 0; i < card.Lines.Count; i++)
        {
            var line = card.Lines[i];
            var bounds = line.Bounds with { X = line.Bounds.X + x, Y = line.Bounds.Y + y };
            // The icon of an item is a texture of the client.
            if (_cards.Pictures.Of(line) is { Texture: { } texture }) Icon(texture, bounds, null, line.Opacity, line.Brightness, clip);
            else Next().Show(line.Texture, bounds, line.Fill, line.Opacity, clip, line.Brightness);
        }
    }

    private void BuildKinds(System.Collections.Immutable.ImmutableArray<string> kinds, EnbUiRect button, double text)
    {
        double u = Unit, height = 22 * u;
        var ground = new EnbUiRect(button.X, button.Bottom + 2 * u, button.Width, kinds.Length * height + 4 * u);
        Frame(EnbOwnFrameKind.Window, ground, KindList);
        // The light under all the words, for these are a little higher than their rows.
        if (Hover.Part == Kind) Frame(EnbOwnFrameKind.Option, RowOf(Hover.Index));
        EnbUiRect RowOf(int i) => new(ground.X + 2 * u, ground.Y + 2 * u + i * height, ground.Width - 4 * u, height);
        for (int i = 0; i < kinds.Length; i++)
        {
            var row = RowOf(i);
            Place(Kind, i, row);
            bool hot = Hover == (Kind, i);
            Text(kinds[i], new(row.X + 10 * u, row.Y, row.Width - 12 * u, row.Height), hot || i == _kind ? new(1, 1, .3f) : new(1, 1, 1), text);
        }
    }

    // ---- the mouse

    protected override void Down(int part, int index, bool right)
    {
        _pressed = part == Row && _first + index < _found.Count ? _found[_first + index] : -1;
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        if (part is not (KindButton or Kind)) _kindsOpen = false;
        switch (part)
        {
            case KindButton:
                _kindsOpen = !_kindsOpen;
                break;
            case Kind:
                (_kind, _kindsOpen, _first) = (index, false, 0);
                break;
            case Level:
                _levels ^= 1 << index - 1;
                _first = 0;
                break;
            case ByName or ByLevel:
                (_byLevel, _descends, _first) = (part == ByLevel, _byLevel == (part == ByLevel) && !_descends, 0);
                break;
            case Row:
                // Another one lies there by now.
                if (_first + index >= _found.Count || _found[_first + index] != _pressed) return;
                (_selected, _firstLine) = (_pressed, 0);
                Desk.Sound?.Invoke("fontclick.wav");
                return;
            case Wiki:
                if (_all() is { IsReady: true } all && _selected >= 0 && _selected < all.Count) OpenWiki?.Invoke(all.Name(_selected).Trim());
                return;
            case Database:
                if (_all() is { IsReady: true } known && _selected >= 0 && _selected < known.Count) OpenDatabase?.Invoke(known.Name(_selected));
                return;
            default: return;
        }
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part is Card || part is ScrollTrack or ScrollThumb && index == TheCard) _firstLine = Math.Max(0, _firstLine - 3 * by);
        else if (part is not (Nothing or KindButton or KindList or Kind)) _first = Math.Max(0, _first - 3 * by);
    }

    protected override void Scroll(int bar, int first)
    {
        if (bar == TheList) _first = first;
        else _firstLine = first;
    }
}
