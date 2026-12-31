using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What stands on the galaxy map for an entry of the galaxy (galaxy_map_render.cpp 00B9E970; tables 00B0593C, 00B0588C and 00B058B8 of the bases): its render object at +8, in a scene or
/// not. The parts hold one another, so the map calls <see cref="Clear"/> before it lets them go.</summary>
public abstract unsafe class EnbGalaxyMapPart : EnbRefCountClass
{
    /// <summary>A name for messages: a listing of all its fields would go round in circles between the parts.</summary>
    public override string ToString() => GetType().Name;

    /// <summary>00B9E970 galaxy_map_render.cpp and 00B9E9F4, its header; 00B7200C "!robj".</summary>
    protected const uint File = 0x00B9E970, HeaderFile = 0x00B9E9F4, NoObject = 0x00B7200C;
    /// <summary>00AE7840.</summary>
    protected static readonly float Epsilon = BitConverter.Int32BitsToSingle(0x38D1B717);

    /// <summary>+8.</summary>
    protected EnbRenderObjClass? Object08;
    /// <summary>+0xC: how large the object was made.</summary>
    private Vector3 _scale0C = Vector3.One;

    /// <summary>vt+0xC (007A9BB0, 007AA400): the render object, not counted.</summary>
    public EnbRenderObjClass? RenderObject => Object08;

    /// <summary>vt+0x10: the entry it shows, not counted (retail counts it for the caller).</summary>
    public abstract EnbGalaxyMapEntry* Entry { get; }

    /// <summary>vt+0x14 (007A9B60; 007AB320 of a sector): it turns with each frame.</summary>
    public virtual bool Turns => false;

    /// <summary>vt+0x18 007A9B80: only what turns has a step; the others are reported (00B6F5E0, line 0xC2).</summary>
    public virtual void Turn() => EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, HeaderFile, 0xC2);

    /// <summary>vt+0x1C 007A9940(scene) (RET 4): into the scene; one that is in one already is not. No scene: reported ("!scene" 00B7960C, line 0x422).</summary>
    public virtual bool AddToScene(IEnbSceneClass? scene)
    {
        if (scene is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7960C, File, 0x422);
            return false;
        }
        if (Object08 is null || Object08.PeekScene() is not null) return false;
        Object08.AddToScene(scene);
        return true;
    }

    /// <summary>vt+0x20 007A99B0: out of its scene, which is answered.</summary>
    public virtual IEnbSceneClass? RemoveFromScene()
    {
        var scene = Object08?.PeekScene();
        if (scene is not null) Object08!.RemoveFromScene();
        return scene;
    }

    /// <summary>vt+8 (007A9CE0, 007AA3C0): out of the scene, and all it holds let go.</summary>
    public virtual void Clear()
    {
        RemoveFromScene();
        Object08?.ReleaseRef();
        Object08 = null;
    }

    /// <summary>007A9C00 and 007AA300.</summary>
    protected override void Destruct() => Clear();

    /// <summary>007A9EA0(object) (thunk 0040A682, RET 4; raw): another render object, with materials of its own (00496AE0), in the scene the old one was in.</summary>
    protected void SetObject(EnbRenderObjClass? value)
    {
        var scene = RemoveFromScene();
        value?.AddRef();
        Object08?.ReleaseRef();
        Object08 = value;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(value, true);
        if (scene is not null) AddToScene(scene);
    }

    /// <summary>007A9F80(scale) (thunk 0040CF40, RET 4; raw): so large, whatever it was. No object (00B72E5C, line 0x478) and a side below 0.0001 or no number (00B9EA6C, 00B9EA4C, 00B9EA2C;
    /// lines 0x47B, 0x47C, 0x47D) are reported and change nothing.</summary>
    public void SetScale(Vector3 scale)
    {
        uint wrong = 0;
        int line = 0;
        if (Object08 is null) (wrong, line) = (0x00B72E5C, 0x478);
        else if (!(scale.X >= Epsilon)) (wrong, line) = (0x00B9EA6C, 0x47B);
        else if (!(scale.Y >= Epsilon)) (wrong, line) = (0x00B9EA4C, 0x47C);
        else if (!(scale.Z >= Epsilon)) (wrong, line) = (0x00B9EA2C, 0x47D);
        if (line != 0)
        {
            EnbRetailReport.ReportFailIfTriggered(wrong, File, line);
            return;
        }
        if (_scale0C == scale) return;
        Object08!.Scale(scale.X / _scale0C.X, scale.Y / _scale0C.Y, scale.Z / _scale0C.Z);
        _scale0C = scale;
    }

    /// <summary>007A99F0(line, place) (RET 8; raw): the line meets its sphere and then its box; where it meets the box.</summary>
    public bool IsHit(in EnbLineSegClass line, out Vector3 place)
    {
        place = default;
        if (Object08 is not { } obj) return false;
        var result = new EnbCastResultStruct { Fraction = 1f };
        if (!EnbCollisionMath.CastLineSphere(line, obj.GetBoundingSphere(), ref result)) return false;
        result = new EnbCastResultStruct { Fraction = 1f, ComputeContactPoint = true };
        ref readonly var box = ref obj.GetBoundingBox();
        if (!EnbCollisionMath.CastLineAABox(line, box.Center, box.Extent, ref result)) return false;
        place = result.ContactPoint;
        return true;
    }

    /// <summary>007A8350(colour) (thunk 0041224C, RET 4; raw): the colour of a name, and what it starts from; how much of it shows stays.</summary>
    protected static void SetColour(EnbInterfaceTextElementRenderObj name, Vector3 colour)
    {
        name.Colour494 = new Vector4(colour, name.Colour494.W);
        name.Colour4A4 = name.Colour494;
    }
}

