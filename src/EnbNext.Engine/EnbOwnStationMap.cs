using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the map of a station, which the button of the map opens there instead of the sector map: the whole station as one picture (<see cref="EnbNextStationWalk.Map"/>) with the names of its rooms, the terminals, traders and
/// people, the doors, the players in the room of the player, and the player. A click on a place walks there, a click on a door goes into the room behind it.</summary>
internal sealed unsafe class EnbOwnStationMap(EnbOwnDesk desk, EnbSClient client) : EnbOwnPage(desk)
{
    /// <summary>A place on it, by its number in this layout.</summary>
    internal const int Mark = 1;

    private static readonly EnbStationRosterKind[] s_order = [EnbStationRosterKind.Terminal, EnbStationRosterKind.Vendor, EnbStationRosterKind.Character, EnbStationRosterKind.Door];
    private static readonly EnbRgb s_quiet = new(.65f, .7f, .85f);

    // What lies there: a place by its key as the map has it, or a player by the id; the room, and where a click leads.
    private readonly record struct Shown(string? Key, uint Player, int Room);

    private readonly record struct Other(uint Id, string Name, Vector2 At);

    private bool _wanted, _busy;
    private EnbStationMap? _map;
    private (uint Room, Vector2 At)? _self;
    // Which way he looks in his room, of EnbModernIcons.Headings; -1 nobody knows.
    private int _way = -1;

    /// <summary>The player is an arrow that points where he looks; the earlier client has a dot, and so has a test that compares both.</summary>
    internal bool ShowsWay = true;
    private readonly List<Other> _others = [], _now = [];
    private readonly Dictionary<uint, EnbOwnLetters> _names = [];
    private readonly EnbOwnLetters _station = new(), _sector = new(), _system = new();
    private string _stationName = "", _sectorName = "", _systemName = "";

    private readonly List<Shown> _shown = [];
    private readonly List<string> _tips = [];
    private readonly Dictionary<(string Name, string Key), string> _said = [];
    // The names and marks laid out so far: none lies on another.
    private readonly List<EnbUiRect> _placed = [];
    private Shown? _pressed;

    public override string Name => "StationMap";

    protected override bool Stands => _wanted && !client.IsLoading && client.IsInAvatarPresentation && client.CockpitView135C is EnbStationView;
    protected override void CloseTheirs() => _wanted = false;

    /// <summary>The button and the key of the map: opened (true) or closed.</summary>
    internal bool Toggle()
    {
        _wanted = !IsOpen;
        Follow();
        return IsOpen;
    }

    /// <summary>In each frame: it does not come back when the station was left.</summary>
    internal new void Follow()
    {
        // A terminal or a talk that begins closes it; it can be opened over them again.
        bool busy = client.CockpitView135C is EnbStationView view && (view.HasPanel || view.Shown60 is EnbStationRoom { ChosenC0: >= 0 } or EnbStationRoom { SpeakerC4: >= 0 });
        if (!Stands || busy && !_busy) _wanted = false;
        _busy = busy;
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
        _wanted = false;
        _map = null;
        _names.Clear();
        _said.Clear();
        _others.Clear();
    }

    protected override void Crossed() => Desk.Sound?.Invoke("TextClick01.wav");

    protected override bool HasChanged()
    {
        var walk = client.OwnWalk;
        var map = walk?.Map;
        var self = walk?.Self;
        int way = ShowsWay && walk?.Heading is { } heading ? (int)MathF.Round(heading / MathF.Tau * EnbModernIcons.Headings) & EnbModernIcons.Headings - 1 : -1;
        bool changed = map != _map || self != _self || way != _way;
        (_map, _self, _way) = (map, self, way);

        if (client.Galaxy12A0 is var galaxy && galaxy != null)
        {
            changed |= Take(_station, galaxy->PlaceBC.Span, ref _stationName) | Take(_sector, galaxy->SectorAC.Span, ref _sectorName) | Take(_system, galaxy->System9C.Span, ref _systemName);
        }

        _now.Clear();
        byte* text = stackalloc byte[EnbClientAvatarData.NameSize + 1];
        if ((client.CockpitView135C as EnbStationView)?.Shown60 is EnbStationRoom room)
            foreach (var (id, other) in room.OthersD4)
            {
                if (other.Person04 is not { AvatarData: { } looks } person) continue;
                if (!_names.TryGetValue(id, out var name)) _names[id] = name = new();
                string said = name.Take(new(text, EnbClientAvatarData.FirstName(looks, text)));
                if (!string.IsNullOrWhiteSpace(said)) _now.Add(new(id, said, new(person.F330[3], person.F330[7])));
            }
        bool same = _now.Count == _others.Count;
        for (int i = 0; same && i < _now.Count; i++) same = _now[i].Id == _others[i].Id && _now[i].At == _others[i].At && (object)_now[i].Name == _others[i].Name;
        if (same) return changed;
        _others.Clear();
        _others.AddRange(_now);
        return true;
    }

