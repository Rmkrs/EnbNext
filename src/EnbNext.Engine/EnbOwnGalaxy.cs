using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the galaxy laid out flat: each sector a box with its name in the block of its system. The systems stand about where they are in the galaxy, in rows from the top, so many rows as fill the picture best.</summary>
internal sealed unsafe class EnbOwnGalaxyPlan
{
    public readonly record struct Sector(uint Id, uint System, string Name, EnbRgb Colour, Vector3 At);
    public readonly record struct System(uint Id, string Name, Vector3 At);
    public readonly record struct Box(Sector Sector, EnbUiRect Bounds);
    public readonly record struct Block(System System, EnbUiRect Bounds);
    private sealed record Group(System System, (Sector Sector, int Row, int Column)[] Grid, double Width, double Height);

    internal const double BoxWidth = 128, BoxHeight = 20, BoxGap = 4, BlockPad = 6, BlockHeader = 18, BlockGap = 16;

    private object? _of;
    private double _aspect;
    private float _fit = 1;
    private bool _fitted;

    /// <summary>The systems, the sectors a map has (types 6, 7, 8 and 11, of a system that is there), in the order of the server.</summary>
    public System[] Systems { get; private set; } = [];

    /// <inheritdoc cref="Systems"/>
    public Sector[] Sectors { get; private set; } = [];

    /// <summary>The pairs of sectors with a gate between them, each once.</summary>
    public (uint From, uint To)[] Ways { get; private set; } = [];

    public Box[] Boxes { get; private set; } = [];
    public Block[] Blocks { get; private set; } = [];
    public EnbUiRect Bounds { get; private set; }

    /// <summary>What lies in the middle of the picture, and how large all is.</summary>
    public Vector2 Middle { get; private set; }

    /// <inheritdoc cref="Middle"/>
    public float Scale { get; private set; } = 1;

    /// <summary>Read anew when the galaxy of the planner is another one, which it is as soon as the server changed something.</summary>
    public bool Read(EnbNextGalaxy? galaxy, EnbGalaxyMapClient* map)
    {
        if (ReferenceEquals(_of, galaxy)) return false;
        _of = galaxy;
        _aspect = 0;
        ReadAnew(galaxy, map);
        return true;
    }

    private void ReadAnew(EnbNextGalaxy? galaxy, EnbGalaxyMapClient* map)
    {
        if (galaxy is null || map == null)
        {
            (Systems, Sectors, Ways) = ([], [], []);
            return;
        }
        var systems = new List<System>();
        var colours = new Dictionary<uint, (EnbRgb Colour, Vector3 At)>();
        foreach (nint slot in map->Data.AllData04.Entries)
        {
            if (slot == 0 || ((EnbGalaxyMapEntry*)slot)->Vt->Kind != EnbGalaxyMapKind.System) continue;
            var system = (EnbGalaxyMapSystem*)slot;
            var at = EnbGalaxyMapClient.PlaceOfSystem(map, system->Position2C * system->Scale38);
            static float Lighter(float value) => value + (1 - value) * .2f;
            if (!colours.TryAdd(system->HashId0C, (new(Lighter(system->Colour20.X), Lighter(system->Colour20.Y), Lighter(system->Colour20.Z)), at))) continue;
            systems.Add(new(system->HashId0C, EnbNextGalaxy.TextOf(system->Name10.CStr()), at));
        }
        var sectors = new List<Sector>();
        foreach (nint slot in map->Data.AllData04.Entries)
        {
            if (slot == 0 || ((EnbGalaxyMapEntry*)slot)->Vt->Kind != EnbGalaxyMapKind.Sector) continue;
            var sector = (EnbGalaxyMapSector*)slot;
            if (sector->Type24 is not (6 or 7 or 8 or 11) || galaxy.LeavesOut(sector->HashId0C) || !colours.TryGetValue(sector->SystemHashId10, out var of)) continue;
            sectors.Add(new(sector->HashId0C, sector->SystemHashId10, EnbNextGalaxy.TextOf(sector->Name14.CStr()), EnbGalaxyMapClient.Knows(map, sector) ? of.Colour : new(.35f, .35f, .35f),
                of.At + EnbGalaxyMapClient.PlaceOfSector(map, sector->Position28)));
        }
        (Systems, Sectors) = ([.. systems], [.. sectors]);
        var known = sectors.Select(s => s.Id).ToHashSet();
        Ways = [.. galaxy.Gates.Where(g => known.Contains(g.From) && known.Contains(g.To)).DistinctBy(g => (Math.Min(g.From, g.To), Math.Max(g.From, g.To)))];
    }

