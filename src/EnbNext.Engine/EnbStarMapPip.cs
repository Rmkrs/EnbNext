using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A point on the 640 x 480 screen onto the nearest pixel of the display (00491550).</summary>
public static class EnbPixelGrid
{
    /// <summary>00AEA67C and 00AEA678.</summary>
    private const float PartOfWidth = 1f / 640f, PartOfHeight = 1f / 480f;

    // 00B721A0 and 00B721A4: pixels for each unit; as they were while the display has no size.
    private static float s_across = 1f, s_down = 1f;

    /// <summary>SnapScreenPointToPixelGrid 00491550(x, y) (raw): rounded down. (The byte 00BE34D0 that would keep the size is written by nothing.)</summary>
    public static void Snap(ref float x, ref float y)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        if (dx8.DisplayWidth > 0 && dx8.DisplayHeight > 0)
        {
            s_across = dx8.DisplayWidth * PartOfWidth;
            s_down = dx8.DisplayHeight * PartOfHeight;
        }
        x = (float)Math.Floor(s_across * x) / s_across;
        y = (float)Math.Floor(s_down * y) / s_down;
    }
}

/// <summary>The scene of the star map (0xD4 bytes, vtable 00B06C8C over 00AFD078; starmap_pip.cpp 00B9F4D8, 007BF930..007C3AC0): the sector from above, with an icon for each object that has navigation data, the
/// way to the target and the one of the warp, names, and the place of what is looked at. The radar system goes through the objects and fills it (<see cref="IEnbRadarStarMap"/>), the mouse moves it (<see
/// cref="IEnbStarMapPip"/>), the window that has it asks the rest. <para>007C1A90, 007C1B70, 007C1C30, 007C2280, 007C2760 and 007C2D60 are reached by nothing. Not as in retail: an entry of the client's list
/// without an object is passed over in 007C1350, where retail looks at the same one for ever.</para> <para>Managed as its base.</para></summary>
public sealed unsafe partial class EnbStarMapPip : EnbMapPip, IEnbStarMapPip, IEnbRadarStarMap
{
    private const uint File = 0x00B9F4D8, NoScale = 0x00B9F4B8, NoObject = 0x00B7EAFC, NoRadar = 0x00B7EA38;
    private static readonly byte[] s_file = "fc_radar.ini\0"u8.ToArray(); // 00B79260

    /// <summary>00AE7840 (WWMATH_EPSILON), and 00AE7930: the map is never smaller than half of what fits.</summary>
    private const float Epsilon = 0.0001f, Smallest = 0.5f;

    /// <summary>00BE87A0, 00BE87B0, 00BE8790 and 00BE87C0 (007BF870..007BF92B): the place of the player, of the mouse, of the target and of what is under the mouse.</summary>
    private static readonly Vector3 s_ownColour = new(0f, 0.5f, 1f), s_mouseColour = new(0.1f, 1f, 0.1f), s_targetColour = new(1f, 0.1f, 0.1f), s_thingColour = new(1f, 1f, 0f);

    private readonly EnbSClient _client34;

    /// <summary>+0x50: it has bounds. +0x51: they have grown since it was fitted into its picture.</summary>
    internal bool HasBounds50 { get; private set; }

    /// <inheritdoc cref="HasBounds50"/>
    internal bool HasGrown51 { get; private set; }

    /// <summary>+0x54: the scale at which all of it fits; +0x58: how much larger it is shown; +0x5C: both.</summary>
    internal float Fit54 { get; private set; } = 1f;

    /// <inheritdoc cref="Fit54"/>
    internal float Zoom58 { get; private set; } = 1f;

    /// <inheritdoc cref="Fit54"/>
    internal float Scale5C { get; private set; } = 1f;

    /// <summary>+0x48 and +0x4C.</summary>
    internal (EnbStarMapLineRenderObj Across, EnbStarMapLineRenderObj Down) Bars => (Across48!, Down4C!);

    /// <summary>+0x60: the object it stays on, 0: none.</summary>
    internal uint Followed60 { get; private set; }

    // +0x64, a counted object that nothing sets, is left out, as +0xB8 and +0xBC.
    /// <summary>+0x68..+0x70: where the camera is.</summary>
    internal Vector3 Eye68 { get; private set; }

