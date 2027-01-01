using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the maps of the Modern UI on the ported client. The chat asks in each frame.</summary>
internal sealed class EnbOwnMaps
{
    private readonly EnbSClient _client;
    private readonly EnbOwnDesk _desk;
    internal readonly EnbOwnSectorMap Sector;
    internal readonly EnbOwnGalaxyMap Galaxy;
    internal readonly EnbOwnStationMap Station;

    public EnbOwnMaps(EnbOwnDesk desk, EnbSClient client)
    {
        (_client, _desk) = (client, desk);
        Sector = new(desk, this) { OpenGalaxy = ShowGalaxy };
        Galaxy = new(desk, this);
        Station = new(desk, client);
    }

    /// <summary>Next's option "Route planner" (off at first): without it no map speaks of a route.</summary>
    public bool PlansRoutes;

    /// <summary>The wiki opens with the page of a sector; none: there are no buttons for it.</summary>
    public Action<string>? OpenWiki;

    internal EnbSClient Client => _client;
    internal EnbPlayerWindows? Windows => _client.Player1284 as EnbPlayerWindows;

    /// <summary>The planned route and the galaxy it is planned in, which who flies along has (<see cref="EnbNextPlay"/>).</summary>
    internal EnbNextRoutes? Routes => (_client.OwnPilot as EnbNextAutopilot)?.Routes;

    public void Follow()
    {
        if (Windows is { } all) all.OwnMaps = this;
        if (!PlansRoutes && Routes is { Destination: not null } routes) routes.Choose(null);
        // Another sector, a station or a login: the maps are closed.
        if ((_client.IsLoading || _client.IsInAvatarPresentation) && Windows is { StarMapA8.Open7C: true } windows) windows.Close(EnbPlayerWindows.Map, true);
        if (_client.IsLoading) Galaxy.Close();
        Sector.Follow();
        Galaxy.Follow();
        Station.Follow();
    }

    public void Leave()
    {
        if (Windows is { } all) all.OwnMaps = null;
        Galaxy.Leave();
        Sector.Leave();
        Station.Leave();
    }

    /// <summary>The galaxy map: opened (true) or closed. Null: nothing was done, for the bridge turns.</summary>
    internal bool? ToggleGalaxy()
    {
        var bridge = _client.IsInAvatarPresentation ? null : _client.Bridge128C;
        if (bridge is not null && bridge.CameraIndex1C != bridge.CameraIndex18) return null;
        if (Galaxy.IsOpen)
        {
            Galaxy.Close();
            return false;
        }
        Galaxy.Want(true);
        ((IEnbInterfaceClient)_client).SendUiTrigger(0x13);
        bridge?.TurnTo(3);
        return true;
    }

    // The button in the panel of the sector map: it opens, or comes to the front.
    private void ShowGalaxy()
    {
        if (Galaxy.IsOpen) Galaxy.Open();
        else if (ToggleGalaxy() == true) _desk.Sound?.Invoke("SR_scifielectronic40.wav");
    }

    /// <summary>The galaxy map was closed: the bridge turns home when the sector map is not open either.</summary>
    internal void GalaxyClosed()
    {
        ((IEnbInterfaceClient)_client).SendUiTrigger(0x14);
        if (!_client.IsInAvatarPresentation && Windows is not { StarMapA8.Open7C: true }) _client.Bridge128C?.TurnTo(0);
    }

    /// <summary>The player's keys for a larger (1) and a smaller map (-1); 0: another key. The client's own window has them only while it is open.</summary>
    internal int ZoomOf(in EnbInputEvent e)
    {
        if (EnbChatGadget.Keys?.GetClientKeys(_client) is not { } keys) return 0;
        var mine = new EnbWindowKeys();
        keys.AddKeys(mine, "Zoom Map In"u8, 1);
        keys.AddKeys(mine, "Zoom Map Out"u8, 2);
        int found = mine.FindId(in e);
        mine.Destroy();
        return found switch { 1 => 1, 2 => -1, _ => 0 };
    }
}

/// <summary>Not in the original client: what both maps have: the map at the left and beside it a panel with the title, a line to find something by its name, what is shown, and the route.</summary>
internal abstract class EnbOwnMap(EnbOwnDesk desk, EnbOwnMaps maps) : EnbOwnPage(desk)
{
    /// <summary>Its places: the map; the cross; what was found, by its row; the wiki, by the sector; the slider of the background; the route away; the corner.</summary>
    internal const int Map = 1, Exit = 2, Match = 3, Wiki = 4, Background = 5, ClearRoute = 6, Sizing = 7;

    /// <summary>How solid the background is at the start.</summary>
    internal const double AtFirst = .59;

    private const int MostMatches = 6;

    protected readonly record struct Found(uint Id, bool System, string Name);

    protected readonly EnbOwnMaps Maps = maps;
    protected EnbOwnTextBox Find => field ??= MakeFind();
    protected readonly List<Found> Matches = [];
    private readonly List<Found> _known = [];
    private readonly List<string> _lines = [];
    private readonly char[] _letters = new char[96];
    // So long after the last turn of the wheel the background is kept, in milliseconds.
    private const uint StillFor = 500;

    private double _solid = AtFirst;
    private bool _isUnkept;
    private uint _solidSince;
    private EnbUiRect _track;
    private bool _findOpen, _wasTyping, _right, _held, _drags, _isNew, _isLate, _sizes, _sizing;
    private uint _pulseAt;
    private int _zooms;
    private ushort _zoomKey;
    private uint _zoomedAt;
    private ulong _searched;
    private EnbUiPoint _sizeFrom;

