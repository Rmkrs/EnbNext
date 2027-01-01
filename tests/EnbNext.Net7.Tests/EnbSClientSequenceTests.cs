using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What the sclient makes and lets go (00741180, 00741BB0, 00740F60, 00741B70), with the installed files, and what was missing of 12a and 12b.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class EnbSClientSequenceTests : IDisposable
{
    private readonly EnbPersonalityManager? _personalities = EnbPersonalityManager.Current;
    private readonly EnbTutorialManager? _tutorial = EnbTutorialManager.Current;
    private readonly EnbReadFiles _read = new();
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _load = EnbRslSoundSystem.LoadAudioResource;
    private readonly IEnbControlKeys? _keys = EnbChatGadget.Keys;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly Action<uint, uint, int>? _fails = EnbClientGameObject.ReportFailIfTriggered;

    public EnbSClientSequenceTests()
    {
        EnbSClientSharedResources.RefCount = 0;
        EnbReadFiles.Basset = null;
        EnbControlKeysManager.Forget();
        while (EnbMousePictures.Users > 0) EnbMousePictures.Release();       // a test before may have left them
        EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
    }

    public void Dispose()
    {
        EnbPersonalityManager.Current = _personalities;
        EnbTutorialManager.Current = _tutorial;
        _read.Dispose();
        EnbRslSoundSystem.LoadAudioResource = _load;
        EnbChatGadget.Keys = _keys;
        EnbInputHandlers.Mouse = _mouse;
        EnbSClientSharedResources.RefCount = 0;
        EnbClientGameObject.ReportFailIfTriggered = _fails;
        EnbControlKeysManager.Forget();
    }

    internal static void With(Action<Rig> body, int width = 1024, int height = 768) => Rig.With(rig =>
    {
        using var around = new EnbSClientSequenceTests();
        using var read = new EnbReadFiles();
        EnbReadFiles.Looks = null;
        EnbReadFiles.Legos = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        var assets = EnbW3DAssetManager.Instance;
        using var audio = new EnbWWAudioRig(new EnbMilesSoftwareDevice());
        EnbW3DAssetManager.Instance = assets;
        var files = new WithSounds(EnbGameFiles.Factory, audio, rig.Files);
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(files);
        audio.Files["hum.wav"] = EnbWWAudioPlaylistTests.Tone(1, 44100);
        audio.Files["sounds.ini"] = "[hum]\r\nSoundFilename=hum.wav\r\n"u8.ToArray();
        audio.Files["footsteps.ini"] = [];
        audio.Files["music.ini"] = "[MusicTheme-000]\r\nRace=Progen\r\nComponentCount=1\r\nComponent-00=hum.wav\r\n[MusicTheme-001]\r\nRace=Progen\r\nType=Planet\r\nComponentCount=1\r\nComponent-00=hum.wav\r\n"u8.ToArray();
        audio.Files["sectorsounds5.ini"] = "[Low]\r\nMaxElevation=100\r\nLoopingAmbient1=hum\r\n"u8.ToArray();
        EnbMusicManager.SetOff(false);
        EnbSoundLibrary.Startup();
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        rig.Said.Clear();
        bool done = false;
        try
        {
            body(rig);
            done = true;
        }
        finally
        {
            EnbSoundLibrary.Shutdown();
            EnbMusicManager.SetOff(null);
            while (!done && EnbMousePictures.Users > 0) EnbMousePictures.Release();       // so that the next test does not pay for it
        }
    }, width, height);

    private static EnbIniClass ReadBuffs()
    {
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini"));
        return ini;
    }

    /// <summary>0079B600: in four of the camera's states the warp is off and the speed says "100".</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraIsAwayInFourOfItsStates() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.SetMode(0);
        var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
        var state = typeof(EnbCameraManager).GetProperty(nameof(EnbCameraManager.Current))!; // those have no way in yet
        var before = state.GetValue(client.Camera);
        Assert.True(Enum.GetValues<EnbCameraManager.State>().Length > 9);
        foreach (var now in Enum.GetValues<EnbCameraManager.State>())
        {
            state.SetValue(client.Camera, now);
            bool away = (int)now is 5 or 6 or 7 or 9;
            Assert.Equal((now, away), (now, ((IEnbInterfaceClient)client).IsCameraAway));
            var sort = new EnbLocalInterfaceSort(cockpit);
            cockpit.Step();
            sort.Close();
            Assert.Equal((now, away), (now, Rig.TextOf(cockpit.SpeedText154!).TrimEnd('\0') == "100"));
        }
        state.SetValue(client.Camera, before);
        client.Camera!.Destroy();
        client.Camera = null;
        Assert.False(((IEnbInterfaceClient)client).IsCameraAway);
        End(client);
    });

    /// <summary>In the order of 0050C690: the view steps them and gives them the keys in it. The cockpit has put its scanner and its shortcuts there before itself.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowsOfTheMainViewStandInRetailsOrder() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        var view = client.MainView1354!;
        List<object?> list = [];
        for (var node = view.Windows08.Head; node is not null; node = node.Next0) list.Add(node.Value4);
        var cockpit = (EnbCockpitWindow)view.Interface1D0!;
        object?[] all = [cockpit.ScannerD4, cockpit.ShortcutsDC, cockpit, view.Interface1D4, view.Interface1D8, view.Interface1E4, view.Interface1DC];
        Assert.Equal(all, list.Where(all.Contains));
        Assert.DoesNotContain(null, all);
        End(client);
    });

    private sealed class Pilot : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [];
        void IEnbInterfaceClient.SendWarp() => Sent.Add("warp");
        void IEnbInterfaceClient.SendTrainSkill(int skill) => Sent.Add("train " + skill);
        void IEnbInterfaceClient.SendMove(int kind) => Sent.Add("move " + kind);
        void IEnbInterfaceClient.SendUseItem(byte inventory, byte slot) => Sent.Add($"use {inventory} {slot}");
        void IEnbInterfaceClient.SendTalkAction(byte answer) => Sent.Add("talk " + (sbyte)answer);
        void IEnbInterfaceClient.SendDistressBeacon(bool on) => Sent.Add("beacon " + on);
        void IEnbInterfaceClient.SendRescueRequest(bool fromCockpit) => Sent.Add(fromCockpit ? "rescue" : "rescue by a line");
    }

    // The key that the installed control_keys.ini has for it, pressed and let go in the view that is shown.
    private static void Key(Pilot client, Rig rig, string name)
    {
        foreach (ref var mapping in EnbControlKeysManager.Find(client)!.Keys)
        {
            if (System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) != name) continue;
            foreach (int up in new[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = mapping.First.Key, Flags = (ushort)(mapping.First.Flags | up), X = 0.5f, Y = 0.5f };
                client.MainView1354!.Dispatcher04.Dispatch(ref e);
                Run(client, rig, 1);
            }
            return;
        }
        Assert.Fail(name);
    }

    private sealed class Rescue : IEnbRescueDialog
    {
        public bool IsOpen { get; private set; }
        public void Load() { }
        public void SetView(EnbUiView? view, bool open) { }
        public void Show(EnbIncapacitanceDetailsPacket* packet) => IsOpen = true;
        public void Close() => IsOpen = false;
        public int GetAnswer() => -1;
        public void Release() { }
    }

    private sealed class LostPilot : EnbSClient, IEnbInterfaceClient
    {
        public readonly Rescue Dialog = new();
        IEnbRescueDialog? IEnbInterfaceClient.MakeRescueDialog() => Dialog;
    }

    // A press and its end where the gadget is on the screen, by the pointer and the input of the view that is shown.
    private static void Click(EnbSClient client, Rig rig, EnbGadget gadget)
    {
        var view = client.MainView1354!;
        var at = (from y in Enumerable.Range(0, 200) from x in Enumerable.Range(0, 200) select (X: x / 200f, Y: y / 200f)).First(p => gadget.HitTest(p.X, p.Y));
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(at.X, at.Y);
        Run(client, rig, 2);
        foreach (ushort flags in new ushort[] { 0, 0x1000 })
        {
            var e = new EnbInputEvent { Key = 1, Flags = flags, X = at.X, Y = at.Y };
            EnbInputHandlers.PutEvent(ref e);
            var got = EnbGadget.RunInput(view.Gadgets2C!);
            view.Dispatcher04.Dispatch(ref got);
            Run(client, rig, 1);
        }
    }

    /// <summary>Somebody in space talks to the player, as the server says it: the client's own window, its speech, an answer by the mouse, what he sells in its place, Escape, another view and the end of the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SomebodyInSpaceTalksToThePlayer() => With(rig =>
    {
        var (mouse, state) = (EnbInputHandlers.Mouse, EnbInputHandlers.State);
        EnbInputHandlers.State = new();
        var client = Start(rig, new Pilot());
        void Say(string text, string speech, params (int Action, string Text)[] answers)
        {
            var body = new EnbPacketTestFrame().Text(text).Text(speech).Byte((byte)answers.Length);
            foreach (var (action, answer) in answers) body.Int(action).Text(answer);
            var packet = body.Make(0x54);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbPacket.Delete(packet);
        }
        void Do(int action)
        {
            var packet = new EnbPacketTestFrame().Int(action).Make(0x56);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbPacket.Delete(packet);
        }
        try
        {
            client.IsLoading = false;
            Meet(client, 9, "Jenna", "");
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            client.ShipObjectId = 9;
            client.SetMode(0);
            Run(client, rig, 5);
            var talk = Assert.IsType<EnbSpaceTalkWindow>(client.Talk129C);
            IEnbInterfaceClient asked = client;
            Assert.Same(client.MainView1354, talk.View48);
            Assert.False(talk.Open7C || asked.IsVendorOpen1298 || asked.IsTalkOpen1298);
            client.Sent.Clear();

            Say("Hello, pilot.", "hum.wav", (4, "Who are you?"), (7, "What do you sell?"));
            Assert.True(talk.Open7C && asked.IsTalkOpen1298);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            Run(client, rig, 3);
            Assert.True(EnbSoundLibrary.IsDialogPlaying);
            Assert.Empty(client.Sent);
            Click(client, rig, talk.GetAnswer(1)!);
            Assert.Equal(["talk 7"], client.Sent);
            client.Sent.Clear();

            Do(5);
            Run(client, rig, 3);
            var windows = (EnbPlayerWindows)client.Player1284!;
            Assert.Equal((false, true, true), (talk.Open7C, asked.IsVendorOpen1298, windows.IsAnyOpen));
            Click(client, rig, talk.Vendor15C!.GetButton(12)!);
            Run(client, rig, 2);
            Assert.Equal((true, false), (talk.Open7C, asked.IsVendorOpen1298));
            Assert.Empty(client.Sent);

            foreach (int up in new[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = 0x1B, Flags = (ushort)up, X = 0.5f, Y = 0.5f };
                client.MainView1354!.Dispatcher04.Dispatch(ref e);
                Run(client, rig, 1);
            }
            Assert.Equal(["talk -26"], client.Sent);
            Do(-1);
            Run(client, rig, 1);
            Assert.False(talk.Open7C);

            // What he says next stops what he was saying, and so does another view.
            Say("Listen.", "hum.wav");
            Run(client, rig, 1);
            Assert.True(EnbSoundLibrary.IsDialogPlaying);
            Say("Quiet.", "");
            Run(client, rig, 1);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            Say(string.Join(' ', Enumerable.Range(0, 120).Select(i => $"word{i:000}")), "hum.wav"); // over his next page it goes on
            Run(client, rig, 1);
            Assert.True(EnbSoundLibrary.IsDialogPlaying);
            var speech = talk.Speech12C; // held here, so that another one is not at its place
            EnbHeapRefCountClass.AddRef(&speech->Base.Counted);
            Click(client, rig, talk.MoreDC!);
            Assert.True(EnbSoundLibrary.IsDialogPlaying && talk.Speech12C == speech);
            EnbHeapRefCountClass.ReleaseRef(&speech->Base.Counted);
            // One that has not begun is not dropped by it either.
            Say("Quiet.", "");
            Run(client, rig, 1);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            Say(string.Join(' ', Enumerable.Range(0, 120).Select(i => $"word{i:000}")), "hum.wav");
            talk.OnAction(7);
            Run(client, rig, 1);
            Assert.True(EnbSoundLibrary.IsDialogPlaying);
            // One that cannot be heard now, as the same is said by somebody else, is not said later.
            Say("Listen.", "");
            Run(client, rig, 1);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            EnbSoundLibrary.PlayDialog(null, 2, "hum.wav"u8);
            Say("Listen.", "hum.wav");
            Run(client, rig, 1);
            EnbSoundLibrary.StopDialog();
            Run(client, rig, 2);
            Assert.False(EnbSoundLibrary.IsDialogPlaying);
            Say("Listen.", "hum.wav");
            Run(client, rig, 1);
            client.SetMode(0);
            Run(client, rig, 1);
            Assert.False(EnbSoundLibrary.IsDialogPlaying || talk.Open7C);

            // Another view: with what he sells too.
            Say("Again?", "");
            client.SetMode(2);
            Assert.True(talk.Open7C);
            client.SetMode(0);
            Assert.False(talk.Open7C);
            Say("Again?", "");
            Do(5);
            client.SetMode(0);
            Assert.False(talk.Open7C || asked.IsVendorOpen1298 || talk.Vendor15C.Open7C);
            Say("Again?", "");
        }
        finally
        {
            End(client);
            (EnbInputHandlers.Mouse, EnbInputHandlers.State) = (mouse, state);
        }
    });

    /// <summary>The server says what can be done for a ship that is out of order (0x90), the client's own window asks the player, and the cockpit tells the server the answer.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCanBeDoneForTheShipIsAsked() => With(rig =>
    {
        var (mouse, state) = (EnbInputHandlers.Mouse, EnbInputHandlers.State);
        EnbInputHandlers.State = new();
        var client = Start(rig, new Pilot());
        try
        {
            client.IsLoading = false;
            Meet(client, 9, "Jenna", "");
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            client.ShipObjectId = 9;
            client.SetMode(0);
            Run(client, rig, 5);
            var dialog = Assert.IsType<EnbAvatarDialog>(((EnbCockpitWindow)client.MainView1354!.Interface1D0!).RescueE0);
            Assert.Same(client.MainView1354, dialog.View48);
            Assert.False(dialog.Open7C);
            void Ask(int answer, string expected)
            {
                client.Sent.Clear();
                var packet = EnbAvatarDialogTests.Question("Hestia", "", "Well?", ["Tow", "Wait", "No"], ["Hold on.", "", ""]);
                Assert.True(packet->Vt->ProcessPacket(packet, client));
                EnbPacket.Delete(packet);
                Assert.True(dialog.Open7C);
                Run(client, rig, 3);
                Assert.True(dialog.Open7C);
                Click(client, rig, dialog.GetButton(4 + answer));
                if (answer == 0)
                {
                    Assert.True(dialog.Open7C); // the last word
                    Assert.Empty(client.Sent);
                    Click(client, rig, dialog.GetButton(0));
                }
                Run(client, rig, 2);
                Assert.False(dialog.Open7C);
                Assert.Equal(expected, string.Join(",", client.Sent));
            }
            Ask(0, "rescue");
            Ask(1, "beacon True");
            Ask(2, "");
        }
        finally
        {
            End(client);
            (EnbInputHandlers.Mouse, EnbInputHandlers.State) = (mouse, state);
        }
    });

    /// <summary>What can be done for a ship that is out of order is asked no more when the client has shown another view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherViewEndsTheQuestionOfTheRescue() => With(rig =>
    {
        var client = Start(rig, new LostPilot());
        client.IsLoading = false;
        client.SetMode(0);
        var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
        cockpit.ShowIncapacitated(null);
        Assert.True(client.Dialog.IsOpen);
        ((IEnbSClientInterface)client).AfterViewPanelsShown();
        Assert.False(client.Dialog.IsOpen);
        End(client);
    });

    /// <summary>The cockpit as the client makes it and nobody else: it steps, its keys do what they say, a number of the damage rises and goes, and a client that ends with it open leaves nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowOfTheCharacterOpensInTheClient() => With(rig =>
    {
        var (mouse, state) = (EnbInputHandlers.Mouse, EnbInputHandlers.State);
        EnbInputHandlers.State = new();
        var sounds = EnbTextSoundList.CreateSoundEffect;
        EnbTextSoundList.CreateSoundEffect = static _ => null; // the buffer of a sound goes two seconds later, on another thread: not to be counted here
        try
        {
            (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
                EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            (int, int, int, int, uint, int, uint) before = default;
            for (int round = 0; round < 6; round++)
            {
                var client = Start(rig, new Pilot());
                client.IsLoading = false;
                Meet(client, 9, "Jenna", "");
                var ship = EnbClientGameObject.Create(client, 1, 9);
                client.AddGameObject(ship);
                client.ShipObjectId = 9;
                client.SetMode(0);
                var rpg = &((EnbLocalPlayerAuxData*)((IEnbInterfaceClient)client).PlayerTree12C0)->RPGInfo;
                int skill = Enumerable.Range(0, EnbSkillNames.Count).First(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 == 0);
                for (int i = 0; i < EnbSkillNames.Count; i++)
                {
                    var own = (EnbSkillAuxData*)rpg->Skills.Begin[i];
                    EnbItemsTestWorld.Set(&own->Availability, new EnbSkillAvailability { Value0 = i == skill ? 4u : 0u, ValueC = 1 });
                    EnbItemsTestWorld.Set(&own->Level, 1);
                    EnbItemsTestWorld.Set(&own->QuestOnlyLevels, 9);
                }
                EnbItemsTestWorld.Set(&rpg->SkillPowerupAbilityNumber, -1);
                Run(client, rig, 5);
                var windows = (EnbPlayerWindows)client.Player1284!;
                var window = Assert.IsType<EnbCharacterWindow>(windows.CharacterA4);
                Assert.Same(client.MainView1354, window.View48);
                Assert.False(window.Open7C);
                client.Sent.Clear();
                windows.Toggle(EnbPlayerWindows.Character);
                for (int i = 0; i < 600 && !window.Open7C; i++) Run(client, rig, 1); // the bridge turns first
                var page = window.SkillsB4!;
                Assert.True(window.Open7C && page.Open7C && page.SheetC0!.Open7C);
                Run(client, rig, 3);
                Assert.NotNull(page.SheetC0.PictureA8!.Person2C);
                Assert.IsType<EnbExperienceBars>(page.SheetC0.Bars8C);
                Assert.Equal(1, page.List.Length);
                Click(client, rig, page.List[0]);
                Assert.True(page.DetailsFC!.Open7C && page.DetailsFC.TrainB4!.IsEnabled());
                Assert.DoesNotContain(client.Sent, x => x.StartsWith("train", StringComparison.Ordinal));
                Click(client, rig, page.DetailsFC.TrainB4);
                Run(client, rig, 5);
                Assert.Equal(["train " + skill], client.Sent.Where(x => x.StartsWith("train", StringComparison.Ordinal)));
                Click(client, rig, window.GetButton(2));
                Assert.True(window.MissionsB8!.Open7C && !page.Open7C);
                Click(client, rig, window.GetButton(3));
                Assert.True(window.FactionsBC!.Open7C && !window.MissionsB8.Open7C);
                Click(client, rig, window.GetButton(4));
                Assert.False(window.Open7C);
                if (round % 2 == 0)
                {
                    windows.Toggle(EnbPlayerWindows.Character);
                    for (int i = 0; i < 600 && !window.Open7C; i++) Run(client, rig, 1);
                    Assert.True(window.Open7C);
                }
                End(client);
                if (round == 3) before = Now();
                else if (round == 5) Assert.Equal(before, Now());
            }
        }
        finally { (EnbInputHandlers.Mouse, EnbInputHandlers.State, EnbTextSoundList.CreateSoundEffect) = (mouse, state, sounds); }
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCockpitLivesInTheClient() => With(rig =>
    {
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, uint, int, uint) before = default;
        for (int round = 0; round < 6; round++)
        {
            var client = Start(rig, new Pilot());
            client.IsLoading = false;
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            client.SetMode(0);
            var tree = (EnbShipAuxData*)ship.AuxDataTree;
            foreach (var (value, to) in new[] { ((nint)(&tree->MaxSpeed), 2f), ((nint)(&tree->MinSpeed), -1f) })
            {
                var speed = (EnbAuxDataValue<float>*)value;
                speed->Value = to;
                speed->Property.Vt->FinalizeIncomingUpdate(&speed->Property, &speed->Property);
            }
            tree->WarpAvailable.Value = 2;
            tree->WarpAvailable.Property.Vt->FinalizeIncomingUpdate(&tree->WarpAvailable.Property, &tree->WarpAvailable.Property);
            Run(client, rig, 3);
            var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
            Assert.True(cockpit.WarpB4!.IsEnabled());
            Key(client, rig, "Move Forward");
            Assert.Equal(["move 0", "move 4"], client.Sent);
            client.Sent.Clear();
            var model = cockpit.Mesh84.Model1C!;
            int bone = model.GetBoneIndex("shield_bar0"), parts = model.GetNumSubObjectsOnBone(bone);
            client.DamageFeedback!.QueueIncomingDamage(new EnbInterfaceTextElementRenderObj("ShieldDamage0\0"u8, null, "12\0"u8), null, 3, false);
            Assert.Equal(parts + 1, model.GetNumSubObjectsOnBone(bone));
            Run(client, rig, 2);
            Assert.Equal(parts + 1, model.GetNumSubObjectsOnBone(bone));
            Run(client, rig, 400);
            Assert.Equal(parts, model.GetNumSubObjectsOnBone(bone));
            // A buff as the server tells it comes into its row, and goes.
            var row = (EnbBuffWindow)client.MainView1354.Interface1D4!;
            Assert.True(row.Open7C || row.Mesh84.Model1C!.PeekScene() is not null);
            using var buffs = ReadBuffs();
            string kind = System.Text.Encoding.Latin1.GetString(EnbIniClass.FindEntry(buffs.FindSection("BUFF-0"u8)!.Value, "BuffType"u8)!.Value.Value).TrimEnd('\0');
            foreach (string says in new[] { kind, "" })
            {
                byte[] data = EnbAuxDataTestData.Of((EnbAuxDataTestData.FirstBuffType, says), (EnbAuxDataTestData.FirstBuffStays, (byte)1));
                var packet = new EnbPacketTestFrame().Int(9).Short((short)data.Length).Byte(data).Make(0x1B);
                packet->Vt->ProcessPacket(packet, client);
                EnbPacket.Delete(packet);
                Run(client, rig, 2);
                Assert.Equal(says != "", row.Buffs[0] is not null);
            }
            Key(client, rig, "Warp");
            Assert.Contains("warp", client.Sent);
            Assert.True(cockpit.Open7C);
            // The gutter is in the scene by itself: it goes with the cockpit that is still shown.
            var gutter = cockpit.GutterB0!;
            gutter.AddRef();
            Assert.NotNull(gutter.PeekScene());
            End(client);
            Assert.Equal((null, 1), (gutter.PeekScene(), gutter.RefCount));
            gutter.ReleaseRef();
            if (round == 2) before = Now();
            else if (round > 2) Assert.Equal(before, Now());
        }
    });

    // Its camera stays where the test puts it.
    private sealed class StillPilot : EnbSClient
    {
        protected override IEnbSClientCamera? MakeCamera12A8() => null;
    }

    private static readonly List<uint> s_targets = [];

    private static bool SendTarget(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        if (envelope->Opcode == 0x17) s_targets.Add(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length)[4..]));
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    /// <summary>A click takes what is under the mouse in space: of three behind each other the one the radar has there, one at the edge of the picture by its icon, and none that lies under a window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickIntoSpaceTakesWhatIsThere() => With(rig =>
    {
        var vt = (EnbPacketCacheConnectionVt*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        var connection = (EnbPacketCacheConnection*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        vt->Base.SendPacket = &SendTarget;
        connection->Base.Base.Vt = &vt->Base;
        var (mouse, state) = (EnbInputHandlers.Mouse, EnbInputHandlers.State);
        EnbInputHandlers.State = new();
        var client = Start(rig, new StillPilot());
        try
        {
            client.Connection1124 = connection;
            client.IsLoading = false;
            client.AddGameObject(new EnbTargetReticleTests.Placed(client, 1, 9, Vector3.Zero, 5f));
            client.SetMode(0);
            var view = client.MainView1354!;
            var cockpit = (EnbCockpitWindow)view.Interface1D0!;
            var radar = (EnbRadarSystem)view.Radar80!;
            view.Camera!.SetTransform(EnbMatrix3D.Identity);
            void Add(uint id, float x, float y, float z) => client.AddGameObject(new EnbTargetReticleTests.Placed(client, 0, id, new Vector3(x, y, z), 5f));
            Add(20, 0f, 0f, -300f);
            Add(21, 0f, 0f, -100f);
            Add(22, 0f, 0f, -200f);
            Add(23, 5000f, 0f, -100f);
            void Frame()
            {
                Run(client, rig, 1);
                view.RefreshRadar(null);
            }
            // What a click at that place asks the server for: 0 nothing.
            uint Click(float x, float y)
            {
                EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
                Frame();
                Frame();
                s_targets.Clear();
                foreach (ushort flags in new ushort[] { 0, 0x1000 })
                {
                    var e = new EnbInputEvent { Key = 1, Flags = flags, X = x, Y = y };
                    EnbInputHandlers.PutEvent(ref e);
                    var got = EnbGadget.RunInput(view.Gadgets2C!);
                    view.Dispatcher04.Dispatch(ref got);
                    Frame();
                }
                Assert.Null(EnbGadget.StickyLeft);
                return s_targets.Count == 0 ? 0u : Assert.Single(s_targets);
            }
            uint middle = Click(0.5f, 0.5f);
            Assert.Contains(middle, new uint[] { 20, 21, 22 });
            Assert.Equal(middle, radar.UnderMouse!.ObjectId);
            Assert.Equal(0u, Click(0.5f, 0.3f));
            Assert.Null(radar.UnderMouse);
            Assert.Equal(23u, Click(0.985f, 0.5f));

            // The right button in the middle flies the ship, but not while it flies by its buttons.
            EnbSpaceGadget? space = null;
            for (var all = new EnbGadgetIterator(view.Gadgets2C!); all.Current() is { } gadget; all.Next()) space ??= gadget as EnbSpaceGadget;
            space!.Throttles48 = true;
            // Behind every other gadget, and shown and hidden with the model.
            Assert.Same(space, cockpit.SpaceAC);
            Assert.NotEqual(0u, space.Flags2C & 0x2000);
            int chained = 0;
            for (var node = cockpit.Mesh84.Chain20.Head4; node is not null; node = node.Next0) if (node.View4 == (object)space) chained++;
            Assert.Equal(1, chained);
            var most = &((EnbShipAuxData*)client.GetPlayerObject()!.AuxDataTree)->MaxSpeed;
            most->Value = 2f;
            most->Property.Vt->FinalizeIncomingUpdate(&most->Property, &most->Property);
            bool Thrusts()
            {
                radar.SetUnderMouse(null);
                EnbInputEvent e = default;
                bool thrusts = false;
                foreach (uint events in new uint[] { 0x10, 0x40 })
                {
                    EnbGadget.EventFlags = events;
                    Assert.True(space.HandleInput(ref e, 0.5f, 0.5f, events));
                    thrusts |= space.Thrusts49;
                }
                Assert.False(space.Steers4A);
                EnbGadget.EventFlags = 0;
                return thrusts;
            }
            Assert.True(Thrusts());
            Assert.True(cockpit.OnAction(EnbCockpitWindow.LockForward));
            Assert.NotEqual(EnbCockpitWindow.Still, cockpit.Way144);
            Assert.False(Thrusts());
            Assert.True(cockpit.OnAction(EnbCockpitWindow.Stop));
            Assert.True(Thrusts());

            // Behind the first place of the shortcuts: the window has the mouse.
            cockpit.ShortcutsDC!.BarsAC[0].Places10[0].GetBox(out var box);
            float across = (box.Center.X + 320f) / 640f, down = (240f - box.Center.Y) / 480f;
            view.Camera.GetProjectionBounds(out var min, out var max);
            Add(24, (min.X + across * (max.X - min.X)) * 100f, (max.Y - down * (max.Y - min.Y)) * 100f, -100f);
            Assert.Equal(0u, Click(across, down));
            Assert.Equal(24u, radar.UnderMouse!.ObjectId);
        }
        finally
        {
            client.Connection1124 = s_nobody; // to whom the talk says goodbye
            End(client);
            System.Runtime.InteropServices.NativeMemory.Free(connection);
            System.Runtime.InteropServices.NativeMemory.Free(vt);
            (EnbInputHandlers.Mouse, EnbInputHandlers.State) = (mouse, state);
        }
    });

    /// <summary>The whole client with a ship in space, on the smallest and on a wide screen: the buttons of the cockpit and the places of the shortcuts are on it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCockpitStandsOnTheScreen()
    {
        foreach (var (width, height) in ((int, int)[])[(1024, 768), (2560, 1440)])
            With(rig =>
            {
                var client = Start(rig, new EnbSClient());
                IEnbInterfaceClient asked = client;
                client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
                client.SetMode(0);
                var view = client.MainView1354!;
                var cockpit = Assert.IsType<EnbCockpitWindow>(view.Interface1D0);
                Assert.Same(cockpit.ShortcutsDC, asked.ShortcutBar00514400);
                Assert.Same(cockpit, client.DamageFeedback);
                Assert.Equal((true, true, true), (cockpit.Open7C, cockpit.ShortcutsDC!.Open7C, cockpit.ScannerD4!.Open7C));
                for (int i = 0; i < 3; i++)
                {
                    rig.Pass(20);
                    client.FrameTime += 20;
                    view.UpdateView();
                }
                view.GetBounds(out var least, out var most);
                (string Name, EnbGadget? Gadget)[] all = [("warp", cockpit.WarpB4), ("ahead", cockpit.AheadB8), ("astern", cockpit.AsternBC), .. cockpit.ShortcutsDC.BarsAC.SelectMany((bar, i) => bar.Places10.Select((place, k) => ($"place {i} {k}", (EnbGadget?)place)))];
                foreach (var (name, gadget) in all)
                {
                    gadget!.GetBox(out var box);
                    var from = box.Center - box.Extent;
                    var to = box.Center + box.Extent;
                    Assert.True(from.X >= least.X && to.X <= most.X && from.Y >= least.Y && to.Y <= most.Y && from.X < to.X && from.Y < to.Y, $"{width} {name} {from} {to} in {least} {most}");
                }
                // The installed model has both turn buttons below the picture, and client.exe names no animation of it that would bring them up: the ship is turned by the keys and the mouse.
                foreach (var gadget in new EnbGadget[] { cockpit.LeftC0!, cockpit.RightC4! })
                {
                    gadget.GetBox(out var box);
                    Assert.True(box.Center.Y + box.Extent.Y < least.Y);
                }
                End(client);
            }, width, height);
    }

    /// <summary>The installed files, but for the sounds.</summary>
    private sealed class WithSounds(IEnbFileFactory own, EnbWWAudioRig audio, IEnbFileFactory files) : IEnbFileFactory
    {
        private readonly HashSet<IEnbFileClass> _mine = [];
        public IEnbFileClass? GetFile(string name)
        {
            if (!audio.Files.ContainsKey(name)) return files.GetFile(name);
            var file = own.GetFile(name)!;
            lock (_mine) _mine.Add(file);
            return file;
        }

        public void ReturnFile(IEnbFileClass file)
        {
            bool mine;
            lock (_mine) mine = _mine.Remove(file);
            (mine ? own : files).ReturnFile(file);
        }
    }

    private sealed class Window : EnbInterfaceWindow, IEnbChatPanel
    {
        private readonly string _name;
        private readonly List<string> _log;

        public Window(string name, List<string> log, IEnbInterfaceClient client) : base(client, 0x84)
        {
            (_name, _log) = (name, log);
            log.Add("made " + name);
        }

        void IEnbChatPanel.RebuildDestinations() { }
        void IEnbChatPanel.NextDestination(bool back) { }
        bool IEnbChatPanel.SelectLastChannel() => false;
        bool IEnbChatPanel.SelectChannel(int channel) => false;
        void IEnbChatPanel.SelectPlayer(byte* name) { }
        void IEnbChatPanel.OpenReplyMenu(bool open) { }
        uint IEnbChatPanel.Target118 => 0;
        public float? LowerEdge138 => null;
        void IEnbChatPanel.SetTarget(uint id, bool isPlayer) { }
        public override void Load() => _log.Add("load " + _name);
        public override void SetView(EnbUiView? view, bool open)
        {
            _log.Add($"{_name} {(view == null ? "no view" : view is EnbMainView ? "main" : "other")} {open}");
            base.SetView(view, open);
        }

        protected override void Destruct()
        {
            _log.Add("gone " + _name);
            base.Destruct();
        }
    }

    private class Client(List<string> log) : EnbSClient
    {
        public readonly List<string> Log = log;
        protected override IEnbChatPanel? MakeChatPanel127C() => new Window($"chat, mouse {Mouse!.SetPicture00515120(2)}", Log, this);
        protected override EnbInterfaceWindow? MakeLines1280() => new Window("lines", Log, this);
        protected override EnbInterfaceWindow? MakePlayer1284() => new Window($"player, galaxy {Galaxy12A0 != null}, bridge {Bridge128C != null}", Log, this);
        protected override EnbInterfaceWindow? MakeHotKeys1290() => new Window($"hot keys, bridge {Bridge128C != null}, view {MainView1354 != null}", Log, this);
        protected override EnbInterfaceWindow? MakeTalk129C() => new Window($"talk, start {View1358 != null}, camera {MainView1354!.Camera != null}", Log, this);
        protected override void MakeMainViewWindows(EnbMainView view)
        {
            Log.Add($"main view's, map {LoadingView != null}");
            base.MakeMainViewWindows(view);
        }

        protected override IEnbSClientCamera? MakeCamera12A8()
        {
            Log.Add($"camera, view's {MainView1354!.Camera != null}, talk {CurrentTalk1298 == Talk129C && Talk129C!.Count3C == 3}, music {Music132C != null}");
            return new Ear(this);
        }
    }

    private sealed class Ear(Client client) : IEnbSClientCamera
    {
        public void Process() { }
        public void QueueEvent(int cameraEvent) => client.Log.Add("event " + cameraEvent);
        public void Destroy() => client.Log.Add($"camera gone, music {client.Music132C != null}, main view {client.MainView1354?.Scene110 != null}");
        public bool RunsEngine => false;
        public bool Follows => false;
        public float Heading08 { get; set; }
        public float Distance0C { get; set; }
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }
    }

    private static EnbOptionsManager NewOptions() => EnbOptionsManager.Load(1, new EnbGraphicsDefaults(20000, 20000, 4, 0), new EnbIniTestDocs.TextFiles(""));

    // for EnbCameraManagerTests
    internal static void WithClientFiles(Action body) => With(_ => body());
    internal static EnbOptionsManager OwnOptions() => NewOptions();
    internal static void EndClient(EnbSClient client) => End(client);
    internal static void GiveNobody(EnbSClient client) => client.Connection1124 = s_nobody;

    // The client always has a connection; this one takes every packet and does nothing with it, and says that a message needs 120 ms.
    private static readonly EnbPacketCacheConnection* s_nobody = MakeNobody();

    private static EnbPacketCacheConnection* MakeNobody()
    {
        var vt = (EnbPacketCacheConnectionVt*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        var connection = (EnbPacketCacheConnection*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        vt->Base.SendPacket = &Take;
        vt->Base.GetStatistics = &Count;
        connection->Base.Base.Vt = &vt->Base;
        return connection;
    }

    private static bool Take(EnbConnection* self, EnbPacket* packet) => true;

    private static bool Count(EnbConnection* self, float* sent, float* received, void* roundTrip, void* size, void* used, void* lost, void* nothingFor)
    {
        (*sent, *received, *(float*)roundTrip, *(float*)size, *(float*)used, *(float*)lost, *(int*)nothingFor) = (30f, 12f, 120f, 0f, 0f, 1f, 0);
        return true;
    }

    internal static T Start<T>(Rig rig, T client) where T : EnbSClient
    {
        client.Connection1124 = s_nobody;
        client.FrameTime = 1000;
        client.PlayerObjectId = 9;
        client.Options = NewOptions();
        client.MakeParts();
        return client;
    }

    internal static void End(EnbSClient client)
    {
        client.ReleaseParts();
        client.Destroy();
        client.Options!.Destroy();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASectorOnLandComesAndGoes() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        try
        {
            client.SetMode(1);
            var view = client.MainView1354!;
            var screen = ((EnbMainViewSkyScreen)view.Interface1DC!).Screen;
            string? NameOf(int model)
            {
                var sky = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(EnbBaseAssetRenderObjectFactory.Basset!, model, client, 1f, [0f, 0f, 0f])!;
                string? name = sky.GetName();
                sky.ReleaseRef();
                return name;
            }
            rig.Said.Clear();
            Assert.Null(client.SectorSounds1330);
            client.EnterSector(-1, 1493);
            Assert.Equal((1, -1, 1493), (client.Mode, client.EnvironmentBaseId, view.OrbitalSector));
            Assert.Equal(NameOf(0x3FC), screen.Sky!.GetName());
            var before = screen.Sky;
            before.AddRef();
            Assert.NotNull(view.Land);
            Assert.True(client.LandHeights1144 != null && ReferenceEquals(client.LandHeights1144, view.Land.HeightField));
            Assert.NotNull(client.SectorSounds1330);
            Assert.Empty(rig.Said);
            EnbSectorJoinData join = default;
            join.Sector = 5;
            client.HandOff(&join, "a"u8, "b"u8, "c"u8, "d"u8);
            Assert.Equal((null, null, 5), (view.Land, client.LandHeights1144, client.Join12D8.Sector));
            // On a gas giant: its sky, and its wind, which this sector has not.
            client.SetMode(5);
            view.Rate1BC = Vector3.One;
            client.EnterSector(-1, 1060);
            Assert.Equal((Vector3.Zero, null, 1060), (view.Rate1BC, view.Land, view.OrbitalSector));
            Assert.Equal(NameOf(0x475), screen.Sky!.GetName());
            Assert.Equal(1, before.RefCount);
            before.ReleaseRef();
            client.EnterSector(0x3FC, 1060);     // the server says which
            Assert.Equal(NameOf(0x3FC), screen.Sky!.GetName());
            Assert.NotEqual(NameOf(0x3FC), NameOf(0x475));
        }
        finally { End(client); }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientHasWhatTheGameNeeds() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        try
        {
            Assert.True(client.HasParts);
            Assert.NotEqual(0, client.Definitions!.Length);
            Assert.True(client.DecalDefinitions1334 is { TextureCount: > 0, SwatchCount: > 0 });
            Assert.NotNull(client.DecalManager);
            Assert.NotEmpty(client.Colours);
            Assert.Equal((1, 1), (EnbSClientSharedResources.RefCount, EnbMousePictures.Users));
            Assert.True(EnbBaseAssetRenderObjectFactory.Basset!.TryGetSection("BASE-28", out _));
            Assert.Same(client, EnbControlKeysManager.Find(client)!.Client);
            Assert.Same(EnbControlKeysManager.Instance, EnbChatGadget.Keys);
            Assert.Equal(2, ((EnbInterfaceMouse)client.Mouse!).Picture0C);
            IEnbInterfaceClient window = client;
            Assert.True(window.Galaxy12A0 != null && !window.Galaxy12A0->ShowsAll98 && window.Galaxy12A0->Size84 > 0);
            Assert.NotNull(window.Verbs1294);
            Assert.NotNull(client.Targeting12A4);
            Assert.Same(client.Bridge128C, client.Target128C);
            Assert.True(client.LocalPlayer.PlayerVar != null && client.LocalPlayer.Player != null);

            var view = client.MainView1354!;
            Assert.Same(client, view.OrbitalManager!.Client);
            Assert.Same(EnbBaseAssetRenderObjectFactory.Basset, view.OrbitalManager.Basset);
            view.Camera!.GetClipPlanes(out float near, out float far);
            Assert.Equal((6f, 600000f, 1), (near, far, view.Camera.RefCount));
            Assert.NotNull(view.Interface1DC);
            Assert.IsType<EnbRadarSystem>(view.Radar80);
            Assert.NotNull(view.GutterRadar84);
            Assert.NotEqual(0, client.EnvironmentMap!.Entries.Count);
            Assert.NotNull(((EnbLoadingView)client.LoadingView!).Scene24);
            Assert.Same(client, ((EnbLoadingView)client.LoadingView).Client4C);
            var start = (EnbInitializationView)client.View1358!;
            Assert.Equal((1, true, 2), (start.ViewType18, start.Windows08.Head!.Next0!.Next0 is null, start.Menu4C!.Count3C)); // its question and its menu
            Assert.Same(client, Assert.IsType<EnbCameraManager>(client.Camera).Client);
            Assert.Equal((1000u, 0, 3), (client.CameraTurnedTime, client.CameraTurned12B4, client.Countdown));
            Assert.NotNull(client.Music132C);
            Assert.NotNull(((IEnbMainViewSClient)client).Text13C4);
            Assert.NotNull(client.DebugText!.Font13C8);
            // The installed file of the abilities has 23 keys that are no numbers (line 0x72).
            Assert.Equal(Enumerable.Repeat("114", 23), rig.Said);
        }
        finally { End(client); }
        Assert.Equal((0, 0), (EnbSClientSharedResources.RefCount, EnbMousePictures.Users));
        Assert.Null(EnbControlKeysManager.Find(client));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheCameraIsMadeWithTheParts() => With(rig =>
    {
        ulong used = 0;
        for (int i = 0; i < 3; i++)
        {
            if (i == 2) used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;       // the tables are made
            var client = Start(rig, new EnbSClient());
            var camera = Assert.IsType<EnbCameraManager>(client.Camera);
            camera.Process();
            Assert.Equal(EnbCameraManager.State.Wait, camera.Current);
            var ship = EnbClientGameObject.Create(client, 1, 9);
            var data = new EnbConstantPositionalData { Position = new Vector3(1000f, -2000f, 300f), Orientation = Quaternion.Identity };
            EnbPositionState.Delete(ship.PositionState);
            ship.PositionState = EnbFixedPositionState.New(&data);
            client.AddGameObject(ship);
            camera.Process();
            camera.Process();
            Assert.Equal(EnbCameraManager.State.Follow, camera.Current);
            var eye = client.MainView1354!.Camera!.Transform;
            Assert.Equal((camera.Place.X, camera.Place.Y, camera.Place.Z), (eye.M14, eye.M24, eye.M34));
            Assert.InRange(Vector3.Distance(camera.Place, data.Position), 1f, 1000f);
            // An event of the game arrives.
            client.QueueCameraEvent(1);
            camera.Process();
            Assert.Equal(EnbCameraManager.State.Wait, camera.Current);
            End(client);
            Assert.Null(client.Camera);
        }

        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });

    // A player with the looks of the first choice, as 0x61 brings him.
    internal static void Meet(EnbSClient client, int id, string first, string last)
    {
        var looks = EnbClientAvatarData.CreateDefault(2, 0, 0);
        byte[] Name(string name)
        {
            byte[] place = new byte[EnbClientAvatarData.NameSize];
            System.Text.Encoding.Latin1.GetBytes(name).CopyTo(place, 0);
            return place;
        }
        var body = new EnbPacketTestFrame().Int(id).Byte(Name(first)).Byte(Name(last)).Byte(looks.Bytes[0x08..0x0E]).Byte(looks.Bytes[0x10..0x2E]).Byte(looks.Bytes[0x30..0xAC])
            .Text(System.Text.Encoding.Latin1.GetString(looks.Text ?? [])).Byte(looks.Bytes[0xAC..0xD4]);
        var packet = body.Make(0x61);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ATradeShowsTheNamesOfBothAsTheServerSentThem() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.SetMode(0);
        var view = client.MainView1354!;
        var trade = (EnbPlayerTradeWindow)view.Interface1E4!;
        Meet(client, 9, "Jenna", "");
        Meet(client, 77, "Loric", "Vale");
        Meet(client, 78, new string('a', 0x14), new string('b', 0x14)); // both fill their places, without a 0
        rig.Said.Clear();
        string Text(string name)
            => System.Text.Encoding.Latin1.GetString(EnbAttachedTexts.Instance!.Get(System.Text.Encoding.Latin1.GetBytes(name + "\0"), trade.Mesh84.Model1C).Text.Text).TrimEnd('\0');
        void Say(byte type, int partner)
        {
            var packet = new EnbTradePacket { PartnerId = partner, Type = type };
            Assert.True(EnbTradePacket.Table->ProcessPacket(&packet.Base, client));
        }
        foreach (var (id, name) in new[] { (77, "Loric Vale"), (78, new string('a', 0x14) + " " + new string('b', 0x14)) })
        {
            Say(0, id);
            rig.Pass(20);
            view.UpdateView();
            Assert.Equal(("Jenna", name), (Text("PLAYER_NAME_TRADE00"), Text("RECIPIENT_NAME_TRADE00")));
            Say(1, 0);
        }
        Assert.DoesNotContain($"{0xBD}", rig.Said);
        byte* full = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        new Span<byte>(full, 2 * EnbClientAvatarData.NameSize + 2).Fill(0xEE);
        Assert.Equal((5, (byte)0, (byte)0xEE), (EnbClientAvatarData.FullName(client.FindAvatar(9)!.AvatarData, full), full[5], full[6]));
        End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheServerBeginsAndEndsATrade() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.SetMode(0);
        IEnbInterfaceClient asked = client;
        var view = client.MainView1354!;
        var trade = Assert.IsType<EnbPlayerTradeWindow>(view.Interface1E4);
        Assert.Same(view, trade.View48);
        Assert.Equal((false, true), (trade.Open7C, asked.CanTrade));
        Assert.Same(trade, asked.ShownTrade);
        void Say(byte type, int partner = 0)
        {
            var packet = new EnbTradePacket { PartnerId = partner, Type = type };
            Assert.True(EnbTradePacket.Table->ProcessPacket(&packet.Base, client));
        }
        Assert.Equal(Enumerable.Repeat("114", 23), rig.Said); // the installed file of the abilities (line 0x72)
        rig.Said.Clear();
        Say(0, 77);
        // There are no people here, so nobody knows the player's name.
        // Nor is there a bridge, which the hold turns (line 0x1CE).
        Assert.Equal([$"{0x1CE}", $"{0xBD}"], rig.Said);
        rig.Said.Clear();
        Assert.Equal((true, 2, 77u, false), (trade.Open7C, trade.StateD4, client.TradePartnerObjectId, asked.CanTrade));
        Say(3);
        Assert.Equal((true, false), (trade.ConfirmedDD, trade.OtherConfirmedDE));
        Say(5);
        Say(4);
        Assert.Equal((false, true), (trade.ConfirmedDD, trade.OtherConfirmedDE));
        Say(6);
        Say(7, 5);
        Assert.Equal((false, false, 77u, true), (trade.ConfirmedDD, trade.OtherConfirmedDE, client.TradePartnerObjectId, trade.Open7C));
        Say(1);
        Assert.Equal((false, 0u, true), (trade.Open7C, client.TradePartnerObjectId, asked.CanTrade));
        // While a station is shown it is the window of that view, which is not there yet: no trade.
        var shown = client.ActiveView1350;
        client.ActiveView1350 = client.CockpitView135C = new EnbPacketTestClient.Cockpit();
        Assert.True(client.IsInAvatarPresentation);
        Assert.False(asked.CanTrade);
        Assert.Null(asked.ShownTrade);
        Say(0, 81);
        Assert.Equal((false, 0u), (trade.Open7C, client.TradePartnerObjectId));
        client.CockpitView135C = null;
        client.ActiveView1350 = shown;
        Assert.True(asked.CanTrade);
        Say(0, 78);
        rig.Said.Clear();
        Say(2);
        Assert.Equal((2f, 0u, true), (trade.ClosesD8, client.TradePartnerObjectId, trade.Open7C));
        // Its step comes from the view: two seconds later it is closed.
        for (int i = 0; i < 25; i++)
        {
            rig.Pass(100);
            view.UpdateView();
        }
        Assert.False(trade.Open7C);
        // Another view: a trade that is open is closed with it. One that comes late finds no window.
        Say(0, 79);
        rig.Said.Clear();
        client.SetMode(2);
        client.SetMode(0);
        Assert.False(trade.Open7C);
        End(client);
        Assert.Null(client.MainView1354);
        Say(0, 80);
        Assert.Equal(79u, client.TradePartnerObjectId);
        Assert.Equal([], rig.Said);
    });

    private sealed class Stepping : EnbSClient
    {
        public void Station() => UpdateStation();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheFrameOfTheClientStepsTheBridgeItShows() => With(rig =>
    {
        var client = Start(rig, new Stepping());
        client.SetMode(0);
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.ShipObjectId = 9;
        rig.Said.Clear();
        var bridge = client.Bridge128C!;
        // The person comes as the packet of the looks brings it, by the client's own key.
        client.Avatars.CreateAndCacheAvatar(client.PlayerObjectId, client.PlayerObjectId, EnbClientAvatarData.CreateDefault(2, 0, 0), bridge);
        Assert.Equal("p_i_bridge", bridge.Name0C);
        var camera = client.MainView1354!.GetCamera()!;
        camera.SetTransform(EnbMatrix3D.Identity);
        void Frame()
        {
            rig.Pass(20);
            client.FrameTime += 20;
            bridge.Avatar10!.FE4++; // as if a frame had been drawn (00BFAE58)
            client.Station();
        }
        Frame();
        Assert.Equal(EnbMatrix3D.Identity, camera.Transform);
        // Retail shows the bridge in 00744C10: here the test does it.
        var scene = new EnbSimpleSceneClass();
        bridge.SwitchHeld(scene);
        var places = new HashSet<Vector3>();
        for (int i = 0; i < 50; i++)
        {
            camera.SetTransform(EnbMatrix3D.Identity);
            Frame();
            var head = bridge.Avatar10!.F2BC!.GetBoneTransform("K_HEAD");
            places.Add(new Vector3(head.M14, head.M24, head.M34));
        }
        var eye = bridge.Mesh8!.Model1C!.GetBoneTransform("cam_main");
        Assert.True((new Vector3(eye.M14, eye.M24, eye.M34) - new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34)).Length() < 1e-3f && eye.M34 != 0f);
        Assert.True(places.Count > 5, "the person stands still");
        Assert.Equal([], rig.Said);
        End(client);
        Assert.Equal(1, scene.RefCount);
        scene.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayersWindowsAreThereFromTheStart() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        Meet(client, 9, "Jenna", ""); // with whom the bridge comes, as from the server
        rig.Said.Clear(); // the installed file of the abilities (line 0x72)
        var windows = Assert.IsType<EnbPlayerWindows>(client.Player1284);
        // Made and loaded, closed and in no view: the equipment too.
        Assert.Equal((15, 12, 36), (windows.Equipment98!.GadgetCount, windows.Cargo9C!.GadgetCount, windows.VaultA0!.GadgetCount));
        Assert.NotNull(windows.StarMapA8);
        Assert.Equal((false, null), (windows.Open7C, windows.View48));
        Assert.Same(windows, ((IEnbInterfaceClient)client).PlayerWindows1284);
        client.SetMode(0);
        var view = client.MainView1354!;
        Assert.True(windows.Open7C);
        Assert.Same(view, windows.View48);
        Assert.Same(view, windows.Equipment98.View48);
        Assert.False(windows.Equipment98.Open7C);
        Assert.Equal([], rig.Said);
        // A key of the installed file, by the client's own keys, and the step of the view.
        void Press(string name)
        {
            foreach (ref var mapping in EnbControlKeysManager.Find(client)!.Keys)
            {
                if (System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) != name) continue;
                var key = mapping.First.Key != 0 ? mapping.First : mapping.Second;
                var e = new EnbInputEvent { Key = key.Key, Flags = key.Flags };
                Assert.True(view.Dispatcher04.Dispatch(in e), name + " goes nowhere");
            }
            for (int i = 0; i < 3; i++)
            {
                rig.Pass(20);
                client.FrameTime += 20;
                view.UpdateView();
            }
        }
        string Open() => string.Concat(Enumerable.Range(0, 5).Where(windows.IsOpen));
        Assert.Equal("", Open());
        foreach (var (name, open) in new[] { ("Cargo", "0"), ("Equipment", "01"), ("Nav Map", "4"), ("Galaxy Map", "4") })
        {
            Press(name);
            Assert.Equal((name, open), (name, Open()));
            Press(name);
            Assert.Equal((name, ""), (name, Open()));
        }
        // Another view: they go, and come back closed.
        Press("Cargo");
        client.SetMode(2);
        Assert.Equal(("", null), (Open(), windows.View48));
        client.SetMode(0);
        Assert.Equal(("", view), (Open(), windows.View48));
        Assert.All(rig.Said, line => Assert.Equal($"{0x9B}", line)); // there is no ship here, whose numbers stand beside the equipment
        End(client);
        Assert.Null(client.Player1284);
    });

    // The chat with windows beside it.
    private sealed class PagedChat(EnbSClient client, Func<EnbInterfaceWindow> make) : EnbChatPanel(client)
    {
        internal override EnbInterfaceWindow? MakePage(EnbChatPage page, int what, bool fromChat) => make();
    }

    private sealed class Page(EnbSClient client, List<string> log) : EnbChatPanelBase(client, 0xA0)
    {
        public override void Load() { }
        public override void SetView(EnbUiView? view, bool open)
        {
            log.Add((view is null ? "goes" : "comes") + (((EnbPlayerWindows)client.Player1284!).IsAnyOpen ? " with" : " without"));
            base.SetView(view, open);
        }
    }

    private sealed class Paged(List<string> log) : EnbSClient
    {
        protected override IEnbChatPanel? MakeChatPanel127C() => new PagedChat(this, () => new Page(this, log));
    }

    /// <summary>A window of the options takes the player's windows away (00695F40, at the end of 00565F80), and another view first those and then what is open beside the chat.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOptionsAndAnotherViewTakeThePlayersWindowsAway() => With(rig =>
    {
        List<string> log = [];
        var client = Start(rig, new Paged(log));
        client.IsLoading = false;
        Meet(client, 9, "Jenna", "");
        client.SetMode(0);
        var windows = (EnbPlayerWindows)client.Player1284!;
        var chat = (EnbChatPanel)client.ChatPanel!;
        void OpenHold()
        {
            Assert.True(windows.Open(EnbPlayerWindows.Cargo));
            Run(client, rig, 2);
            Assert.True(windows.IsOpen(EnbPlayerWindows.Cargo));
        }
        OpenHold();
        windows.OnAction(4); // the button of the options
        Run(client, rig, 2);
        Assert.Equal(["comes with"], log);
        Assert.False(windows.IsAnyOpen);
        // The button once more shuts them.
        var options = chat.Page104!;
        Assert.True(options.Open7C);
        windows.OnAction(4);
        Assert.False(options.Open7C);
        Run(client, rig, 1);
        Assert.Null(chat.Page104); // its work is done
        OpenHold();
        chat.SetNextPage(1);
        Run(client, rig, 2);
        log.Clear();
        Assert.True(windows.IsAnyOpen && chat.PageF8 is not null);
        client.SetMode(2);
        Assert.Equal("goes without", log[0]);
        Assert.False(windows.IsAnyOpen);
        Assert.Null(chat.PageF8);
        End(client);
    });

    /// <summary>As the client makes the windows: a weapon on the ship gets its shortcut though its window was never opened, and it fires by its key and by a click on it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWeaponFiresByItsShortcutThoughItsWindowWasNeverOpened() => With(rig =>
    {
        var (mouse, state) = (EnbInputHandlers.Mouse, EnbInputHandlers.State);
        EnbInputHandlers.State = new();
        var client = Start(rig, new Pilot());
        try
        {
            client.IsLoading = false;
            Meet(client, 9, "Jenna", "");
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            client.ShipObjectId = 9;
            EnbHeapString name = default, none = default;
            name.Construct();
            name.AssignManaged("Beam");
            none.Construct();
            client.Items.Insert(new EnbItemDefinition(80, 1, 2, null, 3, -1, 0xE, 2, 5, 1, 7, 0, in name, in none, in none), 80);
            name.Destruct();
            none.Destruct();
            var inventory = EnbItemsTestWorld.InventoryOf(ship);
            for (int i = 0; i < 20; i++)
            {
                EnbItemsTestWorld.Set(&((EnbEquippedItemAuxData*)inventory->Equipped.Begin[i])->Item.ItemTemplateID, i == 3 ? 80 : i < 6 ? -1 : -2);
                EnbItemsTestWorld.Set((EnbAuxDataValue<EnbShipMount>*)inventory->Mounts.Begin[i], new EnbShipMount { Value0 = i < 6 ? 2 : 0 });
            }
            client.SetMode(0);
            Run(client, rig, 5);
            var windows = (EnbPlayerWindows)client.Player1284!;
            var view = client.MainView1354!;
            var place = ((EnbCockpitWindow)view.Interface1D0!).ShortcutsDC!.BarsAC[0].Places10[0];
            Assert.Equal((false, 3), (windows.Equipment98!.Open7C, (place.Target64 as EnbSlotGadget)?.GetSlot()));
            Key(client, rig, "Use Slot 1");
            Assert.Equal(["use 2 3"], client.Sent);
            client.Sent.Clear();
            // Where the place is on the screen, and a click there.
            var at = (from y in Enumerable.Range(0, 200) from x in Enumerable.Range(0, 200) select (X: x / 200f, Y: y / 200f)).First(p => place.HitTest(p.X, p.Y));
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(at.X, at.Y);
            Run(client, rig, 2);
            foreach (ushort flags in new ushort[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = 1, Flags = flags, X = at.X, Y = at.Y };
                EnbInputHandlers.PutEvent(ref e);
                var got = EnbGadget.RunInput(view.Gadgets2C!);
                view.Dispatcher04.Dispatch(ref got);
                Run(client, rig, 1);
            }
            Assert.Equal(["use 2 3"], client.Sent);
            Assert.False(windows.IsAnyOpen);
        }
        finally
        {
            End(client);
            (EnbInputHandlers.Mouse, EnbInputHandlers.State) = (mouse, state);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHotKeysAreOpenInTheViewThatIsShown() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        var keys = Assert.IsType<EnbHotKeyWindow>(client.HotKeys1290);
        Assert.Equal((false, null), (keys.Open7C, keys.View48));
        client.SetMode(0);
        Assert.True(keys.Open7C);
        Assert.Same(client.MainView1354, keys.View48);
        client.SetMode(2);
        Assert.True(keys.Open7C);
        Assert.Same(client.View1358, keys.View48);
        End(client);
        Assert.Null(client.HotKeys1290);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOrderIsRetails() => With(rig =>
    {
        List<string> log = [];
        var client = Start(rig, new Client(log));
        Assert.Equal(["made chat, mouse 2", "load chat, mouse 2", "made lines", "load lines", "made player, galaxy True, bridge False", "load player, galaxy True, bridge False",
            "made hot keys, bridge True, view False", "main view's, map False", "made talk, start True, camera False", "load talk, start True, camera False",
            "talk, start True, camera False main False", "camera, view's True, talk True, music False"], log);
        log.Clear();
        client.SetMode(0);
        Assert.Equal(["player, galaxy True, bridge False main True", "chat, mouse 2 main True", "hot keys, bridge True, view False main True", "lines main True"], log);
        Assert.True(client.HotKeys1290 is { Open7C: true } && ((Window)client.HotKeys1290).View48 == client.MainView1354);
        Assert.Same(client.MainView1354!.Scene24, ((EnbInterfaceMouse)client.Mouse!).Scene08);
        log.Clear();
        client.SetMode(2);
        Assert.Equal(["player, galaxy True, bridge False no view False", "chat, mouse 2 no view False", "hot keys, bridge True, view False other True", "lines other True"], log);
        log.Clear();
        client.ReleaseParts();
        Assert.Equal(["player, galaxy True, bridge False no view False", "chat, mouse 2 no view False", "hot keys, bridge True, view False no view False", "lines no view True",
            "camera gone, music False, main view True", "talk, start True, camera False no view False", "gone talk, start True, camera False", "gone lines",
            "gone player, galaxy True, bridge False", "gone hot keys, bridge True, view False", "gone chat, mouse 2"], log);
        Assert.Equal((null, null, null, null), (client.MainView1354, client.LoadingView, client.View1358, client.Mouse));
        Assert.True(client.Galaxy12A0 == null && client.LocalPlayer.Player == null);
        log.Clear();
        client.ReleaseParts();
        Assert.Empty(log);
        End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOptionsAreAskedAndTheMapsIsWrittenBack() => With(rig =>
    {
        var options = NewOptions();
        options.FindVector("Color_Tell"u8)->Value = new Vector3(0.25f, 0.5f, 0.75f);
        options.FindBoolean("Galaxymap_Show_All"u8)->Value = 1;
        var client = new EnbSClient { Options = options, HidesInterface137C = true, Connection1124 = s_nobody };
        Assert.Equal(Enumerable.Repeat(Vector3.One, 24), client.ChatColours13CC);
        client.MakeParts();
        string[] names = ["Context", "OOC", "Broadcast", "Tell", "Group", "NPC", "Tip", "Local", "Guild", "General_Channel", "OOC_Channel", "Newbie_Channel", "Market_Channel", "Private_Channel",
            "Race_Channel", "Class_Channel", "Echo", "Error_Context", "Error_OOC", "Error_System", "Combat", "Warning", "Attention", "Debug"];
        Assert.Equal(names.Select(name => options.GetVector(System.Text.Encoding.ASCII.GetBytes("Color_" + name))), client.ChatColours13CC);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), client.ChatColours13CC[3]);
        Assert.True(client.Galaxy12A0->ShowsAll98);
        client.Galaxy12A0->ShowsAll98 = false;
        client.ReleaseParts();
        Assert.False(options.GetBoolean("Galaxymap_Show_All"u8));
        End(client);
    });

    /// <summary>What a view shows of its windows, by hand.</summary>
    private sealed class Part(string name, List<string> log) : IEnbMainViewInterface
    {
        public bool Byte7C { get; set; } = true;
        public void Vt58() => log.Add(name + " open");
        public void Vt5C() => log.Add(name + " closed");
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Delete38() => log.Add(name + " gone");
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    private sealed class Shown(List<string> log) : EnbSClient
    {
        protected override void MakeMainViewWindows(EnbMainView view)
        {
            base.MakeMainViewWindows(view);
            // Those of the client go; these have none of what a window holds.
            view.Detach(view.Interface1D0);
            view.Detach(view.Interface1D4);
            IEnbMainViewInterface.Release(ref view.Interface1D0);
            IEnbMainViewInterface.Release(ref view.Interface1D4);
            if (view.Interface1E4 is EnbInterfaceWindow own)
            {
                own.SetView(null, false);
                own.Release();
            }
            (view.Interface1D0, view.Interface1D4, view.Interface1D8, view.Interface1E0, view.Interface1E4)
                = (new Part("cockpit", log), new Part("shortcuts", log), new Part("mounts", log), new Part("group", log), new Part("trade", log));
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWindowsOfTheMainViewAreOpenedOrClosed() => With(rig =>
    {
        foreach (bool hides in new[] { false, true })
        {
            List<string> log = [];
            var client = Start(rig, new Shown(log) { HidesInterface137C = hides });
            Assert.Equal(hides ? ["cockpit closed", "shortcuts closed", "mounts closed", "trade closed"] : ["cockpit open", "shortcuts open", "mounts open"], log);
            log.Clear();
            client.SetMode(0);
            Assert.Equal("trade closed", log[0]);
            log.Clear();
            ((Part)client.MainView1354!.Interface1E4!).Byte7C = false;
            client.ShowView(client.MainView1354);
            Assert.Empty(log);
            // The main view hears what the mode was before, and its cockpit closes.
            client.SetMode(2);
            Assert.Contains("cockpit closed", log);
            log.Clear();
            client.ReleaseParts();
            Assert.Equal(["group gone", "cockpit gone", "shortcuts gone", "mounts gone", "trade gone"], log);
            End(client);
        }
    });

    internal static void Run(EnbSClient client, Rig rig, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            rig.Pass(16);
            client.FrameTime += 16;
            client.ProcessObjects();
            client.ActiveView1350!.UpdateView();
            client.UpdatePicture();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredClientsLeaveNothingAndAFrameMakesNothing() => With(rig =>
    {
        (int, int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread,
            EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        // One client in two has the chat. What is left of a client is retail's: the mesh renderer lets the categories of its models go when it draws the next time (0097AB50), and with them their textures, and the asset manager has a
        // texture nobody uses until a sector is left (FreeAssets 0048F2C0).
        (int, int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 100; i++)
        {
            List<string> log = [];
            var client = i % 2 == 0 ? Start(rig, new EnbSClient()) : Start(rig, new Client(log));
            client.IsLoading = false;
            foreach (int mode in new[] { 2, 0 })     // 5 moves the debris
            {
                client.SetMode(mode);
                Run(client, rig, 4);
                if (i < 2) EnbAllocations.None(200, () => Run(client, rig, 1));
            }
            client.ShowView(client.MainView1354); // with its chat open, and the scene of the person in it
            if (client.ChatPanel is EnbChatPanel chat) Assert.True(chat.Open7C && chat.Person110!.Camera08 is not null);
            Run(client, rig, 2);

            // What the game made is still there.
            client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
            if (i % 3 == 0) End(client);
            else
            {
                client.Destroy();       // nobody called ReleaseParts
                client.Options!.Destroy();
            }
            Assert.Equal((0, 0), (EnbSClientSharedResources.RefCount, EnbMousePictures.Users));
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            rig.Assets.FreeAssets();
            if (i == 1) before = Now();
            if (i > 1) Assert.Equal(before, Now());
        }
    });

    /// <summary>A client that ends with a person in the chat's picture: the interface of its view goes first (00741BB0), so the picture takes nothing out; the list of the pictures (EnbUiLayeredSortList) lets the camera and the scene go.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientEndsWithAPersonInItsPicture() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        Run(client, rig, 1);
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 20));
        client.Avatars.Set(20, new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null));
        var chat = (EnbChatPanel)client.ChatPanel!;
        chat.SetTarget(20, true);
        Run(client, rig, 2);
        var pip = chat.Person110!;
        Assert.NotNull(pip.Person2C);
        var (camera, scene) = (pip.Camera08!, pip.Scene0C!);
        Assert.Equal((2, 2), (camera.RefCount, scene.RefCount));
        End(client);
        Assert.Equal((0, 0), (camera.RefCount, scene.RefCount));
    });

    /// <summary>Nothing of the chat is done by the test: MakeParts makes and loads it, the mode shows it with the main view, the view steps it, the player's own key reaches it, and it ends with the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientMakesItsChat() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Assert.False(chat.Open7C);
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        Assert.Same(client.MainView1354, chat.View48);
        Assert.True(chat.Open7C && chat.Window138!.Open7C && chat.MenusC0[0]!.Open7C);
        for (int i = 0; i < 60; i++) client.AddChatMessage(9, "before"u8, false);
        client.AddChatMessage(9, "a word of a player"u8, false);
        bool Seen()
        {
            foreach (var text in chat.Window138!.PanesA8[0].Lines18.Texts7C)
                if (text.PeekScene() is not null && Rig.TextOf(text).Contains("a word of a player")) return true;
            return false;
        }
        Assert.False(Seen());
        Run(client, rig, 3);
        Assert.True(Seen());
        rig.Said.Clear();
        int keys = 0;
        foreach (ref var mapping in EnbControlKeysManager.Find(client)!.Keys)
        {
            if (!EnbGadget.TextOf(mapping.Definition->Name.CStr()).SequenceEqual("Scroll Chat Up"u8)) continue;
            foreach (var key in new[] { mapping.First, mapping.Second })
            {
                if (key.Key == 0) continue;
                var e = new EnbInputEvent { Key = key.Key, Flags = key.Flags };
                Assert.True(client.MainView1354!.Dispatcher04.Dispatch(in e));
                keys++;
            }
        }
        Assert.Equal((true, keys), (keys > 0, chat.Window138!.PanesA8[0].Lines18.Back4C));
        End(client);
        Assert.Equal((0, null), (chat.Count3C, chat.Window138));
        Assert.Empty(rig.Said);
    });

    /// <summary>A click of the player on a menu of the chat and on a text of it.</summary>
    private static void Choose(EnbChatPanel chat, int menu, string text)
    {
        Assert.True(chat.OnAction(8 + menu));
        var box = chat.MenusC0[menu]!;
        for (int i = 0; box.GetText(i).Length > 1; i++)
        {
            if (System.Text.Encoding.ASCII.GetString(box.GetText(i)[..^1]) != text) continue;
            box.Select(i);
            return;
        }
        Assert.Fail(text);
    }

    private static void Receive(EnbSClient client, short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, client));
        EnbPacket.Delete(packet);
    }

    /// <summary>The player opens the list of those he ignores from the chat's menu, the server's packets come into it from their frames, its button "close" is pressed with the mouse, and one that is open ends with the
    /// client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsIgnoredComesFromTheServerIntoItsWindow() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        rig.Said.Clear();
        Choose(chat, 0, "Ignore List");
        var window = Assert.IsType<EnbIgnoredWindow>(chat.PageF8);
        Assert.True(window.Open7C && window.View48 == client.MainView1354);
        Run(client, rig, 2);
        Receive(client, 0xA4, new EnbPacketTestFrame().Int(1).Shared("").Int(2).Shared("Dax").Shared("Ann").Int(0));
        void Event(int kind, string whom) => Receive(client, 0xA5, new EnbPacketTestFrame().Int(kind, 0).Shared("Megan").Shared("Megan").Shared("").Shared("").Shared(whom).Shared("").Int(0));
        string Shown()
        {
            Run(client, rig, 2);
            return string.Join(" ", window.RowTexts.ToArray().Select(static text => Rig.TextOf(text!).Trim())).Trim();
        }
        Assert.Equal("Ann Dax", Shown());
        Event(0x13, "Cid");
        Assert.Equal("Ann Cid Dax", Shown());
        Event(0x14, "Ann");
        Assert.Equal("Cid Dax", Shown());

        // The mouse on the second name, and on "close".
        void Press(EnbUiButtonGadget button)
        {
            button.Object30!.ValidateTransform();
            var middle = button.Object30.GetBoundingBox().Center;
            var e = new EnbInputEvent { Key = 1 };
            float x = (middle.X + 320f) / 640f, y = (240f - middle.Y) / 480f;
            Assert.Same(button, EnbSymbolChatTests.FirstUnder(client.MainView1354!, x, y));
            Assert.True(button.HandleInput(ref e, x, y, 1));
            Assert.True(client.MainView1354!.Dispatcher04.Dispatch(in e));
            button.HandleInput(ref e, x, y, 4);
        }
        Press(window.RowGadgets[1]!);
        Assert.Equal((1, true), (window.SelectedA8, window.ButtonsCC[2]!.IsEnabled()));
        Press(window.ButtonsCC[0]!);
        Run(client, rig, 1);
        Assert.Equal((null, 0), (chat.PageF8, window.Count3C));
        Choose(chat, 0, "Ignore List");
        window = Assert.IsType<EnbIgnoredWindow>(chat.PageF8);
        Run(client, rig, 2);
        Assert.All(rig.Said, static line => Assert.Equal("404", line)); // the main view has no sector to draw (0x194), each frame
        rig.Said.Clear();
        End(client);
        Assert.Equal((0, 0), (window.Count3C, chat.Count3C));
        Assert.Empty(rig.Said);
    });

    /// <summary>The same for the friends, each with where he is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFriendsComeFromTheServerIntoTheirWindow() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        rig.Said.Clear();
        Choose(chat, 1, "Friends List");
        var window = Assert.IsType<EnbFriendsWindow>(chat.PageF8);
        Assert.True(window.Open7C && window.View48 == client.MainView1354);
        Run(client, rig, 2);
        Receive(client, 0xA4, new EnbPacketTestFrame().Int(0).Shared("").Int(2).Shared("Dax").Shared("Ann").Int(2).Shared("offline").Shared("Jove"));
        void Event(int kind, string whom, string where) => Receive(client, 0xA5, new EnbPacketTestFrame().Int(kind, 0).Shared("Megan").Shared("Megan").Shared("").Shared("").Shared(whom).Shared(where).Int(0));
        string Shown()
        {
            Run(client, rig, 2);
            var (names, places) = (window.Names114.ToArray(), window.Places130.ToArray());
            return string.Join(" ", names.Zip(places, static (name, place) => (Rig.TextOf(name!) + "@" + Rig.TextOf(place!)).Trim(' ', '@'))).Trim();
        }
        Assert.Equal("Ann@Jove Dax@offline", Shown());
        Event(0x15, "Cid", "Aral");
        Assert.Equal("Cid@Aral Ann@Jove Dax@offline", Shown());
        Event(0x16, "Ann", "");
        Assert.Equal("Cid@Aral Dax@offline", Shown());
        // A word to the first: the line of the chat is his.
        Assert.True(window.OnAction(0xD) && window.OnAction(5));
        Assert.Equal("Cid\0"u8, chat.Player);
        Assert.All(rig.Said, static line => Assert.Equal("404", line)); // the main view has no sector to draw (0x194), each frame
        rig.Said.Clear();
        End(client);
        Assert.Equal((0, 0), (window.Count3C, chat.Count3C));
        Assert.Empty(rig.Said);
    });

    /// <summary>The light of the connection stands among the player's windows; a click on it opens its numbers.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientMakesTheLightOfTheConnection() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var light = Assert.IsType<EnbNetworkStatisticsWindow>(Assert.IsType<EnbPlayerWindows>(client.Player1284).ConnectionB8);
        Assert.Same(client.MainView1354, light.View48);
        if (!light.Open7C) light.Open();
        Run(client, rig, 2);
        var e = new EnbInputEvent { Key = (ushort)light.LightA8!.GetNumber() };
        client.MainView1354!.Dispatcher04.Dispatch(in e);
        Assert.True(light.ShowsNumbersBC);
        Assert.Same(client.MainView1354.GetScene(), light.Numbers.GetScene());
        Assert.Equal(["Latency : 120", "Data Vol : 42", "Efficiency : 99"], Enumerable.Range(0, 3).Select(i => Rig.TextOf(light.Line(i))));
        Run(client, rig, 2);
        rig.Said.Clear();
        End(client); // while it is open
        Assert.Equal((0, null), (light.Count3C, light.Model84));
        Assert.Empty(rig.Said);
    });

    /// <summary>The client makes the lines over the picture and shows them with the main view; what the chat says there too stands on the chat, and the client ends while a line is shown.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientMakesTheLinesOverThePicture() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        var lines = Assert.IsType<EnbLineDisplay>(client.Lines1280);
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        Assert.Equal((client.MainView1354, true, false), (lines.View48, lines.Open7C, lines.IsStationAD));
        Assert.Same(lines, ((EnbNext.Engine.Packets.IEnbPacketSClient)client).ServerLines1280);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        EnbInterfaceTextElementRenderObj Font(ReadOnlySpan<byte> name)
        {
            fixed (byte* f = name) return lines.GetFont(f)!;
        }
        string Waiting() => string.Join(" ", lines.Waiting88.Entries.ToArray().Select(l => $"{((EnbLineDisplay.Line*)l)->Text00}|{((EnbLineDisplay.Line*)l)->Font10}|{((EnbLineDisplay.Line*)l)->TimeMs20}|{((EnbLineDisplay.Line*)l)->Priority24}"));

        // A tip and a warning, without their heads; every other kind stands in the chat alone.
        client.AddChatMessage(9, "word"u8, false);
        client.AddChatMessage(6, "tip"u8, false);
        client.AddChatMessage(0x15, "warning"u8, false);
        Assert.Equal("tip|MessageLine|3000|3 warning|MessageLine|3000|3", Waiting());
        Run(client, rig, 3);
        var font = Font("MessageLine\0"u8);
        Assert.Equal((client.MainView1354!.GetScene(), "tip"), (font.PeekScene(), Rig.TextOf(font)));
        font.ValidateTransform();
        float edge = chat.Window138!.Model84!.GetBoneTransform("chat_vp_br").M24;
        Assert.NotEqual(-161f, edge);
        Assert.Equal((0f, edge), (font.Transform.M14, font.Transform.M24));
        // What the shop and the packet 0x24 ask for.
        client.EndLines1280();
        Assert.Equal(("", (IEnbSceneClass?)null), (Waiting(), font.PeekScene()));
        client.AddChatMessage(0x16, "quick"u8, false);
        Assert.Equal(Font("QuickLine\0"u8) is null ? "" : "quick|QuickLine|0|3", Waiting());
        client.EndLines1280();
        client.AddChatMessage(6, "last"u8, false);
        Run(client, rig, 1);
        Assert.NotNull(font.PeekScene());
        rig.Said.Clear();
        End(client);
        Assert.Equal(0, lines.Count3C);
        Assert.Empty(rig.Said);
    });

    /// <summary>The client makes the window of the group with its main view and opens it, who is in the group comes from the player's own tree, the calls and the signs from the frames of the server.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupStandsInTheMainView() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        var window = Assert.IsType<EnbGroupWindow>(client.MainView1354!.Interface1D8);
        Assert.Same(window, client.ServerGroup1D8);
        Assert.Equal((true, client.MainView1354), (window.Open7C, window.View48));
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        Run(client, rig, 3);
        Assert.Equal((true, 0), (window.Open7C, window.Count));
        rig.Said.Clear();
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 20));
        rig.Said.Clear(); // its tree
        EnbGroupWindowTests.SetGroup(client, false, 0, "", ("Dax", 20, -1), ("Ann", 21, -1));
        Run(client, rig, 1);
        EnbGroupWindowTests.EndPacket(client);
        Assert.Equal((2, true, false), (window.Count, window.Member(0).IsThere1C, window.Member(1).IsThere1C));
        Assert.Equal("Dax", Rig.TextOf(EnbAttachedTexts.Instance!.Get("NAME00_TSI03A\0"u8, window.Mesh84.Model1C)));

        // 0xBD: the player looks for a formation, and does no more; one of the group wants help. 0xA5: a sign.
        void Call(int kind, int avatar) => Receive(client, 0xBD, new EnbPacketTestFrame().Int(avatar, kind).Byte(1));
        Call(0xF, 0);
        Assert.Equal((true, true), (client.LooksForGroup13C0, window.CallsEC > 14f));
        Call(0xE, 0);
        Assert.Equal((false, 0f), (client.LooksForGroup13C0, window.CallsEC));
        Call(0x11, 21);
        Assert.True(window.Member(1).Offers20 > 14f && window.Member(0).Offers20 == 0f);
        Receive(client, 0xA5, new EnbPacketTestFrame().Int(3, 0).Shared("Dax").Shared("Dax").Shared("").Shared("group").Shared("<S>1Dax`G_TARGET").Int(0));
        Assert.Equal((true, true), (window.Member(0).AboutTarget1D, window.Member(0).SignObject38 is not null));
        Run(client, rig, 5);
        Assert.All(rig.Said, static line => Assert.Equal("404", line)); // the main view has no sector to draw (0x194), each frame
        rig.Said.Clear();
        End(client);
        Assert.Equal(0, window.Count3C);
        Assert.All(rig.Said, static line => Assert.Equal("635", line)); // its last frames: the other ship has no model (0x27B)
    });

    /// <summary>Who looks for a group (0x53) comes from the frame into the list that the window of the chat has opened.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoLooksForAGroupComesFromTheServer() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        Run(client, rig, 3);
        rig.Said.Clear();
        Choose(chat, 1, "Find / Leave");
        var window = Assert.IsType<EnbGroupFinderWindow>(chat.PageF8);
        var found = window.FoundA8!;
        Assert.Equal((true, false, client.MainView1354, client.MainView1354), (window.Open7C, found.Open7C, window.View48, found.View48));
        Run(client, rig, 2);
        // 0x53: the count, then the four numbers of each in network order.
        void Found() => Receive(client, 0x53, new EnbPacketTestFrame().Int(2).Byte(0, 0, 0, 31, 0, 0, 0, 12, 0, 0, 0, 1, 0, 0, 0, 2).Byte(0, 0, 0, 32, 0, 0, 0, 7, 0, 0, 0, 2, 0, 0, 0, 0));
        Found(); // not open: lost
        Assert.Equal(0, found.Entries);
        Assert.True(window.OnAction(EnbGroupFinderWindow.Find));
        Run(client, rig, 1);
        Found();
        Run(client, rig, 2);
        Assert.Equal((2, "Anonymous Pro/War 7", "Anonymous Jen/Exp 12"), (found.Entries, EnbGroupFinderWindowTests.Row(found, 0), EnbGroupFinderWindowTests.Row(found, 1)));
        Assert.All(rig.Said, static line => Assert.Contains(line, new[] { "404", "635" })); // no sector to draw (0x194) and a ship without a model (0x27B), each frame
        rig.Said.Clear();
        End(client);
        Assert.Equal((0, 0), (window.Count3C, found.Count3C));
        Assert.All(rig.Said, static line => Assert.Equal("635", line)); // its last frames
    });

    /// <summary>The private channel the player is in, and who is in it with him.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMembersOfAChannelComeFromTheServer() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        rig.Said.Clear();
        void Event(int kind, bool own, string who) => Receive(client, 0xA5, new EnbPacketTestFrame().Int(kind, own ? 1 : 0).Shared(who).Shared(who).Shared("").Shared("99").Shared("").Shared("").Int(0));
        chat.SetPrivateChannel("99"u8); // as the window for it does
        chat.AsksToJoin225 = true;
        Event(7, true, "Megan");
        Assert.Equal(("99\0", false), (System.Text.Encoding.ASCII.GetString(chat.PrivateName), chat.AsksToJoin225));
        Choose(chat, 0, "Private Channel");
        Run(client, rig, 2);
        var channel = Assert.IsType<EnbPrivateChannelWindow>(chat.PageF8);
        Assert.True(channel.Open7C && channel.View48 == client.MainView1354);
        Assert.True(channel.OnAction(EnbPrivateChannelWindow.SecondId));
        Run(client, rig, 2);
        var window = Assert.IsType<EnbChannelMembersWindow>(chat.PageF8);
        Assert.Equal(0, channel.Count3C);
        Receive(client, 0xA4, new EnbPacketTestFrame().Int(2).Shared("99").Int(2).Shared("Megan").Shared("Ann").Int(0));
        string Shown()
        {
            Run(client, rig, 2);
            return string.Join(" ", window.RowTexts.ToArray().Select(static text => Rig.TextOf(text!).Trim())).Trim();
        }
        Assert.Equal("Ann Megan", Shown());
        Event(7, false, "Cid");
        Assert.Equal("Ann Cid Megan", Shown());
        Event(8, false, "Ann");
        Assert.Equal("Cid Megan", Shown());
        Assert.All(rig.Said, static line => Assert.Equal("404", line)); // the main view has no sector to draw (0x194), each frame
        rig.Said.Clear();
        End(client);
        Assert.Equal((0, 0), (window.Count3C, chat.Count3C));
        Assert.Empty(rig.Said);
    });

    /// <summary>The guild from the frames of its packets: the members (0xD0, 3), what the player may do (0xD2), the names of the ranks (0xD3) and a text (0xD0, 2).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGuildComesFromTheServer() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        client.ShipObjectId = 9;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        ((EnbShipAuxData*)client.GetShipObject()!.AuxDataTree)->GuildRank.Value = (EnbGuildRank)3;
        Assert.True(client.IsInGuild());
        Run(client, rig, 1); // the equipment window looks at the new ship once, which has no mounts here (0x68, 0x16B)
        rig.Said.Clear();
        Choose(chat, 1, "Guild Info");
        var window = Assert.IsType<EnbGuildWindow>(chat.PageF8);
        Assert.True(window.Open7C && window.View48 == client.MainView1354);
        Receive(client, 0xD0, new EnbPacketTestFrame().Int(3).Shared("Dax \"Member\" (offline)\nCid \"Leader\" Jove\nAnn \"Member\" Mars\n").Shared(""));
        Receive(client, 0xD2, new EnbPacketTestFrame().Net(0x20, 9, 9, 0));
        Receive(client, 0xD3, new EnbPacketTestFrame().Net(2).Shared("Member").Net(1).Shared("Leader").Net(3));
        Run(client, rig, 2);
        string Names() => string.Join(" ", window.Names138.ToArray().Select(static text => Rig.TextOf(text!).Trim())).Trim();
        Assert.Equal("Ann Cid Dax", Names());
        bool Can(int id) => window.Button(id)!.IsEnabled();
        window.OnAction(0xF);
        Assert.Equal((true, true, true, true), (Can(EnbGuildWindow.Message), Can(EnbGuildWindow.Kick), Can(EnbGuildWindow.Promote), Can(EnbGuildWindow.Demote)));
        window.OnAction(0x10);
        Assert.Equal((true, false, false), (Can(EnbGuildWindow.Kick), Can(EnbGuildWindow.Promote), Can(EnbGuildWindow.Demote)));
        Receive(client, 0xD0, new EnbPacketTestFrame().Int(2).Shared("one\ntwo").Shared(""));
        Run(client, rig, 2);
        Assert.Equal((true, 2, "two"), (window.TextsBC!.Open7C, window.TextsBC.Count, Rig.TextOf(window.TextsBC.TextsC4[1]!)));
        Assert.All(rig.Said, static line => Assert.Contains(line, new[] { "404", "635" })); // no sector to draw (0x194) and a ship without a model (0x27B), each frame
        rig.Said.Clear();
        var texts = window.TextsBC;
        End(client);
        Assert.Equal((0, 0, 0), (window.Count3C, texts.Count3C, chat.Count3C));
        Assert.All(rig.Said, static line => Assert.Equal("635", line)); // its last frames
    });

    private static readonly List<string> s_petitions = [];

    private static bool SendPetition(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        if (envelope->Opcode == 0x88) s_petitions.Add(Convert.ToHexString(new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length)));
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    /// <summary>The commands and the calls for help in the client's own chat, stepped by its own view, up to the packet 0x88; and one that is open with a question in front of it ends with the client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APetitionGoesFromTheClientToTheServer() => With(rig =>
    {
        var vt = (EnbPacketCacheConnectionVt*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        var connection = (EnbPacketCacheConnection*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        vt->Base.SendPacket = &SendPetition;
        vt->Base.GetStatistics = &Count;
        connection->Base.Base.Vt = &vt->Base;
        s_petitions.Clear();
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        client.Connection1124 = connection;
        client.ShipObjectId = 0x1234;
        rig.Said.Clear();
        Choose(chat, 3, "Commands");
        var commands = Assert.IsType<EnbCommandsWindow>(chat.PageF8);
        Assert.True(commands.OnAction(EnbCommandsWindow.FirstRow + 2));
        Run(client, rig, 2);
        Assert.Equal(1, commands.RowText(2)!.Field44C);
        Assert.True(commands.OnAction(EnbCommandsWindow.Exit));
        Run(client, rig, 2);
        Assert.Equal((null, 0), ((object?)chat.PageF8, commands.Count3C));

        Choose(chat, 3, "Get Help");
        var help = Assert.IsType<EnbHelpWindow>(chat.PageF8);
        Assert.True(help.Open7C && help.View48 == client.MainView1354);
        Run(client, rig, 2);
        Assert.Same(help.PersonA0, help.PictureA4!.Person2C);
        Assert.True(help.OnAction(EnbHelpWindow.Stuck));
        var petition = Assert.IsType<EnbStuckPetitionWindow>(help.PageA8);
        Run(client, rig, 2);
        void Write()
        {
            var now = (EnbPetitionWindow)(help.PageA8 is EnbHelpPanel inner ? inner.PageA8! : help.PageA8!);
            fixed (byte* subject = "Subject\0"u8) now.SubjectA4!.SetText(subject, false);
            now.SubjectA4.Typed3B = true;
            now.EditorA8!.Activate();
            now.EditorA8.Deactivate();
            EnbHeapString text = default;
            fixed (byte* said = "stuck here\0"u8) text.Construct(said);
            now.EditorA8.SetText(in text);
            text.Destruct();
        }
        Write();
        Run(client, rig, 2);
        Assert.True(petition.OnAction(EnbPetitionWindow.Submit));
        Run(client, rig, 3);
        Assert.Equal((null, 0, 0), ((object?)chat.PageF8, help.Count3C, petition.Count3C)); // each took the next one away
        string sent = Assert.Single(s_petitions);
        Assert.Contains(Convert.ToHexString("Subject"u8), sent);
        Assert.Contains(Convert.ToHexString("stuck here"u8), sent);
        Assert.StartsWith("34120000" + "02000000", sent);

        Choose(chat, 3, "Get Help");
        help = Assert.IsType<EnbHelpWindow>(chat.PageF8);
        Run(client, rig, 1);
        Assert.True(help.OnAction(EnbHelpWindow.Player));
        Run(client, rig, 1);
        var complaint = Assert.IsType<EnbComplaintWindow>(help.PageA8);
        Assert.True(complaint.OnAction(EnbComplaintWindow.Spam));
        var about = Assert.IsType<EnbPlayerPetitionWindow>(complaint.PageA8);
        Run(client, rig, 1);
        about.NamesB4!.LineA0!.Typed3B = true;
        fixed (byte* name = "Dax\0"u8) about.NamesB4.LineA0.SetText(name, false);
        Write();
        Assert.True(about.OnAction(EnbPetitionWindow.Exit));
        Run(client, rig, 3);
        var question = about.QuestionAC!;
        Assert.True(question.Open7C && about.Open7C);
        Assert.All(rig.Said, static line => Assert.Equal("404", line)); // no sector to draw
        rig.Said.Clear();
        client.Connection1124 = s_nobody;
        End(client);
        Assert.Equal((0, 0, 0, 0, 0), (help.Count3C, complaint.Count3C, about.Count3C, about.NamesB4?.Count3C ?? 0, question.Count3C));
        Assert.Equal(0, chat.Count3C);
        Assert.Single(s_petitions);
        Assert.Empty(rig.Said);
    });

    /// <summary>From the frame of the server's packet to the chat that the client made itself, and to the line that stands in its window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APacketOfTheChatServerComesIntoTheChat() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        client.ShowView(client.MainView1354);
        var chat = Assert.IsType<EnbChatPanel>(client.ChatPanel);
        Run(client, rig, 3);
        rig.Said.Clear();
        void Packet(short opcode, EnbPacketTestFrame body)
        {
            var packet = body.Make(opcode);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbPacket.Delete(packet);
        }
        void Event(int kind, string channel, string said, int flag = 0) => Packet(0xA5, new EnbPacketTestFrame().Int(kind, flag).Shared("Megan").Shared("Megan").Shared("Dax").Shared(channel).Shared(said).Shared("").Int(0));
        void Error(int error, int request, string channel) => Packet(0xA6, new EnbPacketTestFrame().Int(error, request).Shared("Megan").Shared(channel).Shared(""));
        bool Seen(string line)
        {
            Run(client, rig, 3);
            foreach (var pane in chat.Window138!.PanesA8)
                foreach (var text in pane.Lines18.Texts7C)
                    if (text.PeekScene() is not null && Rig.TextOf(text).Contains(line)) return true;
            return false;
        }
        Assert.False(Seen("[General] Megan: a word"));
        Event(3, "General`1", "a word");
        Assert.True(Seen("[General] Megan: a word"));
        Packet(0xA4, new EnbPacketTestFrame().Int(1).Shared("").Int(1).Shared("Dax").Int(0));       // no window for it: into the lines, the fourth window of them
        Assert.True(Seen("Ignored:") && Seen("Dax"));

        // Who wrote in private can be answered.
        Assert.False(chat.SelectChannel(9));
        Event(4, "", "for you");
        Assert.True(Seen("Megan (private): for you"));
        Assert.True(chat.SelectChannel(9));
        Assert.Equal("Megan\0"u8, chat.Player);
        chat.SelectChannel(0);

        // The private channel: a new one, no longer its owner, refused.
        Event(9, "miners`2", "");
        Assert.True(chat.PrivateName.SequenceEqual("miners\0"u8) && chat.OwnsChannel224);
        Event(8, "miners`2", "", 1);
        Assert.True(chat.PrivateName.SequenceEqual("\0"u8) && !chat.OwnsChannel224);
        Error(12, 6, "miners");
        Assert.Equal(6, chat.NextPageFC);
        Error(4, 6, "miners");
        Assert.Equal(4, chat.NextPageFC);
        Assert.True(Seen("Could not enter channel miners. (invalid person)"));
        Assert.All(rig.Said, static line => Assert.Equal("404", line));      // the main view has no sector to draw (0x194), each frame
        End(client);
    });

    /// <summary>Round 66: nobody gave the client the file of a sector's lights, and nobody made what a ship shows.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ASectorHasItsLightsAndAShipItsJets() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        client.EnterSector(-1, 1070);
        var orbits = client.MainView1354!.OrbitalManager!;
        Assert.Equal(1.369118f, orbits.GetLightColor(1)[3]);
        var lights = EnbRenderStateListStore.ReadIni(rig.Files, "light_sector1070.ini")!;
        string[] groups = ["KEY", "RKEY", "CAMERA", "RCAMERA", "AMBIENT"];
        for (int g = 0; g < 5; g++)
        {
            Assert.Equal("RGBI".Select(c => EnbRetailIni.GetFloat(lights, "LIGHTS", groups[g] + c, 0f)), orbits.GetLightColor(g).ToArray());
            if (g < 4) Assert.Equal("XYZ".Select(c => EnbRetailIni.GetFloat(lights, "LIGHTS", groups[g] + c, 0f)), orbits.GetLightDirection(g).ToArray());
        }

        // The filter of the textures is the client's from the start (0075A42F).
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Assert.Equal(2, dx8.TextureFilterMode);
        var settings = EnbNextRenderSettings.Current;
        try
        {
            foreach (var (filter, mode) in new[] { (-1, 0), (0, 0), (1, 1), (7, 2) })
            {
                EnbNextRenderSettings.Current = settings with { TextureFilter = filter };
                new EnbSClient().Destroy();
                Assert.Equal(mode, dx8.TextureFilterMode);
            }
        }
        finally { EnbNextRenderSettings.Current = settings; }

        // A ship as a packet makes it: its jets are there, hidden, and its engine does not glow yet.
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int round = 0; round < 3; round++)
        {
            var ship = EnbClientGameObject.Create(client, 0, 77);
            ship.Byte0FC = true;
            var shown = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(EnbBaseAssetRenderObjectFactory.Basset!, 1600, client, 1f, [0f, 0f, 0f])!;
            ship.SetRenderObj(shown, 1600, 1f);
            shown.ReleaseRef();
            Assert.Equal((true, false), (ship.ThrustJetsReady, ship.Byte0FC));
            // Hidden, and held by the ship and by its bone; this hull has none for the two at the back.
            Assert.Equal("True 2 True 2 True 1 True 1 True 2 True 2", string.Join(' ', ((ReadOnlySpan<EnbRenderObjClass?>)ship.ThrustJets).ToArray().Select(jet => $"{jet!.IsHidden()} {jet.RefCount}")));       // the ship's and its bone's
            Assert.True(ship.BoundingSphere.Radius > 1f);
            ship.Destroy();
            Assert.Equal(0, shown.RefCount);
            if (round == 0) before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }

        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        End(client);
    });

    /// <summary>The warp as effect.ini has it: 443 begins after a second and 444 with it, and 23, the tunnel, three and a quarter seconds after that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWarpEndsInItsTunnel() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        // Its own effect.ini, read anew: a test before this one can have left another.
        var (effects, effectFiles) = (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory);
        (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory) = (default, null);
        client.FrameTime = 10000;
        var ship = EnbClientGameObject.Create(client, 0, 77);
        client.AddGameObject(ship);
        var shown = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(EnbBaseAssetRenderObjectFactory.Basset!, 1600, client, 1f, [0f, 0f, 0f])!;
        ship.SetRenderObj(shown, 1600, 1f);
        shown.ReleaseRef();
        var effect = EnbEffectFactory.CreateEffectFromDefinition(443, 5, uint.MaxValue, client.FrameTime, client, 1f, [0f, 0f, 0f], 1f, -1, false)!;
        effect.Slot10()!.SetSourceObjectId(77);
        client.AddEffect(effect);
        List<(string Kind, uint Begins)> seen = [];
        for (; client.FrameTime < 16000; client.FrameTime += 50)
        {
            client.ProcessEffects();
            for (var e = effect; e is not null; e = e.StartChild)
                if ((e.Flags & 3) == 1 && !seen.Any(x => x.Kind == e.GetType().Name)) seen.Add((e.GetType().Name, client.FrameTime - 10000));
        }

        Assert.Equal([("EnbRObjEffect", 1000u), ("EnbPassEffect", 1000u), ("EnbWarpEffect", 4250u)], seen);
        effect.MarkTreeForRemoval();
        client.ProcessEffects();
        client.RemoveGameObject(77)!.Destroy();
        End(client);
        (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory) = (effects, effectFiles);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSplinesOfTheClientLightItsSectors() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        var view = client.MainView1354!;
        view.LoadOrbitalIni(rig.Files, 1060);
        var orbits = view.OrbitalManager!;
        Assert.NotEmpty(orbits.Orbitals);
        // As they were in another reader of the file, which is gone.
        List<byte> values = [];
        foreach (var curve in new[] { orbits.LightColorR, orbits.LightColorG, orbits.LightColorB, orbits.SkyColorR, orbits.SkyColorG, orbits.SkyColorB, orbits.SkyEmissiveCurveR, orbits.SkyEmissiveCurveG,
            orbits.SkyEmissiveCurveB })
            for (float at = 0f; at <= 1f; at += 0.125f)
            {
                curve!.Evaluate(at, out float value);
                values.AddRange(BitConverter.GetBytes(value));
            }
        NextFixed.Is(values.ToArray());
        var sun = orbits.Orbitals.First(static orbital => orbital.EmitsLight);
        Assert.True(sun.LightIntensityR != null && sun.LightIntensityB != null && sun.SkyIntensityR != null && sun.SkyIntensityB != null);
        // The server brings one of them anew: its old curve is deleted.
        var red = orbits.LightColorR!;
        var packet = new byte[2 + 4 + 1 + 1 + 4 + 8];
        packet[0] = 1;
        BitConverter.TryWriteBytes(packet.AsSpan(2), red.Crc);
        packet[6] = (byte)client.Splines->FindSpline(red.Crc)->Type;
        packet[8] = 1;
        BitConverter.TryWriteBytes(packet.AsSpan(12), 0.375f);
        BitConverter.TryWriteBytes(packet.AsSpan(16), 0.5f);
        fixed (byte* data = packet) client.Splines->ApplyPacket(data, packet.Length);
        red.Evaluate(0.5f, out float now);
        Assert.Equal(0.375f, now);
        // Another one that is not level.
        var slope = new byte[packet.Length + 8];
        packet.CopyTo(slope, 0);
        slope[8] = 2;
        BitConverter.TryWriteBytes(slope.AsSpan(12), 0.25f);
        BitConverter.TryWriteBytes(slope.AsSpan(16), 0f);
        BitConverter.TryWriteBytes(slope.AsSpan(20), 0.75f);
        BitConverter.TryWriteBytes(slope.AsSpan(24), 1f);
        fixed (byte* data = slope) client.Splines->ApplyPacket(data, slope.Length);
        red.Evaluate(0f, out float start);
        red.Evaluate(1f, out float end);
        Assert.Equal((0.25f, 0.75f), (start, end));
        foreach (var three in new[] { (orbits.LightColorR, orbits.LightColorG, orbits.LightColorB), (orbits.SkyColorR, orbits.SkyColorG, orbits.SkyColorB) })
            Assert.Equal(3, new[] { three.Item1!.Crc, three.Item2!.Crc, three.Item3!.Crc }.Distinct().Count());
        EnbSplineCurve? r = null, g = null, b = null;
        IEnbOrbitalClient at1148 = client;
        Assert.False(at1148.FindColour("No.Such.Colour", ref r, ref g, ref b));
        Assert.Equal((null, null, null), (r, g, b));
        End(client);
    });

    private sealed class Hearing : EnbSClient
    {
        public void Hear(EnbRenderObjClass? from) => UpdateSound(from);
        public void Talk() => ProcessTalk();
    }

    private sealed class Ears(int kind) : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => kind;
    }

    /// <summary>What is heard in a frame (0074489A..00744A43, 00750A70).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameIsHeardFromItsPlace() => With(rig =>
    {
        var client = Start(rig, new Hearing());
        client.Options!.FindFloat("Sound_SFX"u8)->Value = 10f;
        client.IsLoading = false;
        client.SetMode(0);
        client.EnterSectorSounds(5);
        var sector = client.SectorSounds1330!;
        Assert.Equal(5, sector.Sector);
        Assert.Equal(5, client.Music132C!.Now.WantedSector);
        var ears = new Ears(0) { Transform = EnbMatrix3D.Identity };
        (ears.Transform.M14, ears.Transform.M24, ears.Transform.M34) = (7f, 8f, 500f);
        float loud = EnbWWAudio.Engine->EffectVolume;
        client.Hear(ears);
        Assert.NotEqual(loud, EnbWWAudio.Engine->EffectVolume);
        Assert.Equal(new Vector3(7f, 8f, 500f), EnbSoundLibrary.GetListenerPosition());
        Assert.Equal(-1, sector.Layer);
        Assert.False(client.Music132C.Now.IsLoaded);               // the player has no avatar yet
        client.Avatars.Set(9, new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null));
        BitConverter.TryWriteBytes(client.Avatars.Find(9)!.Avatar!.AvatarData.Bytes.AsSpan(0x10), 2);
        ears.Transform.M34 = 50f;
        client.Hear(ears);
        Assert.Equal(0, sector.Layer);
        Assert.Equal((true, (int)EnbMusicType.Wander), (client.Music132C.Now.IsLoaded, client.Music132C.Now.CurrentType));
        Assert.Equal(2, ((IEnbMusicPlace)client).PlayerRace);
        client.SetMode(1);
        client.Hear(ears);
        Assert.Equal((int)EnbMusicType.Planet, client.Music132C.Now.CurrentType);
        client.Options.FindFloat("Sound_SFX"u8)->Value = 90f;
        loud = EnbWWAudio.Engine->EffectVolume;
        // A camera hears along its view: -z is before it, y above.
        var eye = new Ears(8) { Transform = EnbMatrix3D.Identity };
        client.Hear(eye);
        Assert.True(EnbWWAudio.Engine->EffectVolume > loud);
        EnbMatrix3D ear;
        EnbSoundLibrary.GetListenerTransform(&ear);
        Assert.Equal(EnbSClient.ListenerOf(eye), ear);

        // The loading map.
        loud = EnbWWAudio.Engine->EffectVolume;
        client.Hear(null);
        Assert.True(EnbWWAudio.Engine->EffectVolume > loud);
        Assert.Equal((int)EnbMusicType.Wander, client.Music132C.Now.CurrentType);
        Assert.Null(client.SectorSounds1330);
        client.Hear(null);
        client.Hear(ears);

        client.Talk();
        EnbSpeechChannels.Start();
        EnbSpeechChannels.Current->Queue("hum"u8, 2);
        client.Talk();
        Assert.True(EnbSpeechChannels.Current->Playing(2) != null);
        EnbSpeechChannels.End();
        End(client);
    });

    private sealed class Effect(EnbSClient client, List<string> log) : EnbEffectBase(client, 3, 0, 0xFFFFFFFF, 0)
    {
        public EnbSClient Of = client;
        protected internal override void Destruct()
        {
            log.Add(string.Join(" ", Of.MainView1354 == null, Of.Definitions == null, Of.DecalDefinitions1334 == null, Of.EnvironmentMap == null, Of.DecalManager == null, EnbSClientSharedResources.RefCount,
                Of.Keys1270 == null, Of.LocalPlayer.Player == null, Of.Verbs1294 == null, Of.DebugText == null));
            base.Destruct();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatLivesInTheWorldGoesInItsTurn() => With(rig =>
    {
        List<string> log = [];
        var client = Start(rig, new Client(log));
        client.IsLoading = false;
        client.SetMode(0);
        var view = client.MainView1354!;
        var effect = new Effect(client, log);
        client.AddEffect(effect);
        Assert.Same(view.GetWorldScene(), effect.Scene);
        Assert.Same(view.Camera, effect.Camera);

        // An object is in the world as long as the client has it.
        var ship = EnbClientGameObject.Create(client, 1, 20);
        var shown = rig.Assets.CreateRenderObj("SUN01") ?? Load(rig, "sun01.w3d", "SUN01");
        ship.SetRenderObj(shown, 28, 1f);
        client.AddGameObject(ship);
        Assert.True(shown.Scene == view.GetWorldScene());
        Assert.Same(ship, client.RemoveGameObject(20));
        Assert.Null(shown.Scene);
        client.AddGameObject(ship);
        Run(client, rig, 5);

        var influence = new EnbInfluenceObject(client, -1, new EnbNullRenderObjClass("NONE"), EnbBaseAssetRenderObjectFactory.Basset!, rig.Files, EnbRetailReport.ReportAssertionFailure);
        influence.Tracked = ship;
        client.InfluenceObjects.Register(influence.Node);
        var nebula = influence.NebulaObject!;
        nebula.AddRef();
        Assert.NotEqual(0, EnbWW3D.MeshRenderer!.FvfGroups.Count);
        log.Clear();
        client.LeaveSector();
        Assert.Equal(["event 1", "False False False False False 1 False False False False"], log);
        Assert.Equal((0, 1, 1), (client.GameObjects.Count, shown.RefCount, nebula.RefCount));
        Assert.Equal(0, EnbWW3D.MeshRenderer.FvfGroups.Count);
        nebula.ReleaseRef();
        shown.ReleaseRef();

        var surface = client.EnvironmentMap!.Entries[0].Surface;
        surface.AddRef();
        client.AddEffect(new Effect(client, log));
        log.Clear();
        var (bridge, map, definitions, decals, damage) = (client.Bridge128C!, (EnbLoadingView)client.LoadingView!, client.Definitions!, client.DecalDefinitions1334!, Damage(client.DecalManager!));
        Assert.Contains(damage, static texture => texture != null);
        Assert.NotNull(view.ItemList134);
        client.ReleaseParts();
        Assert.Null(bridge.Mesh8);
        Assert.Null(view.ItemList134);
        Assert.Null(map.Gadgets2C);
        Assert.Empty(definitions.Slots);
        Assert.Equal((0, 0), (decals.TextureCount, decals.SwatchCount));
        Assert.All(damage, Assert.Null);
        Assert.Equal("True True True True True 0 True True False False", log[^1]);
        Assert.Equal(1, surface.RefCount);
        surface.ReleaseRef();
        End(client);
    });

    // The textures of the kinds of damage it holds.
    private static EnbTextureClass?[] Damage(EnbProjectedDecalManager manager)
        => (EnbTextureClass?[])typeof(EnbProjectedDecalManager).GetField("_textures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(manager)!;

    [InstalledRetailFact(windowsOnly: true)]
    public void AClientThatMadeNothingLetsItsMapsAndDamageGo() => With(rig =>
    {
        var client = new EnbSClient { EnvironmentMap = new EnbEnvironmentMap() };
        client.EnvironmentMap.LoadConfig(rig.Files, rig.Assets.Dx8!, "envmaps.ini");
        var surface = client.EnvironmentMap.Entries[0].Surface;
        surface.AddRef();
        client.LoadProjectedDecals(rig.Files, rig.Assets);
        var first = Damage(client.DecalManager!);
        client.LoadProjectedDecals(rig.Files, rig.Assets);
        var second = Damage(client.DecalManager!);
        Assert.All(first, Assert.Null);
        Assert.Contains(second, static texture => texture != null);
        client.LocalPlayer.Initialize(9);
        Assert.True(client.LocalPlayer.Player != null);
        client.Destroy();
        Assert.True(client.LocalPlayer.Player == null);
        Assert.All(second, Assert.Null);
        Assert.Equal(1, surface.RefCount);
        surface.ReleaseRef();
    });

    private static EnbRenderObjClass Load(Rig rig, string file, string name)
    {
        Assert.True(rig.Assets.Load3DAssets(file));
        return rig.Assets.CreateRenderObj(name)!;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheAvatarsAreReadyAndThePlayersSitsOnTheBridge() => With(rig =>
    {
        var client = Start(rig, new EnbSClient());
        var data = EnbClientAvatarData.CreateDefault(0, 0, 0);
        client.Avatars.Set(9, new EnbClientAvatarObject(data, 0, 1, null));
        client.Avatars.Set(10, new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 1, 0), 0, 1, null));
        client.Avatars.Find(9)!.Avatar!.F221 = 0;
        var avatar = client.FindAvatar(9)!;
        Assert.Equal(1, avatar.F221);
        Assert.Null(client.Bridge128C!.Avatar10);
        ((IEnbMainViewClient)client).RebuildAvatarCache();
        Assert.NotSame(avatar, client.FindAvatar(9));
        Assert.NotNull(client.Bridge128C.Avatar10);
        Assert.Equal(2, client.Avatars.Count);
        // One that counts as ready and has no model: 0080FD10 says so for the body and for the head.
        var bare = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 1, 0), 0, 1, null) { F221 = 1 };
        client.Avatars.Set(11, bare);
        rig.Said.Clear();
        client.FindAvatar(11);
        Assert.Equal(["302", "302"], rig.Said);
        bare.F221 = 0;
        End(client);
    });

    [Fact]
    public void AMarkAloneIsNoKey()
    {
        var ini = new EnbIniClass();
        foreach (string text in new[] { "^", "$@^", "" })
        {
            ini.PutString("keys"u8, "a"u8, System.Text.Encoding.ASCII.GetBytes(text + "\0"));
            var key = EnbControlKeysManager.ReadKey(ini, "keys"u8, "a"u8);
            Assert.Equal((0, 0), (key.Key, key.Flags));
        }
    }

    // The animations that wait in the menu's first row: their keys. (The installed client has the model and none of its animations.)
    private static string Waiting(EnbStartMenu menu)
    {
        List<string> all = [];
        for (var node = menu.Mesh84.Entries4C.Vector![0]!.Head.Next; node is EnbBridgeMeshMemberNode { Next: not null } member; node = node.Next) all.Add(member.Item0C!.Key1C.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return string.Join(" ", all);
    }

    /// <summary>Which files are asked for.</summary>
    private sealed class Asked(IEnbFileFactory files) : IEnbFileFactory
    {
        public readonly List<string> Names = [];
        public IEnbFileClass? GetFile(string file)
        {
            Names.Add(file.ToLowerInvariant());
            return files.GetFile(file);
        }
        public void ReturnFile(IEnbFileClass file) => files.ReturnFile(file);
        public string Animations()
        {
            string all = string.Join(" ", Names.Where(static name => name.StartsWith("mu01a.mu01-", StringComparison.Ordinal)).Select(static name => name[11..^4]).Distinct());
            Names.Clear();
            return all;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuOfTheFirstModeOnlyMoves() => With(rig =>
    {
        var files = new Asked(rig.Assets.FileFactory!);
        rig.Assets.FileFactory = files;
        var client = Start(rig, new EnbSClient());
        client.IsLoading = false;
        client.SetMode(2);
        var menu = ((EnbInitializationView)client.View1358!).Menu4C!;
        Assert.Equal((5, false, ""), (menu.Gadgets64.Count, menu.Open7C, Waiting(menu)));
        files.Animations();
        menu.Open();
        Assert.Equal((true, "1", "idl on"), (menu.Open7C, Waiting(menu), files.Animations()));
        Assert.NotNull(menu.Mesh84.Model1C!.Scene);
        Run(client, rig, 3);
        Assert.Equal("", Waiting(menu));
        Assert.False(menu.OnAction(0));
        Assert.False(menu.OnAction(6));
        Assert.Equal("", Waiting(menu));
        Assert.Equal("", files.Animations());
        for (int id = 1; id <= 5; id++)
        {
            Assert.False(menu.OnAction(id));
            Assert.EndsWith("2 1", Waiting(menu));
            Assert.Equal($"o{id} on", files.Animations());
        }

        menu.Close();
        Assert.False(menu.Open7C);
        Assert.Null(menu.Mesh84.Model1C!.Scene);
        // Its part of the model does what it says.
        menu.Open();
        int found = 0;
        foreach (string name in new[] { "OPTION1", "OPTION2", "OPTION3", "OPTION4", "OPTION5" })
        {
            if (menu.Mesh84.FindSubObject("MU01A." + name) is not { } part) continue;
            found++;
            part.ReleaseRef();
        }

        Assert.Equal(5, found);
        int buttons = 0;
        for (var node = menu.Mesh84.Chain20.Head4; node is not null; node = node.Next0) buttons++;
        Assert.Equal(5, buttons);
        // The mouse goes with the picture, and is in the scene of what is shown.
        var mouse = (EnbInterfaceMouse)client.Mouse!;
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.25f, 0.5f);
        Run(client, rig, 1);
        Assert.Equal(new Vector2(0.25f, 0.5f), mouse.Place14);
        Assert.NotNull(mouse.Scene08);
        client.ShowView(null);
        Assert.Null(mouse.Scene08);
        var camera = ((EnbInitializationView)client.View1358!).GetUiCamera()!;
        camera.AddRef();
        End(client);
        Assert.Equal(1, camera.RefCount);
        camera.ReleaseRef();
    });

    /// <summary>A file less: as if the installed client had no such model.</summary>
    private sealed class Without(IEnbFileFactory files, string name) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string file) => file.Contains(name, StringComparison.OrdinalIgnoreCase) ? null : files.GetFile(file);
        public void ReturnFile(IEnbFileClass file) => files.ReturnFile(file);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutItsModelTheMenuIsEmpty() => With(rig =>
    {
        var files = rig.Assets.FileFactory;
        rig.Assets.FileFactory = new Without(files!, "mu01");
        var client = Start(rig, new EnbSClient());
        rig.Assets.FileFactory = files;
        var menu = ((EnbInitializationView)client.View1358!).Menu4C!;
        Assert.Null(menu.Mesh84.Model1C);
        menu.Open();
        menu.Close();
        Assert.Equal((0, false), (menu.Gadgets64.Count, menu.Open7C));
        End(client);
    });
}
