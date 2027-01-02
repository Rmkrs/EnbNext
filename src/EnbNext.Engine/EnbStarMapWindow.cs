using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The window of the star map and the galaxy map (0x104 bytes, vtable 00B071E4; ui_starmap.cpp 00B9FDAC, 007C63D0..007C97B0): one frame, TSI26A, in which one of the two maps is shown. It grows and
/// shrinks between two frames of its animation, which the player's options keep. Type: +0x104. <para>007C8D90 and 007C8E00 are reached by nothing. What the queue took for the rest of this file (007C97B0 on) is
/// not of this window: the links to the web, and the client of EA's accounts.</para></summary>
public sealed unsafe partial class EnbStarMapWindow : EnbInterfaceWindow
{
    private const uint File = 0x00B9FDAC;

    /// <summary>The ids of the seven buttons (from left to right in the table 00B9F8B8), of the window's back and of the maps, and of the keys: held down and let go.</summary>
    public const int ActionExit = 1, ActionOtherMap = 2, ActionResize = 3, ActionHelp = 4, ActionCentre = 5, ActionGrid = 6, ActionLabels = 7, ActionBack = 9, ActionMap = 10,
        ActionZoomIn = 0xB, ActionZoomOut = 0xC, ActionZoomInEnds = 0xD, ActionZoomOutEnds = 0xE;

    /// <summary>The smallest and the largest frame when the options have none (00B071C8 is the last one of the animation).</summary>
    private const float UsualSmall = 29f, UsualLarge = 59f, LastFrame = 59f;

    /// <summary>00B07288 and 00AF3640: a frame of the animation in 15 ms; as much of the way of a zoom in each ms.</summary>
    private const float FramesPerMs = 1f / 15f;
    private const double ZoomPerMs = 0.001;

    private static readonly string[] s_buttons = ["EXIT", "SECTOR_BTTN", "RESIZE_BTTN", "QUESTION_BTTN", "CENTER_BTTN", "XYZ_BTTN", "LABEL_BTTN"]; // 00B9F8B8
    private static readonly byte[][] s_keys = [.. s_buttons.Select(x => System.Text.Encoding.Latin1.GetBytes(x + "\0"))];
    private static readonly byte[] s_file = "fa_tsi26a.ini\0"u8.ToArray();

    private readonly EnbSClient _client40;

    /// <summary>+0x84: the model TSI26A; +0x88: its part "frame", where the maps lie; +0x8C: how it grows. Counted.</summary>
    internal EnbRenderObjClass? Model84 { get; private set; }

    /// <inheritdoc cref="Model84"/>
    internal EnbRenderObjClass? Frame88 { get; private set; }
    private EnbHAnimClass? _animation8C;

    /// <summary>+0x90: the frame now; +0x94 and +0x98 ("Starmap_MaxFrame", "Starmap_MinFrame"): the largest and the smallest; +0x9C ("Starmap_Maximized"): which one it goes to.</summary>
    internal float Now90 { get; private set; }

    /// <inheritdoc cref="Now90"/>
    internal float Large94 { get; private set; }

    /// <inheritdoc cref="Now90"/>
    internal float Small98 { get; private set; }

    /// <inheritdoc cref="Now90"/>
    internal bool IsLarge9C { get; private set; } = true;

    /// <summary>+0xA0 and +0xA4: the two maps, and +0xA8: the one that is shown.</summary>
    public EnbStarMapPip StarMapA0 { get; }

    /// <inheritdoc cref="StarMapA0"/>
    public EnbGalaxyMapPip GalaxyA4 { get; }

    /// <inheritdoc cref="StarMapA0"/>
    public EnbMapPip ShownA8 { get; private set; }

    /// <summary>+0xAC: where the way goes; +0xB0: the name of the sector; +0xB4..+0xC8: in a station the system, the sector and the station, each with its title. Counted.</summary>
    internal EnbInterfaceTextElementRenderObj? DestinationAC { get; private set; }

    /// <inheritdoc cref="DestinationAC"/>
    internal EnbInterfaceTextElementRenderObj? SectorB0 { get; private set; }