    // The next line of the panel, and where the lines of the help begin.
    private double _y, _helpTop, _left, _wide;

    protected EnbSClient Client => Maps.Client;

    /// <summary>The map itself on the screen, on whole pixels.</summary>
    internal EnbUiRect Content { get; private set; }

    /// <summary>How solid the background of the map is: 0, only the game is seen behind it, to 1, the frame of the Modern UI.</summary>
    public double Solid => _solid;

    /// <summary>A choice of the legend is another one: to be kept.</summary>
    public Action? ChoiceChanged;

    protected void RestoreGround(double solid) => _solid = Math.Clamp(solid, 0, 1);

    internal EnbOwnTextBox Search => Find;
    internal IEnumerable<string> FoundNames => Matches.Select(m => m.Name);

    // ---- what a map says of itself

    protected abstract string Caption { get; }
    protected abstract string SearchFor { get; }

    /// <summary>The second window stands beside the first one.</summary>
    protected virtual double Aside => 0;

    /// <summary>Everything that has a name on it.</summary>
    protected abstract void CollectNames(List<Found> names);

    /// <summary>Another number as soon as one of them is another.</summary>
    protected abstract ulong NamesNow();

    /// <summary>It is shown: the map moves when it is out of sight.</summary>
    protected abstract bool GoTo(Found match);
    protected abstract EnbUiPoint? PlaceOfFound();
    protected abstract void PlaceMap(in EnbPipPlace place);

    /// <summary>The map in its picture, over its ground.</summary>
    protected abstract void BuildMap(EnbUiRect content);
    protected abstract void BuildChoices(EnbNextRoutes? routes);

    /// <summary>Under the matches: what can be done with what was found.</summary>
    protected virtual void BuildFound(EnbNextRoutes? routes) { }
    protected abstract string[] Help { get; }

    /// <summary>Under the title: where the player is.</summary>
    protected virtual string? Place(EnbNextRoutes? routes) => null;

    protected abstract void ShowMouse(bool isInside, EnbUiPoint at);
    protected abstract void Press(bool left);
    protected abstract void Drag(bool left, bool turns);
    protected abstract void LetGo(bool left);
    protected abstract void ForgetMouse();
    protected abstract void Zoom(float way);

    // ---- the names

    /// <summary>A name as it is shown: the server's apostrophe is a plain one here.</summary>
    protected static string NameOf(string name) => name.Replace("\u00e2\u0080\u0099", "'", StringComparison.Ordinal).Replace("\u2019", "'", StringComparison.Ordinal);

    protected static string SectorName(EnbNextRoutes? routes, uint sector) => routes?.Galaxy?.Find(sector) is { Name.Length: > 0 } found ? NameOf(found.Name) : "Unknown sector";

    private string? WikiName(EnbNextRoutes? routes, uint sector) => Maps.OpenWiki is not null && routes?.Galaxy?.Find(sector) is { Name.Length: > 0 } found ? NameOf(found.Name) : null;

    private EnbOwnTextBox MakeFind()
    {
        var line = MakeLine(40);
        line.Changed = () =>
        {
            _findOpen = true;
            if (line.Text.AsSpan().Trim().Length == 0) ForgetFound();
        };
        line.OtherKey = key =>
        {
            if (key is not (0xD or 0x1B or 9)) return;
            if (key == 0xD)
            {
                Look();
                if (Matches.Count > 0) Show(Matches[0]);
            }
            if (key == 0x1B)
            {
                line.Editor.Text = "";
                _findOpen = false;
                ForgetFound();
            }
            Desk.Type(null);
            Dirty();
        };
        return line;
    }

    private bool Searches => _findOpen && Find.Text.AsSpan().Trim().Length > 0;

