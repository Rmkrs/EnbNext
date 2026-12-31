using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The galaxy map itself (0xC0 bytes, no vtable; galaxy_map_render.cpp 00B9E970, 007A6020..007A9B00): a part for each entry of the client's galaxy, what is under the mouse, and the
/// mark of the sector the player is in. The scene of the map (0053F390) makes one and deletes it. <para>Managed: it holds the parts, the scene, the camera and the mark, all counted. It is made
/// anew from the galaxy when that has another version, once a second at most; a frame without that allocates nothing. Not reached in retail: 007A6750, 007A7000, 007A6280, 007A6350 and 007A6420
/// (its parts' own destructors are in line).</para></summary>
public sealed unsafe class EnbGalaxyMapRender
{
    private const uint File = 0x00B9E970;
    private const uint NoGalaxy = 0x00B8CFD8, NoHome = 0x00B9E9AC, NoScene = 0x00B7960C, NoCamera = 0x00B78CB0, NoObject = 0x00B7200C, NoEntry = 0x00B9E9CC;
    /// <summary>00B9E93C.</summary>
    private const float Beside = 1.5f;
    /// <summary>00AF841C, and 00B05880 as a double.</summary>
    private const float Back = 25f;
    /// <summary>00AE7850, a double.</summary>
    private static readonly float Epsilon = BitConverter.Int32BitsToSingle(0x38D1B717);

    /// <summary>+0: the client's galaxy, not counted.</summary>
    private readonly EnbGalaxyMapClient* _galaxy00;
    /// <summary>+4: the hash of the sector the player is in.</summary>
    private uint _home04;
    /// <summary>+8: the mark of it, counted; it turns.</summary>
    private EnbRenderObjClass? _mark08;
    /// <summary>+0xC and +0x10: the scene and its camera while the map is open, counted.</summary>
    private EnbSimpleSceneClass? _scene0C;
    private EnbCameraClass? _camera10;
    /// <summary>+0x14 and +0x1C: the rectangle around all systems.</summary>
    private Vector2 _least14 = new(float.MaxValue), _most1C = new(-float.MaxValue);
    /// <summary>+0x24: the version of the galaxy that is shown; +0x28: not made anew before this time.</summary>
    private int _version24;
    private uint _next28;
    /// <summary>+0x2C, +0x44 and +0x5C: the parts by their hash.</summary>
    internal readonly EnbGalaxyMapPartTable<EnbGalaxyMapSystemPart> Systems2C = new();
    internal readonly EnbGalaxyMapPartTable<EnbGalaxyMapSectorPart> Sectors44 = new();
    internal readonly EnbGalaxyMapPartTable<EnbGalaxyMapGatePart> Gates5C = new();
    /// <summary>+0x74: the parts that turn, counted.</summary>
    internal readonly EnbStdVector<EnbGalaxyMapPart> Turning74 = new();
    /// <summary>+0x84: where on the plane z = 0 the mouse is.</summary>
    private Vector3 _point84;
    /// <summary>+0x90, +0x94 and +0x98: what is under the mouse, counted: a system and perhaps one of its sectors, or a gate.</summary>
    private EnbGalaxyMapSystemPart? _system90;
    private EnbGalaxyMapSectorPart? _sector94;
    private EnbGalaxyMapGatePart? _gate98;
    /// <summary>+0x9C: where the mouse was when it came onto the gate.</summary>
    private Vector3 _first9C;
    /// <summary>+0xA8..+0xB4: the middle of the whole map, and half of its longer side.</summary>
    private EnbSphereClass _whole;
    /// <summary>+0xB8: the largest system. +0xBC: no view is nearer than this: "SystemZoomMinRadius" of [Render].</summary>
    private float _largestB8 = 1f, _nearestBC = 10f;

    /// <summary>+0x14..+0x20: as far as the camera may go.</summary>
    public (Vector2 Least, Vector2 Most) Bounds => (_least14, _most1C);

    /// <summary>+0x90, +0x94, +0x98: what is under the mouse.</summary>
    internal (EnbGalaxyMapSystemPart? System, EnbGalaxyMapSectorPart? Sector, EnbGalaxyMapGatePart? Gate) Under => (_system90, _sector94, _gate98);