    /// <summary>For a picture of that size: laid out anew when its shape is another one.</summary>
    public void LayOut(double width, double height)
    {
        double aspect = width / Math.Max(1, height);
        if (Math.Abs(aspect - _aspect) < .05) return;
        (_aspect, _fitted) = (aspect, false);
        Arrange(width, height);
    }

    private void Arrange(double width, double height)
    {
        // The sectors of a system in a small grid as they lie: the upper ones first, then from left to right.
        var groups = Systems.Where(system => Sectors.Any(s => s.System == system.Id)).Select(system =>
        {
            var own = Sectors.Where(s => s.System == system.Id).OrderByDescending(s => s.At.Y).ToArray();
            int columns = own.Length <= 4 ? 1 : own.Length <= 10 ? 2 : 3, rows = (own.Length + columns - 1) / columns;
            var grid = own.Chunk(columns).SelectMany((chunk, row) => chunk.OrderBy(s => s.At.X).Select((s, column) => (s, row, column))).ToArray();
            return new Group(system, grid, 2 * BlockPad + columns * BoxWidth + (columns - 1) * BoxGap, BlockHeader + rows * BoxHeight + (rows - 1) * BoxGap + BlockPad);
        }).OrderByDescending(g => g.System.At.Y).ToArray();
        if (groups.Length == 0)
        {
            (Boxes, Blocks, Bounds) = ([], [], default);
            return;
        }

        (int Rows, double Score) best = (1, 0);
        for (int count = 1; count <= groups.Length; count++)
        {
            var tried = Split(count);
            double score = Math.Min(width / tried.Max(WidthOf), height / (tried.Sum(r => r.Max(g => g.Height)) + (tried.Length - 1) * BlockGap));
            if (score > best.Score) best = (count, score);
        }
        var placed = Split(best.Rows);
        double most = placed.Max(WidthOf), y = 0;
        var boxes = new List<Box>();
        var blocks = new List<Block>();
        foreach (var row in placed)
        {
            double x = (most - WidthOf(row)) / 2;
            foreach (var group in row)
            {
                blocks.Add(new(group.System, new(x, y, group.Width, group.Height)));
                foreach (var (sector, r, c) in group.Grid) boxes.Add(new(sector, new(x + BlockPad + c * (BoxWidth + BoxGap), y + BlockHeader + r * (BoxHeight + BoxGap), BoxWidth, BoxHeight)));
                x += group.Width + BlockGap;
            }
            y += row.Max(g => g.Height) + BlockGap;
        }
        (Boxes, Blocks, Bounds) = ([.. boxes], [.. blocks], new(0, 0, most, y - BlockGap));
        _fit = (float)(best.Score * .96);

        static double WidthOf(Group[] row) => row.Sum(g => g.Width) + (row.Length - 1) * BlockGap;
        Group[][] Split(int count) => [.. groups.Chunk((groups.Length + count - 1) / count).Select(row => row.OrderBy(g => g.System.At.X).ToArray())];
    }

    // ---- what is seen of it

    /// <summary>All of it is shown again the next time.</summary>
    public void Forget() => _fitted = false;

    public void FitOnce()
    {
        if (!_fitted) Fit();
    }