    // Those that begin with it first, then those that have it in them, each by the alphabet.
    private void Look()
    {
        Matches.Clear();
        string text = Find.Text.Trim();
        if (text.Length == 0) return;
        _known.Clear();
        CollectNames(_known);
        Matches.AddRange(_known.Where(f => f.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Concat(_known.Where(f => !f.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase) && f.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            .DistinctBy(f => (f.Id, f.System)).Take(MostMatches));
    }

    private void Show(Found match)
    {
        _findOpen = false;
        if (Find.IsTyping) Desk.Type(null);
        if (GoTo(match)) _pulseAt = Math.Max(1, Desk.Clock());
        Dirty();
    }

    /// <summary>Nothing is searched for any more: what was found is not marked and nothing is offered for it. A planned route stays.</summary>
    protected virtual void ForgetFound()
    {
        _pulseAt = 0;
        Dirty();
    }

    /// <summary>Well within the map, not at its very edge.</summary>
    protected bool IsInView(EnbUiPoint at)
    {
        double margin = 24 * Unit;
        return at.X >= Content.X + margin && at.X <= Content.Right - margin && at.Y >= Content.Y + margin && at.Y <= Content.Bottom - margin;
    }

    protected static ulong Mix(ulong signature, uint value) => (signature ^ value) * 0x100000001B3;

    // ---- open and shut

    protected override void Closed()
    {
        KeepSolid();
        // It opens clean.
        Find.Editor.Text = "";
        ForgetFound();
        _findOpen = _held = _isNew = _isLate = _sizes = false;
        _zooms = 0;
        ForgetMouse();
        base.Closed();
    }

    // ---- the frame

    // What the panel says; the map draws itself.
    private readonly record struct State(object? Galaxy, uint? Here, uint? To, string Status, object? Route, string Barred, bool Plans, bool Wiki);
    private State _state;

    protected virtual bool HasMore() => false;

    protected override bool HasChanged()
    {
        uint now = Desk.Clock();
        if (_isUnkept && Held.Part != Background && now - _solidSince >= StillFor) KeepSolid();
        var routes = Maps.Routes;
        var state = new State(routes?.Galaxy, routes?.CurrentSector(), routes?.Destination, routes?.Status ?? "", routes?.Route, routes?.Restriction ?? "", Maps.PlansRoutes, Maps.OpenWiki is not null);
        bool changed = state != _state;
        _state = state;
        bool typing = Find.IsTyping;
        if (typing && !_wasTyping) changed = _findOpen = true;
        _wasTyping = typing;
        if (Searches)
        {
            ulong names = NamesNow();
            changed |= names != _searched;
            _searched = names;
        }
        // Three rings run out round what was found.
        if (_pulseAt != 0)
        {
            changed = true;
            if (now - _pulseAt > 2200) _pulseAt = 0;
        }
        StepZoom(now);
        var pointer = Desk.Pointer;
        if (!_held) ShowMouse(Content.Contains(pointer) && Desk.Holder is null && Desk.WindowAt(pointer) == this, pointer);
        changed |= HasMore();
        // By now the client has looked at what lies where the button went down.
        _isNew = false;
        if (_isLate) EndClick();
        return changed;
    }

    // ---- laid out

    private (double Width, double Height) SizeNow
    {
        get
        {
            // A part of the screen, as it is kept.
            var kept = KeptSize;
            var screen = Desk.Size;
            double u = Unit, panel = Math.Round(250 * u), leastWidth = Math.Round(320 * u), leastHeight = Math.Round(430 * u);
            double height = kept is { } a ? a.Y * screen.Height : Math.Round(screen.Height * .48), width = kept is { } b ? b.X * screen.Width : Math.Round(height * 1.3);
            return (Math.Round(Math.Clamp(width, leastWidth, Math.Max(leastWidth, screen.Width - panel - 8 * u))), Math.Round(Math.Clamp(height, leastHeight, Math.Max(leastHeight, screen.Height - 8 * u))));
        }
    }

    protected override void Build()
    {
        double u = Unit, panelWidth = Math.Round(250 * u), pad = Math.Round(10 * u), head = Math.Round(26 * u), inset = Math.Round(3 * u);
        var (width, height) = SizeNow;
        double total = width + panelWidth;
        var bounds = PlaceAt(total, height, (Desk.Size.Width - total) / 2 + Aside * u, (Desk.Size.Height - height) * .4 + Aside * u);
        var map = new EnbUiRect(bounds.X, bounds.Y, width, height);
        var panel = new EnbUiRect(bounds.X + width, bounds.Y, panelWidth, height);
        var content = new EnbUiRect(Snap(bounds.X + inset), Snap(bounds.Y + inset), width - 2 * inset, height - 2 * inset);
        Place(Body, 0, bounds);
        PutMap(content);
        Place(Map, 0, content);
        if (_solid < 1)
        {
            double edge = 1 / Desk.Scale;
            // On its way to solid it takes on the colour of the frame, which then comes without a leap.
            float blue = (float)Math.Max(0, (_solid - AtFirst) / (1 - AtFirst));
            Picture(EnbModernIcons.Fill(new(.01f + .11f * blue, .02f + .14f * blue, .06f + .24f * blue), (byte)(_solid * 255)), map);
            // Its edge is seen however thin the ground is.
            var rim = EnbModernIcons.Fill(new(.45f, .58f, .9f), 200);
            Picture(rim, new(map.X, map.Y, map.Width, edge));
            Picture(rim, new(map.X, map.Bottom - edge, map.Width, edge));
            Picture(rim, new(map.X, map.Y, edge, map.Height));
        }
        else Frame(EnbOwnFrameKind.Info, map);
        Frame(EnbOwnFrameKind.Window, panel);
        BuildMap(content);
        BuildPulse();

        var routes = Maps.Routes;
        (_left, _wide, _y) = (panel.X + pad, panel.Width - pad * 2, panel.Y + pad);
        _helpTop = panel.Bottom - pad - 2 * Math.Round(16 * u);
        var cross = new EnbUiRect(Snap(panel.Right - pad - head + 2 * u), Snap(_y), head - 2 * u, head - 2 * u);
        Say(Caption, new(_left, _y, cross.X - _left - 4 * u, head - 2 * u), Title, 16 * u);
        int pixels = (int)Math.Round(cross.Height * Desk.Scale);
        Picture(EnbModernIcons.CloseButton(pixels, Hover.Part == Exit), new(cross.X, cross.Y, pixels / Desk.Scale, pixels / Desk.Scale));
        Place(Exit, 0, cross, "Close");
        _y += head;
        if (Place(routes) is { } here)
        {
            Say(here, new(_left, _y, _wide, Row), new(.75f, .82f, .95f), Small);
            _y += Row;
        }
        _y += 4 * u;
        BuildFind(routes);
        _y += 8 * u;
        BuildChoices(routes);
        BuildRoute(routes);
        string[] help = Help;
        double low = Math.Round(16 * u);
        for (int i = 0; i < help.Length; i++) Say(help[i], new(_left, panel.Bottom - pad - (help.Length - i) * low, _wide, low), new(.6f, .66f, .82f), 11 * u);
        var grip = new EnbUiRect(Snap(panel.Right - low - 2 * u), Snap(panel.Bottom - low - 2 * u), low, low);
        pixels = (int)Math.Round(low * Desk.Scale);
        Picture(EnbModernIcons.Grip(pixels, Hover.Part == Sizing || Held.Part == Sizing), new(grip.X, grip.Y, pixels / Desk.Scale, pixels / Desk.Scale));
        Place(Sizing, 0, grip, "Drag to resize the map.");
    }

    // The scene gets the whole pixels it is drawn on.
    private void PutMap(EnbUiRect content)
    {
        // As the surface has them (EnbOwnSurface.PixelsOf).
        double scale = Desk.Scale;
        int height = (int)Math.Round(content.Height * scale), x = (int)Math.Round(content.X * scale), y = (int)Math.Round(content.Bottom * scale) - height, width = (int)Math.Round(content.Width * scale);
        float across = 640f / Desk.Dx8.DisplayWidth, down = 480f / Desk.Dx8.DisplayHeight;
        PlaceMap(new() { Left14 = x * across - 320f, Right1C = (x + width) * across - 320f, Top20 = 240f - y * down, Bottom18 = 240f - (y + height) * down });
        Content = content;
    }

    /// <summary>Between two lines of the panel.</summary>
    private double Row => Math.Round(18 * Unit);

    /// <summary>There is room for so much over the help.</summary>
    private bool Fits(double height) => _y + height <= _helpTop;

    /// <summary>A line; what does not fit ends with dots.</summary>
    protected EnbInterfaceTextElement? Say(string text, EnbUiRect area, EnbRgb colour, double size, bool inTheMiddle = false)
    {
        if (text.Length == 0 || Desk.Font is not { } font) return null;
        float pixels = (float)(size * Desk.Scale);
        return Text(Upcoming().TextStorage.Fit(font, text, pixels, area.Width * Desk.Scale, "…"), area, colour, size, inTheMiddle ? 1 : 0);
    }

    private void BuildFind(EnbNextRoutes? routes)
    {
        double u = Unit, edge = 1 / Desk.Scale;
        var box = new EnbUiRect(_left, Snap(_y), _wide, Math.Round(24 * u));
        Picture(EnbModernIcons.Fill(new(.02f, .03f, .08f), 210), box);
        var rim = EnbModernIcons.Fill(Find.IsTyping || Hover.Part == Line ? new(.6f, .75f, 1) : new(.3f, .38f, .6f), 230);
        Picture(rim, new(box.X, box.Y, box.Width, edge));
        Picture(rim, new(box.X, box.Bottom - edge, box.Width, edge));
        Picture(rim, new(box.X, box.Y, edge, box.Height));
        Picture(rim, new(box.Right - edge, box.Y, edge, box.Height));
        string shown = Find.Shown.ToString();
        Say(shown.Length > 0 ? shown : SearchFor, new(box.X + 6 * u, box.Y, box.Width - 12 * u, box.Height), shown.Length > 0 ? Plain : new(.5f, .55f, .7f), Letters);
        Place(Line, 0, box, "Type a name; Enter goes to the first match.");
        Find.Bounds = box;
        _y += box.Height + 2 * u;
        Matches.Clear();
        if (Searches)
        {
            Look();
            if (Matches.Count == 0)
            {
                Say("No match", new(_left + 6 * u, _y, _wide, RowHeight), new(.6f, .65f, .8f), Small);
                _y += RowHeight;
            }
            for (int i = 0; i < Matches.Count; i++)
            {
                var row = new EnbUiRect(_left, Snap(_y), _wide, RowHeight);
                bool hot = Hover == (Match, i);
                if (hot) Picture(EnbModernIcons.Fill(new(.45f, .65f, 1), 60), row);
                Say(Matches[i].Name, new(row.X + 6 * u, row.Y, row.Width - 12 * u, row.Height), hot ? new(1, 1, .3f) : Words, Letters);
                Place(Match, i, row);
                _y += RowHeight;
            }
        }
        BuildFound(routes);
    }

    protected void Header(string label)
    {
        if (!Fits(RowHeight)) return;
        Say(label, new(_left, _y, _wide, RowHeight), Title, Letters);
        _y += RowHeight;
    }

    /// <summary>A choice with its tick, round when it is one of several; its row, or nothing when there is no room.</summary>
    protected EnbUiRect? Choice(int part, int index, string label, bool on, bool one, string tip, double indent = 0)
    {
        if (!Fits(RowHeight)) return null;
        double u = Unit, box = Math.Round(15 * u);
        var row = new EnbUiRect(_left, Snap(_y), _wide, RowHeight);
        bool hot = Hover == (part, index);
        int pixels = (int)Math.Round(box * Desk.Scale);
        Picture(EnbModernIcons.Check(pixels, on, hot, one), new(row.X, Snap(row.Center.Y - box / 2), pixels / Desk.Scale, pixels / Desk.Scale));
        Say(label, new(row.X + box + 8 * u + indent, row.Y, row.Width - box - 8 * u - indent, row.Height), hot ? new(1, 1, .3f) : on ? Plain : new(.7f, .74f, .85f), Letters);
        Place(part, index, row, tip);
        _y += RowHeight;
        return row;
    }

    protected void Space(double units) => _y += units * Unit;

    protected void Press(int part, int index, string label, string tip, bool stays = false)
    {
        double height = Math.Round(24 * Unit);
        if (!Fits(height)) return;
        var button = new EnbUiRect(_left, Snap(_y), _wide, height);
        bool hot = stays || Hover == (part, index);
        Picture(EnbModernIcons.Button((int)Math.Round(button.Width * Desk.Scale), (int)Math.Round(button.Height * Desk.Scale), hot), button);
        Say(label, button, hot ? new(1, 1, .3f) : Plain, Letters, true);
        Place(part, index, button, tip);
        _y += button.Height;
    }

    /// <summary>The page of that sector in the wiki, when there is one.</summary>
    protected void WikiOf(EnbNextRoutes? routes, uint sector, double space)
    {
        if (WikiName(routes, sector) is not { } name) return;
        Space(space);
        Press(Wiki, (int)sector, name + " on the wiki", "Open the Net-7 Wiki page of " + name + ".");
    }

    protected void BackgroundChoice()
    {
        if (!Fits(RowHeight)) return;
        const string label = "Background";
        double u = Unit, names = Math.Ceiling(Measure(label, Letters)) + 12 * u, value = Math.Round(44 * u);
        var row = new EnbUiRect(_left, Snap(_y), _wide, RowHeight);
        Say(label, row with { Width = names }, Plain, Letters);
        SliderAt(Background, 0, row, row.X + names, row.Width - names - value, _solid, tip: "How solid the background of the map is. The lower, the more of the game is seen through it.");
        Text(Math.Round(_solid * 100).ToString(CultureInfo.InvariantCulture) + "%", new(row.Right - value, row.Y, value, row.Height), Plain, Letters, 2);
        _y += RowHeight;
    }

    // In whole per cent. It is seen at once, and kept when it is done: keeping it writes a file.
    private void SetSolid(double solid)
    {
        solid = Math.Round(Math.Clamp(solid, 0, 1) * 100) / 100;
        if (solid == _solid) return;
        (_solid, _isUnkept, _solidSince) = (solid, true, Desk.Clock());
        Dirty();
    }

    private void KeepSolid()
    {
        if (!_isUnkept) return;
        _isUnkept = false;
        ChoiceChanged?.Invoke();
    }

    // The loading map comes: no release follows a press from before it.
    internal override void Rest(bool first)
    {
        KeepSolid();
        base.Rest(first);
    }

    /// <summary>The Modern UI goes, or the game ends, which may have taken the window away already.</summary>
    internal new void Leave()
    {
        KeepSolid();
        base.Leave();
    }

    /// <summary>What stands there without a route; the button under it.</summary>
    protected abstract string NoRoute { get; }
    protected virtual void BuildNoRoute() { }
    protected virtual void BuildDestination(EnbNextRoutes routes, uint destination) { }

    private void Paragraph(string text, EnbRgb colour)
    {
        double size = Small;
        _lines.Clear();
        foreach (string paragraph in text.Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(next, size) > _wide)
                {
                    _lines.Add(line);
                    line = word;
                }
                else line = next;
            }
            _lines.Add(line);
        }
        foreach (string line in _lines)
        {
            if (!Fits(Row)) continue;
            Say(line, new(_left, _y, _wide, Row), colour, size);
            _y += Row;
        }
    }