    /// <summary>+0xB4: half of the longer side of the whole map.</summary>
    public float Half => _whole.Radius;

    /// <summary>+0x84.</summary>
    internal Vector3 Point => _point84;

    /// <summary>+8.</summary>
    internal EnbRenderObjClass? Mark => _mark08;

    /// <summary>+0xB8.</summary>
    internal float Largest => _largestB8;

    /// <summary>007A6020(galaxy) (thunk 0040377E, RET 4; raw): empty until the first <see cref="Step"/>. No galaxy is asserted ("GalaxyMap" 00B8CF94, line 0x107).</summary>
    public EnbGalaxyMapRender(EnbGalaxyMapClient* galaxy)
    {
        _galaxy00 = galaxy;
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        if (galaxy == null) EnbRetailReport.ReportAssertionFailure(0x00B8CF94, File, 0x107);
        _mark08 = EnbW3DAssetManager.Instance!.CreateRenderObj("sm_sector_home");
        ReadNearest();
    }

    /// <summary>007A64F0 (thunk 00406762): what is under the mouse, then the parts: the gates, the sectors, the systems, each cleared before it is let go (007B0920, 007B0A90, 007B0C00).</summary>
    public void Destroy()
    {
        LetGo();
        ClearTurning();
        ClearAll(Gates5C);
        ClearAll(Sectors44);
        ClearAll(Systems2C);
        _version24 = 0;
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        _camera10?.ReleaseRef();
        _camera10 = null;
        _scene0C?.ReleaseRef();
        _scene0C = null;
        _mark08?.ReleaseRef();
        _mark08 = null;
    }

    private static void ClearAll<T>(EnbGalaxyMapPartTable<T> parts) where T : EnbGalaxyMapPart
    {
        for (var node = parts.First; node is not null;)
        {
            var next = parts.After(node);
            node.Part?.Clear();
            parts.Erase(node);
            node = next;
        }
    }

    // 007AF400 with begin and end
    private void ClearTurning()
    {
        foreach (var part in Turning74.AsSpan()) part.ReleaseRef();
        Turning74.Erase(0, Turning74.Count);
    }

