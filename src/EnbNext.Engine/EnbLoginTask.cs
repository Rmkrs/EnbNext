using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the login task asks of what is around it. No member has a default: whoever makes the task has to give each of them.</summary>
public unsafe interface IEnbLoginWorld
{
    /// <summary>00769FD4..0076A2F0: the task of the session (<see cref="EnbGameTask"/>, 00765F80) with the name and the password, started (00766350) with what the sector's server wants to see and the address of the master server, that of the
    /// galaxy (+0xF78; the text +0x10D0 is for the browser links). The session makes its own copies; the password goes into no text and no report.</summary>
    EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector);
    /// <summary>009182C0("ScreenShot", 1.3, 1): <see cref="EnbLoginTask.BeforeRun"/>; what makes it is given by the start of the client.</summary>
    void TakeScreenshot();
    /// <summary>CreateConfiguredServerConnection("GlobalServer_Client", <paramref name="waits"/>) (cdecl); null: none could be made.</summary>
    EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits);
    /// <summary>Not in the original client: a connection is made while the game goes on, whatever the arguments say; <see cref="CreateConnection"/> never waits. Each world says it: with the wrong answer the login gives up before the connection is there.</summary>
    bool ConnectsMeanwhile { get; }
    /// <summary>Not in the original client: what the server has said when the connection failed, with a 0; empty: nothing.</summary>
    ReadOnlySpan<byte> WhyNotConnected { get; }

    // ---- the ticket (EnbSecureTicketFetch) ----

    /// <summary>0076A7B0: who fetches the ticket for a name and a password.</summary>
    IEnbTicketSource Tickets { get; }

    // ---- Next's own ----

    /// <summary><see cref="IEnbShardTask.TutorialCompleted"/>.</summary>
    bool TutorialCompleted { get; set; }
    /// <summary><see cref="IEnbLoginTask.OpenAccountPage"/>.</summary>
    void OpenAccountPage();
    /// <summary>What Next has of its own on the login screen; none: the window of retail alone. Each world says it, for with a silent "none" the ported login had none of it and nobody saw that.</summary>
    IEnbNextLogin? NextLogin { get; }
}

/// <summary>The login (0x1144 bytes, vtable 00B040D4; tsk_login.cpp 007675D0..0076BB81): a task of the kernel from the start of the client, or the end of a session, to the next session. It has the view of the front end with the screen of its mode, the mouse, the connection to the global
/// server and what that says: the galaxies, the five characters, the account. <para>THE PASSWORD (+0x1088) is a copy on the retail heap whose bytes are cleared before it is freed; the ticket (+0xF7C) lies on the stack while it is fetched and sent, and is cleared after it (retail keeps both
/// until the block is freed, and frees them as they are).</para> <para>Retail's log lines are left out, the ticket is one of them. Left out: the trial version (00769360, 0076A7B0), EA's registration (modes 9 to 12), characters made at home (0078D480, 0078DAF0). The quick login (mode 0x12,
/// 0076A370) is dead: its step +0x108C begins at 0 and only the function itself changes it. Not called: 00769D20, 00769E40, 0076AD30. The page thread of the browser links (007CB6F0), which renews EA's key of the session, is left out (<see cref="EnbBrowserLinks"/>). 00BB9654, which
/// this task writes, has no reader.</para> <para>Not as in retail: <see cref="EnbCharacterView.DropScreen"/> comes before the view goes, for the screen's texts cannot be taken off a model that is gone (retail leaks them).</para></summary>
public sealed unsafe class EnbLoginTask : EnbKernelTask, IEnbLoginTask, IEnbShardTask, IEnbAvatarTask, IEnbClassTask, IEnbEndScreenTask, IEnbServerLogin
{
    /// <summary>00B9BA44: tsk_login.cpp.</summary>
    private const uint File = 0x00B9BA44, NoViewText = 0x00B9BA30;
    /// <summary>+0x24 below 0x10 is a screen of the view. 7 logs in with the name and password there are, 8 waits for the characters, 0xF an answer ends the client, 0x10 into the game, 0x11 the end.</summary>
    public const int ModeEndScreen = 0, ModeLogin = 1, ModeCharacters = 2, ModeClass = 3, ModeLooks = 4, ModeName = 5, ModeShip = 6, ModeLogsIn = 7, ModeWaits = 8, ModeError = 0xF, ModeEnters = 0x10, ModeEnd = 0x11;
    public const int Slots = 5;
    private const int Width = 0x140, TicketSize = 0x101;

