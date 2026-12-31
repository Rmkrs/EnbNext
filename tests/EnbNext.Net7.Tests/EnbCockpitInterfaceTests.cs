using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The cockpit (ui_cpit.cpp) with all its windows, on the installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCockpitInterfaceTests
{
    private sealed class View : EnbClientView;

    private sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [];
        public bool OutOfOrder, Away;
        public EnbGadgetListManager? Gadgets;
        EnbGadgetListManager? IEnbInterfaceClient.Gadgets1278 => Gadgets;
        public bool? Ready = true;
        public int Place;
        public Dialog? Rescue;

        bool IEnbInterfaceClient.IsPlayerIncapacitated() => OutOfOrder;
        bool IEnbInterfaceClient.IsCameraAway => Away;
        int IEnbInterfaceClient.Mode136C => Place;
        bool? IEnbInterfaceClient.PrepareWarp1354() => Ready;
        IEnbRescueDialog? IEnbInterfaceClient.MakeRescueDialog() => Rescue;
        void IEnbInterfaceClient.SendMove(int kind) => Sent.Add("move " + kind);
        void IEnbInterfaceClient.SetThrust(int direction) => Sent.Add("thrust " + direction);
        void IEnbInterfaceClient.SendTurn(float part) => Sent.Add("turn " + part);
        void IEnbInterfaceClient.SendTilt(float part) => Sent.Add("tilt " + part);
        void IEnbInterfaceClient.SteerSideways(float part) => Sent.Add("sideways " + part);
        void IEnbInterfaceClient.SteerUpwards(float part) => Sent.Add("upwards " + part);
        void IEnbInterfaceClient.SendWarp() => Sent.Add("warp");
        void IEnbInterfaceClient.SendLootRequest() => Sent.Add("loot");
        void IEnbInterfaceClient.SendRescueDetailsRequest() => Sent.Add("details");
        void IEnbInterfaceClient.SendDistressBeacon(bool on) => Sent.Add("beacon " + on);
        void IEnbInterfaceClient.SendRescueRequest(bool fromCockpit) => Sent.Add(fromCockpit ? "rescue" : "rescue by command");
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => Sent.Add($"action {action} {target}");
        void IEnbInterfaceClient.SendUiTrigger(int what) => Sent.Add("trigger " + what);
        public override void QueueCameraEvent(int cameraEvent) => Sent.Add("camera " + cameraEvent);
        public override void AddChatMessage(int kind, byte* text, bool plain) => Sent.Add($"chat {kind} {Encoding.Latin1.GetString(EnbGadget.TextOf(text))}");
    }

    private sealed class Dialog(List<string> log) : IEnbRescueDialog
    {
        public int Answer = -1;
        public bool IsOpen { get; set; }
        public void Load() => log.Add("dialog load");
        public void SetView(EnbUiView? view, bool open) => log.Add($"dialog view {view is not null} {open}");
        public string? Last;
        public void Show(EnbIncapacitanceDetailsPacket* packet) => (IsOpen, Last) = (true, packet == null ? null : packet->Text188.ToString());
        public void Close() => IsOpen = false;
        public int GetAnswer() => Answer;
        public void Release() => log.Add("dialog gone");
    }

    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        private readonly uint _flagsBefore = EnbGadget.EventFlags;
        private readonly EnbInputEvent _eventBefore = EnbGadget.LastEvent;
        private readonly IEnbControlKeys? _keysBefore = EnbChatGadget.Keys;
        public readonly Rig Rig;
        public readonly Client Client = new() { FrameTime = 1000, PlayerObjectId = 7, Mouse = new EnbItemsTestWorld.Pointer() };
        public readonly View View;
        public readonly EnbClientGameObject Player;
        public EnbCockpitWindow Cockpit;

        public Stage(Rig rig, bool withDialog)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Client.Sent.Add("sound " + EnbRslSoundSystem.Text(name));
                return null;
            };
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            Client.LocalPlayer.Initialize(7);
            Client.Options = EnbOptionsManager.Load(1, new EnbGraphicsDefaults(20000, 20000, 4, 0), new EnbIniTestDocs.TextFiles(""));
            Client.Options.FindBoolean("Cpit_ThrottleClickLocks"u8)->Value = 0;
            EnbControlKeysManager.Forget();
            EnbControlKeysManager.Add(Client, rig.Files);
            EnbChatGadget.Keys = EnbControlKeysManager.Instance;
            if (withDialog) Client.Rescue = new Dialog(Client.Sent);
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Client.Gadgets = View.Gadgets2C;
            Player = EnbClientGameObject.Create(Client, 1, 7);
            Client.AddGameObject(Player);
            Set(&Tree->MaxSpeed, 2f);
            Set(&Tree->MinSpeed, -1f);
            Cockpit = Make();
        }

        public EnbShipAuxData* Tree => (EnbShipAuxData*)Player.AuxDataTree;

        /// <summary>As the client does it (MakeMainViewWindows).</summary>
        public EnbCockpitWindow Make() => EnbCockpitWindow.Make(View);

        public void Free(EnbCockpitWindow cockpit)
        {
            // Out of its view, which goes on.
            cockpit.SetView(null, false);
            cockpit.Release();
        }

        public void Step(uint milliseconds = 20)
        {
            Rig.Pass(milliseconds);
            Client.FrameTime += milliseconds;
            View.UpdateView();
        }

        public void Known() => Player.NormalizeAuxData();

        public string[] Took()
        {
            string[] sent = [.. Client.Sent];
            Client.Sent.Clear();
            return sent;
        }

        public string Text(string name) => Rig.TextOf(Element(name));
        public EnbInterfaceTextElementRenderObj Element(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Cockpit.Mesh84.Model1C);
        public string Tooltip => Encoding.Latin1.GetString(EnbGadget.TextOf(Cockpit.WarpB4!.GetTooltip()));

        public void Dispose()
        {
            // As the main view does it, with the cockpit as the test leaves it.
            View.ReleaseClientViewRenderResources();
            Cockpit.Release();
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            View.Destroy();
            Client.Options!.Destroy();
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = _keysBefore;
            (EnbGadget.EventFlags, EnbGadget.LastEvent) = (_flagsBefore, _eventBefore);
        }
    }

    private static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
    }

    private static void SetTime(EnbAuxDataTime* time, long to)
    {
        time->Value = to;
        time->Property.Vt->FinalizeIncomingUpdate(&time->Property, &time->Property);
    }

    private static void On(Action<Stage> body, bool withDialog = false) => Rig.With(rig =>
    {
        using var stage = new Stage(rig, withDialog);
        rig.Said.Clear(); // the view of a test is no main view (0x121)
        stage.Client.Sent.Clear();
        body(stage);
    });

    private static void Press(EnbMovingButtonGadget button) => button.Pressed64 = true;
    private static void LetGo(EnbMovingButtonGadget button) => button.Released66 = true;

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreThoseOfTheInstalledModel() => On(s =>
    {
        var cockpit = s.Cockpit;
        var model = cockpit.Mesh84.Model1C!;
        foreach (string name in (string[])["WARP", "WARP_BAR", "LEFT", "LEFT_UV", "RIGHT", "RIGHT_UV", "THROTTLE", "THROTTLE_UV", "REVERSE", "REVERSE_UV"])
        {
            var part = cockpit.Mesh84.FindSubObject(name);
            Assert.True(part is not null, name);
            part.ReleaseRef();
        }
        foreach (string name in (string[])["throttle_on", "reverse_on", "warp_on"])
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            Assert.True(part.IsHidden());
            part.ReleaseRef();
        }
        foreach (string bone in (string[])["shield_bar0", "reactor_bar0"]) Assert.NotEqual(0, model.GetBoneIndex(bone));
        foreach (char side in "lrtb")
        {
            var part = cockpit.GutterB0!.GetSubObjectByName("tsi01_gutter.gutter_" + side);
            Assert.True(part is not null, side.ToString());
            part.ReleaseRef();
        }
        foreach (string text in (string[])["SpeedDisplay", "WARP_CPIT", "DISTRESS_CPIT", "SPACE_CPIT"]) Assert.NotSame(EnbAttachedTexts.Instance!.None18, s.Element(text));
        foreach (var button in (EnbGadget[])[cockpit.WarpB4!, cockpit.LeftC0!, cockpit.RightC4!, cockpit.AheadB8!, cockpit.AsternBC!]) Assert.NotEmpty(Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip())));
        Assert.Equal((6, 0x12), (cockpit.HulkC8!.InventoryC0, cockpit.HarvestCC!.InventoryC0));
        Assert.Same(cockpit, cockpit.ShortcutsDC!.Local78);

        // It opens with its bar and its scanner; the two windows of items stay closed.
        Assert.False(cockpit.Open7C);
        cockpit.Open();
        Assert.Equal((true, true, true, false, false), (cockpit.Open7C, cockpit.ShortcutsDC.Open7C, cockpit.ScannerD4!.Open7C, cockpit.HulkC8.Open7C, cockpit.HarvestCC.Open7C));
        Assert.Same(s.View.GetScene(), cockpit.GutterB0!.PeekScene());
        Assert.Same(s.Player, cockpit.GaugesD0!.Target04);
        int gutter = cockpit.GutterB0.RefCount, model84 = model.RefCount;
        cockpit.Open();
        Assert.Equal((gutter, model84), (cockpit.GutterB0.RefCount, model.RefCount));
        cockpit.Close();
        Assert.Equal((false, false, false), (cockpit.Open7C, cockpit.ShortcutsDC.Open7C, cockpit.ScannerD4.Open7C));
        Assert.Null(cockpit.GutterB0.PeekScene());
        cockpit.Close();
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>Behind the Modern UI it works on, and nobody sees it or hits its buttons; space can still be clicked.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void BehindTheModernUiNobodySeesIt() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        var scanner = cockpit.ScannerD4!;
        var bar = cockpit.ShortcutsDC!;
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        var things = Enumerable.Range(0, 2).Select(_ =>
        {
            var robj = EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan")!;
            var thing = new EnbUiButtonGadget(robj, in layer, 0x55, 0);
            robj.ReleaseRef();
            return thing;
        }).ToArray();
        layer.Release();
        bar.BarsAC[0].Set(things[0], 1, 0, false);
        bar.BarsAC[0].Set(things[1], 1, 1, false);
        var target = EnbClientGameObject.Create(s.Client, 0x19, 50);
        target.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_loot")!, 0, 1f);
        var other = EnbClientGameObject.Create(s.Client, 0x19, 51);
        other.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_loot")!, 0, 1f);
        s.Client.AddGameObject(target);
        s.Client.AddGameObject(other);
        scanner.SetTarget(target);
        s.Step();
        s.Rig.Said.Clear();

        var scene = s.View.GetScene();
        EnbGadget[] buttons = [cockpit.WarpB4!, cockpit.AheadB8!, cockpit.AsternBC!, scanner.Next194!, scanner.Previous190!, scanner.Picture17C!, .. bar.BarsAC.SelectMany(b => b.Places10)];
        // Where each of them is hit.
        (float X, float Y)? Find(EnbGadget button)
        {
            for (int y = 0; y < 160; y++) for (int x = 0; x < 200; x++) if (button.HitTest(x / 200f, y / 160f)) return (x / 200f, y / 160f);
            return null;
        }
        var places = buttons.Select(b => Find(b)).ToArray();
        Assert.Equal("", string.Join(" ", Enumerable.Range(0, buttons.Length).Where(i => places[i] is null)));
        var picture = scanner.Monitors.ToArray().OfType<EnbTargetSceneMonitor>().Single();
        var glass = picture.Camera08.ViewPlaneMax;
        Assert.NotEqual(glass.X, glass.Y);
        void Seen(bool is_)
        {
            var at = is_ ? scene : null;
            Assert.Equal((at, scene, at, at), (cockpit.Mesh84.Model1C!.PeekScene(), cockpit.GutterB0!.PeekScene(), scanner.ModelA0!.PeekScene(), bar.Mesh84.Model1C!.PeekScene()));
            for (int i = 0; i < buttons.Length; i++) Assert.Equal((i, is_), (i, buttons[i].HitTest(places[i]!.Value.X, places[i]!.Value.Y)));
            Assert.Equal(is_, things[bar.BarsAC[0].Group4C].Object30!.PeekScene() is not null);
            Assert.Null(things[1 - bar.BarsAC[0].Group4C].Object30!.PeekScene());
            Assert.Same(bar.BarsAC[0].GetContents(bar.BarsAC[0].Group4C, 1), bar.BarsAC[0].Places10[1].Target64);
            // The target is in its scene either way, for the Modern UI draws that; on the glass only when the scanner is seen.
            Assert.Equal((1, picture.Scene0C), (scanner.PageE0, picture.Proxy54.PeekScene()));
            Assert.Equal(is_, s.View.GetSortList()!.PipScenes.Find(picture.Scene0C) is not null);
            Assert.Equal(is_ ? glass : new(.5f, .5f), picture.Camera08.ViewPlaneMax);
            Assert.True(cockpit.SpaceAC is null || cockpit.SpaceAC.HitTest(.5f, .5f));
            Assert.True(cockpit.Open7C && scanner.Open7C && bar.Open7C);
            Assert.Empty(s.Rig.Said);
        }
        Seen(true);
        int[] counts = Counts();
        int[] Counts() => [cockpit.Mesh84.Model1C!.RefCount, cockpit.GutterB0!.RefCount, scanner.ModelA0!.RefCount, bar.Mesh84.Model1C!.RefCount, things[0].Object30!.RefCount, things[1].Object30!.RefCount];
        cockpit.SetUnseen(true);
        cockpit.SetUnseen(true);
        Seen(false);
        // It works on: the frames, the keys, another bank, another target.
        s.Step();
        s.Took();
        Assert.True(cockpit.OnAction(EnbCockpitWindow.Forward) && cockpit.OnAction(EnbCockpitWindow.Stop));
        Assert.Equal(["move 0", "thrust 1", "move 4", "thrust 0"], s.Took());
        Press(cockpit.WarpB4!);
        cockpit.WarpB4!.SetEnabled(true);
        s.Step();
        Assert.Contains("warp", s.Took());
        bar.BarsAC[0].SetGroup(1);
        Seen(false);
        scanner.SetTarget(null);
        scanner.SetTarget(other);
        s.Step();
        Assert.Equal((other, EnbTargetReadout.Name), (scanner.Target88, scanner.Lines[0].Field44));
        Seen(false);
        // It is seen from the player's side, near enough to fill the picture, wherever it is by now.
        Assert.Same(other.RenderObject, picture.Proxy54.Wrapped);
        foreach (float away in new[] { 300f, 9000f })
        {
            EnbTargetDisplayTests.Place(other, new(away, 0, 0));
            s.Step();
            var sphere = picture.Proxy54.GetBoundingSphere();
            Assert.True(sphere.Radius > 0 && MathF.Abs(sphere.Center.X - away) < sphere.Radius + 1, $"{sphere.Center} {sphere.Radius}");
            Assert.True(EnbSeenBounds.Measure(other.RenderObject!, out var seen));
            Assert.Equal(seen.Radius * 2.35f, System.Numerics.Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), picture.Proxy54.Transform.RotateVector(seen.Center) + EnbTargetMonitor.PlaceOf(picture.Proxy54)), .05f);
        }

        scanner.SetTarget(null);
        s.Step();
        Assert.Equal((0, null), (scanner.PageE0, picture.Proxy54.PeekScene()));
        scanner.SetTarget(other);
        s.Step();
        Seen(false);
        bar.BarsAC[1].Set(things[0], 0, 0, false);
        Assert.Null(things[0].Object30!.PeekScene());
        bar.BarsAC[1].Set(null, 0, 0, false);
        bar.BarsAC[0].Set(things[0], 1, 0, false);
        // Closed and opened while nobody sees it, and seen again; also when it is closed at that moment.
        cockpit.Close();
        cockpit.Open();
        Seen(false);
        bar.BarsAC[0].SetGroup(0);
        cockpit.SetUnseen(false);
        Seen(true);
        cockpit.SetUnseen(true);
        cockpit.Close();
        cockpit.SetUnseen(false);
        Assert.Null(cockpit.Mesh84.Model1C!.PeekScene());
        Assert.Null(cockpit.GutterB0!.PeekScene());
        Assert.Null(scanner.ModelA0!.PeekScene());
        cockpit.Open();
        Seen(true);
        for (int i = 0; i < 100; i++)
        {
            cockpit.SetUnseen(true);
            cockpit.SetUnseen(false);
        }
        Seen(true);
        Assert.Equal(counts, Counts());
        cockpit.SetUnseen(true);
        bar.BarsAC[0].Set(null, 1, 0, false);
        bar.BarsAC[0].Set(null, 1, 1, false);
        scanner.SetTarget(null);
        foreach (var thing in things) EnbGadget.Destroy(thing);
        cockpit.Close();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowsOfItAreLoadedAndStayShut() => On(s =>
    {
        s.Free(s.Cockpit);
        s.Took();
        s.Cockpit = s.Make();
        s.Rig.Said.Clear();
        Assert.Equal(["dialog load", "dialog view True False"], s.Took().Where(line => line.StartsWith("dialog")));
        // One bank each as long as nothing lies in the bars: that comes with loading them.
        Assert.All(s.Cockpit.ShortcutsDC!.BarsAC, bar => Assert.False(bar.Toggle40.IsEnabled()));
        // The word on the button is right from the moment it opens.
        foreach (string word in (string[])["DISTRESS_CPIT", "SPACE_CPIT"]) s.Element(word).SetHidden(false);
        s.Element("WARP_CPIT").SetHidden(true);
        s.Cockpit.Open();
        Assert.Equal((false, true, true), (s.Element("WARP_CPIT").IsHidden(), s.Element("DISTRESS_CPIT").IsHidden(), s.Element("SPACE_CPIT").IsHidden()));
    }, true);

    /// <summary>One lets go of the light of the other way, and stopping puts out both.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyTheWayItFliesIsLit() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        EnbHeldButtonGadget ahead = cockpit.AheadB8!, astern = cockpit.AsternBC!;
        (int, bool, bool, int, int) After(int id)
        {
            Assert.True(cockpit.OnAction(id));
            return (cockpit.Way144, ahead.Runs74, astern.Runs74, ahead.Mode80, astern.Mode80);
        }
        Assert.Equal((2, false, true, 0, 0), After(EnbCockpitWindow.Backward));
        Assert.Equal((3, true, false, 2, 0), After(EnbCockpitWindow.LockForward));
        Assert.Equal((0, false, false, 0, 0), After(EnbCockpitWindow.ToggleForward));
        Assert.Equal((1, true, false, 0, 0), After(EnbCockpitWindow.Forward));
        Assert.Equal((4, false, true, 0, 2), After(EnbCockpitWindow.LockBackward));
        Assert.Equal((0, false, false, 0, 0), After(EnbCockpitWindow.LockForward));
        Assert.Equal((4, false, true, 0, 2), After(EnbCockpitWindow.LockBackward));
        Assert.Equal((0, false, false, 0, 0), After(EnbCockpitWindow.Stop));
        // The buttons too; while the ship follows another one neither goes on by itself.
        s.Step();
        s.Known();
        Press(astern);
        s.Step();
        Assert.Equal((2, false, true), (cockpit.Way144, ahead.Runs74, astern.Runs74));
        LetGo(astern);
        s.Step();
        Assert.Equal((0, false), (cockpit.Way144, astern.Runs74));
        ahead.NotePressOnly(true);
        Set(&s.Tree->IsAutoFollowing, (byte)1);
        s.Step();
        Assert.Equal((0, 0, 0), (cockpit.Way144, ahead.Mode80, astern.Mode80));
    });

    /// <summary>The states of the warp that only wait, and a time that has no place in 32 bits.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWarpWaitsInSixStates() => On(s =>
    {
        var cockpit = s.Cockpit;
        var warp = cockpit.WarpB4!;
        cockpit.Open();
        foreach (int state in (int[])[3, 6, 7, 8, 9, 0xB])
        {
            s.Known();
            Set(&s.Tree->WarpAvailable, 2);
            Set(&s.Tree->PrivateWarpState, 0);
            s.Step();
            Assert.True(warp.IsEnabled());
            uint until = s.Client.FrameTime + 100000;
            SetTime(&s.Tree->WarpTriggerTime, until);
            s.Known();
            Set(&s.Tree->PrivateWarpState, state);
            s.Step();
            Assert.Equal((state, false, EnbWarpButtonState.Empties, until), (state, warp.IsEnabled(), warp.State84, warp.Until8C));
        }
        // No state it knows: nothing.
        s.Known();
        Set(&s.Tree->PrivateWarpState, 0);
        s.Step();
        s.Known();
        Set(&s.Tree->PrivateWarpState, 0xC);
        s.Step();
        Assert.True(warp.IsEnabled());
        foreach (var (time, until) in ((long, uint)[])[(-5000000000, 0x80000000), (-1, 0xFFFFFFFF), (int.MinValue, 0x80000000)])
        {
            SetTime(&s.Tree->WarpTriggerTime, time);
            s.Known();
            Set(&s.Tree->PrivateWarpState, 1);
            s.Step();
            Assert.Equal((time, until), (time, warp.Until8C));
        }
        Assert.Empty(s.Rig.Said);
        SetTime(&s.Tree->WarpTriggerTime, 5000000000);
        s.Known();
        Set(&s.Tree->PrivateWarpState, 1);
        s.Step();
        Assert.Equal((0x7FFFFFFFu, $"{0xBE}"), (warp.Until8C, Assert.Single(s.Rig.Said)));
        s.Rig.Said.Clear();
    });

    /// <summary>The cockpit goes while something is mined: it hears no more of that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ACockpitThatIsGoneHearsNothing() => On(s =>
    {
        long signals = EnbSignalMap.Game.Count;
        var rock = EnbClientGameObject.Create(s.Client, 0x26, 51);
        s.Client.AddGameObject(rock);
        s.Free(s.Cockpit);
        signals = EnbSignalMap.Game.Count;
        s.Cockpit = s.Make();
        s.Cockpit.Open();
        s.Cockpit.ScannerD4!.SetTarget(rock);
        s.Cockpit.ShowHarvest(true);
        Assert.Same(rock, s.Cockpit.CurrentHarvest114);
        s.Free(s.Cockpit);
        Assert.Equal(signals, EnbSignalMap.Game.Count);
        s.Took();
        s.Rig.Said.Clear();
        s.Client.RemoveGameObject(51);
        rock.Destroy();
        Assert.Empty(s.Took());
        s.Cockpit = s.Make();
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysFlyTheShip() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        s.Took();
        void Key(int id, int way, params string[] sent)
        {
            Assert.True(cockpit.OnAction(id));
            Assert.Equal((id, string.Join(", ", sent), way), (id, string.Join(", ", s.Took()), cockpit.Way144));
        }
        Key(EnbCockpitWindow.Forward, 1, "move 0", "thrust 1");
        Assert.Equal((true, false), (cockpit.AheadB8!.Runs74, cockpit.AsternBC!.Runs74));
        // From the press it goes on by itself, which the server is not told.
        Key(EnbCockpitWindow.ToggleForward, 3);
        Key(EnbCockpitWindow.LockForward, 3);
        Key(EnbCockpitWindow.ToggleForward, 0, "move 4", "thrust 0");
        Key(EnbCockpitWindow.LockForward, 3, "move 2", "thrust 1");
        Key(EnbCockpitWindow.LockBackward, 0, "move 4", "thrust 0");
        Key(EnbCockpitWindow.Backward, 2, "move 1", "thrust -1");
        Assert.Equal((false, true), (cockpit.AheadB8.Runs74, cockpit.AsternBC.Runs74));
        Key(EnbCockpitWindow.LockBackward, 4);
        Key(EnbCockpitWindow.LockBackward, 4);
        Key(EnbCockpitWindow.LockForward, 0, "move 4", "thrust 0");
        Key(EnbCockpitWindow.LockBackward, 4, "move 3", "thrust -1");
        Key(EnbCockpitWindow.Stop, 0, "move 4", "thrust 0");
        Assert.Equal((false, false), (cockpit.AheadB8.Runs74, cockpit.AsternBC.Runs74));

        // The steering: once for as long as it is held.
        Key(EnbCockpitWindow.Left, 0, "turn -1", "sideways -1");
        Key(EnbCockpitWindow.Left, 0);
        Assert.Equal((true, false), (cockpit.LeftC0!.Runs74, cockpit.RightC4!.Runs74));
        Key(EnbCockpitWindow.Right, 0, "turn 1", "sideways 1");
        Assert.Equal((false, true), (cockpit.LeftC0.Runs74, cockpit.RightC4.Runs74));
        Key(EnbCockpitWindow.EndTurn, 0, "turn 0", "sideways 0");
        Key(EnbCockpitWindow.EndTurn, 0);
        Key(EnbCockpitWindow.Up, 0, "tilt 1", "upwards 1");
        Key(EnbCockpitWindow.Up, 0);
        Key(EnbCockpitWindow.Down, 0, "tilt -1", "upwards -1");
        Key(EnbCockpitWindow.EndTilt, 0, "tilt 0", "upwards 0");
        Assert.False(cockpit.OnAction(5) || cockpit.OnAction(0x16) || cockpit.OnAction(0x4A) || cockpit.OnAction(0x4F));
        foreach (int id in (int[])[0x48, 0x4B, 0x4C, 0x4D, 0x4E]) Assert.True(cockpit.OnAction(id));
        Assert.Empty(s.Took());

        // Locked by the server.
        Set(&s.Tree->LockSpeed, (byte)1);
        Key(EnbCockpitWindow.Forward, 0);
        Key(EnbCockpitWindow.Stop, 0);
        Key(EnbCockpitWindow.LockBackward, 0);
        Key(EnbCockpitWindow.Left, 0, "turn -1", "sideways -1");
        Set(&s.Tree->LockOrient, (byte)1);
        Key(EnbCockpitWindow.EndTurn, 0);
        Key(EnbCockpitWindow.Up, 0);
        Set(&s.Tree->LockSpeed, (byte)0);
        Set(&s.Tree->LockOrient, (byte)0);

        // Without an engine the player is told.
        Set(&s.Tree->MaxSpeed, 0f);
        foreach (int id in (int[])[8, 9, 0xA, 0xB, 0xC]) Key(id, 0, "chat 17 Engine unavailable. Please wait.");
        Key(EnbCockpitWindow.Stop, 0, "move 4", "thrust 0");
        Assert.Empty(s.Rig.Said);
        cockpit.ResetForStart();
        Assert.Equal(0, cockpit.Way144);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonsFlyTheShip() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        s.Step();
        s.Known();
        s.Step();
        s.Took();
        EnbHeldButtonGadget ahead = cockpit.AheadB8!, astern = cockpit.AsternBC!;
        Assert.True(ahead.IsEnabled() && astern.IsEnabled() && !cockpit.ClickLocks13C);
        // What the server has said once is not said again to the buttons.
        ahead.SetEnabled(false);
        s.Step();
        Assert.False(ahead.IsEnabled());
        ahead.SetEnabled(true);
        void Do(EnbMovingButtonGadget button, bool press, int way, params string[] sent)
        {
            if (press) Press(button);
            else LetGo(button);
            s.Step();
            Assert.Equal((string.Join(", ", sent.Prepend("sound ButtonClick01.wav")), way), (string.Join(", ", s.Took()), cockpit.Way144));
            Assert.False(button.Pressed64 || button.Released66);
        }
        Do(ahead, true, 1, "move 0", "thrust 1");
        Do(ahead, false, 0, "move 4", "thrust 0");
        Do(astern, true, 2, "move 1", "thrust -1");
        Do(astern, false, 0, "move 4", "thrust 0");
        // A second at the highest speed: by itself, with a word of the computer.
        Do(ahead, true, 1, "move 0", "thrust 1");
        ahead.CountTime(true);
        ahead.Held84 = 1.5f;
        s.Step();
        Assert.Equal((3, "sound talk_auto_thrust_engaged.wav"), (cockpit.Way144, string.Join(", ", s.Took())));
        Assert.Equal((true, 2f, 2), (ahead.Runs74, ahead.Speed70, ahead.Mode80));
        // Then a press stops it.
        ahead.Mode80 = 2;
        Do(ahead, true, 0, "move 4", "thrust 0");

        Do(cockpit.LeftC0!, true, 0, "turn -1", "sideways -1");
        Do(cockpit.LeftC0!, false, 0, "turn 0", "sideways 0");
        Do(cockpit.RightC4!, true, 0, "turn 1", "sideways 1");
        Do(cockpit.RightC4!, false, 0, "turn 0", "sideways 0");

        // While it follows another one both rest.
        Do(ahead, true, 1, "move 0", "thrust 1");
        Set(&s.Tree->IsAutoFollowing, (byte)1);
        s.Step();
        Assert.Equal((0, 0, false), (cockpit.Way144, s.Took().Length, ahead.Runs74));
        s.Known();
        // Locked: both off.
        Set(&s.Tree->LockSpeed, (byte)1);
        s.Step();
        Assert.Equal((false, false, false), (ahead.IsEnabled(), astern.IsEnabled(), cockpit.WarpB4!.IsEnabled()));
        Set(&s.Tree->LockOrient, (byte)1);
        s.Step();
        Assert.False(cockpit.LeftC0!.IsEnabled() || cockpit.RightC4!.IsEnabled());
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithTheOptionAPressIsEnough() => On(s =>
    {
        s.Free(s.Cockpit);
        s.Client.Options!.FindBoolean("Cpit_ThrottleClickLocks"u8)->Value = 1;
        s.Cockpit = s.Make();
        var cockpit = s.Cockpit;
        Assert.True(cockpit.ClickLocks13C);
        cockpit.Open();
        s.Step();
        s.Took();
        Press(cockpit.AheadB8!);
        s.Step();
        Assert.Equal(("sound ButtonClick01.wav, move 2, thrust 1", 3), (string.Join(", ", s.Took()), cockpit.Way144));
        Press(cockpit.AheadB8!);
        s.Step();
        Assert.Equal(("sound ButtonClick01.wav, move 4, thrust 0", 0), (string.Join(", ", s.Took()), cockpit.Way144));
        Press(cockpit.AsternBC!);
        s.Step();
        Assert.Equal(("sound ButtonClick01.wav, move 3, thrust -1", 4), (string.Join(", ", s.Took()), cockpit.Way144));
        // The option stays as it is.
        s.Free(cockpit);
        Assert.Equal(1, s.Client.Options.FindBoolean("Cpit_ThrottleClickLocks"u8)->Value);
        s.Cockpit = s.Make();
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonOfTheWarpSaysWhatTheServerSays() => On(s =>
    {
        var cockpit = s.Cockpit;
        var warp = cockpit.WarpB4!;
        cockpit.Open();
        void Says(int available, int state, bool on, string tooltip)
        {
            s.Known();
            Set(&s.Tree->WarpAvailable, available);
            Set(&s.Tree->PrivateWarpState, state);
            s.Step();
            Assert.Equal((available, state, on, tooltip), (available, state, warp.IsEnabled(), s.Tooltip));
            Assert.Equal(on ? 1f : 0.5f, s.Element("WARP_CPIT").Field2FC);
        }
        string Of(string key)
        {
            var text = new EnbUiButtonGadget(null, 0, 0);
            text.SetLocalizedTooltip("UI_CPIT\0"u8, Encoding.ASCII.GetBytes(key + "\0"));
            string said = Encoding.Latin1.GetString(EnbGadget.TextOf(text.GetTooltip()));
            EnbGadget.Destroy(text);
            return said;
        }
        Says(2, 0, true, Of("WARP"));
        Says(1, 0, false, Of("NO_WARP"));
        Says(0, 0, false, Of("CANNOT_WARP"));
        Says(2, 4, false, Of("WARP_LOCKED"));
        Says(2, 5, false, Of("WARP_ENGINE_NOT_INSTALLED"));
        Says(2, 10, false, Of("WARP_LOW"));
        // It gets ready, flies, and rests.
        SetTime(&s.Tree->WarpTriggerTime, (long)s.Client.FrameTime + 100000);
        Says(2, 1, true, Of("WARP_DONE"));
        Assert.Equal(EnbWarpButtonState.Fills, warp.State84);
        Says(2, 2, true, Of("WARP_DONE"));
        Assert.Equal(EnbWarpButtonState.Pulses, warp.State84);
        var light = cockpit.Mesh84.Model1C!.GetSubObjectByName("warp_on")!;
        Assert.False(light.IsHidden());
        SetTime(&s.Tree->WarpTriggerTime, (long)s.Client.FrameTime + 100000);
        Says(2, 7, false, Of("WARP_WAIT"));
        Assert.Equal(EnbWarpButtonState.Empties, warp.State84);
        Assert.True(light.IsHidden());
        light.ReleaseRef();
        // On land.
        s.Client.Place = 1;
        s.Step();
        Assert.Equal((false, Of("ON_PLANET")), (warp.IsEnabled(), s.Tooltip));
        s.Client.Place = 5;
        s.Step();
        Assert.Equal((false, Of("GAS_GIANT")), (warp.IsEnabled(), s.Tooltip));
        s.Client.Place = 0;
        Says(2, 0, true, Of("WARP"));
        // The camera shows a docking: off, and all of it anew behind that.
        s.Known();
        s.Client.Away = true;
        s.Step();
        Assert.Equal((false, Of("CANNOT_WARP"), "100"), (warp.IsEnabled(), s.Tooltip, s.Text("SpeedDisplay")));
        s.Client.Away = false;
        s.Step();
        Assert.Equal((true, Of("WARP")), (warp.IsEnabled(), s.Tooltip));

        // Pressed.
        s.Known();
        s.Took();
        Assert.True(cockpit.OnAction(EnbCockpitWindow.PressWarp));
        Assert.True(warp.Pressed64);
        s.Step();
        Assert.Equal(["sound ButtonClick01.wav", "warp", "upwards 0", "sideways 0", "thrust 0"], s.Took());
        s.Client.Ready = false;
        Press(warp);
        s.Step();
        Assert.Equal(["sound ButtonClick01.wav", "chat 17 Warp path has not finished building!  Press warp again."], s.Took());
        s.Client.Ready = null;
        Press(warp);
        Assert.Empty(s.Rig.Said);
        s.Step();
        Assert.Equal([$"{0x64F}"], s.Rig.Said);
        s.Rig.Said.Clear();
        warp.Forget();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsFoundOpensAndCloses() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        var hulk = EnbClientGameObject.Create(s.Client, 0x19, 50);
        var rock = EnbClientGameObject.Create(s.Client, 0x26, 51);
        s.Client.AddGameObject(hulk);
        s.Client.AddGameObject(rock);
        s.Rig.Said.Clear();
        // Nothing looked at, nothing given.
        cockpit.AllowLoot(null);
        cockpit.AllowLoot(hulk);
        cockpit.LootTarget();
        Assert.Equal([$"{0x4AA}", $"{0x4AD}", $"{0x4A4}"], s.Rig.Said);
        s.Rig.Said.Clear();

        cockpit.ScannerD4!.SetTarget(hulk);
        Assert.Same(hulk, cockpit.ShownTarget);
        s.Took();
        cockpit.LootTarget();
        Assert.Equal(["loot"], s.Took());
        cockpit.AllowLoot(rock);
        Assert.False(cockpit.HulkC8!.Open7C);
        cockpit.AllowLoot(hulk);
        Assert.Equal((true, "trigger 11"), (cockpit.HulkC8.Open7C, string.Join(", ", s.Took())));
        Assert.Same(hulk, cockpit.CurrentHulkF8);
        s.Step();
        Assert.True(cockpit.HulkC8.Open7C);
        // Looted once more it closes; so it does by its button, and when the player looks at something else.
        s.Took();
        cockpit.LootTarget();
        Assert.Equal((false, "trigger 12"), (cockpit.HulkC8.Open7C, string.Join(", ", s.Took())));
        cockpit.AllowLoot(hulk);
        cockpit.HulkC8.OnAction(EnbCockpitItemsWindow.ButtonNumber);
        Assert.False(cockpit.HulkC8.Open7C);
        cockpit.AllowLoot(hulk);
        cockpit.ScannerD4.SetTarget(rock);
        s.Step();
        Assert.Null(cockpit.CurrentHulkF8);
        Assert.False(cockpit.HulkC8.Open7C);

        // What is mined.
        s.Took();
        cockpit.ShowHarvest(true);
        Assert.True(cockpit.HarvestCC!.Open7C);
        Assert.Same(rock, cockpit.CurrentHarvest114);
        cockpit.ShowHarvest(false);
        Assert.False(cockpit.HarvestCC.Open7C);
        cockpit.ShowHarvest(true);
        cockpit.HarvestCC.OnAction(EnbCockpitItemsWindow.ButtonNumber);
        Assert.Equal("action 17 51", s.Took()[^1]);
        Assert.Null(cockpit.CurrentHarvest114);
        s.Rig.Said.Clear(); // what is looked at has no model here, which the scanner says
        cockpit.HarvestCC.OnAction(EnbCockpitItemsWindow.ButtonNumber);
        Assert.Equal([$"{0x491}"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Took();
        cockpit.LeaveHarvest(); // Not in the original client: the same button, and nothing when nothing is mined
        Assert.Empty(s.Rig.Said);
        Assert.Empty(s.Took());
        cockpit.ShowHarvest(true);
        cockpit.LeaveHarvest();
        Assert.Equal(["action 17 51"], s.Took());
        Assert.Null(cockpit.CurrentHarvest114);
        cockpit.ShowHarvest(true);
        cockpit.ScannerD4.SetTarget(null);
        s.Took();
        s.Step();
        Assert.Contains("action 17 51", s.Took());
        cockpit.ShowHarvest(true);
        Assert.Equal([$"{0x4CD}"], s.Rig.Said);
        s.Rig.Said.Clear();
        cockpit.ShowHarvest(false);

        // It goes away while it is open.
        cockpit.ScannerD4.SetTarget(hulk);
        cockpit.AllowLoot(hulk);
        s.Client.RemoveGameObject(50);
        hulk.Destroy();
        Assert.Null(cockpit.CurrentHulkF8);
        Assert.False(cockpit.HulkC8.Open7C);
        s.Rig.Said.Clear();
    });

    /// <summary>0x66, 0x8C and 0x90 (007397D0, 007396F0, 00739BB0) from the frame through the client to the cockpit of its main view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheServersPacketsReachIt() => On(s =>
    {
        void Run(short opcode, EnbPacketTestFrame body)
        {
            var packet = body.Make(opcode);
            Assert.True(packet->Vt->ProcessPacket(packet, s.Client));
            EnbPacket.Delete(packet);
        }
        var cockpit = s.Cockpit;
        cockpit.Open();
        var hulk = EnbClientGameObject.Create(s.Client, 0x19, 50);
        s.Client.AddGameObject(hulk);
        cockpit.ScannerD4!.SetTarget(hulk);
        s.Client.MainView1354 = new EnbMainView { Interface1D0 = cockpit };
        try
        {
            s.Took();
            s.Rig.Said.Clear();
            Run(0x8C, new EnbPacketTestFrame().Net(51));                    // no such wreck
            Assert.False(cockpit.HulkC8!.Open7C);
            Run(0x8C, new EnbPacketTestFrame().Net(50));
            Assert.Equal((true, "trigger 11"), (cockpit.HulkC8.Open7C, string.Join(", ", s.Took())));
            Assert.Same(hulk, cockpit.CurrentHulkF8);
            Run(0x66, new EnbPacketTestFrame().Int(0, 0));
            Assert.True(cockpit.HarvestCC!.Open7C);
            Assert.Same(hulk, cockpit.CurrentHarvest114);
            Run(0x66, new EnbPacketTestFrame().Int(1, 0));
            Assert.False(cockpit.HarvestCC.Open7C);
            s.Took();
            var body = EnbCustomizePacketDecodeTests.Avatar(new EnbPacketTestFrame().Text("a"), 1, "skeleton");
            foreach (string text in new[] { "b", "c", "d", "e", "f", "g", "last" }) body.Text(text);
            Run(0x90, body);
            Assert.Equal((true, "last"), (s.Client.Rescue!.IsOpen, s.Client.Rescue.Last));
            Assert.Equal(["camera 25"], s.Took());
            Assert.Empty(s.Rig.Said);
        }
        finally { s.Client.MainView1354 = null; }
    }, true);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheDamageRisesFromTheGauges() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        var model = cockpit.Mesh84.Model1C!;
        int shield = model.GetNumSubObjectsOnBone(model.GetBoneIndex("shield_bar0")), reactor = model.GetNumSubObjectsOnBone(model.GetBoneIndex("reactor_bar0"));
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int round = 0; round < 3; round++)
        {
            cockpit.QueueIncomingDamage(new EnbInterfaceTextElementRenderObj("ShieldDamage0\0"u8, null, "12\0"u8), null, 3, false);
            cockpit.QueueIncomingDamage(new EnbInterfaceTextElementRenderObj("ShieldDamage1\0"u8, null, "13\0"u8), new EnbInterfaceTextElementRenderObj("PlayerEMPHeader\0"u8, null, "EMP\0"u8), 4, true);
            Assert.Equal((shield + 1, reactor + 2), (model.GetNumSubObjectsOnBone(model.GetBoneIndex("shield_bar0")), model.GetNumSubObjectsOnBone(model.GetBoneIndex("reactor_bar0"))));
            s.Step();
            Assert.Equal(shield + 1, model.GetNumSubObjectsOnBone(model.GetBoneIndex("shield_bar0")));
            for (int i = 0; i < 1000 && model.GetNumSubObjectsOnBone(model.GetBoneIndex("reactor_bar0")) != reactor; i++)
            {
                s.Rig.Pass(20);
                s.View.UpdateView();
                foreach (string bone in (string[])["shield_bar0", "reactor_bar0"])
                {
                    int at = model.GetBoneIndex(bone);
                    for (int k = model.GetNumSubObjectsOnBone(at) - 1; k >= 0; k--)
                    {
                        var part = model.GetSubObjectOnBone(k, at)!;
                        if (part is EnbInterfaceTextElementRenderObj text) text.UpdateGlyphState(out _, out _); // as the picture does
                        part.ReleaseRef();
                    }
                }
            }
            Assert.Equal((shield, reactor), (model.GetNumSubObjectsOnBone(model.GetBoneIndex("shield_bar0")), model.GetNumSubObjectsOnBone(model.GetBoneIndex("reactor_bar0"))));
            if (round == 0) used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });

    private static Vector3 s_velocity;
    private static void Fly(EnbPositionState* self, Vector3* result, uint time) => *result = s_velocity;

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSpeedIsSaidAndCountsAtItsMost() => On(s =>
    {
        var cockpit = s.Cockpit;
        cockpit.Open();
        Set(&s.Tree->MaxSpeed, 200f);
        Set(&s.Tree->MinSpeed, -50f);
        var state = s.Player.PositionState;
        var before = state->Vt;
        var flies = *before;
        flies.GetVelocity = &Fly;
        state->Vt = &flies;
        try
        {
            // The ship looks along x; so many units a second.
            string Says(float speed)
            {
                s_velocity = new Vector3(speed * 0.001f, 0f, 0f);
                s.Step();
                return s.Text("SpeedDisplay") + (s.Element("SpeedDisplay").Field44C != 0 ? " !" : "");
            }
            bool Lit(string name)
            {
                var part = cockpit.Mesh84.Model1C!.GetSubObjectByName(name)!;
                bool lit = !part.IsHidden();
                part.ReleaseRef();
                return lit;
            }
            Assert.Equal(("150", "007", "-30"), (Says(150.5f), Says(7.5f), Says(-30.5f)));
            Assert.Equal("199", Says(199.5f)); // it flies by nothing: no colour
            // The same number is not written again.
            s.Element("SpeedDisplay").SetTextWidgetText("abc\0"u8, 0);
            Assert.Equal(("abc", "198"), (Says(199.25f), Says(198.5f)));
            Says(199.5f);
            Assert.Equal((false, false), (Lit("throttle_on"), Lit("reverse_on")));

            cockpit.OnAction(EnbCockpitWindow.Forward);
            Assert.Equal("197", Says(197.5f));
            Assert.Equal((true, false, 0), (Lit("throttle_on"), Lit("reverse_on"), cockpit.AheadB8!.Mode80));
            Assert.Equal(("198 !", 1), (Says(198.5f), cockpit.AheadB8.Mode80)); // above 0.99 of the most
            cockpit.AheadB8.Held84 = 0.5f;
            Assert.Equal(("198 !", 1), (Says(198.5f), cockpit.AheadB8.Mode80));
            cockpit.OnAction(EnbCockpitWindow.LockForward);
            Assert.Equal("150", Says(150.5f));
            Assert.Equal((true, false), (Lit("throttle_on"), Lit("reverse_on")));

            cockpit.OnAction(EnbCockpitWindow.Stop);
            cockpit.OnAction(EnbCockpitWindow.Backward);
            Assert.Equal(("-49", 0), (Says(-49.25f), cockpit.AsternBC!.Mode80));
            Assert.Equal((false, true), (Lit("throttle_on"), Lit("reverse_on")));
            Assert.Equal(("-49 !", 1), (Says(-49.75f), cockpit.AsternBC.Mode80));
            cockpit.OnAction(EnbCockpitWindow.LockBackward);
            Says(-30f);
            Assert.True(Lit("reverse_on"));
        }
        finally { state->Vt = before; }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ACriticalHitIsHeard() => On(s =>
    {
        var files = EnbClientGameObject.Files;
        using var audio = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        audio.Registry.Values["music volume"] = audio.Registry.Values["sound volume"] = audio.Registry.Values["dialog volume"] = 100;
        audio.Files["hit.wav"] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        audio.Files["sounds.ini"] = "[critical_hit_1.wav]\r\nSoundFilename=hit.wav\r\n"u8.ToArray();
        EnbSoundLibrary.Startup();
        EnbSpeechChannels.Start();
        try
        {
            bool Heard(int inflicted, bool header)
            {
                s.Cockpit.QueueIncomingDamage(new EnbInterfaceTextElementRenderObj("ShieldDamage0\0"u8, null, "12\0"u8), header ? new EnbInterfaceTextElementRenderObj("PlayerEMPHeader\0"u8, null, "EMP\0"u8) : null, inflicted, false);
                bool heard = EnbSpeechChannels.Current->Playing(1) != null;
                EnbSpeechChannels.Current->Stop(1);
                return heard;
            }
            Assert.Equal((false, true, false), (Heard(2, true), Heard(3, true), Heard(3, false)));
        }
        finally
        {
            EnbSpeechChannels.End();
            EnbSoundLibrary.Shutdown();
            EnbClientGameObject.Files = files;
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShipThatIsOutOfOrderCallsForHelp() => On(s =>
    {
        var cockpit = s.Cockpit;
        var dialog = s.Client.Rescue!;
        cockpit.Open();
        s.Step();
        s.Known();
        s.Took();
        Assert.Equal((false, true, true), (s.Element("WARP_CPIT").IsHidden(), s.Element("DISTRESS_CPIT").IsHidden(), s.Element("SPACE_CPIT").IsHidden()));
        cockpit.OnAction(EnbCockpitWindow.Forward);
        s.Took();
        s.Client.OutOfOrder = true;
        s.Step();
        Assert.Equal(["move 4", "thrust 0", "turn 0", "sideways 0", "tilt 0", "upwards 0"], s.Took());
        Assert.Equal((true, 0, EnbWarpButtonState.Full, true), (cockpit.IsOutOfOrder13D, cockpit.Way144, cockpit.WarpB4!.State84, cockpit.WarpB4.IsEnabled()));
        Assert.Equal((true, false), (s.Element("WARP_CPIT").IsHidden(), s.Element("DISTRESS_CPIT").IsHidden()));
        s.Step();
        Assert.Empty(s.Took());

        // The button asks what can be done; the server's answer opens the window.
        Press(cockpit.WarpB4);
        s.Step();
        Assert.Equal(["sound ButtonClick01.wav", "details"], s.Took());
        cockpit.ShowIncapacitated(null);
        Assert.True(dialog.IsOpen);
        Press(cockpit.WarpB4);
        s.Step();
        Assert.Equal(["sound ButtonClick01.wav"], s.Took()); // it is asked already
        (dialog.IsOpen, dialog.Answer) = (false, 1);
        s.Step();
        Assert.Equal(["beacon True", "chat 0 Distress beacon activated."], s.Took());
        s.Step();
        Assert.Empty(s.Took());
        cockpit.ShowIncapacitated(null);
        dialog.IsOpen = false;
        s.Step();
        Assert.Equal(["beacon False", "chat 0 Distress beacon deactivated."], s.Took());
        cockpit.ShowIncapacitated(null);
        cockpit.CloseRescue();
        Assert.False(dialog.IsOpen);
        s.Step();
        Assert.Empty(s.Took());
        cockpit.ShowIncapacitated(null);
        (dialog.IsOpen, dialog.Answer) = (false, 0);
        s.Step();
        Assert.Equal(["rescue"], s.Took());
        s.Step();
        Press(cockpit.WarpB4);
        s.Step();
        Assert.DoesNotContain("details", s.Took());
        Assert.False(cockpit.WarpB4.IsEnabled());           // the tow is on its way

        // It flies again.
        s.Client.OutOfOrder = false;
        s.Step();
        Assert.Equal((false, EnbWarpButtonState.Empty), (cockpit.IsOutOfOrder13D, cockpit.WarpB4.State84));
        Assert.Equal((false, true), (s.Element("WARP_CPIT").IsHidden(), s.Element("DISTRESS_CPIT").IsHidden()));
        Assert.Empty(s.Rig.Said);
    }, true);

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndTheirFramesCostNothing() => On(s =>
    {
        (uint, int, int) Left() => (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, EnbManagedHandles.Live, s.View.Gadgets2C!.GroupCount);
        void Round()
        {
            s.Free(s.Cockpit);
            s.Cockpit = s.Make();
            s.Cockpit.Open();
            s.Step();
            s.Rig.Said.Clear();
            s.Client.Sent.Clear();
        }
        for (int i = 0; i < 4; i++) Round();
        var before = Left();
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(before, Left());
        s.Known();
        for (int i = 0; i < 100; i++) s.Step();
        EnbAllocations.None(300, () => s.Step());
        Assert.Empty(s.Rig.Said);
    });
}