    /// <summary>+0x74, +0x78 and +0x7C, +0x80: the bounds in space; +0x84, +0x88: how far they are apart.</summary>
    internal Vector2 Least74 { get; private set; }

    /// <inheritdoc cref="Least74"/>
    internal Vector2 Most7C { get; private set; }

    /// <inheritdoc cref="Least74"/>
    internal Vector2 Range84 { get; private set; }

    /// <summary>+0x8C and +0x90: the way to the target, green, and the way of the warp, red. +0x94 and +0x98: which they are.</summary>
    internal readonly EnbStarMapRouteLine Way8C, Warp90;
    private int _way94 = -1, _warp98 = -1;

    // +0x9C: the search for what is under the mouse, from Begin to End.
    private EnbStarMapHoverResolver? _mouse9C;

    /// <summary>+0xA0 and +0xA4: the name of the target and of what is under the mouse.</summary>
    internal readonly EnbStarMapObjectLabel TargetA0, MouseA4;

    /// <summary>+0xA8..+0xB0: the place that is looked at, counted.</summary>
    internal readonly EnbInterfaceTextElementRenderObj XA8, YAC, ZB0;

    /// <summary>+0xB4 ("Starmap_ShowCoords"): 0: no place, 1: of an object, 2: of the mouse too.</summary>
    internal int ShowsPlaceB4 { get; private set; }

    /// <summary>+0xC0 ("Starmap_Label"): 0: no names, 1: of the group, 2: of all ships of players, 3: all.</summary>
    internal int ShowsNamesC0 { get; private set; }

    /// <summary>+0xC4: the names, each counted by nobody else.</summary>
    internal readonly EnbStdVector<EnbStarMapObjectLabel> LabelsC4 = new();