    private void BuildRoute(EnbNextRoutes? routes)
    {
        if (!Maps.PlansRoutes || routes is null) return;
        double u = Unit, row = Row;
        EnbRgb plain = new(.8f, .85f, .95f), quiet = new(.65f, .7f, .85f);
        _y += 8 * u;
        Header("Route");
        if (routes.Destination is not { } destination)
        {
            Paragraph(NoRoute, quiet);
            BuildNoRoute();
            return;
        }
        if (routes.Status.Length > 0) Paragraph(routes.Status, Title);
        var route = routes.Route;
        double under = Math.Round(24 * u) + 6 * u, notice = routes.Restriction.Length > 0 ? row * 2 : 0;
        // When they do not all fit, the last line says how many follow.
        int rows = Math.Max(0, (int)((_helpTop - under - notice - _y) / row)), listed = route.Count <= rows ? route.Count : Math.Max(0, rows - 1);
        for (int i = 0; i < listed; i++)
        {
            var colour = i == 0 ? new(.4f, 1, .45f) : i == 1 ? Title : plain;
            Say(i == 0 ? "-" : i.ToString(CultureInfo.InvariantCulture), new(_left, _y, 14 * u, row), colour, Small);
            Say(SectorName(routes, route[i]) + (i == 0 ? " (here)" : routes.WormholeInto(route[i]) is not null ? " (wormhole)" : ""), new(_left + 18 * u, _y, _wide - 18 * u, row), colour, Small);
            _y += row;
        }
        if (listed < route.Count && rows > 0)
        {
            Say("... " + (route.Count - listed) + " more to " + SectorName(routes, route[^1]), new(_left + 18 * u, _y, _wide - 18 * u, row), quiet, Small);
            _y += row;
        }
        if (routes.Restriction.Length > 0) Paragraph(routes.Restriction, new(1, .55f, .3f));
        _y += 4 * u;
        Press(ClearRoute, 0, "Clear route", "Stop guiding to " + SectorName(routes, destination) + ".");
        BuildDestination(routes, destination);
    }