    /// <inheritdoc cref="DestinationAC"/>
    internal readonly EnbInterfaceTextElementRenderObj?[] StationB4 = new EnbInterfaceTextElementRenderObj?[6];
    private static readonly byte[][] s_stationTexts =
    [
        "SYSTEM_TITLE_TSI26A\0"u8.ToArray(), "SYSTEM_NAME_TSI26A\0"u8.ToArray(), "SECTOR_TITLE_TSI26A\0"u8.ToArray(), "SECTOR_NAME_TSI26A\0"u8.ToArray(), "STARBASE_TITLE_TSI26A\0"u8.ToArray(), "STARBASE_NAME_TSI26A\0"u8.ToArray(),
    ];

    // +0xCC: the object the way goes to.
    private uint _destinationCC;

    /// <summary>+0xD0 and +0xD4: the two looks of the button of the size, counted.</summary>
    internal EnbRenderObjClass? ResizeUpD0 { get; private set; }

    /// <inheritdoc cref="ResizeUpD0"/>
    internal EnbRenderObjClass? ResizeDownD4 { get; private set; }

    /// <summary>+0xD8 and +0xDC: how the mouse is used on each map, counted.</summary>
    internal EnbPopupWindow? HelpD8 { get; private set; }

    /// <inheritdoc cref="HelpD8"/>
    internal EnbPopupWindow? HelpDC { get; private set; }

    /// <summary>+0xE0..+0xF8: the seven buttons; the window's list owns them.</summary>
    internal readonly EnbUiButtonGadget?[] ButtonsE0 = new EnbUiButtonGadget?[7];

    /// <summary>+0xFC: for how many frames it zooms, below 0 out: one for each notch of the wheel; with a key until it is let go.</summary>
    internal int ZoomsFC { get; private set; }

    // +0x100: +0x7C of the galaxy, the last that was seen.
    private int _place100;