    public void Fit()
    {
        Scale = _fit;
        Middle = new((float)(Bounds.X + Bounds.Width / 2), (float)(Bounds.Y + Bounds.Height / 2));
        _fitted = true;
    }

    public void Pan(double dx, double dy)
    {
        Middle -= new Vector2((float)dx, (float)dy) / Scale;
        Hold();
    }

    public void Zoom(float way)
    {
        Scale *= MathF.Pow(1.25f, way * 10);
        Hold();
    }

    private void Hold()
    {
        Scale = Math.Clamp(Scale, _fit * .8f, _fit * 6);
        Middle = Vector2.Clamp(Middle, new((float)Bounds.X, (float)Bounds.Y), new((float)Bounds.Right, (float)Bounds.Bottom));
    }

    public EnbUiRect? Find(uint id, bool isSystem)
    {
        if (isSystem)
        {
            foreach (var block in Blocks) if (block.System.Id == id) return block.Bounds;
        }
        else foreach (var box in Boxes) if (box.Sector.Id == id) return box.Bounds;
        return null;
    }

    public void CentreOn(uint id, bool isSystem, bool nearer)
    {
        if (Find(id, isSystem) is not { } at) return;
        _fitted = true;
        Middle = new((float)at.Center.X, (float)at.Center.Y);
        if (nearer) Scale = Math.Max(Scale, _fit * 2.5f);
        Hold();
    }

    /// <summary>Where that is on the screen, in a picture that lies there.</summary>
    public EnbUiRect On(EnbUiRect picture, EnbUiRect of)
    {
        var middle = picture.Center;
        return new(middle.X + (of.X - Middle.X) * Scale, middle.Y + (of.Y - Middle.Y) * Scale, of.Width * Scale, of.Height * Scale);
    }

    /// <summary>The sector whose box is under the mouse.</summary>
    public uint? Under(EnbUiRect picture, EnbUiPoint mouse)
    {
        uint? found = null;
        foreach (var box in Boxes)
        {
            var at = On(picture, box.Bounds);
            if (at.Intersects(picture) && at.Contains(mouse)) found = box.Sector.Id;
        }
        return found;
    }
}

/// <summary>Not in the original client: the galaxy map of the Modern UI, a second window beside the sector map: the client's galaxy (<see cref="EnbGalaxyMapPip"/>, one of its own, for the client's window shows one map at a time), or the same
/// laid out flat. In a station too. A click on a sector plans the route to it.</summary>
internal sealed unsafe class EnbOwnGalaxyMap(EnbOwnDesk desk, EnbOwnMaps maps) : EnbOwnMap(desk, maps)
{
    /// <summary>Its own places: 3D (0) or flat (1); the player's own sector; the route to what was found.</summary>
    internal const int View = 20, Home = 21, PlanFound = 22;

    // The earlier client's says "Drag to turn", which a drag alone does not do: it moves the map, and turns it with Ctrl.
    private static readonly string[] s_help = ["Drag to move, Ctrl and drag to turn.", "Wheel to zoom, click a sector for a route."], s_flatHelp = ["Drag to move, wheel to zoom.", "Click a sector to plot a route."];

    private bool _wanted, _isFlat, _inside;
    private uint? _found, _hover, _shownHover;
    private int _met;
    private (uint Id, bool IsSystem) _shown;

    internal readonly EnbOwnGalaxyPlan Plan = new();

    /// <summary>Made when it is opened for the first time, and gone with the Modern UI.</summary>
    internal EnbGalaxyMapPip? Pip { get; private set; }

    public override string Name => "Galaxy";

    /// <summary>It shows the sectors flat.</summary>
    public bool IsFlat => _isFlat;

    /// <summary>The choices kept in Next's preferences.</summary>
    public void Restore(bool seesThrough, bool isFlat)
    {
        _isFlat = isFlat;
        RestoreGround(seesThrough);
        Dirty();
    }