    private void BuildPulse()
    {
        if (_pulseAt == 0 || PlaceOfFound() is not { } at) return;
        double t = (Desk.Clock() - _pulseAt) / 1000.0, u = Unit;
        for (int ring = 0; ring < 3; ring++)
        {
            double part = (t - ring * .4) / 1.4;
            if (part is < 0 or > 1) continue;
            int pixels = (int)Math.Round((14 + 58 * part) * u * Desk.Scale / 4) * 4;
            double size = pixels / Desk.Scale;
            var bounds = new EnbUiRect(Snap(at.X - size / 2), Snap(at.Y - size / 2), size, size);
            Next().Show(EnbModernIcons.Ring(pixels, Math.Max(1.5f, (float)(2 * u * Desk.Scale))), bounds, clip: Content, opacity: (float)(1 - part));
        }
    }

    // ---- the mouse and the keys

    protected override void Down(int part, int index, bool right)
    {
        _sizes = part == Sizing && !right;
        _sizing = false;
        if (_sizes) _sizeFrom = new(SizeNow.Width, SizeNow.Height);
        if (part == Background && !right)
        {
            foreach (var hit in Hits) if (hit.Part == Background) _track = hit.Bounds;
            SetSolid(Along(_track, PressPoint));
            Desk.Sound?.Invoke("slider_bar_1.wav");
        }
        if (part != Map) return;
        if (_isLate) EndClick();
        (_held, _right, _drags, _isNew) = (true, right, false, true);
        ShowMouse(true, PressPoint);
        Press(!right);
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (part == Background && !PressedRight) SetSolid(Along(_track, to));
        if (part == Map)
        {
            // A click with a hand that is not quite still is no drag: it is for what lay under the mouse when the button went down.
            _drags |= Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) >= 4;
            if (!_drags) return;
            ShowMouse(true, to);
            Drag(!_right, EnbInputHandlers.KeyboardQuery(0x11, 0));
            Dirty();
        }
        if (!_sizes) return;
        double dx = to.X - from.X, dy = to.Y - from.Y;
        if (!_sizing && Math.Abs(dx) + Math.Abs(dy) < 3) return;
        // The upper left corner stays.
        if (!_sizing) KeepPlace();
        _sizing = true;
        KeptSize = new(Math.Max(1, _sizeFrom.X + dx) / Desk.Size.Width, Math.Max(1, _sizeFrom.Y + dy) / Desk.Size.Height);
        var (width, height) = SizeNow;
        KeptSize = new(width / Desk.Size.Width, height / Desk.Size.Height);
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (part == Map)
        {
            // Down and up in one picture, a long one: what is there is only known behind it.
            if (_isNew && !_drags) _isLate = true;
            else EndClick();
            return true;
        }
        if (part == Background)
        {
            KeepSolid();
            return true;
        }
        if (part != Sizing) return false;
        if (_sizing && KeptSize is { } size) Desk.Places?.Resized(Name, size);
        _sizes = _sizing = false;
        return true;
    }

    private void EndClick()
    {
        _held = _isLate = false;
        LetGo(!_right);
        Dirty();
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part == Background) SetSolid(_solid + Math.Sign(by) * .01);
        else Zoom(by * .1f);
    }

    protected override void Click(int part, int index, bool right)
    {
        switch (part)
        {
            case Exit: Close(); break;
            case ClearRoute: Maps.Routes?.Choose(null); break;
            case Wiki:
                if (WikiName(Maps.Routes, (uint)index) is { } name) Maps.OpenWiki?.Invoke(name);
                break;
            case Match when index < Matches.Count: Show(Matches[index]); break;
            default:
                if (!Pressed(part, index)) return;
                break;
        }
        Desk.Sound?.Invoke("TextClick03.wav");
    }

    /// <summary>A place of the one map; false: nothing was done.</summary>
    protected virtual bool Pressed(int part, int index) => false;

    /// <summary>The keys that make the map larger and smaller, as long as one is held.</summary>
    protected internal override bool Key(in EnbInputEvent e)
    {
        int way = ZoomOf(in e);
        if (way == 0) return base.Key(in e);
        (_zooms, _zoomKey, _zoomedAt) = (way, e.Key, Desk.Clock());
        return true;
    }

    protected abstract int ZoomOf(in EnbInputEvent e);

    // As in the client's window: as much of the way in each millisecond.
    private void StepZoom(uint now)
    {
        if (_zooms == 0) return;
        if (!EnbInputHandlers.KeyboardQuery(_zoomKey, 0)) _zooms = 0;
        else if (now != _zoomedAt) Zoom(_zooms * (now - _zoomedAt) * .001f);
        _zoomedAt = now;
    }

    /// <summary>The place beside the mouse, in thousands, as retail writes it.</summary>
    protected void BuildPlace(Vector3 at, Vector3 colour)
    {
        int length = 0;
        void Add(char axis, float value)
        {
            Span<byte> into = stackalloc byte[0x40];
            var line = new EnbCrtSnprintf(into, "%5.2f"u8);
            line.Float(value * 0.001f);
            int count = line.End();
            if (length > 0) for (int i = 0; i < 3; i++) _letters[length++] = ' ';
            _letters[length++] = axis;
            _letters[length++] = ':';
            _letters[length++] = ' ';
            length += Encoding.Latin1.GetChars(into[..Math.Min(count, 24)], _letters.AsSpan(length));
        }

        Add('X', at.X);
        Add('Y', at.Y);
        Add('Z', at.Z);
        double u = Unit, width = Measure(_letters.AsSpan(0, length), Small) + 12 * u, height = Math.Round(20 * u);
        var p = Desk.Pointer;
        double x = p.X + 16 * u, y = p.Y + 18 * u;
        if (x + width > Content.Right) x = p.X - 10 * u - width;
        if (y + height > Content.Bottom) y = p.Y - 10 * u - height;
        var ground = new EnbUiRect(Snap(x), Snap(y), Math.Ceiling(width), height);
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 170), ground);
        Text(_letters.AsSpan(0, length), new(ground.X + 6 * u, ground.Y, ground.Width - 6 * u, ground.Height), new(colour.X, colour.Y, colour.Z), Small);
    }
}

