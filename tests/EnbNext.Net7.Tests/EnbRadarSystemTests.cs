using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Seen = EnbNext.Net7.Tests.EnbGutterRadarTests.Seen;

namespace EnbNext.Net7.Tests;

/// <summary>What the gutter and the star map show of each object, the target and what is under the mouse (radar_system.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRadarSystemTests
{
    private sealed class StarMap : IEnbRadarStarMap
    {
        public bool Has;
        public bool Quiet;
        public EnbClientGameObject? Finds;
        public Action? Begun;
        public EnbStarMapHoverResolver? Mouse;
        public readonly List<string> Said = [];

        public bool IsUnderMouse() => Has;

        public void Begin(EnbClientGameObject? underMouse, EnbStarMapHoverResolver? mouse)
        {
            Mouse = mouse;
            if (mouse != null && Finds != null) mouse.Best = Finds;
            Begun?.Invoke();
            if (!Quiet) Said.Add($"begin {underMouse?.ObjectId ?? 0} {(mouse != null ? "mouse" : "-")}");
        }

        public void Show(in EnbRadarSystemDataCache cache)
        {
            if (!Quiet) Said.Add($"{cache.Object!.ObjectId}");
        }

        public void End(EnbClientGameObject? target, EnbNavigationRoute shown, EnbNavigationRoute warp)
        {
            if (!Quiet) Said.Add($"end {target?.ObjectId ?? 0} {shown.List.Ids.Count} {warp.List.Ids.Count}");
        }
    }

    private sealed class Client : EnbSClient
    {
        public readonly List<string> Lines = [];
        public void PutMode(int mode) => Mode = mode;
        public override void AddChatMessage(int kind, byte* text, bool plain) => Lines.Add($"{kind} {plain} {System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)}");
    }

    /// <summary>The packet 0x9C, from its frame to the radar of the main view.</summary>
    private static void Pass(Radar radar, int index)
    {
        var view = radar.Client.MainView1354!;
        view.Radar80 = radar.System;
        var packet = new EnbPacketTestFrame().Int(index).Make(0x9C);
        Assert.True(packet->Vt->ProcessPacket(packet, radar.Client));
        EnbNext.Net7.Retail.EnbPacket.Delete(packet);
        view.Radar80 = null;
    }

    private sealed class Radar : IDisposable
    {
        public readonly Client Client = new();
        public readonly Seen Seen;
        public readonly EnbRadarSystem System;
        public readonly StarMap Map = new();
        public readonly List<string> Sounds = [];
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedSound = EnbRslSoundSystem.LoadAudioResource;

        public Radar(Rig rig)
        {
            Seen = new Seen(rig, Client);
            System = new EnbRadarSystem(Seen.World.Client);
            EnbRslSoundSystem.LoadAudioResource = (name, mode) => { Sounds.Add(Encoding.Latin1.GetString(name) + " " + mode); return null; };
        }

        public EnbClientGameObject Player => Seen.World.Player;

        public Placed Add(uint id, float x, byte type = 0, float? seen = null, int kind = 1)
        {
            var obj = new Placed(Seen.World.Client, type, id, new Vector3(x, 0f, -100f), 5f);
            Seen.World.Client.AddGameObject(obj);
            if (seen is { } range) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), range, 0, kind, 0);
            Seen.World.Rig.Said.Clear();
            return obj;
        }

        public void PutMouse(float x, float y)
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            Seen.Mouse.Update();
        }

        public void Pass() => System.Refresh(Seen.Radar, Map, Seen.World.Scene);

        public string[] MapSaid()
        {
            Map.Said.Clear();
            Pass();
            return [.. Map.Said];
        }

        public static bool InGutter(EnbClientGameObject obj) => EnbGutterData.FindOrCreate(obj, false)?.IconRenderObject?.PeekScene() is not null;

        public void Dispose()
        {
            EnbRslSoundSystem.LoadAudioResource = _savedSound;
            System.Destroy();
            Seen.Dispose();
        }
    }

    private static EnbRadarChoice? ChoiceOf(EnbClientGameObject obj) => EnbRadarData.FindOrCreate(obj, false)?.Choice;

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_object_is_shown_where_it_belongs() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var ship = radar.Add(3, 10f);
        var other = radar.Add(4, 20f, 1);
        var near = radar.Add(5, 30f, 0x19, 500f);
        var far = radar.Add(6, 40f, 0x19, 1f);
        var never = radar.Add(7, 50f, 0x1C); // can be no target
        var nowhere = radar.Add(8, 60f);
        nowhere.At = new Vector3(0f, float.NaN, 0f);
        // What has navigation data is on the star map, and the player; a ship is not, nor is another player without the option.
        string[] said = radar.MapSaid();
        Assert.Equal("begin 0 -", said[0]);
        Assert.Equal("end 0 0 0", said[^1]);
        Assert.Equal(["5", "6", "9"], said[1..^1].Order());
        Assert.Equal((true, true, true, false, false, false, false),
            (Radar.InGutter(ship), Radar.InGutter(other), Radar.InGutter(near), Radar.InGutter(far), Radar.InGutter(never), Radar.InGutter(nowhere), Radar.InGutter(radar.Player)));
        Assert.Equal(3, radar.System.Count48);
        Assert.Null(EnbGutterData.FindOrCreate(far, false));
        Assert.NotNull(EnbStarMapObjectPresentation.FindOrCreate(far, false));
        Assert.Null(EnbStarMapObjectPresentation.FindOrCreate(ship, false));
        // The target is in the gutter however far it is.
        radar.System.SetTarget(far);
        radar.Pass();
        Assert.Equal((true, 4), (Radar.InGutter(far), radar.System.Count48));
        radar.System.SetTarget(null);
        radar.Pass();
        Assert.Equal((false, 3), (Radar.InGutter(far), radar.System.Count48)); // out again, its data stays
        Assert.NotNull(EnbGutterData.FindOrCreate(far, false));
        // One that is at no place now stays as it was.
        ship.At = new Vector3(float.PositiveInfinity, 0f, 0f);
        radar.Pass();
        Assert.Equal((true, 2), (Radar.InGutter(ship), radar.System.Count48));
        // Without the one or the other.
        radar.System.Refresh(null, radar.Map, radar.Seen.World.Scene);
        Assert.Equal((false, 0), (Radar.InGutter(near), radar.System.Count48));
        radar.System.Refresh(radar.Seen.Radar, null, radar.Seen.World.Scene);
        Assert.Equal((true, 2), (Radar.InGutter(near), radar.System.Count48));
        radar.System.Refresh(null, null, radar.Seen.World.Scene);
        Assert.Equal((true, 0), (Radar.InGutter(near), radar.System.Count48));
        Assert.Empty(rig.Said);
        Assert.Empty(radar.Sounds);
        radar.Seen.World.Client.PlayerObjectId = 77;
        radar.Map.Said.Clear();
        radar.Pass();
        Assert.Equal([$"{0x66}"], rig.Said);
        Assert.Empty(radar.Map.Said);
        radar.Seen.World.Client.PlayerObjectId = 9;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_navigation_point_is_in_the_world_while_it_is_in_range() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var scene = radar.Seen.World.Scene;
        var point = radar.Add(5, 30f, 0x19, 500f);
        var ship = radar.Add(3, 10f);
        foreach (var obj in (Placed[])[point, ship])
        {
            var model = rig.Assets.CreateRenderObj("hud01a")!;
            using (EnbTestJets.Make()) obj.SetRenderObj(model, 0, 1f);
            model.ReleaseRef();
        }
        rig.Said.Clear();
        radar.Pass();
        Assert.Same(scene, point.RenderObject!.PeekScene());
        Assert.Null(ship.RenderObject!.PeekScene()); // who put a ship there is not the radar
        radar.Pass();
        EnbNavigationData.FindOrCreate(point.Address, false)->Signature = 1f;
        radar.Pass();
        Assert.Null(point.RenderObject!.PeekScene());
        radar.Pass();
        Assert.Null(point.RenderObject!.PeekScene());
        // The range of the player's scanner does not count, and the radar does not even find it: it has another name in the tree.
        var range = &((EnbShipAuxData*)radar.Player.AuxDataTree)->CurrentStats.ScanRange;
        range->Value = 5000;
        range->Property.State = 1;
        radar.Pass();
        Assert.Null(point.RenderObject!.PeekScene());
        Assert.Equal(0f, radar.System.ScanRange44);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_options_say_who_is_shown() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var other = radar.Add(4, 20f, 1);
        var options = EnbOptionsManager.Load(9, default, rig.Files);
        radar.System.Options = options;
        rig.Said.Clear();
        options.FindBoolean("Show_Self_Name"u8)->Value = 0;
        options.FindInteger("Starmap_Label"u8)->Value = 1;
        Assert.DoesNotContain("4", radar.MapSaid());
        Assert.Equal((false, 1), (Radar.InGutter(radar.Player), radar.System.Count48));
        options.FindBoolean("Show_Self_Name"u8)->Value = 1;
        options.FindInteger("Starmap_Label"u8)->Value = 2;
        radar.Add(3, 10f);
        Assert.Contains("4", radar.MapSaid());
        Assert.DoesNotContain("3", radar.MapSaid()); // a ship of the game never
        var data = EnbStarMapObjectPresentation.FindOrCreate(other, false)!;
        data.IconRenderObject!.AddToScene(radar.Seen.World.Scene);
        radar.Pass();
        Assert.NotNull(data.IconRenderObject.PeekScene());
        Assert.Equal((true, 3), (Radar.InGutter(radar.Player), radar.System.Count48));
        options.FindInteger("Starmap_Label"u8)->Value = 0;
        Assert.DoesNotContain("4", radar.MapSaid());
        Assert.Null(data.IconRenderObject.PeekScene()); // out of the map again
        // One of the group with 1.
        options.FindInteger("Starmap_Label"u8)->Value = 1;
        var group = &((EnbLocalPlayerAuxData*)radar.Seen.World.Client.LocalPlayer.Player)->GroupInfo;
        ((EnbGroupMemberAuxData*)group->Members.Begin[0])->GameID.Value = 4;
        EnbRadarData.Delete(other.Address);
        Assert.Contains("4", radar.MapSaid());
        EnbRadarSystemDataCache none = default;
        Assert.False(radar.System.ShouldBeInStarMap(ref none));
        Assert.Equal([$"{0x1FA}"], rig.Said);
        options.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_knows_what_is_under_the_mouse() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var ship = radar.Add(3, 10f);
        var target = radar.Add(4, 30f);
        var point = radar.Add(5, -30f, 0x19, 1f);
        radar.PutMouse(0.632f, 0.5f);
        radar.Pass();
        Assert.Same(ship, radar.System.UnderMouse);
        Assert.Equal((EnbRadarChoice.UnderMouse, EnbRadarChoice.None), (ChoiceOf(ship), ChoiceOf(target)));
        Assert.Same(ship, radar.Seen.Radar.Mouse0C.Object40 ?? ship);
        radar.Pass();
        Assert.Same(ship, radar.Seen.Radar.Mouse0C.Object40); // known at the beginning of the next frame
        // In the gutter that does not keep it there: a point that is out of range is gone though the mouse was on it.
        var near = EnbNavigationData.FindOrCreate(ship.Address, true);
        EnbNavigationData.ApplyPacket(near, 1f, 0, 1, 0);
        radar.Pass();
        Assert.False(Radar.InGutter(ship));
        Assert.Null(radar.System.UnderMouse);
        EnbNavigationData.Delete(ship.Address);
        radar.Pass();
        Assert.Same(ship, radar.System.UnderMouse);
        // It becomes the target: it is not under the mouse any more.
        radar.System.SetTarget(ship);
        Assert.Equal((null, ship, EnbRadarChoice.Target), (radar.System.UnderMouse, radar.System.Target, ChoiceOf(ship)));
        radar.System.SetTarget(target);
        Assert.Equal((EnbRadarChoice.None, EnbRadarChoice.Target), (ChoiceOf(ship), ChoiceOf(target)));
        // In the star map it is looked for there; what is found there is in the gutter too, as far as it is.
        radar.Pass();
        Assert.Same(ship, radar.System.UnderMouse);
        radar.Map.Has = true;
        Assert.Equal("begin 0 mouse", radar.MapSaid()[0]); // begun anew
        Assert.Equal((true, null, EnbRadarChoice.None), (radar.System.IsMouseInStarMap4C, radar.System.UnderMouse, ChoiceOf(ship)));
        radar.Map.Finds = point;
        radar.Pass();
        Assert.Same(point, radar.System.UnderMouse);
        Assert.False(Radar.InGutter(point));
        Assert.Equal("begin 5 mouse", radar.MapSaid()[0]);
        Assert.True(Radar.InGutter(point));
        // The player himself is never under it.
        radar.Map.Finds = radar.Player;
        radar.Pass();
        Assert.Null(radar.System.UnderMouse);
        // What goes is neither.
        radar.Map.Finds = point;
        radar.Pass();
        Assert.Empty(rig.Said);
        radar.Seen.World.Client.RemoveGameObject(point.ObjectId)!.Destroy();
        Assert.Null(radar.System.UnderMouse);
        radar.Map.Finds = null;
        Assert.Same(target, radar.System.Target);
        radar.Seen.World.Client.RemoveGameObject(target.ObjectId)!.Destroy();
        Assert.Null(radar.System.Target);
        rig.Said.Clear(); // of the objects, which have no bones
        radar.Pass();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_way_to_the_target_is_shown_and_then_flown() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var client = radar.Seen.World.Client;
        var ship = radar.Add(3, 10f);
        var end = radar.Add(4, 30f, 0x19, 11f);
        var way = radar.Add(5, 15f, 0x19, 11f);
        radar.Pass();
        var player = (EnbClientGameObject)radar.Player;
        uint[] Shown() => radar.System.Shown3C.List.Ids.Entries.ToArray();
        uint[] Warp() => radar.System.Warp40.List.Ids.Entries.ToArray();
        var expected = new EnbNavigationRoute(client);
        expected.Build(0f, player, end);
        Assert.True(expected.List.Ids.Count > 0);
        radar.System.SetTarget(end);
        Assert.Equal(expected.List.Ids.Entries.ToArray(), Shown());
        Assert.Empty(Warp());
        radar.System.SetTarget(ship);
        Assert.Equal([3u], Shown());
        // The warp: not while the server is asked.
        client.Targeting12A4 = null;
        Assert.True(radar.System.PrepareWarp());
        Assert.Equal([$"{0x1D0}"], rig.Said);
        rig.Said.Clear();
        var targeting = client.Targeting12A4 = new EnbTargeting(client);
        radar.System.SetTarget(end);
        targeting.IsPending10 = true;
        Assert.False(radar.System.PrepareWarp());
        Assert.Equal([3u], Warp());
        targeting.IsPending10 = false;
        radar.System.Shown3C.Clear();
        Assert.True(radar.System.PrepareWarp());
        Assert.Equal((expected.List.Ids.Count, radar.System.Warp40.Version1C), (Warp().Length, radar.System.Shown3C.Version1C));
        Assert.Equal(expected.List.Ids.Entries.ToArray(), Shown());
        // What the warp goes to has no way of its own.
        radar.System.SetTarget(ship);
        radar.System.SetTarget(end);
        Assert.Empty(Shown());
        // Past the first point; behind the last the way is over.
        Pass(radar, 0);
        Assert.Equal((0, "starmap_pass_buoy_1.wav 2"), (radar.System.Warp40.List.Current, Assert.Single(radar.Sounds)));
        Assert.NotEmpty(Warp());
        Pass(radar, Warp().Length);
        Assert.Empty(Warp());
        radar.System.SetTarget(null);
        radar.System.SetTarget(end);
        Assert.NotEmpty(Shown());
        // What the warp has passed has a way again.
        radar.System.Warp40.List.Ids.Append(5);
        radar.System.Warp40.List.Ids.Append(4);
        radar.System.SetTarget(way);
        Assert.Empty(Shown());
        Pass(radar, 1);
        radar.System.SetTarget(ship);
        radar.System.SetTarget(way);
        Assert.NotEmpty(Shown());
        radar.System.Refresh();
        Assert.Equal((0, 0), (Shown().Length, Warp().Length));
        // No way: a sound.
        radar.Sounds.Clear();
        radar.System.SetTarget(null);
        end.At = new Vector3(float.NaN, 0f, 0f);
        radar.System.SetTarget(end);
        Assert.Equal(["starmap_path_statement_1.wav 2"], radar.Sounds);
        Assert.Equal([$"{0x116}"], rig.Said);
        expected.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void On_land_the_way_is_both_ends_and_the_target_has_no_arrows() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var end = radar.Add(4, 30f, 0x19, 500f);
        radar.Pass();
        var ui = new EnbClientUiView(new EnbClientUiList());
        var sort = new EnbLocalInterfaceSort(ui, true);
        var gutter = EnbGutterData.FindOrCreate(end, false)!;
        gutter.ShowArrows(true, new EnbGutterRadarTests.Ui(ui));
        Assert.NotNull(gutter.Arrows28);
        radar.Client.PutMode(1);
        radar.System.SetTarget(end);
        Assert.Equal([9u, 4u], radar.System.Shown3C.List.Ids.Entries.ToArray());
        Assert.Null(gutter.Arrows28?.Model00?.PeekScene());
        radar.Client.PutMode(0);
        radar.System.SetTarget(null);
        radar.System.SetTarget(end);
        Assert.NotEqual(9u, radar.System.Shown3C.List.Ids.First[0]);
        sort.Close();
        ui.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_names_of_what_is_under_the_mouse_are_written_when_that_is_on() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var ship = radar.Add(3, 10f);
        var never = radar.Add(4, -30f, 0x1C);
        radar.PutMouse(0.632f, 0.5f);
        radar.Pass();
        Assert.Empty(radar.Client.Lines);
        Assert.Null(EnbGutterData.FindOrCreate(never, false));
        radar.System.ShowsNames4D = true;
        radar.Pass();
        radar.Pass();
        Assert.Equal(["23 False Unknown: RenderObjName: No Render Object"], radar.Client.Lines);
        // What can be no target is found too, and not seen.
        radar.PutMouse(0.168f, 0.5f);
        radar.Pass();
        Assert.Same(never, radar.System.UnderMouse);
        Assert.False(Radar.InGutter(never));
        Assert.Equal(1, radar.System.Count48);
        Assert.Equal(2, radar.Client.Lines.Count);
        radar.Client.Lines.Clear();
        var model = rig.Assets.CreateRenderObj("hud01a")!;
        using (EnbTestJets.Make()) ship.SetRenderObj(model, 0, 1f);
        string name = model.GetName()!;
        model.ReleaseRef();
        rig.Said.Clear();
        radar.PutMouse(0.632f, 0.5f);
        radar.Pass();
        Assert.Equal([$"23 False Unknown: RenderObjName: {name}"], radar.Client.Lines);
        uint blocks = 0;
        for (int i = 0; i < 12; i++)
        {
            radar.PutMouse(0.168f, 0.5f);
            radar.Pass();
            radar.PutMouse(0.632f, 0.5f);
            radar.Pass();
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (i < 2) blocks = used;
            else Assert.Equal(blocks, used);
        }
        Assert.Equal(25, radar.Client.Lines.Count);
        Assert.All(rig.Said, line => Assert.Equal($"{0x57}", line)); // the gutter's, of the one that has no AuxData
        rig.Said.Clear();
        // In the star map only what it finds.
        radar.Map.Has = true;
        radar.Pass();
        Assert.Null(radar.System.UnderMouse);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_main_view_goes_through_it_in_its_lowest_layer() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        radar.Add(3, 10f);
        var view = radar.Client.MainView1354!;
        view.RefreshRadar(radar.Map); // no radar system
        Assert.Null(radar.Client.RadarCount1354);
        view.Radar80 = radar.System;
        view.GutterRadar84 = radar.Seen.Radar;
        view.RefreshRadar(radar.Map); // no world
        Assert.Empty(radar.Map.Said);
        view.GameScene = new EnbGameScene(false);
        var ui = new EnbClientUiView(new EnbClientUiList());
        view.View1C = ui;
        var list = view.GetSortList()!;
        var window = new object();
        list.PushInterface(window);
        list.SetCurrentInterface(window);
        var before = list.Current;
        EnbUiSortSubList? layer = null;
        radar.Map.Begun = () => layer = list.Current;
        rig.Said.Clear();
        view.RefreshRadar(radar.Map);
        Assert.Equal(1, radar.Client.RadarCount1354);
        Assert.Equal(3, radar.Map.Said.Count);
        Assert.Same(list.BottomLayer, layer);
        Assert.NotSame(before, layer);
        Assert.Same(before, list.Current);
        Assert.Empty(rig.Said);
        list.PopInterface(window);
        view.View1C = null;
        ui.ReleaseRef();
        view.GameScene.ReleaseRef();
        view.GameScene = null;
        view.Radar80 = null;
        view.GutterRadar84 = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_main_view_makes_and_frees_both_radars() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var options = EnbOptionsManager.Load(9, default, rig.Files);
        var ship = radar.Add(3, 10f);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint before = 0;
        for (int round = 0; round < 12; round++)
        {
            var view = new EnbMainView { Client = radar.Client };
            view.InitializeRenderResources(dx8, false, 0, options);
            var system = Assert.IsType<EnbRadarSystem>(view.Radar80);
            Assert.Same(options, system.Options);
            Assert.Same(options, view.GutterRadar84!.Options);
            system.SetTarget(ship); // a way, and it listens
            view.ReleaseRenderResources();
            Assert.Null(ship.FirstListener);
            Assert.Equal((null, null), (view.Radar80, view.GutterRadar84));
            view.Destroy();
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) before = used;
            else if (round > 1) Assert.Equal(before, used);
        }
        options.Destroy();
    });

    /// <summary>More of the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_star_map_is_told_the_target_and_which_way_is_which() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var client = radar.Seen.World.Client;
        client.Targeting12A4 = new EnbTargeting(client);
        var ship = radar.Add(3, 10f);
        var end = radar.Add(4, 30f, 0x19, 11f);
        var nowhere = radar.Add(8, 60f, 0x19, 500f);
        nowhere.At = new Vector3(0f, 0f, float.NaN);
        radar.Map.Has = true;
        radar.System.SetTarget(end);
        string[] said = radar.MapSaid();
        int count = radar.System.Shown3C.List.Ids.Count;
        Assert.True(count > 0);
        Assert.Equal($"end 4 {count} 0", said[^1]);
        Assert.DoesNotContain("8", said);
        Assert.False(Radar.InGutter(nowhere));
        Assert.Same(end, radar.Map.Mouse!.Current); // what is the target is not what is looked for
        Assert.True(radar.System.PrepareWarp());
        radar.System.SetTarget(ship);
        Assert.Equal($"end 3 1 {count}", radar.MapSaid()[^1]);
        // It ends while something is under the mouse.
        var system = new EnbRadarSystem(client);
        system.SetUnderMouse(ship);
        var listener = ship.FirstListener;
        Assert.NotNull(listener);
        system.Destroy();
        radar.System.SetTarget(null);
        Assert.Null(ship.FirstListener);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_ends_without_a_trace_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        using var radar = new Radar(rig);
        var client = radar.Seen.World.Client;
        for (uint i = 0; i < 6; i++) radar.Add(20 + i, 5f * i - 20f, (byte)(i & 1));
        var end = radar.Add(4, 30f, 0x19, 11f);
        radar.Add(5, 15f, 0x19, 11f);
        radar.Map.Quiet = true;
        (uint, int) before = default;
        for (int round = 0; round < 102; round++)
        {
            var system = new EnbRadarSystem(client);
            system.Refresh(radar.Seen.Radar, radar.Map, radar.Seen.World.Scene);
            system.SetTarget(end);
            system.PrepareWarp();
            system.Refresh(radar.Seen.Radar, radar.Map, radar.Seen.World.Scene);
            system.Destroy();
            Assert.Null(end.FirstListener);
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 1) before = now;
            else if (round > 1) Assert.Equal(before, now);
        }
        radar.System.SetTarget(end);
        radar.PutMouse(0.5f, 0.5f);
        for (int i = 0; i < 5; i++) radar.Pass();
        EnbAllocations.None(100, radar.Pass);
        radar.Map.Has = true;
        for (int i = 0; i < 5; i++) radar.Pass();
        EnbAllocations.None(100, radar.Pass);
    });
}
