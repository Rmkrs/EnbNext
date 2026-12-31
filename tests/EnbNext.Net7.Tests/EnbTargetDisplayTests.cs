using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The scanner's display of the target (ui_mfd.cpp, ui_mfdm.cpp), what can be mined from it (ui_mfd_extended_context_*.cpp) and the gauges of a ship's health, on the installed
/// model of the scanner.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTargetDisplayTests
{
    private sealed class View : EnbClientView;

    private class Client : IEnbInterfaceClient, IEnbGameObjectClient
    {
        public readonly List<string> Sent = [];
        public readonly Dictionary<uint, EnbItemDefinition> Items = [];
        public EnbClientGameObject? Player;
        public EnbLocalPlayerTrees Trees;
        public uint Now = 1000;
        public bool HasTargeting = true, HasLight = true;

        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => Player;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => Now;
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
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public EnbAuxDataObject* PlayerTree12C0 => Trees.Player;
        public EnbItemDefinition? FindItem(uint id) => Items.GetValueOrDefault(id);
        public int SpacePolygons => 20000;
        public bool ClearTarget12A4()
        {
            if (HasTargeting) Sent.Add("clear");
            return HasTargeting;
        }
        public bool GetSectorLight(out Vector3 colour, out float intensity)
        {
            (colour, intensity) = (new Vector3(0.5f, 0.25f, 0.125f), 0.75f);
            return HasLight;
        }

        uint IEnbGameObjectClient.Time10BC => Now;
        float IEnbGameObjectClient.ZMin10D4 => -1e6f;
        float IEnbGameObjectClient.ZMax10D8 => 1e6f;
        float IEnbGameObjectClient.XMin10DC => -1e6f;
        float IEnbGameObjectClient.YMin10E0 => -1e6f;
        float IEnbGameObjectClient.XMax10E4 => 1e6f;
        float IEnbGameObjectClient.YMax10E8 => 1e6f;
        EnbClientGameObject? IEnbGameObjectClient.FindObject(uint id) => null;
        void IEnbGameObjectClient.RemoveGameObjectAndNotify(uint id) { }
        uint IEnbGameObjectClient.Id112C => 7;
        IEnbMainViewSClient? IEnbGameObjectClient.GetSClient() => null;
        EnbEffectBase? IEnbGameObjectClient.FindLiveEffectById(uint id) => null;
    }

    /// <summary>One whose table of the skills gives this number. All others have the installed one, by the interface's own way.</summary>
    private sealed class OddSkill(int number) : Client, IEnbInterfaceClient
    {
        int IEnbInterfaceClient.FindSkill(byte* name) => number;
    }

    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        public readonly Rig Rig;
        public readonly Client Client = new();
        public readonly View View;
        public readonly EnbRenderObjClass Model;
        public EnbTargetDisplay Display;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Client.Sent.Add("sound " + Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
                return null;
            };
            EnbSkillNames.Forget();
            Client.Trees.Initialize(7);
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Model = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI08A")!;
            Client.Player = Object(7, 1);
            Display = MakeDisplay(Model);
        }

        public EnbTargetDisplay MakeDisplay(EnbRenderObjClass model)
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            var display = new EnbTargetDisplay(View, model, in layer);
            layer.Release();
            display.Load();
            View.Attach(display);
            return display;
        }

        public static void Free(EnbInterfaceWindow window)
        {
            window.SetView(null, false);
            window.Release();
        }

        public EnbClientGameObject Object(uint id, byte type) => EnbClientGameObject.Create(Client, type, id);

        /// <summary>One with a look.</summary>
        public EnbClientGameObject Seen(uint id, byte type)
        {
            var obj = Object(id, type);
            var box = EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan")!;
            using (EnbTestJets.Make()) obj.SetRenderObj(box, 0, 1f);
            Rig.Said.Clear();
            return obj;
        }

        public void Drop(EnbClientGameObject obj)
        {
            obj.Destroy();
            Rig.Said.RemoveAll(x => x == "635");
        }

        public void Mineral(EnbClientGameObject rock, int slot, uint id, int count)
        {
            var item = (EnbItemAuxData*)((EnbHarvestableAuxData*)rock.AuxDataTree)->HarvestableResources.Begin[slot];
            Set(&item->ItemTemplateID, (int)id);
            Set(&item->StackCount, count);
        }

        public void Know(uint id, string name)
        {
            EnbHeapString a = default, none = default;
            fixed (byte* p = Encoding.Latin1.GetBytes(name + "\0")) a.Construct(p);
            none.Construct();
            Client.Items[id] = new EnbItemDefinition(id, 1, 2, null, 3, -1, 4, 4, 5, 6, 7, 8, in a, in none, in none);
            a.Destruct();
        }

        public void SetProspect(int level)
        {
            // Its place in the installed table of the skills.
            fixed (byte* name = "Prospect\0"u8)
            {
                int place = EnbSkillNames.Find(name);
                Assert.InRange(place, 0, 63);
                Set(&((EnbSkillAuxData*)((EnbLocalPlayerAuxData*)Client.Trees.Player)->RPGInfo.Skills.Begin[place])->Level, level);
            }
        }

        /// <summary>A frame of the window, on its own layer, as the view runs it.</summary>
        public void Step()
        {
            var sort = new EnbLocalInterfaceSort(Display);
            try { Display.Step(); }
            finally { sort.Close(); }
        }

        public string[] Took()
        {
            string[] sent = [.. Client.Sent];
            Client.Sent.Clear();
            return sent;
        }

        public (string, string) Text => (TextOf(0), TextOf(1));
        public string TextOf(int line) => Rig.TextOf(Display.Lines[line].Text40!);

        public void Dispose()
        {
            Free(Display);
            Drop(Client.Player!);
            foreach (var item in Client.Items.Values) item.Destroy();
            Model.ReleaseRef();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Client.Trees.Destroy();
            EnbSkillNames.Forget();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
        }
    }

    // The value came with an update.
    private static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        rig.Said.Clear();
        stage.Took();
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_on_the_installed_model() => On(s =>
    {
        var d = s.Display;
        Assert.Empty(s.Rig.Said);
        Assert.Equal((3, 0), (d.Monitors.Length, d.PageE0));
        Assert.NotNull(d.Picture17C);
        Assert.NotNull(d.First180);
        Assert.NotNull(d.Second184);
        Assert.Equal((" ", " "), s.Text);
        for (int i = 0; i < 2; i++) Assert.Equal("MFD_INFO_VALUE_0" + i, Encoding.Latin1.GetString(d.Lines[i].Text40!.Style.Name.Text));
        // The scanner has no gauge of the energy; the three buttons and the two others are in the window's list.
        Assert.Equal((false, true, true, 5), (d.GaugesC8!.Energy1C.Present60, d.GaugesC8.Shield20.Present60, d.GaugesC8.Hull24.Present60, d.Gadgets64.Count));
        // Each name the code asks for, against the installed model.
        foreach (string name in new[] { "SCANNER_CLICK", "INFO00_CLICK", "INFO01_CLICK", "scanner_click", "shield_bar0", "shield_bar1", "hull_bar0", "hull_bar1", "FRAME_SELECT" })
        {
            var part = s.Model.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part!.ReleaseRef();
        }
        // The places the two lines and the lines of what can be mined name in their ini files.
        var styles = EnbTextStyleManager.Instance!;
        foreach (string name in new[] { "MFD_INFO_VALUE_00", "MFD_INFO_VALUE_01", "TEXT00_HARV", "TEXT01_HARV", "TEXT02_HARV", "TEXT03_HARV", "TEXT04_HARV", "TEXT05_HARV", "TEXT06_HARV" })
        {
            var style = styles.FindStyle(Encoding.Latin1.GetBytes(name + "\0"));
            Assert.True(style is not null, name);
            string place = Encoding.Latin1.GetString(style!.String10.Text);
            if (place.Length == 0) continue;
            var part = s.Model.GetSubObjectByName(place);
            Assert.True(part is not null, name + " at " + place);
            part!.ReleaseRef();
        }
        Assert.Null(styles.FindStyle("TEXT07_HARV\0"u8));
    });

    internal static void Place(EnbClientGameObject obj, Vector3 at, Vector3 velocity = default, float turn = 0f)
    {
        var update = new EnbSimplePositionalData { Time = 1000, Position = at, Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn), Velocity = velocity };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbSimplePositionState.New(&update);
    }

    private static EnbShipAuxData* ShipOf(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;

    private static void Name(EnbClientGameObject ship, string name)
    {
        var text = &ShipOf(ship)->Name;
        EnbRuntimeHeap.Free(text->Value);
        fixed (byte* p = Encoding.Latin1.GetBytes(name + "\0")) text->Value = EnbRuntimeHeap.StrDup(p);
        text->Property.State = 2;
    }

    // The value of a gauge that goes on by itself: it stands.
    private static void Set(EnbAuxDataInterpolatedFloat* value, float to)
    {
        value->StartValue.Value = to;
        value->ChangePerTick.Value = 0f;
        value->Object.Property.Vt->FinalizeIncomingUpdate(&value->Object.Property, &value->Object.Property);
        value->Object.Property.State = 2;
    }

    private static void Click(Stage s, int id, bool right = false)
    {
        uint before = EnbGadget.EventFlags;
        EnbGadget.EventFlags = right ? 0x10u : 1u;
        Assert.True(s.Display.OnAction(id));
        EnbGadget.EventFlags = before;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_lines_tell_the_name_and_the_distance() => On(s =>
    {
        var ship = s.Seen(40, 0);
        Name(ship, "Bogeril");
        Place(s.Client.Player!, default);
        Place(ship, new Vector3(3000f, 0f, 0f));
        s.Client.Player!.Radius = ship.Radius = 100f;
        s.Display.SetTarget(ship);
        Assert.Equal(["sound targety1.wav"], s.Took());
        Assert.Equal(("Bogeril", "Dist: 2.80k"), s.Text);
        Assert.Equal((EnbTargetReadout.Name, EnbTargetReadout.Distance), (s.Display.Lines[0].Field44, s.Display.Lines[1].Field44));
        s.Display.SetTarget(ship); // the same: nothing
        Assert.Empty(s.Took());
        // It goes on by itself, each frame.
        Place(ship, new Vector3(0f, 1234f, 0f));
        Name(ship, "Bogeril the Second, whose name is much longer than the sixty-three characters of a line");
        s.Step();
        Assert.Equal(("Bogeril the Second, whose name is much longer than the sixty-thr"[..63], "Dist: 1.03k"), s.Text);
        // What is no ship, station or rock is not told of.
        var odd = s.Seen(41, 0x14);
        s.Display.SetTarget(odd);
        Assert.Equal((" ", " "), s.Text);
        Assert.Equal((EnbTargetReadout.None, EnbTargetReadout.None), (s.Display.Lines[0].Field44, s.Display.Lines[1].Field44));
        Assert.True(s.Display.Lines[0].Text40!.IsHidden() && s.Display.Lines[1].Text40!.IsHidden());
        // The target goes, and with it all of it.
        s.Display.SetTarget(ship);
        Assert.False(s.Display.Lines[0].Text40!.IsHidden() || s.Display.Lines[1].Text40!.IsHidden());
        s.Drop(ship);
        Assert.Null(s.Display.Target88);
        Assert.Equal((" ", " "), s.Text);
        Assert.All(s.Display.Monitors.ToArray(), m => Assert.False(m.IsAvailable));
        s.Drop(odd);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_line_goes_from_kind_to_kind() => On(s =>
    {
        var ship = s.Seen(40, 0);
        Name(ship, "Bogeril");
        Place(s.Client.Player!, default, new Vector3(0f, 0.25f, 0f));
        Place(ship, new Vector3(3000f, 0f, 0f), new Vector3(0.1f, 0f, 0f), 0.5f);
        s.Client.Player!.Radius = ship.Radius = 100f;
        Set(&ShipOf(ship)->MaxShieldPower, 1500f);
        Set(&ShipOf(ship)->ShieldPercent, 0.5f);
        s.Display.SetTarget(ship);
        s.Took();
        var seen = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            Click(s, 3);
            seen.Add($"{(int)s.Display.Lines[1].Field44} {s.TextOf(1)}");
        }
        Assert.Equal(Enumerable.Repeat("sound TextClick01.wav", 10), s.Took());
        Assert.Equal(new[] { "4 ETA: 11s", "5 Dir: 61", "6 Same Dir: < 29 ", "10 SP Cur: 750", "11 SP Max: 1500", "12 SP %: 50", "13 Vel: 100", "1 Bogeril", "2 Turn To: < 0 >", "3 Dist: 2.80k" }, seen);
        // Back, with the right button; the first line is on its own.
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(seen[9 - i], $"{(int)s.Display.Lines[1].Field44} {s.TextOf(1)}");
            Click(s, 3, true);
        }
        Assert.Equal("Bogeril", s.TextOf(0));
        Click(s, 2, true);
        Assert.Equal("Vel: 100", s.TextOf(0));
        // Of the player himself there is no distance, no time and no turn.
        using (EnbTestJets.Make()) s.Client.Player.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan"), 0, 1f);
        s.Rig.Said.Clear();
        s.Display.SetTarget(s.Client.Player);
        Assert.Equal(" ", s.TextOf(1));
        Click(s, 3);
        Assert.Equal(EnbTargetReadout.Direction, s.Display.Lines[1].Field44);
        // (Nobody has told of his shield: from the direction to the velocity, and back.)
        Click(s, 3);
        Assert.Equal(EnbTargetReadout.Velocity, s.Display.Lines[1].Field44);
        Click(s, 3, true);
        Assert.Equal(EnbTargetReadout.Direction, s.Display.Lines[1].Field44);
        // Without a player's object there is no kind with a value: the line stays (retail never comes back).
        var player = s.Client.Player;
        s.Client.Player = null;
        Click(s, 3);
        Click(s, 3, true);
        Assert.Equal(EnbTargetReadout.Direction, s.Display.Lines[1].Field44);
        s.Client.Player = player;
        // Without a target a click does nothing, and there is no sound when it goes.
        s.Took();
        s.Display.SetTarget(null);
        Assert.Empty(s.Took());
        foreach (int id in new[] { 1, 2, 3 }) Click(s, id);
        Assert.Empty(s.Took());
        Assert.False(s.Display.OnAction(4) || s.Display.OnAction(0));
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_time_of_arrival() => On(s =>
    {
        var ship = s.Seen(40, 0);
        s.Client.Player!.Radius = ship.Radius = 0f;
        Place(ship, new Vector3(3000f, 0f, 0f));
        Place(s.Client.Player, default, new Vector3(0.1f, 0f, 0f));
        s.Display.SetTarget(ship);
        Click(s, 3);
        Assert.Equal((EnbTargetReadout.ArrivalTime, "ETA: 30s"), (s.Display.Lines[1].Field44, s.TextOf(1)));
        string At(float distance, float speed)
        {
            Place(ship, new Vector3(distance, 0f, 0f));
            Place(s.Client.Player, default, new Vector3(speed, 0f, 0f));
            s.Step();
            return s.TextOf(1);
        }
        Assert.Equal(["ETA: 1m40s", "ETA: 59m59s", "ETA: +1hr", "ETA: ???", "ETA: 0s"], new[] { At(10000f, 0.1f), At(359950f, 0.1f), At(900000f, 0.1f), At(900000f, 0f), At(0f, 0.1f) });
        Assert.Equal("ETA: +1hr", At(360050f, 0.1f));
        // From surface to surface; not below nothing.
        ship.Radius = 1000f;
        Assert.Equal("ETA: 10s", At(2010f, 0.1f));
        s.Client.Player.Radius = 500f;
        Assert.Equal("ETA: 5s", At(2010f, 0.1f));
        Assert.Equal("ETA: 0s", At(50f, 0.1f));
        s.Display.SetTarget(null);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_target_is_seen_in_the_glass() => On(s =>
    {
        var ship = s.Seen(40, 0);
        var picture = (EnbTargetSceneMonitor)s.Display.Monitors[1];
        Place(s.Client.Player!, default);
        Place(ship, new Vector3(3000f, 0f, 0f));
        s.Model.SetPosition(new Vector3(30f, 20f, 0f));
        s.Display.Open();
        Assert.Equal(0, s.Display.PageE0); // nothing to show
        s.Display.SetTarget(ship);
        Assert.Equal((1, ship.RenderObject), (s.Display.PageE0, picture.Proxy54.Wrapped));
        Assert.Same(picture.Scene0C, picture.Proxy54.PeekScene());
        Assert.Null(ship.RenderObject!.PeekScene()); // it stays where it is
        Assert.Equal((new Vector3(0.5f, 0.25f, 0.125f), 0.75f), (picture.Light50.Diffuse, picture.Light50.Intensity));
        Vector2 size = picture.Camera08.ViewportMax - picture.Camera08.ViewportMin;
        Assert.True(size.X is > 0f and < 1f && size.Y is > 0f and < 1f, size.ToString());
        // Over the glass, a tenth of the polygons.
        var glass = s.Model.GetSubObjectByName("scanner_click")!;
        Vector3 at = EnbTargetMonitor.PlaceOf(glass);
        glass.ReleaseRef();
        Vector2 middle = (picture.Camera08.ViewportMax + picture.Camera08.ViewportMin) * 0.5f;
        Assert.Equal((at.X + 320f) / 640f, middle.X, 0.0001f);
        Assert.Equal((240f - at.Y) / 480f, middle.Y, 0.0001f);
        Assert.NotEqual(0f, at.X);
        Assert.NotEqual(0f, at.Y);
        Assert.Equal(2000f, s.View.GetSortList()!.PipPolyBudget);
        Assert.InRange(picture.Camera08.ViewPlaneMax.X / picture.Camera08.ViewPlaneMax.Y, size.X * 640f / (size.Y * 480f) * 0.999f, size.X * 640f / (size.Y * 480f) * 1.001f);
        s.Step();
        var sphere = picture.Proxy54.GetBoundingSphere();
        Assert.True(sphere.Radius > 0f);
        var eye = EnbTargetMonitor.PlaceOf(picture.Camera08);
        Assert.Equal(sphere.Radius * 1.8f, Vector3.Distance(eye, sphere.Center), 0.01f);
        Assert.True(eye.X < sphere.Center.X); // from the player's side
        Assert.Equal(eye, EnbTargetMonitor.PlaceOf(picture.Light50));
        Assert.True(picture.Camera08.ZNear < 1.8f * sphere.Radius && picture.Camera08.ZFar > 2.8f * sphere.Radius);

        // Another render object: out and in again, with the old one still.
        var old = picture.Proxy54.Wrapped;
        using (EnbTestJets.Make()) ship.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_land"), 0, 1f);
        s.Step();
        Assert.Same(old, picture.Proxy54.Wrapped);
        Assert.Same(picture.Scene0C, picture.Proxy54.PeekScene());
        s.Display.ShowAgainDC = true;
        s.Step();
        Assert.False(s.Display.ShowAgainDC);

        // The click on it: there is nothing else to see, so it stays. With the right button: no target any more, if there is a targeting.
        s.Took();
        Click(s, 1);
        Assert.Equal((1, picture.Scene0C), (s.Display.PageE0, picture.Proxy54.PeekScene()));
        s.Rig.Said.Clear();
        Click(s, 1, true);
        s.Client.HasTargeting = false;
        Click(s, 1, true);
        Assert.Equal(["sound TextClick01.wav", "sound TextClick01.wav", "clear", "sound TextClick01.wav"], s.Took());
        Assert.Equal(["325"], s.Rig.Said);
        s.Rig.Said.Clear();

        s.Display.Close();
        Assert.Equal((0, null, 0f), (s.Display.PageE0, picture.Proxy54.PeekScene(), s.View.GetSortList()!.PipPolyBudget));
        s.Display.Open();
        Assert.Equal(1, s.Display.PageE0);
        // One without a look is told.
        var bare = s.Object(41, 0);
        s.Display.SetTarget(bare);
        Assert.Equal((0, "319"), (s.Display.PageE0, Assert.Single(s.Rig.Said)));
        Assert.Null(picture.Proxy54.PeekScene());
        s.Rig.Said.Clear();
        s.Drop(bare);
        s.Drop(ship);
        Assert.Equal(1, s.Model.PeekScene() is null ? 1 : 0);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_edges_of_the_lines() => On(s =>
    {
        Assert.Equal((1, 0, 0), (s.Display.Picture17C!.Sort0C, s.Display.First180!.Sort0C, s.Display.Second184!.Sort0C));
        // What can be mined is told of as a ship is. What has no tree has no name.
        int bare = 0;
        var rock = s.Seen(50, 0x26);
        s.Display.SetTarget(rock);
        Assert.Equal((EnbTargetReadout.Name, EnbTargetReadout.Distance), (s.Display.Lines[0].Field44, s.Display.Lines[1].Field44));
        s.Display.SetTarget(null);
        s.Drop(rock);
        foreach (byte type in new byte[] { 0, 1, 2, 3, 4, 9, 10, 11, 12, 0x19, 0x25, 0x26 })
        {
            var one = s.Object(60, type);
            if (one.AuxDataTree == null)
            {
                bare++;
                s.Display.SetTarget(one);
                Assert.Equal((EnbTargetReadout.Name, " "), (s.Display.Lines[0].Field44, s.TextOf(0)));
                s.Display.SetTarget(null);
                s.Rig.Said.Clear();
            }
            s.Drop(one);
        }
        Assert.True(bare > 0);

        var ship = s.Seen(40, 0);
        var twin = s.Seen(41, 0);
        Name(ship, "Bogeril");
        Name(twin, "Bogeril");
        Place(ship, new Vector3(3000f, 0f, 0f));
        Place(twin, new Vector3(3000f, 0f, 0f));
        s.Client.Player!.Radius = ship.Radius = twin.Radius = 0f;
        Place(s.Client.Player, default, new Vector3(0.0005f, 0f, 0f));
        s.Display.SetTarget(ship);
        Assert.Equal("Bogeril", s.TextOf(0));
        // Another one with the same name, chosen while there was no player: the line begins anew.
        var player = s.Client.Player;
        s.Client.Player = null;
        s.Display.SetTarget(twin);
        Assert.Equal(" ", s.TextOf(0));
        s.Client.Player = player;
        s.Step();
        Assert.Equal("Bogeril", s.TextOf(0));
        // Slower than a thousandth: it never comes there.
        s.Display.SetTarget(ship);
        Click(s, 3);
        Assert.Equal((EnbTargetReadout.ArrivalTime, "ETA: ???"), (s.Display.Lines[1].Field44, s.TextOf(1)));
        // The shield is told with three places at least, and a value that is no number is no other one.
        Set(&ShipOf(ship)->MaxShieldPower, 10f);
        Set(&ShipOf(ship)->ShieldPercent, 0.5f);
        for (int i = 0; i < 3; i++) Click(s, 3);
        Assert.Equal((EnbTargetReadout.Shield, "SP Cur:   5"), (s.Display.Lines[1].Field44, s.TextOf(1)));
        Set(&ShipOf(ship)->ShieldPercent, float.NaN);
        s.Step();
        Assert.Equal("SP Cur:   5", s.TextOf(1));
        Set(&ShipOf(ship)->ShieldPercent, 0.7f);
        s.Step();
        Assert.Equal("SP Cur:   7", s.TextOf(1));
        s.Display.SetTarget(null);
        s.Drop(ship);
        s.Drop(twin);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_edges_of_the_picture() => On(s =>
    {
        var ship = s.Seen(40, 0);
        var picture = (EnbTargetSceneMonitor)s.Display.Monitors[1];
        Place(s.Client.Player!, default);
        Place(ship, new Vector3(3000f, 0f, 0f));
        uint LevelOfIt() => s.View.GetSortList()!.PipScenes.Find(picture.Scene0C)!.Value!.Level;
        var frame = s.Model.GetSubObjectByName("FRAME_SELECT")!;
        int own = frame.GetStaticSortLevel();
        Assert.Equal((0, true), (s.Model.GetStaticSortLevel(), own > 0));
        s.Display.Open();
        s.Display.SetTarget(ship);
        Assert.Equal((uint)own, LevelOfIt());
        s.Display.SetTarget(null);
        frame.SetStaticSortLevel(0);
        s.Display.SetTarget(ship);
        Assert.Equal(9u, LevelOfIt());
        frame.SetStaticSortLevel(own);
        frame.ReleaseRef();
        // The camera is nearer than two radii, so what is near begins at 1; and the planes stay while the far one is the same.
        s.Step();
        Assert.Equal(1f, picture.Camera08.ZNear);
        picture.Camera08.SetClipPlanes(2.5f, picture.Camera08.ZFar);
        // It is put into its scene once, with the light of that moment.
        picture.Light50.Intensity = 0.1f;
        s.Step();
        Assert.Equal((2.5f, 0.1f), (picture.Camera08.ZNear, picture.Light50.Intensity));
        // When the target looks another way by now, it is put there anew.
        using (EnbTestJets.Make()) ship.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_land"), 0, 1f);
        s.Rig.Said.Clear();
        s.Step();
        Assert.Equal(0.75f, picture.Light50.Intensity);
        s.Display.SetTarget(null);
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_edges_of_the_gauges() => On(s =>
    {
        var ship = s.Seen(40, 0);
        var tree = ShipOf(ship);
        var g = s.Display.GaugesC8!;
        // The scanner has no gauge of the energy: nothing is told on it.
        Assert.False(g.Energy1C.Present60);
        g.Energy1C.SetTooltip("x\0"u8);
        s.Display.SetTarget(ship);
        Assert.Equal("x", TextOf(g.Energy1C.Tooltip14));
        // A hull of less than 1 is none.
        Set(&tree->MaxHullPoints, 0.5f);
        Set(&tree->HullPoints, 0.25f);
        s.Step();
        Assert.Equal(0f, g.Hull24.Value68);
        Set(&tree->MaxHullPoints, 1f);
        s.Step();
        Assert.Equal(0.25f, g.Hull24.Value68);
        // A value that goes on by itself: at the time of the last look it is what it was then, and behind its end what it was at the end.
        var value = &tree->ShieldPercent;
        Set(value, 0.5f);
        (value->LastTime, value->LastValue) = (s.Client.Now, 0.25f);
        s.Step();
        Assert.Equal(0.25f, g.Shield20.Value68);
        (value->LastTime, value->LastValue, value->Ended) = (s.Client.Now - 10, 0.75f, true);
        s.Step();
        Assert.Equal(0.75f, g.Shield20.Value68);
        Assert.Empty(s.Rig.Said);
        (value->LastTime, value->Ended) = (s.Client.Now + 10, false);
        s.Step();
        Assert.Contains("54", s.Rig.Said);
        s.Rig.Said.Clear();
        s.Display.SetTarget(null);
        s.Drop(ship);
    });

    [Fact]
    public void A_sphere_grows_round_the_particles()
    {
        static (Vector3, float) Grown(Vector3 a, float ra, Vector3 b, float rb)
        {
            var sphere = new EnbSphereClass { Center = a, Radius = ra };
            EnbTargetSceneMonitor.Grow(ref sphere, new EnbSphereClass { Center = b, Radius = rb });
            return (sphere.Center, sphere.Radius);
        }
        Vector3 x = Vector3.UnitX;
        Assert.Equal((x * 1.5f, 3.5f), Grown(x * 0f, 2f, x * 4f, 1f)); // beside it
        Assert.Equal((x * 0f, 5f), Grown(x * 0f, 5f, x * 2f, 1f)); // inside
        Assert.Equal((x * 2f, 9f), Grown(x * 0f, 1f, x * 2f, 9f)); // round it
        Assert.Equal((x, 3f), Grown(x, 2f, x, 3f)); // one centre
        Assert.Equal((x, 3f), Grown(x, 3f, x, 2f));
        Assert.Equal((x, 2f), Grown(x, 2f, x * 9f, 0f)); // none
        Assert.Equal((x * 9f, 1f), Grown(x * 9f, 0f, x * 9f, 1f)); // of an object without a size
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_gauges_of_a_ship() => On(s =>
    {
        var ship = s.Seen(40, 0);
        var tree = ShipOf(ship);
        var g = s.Display.GaugesC8!;
        s.Display.SetTarget(ship);
        Assert.Contains("0", TextOf(g.Hull24.Tooltip14) + "0");
        Set(&tree->EnergyPercent, 0.75f);
        Set(&tree->ShieldPercent, 0.5f);
        Set(&tree->MaxEnergyPower, 400f);
        Set(&tree->MaxShieldPower, 1000f);
        Set(&tree->MaxHullPoints, 200f);
        Set(&tree->HullPoints, 50f);
        s.Rig.Pass(100);
        s.Step();
        (float, float, float) Now() => (g.Energy1C.Value68, g.Shield20.Value68, g.Hull24.Value68);
        (float, float, float) There(float e, float sh, float h) => (g.Energy1C.Present60 ? e : g.Energy1C.Value68, g.Shield20.Present60 ? sh : g.Shield20.Value68, g.Hull24.Present60 ? h : g.Hull24.Value68);
        Assert.Equal(There(0.75f, 0.5f, 0.25f), Now());
        // More than there can be, less than none, and no whole one.
        Set(&tree->HullPoints, 500f);
        s.Step();
        Assert.Equal(There(0.75f, 0.5f, 1f), Now());
        g.Hull24.Flags2C |= 0x100;
        s.Step();
        Assert.Matches("200.*200", TextOf(g.Hull24.Tooltip14));
        Set(&tree->HullPoints, -5f);
        s.Step();
        Assert.DoesNotContain("-5", TextOf(g.Hull24.Tooltip14));
        Assert.Equal(There(0.75f, 0.5f, 0f), Now());
        Set(&tree->HullPoints, 5f);
        Set(&tree->MaxHullPoints, float.NaN);
        s.Step();
        Assert.Equal(There(0.75f, 0.5f, 0f), Now());
        // Under the mouse: the numbers.
        Set(&tree->MaxHullPoints, 200f);
        foreach (var gauge in new EnbGadget[] { g.Energy1C, g.Shield20, g.Hull24 }) gauge.Flags2C |= 0x100;
        s.Step();
        if (g.Energy1C.Present60) Assert.Matches("300.*400", TextOf(g.Energy1C.Tooltip14));
        if (g.Shield20.Present60) Assert.Matches("500.*1000", TextOf(g.Shield20.Tooltip14));
        if (g.Hull24.Present60) Assert.Matches("5.*200", TextOf(g.Hull24.Tooltip14));
        string some = TextOf(g.Shield20.Tooltip14);
        Set(&tree->MaxShieldPower, 0f);
        s.Step();
        s.Display.SetTarget(null);
        string none = TextOf(g.Shield20.Tooltip14);
        s.Display.SetTarget(ship);
        g.Shield20.SetTooltip("x\0"u8);
        s.Step();
        Assert.Equal(none, TextOf(g.Shield20.Tooltip14));
        Assert.NotEqual(some, none);
        // No whole number of the hull: none left of none.
        Set(&tree->HullPoints, 5f);
        Set(&tree->MaxHullPoints, float.NaN);
        s.Step();
        string empty = TextOf(g.Hull24.Tooltip14);
        Set(&tree->MaxHullPoints, 0.5f);
        g.Hull24.SetTooltip("x\0"u8);
        s.Step();
        Assert.Equal(empty, TextOf(g.Hull24.Tooltip14));
        // A part that is not known (any more) is none.
        Set(&tree->ShieldPercent, 0.5f);
        tree->ShieldPercent.Object.Property.State = 0;
        s.Step();
        Assert.Equal(0f, g.Shield20.Value68);
        // Another target: all empty again.
        s.Display.SetTarget(null);
        Assert.Equal(There(0f, 0f, 0f), Now());
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_gauge_of_the_energy() => On(s =>
    {
        // The model with the player's own ship has all three.
        var model = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI01A")!;
        foreach (string name in new[] { "reactor_bar0", "reactor_bar1", "shield_bar0", "shield_bar1", "hull_bar0", "hull_bar1" })
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part!.ReleaseRef();
        }
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        int before = s.Display.Gadgets64.Count;
        var g = new EnbShipHealthGauges(model, in layer, s.Display, -1);
        layer.Release();
        Assert.Equal((true, true, true, before + 3), (g.Energy1C.Present60, g.Shield20.Present60, g.Hull24.Present60, s.Display.Gadgets64.Count));
        var ship = s.Seen(40, 0);
        var tree = ShipOf(ship);
        g.SetTarget(ship);
        string none = TextOf(g.Energy1C.Tooltip14);
        Set(&tree->EnergyPercent, 0.75f);
        Set(&tree->ShieldPercent, 0.5f);
        Set(&tree->MaxEnergyPower, 400f);
        g.Energy1C.Flags2C |= 0x100;
        g.Step();
        Assert.Equal((0.75f, 0.5f), (g.Energy1C.Value68, g.Shield20.Value68));
        Assert.Matches("300.*400", TextOf(g.Energy1C.Tooltip14));
        g.Energy1C.Flags2C &= ~0x100u;
        s.Drop(ship); // its listener empties them
        Assert.Equal((null, 0f, none), (g.Target04, g.Energy1C.Value68, TextOf(g.Energy1C.Tooltip14)));
        foreach (var gauge in new[] { g.Energy1C, g.Shield20, g.Hull24 }) s.Display.Gadgets64.Remove(gauge);
        g.Destroy();
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Assert.Empty(s.Rig.Said);
    });

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));

    [InstalledRetailFact(windowsOnly: true)]
    public void What_can_be_mined() => On(s =>
    {
        s.Know(100, "Iron Ore");
        s.Know(101, "Gold Ore");
        s.Know(102, "Ice");
        s.SetProspect(1);
        var rock = s.Seen(50, 0x26);
        var list = &((EnbHarvestableAuxData*)rock.AuxDataTree)->HarvestableResources;
        var monitor = (EnbTargetContextMonitor)s.Display.Monitors[2];
        s.Display.Open();
        list->Property.State = 0; // the server has not told yet
        s.Display.SetTarget(rock);
        Assert.Empty(s.Rig.Said);
        var waiting = Assert.IsType<EnbWaitingContext>(monitor.Context08);
        Assert.Equal(1, s.Display.PageE0);
        Assert.Equal(2000f, s.View.GetSortList()!.PipPolyBudget);
        Click(s, 1); // the lines
        Assert.Equal(0f, s.View.GetSortList()!.PipPolyBudget);
        Assert.Equal((2, null), (s.Display.PageE0, waiting.Context18));

        s.Mineral(rock, 4, 100, 12);
        s.Mineral(rock, 9, 101, 3);
        s.Step();
        var harvest = Assert.IsType<EnbHarvestContext>(waiting.Context18);
        int lines = harvest.Fonts.Length;
        Assert.True(lines > 3, lines.ToString());
        // (An empty text is a space on the screen.)
        string[] Lines() => [.. harvest.Fonts.ToArray().Select(f => Rig.TextOf(f).Trim())];
        string[] Middle(params string[] of)
        {
            var all = Enumerable.Repeat("", lines).ToArray();
            of.CopyTo(all, (lines - of.Length) / 2);
            return all;
        }
        Assert.Equal(Middle("Iron Ore (12)", "Gold Ore (3)"), Lines());
        Assert.Equal(2, harvest.Used2C);
        var first = s.Display.Lines[0].Text40!;
        Assert.All(harvest.Fonts.ToArray(), f => Assert.Equal((s.View.GetScene(), EnbTargetMonitor.PlaceOf(first), first.GetStaticSortLevel()), (f.PeekScene(), EnbTargetMonitor.PlaceOf(f), f.GetStaticSortLevel())));
        rock.NormalizeAuxData();

        // One less, another kind comes, one is gone.
        s.Mineral(rock, 4, 100, 11);
        s.Mineral(rock, 2, 102, 1);
        s.Step();
        Assert.Equal(Middle("Iron Ore (11)", "Gold Ore (3)", "Ice (1)"), Lines());
        rock.NormalizeAuxData();
        s.Mineral(rock, 9, 101, 0);
        s.Step();
        Assert.Equal(Middle("Iron Ore (11)", "Ice (1)"), Lines());
        Assert.Equal(2, harvest.Used2C);
        rock.NormalizeAuxData();
        // A kind the client does not know: told, twice, and not there. (The peek gives the "Null Item" for it, which this client does not have.)
        Assert.Empty(s.Rig.Said);
        s.Mineral(rock, 12, 999, 5);
        s.Step();
        Assert.Equal(["290", "235"], s.Rig.Said);
        Assert.Equal(Middle("Iron Ore (11)", "Ice (1)"), Lines());
        s.Rig.Said.Clear();
        rock.NormalizeAuxData();

        // Nothing new: a frame makes nothing.
        EnbAllocations.None(300, () =>
        {
            s.Rig.Pass(7);
            s.Step();
        });

        // The next picture is the rock again; the lines go.
        Click(s, 1);
        Assert.Equal(1, s.Display.PageE0);
        Assert.All(harvest.Fonts.ToArray(), f => Assert.Null(f.PeekScene()));
        Click(s, 1);
        Assert.All(harvest.Fonts.ToArray(), f => Assert.NotNull(f.PeekScene()));
        // The list is gone: it waits again.
        var line = harvest.Fonts[0];
        Assert.Equal(4, harvest.Blocks);
        list->Property.State = 0;
        s.Step();
        Assert.Equal((null, null, 0, 0), (waiting.Context18, line.PeekScene(), line.RefCount, harvest.Blocks));
        s.Drop(rock);
        Assert.Null(monitor.Context08);
        Assert.Equal(0, s.Display.PageE0);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void As_many_kinds_as_lines_show_none() => On(s =>
    {
        for (uint i = 0; i < 40; i++) s.Know(100 + i, "Ore " + i);
        s.SetProspect(1);
        var rock = s.Seen(50, 0x26);
        // As many, and more.
        for (int i = 0; i < 7; i++) s.Mineral(rock, i, (uint)(100 + i), 1);
        s.Display.SetTarget(rock);
        var seven = Assert.IsType<EnbHarvestContext>(((EnbTargetContextMonitor)s.Display.Monitors[2]).Context08);
        Assert.Equal((7, 0), (seven.Fonts.Length, seven.Used2C));
        s.Display.SetTarget(null);
        for (int i = 7; i < 40; i++) s.Mineral(rock, i, (uint)(100 + i), 1);
        s.Display.SetTarget(rock);
        var harvest = Assert.IsType<EnbHarvestContext>(((EnbTargetContextMonitor)s.Display.Monitors[2]).Context08);
        Assert.All(harvest.Fonts.ToArray(), f => Assert.Equal(" ", Rig.TextOf(f)));
        Assert.Equal(0, harvest.Used2C);
        harvest.Step();
        Assert.Empty(s.Rig.Said);
        s.Drop(rock);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_cannot_mine_sees_no_lines() => On(s =>
    {
        var monitor = (EnbTargetContextMonitor)s.Display.Monitors[2];
        var rock = s.Seen(50, 0x26);
        s.Mineral(rock, 0, 100, 1);
        void Look(params string[] said)
        {
            s.Display.SetTarget(null);
            s.Display.SetTarget(rock);
            Assert.Null(monitor.Context08);
            Assert.Equal(said, s.Rig.Said);
            s.Rig.Said.Clear();
        }
        ((EnbLocalPlayerAuxData*)s.Client.Trees.Player)->RPGInfo.Skills.Property.State = 0;
        Look("63");
        s.SetProspect(0);
        Look();
        s.Display.Client40 = new OddSkill(-1) { Player = s.Client.Player, Trees = s.Client.Trees };
        Look("52");
        s.Display.Client40 = new OddSkill(64) { Player = s.Client.Player, Trees = s.Client.Trees };
        Look("63");
        s.Display.Client40 = s.Client;
        s.SetProspect(1);
        var player = s.Client.Player;
        s.Client.Player = null;
        Look();
        s.Client.Player = player;
        var tree = s.Client.Trees;
        s.Client.Trees = default;
        Look("58");
        s.Client.Trees = tree;
        s.Drop(rock);
        var ship = s.Seen(40, 0);
        s.Display.SetTarget(ship);
        Assert.Null(monitor.Context08);
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_displays_leave_nothing_behind() => On(s =>
    {
        s.Know(100, "Iron Ore");
        s.SetProspect(1);
        var rock = s.Seen(50, 0x26);
        var ship = s.Seen(40, 0);
        s.Mineral(rock, 0, 100, 5);
        var scene = (EnbClientUiView)s.View.GetScene()!;
        (int, int, uint, int, int, int, int, int) before = default;
        for (int i = 0; i < 102; i++)
        {
            // The two lines become parts of the model, and stay with it: each display has a model of its own, as the scanner has.
            var model = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI08A")!;
            var glass = model.GetSubObjectByName("scanner_click")!;
            var held = (glass.RefCount, rock.RenderObject!.RefCount, ship.RenderObject!.RefCount);
            var display = s.MakeDisplay(model);
            var picture = (EnbTargetSceneMonitor)display.Monitors[1];
            display.Open();
            display.SetTarget(i % 2 == 0 ? rock : ship);
            if (i % 3 != 0) display.OnAction(1);
            s.Rig.Pass(20);
            s.View.UpdateView();
            if (i % 4 == 1) display.SetTarget(null);
            if (i % 4 == 2) display.SetTarget(ship); // from the one to the other
            if (i % 5 == 1) display.Close();
            Stage.Free(display);
            Assert.Equal(1, model.RefCount);
            Assert.Equal(held, (glass.RefCount, rock.RenderObject.RefCount, ship.RenderObject.RefCount));
            Assert.Equal((0, 0, 0, 0), (picture.Proxy54.RefCount, picture.Light50.RefCount, picture.Scene0C.RefCount, picture.Camera08.RefCount));
            glass.ReleaseRef();
            model.ReleaseRef();
            foreach (string file in new[] { "fc_mfd.ini", "fa_harvesting.ini" }) Assert.Equal(1, EnbInterfaceLayoutMap.Instance!.Files.Find(file)!.UseCount); // the stage's own
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbSignalMap.Interface.Count, s.View.Dispatcher04.Count, s.View.Gadgets2C!.GroupCount, scene.RefCount, s.View.GetUiCamera()!.RefCount, EnbManagedHandles.Live);
            if (i == 5) before = now;
            else if (i > 5) Assert.Equal(before, now);
        }
        Assert.Null(rock.FirstListener);
        s.Drop(rock);
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });
}