/// <summary>A system on the galaxy map (0x30 bytes, vtable 00B058E4).</summary>
public sealed unsafe class EnbGalaxyMapSystemPart : EnbGalaxyMapPart
{
    /// <summary>+0x18, counted.</summary>
    private EnbGalaxyMapSystem* _system18;
    /// <summary>+0x1C: its sectors, counted.</summary>
    internal readonly EnbStdVector<EnbGalaxyMapSectorPart> Sectors1C = new();

    /// <summary>007AA420(system) (thunk, RET 4; raw).</summary>
    public EnbGalaxyMapSystemPart(EnbGalaxyMapSystem* system)
    {
        _system18 = system;
        EnbHeapRefCountClass.AddRef(&system->Entry.Base);
        var element = new EnbGalaxyMapRenderObj(system);
        SetObject(element);
        element.ReleaseRef();
    }

    /// <inheritdoc/>
    public override EnbGalaxyMapEntry* Entry => (EnbGalaxyMapEntry*)_system18; // 007AA600

    /// <summary>+0x18: the system.</summary>
    public EnbGalaxyMapSystem* System => _system18;

    /// <summary>007AA7E0 (and in 007AA660).</summary>
    public override void Clear()
    {
        base.Clear();
        ClearSectors();
        if (_system18 != null) EnbHeapRefCountClass.ReleaseRef(&_system18->Entry.Base);
        _system18 = null;
    }

    /// <summary>007AE610 (thunk 00417F5D): its sectors are let go; the map gives them to it anew.</summary>
    internal void ClearSectors()
    {
        foreach (var sector in Sectors1C.AsSpan()) sector.ReleaseRef();
        Sectors1C.Erase(0, Sectors1C.Count);
    }

