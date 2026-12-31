using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial interface IEnbStationView
{
}

// What the windows of a station have of its view, and how each of them comes (0069F8F0).
public unsafe partial class EnbStationView : IEnbStationTerminals, IEnbStationShop
{
    /// <summary>The commands of <see cref="OpenWindow"/>. Any other opens nothing, but the room goes aside.</summary>
    public const int Refinery = 5, Analysis = 6, Manufacturing = 7, Jobs = 8, WebPage = 9, Talk = 0xB, ShipLooks = 0xD, AvatarLooks = 0xE;

    /// <summary>What the server is told: the talk begins; the trade is refused.</summary>
    private const int BeginTalk = 4, CancelTrade = 0x16, AcceptInvitation = 0xB, RefuseInvitation = 0xC;

    /// <summary>What the others see: he trades.</summary>
    internal const int Trades = 8;

    /// <summary>+0xEC: a model in the scene of the interface (nobody puts one there), that of the room, and the picture behind some of the windows; counted.</summary>
    private readonly EnbRenderObjClass?[] _modelsEC = new EnbRenderObjClass?[3];

    /// <summary>+0xF4.</summary>
    public EnbRenderObjClass? Behind => _modelsEC[2];

    /// <summary>OpenStarbaseInterfaceByCommand 0069F8F0 (raw): what was open goes; the new window is made, loaded, put into the view and opened, in an order that differs (a model that goes into the scene twice is never freed); the room goes aside. For the page of the
    /// browser and for the looks what is open beside the chat goes first, and for the looks the player's windows are away as well.</summary>
    public void OpenWindow(int command, uint who)
    {
        CloseWindow();
        switch (command)
        {
            case Refinery:
                Refinery184 = new EnbRefineryWindow(this, in Layer7C);
                OpenInView(Refinery184, command);
                break;
            case Analysis:
                Analyze188 = new EnbAnalyzeWindow(this, in Layer7C);
                OpenInView(Analyze188, command);
                break;
            case Manufacturing:
                Manufacturing18C = new EnbManufacturingWindow(this, in Layer7C);
                OpenInView(Manufacturing18C, command);
                break;
            case Jobs:
                Jobs194 = new EnbJobWindow(_sclient);
                Jobs194.Load();
                Jobs194.SetView(this, true);
                Keep(Jobs194, command);
                break;
            case WebPage:
                ClosePages();
                Web198 = new EnbStationNewsWindow(_sclient);
                Web198.Load();
                Web198.SetView(this, true);
                Keep(Web198, command);
                break;
            case Talk:
                Talk190 = new EnbTalkWindow(_sclient, true);
                Talk190.Load();
                Talk190.SetView(this, false);
                _sclient.ShowTalk(Talk190);
                Keep(Talk190, command);
                _sclient.SendStationAction(BeginTalk, (int)who);
                break;
            case ShipLooks:
                ClosePages();
                ShipLooks1A0 = new EnbShipPurchaseInterface(this, in Layer7C, this);
                Attach(ShipLooks1A0);
                ShipLooks1A0.Load();
                ShipLooks1A0.SetView(this, true);
                Keep(ShipLooks1A0, command);
                (_sclient.Player1284 as EnbPlayerWindows)?.SetWorks(false);
                break;
            case AvatarLooks:
                ClosePages();
                AvatarLooks19C = new EnbAvatarPurchaseInterface(this, in Layer7C, this);
                AvatarLooks19C.Load();
                Attach(AvatarLooks19C);
                AvatarLooks19C.SetView(this, true);
                Keep(AvatarLooks19C, command);
                (_sclient.Player1284 as EnbPlayerWindows)?.SetWorks(false);
                break;
        }

        Shown60?.Leave();
        Before58 = Command5C;
    }

    private void OpenInView(EnbInterfaceWindow window, int command)
    {
        window.Load();
        Attach(window);
        window.Open();
        Keep(window, command);
    }

    // +0x64 and +0x5C; the first pictures with it are without sound (SClientSetField1374To3).
    private void Keep(EnbInterfaceWindow window, int command)
    {
        _sclient.Countdown = 3;
        window.Count3C++;
        Window64 = window;
        Command5C = command;
    }

    // 005685C0 and 00568690 of the chat (+0x127C)
    private void ClosePages()
    {
        if (_sclient.ChatPanel is not EnbChatPanel panel) return;
        panel.ClosePage();
        panel.CloseOptionsPage();
    }

    // ---- the frame ----

    /// <summary>0069C907..0069C99B: in a talk the person says in the room what stands in the window; when the talk is over the window goes.</summary>
    private void StepTalk()
    {
        if (Command5C != Talk || Talk190 is not { } talk) return;
        if (talk.TakeHisWords() is { } words && (uint)Shown50 < Rooms) _rooms[Shown50]?.Say(words);
        if (talk.Ends158 < 0) CloseWindow();
    }