    /// <summary>ConstructStarMapRadarView 007BF930(client) (RET 4).</summary>
    public EnbStarMapPip(EnbSClient client) : base(client, true)
    {
        _client34 = client;
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, s_file);
        Way8C = new EnbStarMapRouteLine(client, 0.75f, 1, new Vector3(0f, 0.8f, 0f), 0.5f);
        Warp90 = new EnbStarMapRouteLine(client, 0.75f, 2, new Vector3(0.8f, 0f, 0f), 0.5f);
        TargetA0 = new EnbStarMapObjectLabel(Scene08!, false, EnbStarMapLabelKind.Chosen);
        MouseA4 = new EnbStarMapObjectLabel(Scene08!, true, EnbStarMapLabelKind.Chosen);
        XA8 = new EnbInterfaceTextElementRenderObj("STARMAP_X_POS\0"u8, null, default);
        YAC = new EnbInterfaceTextElementRenderObj("STARMAP_Y_POS\0"u8, null, default);
        ZB0 = new EnbInterfaceTextElementRenderObj("STARMAP_Z_POS\0"u8, null, default);
        ShowsPlaceB4 = client.Options?.GetInteger("Starmap_ShowCoords"u8) ?? 0;
        ShowsNamesC0 = client.Options?.GetInteger("Starmap_Label"u8) ?? 0;
    }

    /// <summary>vt+0 007BFEF0 -&gt; 007BFF20: what the player chose is written into his file.</summary>
    public override void Destroy()
    {
        if (Scene08 is null) return;
        if (Marked is { } own) DropOwnLabels(own);
        DropMarks();
        if (_client34.Options is { } options)
        {
            var place = options.FindInteger("Starmap_ShowCoords"u8);
            if (place != null) place->Value = ShowsPlaceB4;
            var names = options.FindInteger("Starmap_Label"u8);
            if (names != null) names->Value = ShowsNamesC0;
            if (EnbIniClass.WritingFiles is { } files) options.Save(EnbGameFiles.Factory, files);
        }
        DropLabels();
        TargetA0.Destroy();
        MouseA4.Destroy();
        Way8C.Destroy();
        Warp90.Destroy();
        DropRoute();
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, s_file);
        // Retail frees them in the scene of the window when it was never detached.
        foreach (var text in Texts())
        {
            if (text.PeekScene() is not null) text.RemoveFromScene();
            text.ReleaseRef();
        }
        base.Destroy();
    }

    private EnbInterfaceTextElementRenderObj[] Texts() => [ZB0, YAC, XA8];

    // In 007C0AF0, 007C0D70 and 007C2850: each with its 007C3720, the storage stays.
    private void DropLabels()
    {
        var labels = LabelsC4.AsWritableSpan();
        foreach (var label in labels) label.Destroy();
        labels.Clear();
        LabelsC4.Erase(0, LabelsC4.Count);
    }

    /// <summary>vt+0x18 007C01C0.</summary>
    protected override EnbPipSceneGadget MakeGadget() => new EnbStarMapGadget(this);

    /// <summary>vt+4 StarMapRadarViewAttachToInterface 007C0BC0(window, place, id) (RET 0xC; raw): as the base; the place that is looked at lies on the layer of the bars.</summary>
    public override bool Attach(EnbInterfaceWindow? window, EnbRenderObjClass? place, int id)
    {
        if (!base.Attach(window, place, id)) return false;
        XA8.SetStaticSortLevel(Across48!.GetStaticSortLevel());
        YAC.SetStaticSortLevel(Across48.GetStaticSortLevel());
        ZB0.SetStaticSortLevel(Across48.GetStaticSortLevel());
        SetShowsPlace(ShowsPlaceB4);
        return true;
    }

    /// <summary>vt+8 StarMapRadarViewDetachFromInterface 007C0D40.</summary>
    public override bool Detach()
    {
        if (!base.Detach()) return false;
        SetShowsPlace(ShowsPlaceB4);
        return true;
    }

    /// <summary>vt+0xC StarMapRadarViewSetActive 007C0AF0(on) (RET 4): it stays on the player from now on; or the names go.</summary>
    public override bool SetActive(bool on)
    {
        if (on) Followed60 = _client34.PlayerObjectId;
        else DropLabels();
        return base.SetActive(on);
    }

    /// <summary>vt+0x10 StarMapRadarViewConfigureViewport 007C0C80(place) (RET 4; raw): the camera is as high as the longer side; the place that is looked at stands at the upper left corner.</summary>
    protected override bool ConfigureAt(EnbRenderObjClass place)
    {
        if (!base.ConfigureAt(place)) return false;
        ref readonly var at = ref Place14;
        Eye68 = Eye68 with { Z = at.Height28 >= at.Width24 ? at.Height28 : at.Width24 };
        FitIn(false);
        var corner = new Vector3(at.Left14, at.Top20, 0f);
        XA8.SetPosition(corner);
        YAC.SetPosition(corner);
        ZB0.SetPosition(corner);
        return true;
    }

    /// <summary>vt+0x14 StarMapRadarViewReset 007C0D70: no bounds, no names, no bars and nothing for the mouse, until <see cref="Begin"/> finds what to show. For another sector.</summary>
    public void Reset()
    {
        HasBounds50 = HasGrown51 = false;
        Gadget38?.SetEnabled(false);
        Across48!.SetHidden(true);
        Down4C!.SetHidden(true);
        Least74 = new Vector2(float.MaxValue);
        Most7C = new Vector2(-float.MaxValue);
        MouseA4.SetObject(null);
        TargetA0.SetObject(null);
        DropLabels();
        if (Marked is { } marked) DropOwnLabels(marked);
        if (Own is null) return;
        (Zoom58, Scale5C) = (1f, Fit54); // another sector is seen whole
    }

    /// <summary>vt+0x1C 007C0240: the place that is looked at: none, of an object, of the mouse too.</summary>
    public override void ToggleGrid() => SetShowsPlace(ShowsPlaceB4 + 1);

    /// <summary>vt+0x20 StarMapRadarViewRefreshLocalObjectAndNormalizeZoom 007C0260(held) (RET 4; raw): it stays on the player; with <paramref name="held"/> as small as it can be.</summary>
    public override void GoHome(bool held)
    {
        Followed60 = _client34.PlayerObjectId;
        if (held && HasBounds50 && Zoom58 != Least) SetZoom(Least);
    }

    /// <summary>vt+0x24 StarMapRadarViewCycleLabelDisplayMode 007C0330: whose names are shown, which the chat says (00B9F5D8, 00B9F590, 00B9F544, 00B9F50C). Any other number stays. Nothing without bounds.</summary>
    public override void ToggleShowsAll()
    {
        if (!HasBounds50) return;
        ReadOnlySpan<byte> says = default;
        switch (ShowsNamesC0)
        {
            case 0:
                ShowsNamesC0 = 1;
                says = "Starmap PIP will now display labels of your own ship and other group member ships only.\0"u8;
                break;
            case 1:
                ShowsNamesC0 = 2;
                says = "Starmap PIP will now display labels of all visible ships.\0"u8;
                break;
            case 2:
                ShowsNamesC0 = 3;
                says = "Starmap PIP will now display all visible labels in the sector.\0"u8;
                break;
            case 3:
                ShowsNamesC0 = 0;
                says = "Starmap PIP will now not display any labels.\0"u8;
                break;
        }
        if (!says.IsEmpty)
            fixed (byte* text = says) _client34.AddChatMessage(0, text, false);
        var option = _client34.Options is { } options ? options.FindInteger("Starmap_Label"u8) : null;
        if (option != null) option->Value = ShowsNamesC0;
        RefreshLabels(true);
    }

    /// <inheritdoc/>
    bool IEnbRadarStarMap.IsUnderMouse() => IsMouseInside;

    /// <inheritdoc/>
    public void Begin(EnbClientGameObject? underMouse, EnbStarMapHoverResolver? mouse)
    {
        if (_mouse9C != null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F644, File, 0x11B);
            _mouse9C = null;
        }
        if (!HasBounds50 && !FindBounds()) return;
        if (HasGrown51) FitIn(true);
        if (!LookAtMarks() && Gadget38 is not { Drags48: true }) _mouse9C = mouse;
        if (_mouse9C != null)
        {
            float icon = EnbStarMapObjectPresentation.PcGlyphDiameter();
            _mouse9C.Begin(Gadget38!.Mouse38, icon / Place14.Width24, icon / Place14.Height28, Camera0C);
        }
        if (Followed60 == 0 || _client34.FindClientObjectByObjectId(Followed60) is not { } followed) return;
        var at = followed.GetPosition();
        MoveTo(new Vector2(at.X, at.Y));
    }

    /// <inheritdoc/>
    public void Show(in EnbRadarSystemDataCache cache)
    {
        if (cache.GetStarMapData(true) is not { } data)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EF90, File, 0x169);
            return;
        }
        if (data.GetGameObject() is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x16C);
            return;
        }
        var place = obj.GetPosition();
        float radius = obj.GetDistanceRadius();
        if (data.Show(in cache, place, Scene08!)) Grow(new Vector2(place.X, place.Y), radius);
        if (Marked is { } own && own.Gate == obj.ObjectId && cache.GetRadarData(false) is { Choice: EnbRadarChoice.None } radar) data.IconMaterial?.SetEmissive(radar.TargetColour);
        var onMap = new Vector3(place.X * Scale5C, place.Y * Scale5C, 0f);
        EnbPixelGrid.Snap(ref onMap.X, ref onMap.Y);
        float x = onMap.X - Eye68.X, y = onMap.Y - Eye68.Y;
        EnbPixelGrid.Snap(ref x, ref y);
        var point = new Vector2(x / Place14.Width24 + 0.5f, 0.5f - y / Place14.Height28);
        var turned = obj.GetTransform28(true);
        float angle = (float)(Math.Atan2(turned.M21, turned.M11) - MathF.PI / 2f); // 008C26B0, 00AEC884
        data.UpdateMapTransform(in onMap, in point, angle, Scale5C, obj.IsShip());
        if (_mouse9C == null || !(point.X >= 0f) || point.X > 1f || !(point.Y >= 0f) || point.Y > 1f) return;
        _mouse9C.ConsiderMarker(data, new Vector3(point, -1f), radius * Scale5C, _mouse9C.HalfWidth);
    }

    /// <inheritdoc/>
    public void End(EnbClientGameObject? target, EnbNavigationRoute shown, EnbNavigationRoute warp)
    {
        if (_way94 != shown.Version1C)
        {
            _way94 = shown.Version1C;
            Way8C.Set(_client34.GetPlayerObject(), ref shown.List, Scene08!, false);
        }
        Way8C.Update((uint)shown.List.Current);
        if (_warp98 != warp.Version1C)
        {
            _warp98 = warp.Version1C;
            Warp90.Set(_client34.GetPlayerObject(), ref warp.List, Scene08!, true);
        }
        Warp90.Update((uint)warp.List.Current);
        DrawRoute();
        var underMouse = _mouse9C?.Best;
        var own = Marked;
        if (own != null) RefreshOwnLabels(own, target, underMouse);
        MouseA4.SetObject(underMouse);
        TargetA0.SetObject(target);
        RefreshLabels(own is { Changed: true });
        if (own != null)
        {
            own.Changed = false;
            HideDoubles(own);
            own.Place = HasBounds50 && IsMouseInside && FindPlace(target, underMouse, 2, out var at, out var colour) ? (at, colour) : null;
        }
        ShowPlace(target, underMouse);
        DrawMarks();
        _mouse9C = null;
    }

    /// <summary>007C0EA0.</summary>
    public void FollowShip(bool on) => Followed60 = on ? _client34.PlayerObjectId : 0;

    /// <summary>StarMapRouteViewGetActiveObjectIdPath 007C0EE0 (raw), then 008469B0(-1): where the way of the warp ends, else the one to the target; 0: there is none. (Its reports of a way that was never
    /// made, lines 0x284 and 0x285, are left out: both are.)</summary>
    public uint GetDestination()
    {
        uint last = Warp90.LastId;
        return last != 0 ? last : Way8C.LastId;
    }

    // +0x80 of the client's main view; none is reported.
    private EnbRadarSystem? Radar(int line)
    {
        if (_client34.MainView1354?.Radar80 is EnbRadarSystem radar) return radar;
        EnbRetailReport.ReportFailIfTriggered(NoRadar, File, line);
        return null;
    }

    /// <summary>007C0FA0 (raw): not the player. No targeting is reported (00B7F900, line 0x2AF).</summary>
    public bool SelectThingUnderMouse()
    {
        if (!HasBounds50 || Radar(0x2A6)?.UnderMouse is not { } thing || thing.ObjectId == _client34.PlayerObjectId) return false;
        if (_client34.Targeting12A4 is not { } targeting)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0x2AF);
            return false;
        }
        targeting.Select(thing);
        EnbRslSoundSystem.LoadAudioResource("TextClick01.wav"u8, 2);
        return true;
    }

    /// <summary>007C1060.</summary>
    public bool HasThingUnderMouse() => HasBounds50 && Radar(0x2CA)?.UnderMouse is not null;

    /// <summary>007C10D0.</summary>
    public bool FollowThingUnderMouse()
    {
        if (Radar(0x2DF)?.UnderMouse is not { } thing) return false;
        Followed60 = thing.ObjectId;
        return true;
    }

    /// <summary>007C1120(way) (RET 4; raw): twice its size for each half.</summary>
    public void Zoom(float way)
    {
        if (!HasBounds50) return;
        float zoom = (Zoom58 + Zoom58) * way + Zoom58;
        if (!(zoom >= Least)) zoom = Least;
        if (Zoom58 < zoom || Zoom58 > zoom) SetZoom(zoom);
    }

    // FCOMP 00AE7840, TEST AH,1: also when it is no number.
    private void CheckScale(int line)
    {
        if (Scale5C >= Epsilon) return;
        EnbRetailReport.ReportFailIfTriggered(NoScale, File, line);
        Scale5C = 1f;
    }

    // 007C1A90, inlined in four: the middle stays.
    private void SetZoom(float zoom)
    {
        CheckScale(0x40F);
        var middle = new Vector2(Eye68.X / Scale5C, Eye68.Y / Scale5C);
        Zoom58 = zoom;
        Scale5C = zoom * Fit54;
        MoveTo(middle);
    }

    /// <summary>007C1200(out place, point) (RET 8; raw).</summary>
    public Vector2 PlaceAt(in Vector2 point)
    {
        float x = (point.X - 0.5f) * Place14.Width24 + Eye68.X, y = -((point.Y - 0.5f) * Place14.Height28) + Eye68.Y;
        float back = 1f / Scale5C;
        return new Vector2(back * x, back * y);
    }

    // StarMapRadarViewExpandBoundsForObject 007C1280(place, radius) (RET 8; raw)
    private void Grow(Vector2 place, float radius)
    {
        bool grows = false;
        Vector2 least = Least74, most = Most7C;
        float edge = place.X - radius;
        if (!(edge >= least.X)) (least.X, grows) = (edge, true);
        edge = radius + place.X;
        if (edge > most.X) (most.X, grows) = (edge, true);
        edge = place.Y - radius;
        if (!(edge >= least.Y)) (least.Y, grows) = (edge, true);
        edge = radius + place.Y;
        if (edge > most.Y) (most.Y, grows) = (edge, true);
        if (!grows) return;
        (Least74, Most7C) = (least, most);
        Range84 = new Vector2(most.X - least.X, most.Y - least.Y);
        HasGrown51 = true;
    }

    /// <summary>StarMapRadarViewFitBoundsToNavigationObjects 007C1350 (raw): the bounds of the player and of all that has navigation data; false when there is neither. All of it fits then, and the middle is
    /// shown; with a zoom the player.</summary>
    private bool FindBounds()
    {
        Reset();
        bool any = false;
        var player = _client34.GetPlayerObject();
        for (var node = _client34.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj)
            {
                EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x363);
                continue;
            }
            if (obj != player && EnbNavigationData.FindOrCreate(obj.Address, false) == null) continue;
            float radius = obj.GetDistanceRadius();
            var place = obj.GetPosition();
            Grow(new Vector2(place.X, place.Y), radius);
            any = true;
        }
        if (!any) return false;
        if (Own != null) AddMargin();
        HasBounds50 = true;
        Gadget38?.SetEnabled(true);
        Across48!.SetHidden(false);
        Down4C!.SetHidden(false);
        FitIn(false);
        if (Followed60 != 0) return true;
        if (Zoom58 == 1f) MoveTo(new Vector2(Range84.X * 0.5f + Least74.X, Range84.Y * 0.5f + Least74.Y));
        else if (player != null)
        {
            var at = player.GetPosition();
            MoveTo(new Vector2(at.X, at.Y));
        }
        return true;
    }

    /// <summary>007C1510(keep) (RET 4; raw): the scale at which the bounds fit into the picture; with <paramref name="keep"/> what is shown stays as large as it is, unless it is smaller than it can be. Bounds of no
    /// width or height are reported (00B9F698, line 0x399; 00B9F670, line 0x39A), and it is asked again each frame.</summary>
    private void FitIn(bool keep)
    {
        if (!HasBounds50) return;
        if (!(Range84.X >= Epsilon))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F698, File, 0x399);
            return;
        }
        if (!(Range84.Y >= Epsilon))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F670, File, 0x39A);
            return;
        }
        float fit = Place14.Width24 / Range84.X, down = Place14.Height28 / Range84.Y, before = Fit54;
        if (fit >= down) fit = down;
        if (Fit54 < fit || Fit54 > fit)
        {
            CheckScale(0x42D);
            var middle = new Vector2(Eye68.X / Scale5C, Eye68.Y / Scale5C);
            Fit54 = fit;
            Scale5C = fit * Zoom58;
            MoveTo(middle);
        }
        if (keep)
        {
            float zoom = before * Zoom58 / Fit54;
            if (!(zoom >= Least)) zoom = Least;
            if (Zoom58 < zoom || Zoom58 > zoom) SetZoom(zoom);
        }
        HasGrown51 = false;
    }

    /// <summary>007C1770(place) (RET 8; raw): no farther than the bounds. The names stay in the picture, and the bars show which part it is. No camera is reported (00B78CB0, line 0x3CF), and a zoom of nothing
    /// (00B9F6C0, line 0x3EE), after which the bars stay as they are.</summary>
    public void MoveTo(Vector2 place)
    {
        if (!HasBounds50) return;
        if (Camera0C is not { } camera)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78CB0, File, 0x3CF);
            return;
        }
        if (!(place.X >= Least74.X)) place.X = Least74.X;
        else if (place.X > Most7C.X) place.X = Most7C.X;
        if (!(place.Y >= Least74.Y)) place.Y = Least74.Y;
        else if (place.Y > Most7C.Y) place.Y = Most7C.Y;
        if (Own != null) place = KeepInside(place);
        Eye68 = new Vector3(place.X * Scale5C, place.Y * Scale5C, Eye68.Z);
        var eye = Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        camera.SetPosition(eye);
        TellBounds(TargetA0, in eye);
        TellBounds(MouseA4, in eye);
        foreach (var label in LabelsC4.AsSpan()) TellBounds(label, in eye);
        if (Marked is { GateLabel: { } gate }) TellBounds(gate, in eye);
        if (Own is { FoundLabel: { } found }) TellBounds(found, in eye);
        if (!(Zoom58 >= Epsilon))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F6C0, File, 0x3EE);
            return;
        }
        float allX = Range84.X * 3f, allY = Range84.Y * 3f, part = 1f / Zoom58;
        float partX = part * Range84.X, partY = part * Range84.Y;
        Across48!.SetPart(allX, partX, (place.X - Least74.X) / Range84.X * (allX - partX), true);
        Down4C!.SetPart(allY, partY, (Most7C.Y - place.Y) / Range84.Y * (allY - partY), false);
    }

    // In 007C1770 and 007C2340: the picture round the camera, cut to whole units (__ftol).
    private void TellBounds(EnbStarMapObjectLabel label, in Vector3 eye)
    {
        float across = Place14.Width24 * 0.5f, down = Place14.Height28 * 0.5f;
        label.SetBounds((int)(eye.X - across), (int)(down + eye.Y), (int)(across + eye.X), (int)(eye.Y - down));
    }

    /// <summary>007C1C50(target, under the mouse) (RET 8; raw), once a frame: the place, in thousands, of what is under the mouse, of the target while the mouse is on it, or of the mouse itself, each in its
    /// colour; else of what the map stays on, or of its middle.</summary>
    private void ShowPlace(EnbClientGameObject? target, EnbClientGameObject? underMouse)
    {
        if (!HasBounds50 || ShowsPlaceB4 == 0) return;
        if (!FindPlace(target, underMouse, ShowsPlaceB4, out var at, out var colour))
        {
            XA8.SetTextWidgetText("\0"u8, 0);
            YAC.SetTextWidgetText("\0"u8, 0);
            ZB0.SetTextWidgetText("\0"u8, 0);
            return;
        }
        Say(XA8, "X: %5.2f"u8, at.X, colour);
        Say(YAC, "Y: %5.2f"u8, at.Y, colour);
        Say(ZB0, "Z: %5.2f"u8, at.Z, colour);
    }

    // In 007C1C50: false: none.
    private bool FindPlace(EnbClientGameObject? target, EnbClientGameObject? underMouse, int which, out Vector3 at, out Vector3 colour)
    {
        colour = s_ownColour;
        bool inside = IsMouseInside;
        if (inside && underMouse != null) (at, colour) = (underMouse.GetPosition(), s_thingColour);
        else if (inside && target != null && _mouse9C is { CurrentKind: not 0 }) (at, colour) = (target.GetPosition(), s_targetColour);
        else if (inside && which == 2) (at, colour) = (new Vector3(PlaceAt(in Gadget38!.Mouse38), 0f), s_mouseColour);
        else if (Followed60 != 0 && _client34.FindClientObjectByObjectId(Followed60) is { } followed) at = followed.GetPosition();
        else if (which == 2)
        {
            CheckScale(0x485);
            at = new Vector3(Eye68.X / Scale5C, Eye68.Y / Scale5C, 0f);
        }
        else
        {
            at = default;
            return false;
        }
        return true;
    }

    // SetFormattedUiText 006CE420, and +0x494..+0x4B0
    private static void Say(EnbInterfaceTextElementRenderObj text, ReadOnlySpan<byte> format, float value, Vector3 colour)
    {
        Span<byte> into = stackalloc byte[0x100];
        var line = new EnbCrtSnprintf(into, format);
        line.Float(value * 0.001f);
        int length = line.End();
        text.SetTextWidgetText(into[..(length + 1)], 0);
        text.Colour494 = new Vector4(colour, text.Colour494.W);
        text.Colour4A4 = text.Colour494;
    }

    /// <summary>StarMapRadarViewSetCoordinateDisplayMode 007C2060(which) (RET 4): the three texts come into the scene of the window, on its layer, with 1 or 2, and go with any other, which is 0 then. Without a
    /// window they go, and the number stays.</summary>
    private void SetShowsPlace(int which)
    {
        ShowsPlaceB4 = which;
        if (Window3C is { } window && which is 1 or 2)
        {
            var sort = new EnbLocalInterfaceSort(window);
            try
            {
                if (XA8.PeekScene() is null) XA8.AddToScene(window.Scene44!);
                if (YAC.PeekScene() is null) YAC.AddToScene(window.Scene44!);
                if (ZB0.PeekScene() is null) ZB0.AddToScene(window.Scene44!);
            }
            finally { sort.Close(); }
            return;
        }
        if (XA8.PeekScene() is not null) XA8.RemoveFromScene();
        if (YAC.PeekScene() is not null) YAC.RemoveFromScene();
        if (ZB0.PeekScene() is not null) ZB0.RemoveFromScene();
        if (Window3C is not null) ShowsPlaceB4 = 0;
    }

    /// <summary>StarMapRadarViewRefreshLabels 007C2850(anew) (RET 4), once a frame: each name to its icon. All are made anew when an object has come or gone, or is known now, and while there is none.</summary>
    private void RefreshLabels(bool anew)
    {
        if (Own is { } own ? own.Names == 0 && _client34.GetPlayerObject()?.IsRescueBeaconActive() != true : ShowsNamesC0 == 0)
        {
            DropLabels();
            return;
        }
        if (!_client34.TakeObjectsChanged() && LabelsC4.Count != 0 && !anew)
        {
            foreach (var label in LabelsC4.AsSpan())
                if (_client34.FindClientObjectByObjectId(label.ObjectId00) is { } obj) label.SetObject(obj);
            return;
        }
        DropLabels();
        for (var node = _client34.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            // Retail reads through a null pointer for an entry without an object.
            if (node.NodeObject is not { } obj || EnbStarMapObjectPresentation.FindOrCreate(obj, false) is not { Field38: 0 }) continue;
            bool isInGroup = IsInGroup(obj), isPlayer = obj.ObjectType == 1, isOwn = _client34.PlayerObjectId == obj.ObjectId;
            EnbHeapString name = default;
            name.Construct();
            obj.GetDisplayName(ref name);
            bool callsForHelp = isPlayer && obj.IsRescueBeaconActive();
            if (name.Length != 0 && (Own is { } view ? view.ShowsName(obj, isOwn) : (ShowsNamesC0 != 1 || isInGroup || isOwn) && (ShowsNamesC0 != 2 || isPlayer)))
                AddLabel(obj, ref name, callsForHelp ? EnbStarMapLabelKind.CallsForHelp : isInGroup ? EnbStarMapLabelKind.Group : isPlayer ? EnbStarMapLabelKind.Player : EnbStarMapLabelKind.Object);
            name.Destruct();
        }
    }

    // In 007C2850: as 0070BAC0, but nothing is reported.
    private bool IsInGroup(EnbClientGameObject obj)
    {
        var tree = _client34.LocalPlayer.Player;
        if (obj.ObjectType != 1 || tree == null) return false;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.GroupInfo);
        var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(tree, &name);
        if (group == null || group->Object.Property.State == 0) return false;
        for (var member = group->Members.Begin; member < group->Members.End; member++)
            if ((uint)((EnbGroupMemberAuxData*)*member)->GameID.Value == obj.ObjectId) return true;
        return false;
    }

    // StarMapRadarViewAddObjectLabel 007C2340 (RET 0x18; raw)
    private void AddLabel(EnbClientGameObject obj, ref EnbHeapString name, EnbStarMapLabelKind kind)
    {
        var label = new EnbStarMapObjectLabel(Scene08!, false, kind) { Map = Own is null ? null : this };
        var eye = Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        TellBounds(label, in eye);
        label.SetName(in name);
        label.SetObject(obj);
        LabelsC4.PushBack(label);
    }

    /// <summary>007C2D30: both ways go, as while the player is in a station.</summary>
    public void ClearWays()
    {
        Way8C.Clear();
        Warp90.Clear();
    }
}