    /// <summary>007AAB60(galaxy) (thunk, RET 4; raw): it and its sectors to their places, and its icon around them; the sphere of that. No object (line 0x4DD) and no galaxy (00B7939C,
    /// line 0x4DE) are reported and answer an empty sphere (00BE8708).</summary>
    public EnbSphereClass Place(EnbGalaxyMapClient* galaxy)
    {
        if (Object08 is not EnbGalaxyMapRenderObj element)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x4DD);
            return default;
        }
        if (galaxy == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7939C, File, 0x4DE);
            return default;
        }
        var place = EnbGalaxyMapClient.PlaceOfSystem(galaxy, _system18->Position2C * _system18->Scale38);
        element.SetPosition(place);
        EnbHeapVector<Vector3> places = default;
        places.Construct();
        foreach (var sector in Sectors1C.AsSpan()) places.Append(sector.Place(galaxy, place));
        element.Span(places.Entries);
        places.Destruct();
        return element.GetBoundingSphere();
    }

    /// <summary>007AAE90 (thunk; raw): its icon no longer pulses. No object is reported (line 0x513).</summary>
    public void StopPulse()
    {
        if (Object08 is EnbGalaxyMapRenderObj element) element.SetPulse(false);
        else EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x513);
    }
}

/// <summary>A sector on the galaxy map (0x3C bytes, vtable 00B05910): its icon, a dot in the middle of it that does not turn, and its name. A sector whose type is none of the client's is reported
/// and has none of the three, as in retail, which then reads through null pointers; here nothing is done with them.</summary>
public sealed unsafe class EnbGalaxyMapSectorPart : EnbGalaxyMapPart
{
    /// <summary>+0x18, counted.</summary>
    private EnbGalaxyMapSector* _sector18;
    /// <summary>+0x1C: the gates that begin in it, counted.</summary>
    internal readonly EnbStdVector<EnbGalaxyMapGatePart> Gates1C = new();
    /// <summary>+0x2C, counted.</summary>
    private EnbGalaxyMapSystemPart? _system2C;
    /// <summary>+0x30 and +0x34, counted.</summary>
    private EnbInterfaceTextElementRenderObj? _name30;
    private EnbRenderObjClass? _dot34;
    /// <summary>+0x38: a planet.</summary>
    private readonly bool _turns38;
    /// <summary>+0x39: it has the colour of its system.</summary>
    private bool _coloured39;

