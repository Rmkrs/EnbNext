using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The view of a station (sbaseview.cpp), made by a whole client from the server's packets on, with the installed files; its rooms are doubles (<see cref="EnbStationTestWorld"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationViewTests : IDisposable
{
    // What a whole client changes for all tests, it keeps and puts back.
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose() => _around.Dispose();

    private static void With(Action<Rig> body) => EnbSClientSequenceTests.With(body);
    private static void Run(EnbSClient client, Rig rig, int frames) => EnbSClientSequenceTests.Run(client, rig, frames);
    private static void End(EnbSClient client) => EnbSClientSequenceTests.End(client);
    private static Guest Begin(Rig rig)
    {
        var client = EnbSClientSequenceTests.Start(rig, new Guest());
        client.IsLoading = false;
        client.SetMode(0);
        Run(client, rig, 2);
        rig.Said.Clear();
        return client;
    }

    /// <summary>Something that can always be finer; each step is one polygon.</summary>
    private sealed class Finer : EnbRenderObjClass
    {
        public int Level;
        public override int GetClassId() => 0x7777;
        public override EnbRenderObjClass Clone() => new Finer();
        public override void PrepareLod(EnbCameraClass camera)
        {
            Level = 1;
            EnbPredictiveLodOptimizer.Add(this);
        }

        public override float GetCost() => Level;
        public override float GetValue() => 1f;
        public override float GetPostIncrementValue() => 1f;
        public override void IncrementLod() => Level++;
        public override void DecrementLod() => Level--;
    }

    /// <summary>0069C725..0069C783: two thirds (00AFD370) of the polygons the client gives, or of those the player has chosen: 8,000 and a hundredth of 32,000 for each step.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItHasTwoThirdsOfThePolygons() => With(rig =>
    {
        var client = Begin(rig);
        Dock(client);
        var view = client.Station!;
        var thing = new Finer();
        thing.AddToScene(view.Scene70!);
        var options = client.Options!;
        byte* byItself = &options.FindBoolean("Graphics_Default"u8)->Value;
        float* chosen = &options.FindFloat("Graphics_Space_Poly"u8)->Value;
        (byte, float) before = (*byItself, *chosen);
        int others = -1; // what else is drawn takes the same number each time
        foreach (var (own, step, polygons) in new[] { (false, 0f, 8000), (true, 50f, client.Graphics.PolyBudget), (false, 50f, 24000), (false, 100f, 40000) })
        {
            (*byItself, *chosen) = (own ? (byte)1 : (byte)0, step);
            thing.Level = 0;
            view.Render(true);
            int left = (int)(polygons * 0.67f) - thing.Level;
            if (others < 0) others = left;
            Assert.InRange(others, 0, 1000);
            Assert.InRange(left, others - 1, others + 1);
        }

        (*byItself, *chosen) = before;
        thing.RemoveFromScene();
        thing.ReleaseRef();
        End(client);
    });

    /// <summary>From 0x4F to the hangar and back into space: the sclient makes the view, its scenes with their cameras, the trade, the group and the buffs in it; the hangar comes when the server has told what there is (0x52), and all of it goes with the view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AStationComesAndGoes() => With(rig =>
    {
        var client = Begin(rig);
        bool HasStyle() => EnbTextStyleManager.Instance!.FindStyle("MouseText_SBASE\0"u8) != null;       // of fa_sbase.ini
        Assert.False(HasStyle());
        Dock(client);
        Assert.True(HasStyle());
        var view = client.Station!;
        Assert.Same(view, client.ActiveView1350);
        Assert.Equal((4, 5, true), (client.Mode, client.StationId1324, client.IsInAvatarPresentation));
        Assert.Equal((0, 5), (view.ViewType18, view.Ambient1F4.Number));
        var ui = view.GetUiCamera()!;
        Assert.Equal((300f, 1000f, 0f, 1f), (ui.ZNear, ui.ZFar, ui.DepthMin, ui.DepthMax));
        // What stands farther than this from the player's eye lies behind the windows, whose parts partly ask the depth.
        static float Depth(EnbCameraClass of, float away) => of.ZFar / (of.ZFar - of.ZNear) * (1f - of.ZNear / away);
        Assert.InRange(Depth(ui, 320f), 0.089f, 0.0894f);
        Assert.True(Depth(view.Camera6C!, 1.2f) > Depth(ui, 320f));
        Assert.Same(client, view.Client4C);
        Assert.Equal((-1, 0, -1), (view.Shown50, view.Wanted54, view.Before58));

        Vector3 At(EnbCameraClass camera)
        {
            camera.ValidateTransform();
            return new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        }

        var (scene, camera, back, backCamera) = (view.Scene70!, view.Camera6C!, view.Scene78!, view.Camera74!);
        Assert.Equal((new Vector3(0.5f), Vector3.One), (scene.Ambient, back.Ambient));
        Assert.Equal((new Vector3(0f, 0f, 100f), new Vector3(0f, 0f, 640f)), (At(camera), At(backCamera)));
        Assert.Equal((1f, 2000f, 1f, 10000f), (camera.ZNear, camera.ZFar, backCamera.ZNear, backCamera.ZFar));
        float Wide(EnbCameraClass of) => float.Round(MathF.Atan(of.ViewPlaneMax.X) * 2f * 57.29578f, 3);
        Assert.Equal((65f, 45f), (Wide(camera), Wide(backCamera)));
        Assert.True(ReferenceEquals(view.Layer7C.Scene1C, view.GetScene()) && view.Layer7C.Camera20 == view.GetUiCamera() && ReferenceEquals(view.Layer80.Scene1C, scene) && view.Layer80.Camera20 == camera);
        Assert.False(view.Layer7C.Clear0C || view.Layer7C.ClearDepth0D || view.Layer80.Clear0C || view.Layer80.ClearDepth0D);
        Assert.Same(view.GetScene(), view.MouseText1B8!.PeekScene());

        var (trade, group, buffs) = (view.Trade1A4!, view.Group1A8!, view.Buffs1AC!);
        Assert.All(new EnbInterfaceWindow[] { trade, group, buffs }, window => Assert.Same(view, window.View48));
        Assert.Equal((false, true, true, true), (trade.Open7C, group.Open7C, buffs.Open7C, group.WithoutButtonsF1));
        List<object?> windows = [];
        for (var node = view.Windows08.Head; node is not null; node = node.Next0) windows.Add(node.Value4);
        object[] ours = [trade, group, buffs];
        Assert.Equal(ours, windows.Where(ours.Contains));

        // The server has not said what there is: no room, whatever is wanted.
        Run(client, rig, 3);
        Assert.Empty(client.Log);
        Assert.Equal((-1, 0), (view.Shown50, view.Wanted54));
        Assert.Null(((IEnbMusicPlace)client).StarbaseRace);

        Tell(client, whose: 2);
        Assert.Equal(2, ((IEnbMusicPlace)client).StarbaseRace);
        Assert.Empty(client.Log);
        client.Countdown = 0;
        client.ActiveView1350!.UpdateView();
        Assert.Equal(["load 0 psd01a", "open 0"], client.Log);
        Assert.Equal(3, client.Countdown);        // three pictures without sound
        var hangar = client.RoomOf(0);
        Assert.Same(hangar, view.Shown60);
        Assert.Same(hangar, ((IEnbServerStation)view).Room60);
        Assert.Same(hangar, ((IEnbCockpitView)view).Object174);
        Assert.Equal((view, scene, 0), ((object?)hangar.View48, (object?)hangar.Mesh84.Model1C!.PeekScene(), view.Shown50));
        Assert.Equal(3, hangar.Count3C);          // its maker's, the list's and the shown one's
        Run(client, rig, 3);
        Assert.Equal(3, hangar.Steps);

        // Out: the server lets him go (0x4F, action 1).
        client.Log.Clear();
        client.Asked.Clear();
        Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
        Assert.Equal((null, 0, 0), ((object?)client.CockpitView135C, client.Mode, client.StationId1324));
        Assert.Same(client.MainView1354, client.ActiveView1350);
        Assert.Equal(["close 0"], client.Log);
        Assert.True(hangar.Gone);
        Assert.Equal((0, 0, 0, 0), (hangar.Count3C, trade.Count3C, group.Count3C, buffs.Count3C));
        Assert.Equal((0, 0, 0, 0), (scene.RefCount, camera.RefCount, back.RefCount, backCamera.RefCount));
        Assert.True(view.Info1B4 == null && view.Windows08.Head is null && view.MouseText1B8 is null && view.Scene70 is null && view.Camera74 is null);
        Assert.Empty(client.Asked);
        Assert.False(HasStyle());
        Run(client, rig, 2);
        End(client);
    });

    /// <summary>0069D030: one room at a time, each made at its first visit; from where the player hears, and the sounds of the room.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneRoomAtATime() => With(rig =>
    {
        var client = Arrive(rig);
        var view = client.Station!;
        client.Log.Clear();
        view.ChangeRoom(1);
        Assert.Equal((0, 1, 0), (view.Shown50, view.Wanted54, view.Before58));
        Assert.Empty(client.Log);                 // with the next frame
        Run(client, rig, 1);
        Assert.Equal(["close 0", "load 1 tbar01_h", "open 1"], client.Log);
        Assert.Equal((1, 1, 0), (view.Shown50, view.Wanted54, view.Before58));
        var (hangar, deck) = (client.RoomOf(0), client.RoomOf(1));
        Assert.Equal((2, 3, false, true), (hangar.Count3C, deck.Count3C, hangar.Open7C, deck.Open7C));
        Assert.Null(hangar.Mesh84.Model1C!.PeekScene());
        Assert.Same(view.Scene70, deck.Mesh84.Model1C!.PeekScene());

        client.Log.Clear();
        view.ChangeRoom(2);
        Run(client, rig, 1);
        view.ChangeRoom(3);
        Run(client, rig, 1);
        view.ChangeRoom(0);
        Run(client, rig, 1);
        Assert.Equal(["close 1", "load 2 tbar01_v", "open 2", "close 2", "load 3 tbar01", "open 3", "close 3", "open 0"], client.Log);
        Assert.Same(hangar, view.Shown60);
        Assert.Equal((3, 3), (hangar.Count3C, view.Before58));

        // The room that is there is not opened anew.
        client.Log.Clear();
        view.ShowRoom(0);
        Assert.Empty(client.Log);

        // The ear is where the camera is, with its axes; the sounds hear of the room.
        var camera = view.Camera6C!;
        var turned = EnbMatrix3D.Identity;
        EnbMatrix3D.ApplyRotationC(ref turned, 0.7f);
        (turned.M14, turned.M24, turned.M34) = (3f, 4f, 5f);
        camera.SetTransform(turned);
        view.ShowRoom(3);
        Assert.Equal((3, 1), (view.Ambient1F4.Channel24, (int)view.Ambient1F4.Byte28));
        EnbMatrix3D ear;
        EnbSoundLibrary.GetListenerTransform(&ear);
        Near(EnbSClient.ListenerOf(camera), ear);       // 00744905 does the same with a sine and a cosine cut to floats
        Assert.NotEqual(turned, ear);

        // One there is not: nothing is shown, but the sounds hear of it.
        client.Log.Clear();
        view.ShowRoom(7);
        Assert.Equal((null, 7, 7, 7), ((object?)view.Shown60, view.Shown50, view.Wanted54, view.Ambient1F4.Channel24));
        view.ShowRoom(-1);
        Assert.Equal((-1, -1, 7), (view.Shown50, view.Wanted54, view.Ambient1F4.Channel24));
        Assert.Equal(["close 3"], client.Log);
        End(client);
        Assert.True(hangar.Gone && deck.Gone);
    });

    /// <summary>0069C5A0: another view takes the room away, and with the view the hangar comes again. A question that stands in the station goes with that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherViewTakesTheRoomAway() => With(rig =>
    {
        var client = Arrive(rig);
        var view = client.Station!;
        view.ChangeRoom(1);
        Run(client, rig, 1);
        client.Log.Clear();

        var question = Assert.IsType<EnbQuestionWindow>(view.Object34);
        Assert.Same(question, client.ShownQuestion);
        Assert.NotSame(question, client.MainView1354!.Object34);
        client.ShownQuestion!.Ask("OK"u8, false, "Well?"u8, 0x140, false, false);
        Run(client, rig, 2);
        Assert.True(question.Open7C);
        Assert.Same(view, question.View48);

        client.ShowView(client.MainView1354);
        Assert.Equal(["close 1"], client.Log);
        Assert.Equal((null, -1, -1, false), ((object?)view.Shown60, view.Shown50, view.Wanted54, question.Open7C));
        Run(client, rig, 2);

        client.ShowView(view);
        Assert.Equal((0, -1), (view.Wanted54, view.Before58));
        Run(client, rig, 1);
        Assert.Equal(["close 1", "open 0"], client.Log);
        End(client);
        Assert.Equal(0, question.Count3C);
    });

    /// <summary>+0x170: the player goes: no room any more, the loading map without names, and the server is asked; it is asked once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerLeaves() => With(rig =>
    {
        var client = Arrive(rig);
        var view = client.Station!;
        client.Log.Clear();
        client.Asked.Clear();
        Assert.False(client.LoadingView!.Byte68);
        view.LeaveStation();
        view.UpdateView();
        Assert.Equal(["close 0"], client.Log);
        Assert.Equal([(1, 5)], client.Asked);
        Assert.True(client.LoadingView.Byte68);
        Assert.Same(view, client.CockpitView135C);      // until the server answers
        view.UpdateView();
        Assert.Equal([(1, 5)], client.Asked);
        client.ResetLoadedMap();
        End(client);
    });

    /// <summary>006A2120 with the installed models: the names of client.exe (00B90F4C, 00B90F3C), the ending "3" before "2", and none where there is no such model.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheModelsOfTheRooms() => With(rig =>
    {
        byte[] image = File.ReadAllBytes(EnbOneRetailHostTests.ClientExecutable);
        uint Number(uint at) => BitConverter.ToUInt32(image, (int)(at - 0x400000));
        string Name(uint at)
        {
            int start = (int)(Number(at) - 0x400000);
            return Encoding.ASCII.GetString(image, start, Array.IndexOf(image, (byte)0, start) - start);
        }

        var client = Arrive(rig);
        var view = client.Station!;
        var assets = EnbW3DAssetManager.Instance!;
        int with = 0, without = 0;
        for (int whose = 0; whose < 10; whose++)
        {
            foreach (int flag in new[] { 0, 0x40, 0x80, 0xC0, 0x13F })
            {
                for (int room = 0; room < EnbStationView.Rooms; room++)
                {
                    // Only this room has the flags, by the number the server has for it (2 and 3 the other way round, as the data have it).
                    int[] flags = new int[5];
                    uint kind = Number(0x00B90F3C + (uint)room * 4);
                    flags[kind switch { 2 => 3, 3 => 2, _ => (int)kind }] = flag;
                    Tell(client, whose, flags);
                    string plain = Name(0x00B90F4C + (uint)(whose + room * 10) * 4);
                    string ending = (flag & 0x80) != 0 ? "3" : (flag & 0x40) != 0 ? "2" : "";
                    var there = ending == "" ? null : assets.CreateRenderObj(plain + ending);
                    if (there is null) without++;
                    else with++;
                    Assert.Equal((whose, room, flag, plain + (there is null ? "" : ending)), (whose, room, flag, view.GetModelName(room)));
                    there?.ReleaseRef();
                    var model = assets.CreateRenderObj(plain);
                    Assert.NotNull(model);
                    model.ReleaseRef();
                }
            }
        }

        Assert.True(with > 0 && without > 10 * 4 * 2, $"{with} with an ending, {without} without");
        End(client);
    });

    /// <summary>What is drawn: the room by its own camera, then the interface and what lies over it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheRoomIsDrawn() => With(rig =>
    {
        var client = Arrive(rig);
        var view = client.Station!;
        Run(client, rig, 4);                      // the pictures without a device
        List<string> drawn = [];
        var room = new Seen("room", drawn);
        var over = new Seen("over", drawn);
        var behind = new Seen("behind", drawn);
        view.Scene70!.AddRenderObject(room);
        view.Scene24!.AddRenderObject(over);
        view.Scene78!.AddRenderObject(behind);
        Assert.Equal(0, view.Render(true));
        Assert.Equal(["room", "over"], drawn);
        Assert.Same(view.Camera6C, room.Camera);
        Assert.Same(view.Camera28, over.Camera);

        // What the picture is heard from is the camera of the room.
        view.Camera6C!.SetPosition(new Vector3(7f, 8f, 9f));
        view.Camera6C.ValidateTransform();
        client.UpdatePicture();
        EnbMatrix3D ear;
        EnbSoundLibrary.GetListenerTransform(&ear);
        Assert.Equal((7f, 8f, 9f), (ear.M14, ear.M24, ear.M34));
        view.Scene70.RemoveRenderObject(room);
        view.Scene24.RemoveRenderObject(over);
        view.Scene78.RemoveRenderObject(behind);
        End(client);
    });

    /// <summary>What a room keeps in the view for the next one, and the sounds it asks for.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatARoomLeavesForTheNext() => With(rig =>
    {
        var client = Arrive(rig);
        IEnbStationView view = client.Station!;
        Assert.Equal((false, false, false, false, false), view.Walk1EC);
        view.Walk1EC = (true, false, true, false, true);
        view.Offset1E0 = new Vector3(1f, 2f, 0f);
        view.ChangeRoom(1);
        Run(client, rig, 1);
        Assert.Equal(((true, false, true, false, true), new Vector3(1f, 2f, 0f), 0), (view.Walk1EC, view.Offset1E0, view.Before58));
        Assert.True(view.Info1B4->FindRoom(3) != null);

        // The station 5 has no file of sounds: that is reported for the room, and nothing for a mesh.
        rig.Said.Clear();
        view.LoadSounds(1, null, default);
        view.LoadMeshSounds(1, null, default);
        Assert.False(view.HasWindow || view.HasTerminal || view.HasPanel);

        // The server tells anew what there is: what it told before goes.
        Tell(client);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        for (int i = 0; i < 5; i++) Tell(client);
        Assert.Equal(blocks, heap->GetUsedBlocks());

        // The station goes, as for a character that has gone: the room on the screen, too.
        var shown = client.RoomOf(1);
        Assert.True(shown.Open7C);
        client.CloseStation(false, 5, 0);
        Assert.True(shown.Gone);
        End(client);
    });

    /// <summary>A hundred stations leave nothing, and a frame in one makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredStationsLeaveNothing() => With(rig =>
    {
        var client = Begin(rig);
        (int, int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread,
            EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 100; i++)
        {
            client.Log.Clear();
            Dock(client);
            Tell(client, i % 3, 0x80, 0x40);
            Run(client, rig, 5);
            Assert.True(client.RoomOf(0).Open7C);
            client.Station!.ChangeRoom(i % 4);
            Run(client, rig, 5);
            Assert.True(client.RoomOf(i % 4).Open7C);
            if (i < 2) EnbAllocations.None(200, () => Run(client, rig, 1));
            Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
            Assert.Null(client.CockpitView135C);
            Run(client, rig, 5);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            rig.Assets.FreeAssets();
            // Each of the twelve stations with its second room has been there once.
            if (i == 12) before = Now();
            if (i > 12 && i % 12 == 0) Assert.Equal((i, before), (i, Now()));
        }

        End(client);
    });

    /// <summary>The client of the game itself: its station has the rooms of the game (<see cref="EnbStationRoomTests"/>).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheStationOfTheGameHasItsRooms() => With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(0);
        Dock(client);
        Tell(client);
        Run(client, rig, 5);
        var view = Assert.IsType<EnbStationView>(client.CockpitView135C);
        Assert.Equal((0, 0), (view.Shown50, Assert.IsType<EnbStationRoom>(view.Shown60).RoomAC));
        Assert.True(view.Group1A8!.Open7C);
        // It ends with the client, too.
        End(client);
        Assert.Null(client.CockpitView135C);
        Assert.Equal(0, view.GetUiCamera()?.RefCount ?? 0);
    });

    private static void Near(in EnbMatrix3D expected, in EnbMatrix3D actual)
    {
        fixed (EnbMatrix3D* a = &expected, b = &actual)
            for (int i = 0; i < 12; i++) Assert.Equal(((float*)a)[i], ((float*)b)[i], 1e-6f);
    }

    private sealed class Seen(string name, List<string> drawn) : EnbRenderObjClass
    {
        public EnbCameraClass? Camera;
        public override string GetName() => name;
        public override int GetClassId() => 5;
        public override EnbRenderObjClass Clone() => this;
        public override bool IsReallyVisible() => true;
        public override bool IsForceVisible() => true;
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Radius = 1e6f };

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            drawn.Add(name);
            Camera = rinfo.Camera;
        }
    }
}
