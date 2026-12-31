using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What can be done with a target: the manager of who waits for it (verbmanager.cpp) and the window with its buttons (ui_verb.cpp), on the installed model of the scanner; and
/// the frame of a window's model (ui_mesh.cpp 005B9410).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbVerbWindowTests
{
    private sealed class View : EnbClientView;

    private sealed class Client : IEnbInterfaceClient, IEnbGameObjectClient
    {
        public readonly List<string> Sent = [];
        public EnbVerbManager? Manager;
        public EnbClientGameObject? Ship, Player;
        public bool MayTrade = true, GateCamera;

        public IEnbInterfaceClient? GetSClient() => this;
        public EnbVerbManager? Verbs1294 => Manager;
        public EnbClientGameObject? GetPlayerObject() => Player;
        public EnbClientGameObject? GetObject1130() => Ship;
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
        public void AddChatMessage(int kind, byte* text, bool plain) => Sent.Add($"chat {kind:X} {Encoding.Latin1.GetString(EnbGadget.TextOf(text))}");
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public uint PlayerId112C => 7;
        public void SendPlayerAction(int action, uint target, int value) => Sent.Add($"action {action:X} {target} {value}");
        public void SendMove(int kind) => Sent.Add($"move {kind:X}");
        public void SendVerbRequest(uint target, int kind) => Sent.Add($"verbs {target} {kind}");
        public void QueueCameraEvent(int cameraEvent) => Sent.Add($"camera {cameraEvent}");
        public bool IsCameraOptionOn(int cameraEvent) => cameraEvent == 3 && GateCamera;
        public void SetLandingTarget13B8(uint id) => Sent.Add($"landing {id}");
        public void OpenTell00744E70(bool reply) => Sent.Add($"tell {reply}");
        public bool CanTrade => MayTrade;
        public void LootTarget00581E60() => Sent.Add("loot");

        uint IEnbGameObjectClient.Time10BC => 0;
        float IEnbGameObjectClient.ZMin10D4 => 0f;
        float IEnbGameObjectClient.ZMax10D8 => 0f;
        float IEnbGameObjectClient.XMin10DC => 0f;
        float IEnbGameObjectClient.YMin10E0 => 0f;
        float IEnbGameObjectClient.XMax10E4 => 0f;
        float IEnbGameObjectClient.YMax10E8 => 0f;
        EnbClientGameObject? IEnbGameObjectClient.FindObject(uint id) => null;
        void IEnbGameObjectClient.RemoveGameObjectAndNotify(uint id) { }
        uint IEnbGameObjectClient.Id112C => 7;
        IEnbMainViewSClient? IEnbGameObjectClient.GetSClient() => null;
        EnbEffectBase? IEnbGameObjectClient.FindLiveEffectById(uint id) => null;
    }

    /// <summary>The sound of a warp: it says when it ends.</summary>
    private sealed class Warp(List<string> log, uint id) : IEnbGameObjectEffectSlot
    {
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => true;
        public void Activate(int value) { }
        public void SetEnding(int value) { }
        public void Deactivate() => log.Add("warp ends " + id);
        public void ReleaseRef() { }
    }

    /// <summary>A view with the scanner's model and the window on it.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        public readonly Rig Rig;
        public readonly Client Client = new();
        public readonly View View;
        public readonly EnbBridgeInterfaceMesh Mesh;
        /// <summary>What the scanner is to the window: the model's own window, which steps it.</summary>
        private readonly Window _scanner;
        public EnbVerbManager Manager => Client.Manager!;
        public EnbVerbWindow Window;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Client.Sent.Add("sound " + Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
                return null;
            };
            Client.Manager = new EnbVerbManager(Client);
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            _scanner = new Window(Mesh = new EnbBridgeInterfaceMesh("TSI08A", 5), Client);
            _scanner.SetView(View, true);
            Window = MakeWindow();
        }

        public EnbVerbWindow MakeWindow()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            var window = new EnbVerbWindow(View, in layer, Mesh);
            layer.Release();
            View.Attach(window);
            return window;
        }

        public static void Free(EnbInterfaceWindow window)
        {
            window.SetView(null, false);
            window.Release();
        }

        public EnbClientGameObject Object(uint id) => EnbClientGameObject.Create(Client, 0, id);

        /// <summary>The object goes. (One without a render object is told about in its Lego controller, three times.)</summary>
        public void Drop(EnbClientGameObject obj)
        {
            obj.Destroy();
            Rig.Said.RemoveAll(x => x == "635");
        }

        public void Answer(uint id, params uint[] verbs) => With(verbs, set => Manager.OnVerbs(id, set));
        public void Change(uint id, uint[] added, uint[] gone)
        {
            EnbHeapIntSet a = default, g = default;
            a.Construct();
            g.Construct();
            foreach (uint v in added) a.Insert((int)v);
            foreach (uint v in gone) g.Insert((int)v);
            Manager.OnChange(id, &a, &g);
            a.Destruct();
            g.Destruct();
        }

        private delegate void Use(EnbHeapIntSet* set);
        private static void With(uint[] verbs, Use use)
        {
            EnbHeapIntSet set = default;
            set.Construct();
            foreach (uint v in verbs) set.Insert((int)v);
            use(&set);
            set.Destruct();
        }

        public string[] Took()
        {
            string[] sent = [.. Client.Sent];
            Client.Sent.Clear();
            return sent;
        }

        public void Dispose()
        {
            Free(Window);
            Free(_scanner);
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Manager.Destroy();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
        }
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        rig.Said.Clear();
        body(stage);
    });

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));
    private static uint[] Verbs(EnbVerbWindow window) => [.. window.Buttons.ToArray().Select(b => b.Verb64)];

    [Fact]
    public void TheNameOfAVerbAndWhyNot()
    {
        static string Text(uint verb)
        {
            Span<byte> room = stackalloc byte[EnbVerbs.TextSize];
            var text = EnbVerbs.Format(room, verb);
            Assert.Equal(0, text[^1]);
            return Encoding.Latin1.GetString(text[..^1]);
        }
        Assert.Equal(["NA", "Scan", "Land", "Loot", "Group", "Message", "Trade", "Tractor", "Dock", "Prospect", "Gate", "Register", "Jumpstart", "Follow", "unknown"],
            Enumerable.Range(0, 15).Select(i => Text((uint)i << 16)));
        Assert.Equal(["Land: Too Far", "Group: Player already in a group", "Dock: Unavailable", "Dock", "unknown"],
            new uint[] { 0x20002, 0x40001, 0x8FFFF, 0x80003, 0xFF0002 }.Select(Text));
    }

    [Fact]
    public void AMapKeepsItsOrder()
    {
        EnbHeapIntMap<long> map = default;
        map.Construct();
        var expected = new SortedDictionary<int, long>();
        var random = new Random(5);
        for (int i = 0; i < 600; i++)
        {
            int key = random.Next(-200, 200);
            var node = map.Insert(key, i);
            expected.TryAdd(key, i);
            Assert.Equal((key, expected[key]), (node->Key, node->Value));
        }
        Assert.Equal(expected.Count, map.Count);
        var at = map.First;
        foreach (var (key, value) in expected)
        {
            Assert.Equal((key, value), (at->Key, at->Value));
            Assert.True(map.Find(key) == at);
            at = EnbHeapIntMap<long>.Next(at);
        }
        Assert.True(at == map.Head && map.Find(1000) == map.Head && map.Find(-1000) == map.Head);
        for (int key = -201; key < 201; key++) Assert.Equal(expected.ContainsKey(key), map.Find(key) != map.Head);
        // Red-black: no path is twice as long as another.
        static (int Least, int Most) Depth(EnbHeapIntMapNode<long>* node)
        {
            if (node->Left == null) return (0, 0);
            var (a, b) = (Depth(node->Left), Depth(node->Right));
            return (1 + Math.Min(a.Least, b.Least), 1 + Math.Max(a.Most, b.Most));
        }
        var (least, most) = Depth(map.Head->Parent);
        Assert.True(most <= 2 * least, $"{least} {most}");
        map.Destruct();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_target_gets_its_buttons() => On(s =>
    {
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        Assert.Equal(["verbs 40 1"], s.Took());
        Assert.Equal((true, 0, 1), (s.Window.Open7C, s.Window.Buttons.Length, s.Manager.ListenersOf(40)));
        s.Window.SetTarget(ship); // the same: nothing
        Assert.Empty(s.Took());

        int parts = s.Mesh.Model1C!.GetNumSubObjects();
        s.Answer(40, 0xD0000, 0x20002, 0x30000);
        // The event of a button is its kind alone, also when something stands in its way.
        var press = new EnbInputEvent { Key = (ushort)s.Window.Buttons[0].GetNumber() };
        s.Took();
        s.View.Dispatcher04.Dispatch(in press);
        Assert.Equal(["chat 13 Land: Too Far"], s.Took());
        Assert.Empty(s.Rig.Said);
        // In the order of the numbers; the answer takes it out of the list.
        Assert.Equal([0x20002u, 0x30000u, 0xD0000u], Verbs(s.Window));
        Assert.Equal((true, 0, 3), (s.Window.Open7C, s.Manager.ListenersOf(40), s.Window.Gadgets64.Count));
        Assert.Equal(parts + 3, s.Mesh.Model1C.GetNumSubObjects());
        var (land, loot, follow) = (s.Window.Buttons[0], s.Window.Buttons[1], s.Window.Buttons[2]);
        Assert.Equal(["vb_land", "vb_loot", "vb_follow"], new[] { land, loot, follow }.Select(b => b.Object30!.GetName()!.ToLowerInvariant()));
        for (int i = 0; i < 3; i++) Assert.Equal(s.Mesh.Model1C.GetBoneIndex("button0" + i), s.Mesh.Model1C.GetSubObjectBoneIndex(s.Window.Buttons[i].Object30!));
        Assert.Equal((false, true, true), (land.IsEnabled(), loot.IsEnabled(), follow.IsEnabled()));
        Assert.Equal((false, true, false), (land.Flash20.Present, loot.Flash20.Present, follow.Flash20.Present));
        Assert.Equal(("UI_VERB_Land: Too Far_0", "UI_VERB_Loot_0"), (TextOf(land.Name24), TextOf(loot.Name24)));
        Assert.Contains("Land: Too Far", TextOf(land.Tooltip14));
        Assert.Equal((0u, 2, 0x55u), (land.Flags2C & 0x40, land.Object30!.RefCount, land.EventMask10)); // the button and the model have it
        Assert.Empty(s.Rig.Said);

        // Each button's model has materials of its own, so that one that is off dims no other.
        s.Window.SetTarget(null);
        int blocks = EnbMaterialBlocks.LiveOfThread;
        var plain = EnbW3DAssetManager.Instance!.CreateRenderObj("vb_land")!;
        int shared = EnbMaterialBlocks.LiveOfThread - blocks;
        plain.ReleaseRef();
        s.Window.SetTarget(ship);
        s.Answer(40, 0x20002);
        Assert.True(EnbMaterialBlocks.LiveOfThread - blocks > shared, $"{EnbMaterialBlocks.LiveOfThread - blocks} {shared}");
        s.Took();

        // Another one: they go.
        var other = s.Object(41);
        s.Window.SetTarget(other);
        Assert.Equal(["verbs 40 2", "verbs 41 1"], s.Took());
        Assert.Equal((0, 0, parts, true, 1), (s.Window.Buttons.Length, s.Window.Gadgets64.Count, s.Mesh.Model1C.GetNumSubObjects(), s.Window.Open7C, s.Manager.ListenersOf(41)));

        // The target goes: so does the list's entry, and the window closes.
        s.Drop(other);
        Assert.Equal(["verbs 41 2"], s.Took());
        Assert.Equal((null, false, 0), (s.Window.Target88, s.Window.Open7C, s.Manager.ListenersOf(41)));
        s.Drop(ship);
        Assert.Empty(s.Took());
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void The_packets_of_the_server_bring_them() => On(s =>
    {
        using var client = new EnbPacketTestClient { Verbs1294 = s.Manager };
        void Run(short opcode, EnbPacketTestFrame body)
        {
            var packet = body.Make(opcode);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            Retail.EnbPacket.Delete(packet);
        }
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        Run(0x5C, new EnbPacketTestFrame().Net(40, 0, 2).Int(0x20000, 0x30000));
        Assert.Equal([0x20000u, 0x30000u], Verbs(s.Window));
        Run(0x5C, new EnbPacketTestFrame().Net(40, 1).Int(0x20000).Net(1).Int(0x80000));       // those that go come first
        Assert.Equal([0x2FFFFu, 0x30000u, 0x80000u], Verbs(s.Window));
        Run(0x5B, new EnbPacketTestFrame().Net(41, 1).Int(0x10000));                            // another one's
        Assert.Equal(1, s.Manager.ListenersOf(40));
        Run(0x5B, new EnbPacketTestFrame().Net(40, 1).Int(0xD0000));
        Assert.Contains(0xD0000u, Verbs(s.Window));
        Assert.Equal(0, s.Manager.ListenersOf(40));
        Assert.Empty(s.Rig.Said);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void The_packet_of_the_server_lets_a_button_flash() => On(s =>
    {
        IEnbClientViewBase view = s.View;
        using var client = new EnbPacketTestClient { Gadgets1278 = view.Object2C as EnbGadgetListManager };
        client.TheCockpit.Base = view;
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        s.Change(40, [0x20000, 0x30000], []);
        var loot = s.Window.Buttons[1];
        string name = Encoding.ASCII.GetString(EnbGadget.TextOf(loot.Name24));
        void Run(int what)
        {
            var packet = new EnbPacketTestFrame().Short((short)name.Length).Int(what).Chars(name).Make(0x67);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            Retail.EnbPacket.Delete(packet);
        }
        Run(0x20);                              // no view is shown: it flashes on
        Assert.True(loot.Flash20.Present);
        client.ShowsCockpit = true;
        Run(0x20);
        Assert.False(loot.Flash20.Present);
        client.ShowsCockpit = false;
        Run(0x10);
        Assert.False(loot.Flash20.Present);
        client.ShowsCockpit = true;
        Run(0x10);
        Assert.Equal((true, true), (loot.Flash20.Present, loot.Flash20.Indicator8 != null));
        Run(0x30);                              // on, then off
        Assert.False(loot.Flash20.Present);
        Assert.Empty(s.Rig.Said);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_change_reaches_who_still_waits() => On(s =>
    {
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        s.Change(40, [0x20000, 0x30000], []);
        Assert.Equal([0x20000u, 0x30000u], Verbs(s.Window));
        var loot = s.Window.Buttons[1];
        Assert.Equal((true, 1), (loot.Flash20.Present, s.Manager.ListenersOf(40)));
        // Gone: off, "Unavailable" when the server gives no reason; there again: on, but it does not flash a second time.
        s.Change(40, [0x80000], [0x20000, 0x30002]);
        Assert.Equal([0x2FFFFu, 0x30002u, 0x80000u], Verbs(s.Window));
        Assert.Equal((false, false, true), (loot.IsEnabled(), loot.Flash20.Present, s.Window.Open7C));
        Assert.Contains("Loot: Too Far", TextOf(loot.Tooltip14));
        s.Change(40, [0x30000], []);
        Assert.Equal((true, false, 3), (loot.IsEnabled(), loot.Flash20.Present, s.Window.Buttons.Length));
        Assert.Empty(s.Rig.Said);
        // One it does not have goes: told.
        s.Change(40, [], [0x60000]);
        Assert.Equal(["428"], s.Rig.Said);
        // Of an object nobody waits for, or an unknown one: nothing.
        s.Change(41, [0x10000], []);
        s.Answer(99, 0x10000);
        Assert.Equal(3, s.Window.Buttons.Length);
        // The answer after it: from then on it hears of no change.
        s.Answer(40, 0xD0000);
        s.Change(40, [0xA0000], []);
        Assert.Equal((4, 0), (s.Window.Buttons.Length, s.Manager.ListenersOf(40)));
        s.Window.SetTarget(null);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void At_most_five_and_unknown_ones_too() => On(s =>
    {
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        s.Answer(40, 0x10000, 0x20000, 0x40000, 0x50000, 0x60000, 0x70000, 0x80000);
        Assert.Equal([0x10000u, 0x20000u, 0x40000u, 0x50000u, 0x60000u], Verbs(s.Window));
        Assert.Equal(["428", "428"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Window.SetTarget(null);
        s.Window.SetTarget(ship);
        // A kind nobody knows, a number below 0 and none at all: the picture for all others; used, it is told.
        s.Answer(40, 0x5550000, 0x80000000, 0);
        Assert.Equal([0x80000000u, 0u, 0x5550000u], Verbs(s.Window));
        Assert.All(s.Window.Buttons.ToArray(), b => Assert.StartsWith("vb_def", b.Object30!.GetName()!.ToLowerInvariant()));
        Assert.Empty(s.Rig.Said);
        s.Took();
        Assert.False(s.Window.OnAction(0x5550000));
        Assert.False(s.Window.OnAction(0x20000));
        Assert.Equal(["250", "150"], s.Rig.Said);
        Assert.Empty(s.Took());
        s.Rig.Said.Clear();
        s.Drop(ship);
        // An answer while it is closed is asserted (it cannot come: nobody waits then).
        EnbHeapIntSet set = default;
        set.Construct();
        s.Window.OnVerbs(&set);
        set.Destruct();
        Assert.Equal(["310"], s.Rig.Said);
        Assert.False(s.Window.Open7C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_a_button_asks_for() => On(s =>
    {
        const string sound = "sound SR_scifielectronic40.wav";
        var target = s.Object(40);
        s.Client.Player = s.Object(7);
        s.Client.Ship = s.Object(8); // two objects of the player: the id of the one goes out, the warp of the other ends
        s.Client.Player.EffectSlots[0] = new Warp(s.Client.Sent, 7);
        s.Client.Ship.EffectSlots[0] = new Warp(s.Client.Sent, 8);
        string[] Use(uint verb, EnbClientGameObject? of = null)
        {
            s.Window.SetTarget(null);
            s.Window.SetTarget(of ?? target);
            s.Answer((of ?? target).ObjectId, verb);
            var button = s.Window.Buttons[0];
            button.StartFlash(false, null);
            s.Took();
            Assert.True(s.Window.OnAction((int)(verb & EnbVerbs.KindMask)));
            Assert.False(button.Flash20.Present);
            return s.Took();
        }
        Assert.Equal(["action 1E 7 0", sound], Use(0x10000));
        Assert.Equal(["loot", sound], Use(0x30000));
        Assert.Equal(["action A 40 0", sound], Use(0x40000));
        Assert.Equal(["tell False", "sound message_1.wav"], Use(0x50000));
        Assert.Equal(["action 14 40 0", sound], Use(0x60000));
        Assert.Equal(["chat 11 Cannot trade with yourself.", sound], Use(0x60000, s.Client.Player));
        s.Client.MayTrade = false;
        Assert.Empty(Use(0x60000));
        Assert.Equal(["action 1 7 0", sound], Use(0x70000));
        Assert.Equal(["action 1C 40 0", "warp ends 8"], Use(0x80000));
        Assert.Equal(["action 11 40 0", sound], Use(0x90000));
        Assert.Equal(["action 12 40 1", sound, "warp ends 8"], Use(0xA0000));
        s.Client.GateCamera = true;
        Assert.Equal(["action 12 40 0", sound, "warp ends 8"], Use(0xA0000));
        Assert.Equal(["action 19 40 0", sound], Use(0xB0000));
        Assert.Equal(["action 1A 40 0", sound], Use(0xC0000));
        Assert.Equal(["move C", sound], Use(0xD0000));
        Assert.Equal(["chat 11 Cannot autofollow self."], Use(0xD0000, s.Client.Player));
        Assert.False(s.Client.Ship.HidesWarp);
        Assert.Equal(["action 1D 40 0", "camera 8", "landing 40", "sound Landing_Init", "warp ends 8"], Use(0x20000));
        Assert.Equal((true, false), (s.Client.Ship.HidesWarp, s.Client.Player.HidesWarp));
        // One that cannot be done says why; a key can still ask for it.
        s.Window.SetTarget(null);
        s.Window.SetTarget(target);
        s.Answer(40, 0x20002);
        s.Took();
        Assert.False(s.Window.OnAction(0x20000));
        Assert.Equal(["chat 13 Land: Too Far"], s.Took());
        Assert.Empty(s.Rig.Said);
        s.Window.SetTarget(null);
        s.Drop(target);
        s.Drop(s.Client.Ship);
        s.Drop(s.Client.Player);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void No_window_is_left_in_a_list() => On(s =>
    {
        // Ten targets before the first answer: only the last one's is waited for, and late answers do nothing.
        var ships = Enumerable.Range(0, 10).Select(i => s.Object((uint)(100 + i))).ToArray();
        foreach (var ship in ships) s.Window.SetTarget(ship);
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 0, 1], ships.Select(x => s.Manager.ListenersOf(x.ObjectId)));
        for (uint i = 0; i < 9; i++) s.Answer(100 + i, 0x10000);
        Assert.Equal(0, s.Window.Buttons.Length);
        s.Answer(109, 0x10000);
        Assert.Equal(1, s.Window.Buttons.Length);

        // Two windows; the one is freed while its answer is still on its way.
        var second = s.MakeWindow();
        s.Window.SetTarget(null);
        second.SetTarget(ships[3]);
        s.Window.SetTarget(ships[3]);
        Assert.Equal(2, s.Manager.ListenersOf(103));
        Stage.Free(second);
        Assert.Equal(1, s.Manager.ListenersOf(103));
        s.Answer(103, 0x10000);
        Assert.Equal((0, 1), (second.Buttons.Length, s.Window.Buttons.Length));
        // Who came first is answered first: its button is the older one.
        s.Window.SetTarget(null);
        second = s.MakeWindow();
        second.SetTarget(ships[3]);
        s.Window.SetTarget(ships[3]);
        EnbGadget.NextNumber = 0x9000; // from here on they grow
        s.Answer(103, 0x10000);
        Assert.True(second.Buttons[0].Number04 < s.Window.Buttons[0].Number04);
        Stage.Free(second);
        // Without a target: closed, and nobody is asked.
        s.Took();
        s.Window.SetTarget(null);
        Assert.Equal(["verbs 103 2"], s.Took());
        s.Window.SetTarget(null);
        Assert.False(s.Window.Open7C || s.Window.OnAction(0x10000));
        Assert.Equal(["150"], s.Rig.Said);
        Assert.Empty(s.Took());
        s.Rig.Said.Clear();
        // Freed with a target whose answer came.
        second = s.MakeWindow();
        second.SetTarget(ships[4]);
        s.Answer(104, 0x10000, 0x20000);
        Stage.Free(second);
        Assert.Null(ships[4].FirstListener);
        // In a list twice: told, and once is enough.
        s.Rig.Said.Clear();
        s.Window.SetTarget(ships[5]);
        s.Manager.Attach(105, s.Window);
        Assert.Equal((1, "143"), (s.Manager.ListenersOf(105), Assert.Single(s.Rig.Said)));
        s.Window.SetTarget(null);
        foreach (var ship in ships) s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_targets_and_windows_leave_nothing_behind() => On(s =>
    {
        var ship = s.Object(40);
        var scene = (EnbClientUiView)s.View.GetScene()!;
        (int, int, int, uint, int, int, int, int, int) before = default;
        for (int i = 0; i < 102; i++)
        {
            var window = s.MakeWindow();
            window.SetTarget(ship);
            if (i % 3 != 0) s.Answer(40, 0x10000, 0x20000, 0x30000);
            s.View.UpdateView();
            s.Rig.Pass(20);
            if (i % 2 == 0) window.SetTarget(null);
            Stage.Free(window);
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, s.View.Dispatcher04.Count, s.View.Gadgets2C!.GroupCount,
                s.Mesh.Model1C!.GetNumSubObjects(), scene.RefCount, EnbManagedHandles.Live);
            if (i == 4) before = now;
            else if (i > 4) Assert.Equal(before, now);
            Assert.Equal(0, s.Manager.ListenersOf(40));
        }
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_buttons_come_in_with_the_model() => On(s =>
    {
        var ship = s.Object(40);
        s.Window.SetTarget(ship);
        s.Answer(40, 0x10000, 0xD0000);
        // The target goes before they have started: they never do.
        s.Window.SetTarget(null);
        Assert.True(s.Mesh.IsIdle(0) && s.Mesh.IsIdle(1));
        s.Window.SetTarget(ship);
        s.Answer(40, 0x10000, 0xD0000);
        Assert.False(s.Mesh.IsIdle(0) || s.Mesh.IsIdle(1));
        Assert.True(s.Mesh.IsIdle(2));
        var model = s.Mesh.Model1C!;
        int bone = model.GetBoneIndex("button00");
        EnbMatrix3D Where() => model.GetBoneTransform(bone);
        var rest = Where();
        s.Rig.Pass(10);
        s.Mesh.Step();
        var start = Where();
        Assert.Equal((2, false), (s.Mesh.HAnimCombo2C!.Count, s.Mesh.IsAnimationOver(0, false)));
        Assert.NotSame(s.Mesh.HAnimCombo2C.GetAnim(0), s.Mesh.HAnimCombo2C.GetAnim(1)); // each place has its own way in
        for (int i = 0; i < 200; i++)
        {
            s.Rig.Pass(50);
            s.Mesh.Step();
        }
        // The pose is the model's.
        Assert.NotEqual(start, Where());
        // Over, but they still pose the model: they stay until the target goes.
        Assert.Equal((2, true, true, false), (s.Mesh.HAnimCombo2C.Count, s.Mesh.IsAnimationOver(0, false), s.Mesh.IsAnimationOver(1, false), s.Mesh.IsAnimationOver(0, true)));
        Assert.Equal((0, false), (s.Mesh.Flags5C.Vector![0], s.Mesh.IsIdle(3) && s.Mesh.List30.Head.Next is null));
        // A frame makes nothing.
        EnbAllocations.None(300, () =>
        {
            s.Rig.Pass(7);
            s.View.UpdateView();
        });
        s.Window.SetTarget(null);
        Assert.False(s.Mesh.List30.Head.Next is { Next: not null });
        s.Mesh.Step();
        Assert.Equal(0, s.Mesh.HAnimCombo2C.Count);
        Assert.Equal(rest, Where()); // and has none again
        // Also when they go on their way.
        s.Window.SetTarget(ship);
        s.Answer(40, 0x10000, 0xD0000);
        s.Rig.Pass(10);
        s.Mesh.Step();
        Assert.NotEqual(rest, Where());
        s.Window.SetTarget(null);
        s.Mesh.Step();
        Assert.Equal(rest, Where());
        s.Drop(ship);
        Assert.Empty(s.Rig.Said);
    });

    private sealed class Item(EnbBridgeInterfaceMesh mesh, List<string> log, string name, bool stays, int steps) : EnbBridgeMeshItem(mesh)
    {
        private int _left = steps;
        /// <summary>What it does at its end; an animation frees its row.</summary>
        public Action? Over;
        public override bool Run()
        {
            log.Add("run " + name);
            return stays;
        }
        public override bool Slot08(float dt)
        {
            log.Add($"step {name} {dt}");
            return --_left > 0;
        }
        public override void Slot0C()
        {
            log.Add("over " + name);
            Over?.Invoke();
        }
        protected override void Destruct()
        {
            log.Add("free " + name);
            base.Destruct();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_rows_of_a_model_work_one_after_the_other() => On(s =>
    {
        var log = new List<string>();
        void Queue(int row, string name, bool stays, int steps)
        {
            var item = new Item(s.Mesh, log, name, stays, steps) { Entry18 = row, Over = name[0] == '!' ? () => s.Mesh.Flags5C.Vector![row] = 0 : null };
            EnbIniListNode.LinkAfter(s.Mesh.Entries4C.Vector![row]!.Tail.Prev!, item.Node04);
        }
        string[] Step(uint ms)
        {
            log.Clear();
            s.Rig.Pass(ms);
            s.Mesh.Step();
            return [.. log];
        }
        Queue(0, "a", false, 0);
        Queue(0, "b", true, 2);
        Queue(0, "c", true, 1);
        Queue(0, "d", true, 1);
        Queue(2, "x", true, 100);
        Assert.Equal((false, true, false), (s.Mesh.IsIdle(0), s.Mesh.IsIdle(1), s.Mesh.IsIdle(2)));
        // The one started last steps first.
        Assert.Equal(["run a", "free a", "run b", "run x", "step x 0.25", "step b 0.25"], Step(250));
        // An item that is over makes room at the next frame only, for the row's flag is its own (005DD3C0 takes it off).
        Assert.Equal(["step x 0.007", "step b 0.007", "over b", "free b"], Step(7));
        Assert.False(s.Mesh.IsIdle(0));
        s.Mesh.Flags5C.Vector![0] = 0;
        Assert.Equal(["run c", "step c 0.001", "over c", "free c", "step x 0.001"], Step(1));
        // One that gives its row free itself: the next one makes its step in the same frame.
        Queue(1, "!e", true, 1);
        Queue(1, "f", true, 100);
        Assert.Equal(["run !e", "step !e 0.001", "over !e", "free !e", "run f", "step f 0.001", "step x 0.001"], Step(1));
        // At work, though its row's flag is off.
        s.Mesh.Flags5C.Vector[1] = 0;
        Assert.False(s.Mesh.IsIdle(1));
        s.Mesh.DeleteItems(1);
        s.Mesh.Flags5C.Vector[0] = 0;
        log.Clear();
        s.Mesh.ClearOwnItems();
        Assert.Equal(["over f", "free f", "over x", "free x"], log);
        Assert.Equal((0, true, false), (s.Mesh.Flags5C.Vector[2], s.Mesh.IsIdle(2), s.Mesh.IsIdle(0)));
        s.Mesh.DeleteItems(-1);
        Assert.True(s.Mesh.IsIdle(0));
    });

    private sealed class Window(EnbBridgeInterfaceMesh mesh, IEnbInterfaceClient client) : EnbMeshWindow(mesh, client, 0xAC);

    [InstalledRetailFact(windowsOnly: true)]
    public void A_window_that_is_a_model() => On(s =>
    {
        var scene = (EnbClientUiView)s.View.GetScene()!;
        (int, int, uint, int) before = default;
        for (int i = 0; i < 101; i++)
        {
            var mesh = new EnbBridgeInterfaceMesh("TSI08A", 2);
            var model = mesh.GetModel()!;
            var window = new Window(mesh, s.Client);
            Assert.Equal((null, null), (window.Layer88.Scene1C, window.Layer88.Camera20));
            var part = new EnbVerbButton(0x10000, null, in window.Layer88);
            window.Gadgets64.Add(part, 1, s.View);
            window.SetView(s.View, true);
            Assert.Equal((s.View.GetScene(), s.View.GetUiCamera(), s.View.GetScene(), true), (window.Layer88.Scene1C, window.Layer88.Camera20, model.PeekScene(), window.Open7C));
            window.AddMeshGadget(part);
            mesh.ShowChainObjects((int)part.GetNumber(), 0);
            Assert.True(part.IsEnabled());
            mesh.ShowChainObjects((int)part.GetNumber(), 1);
            Assert.False(part.IsEnabled());
            mesh.QueueAnimation(0, 0, "TSI08A.TSI08A-0", 0, 0, 0, 0, -1);
            s.View.UpdateView();
            Assert.Equal(1, mesh.HAnimCombo2C!.Count);
            if (i % 2 == 0) window.Close();
            Assert.Equal(i % 2 == 0, model.PeekScene() is null);
            window.SetView(null, false);
            Assert.Null(model.PeekScene());
            window.Release();
            Assert.Equal(1, model.RefCount);
            model.ReleaseRef();
            var now = (EnbMaterialBlocks.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, scene.RefCount);
            if (i == 1) before = now;
            else if (i > 1) Assert.Equal(before, now);
        }
        Assert.Empty(s.Rig.Said);
    });
}