    /// <summary>007AAF20(sector) (thunk, RET 4; raw): "sm_sector" for the types 6 and 11, "sm_planet" one and a half times as large for 7 and 8; another type is reported (00B6F5E0, line
    /// 0x53C). The dot "sm_dot", a quarter as large; the name a tenth as large on the level 9.</summary>
    public EnbGalaxyMapSectorPart(EnbGalaxyMapSector* sector)
    {
        _sector18 = sector;
        EnbHeapRefCountClass.AddRef(&sector->Entry.Base);
        string icon;
        switch (sector->Type24)
        {
            case 6 or 0xB:
                icon = "sm_sector";
                break;
            case 7 or 8:
                icon = "sm_planet";
                _turns38 = true;
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x53C);
                return;
        }
        var assets = EnbW3DAssetManager.Instance!;
        var made = assets.CreateRenderObj(icon);
        SetObject(made);
        made?.ReleaseRef();
        if (_turns38) SetScale(new Vector3(1.5f));
        _dot34 = assets.CreateRenderObj("sm_dot");
        _dot34?.Scale(0.25f);
        _name30 = new EnbInterfaceTextElementRenderObj("GALAXY_MAP_SECTOR_NAME\0"u8, null, null);
        _name30.SetTextWidgetText(new ReadOnlySpan<byte>(sector->Name14.CStr(), (int)sector->Name14.Length + 1), 0);
        _name30.SetTextScale(0.1f);
        _name30.SetStaticSortLevel(9); // 00B9E934
        _name30.Field450 = 2;
        _name30.SetScreenBounds(unchecked((int)0xFF000001), 0xFFFFFF, 0xFFFFFF, unchecked((int)0xFF000001));
    }

    /// <inheritdoc/>
    public override EnbGalaxyMapEntry* Entry => (EnbGalaxyMapEntry*)_sector18; // 007AB340

    /// <summary>+0x18: the sector.</summary>
    public EnbGalaxyMapSector* Sector => _sector18;

    /// <summary>+0x2C: its system, once it has been given to one.</summary>
    public EnbGalaxyMapSystemPart? System => _system2C;

    /// <summary>+0x30: its name.</summary>
    public EnbInterfaceTextElementRenderObj? Name => _name30;

    /// <summary>+0x34: the dot.</summary>
    internal EnbRenderObjClass? Dot => _dot34;

    /// <inheritdoc/>
    public override bool Turns => _turns38;

    /// <summary>007AB5B0 (and in 007AB3A0).</summary>
    public override void Clear()
    {
        base.Clear();
        _dot34?.ReleaseRef();
        _dot34 = null;
        _name30?.ReleaseRef();
        _name30 = null;
        _system2C?.ReleaseRef();
        _system2C = null;
        ClearGates();
        if (_sector18 != null) EnbHeapRefCountClass.ReleaseRef(&_sector18->Entry.Base);
        _sector18 = null;
    }

    /// <summary>007AE750 (thunk 00413020): the gates that begin in it are let go; the map gives them to it anew.</summary>
    internal void ClearGates()
    {
        foreach (var gate in Gates1C.AsSpan()) gate.ReleaseRef();
        Gates1C.Erase(0, Gates1C.Count);
    }

    /// <summary>007ABA70, 007AA110 and 007A8350, as 007A7D70 and 007AD850 call them for the ends of a gate: its icon and its name in its colour.</summary>
    internal void SetShownColour(bool turnedOver)
    {
        var colour = Colour(turnedOver);
        EnbEffectMaterials.SetEmissiveRecursive(Object08, colour.X, colour.Y, colour.Z);
        if (_name30 is not null) SetColour(_name30, colour);
    }

    /// <summary>007AB6D0(systems, coloured) (thunk, RET 8; raw): it finds its system, joins its sectors and has its colour. False without one; an entry without a system is reported
    /// ("!result" 00B9E9C0, line 0x7C).</summary>
    public bool JoinSystem(EnbGalaxyMapPartTable<EnbGalaxyMapSystemPart> systems, bool coloured)
    {
        _coloured39 = coloured;
        if (!Find(systems, _sector18->SystemHashId10, out var system)) return false;
        system!.AddRef();
        _system2C?.ReleaseRef();
        _system2C = system;
        AddRef();
        system.Sectors1C.PushBack(this);
        var colour = Colour(false);
        EnbEffectMaterials.SetEmissiveRecursive(Object08, colour.X, colour.Y, colour.Z);
        return true;
    }

    /// <summary>007B1DE0 and 007B1E50, with the test both callers make.</summary>
    internal static bool Find<T>(EnbGalaxyMapPartTable<T> parts, uint hash, out T? part) where T : EnbGalaxyMapPart
    {
        var node = parts.Find(hash);
        part = node?.Part;
        if (node is null) return false;
        if (part is not null) return true;
        EnbRetailReport.ReportFailIfTriggered(0x00B9E9C0, File, 0x7C);
        return false;
    }

    /// <summary>007AB8B0(galaxy, the place of its system, its own from there) (thunk, RET 0xC; raw): the icon, the dot and the name to their places; the icon is turned by a twenty-fourth, the
    /// name stands 1 above and 2 in front. No object: reported (line 0x581).</summary>
    internal Vector3 Place(EnbGalaxyMapClient* galaxy, Vector3 system)
    {
        if (Object08 is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x581);
            return default;
        }
        var own = EnbGalaxyMapClient.PlaceOfSector(galaxy, _sector18->Position28);
        var place = own + system;
        double angle = BitConverter.Int64BitsToDouble(0x3FD0C15240000000); // 00B05968
        float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
        obj.SetTransform(new EnbMatrix3D
        {
            M11 = cos, M12 = 0f - sin, M14 = place.X,
            M21 = sin, M22 = cos, M24 = place.Y,
            M33 = 1f, M34 = place.Z,
        });
        _dot34?.SetPosition(place);
        _name30?.SetPosition(new Vector3(place.X, place.Y + 1f, 2f));
        return own;
    }

    /// <summary>007ABA70(out, turned over) (thunk 00405457, RET 8; raw): grey (0.35), or the colour of its system a fifth nearer to white; turned over, what is missing to white. A system
    /// that has been cleared is reported (00B9EAC8, line 0x5A1).</summary>
    public Vector3 Colour(bool turnedOver)
    {
        var colour = new Vector3(0.35f);
        if (_coloured39 && _system2C is { } part)
        {
            var system = part.System;
            if (system == null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B9EAC8, File, 0x5A1);
                return colour;
            }
            colour = system->Colour20;
            colour = new Vector3((1f - colour.X) * 0.2f + colour.X, (1f - colour.Y) * 0.2f + colour.Y, (1f - colour.Z) * 0.2f + colour.Z);
        }
        return turnedOver ? Vector3.One - colour : colour;
    }

    /// <inheritdoc/>
    public override bool AddToScene(IEnbSceneClass? scene) // 007ABB80
    {
        if (!base.AddToScene(scene)) return false;
        _dot34?.AddToScene(scene!);
        return true;
    }

    /// <inheritdoc/>
    public override IEnbSceneClass? RemoveFromScene() // 007ABC10
    {
        var scene = base.RemoveFromScene();
        if (scene is not null) _dot34?.RemoveFromScene();
        return scene;
    }

    /// <summary>vt+0x18 007ABC60 (raw): a hundredth further around itself. No object: reported (line 0x5CD).</summary>
    public override void Turn()
    {
        if (Object08 is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x5CD);
            return;
        }
        obj.ValidateTransform();
        var transform = obj.Transform;
        EnbMatrix3D.ApplyRotationB(ref transform, 0.01f); // 00AF3F00, the same number as a double
        obj.SetTransform(transform);
    }

    /// <summary>007AC130(shown, gates between systems, gates within one, chosen) (thunk, RET 0x10; raw): the icon is shown or not, and has its colour, turned over when it is the chosen one, as
    /// its name. The gates that begin here show or not (<see cref="EnbGalaxyMapGatePart.Show"/>). The name of the chosen one comes up where the widest gap between its gates is: 2 away, to
    /// the left or the right, whichever way it can be read; above it when it has no gates. The name of another one goes. No object: reported (line 0x5EC).</summary>
    public void Show(bool shown, bool between, bool within, bool chosen)
    {
        if (Object08 is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x5EC);
            return;
        }
        var name = _name30!;
        obj.SetHidden(!shown);
        var colour = Colour(chosen);
        EnbEffectMaterials.SetEmissiveRecursive(obj, colour.X, colour.Y, colour.Z); // 007AA110
        SetColour(name, colour);
        EnbHeapVector<float> angles = default;
        angles.Construct();
        foreach (var gate in Gates1C.AsSpan())
        {
            float angle = gate.Show(between, within, chosen);
            if (chosen) angles.Append(angle);
        }
        if (chosen)
        {
            PlaceName(obj, name, ref angles);
            name.RestartText(0);
            if (name.PeekScene() is null && obj.PeekScene() is { } scene) name.AddToScene(scene);
        }
        else if (name.PeekScene() is not null) name.RestartText(2);
        angles.Destruct();
    }

    private static void PlaceName(EnbRenderObjClass obj, EnbInterfaceTextElementRenderObj name, ref EnbHeapVector<float> angles)
    {
        const float Turn = 2f * MathF.PI; // 00AE9B28
        var place = EnbGalaxyLineRenderObj.PlaceOf(obj);
        if (angles.Count == 0)
        {
            name.SetTransform(EnbMatrix3D.Identity with { M14 = place.X, M24 = 2f + place.Y, M34 = place.Z });
            name.Style.Dword2C = 2;
            name.Style.Dword30 = 0;
            return;
        }
        angles.Entries.Sort(); // 007B2240
        // Around the circle: from the last one a turn back to the first one a turn on.
        float before = angles[angles.Count - 1] - Turn, after = angles[0] + Turn;
        angles.Append(after);
        float widest = 0f, from = before;
        foreach (float angle in angles.Entries)
        {
            float gap = angle - before;
            if (!(widest >= gap)) (widest, from) = (gap, before);
            before = angle;
        }
        float middle = widest * 0.5f + from;
        if (middle >= MathF.PI) middle -= Turn;
        if (!(middle >= -MathF.PI))
        {
            middle += Turn;
            if (!(middle >= -MathF.PI)) middle = -MathF.PI;
        }
        if (middle > MathF.PI) middle = MathF.PI;
        float away = 2f;
        int side = 3;
        if (MathF.Abs(middle) > MathF.PI / 2f) // 00AEEA60, the same number as a double
        {
            middle -= MathF.PI;
            (away, side) = (-2f, 4);
        }
        float cos = (float)Math.Cos(middle), sin = (float)Math.Sin(middle);
        name.Style.Dword2C = 0;
        name.Style.Dword30 = side;
        name.SetTransform(new EnbMatrix3D
        {
            M11 = cos, M12 = 0f - sin, M14 = cos * away + place.X,
            M21 = sin, M22 = cos, M24 = sin * away + place.Y,
            M33 = 1f, M34 = place.Z,
        });
    }
}