/// <summary>Not in the original client: the sector map of the Modern UI, over the client's window of the maps, whose star map it shows in its own place.</summary>
internal sealed unsafe class EnbOwnSectorMap(EnbOwnDesk desk, EnbOwnMaps maps) : EnbOwnMap(desk, maps)
{
    /// <summary>Its own places: a kind whose names are shown; the place beside the mouse; the galaxy; a new marker.</summary>
    internal const int Kind = 20, Coordinates = 21, ToGalaxy = 22, AddMarker = 23;

    internal static readonly (string Label, string Icon)[] Kinds =
        [("Planets", "m_planet"), ("Stations", "m_sbase"), ("Gates", "m_gate"), ("Navigation points", "m_deco"), ("Players", "m_pc"), ("Other", "m_npc")];

    private readonly EnbOwnSectorView _view = new();
    private EnbStarMapWindow? _theirs;
    private bool _coordinates, _marks, _adding;
    private (Vector3, Vector3)? _place;
    private EnbUiPoint _placeAt;

    public override string Name => "Map";

    /// <summary>The kinds whose names are shown, a bit for each.</summary>
    public int ShownNames => _view.Names;
    public bool ShowsCoordinates => _coordinates;

    /// <summary>The galaxy map is asked for.</summary>
    internal Action? OpenGalaxy;