    private static ReadOnlySpan<byte> Ok => "OK\0"u8;
    private static ReadOnlySpan<byte> OkSmall => "OK_SMALL\0"u8;
    private static ReadOnlySpan<byte> Cancel => "CANCEL\0"u8;
    private static ReadOnlySpan<byte> Html => "HTML\0"u8;
    // 00B9B9D4, 00B9B9D8, 00B9B9DC, 00B9B9E0
    private const string IniFile = "login.ini";
    private static ReadOnlySpan<byte> Section => "LOGIN_DATA"u8;
    private static ReadOnlySpan<byte> NameKey => "Name"u8;
    private static readonly byte[] s_protocol = "-PROTOCOL\0"u8.ToArray(), s_login = "-LOGIN\0"u8.ToArray(), s_password = "-PASSWORD\0"u8.ToArray();

    [InlineArray(Slots)]
    private struct Infos
    {
        private EnbAvatarInfo _first;
    }

    [InlineArray(Slots)]
    private struct Ships
    {
        private EnbShipData _first;
    }

    /// <summary>What of the task holds data of the server, one block on the retail heap.</summary>
    private struct Data
    {
        public EnbSectorJoinData Join38;
        public Infos Infos80;
        public Ships Ships88C;
        public EnbGlobalServerList ServersF6C;
        public EnbLoginAccount Account1098;
    }

    private readonly IEnbLoginWorld _world04;
    private readonly Data* _data;
    private readonly EnbClientAvatarData[] _looks350 = new EnbClientAvatarData[Slots];
    private readonly EnbInterfaceMouse _mouse18;
    private byte* _userName1084, _password1088;
    private bool _destroyed, _asked;
    // Next's own, with ConnectsMeanwhile: LogIn waits for the connection; it has not come, and why is on the screen; the word that it connects is.
    private bool _waitsForServer, _noServer, _saysConnecting;

    /// <summary>+0xC: keys of the task itself; nobody has put one there.</summary>
    public readonly EnbInputDispatcher Dispatcher0C;
    /// <summary>+0x10.</summary>
    public EnbCharacterView? View10 { get; private set; }
    /// <summary>+0x14: another screen comes with the next frame.</summary>
    public bool Changes14 { get; private set; }
    /// <summary>+0x1C: the task is over, another one may have the player's attention.</summary>
    public bool Yields1C { get; private set; }
    /// <summary>+0x1D: the characters of the account have come.</summary>
    public bool Answered1D { get; set; }
    /// <summary>+0x20: 0 no answer, 1 the character is made, 2 refused; +0x1090 why.</summary>
    public int Answer20 { get; set; }
    public int Error1090 { get; set; }
    public int Mode24 { get; set; }
    /// <summary>+0x28: the mode before.</summary>
    public int ModeBefore28 { get; private set; }
    /// <summary>+0x2C, +0x30: the global server; it is there.</summary>
    public EnbConnection* Connection2C { get; private set; }
    public bool Connected30 { get; private set; }
    /// <summary>+0xF78: +0x4C of the galaxy the chosen character lives in.</summary>
    public int SectorF78 { get; private set; }
    /// <summary>+0x1080.</summary>
    public int Slot1080 { get; set; }

    /// <summary>007675D0(mode) (RET 4; raw), with 0076ADD0, the name of the last login.</summary>
    public EnbLoginTask(IEnbLoginWorld world, int mode)
    {
        _world04 = world;
        Mode24 = mode;
        ModeBefore28 = mode;
        _data = EnbRetailHeap.AllocateMemory<Data>();
        EnbSectorJoinData.Construct(&_data->Join38, 0);
        for (int i = 0; i < Slots; i++)
        {
            EnbAvatarInfo.Construct(InfoOf(i));
            _looks350[i] = EnbClientAvatarData.Create(0, null);
            EnbShipData.Construct(ShipOf(i));
        }
        _data->ServersF6C.Construct();
        _data->Account1098.Construct();
        LoadName();
        EnbMousePictures.Acquire();
        if (EnbWWAudio.Engine != null) EnbSoundLibrary.StopAll();
        _mouse18 = new EnbInterfaceMouse(null);
        _mouse18.SetPicture00515120(EnbMousePictures.Arrow);
        MakeView();
        Dispatcher0C = new EnbInputDispatcher();
    }

    /// <summary>vt+0x70 00769D60, and the same in the constructor.</summary>
    private void MakeView()
    {
        if (View10 is not null) return;
        View10 = new EnbCharacterView(this, Mode24);
        View10.SetMode(Mode24);
        _mouse18.SetScene(View10.GetBoundSceneObject() as IEnbSceneClass);
    }