/// <summary>The way between two sectors on the galaxy map (0x1C bytes, vtable 00B05974 over 00B058B8): a line.</summary>
public sealed unsafe class EnbGalaxyMapGatePart : EnbGalaxyMapPart
{
    /// <summary>00B9E93C: how far beside the box around a line it is still asked for.</summary>
    private const float Beside = 1.5f;

    /// <summary>+0xC, counted.</summary>
    private EnbGalaxyMapGate* _gate0C;
    /// <summary>+0x10 and +0x14, counted.</summary>
    private EnbGalaxyMapSectorPart? _from10, _to14;
    /// <summary>+0x18: both are of one system.</summary>
    private bool _within18;

    /// <summary>+0x18.</summary>
    internal bool IsWithin => _within18;

    /// <summary>+0x19: the mouse has gone from its second end towards the first since it came onto the line (007A7D70 of the map).</summary>
    internal bool IsAway19;

    /// <summary>007AC870(gate) (thunk, RET 4).</summary>
    public EnbGalaxyMapGatePart(EnbGalaxyMapGate* gate)
    {
        Object08 = new EnbGalaxyLineRenderObj();
        _gate0C = gate;
        EnbHeapRefCountClass.AddRef(&gate->Entry.Base);
    }

    /// <inheritdoc/>
    public override EnbGalaxyMapEntry* Entry => (EnbGalaxyMapEntry*)_gate0C; // 007AC9A0