    /// <summary>The choices kept in Next's preferences.</summary>
    public void Restore(int names, bool coordinates, double solid)
    {
        (_view.Names, _coordinates) = (names, coordinates);
        RestoreGround(solid);
        Dirty();
    }

    internal EnbStarMapPip? Pip => _theirs?.StarMapA0;

    protected override bool Stands => Client.Player1284 is IEnbPlayerWindows { StarMapA8: { Open7C: true } window } && window.Shows(0);
    protected override void CloseTheirs() => (Client.Player1284 as IEnbPlayerWindows)?.Close(EnbPlayerWindows.Map, true);
    public override bool Replaces(nuint window) => _theirs?.Key == window;

    /// <summary>In each frame: the client's star map is this one's, open or not.</summary>
    internal new void Follow()
    {
        var theirs = (Client.Player1284 as IEnbPlayerWindows)?.StarMapA8;
        if (theirs != _theirs)
        {
            _theirs?.StarMapA0.SetOwn(null);
            _theirs = theirs;
        }
        theirs?.StarMapA0.SetOwn(_view);
        base.Follow();
    }

    /// <summary>The Modern UI goes.</summary>
    internal new void Leave()
    {
        base.Leave();
        if (_theirs is not { } theirs) return;
        theirs.StarMapA0.SetOwn(null);
        if (theirs is { Open7C: true, Frame88: { } frame }) theirs.StarMapA0.PlaceAgain(frame);
        _theirs = null;
    }

    protected override string Caption => "Sector Map";
    protected override string SearchFor => "Find a nav, station, gate or planet";
    protected override string[] Help { get; } = ["Drag to move, wheel to zoom.", "Click to target, right-click to centre."];
    protected override string? Place(EnbNextRoutes? routes) => routes?.Galaxy is not null && routes.CurrentSector() is { } here ? SectorName(routes, here) : null;

    // On the map, and known.
    private static bool IsOnMap(EnbClientGameObject obj) => EnbStarMapObjectPresentation.FindOrCreate(obj, false) is { Field38: 0, IconRenderObject: { } icon } && icon.PeekScene() is not null;