    /// <summary>vt+4 007675A0 -> 00767A20: the view, the pictures of the mouse, the mouse, the keys, the connection, the name and the password, what the server said.</summary>
    public override void Destroy()
    {
        if (_destroyed) return;
        _destroyed = true;
        ForgetTicket();
        if (View10 is { } view)
        {
            view.DropScreen();
            view.ReleaseClientViewRenderResources();
            view.Destroy();
            View10 = null;
        }
        EnbMousePictures.Release();
        _mouse18.Destroy();
        Dispatcher0C.Destroy();
        EnbConnection.Delete(Connection2C);
        Connection2C = null;
        EnbRuntimeHeap.Free(_userName1084);
        _userName1084 = null;
        FreePassword();
        _data->Account1098.Destruct();
        _data->ServersF6C.Destruct();
        foreach (var looks in _looks350) looks.Release();
        EnbRetailHeap.FreeMemory(_data);
    }

    // ---- the kernel's slots ----

    /// <summary>vt+0x28 00767CE0: the task is the current one from now on.</summary>
    public override bool ComeToFront()
    {
        if (View10 is { } view) _mouse18.SetScene(view.GetBoundSceneObject() as IEnbSceneClass);
        Yields1C = false;
        return true;
    }

    /// <summary>vt+0x2C 00767D30: whether another task may be.</summary>
    public override bool LeaveFront() => Yields1C;

    /// <summary>vt+0x44 00767580.</summary>
    public override bool IsKernels => true;

    /// <summary>vt+0x34 00767D70: the time to its next step, in ms: none, but 500 while the window has not the player's attention or cannot draw.</summary>
    public override int Interval => Kernel04 is { Draws0D: true, DeviceReady0E: true } ? 0 : 500;

    /// <summary>vt+0x38 00767DA0, first in a frame: one event through the gadgets of the view; Scroll Lock let go makes a picture of the screen; then the keys of the task, then those of the view. (0042EDB0, which brings
    /// the mouse back into the window, is left out: there is no mouse lock.)</summary>
    public override void BeforeRun()
    {
        if (Mode24 >= ModeEnters) return;
        if (LoginStands && Question34 is not { Open7C: true })
        {
            if (EnbInputHandlers.PeekEvent(out _)) EnbInputHandlers.GetEvent(out _); // it is only looked at
            return;
        }
        if (View10 is not { } view)
        {
            ReportNoView(0xE0);
            return;
        }
        EnbInputEvent e;
        if (view.Gadgets2C is { } gadgets) e = EnbGadget.RunInput(gadgets);
        else if (EnbInputHandlers.PeekEvent(out e)) EnbInputHandlers.GetEvent(out e);
        if (e.Key == 0x91 && (e.Flags & 0x1000) != 0) _world04.TakeScreenshot();
        if (!Dispatcher0C.Dispatch(in e)) view.Dispatcher04.Dispatch(in e);
    }

    /// <summary>vt+0x3C 00767EE0, last in a frame.</summary>
    public override void Render()
    {
        EnbW3DAssetManager.Instance!.Dx8!.SetSyncTime(EnbTimerOrigin.GetMilliseconds());
        if (Mode24 >= ModeEnters) return;
        if (View10 is { } view) view.Render(true);
        else ReportNoView(0x107);
    }

    /// <summary>Next's own, for a login that goes into the game by itself (a group from the login screen): the login window stays as it is until the server has accepted, and then comes the game. In retail an empty room is there meanwhile, and behind it the characters.</summary>
    public bool KeepsLogin { get; set; }

    private bool LoginStands => KeepsLogin && Mode24 is ModeLogsIn or ModeWaits && View10 is { Mode1AC: ModeLogin, Screen1B4: not null };

    /// <summary>vt+0x30 LoginTaskRun 00767F50: the connection, another screen, a connection that is lost, the question of the view, what the mode does, the mouse, the packets. While a question is on the screen the view has two
    /// steps in a frame, as in retail.</summary>
    public override void Run()
    {
        Connect();
        if (Changes14)
        {
            if (View10 is not { } view)
            {
                ReportNoView(0x119);
                return;
            }
            ForgetTicket(); // who asked for it goes
            if (!LoginStands) view.DropScreen();
            if (!LoginStands && Mode24 < ModeEnters)
            {
                view.SetMode(Mode24);
                _mouse18.SetScene(view.GetBoundSceneObject() as IEnbSceneClass);
            }
            Changes14 = false;
        }
        if (Connected30 && Mode24 is not (ModeError or ModeEnd or 9 or 10 or 11) && IsGone())
        {
            // Next's own, with ConnectsMeanwhile: at the login window the next one is made, and who logs in waits for it. The task looks here, right before it would say it: the line can go at any moment, also behind the last look of the host
            // (EnbHostWayBack.Before).
            if (_world04.ConnectsMeanwhile && Mode24 is (ModeLogin or ModeLogsIn)) Disconnect();
            else
            {
                Tell(Ok, "Lost connection to the global server.\0"u8);
                Mode24 = ModeError;
            }
        }
        StepQuestion();
        if (Mode24 is not (ModeLogin or ModeLogsIn)) ForgetTicket();
        if (!StepMode()) return;
        _mouse18.Update();
        ProcessPackets();
    }