    /// <summary>+0x10 and +0x14: the two sectors, once it has found them.</summary>
    public (EnbGalaxyMapSectorPart? From, EnbGalaxyMapSectorPart? To) Ends => (_from10, _to14);

    /// <summary>007ACB20 (and in 007ACA00).</summary>
    public override void Clear()
    {
        base.Clear();
        _from10?.ReleaseRef();
        _from10 = null;
        _to14?.ReleaseRef();
        _to14 = null;
        if (_gate0C != null) EnbHeapRefCountClass.ReleaseRef(&_gate0C->Entry.Base);
        _gate0C = null;
    }

    /// <summary>007ACBB0(sectors) (thunk, RET 4; raw): it finds its two sectors and joins the gates of the first. False, with neither, when one is not there.</summary>
    public bool JoinSectors(EnbGalaxyMapPartTable<EnbGalaxyMapSectorPart> sectors)
    {
        _from10?.ReleaseRef();
        _from10 = null;
        _to14?.ReleaseRef();
        _to14 = null;
        if (!EnbGalaxyMapSectorPart.Find(sectors, _gate0C->SectorHashId0C, out var from) || !EnbGalaxyMapSectorPart.Find(sectors, _gate0C->SectorHashId10, out var to)) return false;
        from!.AddRef();
        _from10 = from;
        to!.AddRef();
        _to14 = to;
        AddRef();
        from.Gates1C.PushBack(this);
        return true;
    }