    protected override void CollectNames(List<Found> names)
    {
        EnbHeapString name = default;
        name.Construct();
        for (var node = Client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj || obj.ObjectId == Client.PlayerObjectId || !IsOnMap(obj)) continue;
            obj.GetDisplayName(ref name);
            if (name.Length > 0) names.Add(new(obj.ObjectId, false, Encoding.Latin1.GetString(name.Span)));
        }
        name.Destruct();
    }

    protected override ulong NamesNow()
    {
        ulong signature = 0xCBF29CE484222325;
        EnbHeapString name = default;
        name.Construct();
        for (var node = Client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj || !IsOnMap(obj)) continue;
            signature = Mix(signature, obj.ObjectId);
            obj.GetDisplayName(ref name);
            foreach (byte letter in name.Span) signature = Mix(signature, letter);
        }
        name.Destruct();
        return signature;
    }

    protected override bool GoTo(Found match)
    {
        if (Client.FindClientObjectByObjectId(match.Id) is not { } obj || Pip is not { } pip) return false;
        _view.Found = match.Id;
        if (PlaceOfFound() is { } at && IsInView(at)) return true;
        var place = obj.GetPosition();
        pip.FollowShip(false);
        pip.MoveTo(new(place.X, place.Y));
        return true;
    }

    protected override void ForgetFound()
    {
        _view.Found = 0;
        base.ForgetFound();
    }

    protected override EnbUiPoint? PlaceOfFound()
    {
        if (_view.Found == 0 || Pip is not { } pip || Client.FindClientObjectByObjectId(_view.Found) is not { } obj || EnbStarMapObjectPresentation.FindOrCreate(obj, false) is null) return null;
        var place = obj.GetPosition();
        var eye = pip.Eye68;
        ref readonly var at = ref pip.Place14;
        return new(Content.X + ((place.X * pip.Scale5C - eye.X) / at.Width24 + .5) * Content.Width, Content.Y + (.5 - (place.Y * pip.Scale5C - eye.Y) / at.Height28) * Content.Height);
    }

    protected override void PlaceMap(in EnbPipPlace place) => Pip?.PlaceOwn(in place);

    protected override bool HasMore()
    {
        _view.Gate = Maps.PlansRoutes ? Maps.Routes?.Gate ?? 0 : 0;
        // Of what is under the mouse, or of the mouse; not while it drags.
        var place = _coordinates && Held.Part == Nothing ? _view.Place : null;
        var at = place is null ? default : Desk.Pointer;
        var marks = Client.OwnMarks;
        bool can = marks is { CanAdd: true }, adding = can && marks!.IsAdding, changed = place != _place || at != _placeAt || can != _marks || adding != _adding;
        (_place, _placeAt, _marks, _adding) = (place, at, can, adding);
        return changed;
    }

    protected override void BuildMap(EnbUiRect content)
    {
        if (Pip is not { Scene08: { } scene, Camera0C: { } camera } pip) return;
        if (pip.HasBounds50) SceneView(scene, camera, content, EnbMapPip.Polygons);
        if (_place is { } place) BuildPlace(place.Item1, place.Item2);
    }

    protected override void BuildChoices(EnbNextRoutes? routes)
    {
        double u = Unit;
        Header("Names");
        for (int i = 0; i < Kinds.Length; i++)
        {
            string label = Kinds[i].Label;
            if (Choice(Kind, i, label, (_view.Names & 1 << i) != 0, false, "Show the names of " + label.ToLowerInvariant() + " on the map.\nThe pointer, your target and a found object always show their name.", 26 * u) is not { } row) break;
            if (Desk.Models[Kinds[i].Icon] is not { } icon) continue;
            // As large as on the map, and no higher than its line.
            double across = Desk.Size.Width / 640, down = Desk.Size.Height / 480, fit = Math.Min(1, (row.Height - 4 * u) / (icon.Design.Height * down));
            (across, down) = (across * fit, down * fit);
            var middle = new EnbUiRect(row.X + Math.Round(15 * u) + 6 * u, row.Y, 18 * u, row.Height).Center;
            var design = icon.Design;
            Model(icon, new(middle.X + design.X * across, middle.Y + design.Y * down, design.Width * across, design.Height * down)).Colour = new(.8f, .88f, 1f);
        }
        Space(6);
        Choice(Coordinates, 0, "Show coordinates", _coordinates, false, "Show the position under the pointer (or of the object there) beside the pointer.");
        BackgroundChoice();
        Space(4);
        // It stays lit until the next click on the map, which places the marker (EnbNextMapMarks).
        if (_marks) Press(AddMarker, 0, _adding ? "Click the map to place it" : "Add map marker", EnbNextMapMarks.AddTip, _adding);
        if (routes?.CurrentSector() is { } here) WikiOf(routes, here, 4);
    }

    protected override string NoRoute => "Plot a route to another sector on the galaxy map.";

    protected override void BuildNoRoute()
    {
        if (OpenGalaxy is null) return;
        Space(4);
        Press(ToGalaxy, 0, "Open the galaxy map", "Switch to the galaxy map to plot a route.");
    }

    protected override bool Pressed(int part, int index)
    {
        switch (part)
        {
            case Kind: _view.Names ^= 1 << index; break;
            case Coordinates: _coordinates = !_coordinates; break;
            case ToGalaxy:
                OpenGalaxy?.Invoke();
                return true;
            case AddMarker:
                Client.OwnMarks?.ToggleAdding();
                return true;
            default: return false;
        }
        ChoiceChanged?.Invoke();
        return true;
    }

    // ---- the mouse on the map, as the client's own window has it

    private EnbStarMapGadget? Gadget => Pip?.Gadget38 as EnbStarMapGadget;

    protected override void ShowMouse(bool isInside, EnbUiPoint at)
    {
        if (Gadget is not { } gadget) return;
        if (isInside) gadget.HitTest((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
        else gadget.Inside49 = false;
    }

    protected override void Press(bool left) => Gadget?.Press(left);
    protected override void Drag(bool left, bool turns) => Gadget?.Drag(left);
    protected override void LetGo(bool left) => Gadget?.LetGo(left);
    protected override void ForgetMouse() => Gadget?.Forget();
    protected override void Zoom(float way) => Pip?.Zoom(way);

    protected override int ZoomOf(in EnbInputEvent e) => _theirs?.Keys4C.FindId(in e) switch { EnbStarMapWindow.ActionZoomIn => 1, EnbStarMapWindow.ActionZoomOut => -1, _ => 0 };
}
