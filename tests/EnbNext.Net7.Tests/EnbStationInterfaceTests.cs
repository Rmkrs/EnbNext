using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>A station as a whole, from the packet that brings the player in to the one that lets him go: all its rooms and windows, the camera, the texts, a trade, a question and another view, in one client; and once more, and again.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationInterfaceTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose() => _around.Dispose();

    private static readonly int[] s_windows =
    [
        EnbStationView.Refinery, EnbStationView.Analysis, EnbStationView.Manufacturing, EnbStationView.Jobs, EnbStationView.WebPage, EnbStationView.ShipLooks, EnbStationView.AvatarLooks,
    ];

    private static void Run(EnbSClient client, Rig rig, int frames) => EnbSClientSequenceTests.Run(client, rig, frames);

    private static void Trade(Guest client, byte type, int partner = 0)
    {
        var packet = new EnbTradePacket { PartnerId = partner, Type = type };
        Assert.True(EnbTradePacket.Table->ProcessPacket(&packet.Base, client));
    }

    // One visit: what a player can do there, one after the other. The rooms are doubles; the real ones have their own tests (EnbStationRoomTests).
    private static void Visit(Rig rig, Guest client, int visit)
    {
        Dock(client);
        Tell(client, visit % 3, 0x80, 0x40);
        Run(client, rig, 2);
        var view = client.Station!;
        Assert.True(client.RoomOf(0).Open7C && view.Group1A8!.Open7C && view.Buffs1AC!.Open7C);
        for (int room = 0; room < EnbStationView.Rooms; room++)
        {
            view.ChangeRoom(room);
            Run(client, rig, 1);
            Assert.Equal((room, true), (view.Shown50, client.RoomOf(room).Open7C));
            var mesh = client.RoomOf(room).Mesh84!.Model1C;
            view.SetModel(1, mesh);
            view.PutCamera(EnbMatrix3D.Identity);
            var there = EnbMatrix3D.Identity;
            (there.M14, there.M24, there.M34) = (0f, 50f, 20f);
            view.MoveCamera(in there, 1, true);
            view.ShowMouseText("A door\0"u8);
            view.SetFog(new Vector3(0.1f), 10f, 1000f);
            Run(client, rig, 3);

            view.OpenWindow(s_windows[(visit + room) % s_windows.Length], 0);
            Run(client, rig, 2);
            Assert.True(view.HasTerminal && !view.Group1A8.Open7C);
            view.AskToLeave();
            Run(client, rig, 2);
            Assert.True(!view.HasPanel && view.Group1A8.Open7C && view.Shown50 == room);
            view.HideMouseText();
            view.ClearFog();
            view.ClearModel(1);
        }

        Trade(client, 0, 77);
        Run(client, rig, 1);
        Assert.True(view.Trade1A4!.Open7C);
        Trade(client, 1);
        client.ShownQuestion!.Ask("OK"u8, false, "Well?"u8, 0x140, false, false);
        Run(client, rig, 1);
        Assert.True(client.ShownQuestion.Open7C);
        client.ShowView(client.MainView1354);
        Run(client, rig, 1);
        client.ShowView(view);
        Run(client, rig, 1);
        Assert.Equal((0, false), (view.Shown50, view.Trade1A4.Open7C));

        // The packet lets him go, with a window open.
        view.OpenWindow(s_windows[visit % s_windows.Length], 0);
        Run(client, rig, 1);
        var shown = client.RoomOf(0);
        Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
        Assert.Null(client.CockpitView135C);
        Assert.True(shown.Gone);
        Assert.Equal((null, -1), ((object?)view.Window64, view.Shown50));
        Run(client, rig, 2);
        client.Log.Clear();
        client.Actions.Clear();
        client.Asked.Clear();
        EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        rig.Assets.FreeAssets();
    }

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public EnbAABoxClass Box;
        public bool Open34 { get; private set; }

        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page)
        {
            (Open34, Box) = (true, box);
            Did.Add($"open {number} {page.Length}");
        }

        public void Close(int number)
        {
            Open34 = false;
            Did.Add("close " + number);
        }

        public bool IsActive(int number) => Open34;

        public void Put(int number, int x, int y, int width, int height) => throw new InvalidOperationException();
        public bool Keep(int number, out bool failed)
        {
            failed = false;
            return Open34;
        }

        public void SetCharacter(long id) { }
        public void Show(ReadOnlySpan<byte> page, bool always) => throw new InvalidOperationException();
    }

    /// <summary>Command 9: the news of the station (EnbStationNewsWindow, whose own tests are the interface's): a room asks for it, the page comes over it after twenty frames, and it closes by its button, by Escape or with the page; the room comes back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewsOfTheStation() => EnbSClientSequenceTests.With(rig =>
    {
        var before = IEnbBrowserLinks.Instance;
        try
        {
            var browser = new Browser();
            IEnbBrowserLinks.Instance = browser;
            var client = Arrive(rig);
            var view = client.Station!;
            for (int way = 0; way < 3; way++)
            {
                browser.Did.Clear();
                client.Log.Clear();
                view.OpenWindow(EnbStationView.WebPage, 0);
                var window = Assert.IsType<EnbStationNewsWindow>(view.Window64);
                Assert.Same(window, view.Web198);
                Assert.Equal((true, true, view), (window.Open7C, view.HasTerminal, window.View48));
                Assert.Equal(["leave 0"], client.Log);
                Run(client, rig, 25);
                Assert.Single(browser.Did);
                Assert.True(window.Open7C);
                if (way == 0) Assert.True(window.OnAction(1));
                else if (way == 1)
                {
                    var e = new EnbInputEvent { Key = 0x1B };
                    view.Dispatcher04.Dispatch(ref e);
                }
                else browser.Close(0);      // the page is gone by itself
                Run(client, rig, 3);
                Assert.Null(view.Window64);
                Assert.Null(view.Web198);
                Assert.Equal(["leave 0", "return 0"], client.Log);
                Assert.Equal(0, window.Count3C);
            }

            EnbSClientSequenceTests.End(client);
        }
        finally { IEnbBrowserLinks.Instance = before; }
    });

    /// <summary>Forty-three visits leave nothing after the first twenty-two: no block, no handle, no text, no signal. (A hundred stations and a hundred of each window are in the tests of the view and of its windows.)</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void VisitAfterVisit() => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new Guest());
        client.IsLoading = false;
        client.SetMode(0);
        Run(client, rig, 2);
        client.Avatars.CreateAndCacheAvatar(client.PlayerObjectId, client.PlayerObjectId, EnbClientAvatarData.CreateDefault(1, 1, 0), client.Bridge128C);
        (int, int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread,
            EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, int, uint, int, uint) before = default;
        List<string> list = [];
        // Three stations and seven windows: everything has been there after 21 visits.
        for (int i = 0; i < 43; i++)
        {
            Visit(rig, client, i);
            if (i == 21) before = Now();
            if (i > 21 && (i - 21) % 21 == 0 && Now() != before) list.Add($"{i} {before} {Now()}");
        }

        Assert.True(list.Count == 0, string.Join("; ", list));
        EnbSClientSequenceTests.End(client);
    });
}