    /// <summary>007ACEF0(ini) (thunk, RET 4; raw): the line from the one to the other, as [IntraGateLine] (within a system) or [InterGateLine] of the file has it, in the colour of the second
    /// sector, turned over within a system. Without its sectors: reported ("!From" 00B9EAF8, line 0x693; 00B9EAF4, line 0x694).</summary>
    public void MakeLine(EnbNext.Assets.EnbRetailIniDocument ini)
    {
        if (_from10 is null || _to14 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(_from10 is null ? 0x00B9EAF8u : 0x00B9EAF4u, File, _from10 is null ? 0x693 : 0x694);
            return;
        }
        _within18 = _from10.Sector->SystemHashId10 == _to14.Sector->SystemHashId10;
        (Object08 as EnbGalaxyLineRenderObj)?.Initialize(ini, _within18 ? "IntraGateLine" : "InterGateLine", _to14.Colour(_within18), _from10.RenderObject, _to14.RenderObject);
    }

    /// <summary>007AD090(between, within, chosen) (thunk, RET 0xC; raw): the line comes or goes, by its kind. Of a chosen sector: the name of the sector at its end comes up along the line, 2
    /// away from the first sector, to be read from the left, and the way the line goes is answered (0 otherwise). Else that name goes. No line: reported (00B8FD04, line 0x6AC). Two
    /// sectors without objects are reported (line 0x493), and 0, 0, 0 is taken for their places, where retail takes what its stack holds.</summary>
    internal float Show(bool between, bool within, bool chosen)
    {
        if (Object08 is not EnbGalaxyLineRenderObj line)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8FD04, File, 0x6AC);
            return 0f;
        }
        line.FadesOutF4 = !(_within18 ? within : between);
        if (_to14!.Name is not { } name) return 0f;
        if (!chosen)
        {
            name.RestartText(2);
            return 0f;
        }
        Vector3 from = PlaceOf(_from10!), way = PlaceOf(_to14) - from;
        float square = way.X * way.X + way.Y * way.Y + way.Z * way.Z, x = way.X, y = way.Y;
        if (square != 0f && !float.IsNaN(square))
        {
            float inverse = EnbCollisionMath.InvSqrt(square);
            (x, y) = (x * inverse, y * inverse);
        }
        var transform = new EnbMatrix3D
        {
            M11 = x, M12 = 0f - y, M14 = from.X,
            M21 = y, M22 = x, M24 = from.Y,
            M33 = 1f, M34 = from.Z,
        };
        double heading = Math.Atan2(transform.M21, transform.M11); // 008C26B0
        float away = 2f;
        name.Style.Dword2C = 0;
        name.Style.Dword30 = 3;
        if (Math.Abs(heading) > MathF.PI / 2f)
        {
            EnbMatrix3D.ApplyRotationB(ref transform, MathF.PI); // 00AFE200, the same number as a double
            away = -2f;
            name.Style.Dword30 = 4;
        }
        transform.M14 = transform.M11 * away + transform.M14; // 00711450, or in line
        transform.M24 = transform.M21 * away + transform.M24;
        transform.M34 = transform.M31 * away + transform.M34;
        name.SetTransform(transform);
        SetColour(name, _to14.Colour(false));
        if (name.PeekScene() is null && line.PeekScene() is { } scene) name.AddToScene(scene);
        name.RestartText(0);
        return (float)heading;
    }

    /// <summary>007AD850(point) (thunk 00406CD5, RET 4; raw): the mouse is on it, there: the line shows, and the one back; its two ends have their colours, the one the mouse goes to turned over;
    /// and both names come up along the line where the mouse is, beside one another, to be read from the left: the second end's to its side. No line (line 0x744) and an end without a name
    /// (00B9EB10, line 0x775; 00B9EB00, line 0x778) are reported.</summary>
    internal void ShowEnds(Vector3 point)
    {
        if (Object08 is not EnbGalaxyLineRenderObj line)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8FD04, File, 0x744);
            return;
        }
        EnbGalaxyMapSectorPart from = _from10!, to = _to14!;
        from.SetShownColour(IsAway19);
        to.SetShownColour(!IsAway19);
        line.FadesOutF4 = false;
        foreach (var gate in to.Gates1C.AsSpan())
            if (gate._to14 == from)
            {
                if (gate.Object08 is EnbGalaxyLineRenderObj back) back.FadesOutF4 = false;
                break;
            }

        Vector3 a = PlaceOf(from), b = PlaceOf(to), way = b - a;
        float x = way.X, y = way.Y, square = x * x + y * y + way.Z * way.Z;
        if (square != 0f && !float.IsNaN(square))
        {
            float inverse = EnbCollisionMath.InvSqrt(square);
            (x, y) = (x * inverse, y * inverse);
        }
        var transform = new EnbMatrix3D
        {
            M11 = x, M12 = 0f - y, M14 = point.X,
            M21 = y, M22 = x, M24 = point.Y,
            M33 = 1f, M34 = point.Z,
        };
        // Onto the line: as far as the point is beside it, to the side it is not on.
        float dx = a.X - b.X, dy = a.Y - b.Y, length = MathF.Sqrt(dx * dx + dy * dy), beside;
        if (!(length >= Epsilon))
        {
            dx = point.X - a.X;
            dy = point.Y - a.Y;
            beside = MathF.Sqrt(dx * dx + dy * dy);
        }
        else
        {
            float side = (point.X - b.X) * dy - (point.Y - b.Y) * dx; // 007ADF80
            beside = MathF.Abs(side / length);
            if (side > 0f) beside = -beside;
        }
        transform.M14 = transform.M12 * beside + transform.M14;
        transform.M24 = transform.M22 * beside + transform.M24;
        transform.M34 = transform.M32 * beside + transform.M34;

        if (to.Name is not { } toName)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EB10, File, 0x775);
            return;
        }
        if (from.Name is not { } fromName)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EB00, File, 0x778);
            return;
        }
        var (left, right) = (toName, fromName);
        if (Math.Abs(Math.Atan2(transform.M21, transform.M11)) > MathF.PI / 2f) // 008C26B0; 00AEEA60
        {
            EnbMatrix3D.ApplyRotationB(ref transform, MathF.PI);
            (left, right) = (fromName, toName);
        }
        (left.Style.Dword2C, left.Style.Dword30) = (1, 3);
        (right.Style.Dword2C, right.Style.Dword30) = (2, 4);
        ShowAt(toName, transform, line);
        ShowAt(fromName, transform, line);
    }

    private static void ShowAt(EnbInterfaceTextElementRenderObj name, in EnbMatrix3D transform, EnbGalaxyLineRenderObj line)
    {
        name.RestartText(0);
        name.SetTransform(transform);
        if (name.PeekScene() is null && line.PeekScene() is { } scene) name.AddToScene(scene);
    }

    private static Vector3 PlaceOf(EnbGalaxyMapSectorPart part)
    {
        if (part.RenderObject is { } obj) return EnbGalaxyLineRenderObj.PlaceOf(obj);
        EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x493);
        return default;
    }

    /// <summary>007AD5B0(point) (RET 4; raw): how far the point is from the line, seen from above; -1 when it lies more than 1.5 beside the box around it. Of a line without length, how far
    /// from its beginning.</summary>
    internal float DistanceTo(Vector2 point)
    {
        Vector3 from = PlaceOf(_from10!), to = PlaceOf(_to14!);
        if (point.X - Beside > (from.X > to.X ? from.X : to.X) || !(point.X + Beside >= (from.X >= to.X ? to.X : from.X))
            || point.Y - Beside > (from.Y > to.Y ? from.Y : to.Y) || !(point.Y + Beside >= (from.Y >= to.Y ? to.Y : from.Y))) return -1f;
        float x = from.X - to.X, y = from.Y - to.Y;
        float length = MathF.Sqrt(y * y + x * x);
        if (!(length >= Epsilon))
        {
            x = point.X - from.X;
            y = point.Y - from.Y;
            return MathF.Sqrt(y * y + x * x);
        }
        return MathF.Abs(((point.X - to.X) * y - (point.Y - to.Y) * x) / length);
    }
}
