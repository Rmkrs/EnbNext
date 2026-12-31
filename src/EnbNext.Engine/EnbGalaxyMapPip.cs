using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The scene of the galaxy map (0x11C bytes, vtable 00AEEE94 over 00AFD078; galaxy_map_pip.cpp 00B792D4, 0053F390..00540A90): the map (<see cref="EnbGalaxyMapRender"/>) on its background,
/// seen by a camera that goes smoothly to a thing the player clicks, and to the player's system when that changes. Managed as its base.</summary>
public sealed unsafe partial class EnbGalaxyMapPip : EnbMapPip, IEnbGalaxyMapPip
{
    private const uint File = 0x00B792D4;
    private static readonly byte[] DebugArgument = "-GALAXY_MAP_DEBUG"u8.ToArray(); // 00B79248

    /// <summary>00B7923C and 00B79240: how far the camera is tilted when it goes to a thing, and when it goes back: 45 and 20 degrees.</summary>
    private const float TiltTo = 0.7853981852531433f, TiltBack = 0.3490658700466156f;
    /// <summary>What 005406A0 sets +0x110 to: a second at full speed.</summary>
    private const float Pace = 0.001f; // 0x3A83126F
    /// <summary>00AEEE48: how fast the camera goes, at each tenth of its way.</summary>
    private static ReadOnlySpan<float> Speeds => [0.2f, 0.8f, 0.9f, 1f, 1f, 1f, 0.9f, 0.6f, 0.4f, 0.1f, 0.05f];

    /// <summary>+0x50: -GALAXY_MAP_DEBUG: the files are read again each time it opens.</summary>
    private readonly bool _debug50;
    /// <summary>+0x54.</summary>
    internal EnbGalaxyMapRender? Map54;
    /// <summary>+0x58: where the camera looks; +0x94: where it goes to; +0xD0: where it came from.</summary>
    internal EnbGalaxyMapFocalPoint Focus58 = EnbGalaxyMapFocalPoint.Start, To94 = EnbGalaxyMapFocalPoint.Start, FromD0 = EnbGalaxyMapFocalPoint.Start;
    /// <summary>+0x10C: how much of the way it has gone, below 0 when it stands; +0x110: how much for each millisecond.</summary>
    internal float Gone10C = -1f, Pace110 = -1f;
    /// <summary>+0x114 and +0x118: "sm_galaxy" and "sm_grid", counted.</summary>
    internal EnbRenderObjClass? Background114, Grid118;

