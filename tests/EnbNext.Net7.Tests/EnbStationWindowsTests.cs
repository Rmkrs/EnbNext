using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of a station (0069F8F0), each opened by the view as a room asks for it, in a whole client, with the installed models; and what the server says to them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationWindowsTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly IEnbBrowserLinks? _browser = IEnbBrowserLinks.Instance;

    public EnbStationWindowsTests() => IEnbBrowserLinks.Instance = null;

    public void Dispose()
    {
        IEnbBrowserLinks.Instance = _browser;
        _around.Dispose();
    }

    private static void With(Action<Rig, Guest, View> body) => EnbSClientSequenceTests.With(rig =>
    {
        var client = Arrive(rig);
        client.Log.Clear();
        client.Asked.Clear();
        client.Actions.Clear();
        body(rig, client, client.Station!);
        if (client.HasParts) End(client);
    });

    private static void Run(EnbSClient client, Rig rig, int frames) => EnbSClientSequenceTests.Run(client, rig, frames);
    private static void End(EnbSClient client) => EnbSClientSequenceTests.End(client);

    // The key Escape through the view that is shown.
    private static void Escape(EnbSClient client)
    {
        foreach (int up in new[] { 0, 0x1000 })
        {
            var e = new EnbInputEvent { Key = 0x1B, Flags = (ushort)up, X = 0.5f, Y = 0.5f };
            client.HandleEvent(ref e);
        }
    }

    private static EnbInterfaceWindow?[] All(EnbStationView v) => [v.Refinery184, v.Analyze188, v.Manufacturing18C, v.Talk190, v.Jobs194, v.Web198, v.AvatarLooks19C, v.ShipLooks1A0];

    private static readonly (int Command, Type Window, int Place)[] Windows =
    [
        (EnbStationView.Refinery, typeof(EnbRefineryWindow), 0), (EnbStationView.Analysis, typeof(EnbAnalyzeWindow), 1), (EnbStationView.Manufacturing, typeof(EnbManufacturingWindow), 2), (EnbStationView.Talk, typeof(EnbTalkWindow), 3),
        (EnbStationView.Jobs, typeof(EnbJobWindow), 4), (EnbStationView.WebPage, typeof(EnbStationNewsWindow), 5), (EnbStationView.AvatarLooks, typeof(EnbAvatarPurchaseInterface), 6), (EnbStationView.ShipLooks, typeof(EnbShipPurchaseInterface), 7),
    ];

    /// <summary>Each command brings its window, one at a time: it is in the view, open (but the talk, which waits for a word), its model once in the scene; the room goes aside and comes back; the player's windows are away with the two for looks; and it is all gone
    /// a frame after the player asked to leave.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachCommandBringsItsWindow() => With((rig, client, view) =>
    {
        // As the rooms ask for them (0069F8F0).
        Assert.Equal((5, 6, 7, 8, 9, 0xB, 0xD, 0xE), (EnbStationView.Refinery, EnbStationView.Analysis, EnbStationView.Manufacturing, EnbStationView.Jobs, EnbStationView.WebPage, EnbStationView.Talk, EnbStationView.ShipLooks, EnbStationView.AvatarLooks));
        var windows = (EnbPlayerWindows)client.Player1284!;
        Assert.True(windows.WorksBC && windows.Open7C);
        Assert.Equal((-1, false, false, false), (view.Command5C, view.HasWindow, view.HasTerminal, view.HasPanel));
        foreach (var (command, type, place) in Windows)
        {
            client.Log.Clear();
            client.Countdown = 0;
            view.OpenWindow(command, 0x1234);
            var window = view.Window64!;
            bool talk = command == EnbStationView.Talk, looks = command is EnbStationView.AvatarLooks or EnbStationView.ShipLooks;
            Assert.Equal(type, window.GetType());
            Assert.Equal(Enumerable.Range(0, 8).Select(i => i == place ? window : null), All(view));
            Assert.Equal((view, !talk, command, command, 3), ((object?)window.View48, window.Open7C, view.Command5C, view.Before58, client.Countdown));
            Assert.Equal((command, talk ? 4 : 3), (command, window.Count3C));        // the view's list, its field and the window that is open; the sclient's talk
            Assert.Equal(["leave 0"], client.Log);
            Assert.Equal((!looks, !looks), (windows.WorksBC, windows.Open7C));
            Assert.Equal((!talk, !talk, !talk), (view.HasWindow, view.HasTerminal, view.HasPanel));
            Run(client, rig, 3);
            Assert.True(window.Open7C != talk);
            var model = ((EnbMeshWindow)window).Mesh84.Model1C!;
            Assert.Equal(!talk, model.PeekScene() is not null);
            model.AddRef();

            view.AskToLeave();
            Assert.Equal((!talk, false), (window.Open7C, view.HasWindow));        // it stands there until the next frame, but does not count any more
            client.Log.Clear();
            Run(client, rig, 1);
            Assert.Equal(["return 0"], client.Log);
            Assert.All(All(view), Assert.Null);
            Assert.Equal((null, -1, 0, null), ((object?)view.Window64, view.Command5C, window.Count3C, (object?)window.View48));
            Assert.True(windows.WorksBC && windows.Open7C);
            Assert.Null(model.PeekScene());
            Assert.Equal((command, 1), (command, model.RefCount));
            model.ReleaseRef();
            Run(client, rig, 2);
        }
    });

    /// <summary>The next window takes the place of the one before. A command there is none for opens nothing, but closes what was open, and the room goes aside.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneWindowAtATime() => With((rig, client, view) =>
    {
        view.OpenWindow(EnbStationView.Refinery, 0);
        var first = view.Window64!;
        view.OpenWindow(EnbStationView.Jobs, 0);
        Assert.Equal(0, first.Count3C);
        Assert.Equal(["leave 0", "return 0", "leave 0"], client.Log);
        Assert.IsType<EnbJobWindow>(view.Window64);
        foreach (int none in new[] { 0, 4, 0xA, 0xC, 0xF, -1 })
        {
            client.Log.Clear();
            view.OpenWindow(none, 0);
            Assert.Null(view.Window64);
            Assert.Equal((-1, -1), (view.Command5C, view.Before58));
            Assert.Equal("leave 0", client.Log[^1]);
        }

        // What closes when nothing is open does nothing.
        client.Log.Clear();
        view.AskToLeave();
        view.CloseWindow();
        Run(client, rig, 1);
        Assert.Empty(client.Log);
    });

    /// <summary>The terminals close with their own key, Escape, through the input of the view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EscapeClosesATerminal() => With((rig, client, view) =>
    {
        foreach (int command in new[] { EnbStationView.Refinery, EnbStationView.Analysis, EnbStationView.Manufacturing, EnbStationView.Jobs, EnbStationView.WebPage })
        {
            view.OpenWindow(command, 0);
            Run(client, rig, 2);
            Assert.True(view.HasWindow);
            Escape(client);
            Run(client, rig, 2);
            Assert.Equal((command, null), (command, (object?)view.Window64));
        }
    });

    /// <summary>Command 8: the jobs. The picture FE_COMP1 stands behind the window in the place of the room; the server is asked for them (0x4E, 6), what it sends comes into the window (0x93), and it hears when the player goes (9).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheJobs() => With((rig, client, view) =>
    {
        Run(client, rig, 4);
        List<string> drawn = [];
        var (room, behind) = (new Seen("room", drawn), new Seen("behind", drawn));
        view.Scene70!.AddRenderObject(room);
        view.Scene78!.AddRenderObject(behind);
        view.Render(true);
        Assert.Equal(["room"], drawn);

        view.OpenWindow(EnbStationView.Jobs, 0);
        var jobs = view.Jobs194!;
        Assert.Same(jobs, ((IEnbServerStation)view).Jobs194);
        Assert.Equal([(6, 0)], client.Asked);
        Assert.Equal("FE_COMP1", view.Behind!.GetName(), ignoreCase: true);
        Assert.Same(view.Scene78, view.Behind.PeekScene());
        var picture = view.Behind;
        picture.AddRef();
        drawn.Clear();
        view.Render(true);
        Assert.Equal(["behind"], drawn);
        Assert.Same(view.Camera74, behind.Camera);
        view.Scene70.RemoveRenderObject(room);
        view.Scene78.RemoveRenderObject(behind);

        Assert.Equal(0, jobs.JobCount);
        var list = new EnbPacketTestFrame().Int(2);
        for (int i = 0; i < 2; i++) list.Int(70 + i, 0, 1).Text("Job " + i).Text("a place");
        Packet(client, 0x93, list);
        Run(client, rig, 1);
        Assert.Equal(2, jobs.JobCount);

        client.Asked.Clear();
        view.AskToLeave();
        Run(client, rig, 1);
        Assert.Equal([(9, 0)], client.Asked);
        Assert.Null(view.Behind);
        Assert.Equal((null, 1), ((object?)picture.PeekScene(), picture.RefCount));
        picture.ReleaseRef();
        Packet(client, 0x93, new EnbPacketTestFrame().Int(0));      // one that comes late finds no window
    });

    /// <summary>A model the files do not have is asserted, and the picture before is gone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APictureThatIsNotThere() => With((rig, client, view) =>
    {
        IEnbStationTerminals station = view;
        station.GoToTerminal(1, "tsd01a");
        station.GoToTerminal(1, "psd01a");
        Assert.Null(view.Behind);
        station.GoToTerminal(2, "tsd01a");
        var before = view.Behind!;
        before.AddRef();
        rig.Said.Clear();
        station.GoToTerminal(2, "no such model");
        Assert.Contains($"{0x2E2}", rig.Said);
        Assert.Equal((null, 1), ((object?)view.Behind, before.RefCount));
        before.ReleaseRef();
        station.LeaveTerminal(1);
        station.LeaveTerminal(1);
        rig.Said.Clear();
    });

    /// <summary>The station ends while somebody talks there, or sells: what the server says next to the player is heard in space.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AStationThatEndsDuringATalk(bool sells) => With((rig, client, view) =>
    {
        IEnbInterfaceClient asked = client;
        var space = (EnbTalkWindow)client.Talk129C!;
        int count = space.Count3C;
        view.OpenWindow(EnbStationView.Talk, 777);
        var talk = view.Talk190!;
        var body = new EnbPacketTestFrame().Text("Welcome to my shop.").Text("").Byte(1).Int(3).Text("Thank you.");
        Packet(client, 0x54, body);
        if (sells) Packet(client, 0x56, new EnbPacketTestFrame().Int(5));
        Run(client, rig, 2);
        client.CloseStation(false, client.StationId1324, 0);
        Assert.Same(space, client.CurrentTalk1298);
        Assert.Equal((0, count), (talk.Count3C, space.Count3C));
        Assert.False(asked.IsTalkOpen1298);
        Packet(client, 0x54, body);
        Assert.True(space.Open7C && asked.IsTalkOpen1298);
        Packet(client, 0x56, new EnbPacketTestFrame().Int(5));
        Assert.True(asked.IsVendorOpen1298 && !space.Open7C);
        Packet(client, 0x56, new EnbPacketTestFrame().Int(-1));
        Run(client, rig, 2);
        Assert.False(asked.IsVendorOpen1298 || asked.IsTalkOpen1298);
    });

    /// <summary>Command 0xB: the talk with somebody in the room. The server hears with whom (0x4E, 4), and its answer comes into this window and not into the one in space; the person says what stands there; when the talk ends (0x56 below 0) the window goes, and the
    /// talk in space is the client's again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATalkInARoom() => With((rig, client, view) =>
    {
        IEnbInterfaceClient asked = client;
        var space = client.Talk129C!;
        Assert.Same(space, client.CurrentTalk1298);
        int count = space.Count3C;
        view.OpenWindow(EnbStationView.Talk, 777);
        var talk = view.Talk190!;
        Assert.Equal([(4, 777)], client.Asked);
        Assert.Same(talk, client.CurrentTalk1298);
        Assert.Equal((4, count - 1), (talk.Count3C, space.Count3C));
        Assert.False(talk.Open7C || view.HasWindow || view.HasPanel);
        Run(client, rig, 1);
        Assert.True(view.Group1A8!.Open7C);

        var body = new EnbPacketTestFrame().Text("Welcome to my shop.").Text("").Byte(1).Int(3).Text("Thank you.");
        Packet(client, 0x54, body);
        Assert.True(talk.Open7C && asked.IsTalkOpen1298 && view.HasWindow && view.HasPanel && !space.Open7C);
        Assert.False(view.HasTerminal);
        Assert.Empty(client.RoomOf(0).Said);
        Run(client, rig, 1);
        Assert.Equal("Welcome to my shop.", Assert.Single(client.RoomOf(0).Said).Trim());
        Assert.False(view.Group1A8.Open7C);       // nothing else stands there now
        Run(client, rig, 3);
        Assert.Single(client.RoomOf(0).Said);        // once

        // What he sells, in the place of the talk.
        Packet(client, 0x56, new EnbPacketTestFrame().Int(5));
        Run(client, rig, 2);
        Assert.Equal((false, true, true, false), (talk.Open7C, asked.IsVendorOpen1298, view.HasPanel, view.Group1A8.Open7C));
        var vendor = talk.Vendor15C!;
        Assert.Same(view, vendor.View48);

        client.Log.Clear();
        Packet(client, 0x56, new EnbPacketTestFrame().Int(-1));
        Run(client, rig, 1);
        Assert.Equal((null, 0, 0), ((object?)view.Talk190, talk.Count3C, vendor.Count3C));
        Assert.Equal(["return 0"], client.Log);
        Assert.Same(space, client.CurrentTalk1298);
        Assert.Equal(count, space.Count3C);
        Run(client, rig, 1);
        Assert.True(view.Group1A8.Open7C);
    });

    /// <summary>Command 0xD: the looks of the ship. The server's packet 0x81 comes from its handler to the window; without the window it is reported, as before.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLooksOfTheShip() => With((rig, client, view) =>
    {
        void Start()
        {
            EnbRecustomizeShipStartPacket packet = default;
            EnbShipData.Construct(&packet.Ship);
            packet.Ship.SetRace(1);
            packet.Ship.SetProfession(2);
            EnbShipCustomizeData.Construct(&packet.Customize);
            (packet.Field1A4, packet.Field1A8, packet.Field1AC, packet.Field1B0) = (1, 1, 1, 1);
            Assert.True(EnbRecustomizeShipStartPacket.Table->ProcessPacket(&packet.Base, client));
        }

        rig.Said.Clear();
        Start();
        Assert.Contains($"{0xD61}", rig.Said);
        var chat = (EnbChatPanel)client.ChatPanel!;
        chat.SetNextPage(1);
        Run(client, rig, 2);
        Assert.NotNull(chat.PageF8);
        view.OpenWindow(EnbStationView.ShipLooks, 0);
        Assert.Null(chat.PageF8);
        var window = view.ShipLooks1A0!;
        Assert.Same(window, ((IEnbServerStation)view).ShipLooks1A0);
        Assert.Contains((0xB, 0), client.Asked);
        Assert.False(window.Known334);
        Assert.NotNull(view.Behind);
        rig.Said.Clear();
        Start();
        Assert.True(window.Known334);
        Assert.DoesNotContain($"{0xD61}", rig.Said);
        Run(client, rig, 3);
        view.AskToLeave();
        Run(client, rig, 1);
        Assert.Equal((null, null), ((object?)view.ShipLooks1A0, (object?)view.Behind));
    });

    /// <summary>Command 0xE: the looks of the player, with the prices of the packet 0x83. What he buys he has at once: his avatar is a new one with those looks, the room shows it, and the server hears it (0x84).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLooksOfThePlayer() => With((rig, client, view) =>
    {
        void Start()
        {
            EnbRecustomizeAvatarStartPacket packet = default;
            EnbAvatarCustomizeData.Construct(&packet.Customize);
            Assert.True(EnbRecustomizeAvatarStartPacket.Table->ProcessPacket(&packet.Base, client));
        }

        rig.Said.Clear();
        Start();
        Assert.Single(rig.Said);          // no window for it
        IEnbStationShop shop = view;
        Assert.Null(shop.PlayerLooks);
        client.Avatars.CreateAndCacheAvatar(client.PlayerObjectId, client.PlayerObjectId, EnbClientAvatarData.CreateDefault(1, 1, 0), client.Bridge128C);
        var before = client.Avatars.Find(client.PlayerObjectId)!.Avatar!;
        before.AddRef();
        Assert.Same(before.AvatarData, shop.PlayerLooks);
        Assert.Same(client.EnvironmentMap, shop.Mirror1338);

        view.OpenWindow(EnbStationView.AvatarLooks, 0);
        var window = view.AvatarLooks19C!;
        Assert.Same(window, ((IEnbServerStation)view).AvatarLooks19C);
        Assert.False(window.Known3CC);
        Start();
        Assert.True(window.Known3CC);
        Run(client, rig, 3);

        // Bought: another beard than he came with.
        client.Log.Clear();
        window.PersonBC!.AvatarData.Bytes[0x20] ^= 1;
        shop.TakeLooks(window.PersonBC.AvatarData);
        var now = client.Avatars.Find(client.PlayerObjectId)!.Avatar!;
        Assert.NotSame(before, now);
        Assert.Equal(1, before.RefCount);
        before.ReleaseRef();
        Assert.Equal(window.PersonBC.AvatarData.Bytes[0x20], now.AvatarData.Bytes[0x20]);
        Assert.Equal(["anew in 0"], client.Log);
        shop.CloseInterface();
        Assert.False(view.HasWindow);
        Run(client, rig, 1);
        Assert.Null(view.AvatarLooks19C);
    });

    /// <summary>The packet 0x1F while a station is shown: the trade of that view, and what the others see (00640110); the main view's stays closed. One that begins while a window is open is refused, and so is it with another view.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATradeInAStation() => With((rig, client, view) =>
    {
        void Say(byte type, int partner = 0)
        {
            var packet = new EnbTradePacket { PartnerId = partner, Type = type };
            Assert.True(EnbTradePacket.Table->ProcessPacket(&packet.Base, client));
        }

        var trade = view.Trade1A4!;
        var other = (EnbPlayerTradeWindow)client.MainView1354!.Interface1E4!;
        Assert.True(view.Group1A8!.Open7C);
        Assert.Same(trade, ((IEnbInterfaceClient)client).ShownTrade);
        Say(0, 77);
        Assert.Equal((true, false, 77u, true), (trade.Open7C, other.Open7C, client.TradePartnerObjectId, view.HasPanel));
        Assert.Equal(["doing 8 in 0"], client.Log);
        Run(client, rig, 2);
        Assert.True(trade.Open7C);
        Assert.False(view.Group1A8.Open7C);
        Say(3);
        Say(5);
        Assert.True(trade.ConfirmedDD && trade.OtherConfirmedDE);
        client.Log.Clear();
        Say(1);
        Assert.Equal((false, 0u), (trade.Open7C, client.TradePartnerObjectId));
        Assert.Equal(["doing 0 in 0"], client.Log);
        Run(client, rig, 1);
        Assert.True(view.Group1A8.Open7C);

        Say(0, 78);
        client.Log.Clear();
        Say(2);
        Assert.Equal((2f, 0u), (trade.ClosesD8, client.TradePartnerObjectId));
        Assert.Equal(["doing 0 in 0"], client.Log);
        for (int i = 0; i < 25; i++)
        {
            rig.Pass(100);
            view.UpdateView();
        }

        Assert.False(trade.Open7C);

        view.OpenWindow(EnbStationView.Refinery, 0);
        Run(client, rig, 1);
        client.Actions.Clear();
        Say(0, 79);
        Assert.True(trade.Open7C);
        Run(client, rig, 1);
        Assert.Equal([(0x16, 79u, 0)], client.Actions);
        Assert.False(trade.Open7C);
        view.CloseWindow();

        Say(0, 80);
        client.ShowView(client.MainView1354);
        client.ShowView(view);
        Assert.False(trade.Open7C);
        End(client);
    });

    /// <summary>Not in the original client: with the player's option his yes follows that of the other one, once for each; without it, and to who has agreed already, nothing is said.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ATradeIsAgreedToByItself() => With((rig, client, view) =>
    {
        void Say(byte type, int partner = 0)
        {
            var packet = new EnbTradePacket { PartnerId = partner, Type = type };
            Assert.True(EnbTradePacket.Table->ProcessPacket(&packet.Base, client));
        }

        client.Actions.Clear();
        Say(0, 77);
        Say(5);
        Assert.Empty(client.Actions); // nobody answers for him
        client.OwnAnswers = new();
        Say(6);
        Say(5);
        Assert.Empty(client.Actions);
        client.OwnAnswers.TakesTrades = true;
        Assert.Empty(client.Actions); // he sees that one already
        Say(6);
        Say(5);
        Assert.Equal([(0x15, 77u, 0)], client.Actions);
        Assert.True(view.Trade1A4!.OtherConfirmedDE);
        Say(3);
        Say(5);
        Say(4);
        Say(6);
        Assert.Single(client.Actions);
        Say(3);
        Say(5); // he was the first
        Assert.Single(client.Actions);
        Say(2);

        // The next one begins before the window of the last one is gone.
        Say(0, 78);
        Say(5);
        Assert.Equal([(0x15, 77u, 0), (0x15, 78u, 0)], client.Actions);
        Say(1);
        client.OwnAnswers = null;
        End(client);
    });

    /// <summary>006A1B80: an invitation that is answered while a window stands in the place of the group: yes is 0xB, no 0xC, once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnInvitationIntoAGroup() => With((rig, client, view) =>
    {
        view.OpenWindow(EnbStationView.Refinery, 0);
        Run(client, rig, 2);
        Assert.False(view.Group1A8!.Open7C);
        var question = client.ShownQuestion!;
        for (int answer = 0; answer < 2; answer++)
        {
            client.Actions.Clear();
            question.Ask("GROUP_INVITE"u8, false, "Dax invites you."u8, 0x140, false, false);
            Run(client, rig, 2);
            Assert.True(question.Open7C);
            Assert.Empty(client.Actions);
            question.OnAction(answer + 1);
            Run(client, rig, 1);
            Assert.Equal([(answer == 0 ? 0xB : 0xC, client.PlayerObjectId, 0)], client.Actions);
            Assert.False(question.Open7C);
            Run(client, rig, 2);
            Assert.Single(client.Actions);
        }

        // Another question is not its business.
        client.Actions.Clear();
        question.Ask("YES_NO"u8, false, "Well?"u8, 0x140, false, false);
        Run(client, rig, 1);
        question.OnAction(1);
        Run(client, rig, 1);
        Assert.Empty(client.Actions);
        question.Close();
    });

    /// <summary>0069CB0E: who came into the group while a window stood in its place is there when it comes back; what the packet changed is over by then.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupComesBackAsItIsNow() => With((rig, client, view) =>
    {
        var group = view.Group1A8!;
        view.OpenWindow(EnbStationView.Refinery, 0);
        Run(client, rig, 2);
        Assert.Equal((false, 0), (group.Open7C, group.Count));
        EnbGroupWindowTests.SetGroup(client, true, -1, "", ("Dax", 9001, -1));
        EnbGroupWindowTests.EndPacket(client);
        view.CloseWindow();
        view.UpdateView();
        Assert.Equal((true, 1), (group.Open7C, group.Count));
        EnbGroupWindowTests.SetGroup(client, false, -1, "");
        EnbGroupWindowTests.EndPacket(client);
    });

    /// <summary>A hundred of each window leave nothing, and a frame with one open makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsLeaveNothing() => With((rig, client, view) =>
    {
        client.Avatars.CreateAndCacheAvatar(client.PlayerObjectId, client.PlayerObjectId, EnbClientAvatarData.CreateDefault(1, 1, 0), client.Bridge128C);
        (int, int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread,
            EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        List<string> list = [];
        foreach (var (command, type, _) in Windows)
        {
            (int, int, int, int, int, uint, int, uint) before = default;
            for (int i = 0; i < 100; i++)
            {
                view.OpenWindow(command, 5);
                Assert.Equal(type, view.Window64!.GetType());
                Run(client, rig, 2);
                if (i == 1 && command is not (EnbStationView.AvatarLooks or EnbStationView.ShipLooks))
                {
                    Run(client, rig, 30);
                    EnbAllocations.None(100, () => Run(client, rig, 1));
                }

                view.AskToLeave();
                Run(client, rig, 1);
                Assert.Null(view.Window64);
                EnbWW3D.MeshRenderer!.DrainPendingDeletes();
                rig.Assets.FreeAssets();
                // A list of the client grows once, at the 31st to the 35th window whatever it is: it is counted from the 40th on.
                if (i == 39) before = Now();
                if (i > 39 && i % 5 == 0 && Now() != before) list.Add($"{command} {i} {before} {Now()}");
            }
        }

        Assert.True(list.Count == 0, string.Join("; ", list));
    });

    private sealed class Seen(string name, List<string> drawn) : EnbRenderObjClass
    {
        public EnbCameraClass? Camera;
        public override string GetName() => name;
        public override int GetClassId() => 5;
        public override EnbRenderObjClass Clone() => this;
        public override bool IsReallyVisible() => true;
        public override bool IsForceVisible() => true;

        public override void Render(ref EnbRenderInfoClass rinfo)
        {
            drawn.Add(name);
            Camera = rinfo.Camera;
        }
    }
}
