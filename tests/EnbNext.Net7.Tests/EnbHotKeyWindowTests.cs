using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The keys of the flight that no other window has (ui_hot_keys.cpp), with the installed control_keys.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbHotKeyWindowTests
{
    /// <summary>The sections of control_keys.ini by the number of the key.</summary>
    private static readonly string[] Names =
    [
        "Autofollow", "Fire All Weapons", "Next Context Target", "Prev Context Target", "Next Target", "Prev Target", "Target Group 1", "Target Group 2", "Target Group 3", "Target Group 4",
        "Target Group 5", "Target Near Player", "Target Near Attacker", "Target Near Enemy", "Target Near Friendly", "Target Near Navigation", "Target Near Object", "Target Self",
    ];

    /// <summary>What each of them asks for, with the objects below.</summary>
    private static readonly string[] Wanted =
    [
        "move 12", "action 9 9 0", "target 11", "target 9", "target 30", "target 21", "target 10", "target 11", "target 20", "target 21", "target 22", "target 11", "target 21", "target 20",
        "target 23", "target 31", "target 30", "target 9",
    ];

    private static readonly List<string> s_sent = [];
    private static int s_count;
    private static bool s_countOnly;

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        s_count++;
        if (!s_countOnly)
        {
            var body = new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length);
            Assert.Equal((0x17, 9u), (envelope->Opcode, BinaryPrimitives.ReadUInt32LittleEndian(body)));
            s_sent.Add("target " + BinaryPrimitives.ReadUInt32LittleEndian(body[4..]));
        }
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    private sealed class View : EnbClientView;

    private sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public bool IsSClient = true;
        IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => IsSClient ? this : null;
        void IEnbInterfaceClient.SendMove(int kind) => s_sent.Add("move " + kind);
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => s_sent.Add($"action {action} {target} {value}");
    }

    private sealed class Cockpit : IEnbSClientCockpit
    {
        public EnbClientGameObject? ShownTarget { get; set; }
        public void ResetForStart() { }
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    private sealed class Placed(EnbClientBase client, byte type, uint id, float at) : EnbClientGameObject(client, type, id)
    {
        public override Vector3 GetPosition() => new(at, 0f, 0f);
        public override float GetDistanceRadius() => 0f;
    }

    private sealed class Stage : IDisposable
    {
        private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        private readonly IEnbControlKeys? _keysBefore = EnbChatGadget.Keys;
        public readonly Rig Rig;
        public readonly Client Client;
        public readonly Cockpit Cockpit = new();
        public readonly View View;
        public readonly EnbHotKeyWindow Window;
        public readonly EnbClientKeys Keys;

        public Stage(Rig rig)
        {
            Rig = rig;
            s_sent.Clear();
            s_countOnly = false;
            _vt->Base.SendPacket = &Send;
            _connection->Base.Base.Vt = &_vt->Base;
            EnbPlayerRelationship.Forget();
            EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini");
            Client = new() { FrameTime = 1000, PlayerObjectId = 9, Connection1124 = _connection, MainView1354 = new EnbMainView { Interface1D0 = Cockpit } };
            Client.ActiveView1350 = Client.MainView1354;
            Client.LocalPlayer.Initialize(9);
            var group = &((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->GroupInfo;
            group->Object.Property.State = 1;
            int[] members = [10, 11, 20, 21, 22];
            for (int i = 0; i < 5; i++) ((EnbGroupMemberAuxData*)group->Members.Begin[i])->GameID.Value = members[i];
            Client.Targeting12A4 = new EnbTargeting(Client);
            Add(9, 1, 0f);
            Add(10, 1, 50f);
            Add(11, 1, 40f);
            Add(20, 0, 10f, EnbReaction.KillOnSight);
            Add(21, 0, 20f, EnbReaction.Shun, 1);
            Add(22, 0, 15f, EnbReaction.Friendly);
            Add(23, 0, 9f, EnbReaction.Adore);
            Add(30, 0x19, 3f);
            EnbNavigationData.FindOrCreate(Add(31, 0x19, 4f).Address, true);
            EnbControlKeysManager.Forget();
            Assert.True(EnbControlKeysManager.Add(Client, rig.Files));
            Keys = EnbControlKeysManager.Find(Client)!;
            EnbChatGadget.Keys = EnbControlKeysManager.Instance;
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Window = new EnbHotKeyWindow(Client);
            Window.SetView(View, false);
        }

        private EnbClientGameObject Add(uint id, byte type, float at, EnbReaction reaction = EnbReaction.Shun, byte attacks = 0)
        {
            var obj = new Placed(Client, type, id, at);
            Client.AddGameObject(obj);
            obj.SetRelationship(new() { Reaction = reaction, IsAttacking = attacks });
            return obj;
        }

        /// <summary>The kind chosen last is a player, and the target one that tells the ways apart.</summary>
        public void Prepare(int id)
        {
            Client.Targeting12A4!.SelectNearest(EnbTargetKinds.Player);
            Cockpit.ShownTarget = id is 2 or 4 ? Client.FindClientObjectByObjectId(9) : id is 3 or 5 ? Client.FindClientObjectByObjectId(11) : null;
            s_sent.Clear();
        }

        /// <summary>The keys the player has for it.</summary>
        public List<EnbInputEvent> KeysOf(string name)
        {
            var found = new List<EnbInputEvent>();
            foreach (ref var mapping in Keys.Keys)
            {
                if (Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) != name) continue;
                foreach (var key in new[] { mapping.First, mapping.Second })
                    if (key.Key != 0) found.Add(new EnbInputEvent { Key = key.Key, Flags = key.Flags });
            }
            return found;
        }

        public void Dispose()
        {
            Window.SetView(null, false);
            Window.Release();
            EnbControlKeysManager.Remove(Client);
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = _keysBefore;
            Client.ActiveView1350 = null;
            Client.MainView1354 = null;
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            NativeMemory.Free(_connection);
            NativeMemory.Free(_vt);
            EnbPlayerRelationship.Forget();
        }
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        rig.Said.Clear();
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_asks_for_its_own() => On(s =>
    {
        for (int id = 0; id < Names.Length; id++)
        {
            s.Prepare(id);
            Assert.True(s.Window.OnAction(id));
            Assert.Equal((id, Wanted[id]), (id, string.Join(", ", s_sent)));
        }
        s.Prepare(-1);
        Assert.False(s.Window.OnAction(Names.Length));
        Assert.False(s.Window.OnAction(-1));
        Assert.Empty(s_sent);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_players_keys_bring_them() => On(s =>
    {
        // Closed: none of them.
        bool Press(EnbInputEvent e) => s.View.Dispatcher04.Dispatch(in e);
        int keys = 0;
        foreach (string name in Names)
            foreach (var e in s.KeysOf(name)) Assert.False(Press(e));
        s.Window.Open();
        Assert.Empty(s.Rig.Said); // every name is a section of the installed file
        for (int id = 0; id < Names.Length; id++)
        {
            foreach (var e in s.KeysOf(Names[id]))
            {
                keys++;
                s.Prepare(id);
                Assert.True(Press(e), Names[id]);
                Assert.Equal((id, Wanted[id]), (id, string.Join(", ", s_sent)));
            }
        }
        Assert.True(keys >= 10, keys.ToString());
        Assert.Equal(keys, s.Window.Keys4C.Count);
        // A key costs nothing.
        var next = s.KeysOf("Next Target")[0];
        s.Prepare(4);
        s_countOnly = true;
        int before = s_count;
        EnbAllocations.None(300, () => Press(next));
        Assert.True(s_count >= before + 300);
        s_countOnly = false;
        s.Window.Close();
        Assert.Equal(0, s.Window.Keys4C.Count);
        s.Prepare(0);
        foreach (string name in Names)
            foreach (var e in s.KeysOf(name)) Assert.False(Press(e));
        Assert.Empty(s_sent);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Only_while_the_main_view_is_shown() => On(s =>
    {
        void Nothing(string? report)
        {
            for (int id = 0; id < Names.Length; id++) Assert.False(s.Window.OnAction(id));
            Assert.Empty(s_sent);
            Assert.All(s.Rig.Said, x => Assert.Equal(report, x));
            Assert.Equal(report is null ? 0 : Names.Length, s.Rig.Said.Count);
            s.Rig.Said.Clear();
        }
        s.Prepare(0);
        s.Client.ActiveView1350 = null;
        Nothing(null);
        // No view at all is the same as no main view, as in retail.
        var view = s.Client.MainView1354;
        s.Client.MainView1354 = null;
        Assert.True(s.Window.OnAction(0));
        Assert.Equal(["move 12"], s_sent);
        s_sent.Clear();
        (s.Client.MainView1354, s.Client.ActiveView1350) = (view, view);
        var targeting = s.Client.Targeting12A4;
        s.Client.Targeting12A4 = null;
        Nothing("111");
        s.Client.IsSClient = false;
        Nothing("108");
        s.Window.Client40 = null;
        Nothing("106");
        (s.Window.Client40, s.Client.IsSClient, s.Client.Targeting12A4) = (s.Client, true, targeting);
        Assert.True(s.Window.OnAction(0));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_windows_leave_nothing_behind() => On(s =>
    {
        (uint, int, int, int, int) before = default;
        for (int i = 0; i < 104; i++)
        {
            var window = new EnbHotKeyWindow(s.Client);
            window.SetView(s.View, i % 2 == 0);
            if (i % 2 == 1) window.Open();
            if (i % 3 == 0) window.Close();
            window.SetView(null, false);
            window.Release();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)EnbInterfaceWindow.KeySignals.Count, (int)s.View.Dispatcher04.Count, (int)EnbManagedHandles.Live);
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        Assert.Empty(s.Rig.Said);
    });
}