    protected override bool Stands => _wanted;
    protected override void CloseTheirs() => _wanted = false;

    internal void Want(bool on)
    {
        _wanted = on;
        Follow();
    }

    /// <summary>In each frame: open or not, as it is wanted.</summary>
    internal new void Follow() => base.Follow();

    /// <summary>The Modern UI goes.</summary>
    internal new void Leave()
    {
        _wanted = false;
        base.Leave();
        Pip?.Destroy();
        Pip = null;
    }

    protected override void Closed()
    {
        base.Closed();
        _wanted = false;
        Pip?.CloseOwn();
        Maps.GalaxyClosed();
    }

    protected override string Caption => "Galaxy Map";
    protected override string SearchFor => "Find a sector or system";
    protected override double Aside => 40;
    protected override string[] Help => _isFlat ? s_flatHelp : s_help;
    protected override string NoRoute => "Click a sector to plot a route to it.";

    private bool ReadPlan() => Plan.Read(Maps.Routes?.Galaxy, Client.Galaxy12A0);

    protected override void CollectNames(List<Found> names)
    {
        ReadPlan();
        foreach (var sector in Plan.Sectors) names.Add(new(sector.Id, false, sector.Name));
        foreach (var system in Plan.Systems) names.Add(new(system.Id, true, system.Name + " (system)"));
    }

    // Another galaxy lays the panel out anew by itself.
    protected override ulong NamesNow() => 0;

    protected override bool GoTo(Found match)
    {
        _found = match.System ? null : match.Id;
        _shown = (match.Id, match.System);
        if (PlaceOfFound() is { } at && IsInView(at)) return true;
        if (_isFlat) Plan.CentreOn(match.Id, match.System, false);
        else if (Pip?.FindPlace(match.Id, match.System) is { } place) Pip.GlideTo(place);
        return true;
    }

    protected override void ForgetFound()
    {
        (_found, _shown) = (null, default);
        base.ForgetFound();
    }

    protected override EnbUiPoint? PlaceOfFound()
    {
        if (_isFlat) return Plan.Find(_shown.Id, _shown.IsSystem) is { } box ? Plan.On(Content, box).Center : null;
        if (Pip is not { Active40: true } pip || pip.FindPlace(_shown.Id, _shown.IsSystem) is not { } place || pip.PlaceInPicture(place) is not { } at) return null;
        return new(Content.X + at.X * Content.Width, Content.Y + at.Y * Content.Height);
    }

    protected override void PlaceMap(in EnbPipPlace place)
    {
        var pip = Pip ??= new EnbGalaxyMapPip(Client);
        pip.Map54!.LeavesOut ??= id => Maps.Routes?.LeavesOut(id) ?? EnbNextGalaxy.BitOf(id) != 0;
        pip.PlaceOwn(in place);
        pip.OpenOwn();
    }

    protected override bool HasMore()
    {
        bool changed = ReadPlan();
        if (Pip is { Active40: true } pip)
        {
            pip.Map54!.Lit = _found ?? 0;
            if (Maps.Routes?.Galaxy is { } galaxy && galaxy.Met != _met)
            {
                _met = galaxy.Met;
                pip.Map54.BuildAgain();
            }

            pip.Step();
        }
        _hover = _isFlat && _inside ? Plan.Under(Content, Desk.Pointer) : null;
        return changed | _hover != _shownHover;
    }

    protected override void BuildMap(EnbUiRect content)
    {
        if (!_isFlat)
        {
            _shownHover = _hover;
            if (Pip is { Scene08: { } scene, Camera0C: { } camera }) SceneView(scene, camera, content, EnbMapPip.Polygons);
            return;
        }
        ReadPlan();
        Plan.LayOut(content.Width, content.Height);
        Plan.FitOnce();
        _hover = _shownHover = _inside ? Plan.Under(content, Desk.Pointer) : null;
        BuildPlan(content);
    }