    /// <summary>ConstructStarMapView 007C63D0(client) (RET 4; raw).</summary>
    public EnbStarMapWindow(EnbSClient client) : base(client, 0x104)
    {
        _client40 = client;
        StarMapA0 = new EnbStarMapPip(client);
        GalaxyA4 = new EnbGalaxyMapPip(client);
        ShownA8 = StarMapA0;
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, s_file);
        float small = client.Options?.GetFloat("Starmap_MinFrame"u8) ?? 0f, large = client.Options?.GetFloat("Starmap_MaxFrame"u8) ?? 0f;
        IsLarge9C = client.Options != null && client.Options.GetBoolean("Starmap_Maximized"u8);
        if (!(small >= 0f) || small > LastFrame) small = UsualSmall;
        if (!(large >= 0f) || large > LastFrame) large = UsualLarge;
        if (small > large) (small, large) = (large, small);
        (Small98, Large94, Now90) = (small, large, large);
    }

    /// <summary>vt+0 007C66D0 -&gt; 007C6700 (decompile): the options are written into the player's file, by the star map too. Not as in retail: both helps leave their view, where they would stay without an
    /// owner, and the texts of the model are let go (<see cref="EnbAttachedTexts.Remove"/>).</summary>
    protected override void Destruct()
    {
        Let(DestinationAC);
        Let(SectorB0);
        DestinationAC = SectorB0 = null;
        for (int i = 0; i < StationB4.Length; i++)
        {
            Let(StationB4[i]);
            StationB4[i] = null;
        }
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, s_file);
        StarMapA0.Destroy();
        if (_client40.Options is { } options)
        {
            var small = options.FindFloat("Starmap_MinFrame"u8);
            var large = options.FindFloat("Starmap_MaxFrame"u8);
            var isLarge = options.FindBoolean("Starmap_Maximized"u8);
            if (small != null) small->Value = Small98;
            if (large != null) large->Value = Large94;
            if (isLarge != null) isLarge->Value = IsLarge9C ? (byte)1 : (byte)0;
            if (EnbIniClass.WritingFiles is { } files) options.Save(EnbGameFiles.Factory, files);
        }
        GalaxyA4.Destroy();
        foreach (var help in new[] { HelpDC, HelpD8 })
        {
            help?.SetView(null, false);
            help?.Release();
        }
        HelpD8 = HelpDC = null;
        DropRouteBox();
        if (Model84 is not null) EnbAttachedTexts.Instance!.Remove(Model84);
        ResizeDownD4?.ReleaseRef();
        ResizeUpD0?.ReleaseRef();
        ResizeDownD4 = ResizeUpD0 = null;
        _animation8C?.ReleaseRef();
        _animation8C = null;
        DropOwnButton();
        Frame88?.ReleaseRef();
        Frame88 = null;
        base.Destruct();
        Model84?.ReleaseRef();
        Model84 = null;
    }

    private static void Let(EnbRenderObjClass? obj) => obj?.ReleaseRef();

    /// <summary>vt+0x54 007C6BF0 (raw). The model, its part "frame" and the animation are reported when one is not there (lines 0xD3, 0xD6, 0xD9), and the window stays empty.</summary>
    public override void Load()
    {
        var assets = EnbW3DAssetManager.Instance!;
        Model84 = assets.CreateRenderObj("tsi26a");
        if (Model84 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7A284, File, 0xD3);
            return;
        }
        Frame88 = model.GetSubObjectByName("frame");
        if (Frame88 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9FDA0, File, 0xD6);
            return;
        }
        _animation8C = assets.GetHAnim("tsi26a.tsi26a-1");
        if (_animation8C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9FD80, File, 0xD9);
            return;
        }
        EnbAttachedTexts.Instance!.Add(model);
        DestinationAC = Text("DESTINATION_TSI26A\0"u8);
        SectorB0 = Text("SYSTEM_TSI26A\0"u8);
        for (int i = 0; i < StationB4.Length; i++) StationB4[i] = Text(s_stationTexts[i]);
        Objects58.Add(model, null);
        ResizeUpD0 = model.GetSubObjectByName("RESIZE_UP");
        ResizeDownD4 = model.GetSubObjectByName("RESIZE_DOWN");
        for (int i = 0; i < s_buttons.Length; i++)
        {
            // Not as in retail, which reads through a null pointer for a button that is not there.
            if (model.GetSubObjectByName(s_buttons[i]) is not { } part) continue;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = ButtonsE0[i] = new EnbUiButtonGadget(part, 0x55, 5);
            button.SetLocalizedTooltip("UI_STARMAP\0"u8, s_keys[i]);
            part.ReleaseRef();
            Gadgets64.Add(button, i + 1, View48);
        }
        Gadgets64.Add(new EnbBoneBackGadget(model), ActionBack, View48);         // 007C748F
        SetFrame(Small98);
        HelpD8 = MakeHelp(
            "Starmap Click Controls:\0"u8, "   -Left click an object icon to select warp destination\0"u8, "   -Right click on map to center location\0"u8, "   -Right click an object icon to lock object to center\0"u8,
            "Starmap Drag Controls:\0"u8, "   -Left drag on map to pan map around\0"u8, "   -Right drag on map to zoom in and out\0"u8, default);
        HelpDC = MakeGalaxyHelp("   -Left click anywhere to zoom to a location\0"u8);
    }

    private EnbPopupWindow MakeGalaxyHelp(ReadOnlySpan<byte> click)
        => MakeHelp(
            "Galaxy Map Click Controls:\0"u8, click, "   -Right click anywhere to zoom out from a location\0"u8, "   -Right click on empty space to zoom full out\0"u8,
            "Galaxy Map Drag Controls:\0"u8, "   -Left drag on map to pan map around\0"u8, "   -Right drag on map to zoom in and out\0"u8, "   -Left drag with CTRL button to rotate map\0"u8);

    // Counted. Retail asserts each one that is null (lines 0xE8..0xEF), which none can be: a name that is not there is told by 006D25D0, and gives a text that is on nothing.
    private EnbInterfaceTextElementRenderObj Text(ReadOnlySpan<byte> name)
    {
        var text = EnbAttachedTexts.Instance!.Get(name, Model84);
        text.AddRef();
        return text;
    }

    private EnbPopupWindow MakeHelp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, ReadOnlySpan<byte> c, ReadOnlySpan<byte> d, ReadOnlySpan<byte> e, ReadOnlySpan<byte> f, ReadOnlySpan<byte> g, ReadOnlySpan<byte> h)
    {
        var help = new EnbPopupWindow(_client40, "STARMAP_HOW_TO\0"u8, 2);
        void Line(int row, ReadOnlySpan<byte> text) => help.AddText("STARMAP_HOW_TO\0"u8, row, 0x10, text);
        Line(0, a);
        Line(1, b);
        Line(2, c);
        Line(3, d);
        Line(4, e);
        Line(5, f);
        Line(6, g);
        if (!h.IsEmpty) Line(7, h);
        help.ClosesA8 = false;
        help.SetView(View48, false);
        return help;
    }

    /// <summary>vt+0x70 007C7B40(keys) (RET 4): "Zoom Map In" and "Zoom Map Out", down and, with 0x1000, up. None: reported ("!manager" 00B7D218, line 0x12D).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x12D);
            return;
        }
        keys.AddKeys(Keys4C, "Zoom Map In"u8, ActionZoomIn);
        keys.AddKeys(Keys4C, "Zoom Map In"u8, ActionZoomInEnds, 0x1000);
        keys.AddKeys(Keys4C, "Zoom Map Out"u8, ActionZoomOut);
        keys.AddKeys(Keys4C, "Zoom Map Out"u8, ActionZoomOutEnds, 0x1000);
    }

    /// <summary>vt+0x74 007C7EA0(keys) (RET 4) (line 0x137).</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x137);
            return;
        }
        keys.RemoveKeys(Keys4C, "Zoom Map In"u8);
        keys.RemoveKeys(Keys4C, "Zoom Map In"u8, 0x1000);
        keys.RemoveKeys(Keys4C, "Zoom Map Out"u8);
        keys.RemoveKeys(Keys4C, "Zoom Map Out"u8, 0x1000);
    }

    /// <summary>vt+0x58 007C81F0 (raw): both maps get their place, the chosen one is shown.</summary>
    public override void Open()
    {
        if (Open7C || Frame88 is null || _animation8C is null) return; // retail opens it once
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            StarMapA0.Attach(this, Frame88, ActionMap);
            GalaxyA4.Attach(this, Frame88, ActionMap);
            ShowMap(true);
            ShowResize();
            MakeOwnButton();
            OpenBase();
            RefreshPlace(true);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 007C8440.</summary>
    public override void Close()
    {
        if (!Open7C) return; // retail tells of the map that is not shown, and does nothing
        CloseBase();
        HelpD8!.Close();
        HelpDC!.Close();
        if (RouteBox is { Open7C: true } box) box.Close();
        ShowMap(false);
        StarMapA0.Detach();
        GalaxyA4.Detach();
    }

    /// <summary>007C8DB0(only when it is shown) (RET 4; raw), for the radar (00742F75): the star map, while the window is open and shows it.</summary>
    public EnbStarMapPip? GetStarMap(bool onlyShown) => !onlyShown || Open7C && StarMapA0.Active40 ? StarMapA0 : null;

    /// <summary>007C8BA0(which) (RET 4): 0: the star map is shown; 1: the galaxy.</summary>
    public bool Shows(int which)
    {
        if (which is 0 or 1) return ShownA8 == (which == 0 ? StarMapA0 : (EnbMapPip)GalaxyA4);
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x245);
        return false;
    }

    /// <summary>007C8C20(which) (RET 4): the other map, when it is not that one; the buttons say then what they do there. (Retail goes on with any other number after its assertion, and changes the map.)</summary>
    public void ShowOther(int which)
    {
        if (Shows(which)) return;
        HelpD8!.Close();
        HelpDC!.Close();
        bool wasShown = ShownA8.Active40;
        if (wasShown) ShowMap(false);
        bool isGalaxy = ShownA8 != GalaxyA4;
        ShownA8 = isGalaxy ? GalaxyA4 : StarMapA0;
        for (int i = 0; i < ButtonsE0.Length; i++) ButtonsE0[i]?.SetLocalizedTooltip(isGalaxy ? "UI_GALAXYMAP\0"u8 : "UI_STARMAP\0"u8, s_keys[i]);
        if (wasShown)
        {
            ShowMap(true);
            ShownA8.PlaceAgain(Frame88!);
        }
        RefreshPlace(true);
    }

    // 007C94C0(on) (RET 4; raw): behind the star map the frame lets something through.
    private void ShowMap(bool on)
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (on) EnbEffectMaterials.SetOpacityRecursive(Frame88!, ShownA8 == GalaxyA4 ? 1f : 0.8f);
            ShownA8.SetActive(on);
        }
        finally { sort.Close(); }
    }

    private void ShowResize()
    {
        ResizeUpD0?.SetHidden(IsLarge9C);
        ResizeDownD4?.SetHidden(!IsLarge9C);
    }

    // In 007C6BF0 and 007C8980: that frame of the animation, and the map as large as it is now.
    private void SetFrame(float frame)
    {
        Now90 = frame;
        Model84!.SetAnimation(_animation8C, frame, 0);
        ShownA8.PlaceAgain(Frame88!);
    }

    /// <summary>vt+0x60 007C8980 (raw), once a frame: the texts, the galaxy's step, its size, and a step of the zoom.</summary>
    public override void Step()
    {
        RefreshPlace(false);
        if (ShownA8 == GalaxyA4) GalaxyA4.Step();
        RefreshDestination();
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint time = dx8.TextureClock - dx8.PreviousTextureClock;
        float to = IsLarge9C ? Large94 : Small98;
        if (Now90 < to || Now90 > to)
        {
            float by = time * FramesPerMs, frame;
            if (Now90 < to)
            {
                frame = by + Now90;
                if (frame >= to) frame = to;
            }
            else
            {
                frame = Now90 - by;
                if (!(frame > to)) frame = to;
            }
            SetFrame(frame);
        }
        StepOwnButton();
        StepOwnRoute();
        if (ZoomsFC == 0) return;
        float way = (float)(time * ZoomPerMs);
        if (ZoomsFC > 0) ZoomsFC--;
        else
        {
            ZoomsFC++;
            way = -way;
        }
        if (ShownA8 == StarMapA0) StarMapA0.Zoom(way);
        else GalaxyA4.Zoom(way);
    }

    /// <summary>vt+0x68 007C8490(id) (RET 4; raw). EXIT: the player's windows close this one (00695A00(4, 1)), and the camera of the bridge goes home.</summary>
    public override bool OnAction(int id)
    {
        bool held = (EnbGadget.EventFlags & 0x70) != 0;
        switch (id)
        {
            case ActionExit:
                Click();
                (_client40.Player1284 as IEnbPlayerWindows)?.Close(4, true);
                return true;
            case ActionOtherMap:
                Click();
                ShowOther(ShownA8 == StarMapA0 ? 1 : 0);
                return true;
            case ActionResize:
                Click();
                HelpD8!.Close();
                HelpDC!.Close();
                (_client40 as IEnbInterfaceClient).SendUiTrigger(IsLarge9C ? 0x16 : 0x15);
                IsLarge9C = !IsLarge9C;
                ShowResize();
                return true;
            case ActionHelp:
                Click();
                ShowHelp();
                return true;
            case ActionCentre:
                Click();
                ShownA8.GoHome(held);
                return true;
            case ActionGrid:
                Click();
                ShownA8.ToggleGrid();
                return true;
            case ActionLabels:
                Click();
                ShownA8.ToggleShowsAll();
                return true;
            case ActionOwnMarker when _client40.OwnMarks is { } marks:
                Click();
                marks.ToggleAdding();
                return true;
            case ActionBack:
                if (EnbGadget.LastEvent.Key is 0x101 or 0x102 && (ShownA8 as EnbStarMapPip)?.TakesSize(EnbGadget.LastEvent.Key == 0x101 ? 1 : -1) == true) return true; // Not in the original client
                if (EnbGadget.LastEvent.Key == 0x101) ZoomsFC++;
                else if (EnbGadget.LastEvent.Key == 0x102) ZoomsFC--;
                return true;
            case ActionMap:
                return true;
            case ActionZoomIn:
                ZoomsFC = 0xFFFF;
                return true;
            case ActionZoomOut:
                ZoomsFC = -0xFFFF;
                return true;
            case ActionZoomInEnds or ActionZoomOutEnds:
                ZoomsFC = 0;
                return true;
            default:
                return false;
        }
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("TextClick03.wav"u8, 2);

    // In 007C8490: open: it closes; else the one of the map that is shown, above its button.
    private void ShowHelp()
    {
        foreach (var open in (ReadOnlySpan<EnbPopupWindow?>)[HelpD8, HelpDC])
            if (open is { Open7C: true })
            {
                open.Close();
                return;
            }
        var place = ButtonsE0[ActionHelp - 1]!.GetTransform();
        var help = (ShownA8 == GalaxyA4 ? HelpDC : HelpD8)!;
        help.CentreOn(Vector2.Zero);
        var size = help.Window88.GetSize();
        help.CentreOn(new Vector2(place.M14, size.Y * 0.5f + place.M24 + 10f));
        help.SetView(View48, true);
    }

    /// <summary>StarMapViewRefreshCurrentLocationText 007C8E50(always) (RET 4; decompile): the name of the sector; in a station the system, the sector and the station, and no ways. Another sector: the star map
    /// begins anew. Only while the star map is shown; else <paramref name="always"/> hides them. No text and no galaxy are reported (lines 0x2B6 and 0x2BF).</summary>
    private void RefreshPlace(bool always)
    {
        if (SectorB0 is not { } sector)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9FE28, File, 0x2B6);
            return;
        }
        if (!StarMapA0.Active40)
        {
            if (!always) return;
            sector.SetHidden(true);
            foreach (var text in StationB4) text?.SetHidden(true);
            return;
        }
        var galaxy = _client40.Galaxy12A0;
        if (galaxy == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9FE18, File, 0x2BF);
            return;
        }
        if (galaxy->Place7C != _place100)
        {
            _place100 = galaxy->Place7C;
            StarMapA0.Reset();
        }
        else if (!always) return;
        bool inStation = _client40.IsInAvatarPresentation;
        sector.SetHidden(inStation);
        DestinationAC?.SetHidden(inStation);
        foreach (var text in StationB4) text?.SetHidden(!inStation);
        if (!inStation)
        {
            SetText(sector, in galaxy->SectorAC);
            return;
        }
        SetText(StationB4[1], in galaxy->System9C);
        SetText(StationB4[3], in galaxy->SectorAC);
        SetText(StationB4[5], in galaxy->PlaceBC);
        StarMapA0.ClearWays();
    }

    private static void SetText(EnbInterfaceTextElementRenderObj? to, ref readonly EnbHeapString text) => to?.SetTextWidgetText(new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1), 0);

    /// <summary>StarMapViewRefreshDestinationLabel 007C91A0 (decompile): "Dest: " and the name of where the way goes, "?" for one without a name.</summary>
    private void RefreshDestination()
    {
        uint to = StarMapA0.Active40 ? StarMapA0.GetDestination() : 0;
        if (to == _destinationCC) return;
        _destinationCC = to;
        if (to == 0 || _client40.FindClientObjectByObjectId(to) is not { } obj)
        {
            DestinationAC?.SetTextWidgetText("\0"u8, 0);
            return;
        }
        EnbHeapString text = default;
        text.Construct();
        fixed (byte* before = "Dest: \0"u8, unknown = "?\0"u8)
        {
            text.Assign(before);
            var name = obj.FindAuxDataText("Name"u8);
            text.Append(name != null ? name->Value : unknown);
        }
        SetText(DestinationAC, in text);
        text.Destruct();
    }
}