    // 00767FFF. Not as in retail in mode 0x10, which says nothing there and waits for good, without a picture and without a key: a server that has gone before it sent the ticket is told as elsewhere. What still lies
    // in the line is read first, for the ticket can be in it, and with the ticket the client needs this server no more.
    private bool IsGone()
    {
        if (Mode24 == ModeEnters && _data->Join38.Id != 0) return false;
        if (Connection2C == null) return true;
        return Mode24 == ModeEnters ? Connection2C->Vt->IsLost(Connection2C) : !Connection2C->Vt->IsConnected(Connection2C);
    }

    /// <summary>00768054..00768180: a page of the browser hides the mouse; an answer lets the question go, and ends the client when that was why it was asked, or when the player will not wait for the connection.</summary>
    private void StepQuestion()
    {
        if (View10 is not { } view || Question34 is not { Open7C: true } question) return;
        view.UpdateView();
        bool page = question is EnbQuestionWindow window && Ascii.EqualsIgnoreCase(window.Name18C, Html[..^1]);
        if (page && !_mouse18.Hidden24 && EnbPopupBrowserWindow.HidesTheMouse) _mouse18.Hide005153B0();
        if (question.TakeAnswer(Ok) != 0 || question.TakeAnswer(OkSmall) != 0)
        {
            question.Close();
            if (Mode24 == ModeError) Mode24 = ModeEnd;
        }
        if (question.TakeAnswer(Cancel) != 0)
        {
            question.Close();
            if (_saysConnecting) SetMode(ModeLogin, false); // he does not wait any longer; retail's client ends with that
            else if (Mode24 == ModeLogin) Mode24 = ModeEnd;
            _saysConnecting = false;
        }
        if (question.TakeAnswer(Html) != 0)
        {
            question.Close();
            if (_mouse18.Hidden24) _mouse18.Restore00515400();
            if (Mode24 == ModeError) Mode24 = ModeEnd;
        }
    }

    // 00768188..007681F5. False: there is no view for the mode, which ends the frame.
    private bool StepMode()
    {
        switch (Mode24)
        {
            case >= ModeEndScreen and <= ModeShip or 9 or 10 or 11 or 13:
                return StepView(0x16D);
            case ModeLogsIn:
                if (!Connected30 && !_world04.ConnectsMeanwhile || LogIn() is not { } refused) View10?.UpdateView();
                else SetMode(refused ? ModeLogin : ModeWaits, false);
                break;
            case ModeWaits:
                if (!Answered1D) return StepView(0x187);
                Answered1D = false;
                SetMode(ModeCharacters, false);
                break;
            case ModeEnters:
                StartSession();
                break;
            case ModeEnd:
                Yields1C = true;
                if (Kernel04 is { } kernel) kernel.Ends0C = true;
                break;
        }
        return true;
    }

    private bool StepView(int line)
    {
        if (View10 is { } view)
        {
            view.UpdateView();
            return true;
        }
        ReportNoView(line);
        return false;
    }

    private static void ReportNoView(int line) => EnbRetailReport.ReportFailIfTriggered(NoViewText, File, line);

    // ---- the screens ----

    /// <summary>The table 00679418 of 00679160. To 0, the last screen of the client, only <see cref="GoBack"/> from the login leads, and no window asks for that. Left out: 9 to 12, EA's
    /// registration.</summary>
    public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => mode switch
    {
        ModeEndScreen => MakeEndScreen(view, scene),
        ModeLogin => _world04.NextLogin is { } own ? new EnbNextLoginInterface(view, scene, this, own) : new EnbLoginInterface(view, scene, this),
        ModeCharacters => new EnbAvatarInterface(view, scene, this),
        ModeClass => new EnbClassInterface(view, scene, this),
        ModeLooks => new EnbAvatarCustomiseInterface(view, scene, this),
        ModeName => new EnbShardInterface(view, scene, this),
        ModeShip => new EnbShipCreationInterface(view, scene, this, modeBefore == ModeName),
        _ => null,
    };