    private void BuildPlan(EnbUiRect content)
    {
        double u = Unit, scale = Plan.Scale;
        // The letters go with the zoom, but can be read when all is seen; what does not fit is cut.
        double nameSize = Math.Clamp(11 * u * scale, 9 * u, 15 * u), headSize = Math.Clamp(12 * u * scale, 10 * u, 16 * u);
        var routes = Maps.Routes;
        var route = routes?.Route ?? [];
        var here = routes?.CurrentSector();
        // The lines lie under all of it: within a block they are seen through its ground.
        foreach (var (from, to) in Plan.Ways)
        {
            bool isLeg = false;
            for (int i = 1; i < route.Count; i++) isLeg |= (route[i - 1], route[i]) == (from, to) || (route[i], route[i - 1]) == (from, to);
            Stroke(Plan.On(content, Plan.Find(from, false)!.Value).Center, Plan.On(content, Plan.Find(to, false)!.Value).Center, (isLeg ? 3 : 1.4) * u,
                EnbModernIcons.Fill(isLeg ? new(1, .85f, .3f) : new(.5f, .65f, 1), (byte)(isLeg ? 255 : 150)), content);
        }

        foreach (var block in Plan.Blocks)
        {
            var r = Plan.On(content, block.Bounds);
            if (!r.Intersects(content)) continue;
            InPicture(EnbModernIcons.Fill(new(.04f, .07f, .16f), 150), r);
            Outline(r, new(.32f, .42f, .72f), 150, 1);
            Cut(Say(block.System.Name, new(r.X + EnbOwnGalaxyPlan.BlockPad * scale, r.Y, r.Width - 2 * EnbOwnGalaxyPlan.BlockPad * scale, EnbOwnGalaxyPlan.BlockHeader * scale), new(.72f, .8f, 1), headSize));
        }

        foreach (var (sector, bounds) in Plan.Boxes)
        {
            var r = Plan.On(content, bounds);
            if (!r.Intersects(content)) continue;
            var colour = sector.Colour;
            InPicture(EnbModernIcons.Fill(new(colour.R * .28f, colour.G * .28f, colour.B * .28f), 225), r);
            bool isHere = sector.Id == here, isFound = sector.Id == _found, isOnWay = route.Contains(sector.Id);
            Outline(r, isHere ? new(.4f, 1, .45f) : isFound ? new(.3f, 1, 1) : isOnWay ? new(1, .85f, .3f) : colour, 230, isHere || isFound || isOnWay ? 2 : 1);
            if (_hover == sector.Id) InPicture(EnbModernIcons.SlotHighlight((int)Math.Round(r.Width * Desk.Scale), (int)Math.Round(r.Height * Desk.Scale)), r);
            Cut(Say(sector.Name, new(r.X + 3 * u, r.Y, r.Width - 6 * u, r.Height), isHere ? new(.6f, 1, .6f) : Plain, nameSize, true));
        }
    }

    private void InPicture(EnbTextureImage picture, EnbUiRect at) => Cut(Picture(picture, at));

    // What reaches over the edge of the map is cut there; it lies on the same whole pixels as if it were not.
    private void Cut(EnbInterfaceTextElement? element)
    {
        if (element is null) return;
        var (r, map) = (element.Bounds, Content);
        if (r.X >= map.X && r.Y >= map.Y && r.Right <= map.Right && r.Bottom <= map.Bottom) return;
        double scale = Desk.Scale, wide = Math.Max(1, Math.Round(r.Width * scale)) / scale, high = Math.Max(1, Math.Round(r.Height * scale)) / scale;
        element.Bounds = new(Math.Round(r.X * scale) / scale, Math.Round(r.Bottom * scale) / scale - high, wide, high);
        element.Clip = map;
    }