    /// <summary>007A69D0 (thunk 004128AA; and in the constructor): "SystemZoomMinRadius" (00B9E944) of [Render] (00B7909C) in galaxy_map_c.ini; what is not there stays.</summary>
    private void ReadNearest()
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, "galaxy_map_c.ini");
        _nearestBC = ini.GetFloat("Render"u8, "SystemZoomMinRadius"u8, _nearestBC);
    }

    /// <summary>007A6A70 (thunk): the mouse is on something.</summary>
    public bool HasThingUnderMouse() => _system90 is not null || _sector94 is not null || _gate98 is not null;

    /// <summary>007A6AB0(scene, camera) (thunk 00403C3D, RET 8; raw): the map is open: every part into the scene. Neither may be missing ("!scene" 00B7960C, line 0x150; "!camera" 00B78CB0,
    /// line 0x151).</summary>
    public void Open(EnbSimpleSceneClass? scene, EnbCameraClass? camera)
    {
        if (scene is null || camera is null)
        {
            EnbRetailReport.ReportFailIfTriggered(scene is null ? NoScene : NoCamera, File, scene is null ? 0x150 : 0x151);
            return;
        }
        scene.AddRef();
        _scene0C?.ReleaseRef();
        _scene0C = scene;
        camera.AddRef();
        _camera10?.ReleaseRef();
        _camera10 = camera;
        for (var node = Systems2C.First; node is not null; node = Systems2C.After(node)) node.Part!.AddToScene(scene);
        for (var node = Sectors44.First; node is not null; node = Sectors44.After(node)) node.Part!.AddToScene(scene);
        for (var node = Gates5C.First; node is not null; node = Gates5C.After(node)) node.Part!.AddToScene(scene);
    }

    /// <summary>007A6DD0 (thunk 00407234; raw): the map is closed: the mark and the parts out of the scene, nothing under the mouse. Without its mark it is reported ("!HomeSectorRObj"
    /// 00B9E9AC, line 0x168) and stays as it is, as in retail.</summary>
    public void Close()
    {
        if (_mark08 is not { } mark)
        {
            EnbRetailReport.ReportFailIfTriggered(NoHome, File, 0x168);
            return;
        }
        if (mark.PeekScene() is not null) mark.RemoveFromScene();
        ShowUnder(LetGo());
        for (var node = Systems2C.First; node is not null; node = Systems2C.After(node)) node.Part!.RemoveFromScene();
        for (var node = Sectors44.First; node is not null; node = Sectors44.After(node)) node.Part!.RemoveFromScene();
        for (var node = Gates5C.First; node is not null; node = Gates5C.After(node)) node.Part!.RemoveFromScene();
        _scene0C?.ReleaseRef();
        _scene0C = null;
        _camera10?.ReleaseRef();
        _camera10 = null;
    }

    /// <summary>007A7070(anew) (thunk 00419303, RET 4; raw), once a frame: the parts are made anew when the galaxy has another version, at most once a second; true then. Else what turns turns, and
    /// the mark by a hundredth. With <paramref name="anew"/> at once, and with the file read again. No galaxy (line 0x184) and no mark (line 0x1A6) are reported.</summary>
    public bool Step(bool anew)
    {
        if (_galaxy00 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoGalaxy, File, 0x184);
            return false;
        }
        if (anew)
        {
            ReadNearest();
            _next28 = 0;
            _version24 = 0;
        }
        int version = _galaxy00->Version78;
        if (version != _version24 && _next28 < EnbTimerOrigin.GetMilliseconds())
        {
            Build();
            _version24 = version;
            _next28 = EnbTimerOrigin.GetMilliseconds() + 1000;
            SetHome(_home04);
            ShowUnder(true);
            return true;
        }
        for (int i = 0; i < Turning74.Count; i++) Turning74[i].Turn();
        if (_mark08 is not { } mark)
        {
            EnbRetailReport.ReportFailIfTriggered(NoHome, File, 0x1A6);
            return false;
        }
        mark.ValidateTransform();
        var transform = mark.Transform;
        EnbMatrix3D.ApplyRotationB(ref transform, 0.01f); // 00AF3F00, the same number as a double
        mark.SetTransform(transform);
        return false;
    }

    /// <summary>007A72C0(x, y) (thunk 0040B36B, RET 8; raw): the mouse is there in the picture, 0 to 1 from its top left. The place of it on the plane z = 0 (that of the camera when it looks along
    /// the plane), and what is there. No camera: reported ("!Camera" 00B92E20, line 0x1BE).</summary>
    public void SetMouse(float x, float y)
    {
        if (_camera10 is not { } camera)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B92E20, File, 0x1BE);
            return;
        }
        var seen = camera.UnProject(new Vector2(x + x - 1f, 0f - (y + y - 1f)));
        var from = EnbGalaxyLineRenderObj.PlaceOf(camera);
        var way = seen - from;
        if (!(MathF.Abs(way.Z) >= Epsilon)) _point84 = from;
        else
        {
            float along = (0f - from.Z) / way.Z;
            _point84 = new Vector3(way.X * along + from.X, way.Y * along + from.Y, way.Z * along + from.Z);
        }
        ShowUnder(FindUnder(camera));
    }

    /// <summary>007A7450 (thunk 004128FF): the mouse is not on the map.</summary>
    public void LeaveMouse() => ShowUnder(LetGo());

    // 007A9840, and in line in 007A6DD0, 007A7450 and 007A8B70: nothing is under the mouse; whether something was.
    private bool LetGo()
    {
        bool was = HasThingUnderMouse();
        _system90?.StopPulse();
        _system90?.ReleaseRef();
        _system90 = null;
        _sector94?.ReleaseRef();
        _sector94 = null;
        _gate98?.ReleaseRef();
        _gate98 = null;
        return was;
    }

    /// <summary>007A7560 (thunk 00418318; raw): a line from the camera through the point and as far again behind it. The system it hits nearest to the point, and of that the nearest sector; without a
    /// system the nearest gate between two systems, less than 1.5 beside it, but the one there was stays as long as it is that near. A camera less than 25 above the plane is taken 25 further
    /// back. A point exactly on a line is 0 beside it, which retail does not take for near. True when it is another thing than before.</summary>
    private bool FindUnder(EnbCameraClass camera)
    {
        bool other = false;
        camera.ValidateTransform();
        ref readonly var m = ref camera.Transform;
        var from = new Vector3(m.M14, m.M24, m.M34);
        if (!(MathF.Abs(from.Z) >= Back)) from = new Vector3(m.M13 * Back + from.X, m.M23 * Back + from.Y, m.M33 * Back + from.Z);
        var line = MakeLine(from, _point84);

        EnbGalaxyMapSystemPart? system = null;
        float nearest = float.MaxValue;
        for (var node = Systems2C.First; node is not null; node = Systems2C.After(node))
            if (IsNearer(node.Part!, line, ref nearest)) system = node.Part;
        if (system != _system90)
        {
            LetGo();
            system?.AddRef();
            _system90 = system;
            other = true;
        }
        if (system is not null)
        {
            EnbGalaxyMapSectorPart? sector = null;
            if (system.RenderObject is not EnbGalaxyMapRenderObj element) EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x50A);
            else
            {
                nearest = float.MaxValue; // 007B1270
                foreach (var part in system.Sectors1C.AsSpan())
                    if (IsNearer(part, line, ref nearest)) sector = part;
                element.SetPulse(true);
            }
            if (sector != _sector94)
            {
                other = true;
                sector?.AddRef();
                _sector94?.ReleaseRef();
                _sector94 = sector;
            }
            _gate98?.ReleaseRef();
            _gate98 = null;
            return other;
        }

        var point = new Vector2(_point84.X, _point84.Y);
        if (_gate98 is not null)
        {
            float beside = _gate98.DistanceTo(point);
            if (beside > 0f && !(beside >= Beside)) return other;
        }
        EnbGalaxyMapGatePart? gate = null;
        nearest = Beside;
        for (var node = Gates5C.First; node is not null; node = Gates5C.After(node))
        {
            if (node.Part!.IsWithin) continue;
            float beside = node.Part.DistanceTo(point);
            if (!(beside > 0f) || beside >= nearest) continue;
            nearest = beside;
            gate = node.Part;
        }
        if (_gate98 == gate) return other;
        gate?.AddRef();
        _gate98?.ReleaseRef();
        _gate98 = gate;
        _first9C = _point84;
        return true;
    }

    private bool IsNearer(EnbGalaxyMapPart part, in EnbLineSegClass line, ref float nearest)
    {
        if (!part.IsHit(line, out var place)) return false;
        float x = place.X - _point84.X, y = place.Y - _point84.Y, z = place.Z - _point84.Z;
        float square = x * x + z * z + y * y;
        if (!(nearest > square)) return false;
        nearest = square;
        return true;
    }

    // 007A7C60: a LineSegClass from the one point to as far again behind the other.
    private static EnbLineSegClass MakeLine(Vector3 from, Vector3 through)
    {
        var half = through - from;
        var to = new Vector3(half.X + half.X + from.X, from.Y + (half.Y + half.Y), from.Z + (half.Z + half.Z));
        var way = to - from;
        var direction = way;
        float square = way.X * way.X + way.Y * way.Y + way.Z * way.Z;
        if (square != 0f && !float.IsNaN(square))
        {
            float inverse = EnbCollisionMath.InvSqrt(square);
            direction = new Vector3(inverse * way.X, inverse * way.Y, inverse * way.Z);
        }
        return new EnbLineSegClass { P0 = from, P1 = to, Delta = way, Direction = direction, Length = MathF.Sqrt(square) };
    }

    /// <summary>007A7D70(other) (thunk 00404CB9, RET 4; raw): the map shows what is under the mouse: a sector alone with its gates; a system with all icons and the gates within it; a gate with
    /// the names of its two ends; or all, with the gates between the systems. The systems' names go for a sector. When it is the same thing as before, only the ends of a gate can change: the
    /// mouse goes along it, and the end it came nearer to gets the turned colour.</summary>
    private void ShowUnder(bool other)
    {
        ShowWhatIsUnder(other);
        // Next's own, below.
        if (other && _lit != 0 && !HasThingUnderMouse() && Find(Sectors44, _lit, out var lit)) lit!.SetShownColour(true);
    }

    /// <summary>Not in the original client: the sector that was found by its name has the colour of a chosen one as long as the mouse is on nothing; 0: none.</summary>
    internal uint Lit
    {
        get => _lit;
        set
        {
            if (_lit == value) return;
            _lit = value;
            ShowUnder(true);
        }
    }

    private uint _lit;

    /// <summary>Not in the original client: the sectors that the map of the Modern UI does not show, with their gates; null, as for the client's own window: none.</summary>
    internal Func<uint, bool>? LeavesOut;

    /// <summary>Not in the original client: they are others now; the next step makes the parts anew.</summary>
    internal void BuildAgain() => (_version24, _next28) = (0, 0);

    /// <summary>Not in the original client: all sectors of the system under the mouse are lit and have their names, as on the galaxy map of the Modern UI. In retail (007A7F32) only a sector under the mouse has.</summary>
    internal bool NamesSystems;

    private void ShowWhatIsUnder(bool other)
    {
        if (!other)
        {
            if (_gate98 is not { } gate) return;
            var to = PlaceOf(gate.Ends.To!);
            float now = Distance(_point84, to), before = Distance(_first9C, to);
            bool away = !(before >= now);
            if (away == gate.IsAway19) return;
            gate.IsAway19 = away;
            gate.Ends.To!.SetShownColour(!away);
            gate.Ends.From!.SetShownColour(away);
            return;
        }
        bool names = true;
        if (_sector94 is { } chosen)
        {
            for (var node = Sectors44.First; node is not null; node = Sectors44.After(node))
                if (node.Part != chosen) node.Part!.Show(false, false, false, false);
            chosen.Show(true, true, true, true);
            names = false;
        }
        else if (_system90 is { } system)
        {
            ShowAll(true, false);
            foreach (var sector in system.Sectors1C.AsSpan()) sector.Show(true, false, true, NamesSystems);
        }
        else if (_gate98 is { } gate)
        {
            ShowAll(false, false);
            gate.ShowEnds(_point84);
        }
        else ShowAll(true, true);
        for (var node = Systems2C.First; node is not null; node = Systems2C.After(node))
        {
            if (node.Part!.RenderObject is EnbGalaxyMapRenderObj element) element.ShowName(names);
            else EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x51A);
        }
    }

    private void ShowAll(bool shown, bool between)
    {
        for (var node = Sectors44.First; node is not null; node = Sectors44.After(node)) node.Part!.Show(shown, between, false, false);
    }

    private static float Distance(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
        return MathF.Sqrt(x * x + z * z + y * y);
    }

    // Without an object: reported (line 0x493), and 0, 0, 0 where retail takes what its stack holds.
    private static Vector3 PlaceOf(EnbGalaxyMapPart part)
    {
        if (part.RenderObject is { } obj) return EnbGalaxyLineRenderObj.PlaceOf(obj);
        EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x493);
        return default;
    }

    /// <summary>007A83D0(out, further) (thunk 0040476E, RET 8; raw): what the camera goes to: the system under the mouse, twice as far with <paramref name="further"/>; the end of the gate the mouse
    /// comes from, or with <paramref name="further"/> the whole gate; or the point under the mouse, or with <paramref name="further"/> the whole map. Never nearer than +0xBC. A system without
    /// an object is asserted (00B6F5E0, line 0x2D8) and the point is taken; the end of a gate without one is reported (line 0x2F1).</summary>
    public EnbSphereClass GetView(bool further)
    {
        EnbSphereClass view;
        if (_system90 is { } system)
        {
            if (system.RenderObject is { } obj) view = obj.GetBoundingSphere();
            else
            {
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x2D8);
                view = new EnbSphereClass { Center = _point84, Radius = _largestB8 };
            }
            if (!(view.Radius >= _nearestBC)) view.Radius = _nearestBC;
            if (further) view.Radius += view.Radius;
        }
        else if (_gate98 is { } gate)
        {
            if (further)
            {
                Vector3 from = PlaceOf(gate.Ends.From!), to = PlaceOf(gate.Ends.To!), way = from - to;
                view = new EnbSphereClass { Center = way * 0.5f + to, Radius = MathF.Sqrt(way.Z * way.Z + way.Y * way.Y + way.X * way.X) * 0.5f };
            }
            else
            {
                if ((gate.IsAway19 ? gate.Ends.From! : gate.Ends.To!).RenderObject is not { } obj)
                {
                    EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x2F1);
                    return default; // retail leaves the caller's as it is
                }
                view = obj.GetBoundingSphere();
                view.Radius = _largestB8;
            }
        }
        else view = further ? _whole : new EnbSphereClass { Center = _point84, Radius = _largestB8 };
        if (!(view.Radius >= _nearestBC)) view.Radius = _nearestBC;
        return view;
    }

    /// <summary>007A8770(hash) (thunk 004148DA, RET 4; raw): the player is in that sector: the mark goes there, in its colour turned over, and into the scene when the map is open. False without
    /// such a sector, and without the mark (line 0x31F).</summary>
    public bool SetHome(uint hash)
    {
        _home04 = hash;
        if (!EnbGalaxyMapSectorPart.Find(Sectors44, hash, out var sector)) return false;
        var place = PlaceOf(sector!);
        if (_scene0C is null) return true;
        if (_mark08 is not { } mark)
        {
            EnbRetailReport.ReportFailIfTriggered(NoHome, File, 0x31F);
            return false;
        }
        if (mark.PeekScene() is null) mark.AddToScene(_scene0C);
        mark.SetPosition(place);
        var colour = sector!.Colour(true);
        EnbEffectMaterials.SetEmissiveRecursive(mark, colour.X, colour.Y, colour.Z);
        return true;
    }

    /// <summary>007A89A0(out) (thunk 00415A19, RET 4; raw): the view of the system the player is in, which counts as the one under the mouse from then on, until the mouse moves (retail puts back
    /// what it has just written). The whole map, and false, when the sector is not on it.</summary>
    public bool GetHomeView(out EnbSphereClass view)
    {
        if (!EnbGalaxyMapSectorPart.Find(Sectors44, _home04, out var sector))
        {
            view = _whole;
            return false;
        }
        var system = sector!.System;
        system?.AddRef();
        _system90?.ReleaseRef();
        _system90 = system;
        view = GetView(false);
        return true;
    }

    /// <summary>007A8B70 (thunk 00410037; raw): the parts follow the galaxy. What it has no more goes; then a system, a sector and a gate for each entry, in the order of the client's own tables, not
    /// of the server: that order decides which of the systems, sectors and gates comes first in each list. A sector without its system and a gate without its two sectors is taken out again; one
    /// that is not in its table then is reported ("it == container.end()" 00B9E9CC, line 0x98).</summary>
    private void Build()
    {
        LetGo();
        ClearTurning();
        DropGone(Sectors44);
        DropGone(Systems2C);
        DropGone(Gates5C);
        ref var data = ref _galaxy00->Data;
        for (var node = data.Systems14.First; node != null; node = data.Systems14.After(node))
        {
            var entry = (EnbGalaxyMapSystem*)node->Value;
            if (Find(Systems2C, entry->HashId0C, out var part)) part!.ClearSectors();
            else Take(Systems2C, entry->HashId0C, new EnbGalaxyMapSystemPart(entry));
        }
        for (var node = data.Sectors2C.First; node != null; node = data.Sectors2C.After(node))
        {
            var entry = (EnbGalaxyMapSector*)node->Value;
            if (LeavesOut?.Invoke(entry->HashId0C) == true)
            {
                if (Find(Sectors44, entry->HashId0C, out var gone)) Drop(Sectors44, gone!);
                continue;
            }

            if (Find(Sectors44, entry->HashId0C, out var part)) part!.ClearGates();
            else part = Take(Sectors44, entry->HashId0C, new EnbGalaxyMapSectorPart(entry));
            if (!part!.JoinSystem(Systems2C, EnbGalaxyMapClient.Knows(_galaxy00, entry))) Drop(Sectors44, part);
            else if (part.Turns)
            {
                part.AddRef();
                Turning74.PushBack(part);
            }
        }
        for (var node = data.Gates44.First; node != null; node = data.Gates44.After(node))
        {
            var entry = (EnbGalaxyMapGate*)node->Value;
            uint hash = HashOf(&entry->Entry);
            if (!Find(Gates5C, hash, out var part)) part = Take(Gates5C, hash, new EnbGalaxyMapGatePart(entry));
            if (!part!.JoinSectors(Sectors44)) Drop(Gates5C, part);
        }
        Arrange();
    }

    private static bool Find<T>(EnbGalaxyMapPartTable<T> parts, uint hash, out T? part) where T : EnbGalaxyMapPart => EnbGalaxyMapSectorPart.Find(parts, hash, out part);

    private static uint HashOf(EnbGalaxyMapEntry* entry) => entry->Vt->GetHashId(entry);

    // A new part into its table, which counts it, and into the scene.
    private T Take<T>(EnbGalaxyMapPartTable<T> parts, uint hash, T part) where T : EnbGalaxyMapPart
    {
        parts.Set(hash, part);
        part.ReleaseRef();
        if (_scene0C is not null) part.AddToScene(_scene0C);
        return part;
    }

    // 007B1AB0 and 007B1FF0 of a sector, 007B1090 of a gate
    private static void Drop<T>(EnbGalaxyMapPartTable<T> parts, T part) where T : EnbGalaxyMapPart
    {
        var node = parts.Find(HashOf(part.Entry));
        if (node is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoEntry, File, 0x98);
            return;
        }
        part.Clear();
        parts.Erase(node);
    }

    // The parts whose entries are in the galaxy no more.
    private static void DropGone<T>(EnbGalaxyMapPartTable<T> parts) where T : EnbGalaxyMapPart
    {
        for (var node = parts.First; node is not null;)
        {
            var next = parts.After(node);
            if (node.Part!.Entry->Id08 == EnbGalaxyMapEntry.NotInMap)
            {
                node.Part.Clear();
                parts.Erase(node);
            }
            node = next;
        }
    }

    /// <summary>007A9500 (thunk 00404647; raw): every system to its place, with its sectors; the rectangle around them all (007A97A0) and the whole map from it; then the lines of the gates. Of a map
    /// without a system the middle is 0, 0, 0, as in retail, whose x87 does not run over there.</summary>
    private void Arrange()
    {
        _least14 = new Vector2(float.MaxValue);
        _most1C = new Vector2(-float.MaxValue);
        _largestB8 = 1f;
        for (var node = Systems2C.First; node is not null; node = Systems2C.After(node))
        {
            var sphere = node.Part!.Place(_galaxy00);
            Include(sphere);
            if (sphere.Radius > _largestB8) _largestB8 = sphere.Radius;
        }
        float x = _most1C.X * 0.5f - _least14.X * 0.5f, y = _most1C.Y * 0.5f - _least14.Y * 0.5f;
        _whole = new EnbSphereClass { Center = new Vector3(x + _least14.X, y + _least14.Y, 0f), Radius = x > y ? x : y };
        var ini = EnbRenderStateListStore.ReadIni(EnbGameFiles.Factory, "galaxy_map_c.ini") ?? EnbNext.Assets.EnbRetailIniDocument.Parse("");
        for (var node = Gates5C.First; node is not null; node = Gates5C.After(node)) node.Part!.MakeLine(ini);
    }

    // 007A97A0(sphere) (thunk 004018D4, RET 4; raw)
    private void Include(in EnbSphereClass sphere)
    {
        float value = sphere.Center.X - sphere.Radius - _nearestBC;
        if (!(value >= _least14.X)) _least14.X = value;
        value = sphere.Center.X + sphere.Radius + _nearestBC;
        if (value > _most1C.X) _most1C.X = value;
        value = sphere.Center.Y - sphere.Radius - _nearestBC;
        if (!(value >= _least14.Y)) _least14.Y = value;
        value = sphere.Center.Y + sphere.Radius + _nearestBC;
        if (value > _most1C.Y) _most1C.Y = value;
    }
}