    // The first case of 00679160: the layer of the interface, as the other windows make it for themselves.
    private static EnbEndScreen MakeEndScreen(EnbCharacterView view, IEnbSceneClass scene)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        try { return new EnbEndScreen(view, in layer); }
        finally { layer.Release(); }
    }

    /// <summary>vt+0x60 LoginTaskSetState 007694D0(mode, always) (RET 8): not when the player is on his way into the game or out.</summary>
    public void SetMode(int mode, bool always)
    {
        if (Mode24 >= ModeEnters && !always) return;
        Changes14 = true;
        Mode24 = mode;
    }

    public void SetMode(int mode) => SetMode(mode, false);

    /// <summary>vt+0x54 00769500: from the login to the characters; from a free place to the class, the looks, the ship and the name; from there, and from a character that has no galaxy yet, into the game. A character that lives in
    /// one goes in by <see cref="Enter"/>, so here it is asserted (line 0x29D).</summary>
    public void GoNext()
    {
        if (Mode24 >= ModeEnters) return;
        ModeBefore28 = Mode24;
        switch (Mode24)
        {
            case ModeEndScreen or ModeLogsIn or ModeWaits or 9 or 10 or 11:
                Mode24 = ModeLogin;
                break;
            case ModeLogin:
                Mode24 = ModeCharacters;
                break;
            case ModeCharacters:
                if (!HasCharacter(Slot1080))
                {
                    Mode24 = ModeClass;
                    break;
                }
                if (GalaxyOf(Slot1080) >= 0) EnbRetailReport.ReportAssertionFailure(0x00B9BD38, File, 0x29D);
                Mode24 = ModeName;
                break;
            case ModeShip:
                Mode24 = ModeName;
                break;
            case ModeClass:
                Mode24 = ModeLooks;
                break;
            case ModeLooks:
                Mode24 = ModeShip;
                break;
            case ModeName:
                Enter();
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B9BCC4, File, 0x2C0);
                break;
        }
        Changes14 = true;
    }

    /// <summary>vt+0x58 00769680: the other way; from the first screen it ends the client.</summary>
    public void GoBack()
    {
        if (Mode24 is >= ModeEnters or 9 or 10 or 11) return;
        ModeBefore28 = Mode24;
        Changes14 = true;
        switch (Mode24)
        {
            case ModeEndScreen:
                Mode24 = ModeEnd;
                break;
            case ModeLogin:
                Mode24 = ModeEndScreen;
                break;
            case ModeCharacters or ModeLogsIn or ModeWaits:
                Mode24 = ModeLogin;
                break;
            case ModeClass:
                Mode24 = ModeCharacters;
                break;
            case ModeLooks:
                Mode24 = ModeClass;
                break;
            case ModeName:
                Mode24 = ModeShip;
                break;
            case ModeShip:
                Mode24 = ModeLooks;
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B9BD58, File, 0x2FA);
                break;
        }
    }

    /// <summary>vt+0x6C 00769360: the player has said that he wants to leave.</summary>
    public void Quit() => Mode24 = ModeEnd;

    /// <summary>007693E0, from the last screen of the client.</summary>
    public void End() => Mode24 = ModeEnd;

    public IEnbInterfaceMouse? Mouse18 => _mouse18;

    public IEnbViewQuestion? Question34 => View10?.Object34 as IEnbViewQuestion;

    // 00769820, 00769870 and written out in many places: what is on the screen goes, and that is said.
    private void Tell(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text)
    {
        if (Question34 is not { } question) return;
        question.Close();
        question.Ask(kind, text, Width);
        _saysConnecting = false;
    }

    // ---- the global server ----

    /// <summary>vt+0x64 007698E0, in each frame until it is there: with "-PROTOCOL UDP" or "-PROTOCOL TCP" the connection is made without waiting for it, and the player can give up; without one of them the making of it waits. When
    /// it is there the server gets the client's version; when it cannot be, that is said and the client ends. True: a connection is on its way, or has just come.</summary>
    public bool Connect()
    {
        if (Connected30 || Mode24 is ModeEnters or ModeError or ModeEnd or ModeEndScreen) return false;
        var arguments = new EnbCommandLineIterator();
        arguments.Reset(0, 0);
        var protocol = arguments.FindValue(s_protocol);
        if (!_world04.ConnectsMeanwhile && !Ascii.EqualsIgnoreCase(protocol, "UDP"u8) && !Ascii.EqualsIgnoreCase(protocol, "TCP"u8))
        {
            if (Connection2C != null && Connection2C->Vt->IsLost(Connection2C))
            {
                EnbConnection.Delete(Connection2C);
                Connection2C = null;
            }
            if (Connection2C != null) return true;
            Connection2C = _world04.CreateConnection("GlobalServer_Client\0"u8, true);
            if (Connection2C == null) EnbRetailReport.ReportAssertionFailure(0x00B9BE54, File, 0x37E);
            if (Connection2C != null && Connection2C->Vt->IsConnected(Connection2C))
            {
                Connected30 = true;
                EnbLoginSends.Version(Connection2C);
                return true;
            }
            Tell(Ok, "Couldn't connect to the server, try again later.\0"u8);
            Mode24 = ModeError;
            return false;
        }

        if (Connection2C == null)
        {
            Connection2C = _world04.CreateConnection("GlobalServer_Client\0"u8, false);
            if (Connection2C == null)
            {
                // Retail asserts it and then reads through the null.
                EnbRetailReport.ReportAssertionFailure(0x00B9BE54, File, 0x349);
                Tell(Ok, "Couldn't connect to the server, try again later.\0"u8);
                Mode24 = ModeError;
                return false;
            }
            if (!_world04.ConnectsMeanwhile) Tell(Cancel, Connecting);
        }
        if (Connection2C->Vt->IsConnected(Connection2C))
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x369);
            Question34?.Close();
            Connected30 = true;
            return false;
        }
        if (!Connection2C->Vt->Connect(Connection2C, false)) return true;
        if (Connection2C->Vt->IsConnected(Connection2C))
        {
            // What else he is told stays until he has read it: the login window is made anew behind a refused password, and connects again.
            if (_saysConnecting || !_world04.ConnectsMeanwhile) Question34?.Close();
            _saysConnecting = false;
            Connected30 = true;
            EnbLoginSends.Version(Connection2C);
            return true;
        }
        if (_world04.ConnectsMeanwhile)
        {
            // Who only looks at the login window hears nothing, and the next connection is made; who logs in is told, and can do it again.
            Disconnect();
            if (!_waitsForServer) return false;
            var why = _world04.WhyNotConnected;
            Tell(OkSmall, why.IsEmpty ? Unreachable : why);
            _noServer = true;
            return false;
        }
        Tell(Ok, Failed);
        Mode24 = ModeError;
        return false;
    }

    private static ReadOnlySpan<byte> Connecting => "Connecting to server...\0"u8;
    // Not in the original client: it says what he can do.
    private static ReadOnlySpan<byte> Unreachable => "Unable to reach the server. Please check your connection and try again shortly.\0"u8;
    private static ReadOnlySpan<byte> Failed => "Connection to the global server failed.\0"u8;

    void IEnbLoginTask.Connect() => Connect();

    /// <summary>00769CE0: only the login window does it, when it is made.</summary>
    public void Disconnect()
    {
        if (Connection2C == null) return;
        Connection2C->Vt->Disconnect(Connection2C);
        EnbConnection.Delete(Connection2C);
        Connection2C = null;
        Connected30 = false;
    }

    /// <summary>vt+0x68 007683A0: all packets that have come.</summary>
    private void ProcessPackets()
    {
        while (Connection2C != null)
        {
            var packet = Connection2C->Vt->Receive(Connection2C);
            if (packet == null) return;
            try { packet->Vt->ProcessPacket(packet, this); }
            finally { EnbPacket.Delete(packet); }
        }
    }

    // ---- the name and the password ----

    /// <summary>What stands in the box of the name when there was no last login.</summary>
    internal static ReadOnlySpan<byte> NoName => "Click to enter name\0"u8;

    /// <summary>0076ADD0: the name of the last login, from login.ini, else what stands in the box; no password. Both can stand in the command line, "-LOGIN name" and "-PASSWORD password": never report an argument.</summary>
    private void LoadName()
    {
        Span<byte> name = stackalloc byte[0x100];
        name.Clear();
        NoName.CopyTo(name);
        using var ini = new EnbIniClass();
        if (ini.LoadFile(EnbGameFiles.Factory, IniFile)) ini.GetString(Section, NameKey, NoName, name);
        fixed (byte* p = name) SetUserName(p);
        byte none = 0;
        SetPassword(&none);
        var arguments = new EnbCommandLineIterator();
        arguments.Reset(0, 0);
        var value = arguments.FindValue(s_login);
        if (!value.IsEmpty)
            fixed (byte* p = value) SetUserName(p); // an argument ends with its 0
        value = arguments.FindValue(s_password);
        if (!value.IsEmpty)
            fixed (byte* p = value) SetPassword(p);
    }

    public byte* UserName1084 => _userName1084;
    /// <summary>For the store of the secrets of this PC alone, when the login has succeeded and the player wants that; never into a report.</summary>
    internal byte* Password1088 => _password1088;

    /// <summary>LoginTaskSetUsername 007697A0(name) (RET 4).</summary>
    public void SetUserName(byte* name)
    {
        EnbRuntimeHeap.Free(_userName1084);
        _userName1084 = null;
        _userName1084 = EnbRuntimeHeap.StrDup(name);
    }

    /// <summary>LoginTaskSetPassword 007697E0(password) (RET 4).</summary>
    public void SetPassword(byte* password)
    {
        FreePassword();
        _password1088 = EnbRuntimeHeap.StrDup(password);
    }

    private void FreePassword()
    {
        if (_password1088 != null) new Span<byte>(_password1088, EnbStringEditor.StrLen(_password1088)).Clear();
        EnbRuntimeHeap.Free(_password1088);
        _password1088 = null;
    }

    /// <summary>vt+0x4C 00768B00, with the end of 0076A7B0: the ticket for the name and the password goes to the global server, and the name into login.ini. True: refused, and it is said why; the server's own answer comes later,
    /// as a packet. Null: the ticket is on its way. Not as in retail, whose game stands still until AuthLogin.dll has its answer; here the view goes on.</summary>
    public bool? LogIn()
    {
        // Next's own; retail asks the server.
        if (_world04.NextLogin is not null && (_userName1084 == null || *_userName1084 == 0 || _password1088 == null || *_password1088 == 0))
        {
            Tell(OkSmall, "Please enter your login name and password.\0"u8);
            return true;
        }

        if (_world04.ConnectsMeanwhile && !Connected30)
        {
            // First the connection, then the name and the password: they go nowhere without it.
            _waitsForServer = !_noServer;
            _noServer = false;
            if (!_waitsForServer) return true;
            if (!KeepsLogin && Question34 is { Open7C: false }) // a login that goes on by itself has nothing to be pressed
            {
                Tell(Cancel, Connecting);
                _saysConnecting = true;
            }
            return null;
        }
        _waitsForServer = _noServer = false;
        if (!_asked) _world04.Tickets.Ask(_userName1084, _password1088);
        _asked = true;
        Span<byte> ticket = stackalloc byte[TicketSize], why = stackalloc byte[0x200];
        ticket.Clear();
        why.Clear();
        try
        {
            var state = _world04.Tickets.Take(ticket, why);
            if (state == EnbTicketState.Waits) return null;
            _asked = false;
            if (state == EnbTicketState.Refused)
            {
                Question34?.Close();
                why[^1] = 0;
                if (why[0] != 0) Tell(OkSmall, why);
                return true;
            }
            ticket[^1] = 0;
            if (Connection2C == null) return true;
            fixed (byte* p = ticket, second = "123456\0"u8) EnbLoginSends.Ticket(Connection2C, p, second);
        }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(ticket); }
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, IniFile);
        ini.PutString(Section, NameKey, EnbGadget.TextOf(_userName1084));
        if (EnbIniClass.WritingFiles is { } writing) ini.Save(writing, IniFile);
        return false;
    }

    // The player or the server has gone while the ticket was on its way.
    private void ForgetTicket()
    {
        if (_asked) _world04.Tickets.Forget();
        _asked = _waitsForServer = _noServer = false;
    }

    // ---- the characters ----

    /// <summary>vt+0x48 007689E0(looks, ship, server, without the tutorial) (RET 0x10): asks for a character in the chosen slot. A server below 0 is the first one; without any it is reported (line 0x1E1).</summary>
    public void Create(EnbClientAvatarData looks, EnbShipData* ship, int server, bool skipsTutorial)
    {
        if (Connection2C == null) return;
        if (_data->ServersF6C.Count == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9BB6C, File, 0x1E1);
            return;
        }
        if (server < 0) server = _data->ServersF6C.Head->Next->Server.Field48;
        EnbLoginSends.Create(Connection2C, server, Slot1080, _userName1084, looks, ship, skipsTutorial);
    }

    /// <summary>vt+0x50 007683F0: the character of the slot goes, and its place is as new. One that lives in no galaxy yet is not the server's (such a one was made at home): nothing is sent, and the list is there at once.</summary>
    public void Delete()
    {
        if (!HasCharacter(Slot1080)) return;
        if (GalaxyOf(Slot1080) < 0) Answered1D = true;
        else if (Connection2C != null) EnbLoginSends.Delete(Connection2C, Slot1080); // retail does not ask
        EnbAvatarInfo.Construct(InfoOf(Slot1080));
        var none = EnbClientAvatarData.Create(0, null);
        EnbClientAvatarData.CopyInto(none, LooksOf(Slot1080));
        none.Release();
        EnbShipData.Construct(ShipOf(Slot1080));
    }

    /// <summary>vt+0x5C 00769400, with 007692A0: asks for the way into the galaxy the character lives in; when that is in no list the player is told, and stays.</summary>
    public void Enter()
    {
        var head = _data->ServersF6C.Head;
        for (var node = head->Next; node != head; node = node->Next)
            if (node->Server.Field48 == GalaxyOf(Slot1080)) SectorF78 = node->Server.Field4C;
        if (SectorF78 == 0)
        {
            Tell(Ok, "The galaxy this character resides on is currently unavailable.  Please try again later.\0"u8);
            return;
        }
        if (Connection2C != null) EnbLoginSends.Enter(Connection2C, Slot1080);
        Mode24 = ModeEnters;
    }

    /// <summary>CompleteLoginTaskAndCreateClientSession 00769E70, when the ticket for the sector's server has come (0x6F): the client knows the server's day, and the session begins.</summary>
    private void StartSession()
    {
        if (_data->Join38.Id == 0) return;
        EnbClientDateWindow.Instance().SetTime((int)_data->Account1098.ServerTime1130);
        Yields1C = true;
        EnbKernelTask session;
        fixed (byte* noName = "LoginName\0"u8)
        fixed (byte* noPassword = "Password\0"u8)
            session = _world04.MakeSession(_userName1084 != null ? _userName1084 : noName, _password1088 != null ? _password1088 : noPassword, &_data->Join38, &_data->Account1098.Text10D0, SectorF78);
        if (Kernel04 is not { } kernel) return;
        kernel.Add(session);
        kernel.BringToFront(session);
        kernel.Remove(this);        // it goes when its turn is over
        EnbSplashScreen.Show(true); // 0076A137
    }

    /// <summary>00766C35..00766D0D, for the game that is over (<see cref="IEnbGameTaskWorld.MakeLogin"/>): a new login with that name and password. <paramref name="again"/>: it asks for the characters at once, when a connection to the
    /// global server is on its way; else it shows its first screen.</summary>
    public static EnbLoginTask MakeAgain(IEnbLoginWorld world, byte* name, byte* password, bool again)
    {
        var task = new EnbLoginTask(world, again ? ModeLogsIn : ModeLogin);
        task.SetUserName(name);
        task.SetPassword(password);
        if (again) task.SetMode(task.Connect() || world.ConnectsMeanwhile ? ModeLogsIn : ModeLogin, false);
        return task;
    }

    // ---- what the screens and the packets read and write ----

    public EnbSectorJoinData* Join38 => &_data->Join38;
    public EnbAvatarInfo* InfoOf(int slot) => (EnbAvatarInfo*)&_data->Infos80 + Checked(slot);
    public EnbShipData* ShipOf(int slot) => (EnbShipData*)&_data->Ships88C + Checked(slot);
    public EnbClientAvatarData LooksOf(int slot) => _looks350[slot];
    public EnbGlobalServerList* ServersF6C => &_data->ServersF6C;
    public EnbGlobalServerNode* Servers => _data->ServersF6C.Head;
    public EnbLoginAccount* Account1098 => &_data->Account1098;

    private static int Checked(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)slot, (uint)Slots, nameof(slot));
        return slot;
    }

    public bool HasCharacter(int slot) => InfoOf(slot)->Field18 != 0;
    public int GalaxyOf(int slot) => (int)InfoOf(slot)->Field10;

    public int LevelOf(int slot)
    {
        var info = InfoOf(slot);
        return (int)(info->Fields28[2] + info->Fields28[3] + info->Fields28[4]);
    }

    public ReadOnlySpan<byte> LocationOf(int slot) => new(InfoOf(slot)->Bytes3C, 0x51);
    public int ServerTime1130 => (int)_data->Account1098.ServerTime1130;
    public ReadOnlySpan<byte> EndsOn1100 => _data->Account1098.EndsOn1100.Span;

    /// <summary>+0x1B4 of the view, vt+0x78(packet): the screen takes the refusal itself.</summary>
    public bool ScreenTakes(EnbGlobalErrorPacket* packet) => View10?.Screen1B4?.Slot78(packet) == true;

    public bool TutorialCompleted
    {
        get => _world04.TutorialCompleted;
        set => _world04.TutorialCompleted = value;
    }

    public void OpenAccountPage() => _world04.OpenAccountPage();
}