    private static bool Take(EnbOwnLetters letters, ReadOnlySpan<byte> text, ref string name)
    {
        string now = letters.Take(text);
        if ((object)now == name) return false;
        name = now;
        return true;
    }

    protected override string? Says(int part, int index) => part == Mark && index < _tips.Count ? _tips[index] : null;

    private static EnbRgb ColourOf(EnbStationRosterKind kind) => kind switch
    {
        EnbStationRosterKind.Player => new(.6f, .7f, 1), EnbStationRosterKind.Vendor => new(1, .85f, .45f), EnbStationRosterKind.Terminal => new(.55f, .9f, .9f), EnbStationRosterKind.Door => new(.72f, .76f, .86f), _ => new(.92f, .94f, 1),
    };

    private static string KindOf(EnbStationRosterKind kind) => kind switch { EnbStationRosterKind.Player => "Player", EnbStationRosterKind.Vendor => "Vendor", EnbStationRosterKind.Terminal => "Terminal", _ => "Character" };

    protected override void Build()
    {
        _shown.Clear();
        _tips.Clear();
        _placed.Clear();
        double u = Unit, text = Letters, title = 16 * u, gap = 8 * u, pad = 10 * u, head = Head;
        // The whole station in one picture, as large as fits; the letters keep their size.
        double aspect = _map is null ? 1.4 : _map.Floor.Width / (double)_map.Floor.Height;
        double mostWidth = Math.Min(1100 * u, Desk.Size.Width - 40 * u - pad * 2), mostHeight = Math.Min(820 * u, Desk.Size.Height - 40 * u - pad * 2 - head - gap);
        double mapWidth = Math.Max(200 * u, Math.Min(mostWidth, mostHeight * aspect)), mapHeight = mapWidth / aspect;
        double width = pad * 2 + mapWidth, height = pad * 2 + head + gap + mapHeight;
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) / 2);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad, wide = width - pad * 2;

        // The station, where it is, and at the right the room the player is in.
        string inRoom = _self is { } me ? "You are in the " + EnbStationNames.Room(me.Room) : "";
        double roomWidth = inRoom.Length > 0 ? Measure(inRoom, text) + gap : 0, signs = head + GearRoom(head), names = wide - signs - gap - roomWidth;
        string station = _stationName.Length > 0 ? _stationName : "Station Map";
        Text(Cut(station, names, title), new(x, y, names, head), Title, title);
        if (_stationName.Length > 0 && _sectorName.Length > 0)
        {
            double after = Math.Min(names, Measure(station, title)) + gap * 1.5;
            if (names - after > 40 * u) Text(Cut(_systemName.Length > 0 ? _sectorName + ", " + _systemName : _sectorName, names - after, text), new(x + after, y, names - after, head), s_quiet, text);
        }
        if (inRoom.Length > 0) Text(inRoom, new(x, y, wide - signs - gap, head), s_quiet, text, 2);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;

        var panel = new EnbUiRect(x, y, mapWidth, mapHeight);
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 70), panel);
        if (_map is not { } map)
        {
            Text("Drawing the station...", new(x + 8 * u, y, wide, head), new(.75f, .8f, .92f), text);
            return;
        }
        Picture(map.Floor, panel);
        // Each room's name in the middle of its floor.
        foreach (var room in map.Rooms)
        {
            string name = EnbStationNames.Room(room.Room.Room);
            var at = On(map, panel, room.LabelAt);
            double w = Measure(name, title) + 2, h = Math.Round(22 * u);
            var label = new EnbUiRect(at.X - w / 2, at.Y - h / 2, w, h);
            _placed.Add(label);
            Text(name, label, _self?.Room == room.Room.Room ? Title : new(.62f, .68f, .82f), title, 1);
        }

        // The player and who is in the same room first, for their names win; then the places, the doors last.
        foreach (var room in map.Rooms)
        {
            if (_self is not { } self || self.Room != room.Room.Room) continue;
            Put(map, panel, room, null, 0, "You", EnbStationRosterKind.Player, self.At, own: true);
            foreach (var other in _others) Put(map, panel, room, null, other.Id, other.Name, EnbStationRosterKind.Player, other.At);
        }
        foreach (var kind in s_order)
            foreach (var room in map.Rooms)
                foreach (var mark in room.Room.Marks)
                    if (mark.Kind == kind) Put(map, panel, room, mark.Key, 0, mark.Name, kind, mark.At);
    }

    private static EnbUiPoint On(EnbStationMap map, EnbUiRect panel, Vector2 at)
    {
        var span = map.Max - map.Min;
        return new(panel.X + (at.X - map.Min.X) / span.X * panel.Width, panel.Y + (map.Max.Y - at.Y) / span.Y * panel.Height);
    }

    private void Put(EnbStationMap map, EnbUiRect panel, EnbStationMapPlacement room, string? key, uint player, string name, EnbStationRosterKind kind, Vector2 local, bool own = false)
    {
        var at = On(map, panel, room.ToMap(local));
        if (at.X < panel.X || at.Y < panel.Y || at.X > panel.Right || at.Y > panel.Bottom) return;
        double u = Unit, scale = Desk.Scale, size = Math.Round((!own ? 10 : _way < 0 ? 14 : 22) * u * scale) / scale, text = Letters;
        var dot = new EnbUiRect(Snap(at.X - size / 2), Snap(at.Y - size / 2), size, size);
        int index = _shown.Count;
        bool hot = Hover == (Mark, index);
        var colour = own ? new EnbRgb(.45f, 1, .55f) : ColourOf(kind);
        if (hot)
        {
            double light = size + 8 * u;
            int pixels = (int)Math.Round(light * scale);
            Picture(EnbModernIcons.SlotHighlight(pixels, pixels), new(dot.X - 4 * u, dot.Y - 4 * u, light, light));
        }
        Picture(own && _way >= 0 ? EnbModernIcons.Heading((int)Math.Round(size * scale), colour, WayOn(room)) : EnbModernIcons.Dot((int)Math.Round(size * scale), colour, own), dot);
        var area = dot;
        // The name beside it where there is room: right, left, below, above; else the tooltip has it. The halls show where a door leads.
        if (kind != EnbStationRosterKind.Door)
        {
            double w = Measure(name, text) + 2, h = Math.Round(18 * u), off = 3 * u;
            ReadOnlySpan<EnbUiRect> places = [new(dot.Right + off, at.Y - h / 2, w, h), new(dot.X - off - w, at.Y - h / 2, w, h), new(at.X - w / 2, dot.Bottom + off / 2, w, h), new(at.X - w / 2, dot.Y - off / 2 - h, w, h)];
            foreach (var label in places)
            {
                if (label.X < panel.X || label.Right > panel.Right || label.Y < panel.Y || label.Bottom > panel.Bottom || LiesOnAnother(label)) continue;
                _placed.Add(label);
                Text(name, label, hot ? new(1, 1, .3f) : colour, text);
                double left = Math.Min(dot.X, label.X), top = Math.Min(dot.Y, label.Y);
                area = new(left, top, Math.Max(dot.Right, label.Right) - left, Math.Max(dot.Bottom, label.Bottom) - top);
                break;
            }
        }
        _placed.Add(dot);
        string inRoom = EnbStationNames.Room(room.Room.Room);
        if (!_said.TryGetValue((name, own ? "self" : key ?? inRoom), out string? tip))
            _said[(name, own ? "self" : key ?? inRoom)] = tip = own ? "You" : kind == EnbStationRosterKind.Door ? "Door to the " + EnbStationNames.Room((uint)RoomOf(key!)) + "\nClick to go there" : name + "\n" + KindOf(kind) + " in the " + inRoom + "\nClick to walk there";
        _shown.Add(new(own ? "" : key, player, (int)room.Room.Room));
        _tips.Add(tip);
        Place(Mark, index, area, tip);
    }

    /// <summary>The same way on the map, where the rooms lie turned.</summary>
    internal int WayOn(EnbStationMapPlacement room)
    {
        var (sin, cos) = MathF.SinCos(_way * MathF.Tau / EnbModernIcons.Headings);
        var on = room.ToMap(new(cos, sin)) - room.ToMap(default);
        return (int)MathF.Round(MathF.Atan2(on.Y, on.X) / MathF.Tau * EnbModernIcons.Headings) & EnbModernIcons.Headings - 1;
    }

    private bool LiesOnAnother(EnbUiRect label)
    {
        foreach (var o in _placed) if (o.X < label.Right && label.X < o.Right && o.Y < label.Bottom && label.Y < o.Bottom) return true;
        return false;
    }

    // The room behind a door, "door/room/to".
    private static int RoomOf(string key) => key[^1] - '0';

    protected override void Down(int part, int index, bool right) => _pressed = part == Mark ? _shown[index] : null;

    protected override void Click(int part, int index, bool right)
    {
        // Somebody came or went between the press and the release: another one lies there.
        if (part != Mark || right || index >= _shown.Count || _shown[index] != _pressed || _pressed is not { Key: not "" } to) return;
        Desk.Sound?.Invoke("fontclick.wav");
        if (client.OwnWalk is not { } walk) return;
        if (to.Key is null) walk.WalkTo(EnbStationRosterKind.Player, to.Player, to.Room);
        else if (to.Key.StartsWith("door/", StringComparison.Ordinal)) walk.WalkTo(EnbStationRosterKind.Door, (uint)RoomOf(to.Key), RoomOf(to.Key));
        else walk.WalkTo(to.Key, to.Room);
    }
}