    private void Outline(EnbUiRect r, EnbRgb colour, byte alpha, double thickness)
    {
        double edge = thickness / Desk.Scale;
        var rim = EnbModernIcons.Fill(colour, alpha);
        InPicture(rim, new(r.X, r.Y, r.Width, edge));
        InPicture(rim, new(r.X, r.Bottom - edge, r.Width, edge));
        InPicture(rim, new(r.X, r.Y, edge, r.Height));
        InPicture(rim, new(r.Right - edge, r.Y, edge, r.Height));
    }

    protected override void BuildFound(EnbNextRoutes? routes)
    {
        if (_found is not { } found) return;
        if (Maps.PlansRoutes && routes?.Destination != found)
        {
            Space(2);
            Press(PlanFound, 0, "Plot route to " + SectorName(routes, found), "Plot a route to the sector you found.");
        }
        WikiOf(routes, found, 2);
    }

    protected override void BuildChoices(EnbNextRoutes? routes)
    {
        Header("View");
        Choice(View, 0, "3D", !_isFlat, true, "The galaxy in 3D: drag to move it, Ctrl and drag to turn it, wheel to zoom.");
        Choice(View, 1, "Schematic", _isFlat, true, "Every sector laid out flat with its name and its gate connections.");
        SeeThroughChoice();
        Space(4);
        Press(Home, 0, "Centre on home sector", "Centre the map on the sector you are in.");
    }

    protected override void BuildDestination(EnbNextRoutes routes, uint destination) => WikiOf(routes, destination, 4);

    protected override bool Pressed(int part, int index)
    {
        switch (part)
        {
            case View:
                if (_isFlat == (index == 1)) return false;
                _isFlat = index == 1;
                Plan.Forget();
                ChoiceChanged?.Invoke();
                return true;
            case Home:
                if (!_isFlat) Pip?.GoHome(false);
                else if (Maps.Routes?.CurrentSector() is { } here) Plan.CentreOn(here, false, true);
                else Plan.Fit();
                return true;
            case PlanFound when _found is { } found:
                Maps.Routes?.Choose(found);
                return true;
            default: return false;
        }
    }

    // ---- the mouse on the map

    private EnbGalaxyMapGadget? Gadget => Pip?.Gadget38 as EnbGalaxyMapGadget;

    protected override void ShowMouse(bool isInside, EnbUiPoint at)
    {
        _inside = isInside && Content.Contains(at);
        if (Gadget is not { } gadget) return;
        if (isInside) gadget.HitTest((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
        else gadget.Inside49 = false;
    }

    protected override void Press(bool left) => Gadget?.Press(left);

    protected override void Drag(bool left, bool turns)
    {
        if (!_isFlat) Gadget?.Drag(left, turns);
        else if (Gadget?.Takes(left, out var way) == true)
        {
            if (left) Plan.Pan(-way.X * Content.Width, -way.Y * Content.Height);
            else Plan.Zoom(way.Y);
        }
    }

    protected override void LetGo(bool left)
    {
        if (Gadget is not { } gadget) return;
        bool clicks = !gadget.Drags48;
        if (!clicks || !_isFlat && !(left && Maps.PlansRoutes && Pip!.Map54!.Under.Sector is not null))
        {
            gadget.LetGo(left);
            return;
        }
        gadget.Forget();
        if (_isFlat && !left)
        {
            Plan.Fit();
            return;
        }
        if (!_isFlat) Maps.Routes?.Choose(Pip!.Map54!.Under.Sector!.Sector->HashId0C);
        else if (Maps.PlansRoutes && Plan.Under(Content, Desk.Pointer) is { } sector)
        {
            Maps.Routes?.Choose(sector);
            Desk.Sound?.Invoke("TextClick03.wav");
        }
    }

    protected override void ForgetMouse()
    {
        _inside = false;
        Gadget?.Forget();
    }

    protected override void Zoom(float way)
    {
        if (_isFlat) Plan.Zoom(way);
        else Pip?.Zoom(way);
        Dirty();
    }

    protected override int ZoomOf(in EnbInputEvent e) => Maps.ZoomOf(in e);
}