    /// <summary>006A1B80 (raw): what the player says to an invitation into a group. (The window of the group takes the answer first while it is open.)</summary>
    private void TakeInvitation()
    {
        if (Object34 is not EnbQuestionWindow { Open7C: true } question) return;
        int answer = question.TakeAnswer("GROUP_INVITE\0"u8);       // 00B7FB00
        if (answer == 0) return;
        if (answer is 1 or 2) ((IEnbInterfaceClient)_sclient).SendPlayerAction(answer == 1 ? AcceptInvitation : RefuseInvitation, _sclient.PlayerObjectId, 0);
        question.Close();
    }

    /// <summary>0069CA1B..0069CB0E: a trade that begins while a window is open is refused; and the group stands there only as long as nothing else does.</summary>
    private void StepTradeAndGroup()
    {
        bool open = Window64 is { Open7C: true };
        if (open && Trade1A4 is { Open7C: true } trade)
        {
            ((IEnbInterfaceClient)_sclient).SendPlayerAction(CancelTrade, _sclient.TradePartnerObjectId, 0);
            trade.Close();
        }

        if (Group1A8 is not { } group) return;
        if (open || Talk190 is { } talk && (talk.Open7C || talk.IsVendorOpen) || Trade1A4 is { Open7C: true })
        {
            if (group.Open7C) group.Close();
        }
        else if (!group.Open7C)
        {
            group.Open();
            group.Refill(true);
        }
    }

    // ---- the models ----

    private EnbSimpleSceneClass? SceneOf(int model) => model switch { 0 => View1C?.Scene, 1 => Scene70, _ => Scene78 };

    /// <summary>0069D930(which) (RET 4; raw): out of its scene, and let go.</summary>
    private void DropModel(int which)
    {
        if (_modelsEC[which] is not { } model) return;
        SceneOf(which)?.RemoveRenderObject(model);
        model.ReleaseRef();
        _modelsEC[which] = null;
    }

    /// <summary>0069D9D0(which, name) (RET 8; raw): a model of that name in the place of the one before; one the files do not have is asserted (line 0x2E2).</summary>
    private void PutModel(int which, string name)
    {
        DropModel(which);
        if (EnbW3DAssetManager.Instance!.CreateRenderObj(name) is not { } model)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8DA40, File, 0x2E2);
            return;
        }

        _modelsEC[which] = model;
        SceneOf(which)!.AddRenderObject(model);
    }

    void IEnbStationTerminals.GoToTerminal(int kind, string model)
    {
        if (!_keepsRoom) PutModel(kind, model);
    }

    // Not in the original client: the Modern UI has the windows of the terminals in its own, and the room behind them instead of the picture.
    private bool _keepsRoom;

    /// <summary>The room stays in sight at a terminal: its camera too stays where it is (<see cref="EnbStationRoom"/>).</summary>
    internal bool KeepsRoom => _keepsRoom;

    /// <summary>Asked for in each frame; it changes something only when it is another answer.</summary>
    internal void KeepRoom(bool keeps)
    {
        if (_keepsRoom == keeps) return;
        _keepsRoom = keeps;
        if (Jobs194 is not { Open7C: true } && Refinery184 is not { Open7C: true } && Analyze188 is not { Open7C: true } && Manufacturing18C is not { Open7C: true }) return;
        if (keeps) DropModel(2);
        else PutModel(2, "FE_COMP1");
    }

    void IEnbStationTerminals.LeaveTerminal(int kind) => DropModel(kind);

    // ---- what is bought (IEnbStationShop) ----

    EnbEnvironmentMap? IEnbStationShop.Mirror1338 => _sclient.EnvironmentMap;
    EnbClientAvatarData? IEnbStationShop.PlayerLooks => _sclient.Avatars.Find(_sclient.PlayerObjectId)?.Avatar?.AvatarData;

    void IEnbStationShop.ShowBackground(bool on)
    {
        if (on) PutModel(2, "FE_COMP1");        // 00B9106C
        else DropModel(2);
    }

    void IEnbStationShop.CloseInterface() => AskToLeave();

    /// <summary>In 0054EC30: 0074C530 and 0074C3B0 on the sclient's +0x112C, then 006435E0 of the room.</summary>
    void IEnbStationShop.TakeLooks(EnbClientAvatarData looks)
    {
        uint player = _sclient.PlayerObjectId;
        _sclient.Avatars.Remove(player);
        _sclient.Avatars.CreateAndCacheAvatar(player, player, looks, _sclient.Bridge128C);
        Shown60?.ShowPlayerAnew();
    }
}
