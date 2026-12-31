using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The loading view (loadingview.cpp 00691570) and the line between two systems (galaxy_map_robj.cpp 007B3E30), with the installed map and texts.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoadingViewTests : IDisposable
{
    private sealed class Client : IEnbInterfaceClient
    {
        public bool Down;
        public int Resets;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public bool IsPlayerIncapacitated() => Down;
        public void ResetDebugText13C4() => Resets++;
    }

    private readonly IEnbMilesDevice _miles = EnbMiles.Device;
    private readonly EnbMilesSoftwareDevice _device = new();
    private readonly Client _client = new();

    public EnbLoadingViewTests() => EnbMiles.Device = _device;
    public void Dispose() => EnbMiles.Device = _miles;

    // Asks by setting: the answer is what it was.
    private int MixedAhead()
    {
        int now = _device.AIL_set_preference(42, 0);
        _device.AIL_set_preference(42, now);
        return now;
    }

    private EnbLoadingView Make()
    {
        var view = new EnbLoadingView(_client);
        view.Initialize();
        return view;
    }

    private static void Drop(EnbLoadingView view)
    {
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    }

    private static string[] Texts(EnbLoadingView view)
        => [.. new[] { "Source_Text_map_load00\0", "Dest_Text_map_load00\0", "Loading_Text_map_load00\0" }.Select(n =>
            Rig.TextOf(EnbAttachedTexts.Instance!.Get(System.Text.Encoding.ASCII.GetBytes(n), view.Map58)))];

    [InstalledRetailFact(windowsOnly: true)]
    public void The_way_from_one_system_to_another_is_on_the_map() => Rig.With(rig =>
    {
        var view = Make();
        Assert.False(view.Byte68);
        view.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
        var map = view.Map58!;
        var ui = view.GetScene()!;
        Assert.Equal((true, false), (view.Byte68, view.WithoutNames69));
        Assert.Equal(["Now leaving Earth Station", "Entering Glenn (Alpha Centauri)"], Texts(view)[..2]);
        int from = map.GetBoneIndex("Sol"), to = map.GetBoneIndex("Alpha_Centauri");
        Assert.True(from != 0 && to != 0 && from != to);
        Assert.Equal((from, to), (map.GetSubObjectBoneIndex(view.Source60!), map.GetSubObjectBoneIndex(view.Destination5C!)));
        Assert.Equal(("map_from", "map_select"), (view.Source60!.GetName()!.ToLowerInvariant(), view.Destination5C!.GetName()!.ToLowerInvariant()));
        Assert.Equal(1, EnbAttachedTexts.Instance!.Get("Loading_Text_map_load00\0"u8, map).GetStaticSortLevel());
        Assert.Equal((16, true), (MixedAhead(), rig.Assets.AutoLoad));
        Assert.False(EnbMeshModelClass.PriGradientFix);

        // The line: red when it is all there, black at first, from mark to mark.
        var line = view.Line64!;
        Assert.Equal((new Vector3(1f, 0f, 0f), Vector3.Zero, 0f, false), (line.ColourE8, line.LineRenderer.Color, line.PartF8, line.FadesOutF4));
        Vector3 a = EnbGalaxyLineRenderObj.PlaceOf(view.Source60), b = EnbGalaxyLineRenderObj.PlaceOf(view.Destination5C);
        Assert.Equal((a, b), (line.PointLocations[0], line.PointLocations[line.PointLocations.Count - 1]));
        Assert.Equal((ui, ui), (map.PeekScene(), line.PeekScene()));
        Assert.Empty(rig.Said);
        Drop(view);
        Assert.Equal(0, EnbAttachedTexts.Instance.Count);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_fog_and_with_music_alone() => Rig.With(rig =>
    {
        var view = Make();
        Assert.Equal((false, false), (view.View1C!.Scene.FogEnabled, view.Scene24!.FogEnabled));
        var engine = EnbWWAudio.Engine;
        var own = EnbWWAudioClass.ConstructFields(EnbRetailHeap.AllocateMemory<EnbWWAudioClass>());
        try
        {
            EnbWWAudio.Engine = own;
            own->IsRenderGateSet = false;
            EnbMeshModelClass.PriGradientFix = true;
            view.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
            Assert.Equal((true, false), (own->IsRenderGateSet, EnbMeshModelClass.PriGradientFix));
        }
        finally { EnbWWAudio.Engine = engine; }
        EnbRetailHeap.FreeMemory(own);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_texts_go_by_which_names_there_are() => Rig.With(rig =>
    {
        var view = Make();
        void Expect(string from, string to, ReadOnlySpan<byte> fs, ReadOnlySpan<byte> fy, ReadOnlySpan<byte> ts, ReadOnlySpan<byte> ty)
        {
            view.Begin(fs, fy, ts, ty);
            Assert.Equal([from, to], Texts(view)[..2]);
            Assert.Null(view.Line64);
        }
        Expect("Now leaving Luna", "Docking with Net-7 SOL", "Luna"u8, default, "Net-7 SOL"u8, default);
        Expect("Now leaving ", "Entering  (Sol)", default, "Sol"u8, default, "Sol"u8);
        Assert.Equal((1, 0), (view.Destination5C!.GetContainer() is null ? 0 : 1, view.Source60!.GetContainer() is null ? 0 : 1)); // the same system has one mark
        Expect("", "Docking with A place", default, default, "A place"u8, default);
        Expect("Now leaving here", "", "here"u8, default, default, default);
        // A system the map does not have: no mark, no line.
        Expect("Now leaving a", "Entering b (Nowhere At All)", "a"u8, "Sol"u8, "b"u8, "Nowhere At All"u8);
        // Names no server should send: cut where retail's buffers end.
        var much = new byte[3000];
        much.AsSpan().Fill((byte)'x');
        view.Begin(much, much, much, much);
        Assert.Equal((0x3FF, 0x3FF), (Texts(view)[0].Length, Texts(view)[1].Length));
        Assert.Empty(rig.Said);

        // Without a name: the two texts are not shown.
        view.BeginWithoutNames();
        Assert.Equal((true, true), (view.Byte68, view.WithoutNames69));
        foreach (string part in (string[])["text00", "text01"])
        {
            var found = view.Map58!.GetSubObjectByName(part)!;
            Assert.True(found.IsHidden(), part);
            found.ReleaseRef();
        }
        Assert.True(view.Destination5C is null && view.Source60 is null && view.Line64 is null);
        view.End();
        Assert.Equal((false, 8), (view.Byte68, MixedAhead()));
        Assert.Null(view.Map58);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_second_another_point_and_a_disabled_ship_takes_the_map_away() => Rig.With(rig =>
    {
        var view = Make();
        view.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
        rig.Now += 5000;
        view.Render(true);
        string first = Texts(view)[2];
        Assert.StartsWith("Loading.", first);
        for (int i = 0; i < 7; i++)
        {
            string before = Texts(view)[2];
            rig.Now += 1000;
            view.Render(true);
            Assert.Equal(before, Texts(view)[2]); // not more than a second
            rig.Now += 1;
            view.Render(true);
            Assert.Equal("Loading" + new string('.', before.Length - 7 == 5 ? 1 : before.Length - 6), Texts(view)[2]);
        }
        Assert.Equal(15, _client.Resets);
        Assert.Equal(EnbTimerOrigin.GetMilliseconds(), rig.Assets.Dx8!.TextureClock);

        // A step of this view makes nothing, a changed text included.
        EnbAllocations.None(200, () =>
        {
            rig.Now += 300;
            view.Render(true);
        });
        Assert.Equal((1f, new Vector3(1f, 0f, 0f)), (view.Line64!.PartF8, view.Line64.LineRenderer.Color));

        _client.Down = true;
        rig.Now += 10;
        view.Render(true);
        Assert.Equal((false, 8), (view.Byte68, MixedAhead()));
        Assert.True(view.Map58 is null && view.Line64 is null);
        Drop(view);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_line_comes_in_a_second_and_fades_in_one() => Rig.With(rig =>
    {
        var from = new EnbSegmentedLineClass();
        var to = new EnbSegmentedLineClass();
        to.SetPosition(new Vector3(3f, 4f, 0f));
        var ini = EnbRenderStateListStore.ReadIni(rig.Files, "galaxy_map_c.ini")!;
        var line = new EnbGalaxyLineRenderObj();
        var red = new Vector3(0.5f, 1f, 0.25f);
        Assert.False(line.Initialize(ini, "SectorLoadLine", red, null, to));
        Assert.False(line.Initialize(ini, "SectorLoadLine", red, from, null));
        Assert.False(line.Initialize(ini, "No such section", red, from, to));
        Assert.Equal(["369", "370", "377"], rig.Said);
        rig.Said.Clear();
        Assert.True(line.Initialize(ini, "SectorLoadLine", red, from, to));
        // A second one, so far away that the texture needs more pieces.
        float tile = line.GetTextureTileFactor();
        int pieces = line.PointLocations.Count - 1;
        Assert.True(pieces >= 1 && tile > 0f);
        to.SetPosition(new Vector3(30000f, 40000f, 0f));
        Assert.True(line.Initialize(ini, "SectorLoadLine", red, from, to));
        int more = line.PointLocations.Count - 1;
        Assert.True(more > 4 * pieces && BitOperations.IsPow2(more), more + " " + pieces);
        Assert.Equal(10000f, line.GetTextureTileFactor() * more / (tile * pieces), 1);
        var other = new EnbSegmentedLineClass();
        other.SetTextureTileFactor(256f);
        float most = other.GetTextureTileFactor();
        other.ReleaseRef();
        Assert.True(line.GetTextureTileFactor() <= most && line.GetTextureTileFactor() > most / 2, line.GetTextureTileFactor() + " " + most);
        Assert.Equal(15000f, line.PointLocations[more / 2].X, 0);
        Assert.Equal(new Vector3(30000f, 40000f, 0f), line.PointLocations[more]);
        // Two places that are no places.
        foreach (float far in (float[])[float.PositiveInfinity, 1e9f])
        {
            to.SetPosition(new Vector3(far, 0f, 0f));
            Assert.False(line.Initialize(ini, "SectorLoadLine", red, from, to));
        }
        to.SetPosition(new Vector3(3f, 4f, 0f));
        Assert.True(line.Initialize(ini, "SectorLoadLine", red, from, to));

        void Step(uint time, float part)
        {
            rig.Pass(time);
            var rinfo = new EnbRenderInfoClass();
            line.Render(ref rinfo);
            Assert.Equal((part, red * part), (line.PartF8, line.LineRenderer.Color));
        }
        rig.Pass(0);
        Step(0, 0f);
        Step(250, 0.25f);
        Step(500, 0.75f);
        Step(500, 1f);
        line.SetColor(new Vector3(9f, 9f, 9f));
        rig.Pass(20);
        var info = new EnbRenderInfoClass();
        line.Render(ref info);
        Assert.Equal(new Vector3(9f, 9f, 9f), line.LineRenderer.Color); // all there: left alone
        line.FadesOutF4 = true;
        Step(250, 0.75f);
        Step(2000, 0f);
        line.ReleaseRef();
        from.ReleaseRef();
        to.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_times_leave_nothing_behind() => Rig.With(rig =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int before = 0, nodes = 0;
        for (int i = 0; i < 102; i++)
        {
            var view = Make();
            for (int k = 0; k < 2; k++)
            {
                if (i % 3 == 0) view.BeginWithoutNames();
                else view.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
                rig.Now += 700;
                view.Render(true);
            }
            var map = view.Map58!;
            map.AddRef();
            if (i % 2 == 0) view.End();
            Drop(view);
            Assert.Equal(1, map.RefCount);
            map.ReleaseRef();
            if (i == 5) (before, nodes) = (EnbMaterialBlocks.LiveOfThread is var live ? (int)live : 0, EnbBridgeMeshPoolNode.TotalCount);
        }
        Assert.Equal((before, nodes), ((int)EnbMaterialBlocks.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount));
        Assert.Equal(0, EnbAttachedTexts.Instance!.Count);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_map_load00.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_a_client_or_a_map_it_is_told() => Rig.With(rig =>
    {
        var view = new EnbLoadingView(null);
        Assert.Equal(["52"], rig.Said);
        view.Initialize();
        rig.Said.Clear();
        rig.Assets.FileFactory = new EnbRetailStaticMeshesTests.Files("nothing", []);
        view.Begin("a"u8, "b"u8, "c"u8, "d"u8);
        Assert.Contains("0", rig.Said);
        Assert.Equal((false, true), (view.Byte68, view.Map58 is null));
        view.Render(true);
        view.End();
        Drop(view);
        rig.Assets.FileFactory = rig.Files;
    });
}