    /// <summary>ConstructStarMapAlternateView 0053F390(client) (RET 4; raw).</summary>
    public EnbGalaxyMapPip(IEnbInterfaceClient client) : base(client, false)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        Map54 = new EnbGalaxyMapRender(client.Galaxy12A0);
        var arguments = new EnbCommandLineIterator();
        arguments.Reset(0, 0);
        _debug50 = arguments.NextArgMatch(DebugArgument) is not null;
    }

    /// <summary>vt+0 0053F510 -&gt; 0053F540 (raw): the grid, the background, the map, the layout file, then the base.</summary>
    public override void Destroy()
    {
        Drop(ref Grid118);
        Drop(ref Background114);
        if (Map54 is not null)
        {
            Map54.Destroy();
            Map54 = null;
            EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        }
        base.Destroy();
    }

    private static void Drop(ref EnbRenderObjClass? obj)
    {
        if (obj is null) return;
        obj.RemoveFromScene();
        obj.ReleaseRef();
        obj = null;
    }

    /// <summary>vt+4 0053F770(window, place, id) (RET 0xC; raw): as the base; then the background, and the camera sees from 0.01 to 1000.</summary>
    public override bool Attach(EnbInterfaceWindow? window, EnbRenderObjClass? place, int id)
    {
        if (!base.Attach(window, place, id)) return false;
        MakeBackground();
        ConfigureAt(place!);
        Camera0C!.SetClipPlanes(0.01f, 1000f);
        return true;
    }

    /// <summary>vt+0xC 0053F800(on) (RET 4; raw): on: the map is made (with -GALAXY_MAP_DEBUG from the files as they are now), comes into the scene, and the camera stands at the player's
    /// system.</summary>
    public override bool SetActive(bool on)
    {
        if (!base.SetActive(on)) return false;
        if (on)
        {
            if (_debug50) MakeBackground();
            Map54!.Step(_debug50);
            Map54.Open(Scene08, Camera0C);
            GoToSystem(true);
        }
        else Map54!.Close();
        return true;
    }

    /// <summary>vt+0x18 0053F6F0.</summary>
    protected override EnbPipSceneGadget MakeGadget() => new EnbGalaxyMapGadget(this);

    /// <summary>vt+0x1C 0053F920 (raw): the grid into the scene, on the layer of its window, or out of it. (It is not in it at the start.) Without a grid retail reads through a null pointer.</summary>
    public override void ToggleGrid()
    {
        if (Grid118 is not { } grid) return;
        if (grid.PeekScene() is not null)
        {
            grid.RemoveFromScene();
            return;
        }
        var sort = new EnbLocalInterfaceSort(Window3C);
        try { grid.AddToScene(Scene08!); }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x20 0053F4F0.</summary>
    public override void GoHome(bool held) => GoToSystem(false);

    /// <summary>vt+0x24 005408B0 (raw): the whole galaxy, or what the player knows, and the chat says which (00B79364, 00B79318). No galaxy: reported (00B7939C, line 0x1D8).</summary>
    public override void ToggleShowsAll()
    {
        if (Client04 is not { } client || client.Galaxy12A0 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7939C, File, 0x1D8);
            return;
        }
        bool all = EnbGalaxyMapClient.ToggleShowsAll(client.Galaxy12A0, client as EnbClientBase, client.StartId1138);
        fixed (byte* text = all ? "Galaxymap PIP will now show the whole galaxy.\0"u8 : "Galaxymap PIP will now show only areas that you have explored.\0"u8)
            client.GetSClient()?.AddChatMessage(0, text, false);
    }

    /// <summary>0053F9E0 (raw), once a frame while the map is shown: the camera goes on, slowly at both ends of its way; the map has its step and what is under the mouse; and to the player's
    /// system when the sector of the player has changed.</summary>
    public void Step()
    {
        var map = Map54!;
        if (Gone10C >= 0f)
        {
            float tenths = Gone10C * 10f;
            int at = (int)(!(tenths >= 0f) ? 0f : tenths > 9f ? 9f : tenths);
            float slower = Speeds[at], faster = Speeds[at + 1];
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            int time = unchecked((int)(dx8.TextureClock - dx8.PreviousTextureClock));
            float gone = EnbX87.MulI32(time, (float)((faster - slower) * (tenths - at)) + slower) * Pace110 + Gone10C;
            Gone10C = gone;
            if (!(gone >= 1f)) Focus58.Between(FromD0, To94, gone);
            else
            {
                Gone10C = -1f;
                Focus58 = To94;
            }
            Focus58.Apply(Camera0C);
        }
        map.Step(false);
        if (IsMouseInside) map.SetMouse(Gadget38!.Mouse38.X, Gadget38.Mouse38.Y);
        else map.LeaveMouse();
        if (FindSector() is var sector && sector != null && sector->Property.State > 1) GoToSystem(false);
    }

    // "SectorNum" (00B79270) of the player's own tree; another type is reported and none (auxdata.h, line 0x9B).
    private EnbAuxDataValue<int>* FindSector()
    {
        if (Client04?.GetSClient() is not { } client || client.PlayerTree12C0 == null) return null;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.SectorNum);
        return EnbAuxDataTrees.FindValue<int>(client.PlayerTree12C0, &name);
    }

    /// <summary>005404E0(at once) (thunk 0040FE98, RET 4; raw): the camera goes to the system of the player, or stands there at once; the map marks the sector.</summary>
    private void GoToSystem(bool atOnce)
    {
        var map = Map54!;
        map.Step(false);
        var sector = FindSector();
        if (sector != null && sector->Property.State != 0) map.SetHome((uint)sector->Value);
        map.GetHomeView(out var view);
        GoTo(view, TiltBack);
        if (!atOnce) return;
        Gone10C = -1f;
        Focus58 = To94;
        Focus58.Apply(Camera0C);
    }

    /// <summary>005406A0(view, tilt) (thunk 0040B9D3, RET 8; raw): the camera begins its way to where that sphere fills the shorter side of the picture, tilted so far.</summary>
    private void GoTo(in EnbSphereClass view, float tilt)
    {
        float sin = (float)Math.Sin(tilt), cos = (float)Math.Cos(tilt);
        var camera = Camera0C!;
        float wide = camera.GetHorizontalFieldOfView(), high = camera.GetVerticalFieldOfView();
        float half = (high > wide ? wide : high) * 0.5f;
        To94.Set(new EnbMatrix3D
        {
            M11 = 1f, M14 = view.Center.X,
            M22 = cos, M23 = 0f - sin, M24 = view.Center.Y,
            M32 = sin, M33 = cos, M34 = view.Center.Z,
        }, (float)(view.Radius / Math.Tan(half)));
        FromD0 = Focus58;
        Gone10C = 0f;
        Pace110 = Pace;
    }

    /// <summary>0053FE10 (thunk 00414D03).</summary>
    public bool HasThingUnderMouse() => Map54!.HasThingUnderMouse();

    /// <summary>0053FDA0(back) (thunk 00408CB0, RET 4; raw).</summary>
    public void GoToThing(bool back)
    {
        // Next's own.
        if (!back && ChoosesSector is { } chooses && Map54!.Under.Sector is { } sector)
        {
            chooses(sector.Sector->HashId0C);
            return;
        }

        GoTo(Map54!.GetView(back), back ? TiltBack : TiltTo);
    }

    /// <summary>0053FD10(way) (thunk 00417D05, RET 4; raw): within the bounds of the map.</summary>
    public void Pan(in Vector2 way)
    {
        Gone10C = -1f;
        var (least, most) = Map54!.Bounds;
        Focus58.Move(way, least, most);
        Focus58.Apply(Camera0C);
    }

    /// <summary>0053FD60(way) (thunk 0041555A, RET 4; raw).</summary>
    public void Turn(in Vector2 way)
    {
        Gone10C = -1f;
        Focus58.Turn(way);
        Focus58.Apply(Camera0C);
    }

    /// <summary>0053FCA0(way) (thunk 00403ABC, RET 4; raw): at most three times as far as half the map is wide.</summary>
    public void Zoom(float way)
    {
        Gone10C = -1f;
        Focus58.Farthest38 = Map54!.Half * 3f; // 00AE7960
        Focus58.Zoom(way);
        Focus58.Apply(Camera0C);
    }

    /// <summary>0053FE30 (thunk 0040DC56; raw): the background and the grid made anew, as large as the map: the parts of "sm_galaxy" (00B7930C) by <see cref="EnbGalaxyMapClient.Size84"/>, behind the
    /// map; "sm_grid" (00B792B0) twice that, its picture as often. Neither model may be missing (00B792BC, line 0x165; 00B792A8, line 0x16F), a size below 0.0001 is reported and 1
    /// (00B7928C, line 0x175). A grid without a material (00B79284, line 0x186; 00B7927C, line 0x18B) keeps its picture. A grid that was shown is not any more.</summary>
    private void MakeBackground()
    {
        var galaxy = Client04!.Galaxy12A0;
        if (_debug50 && galaxy != null) EnbGalaxyMapClient.LoadLayout(galaxy);
        var assets = EnbW3DAssetManager.Instance!;
        Drop(ref Background114);
        Background114 = assets.CreateRenderObj("sm_galaxy");
        if (Background114 is not { } background)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B792BC, File, 0x165);
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(background, true);
        // In a window of Next's own (OpenOwn) there is no layer of a window it could go to.
        var sort = Window3C is null ? default : new EnbLocalInterfaceSort(Window3C);
        try
        {
            background.AddToScene(Scene08!);
            Drop(ref Grid118);
            Grid118 = assets.CreateRenderObj("sm_grid");
            if (Grid118 is not { } grid)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B792A8, File, 0x16F);
                return;
            }
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(grid, true);
            float scale = galaxy == null ? 0f : galaxy->Size84; // retail reads through a null pointer
            if (!(scale >= 0.0001f))
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7928C, File, 0x175);
                scale = 1f;
            }
            for (int i = 0, count = background.GetNumSubObjects(); i < count; i++)
            {
                var part = background.GetSubObject(i);
                part?.Scale(scale, scale, scale);
                part?.ReleaseRef();
            }
            scale += scale;
            grid.Scale(scale, scale, 1f);
            SetPictures(grid, scale);
            grid.SetTransform(EnbMatrix3D.Identity);
            background.SetTransform(EnbMatrix3D.Identity with { M34 = scale * -0.02500000037252903f }); // 00AEEEC8
        }
        finally { sort.Close(); }
    }

    // 00540121..0054027B: the picture of the grid so many times across it.
    private static void SetPictures(EnbRenderObjClass grid, float times)
    {
        if (grid.GetMaterialInfo() is not { IsNull: false } info)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B79284, File, 0x186);
            return;
        }
        if (info.VertexMaterials.Count == 0 || info.VertexMaterials[0] is not { } material) EnbRetailReport.ReportAssertionFailure(0x00B7927C, File, 0x18B);
        else
        {
            var mapper = new EnbScaleTextureMapperClass(new Vector2(times, times), 0);
            material.Dirty = true;
            material.Mappers[0]?.ReleaseRef();
            material.Mappers[0] = mapper;
        }
        info.ReleaseRef();
    }
}
