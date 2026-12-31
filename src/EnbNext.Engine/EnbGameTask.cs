using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the game task asks of what is around it. No member has a default: whoever makes the task gives each of them.</summary>
public unsafe interface IEnbGameTaskWorld
{
    /// <summary>CreateConnectionFromIpv4Address 00821400(address, port, 1, 1); the address and the port are in network order. It is the caller's.</summary>
    EnbConnection* ConnectTo(uint address, ushort port);
    /// <summary>The connection to the master server (007668E0): to that address with the port of network.ini ("MasterServer", "Port", else 3801), or, for 0, CreateConfiguredServerConnection 00821000("MasterServer", 1); null: none could be
    /// made.</summary>
    EnbConnection* ConnectToMaster(uint address);
    /// <summary>ClientOptionsLoadFromIni 007F84F0(avatar, client): the options of that character.</summary>
    EnbOptionsManager LoadOptions(long avatar);
    /// <summary>ClientOptionsSaveToIni 007F8EF0; then they are the task's no more.</summary>
    void SaveOptions(EnbOptionsManager options);
    /// <summary>Not in the original client: the client of the session is about to give its parts back (its vt+4): what Next has plugged into it goes first.</summary>
    void SessionEnds(EnbSClient client);
    /// <summary>The login task (007675D0) with the name and the password, both C texts, which it copies: 1 shows its first screen; <paramref name="again"/>: back to the characters (7) when its connection to the global server is on its way (its vt+0x64), else that screen too (00766BD0, case 2).
    /// <see cref="EnbLoginTask.MakeAgain"/>. Null: none, and the client ends. The password goes into no text and no report.</summary>
    EnbKernelTask? MakeLogin(byte* name, byte* password, bool again);
    /// <summary>0082E1D0: how many connections there still are.</summary>
    int Connections { get; }
    /// <summary>GetLocalEpochTimeSeconds.</summary>
    long Seconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    /// <summary>Not in retail: what is still to be sent goes behind the end of the client, so the task does not wait for it. The client itself holds the connection to the sector, so in retail it is always the whole time, with a picture that stands still.</summary>
    bool EndsAtOnce => false;
}

/// <summary>The game (0xA8 bytes, vtable 00B03FF4; tasks/tsk_game.cpp): a task of the kernel from the login to the end of the session. It has the sclient and brings it from server to server: it asks the master server where the sector is (0x35),
/// waits for the answer (0x36), gives the sclient the connection to that sector's server, and does the same again when the sclient has been handed off (0x3A). <para>Left out: retail's log lines; the trial version; the key of the session for the
/// pages of the browser (007CB6F0), and with it the text +0x58.</para> <para>The name (+0x80) and the password (+0x90) are copies on the retail heap; the password's bytes are cleared before it is freed.</para></summary>
public sealed unsafe class EnbGameTask : EnbKernelTask, IEnbRedirectClient, IEnbSClientTask
{
    IEnbBackLinked? IEnbSClientTask.Owner04 => Kernel04;

    /// <summary>00B9B7B0: tsk_game.cpp.</summary>
    private const uint File = 0x00B9B7B0, False = 0x00B6F5E0, IsJoin = 0x00B9B858, IsWaiting = 0x00B9B940, IsSector = 0x00B9B974, HasMaster = 0x00B9B870, HasNoMaster = 0x00B9B920, HasClient = 0x00B80D74, NoResult = 0x00B6E944,
        FewRedirects = 0x00B9B9B4;

    /// <summary>+0x68.</summary>
    public enum Mode
    {
        /// <summary>0: the master server is asked.</summary>
        Join = 0,
        /// <summary>1: it has not answered yet.</summary>
        WaitForRedirect = 1,
        /// <summary>2: the sclient has its server.</summary>
        Sector = 2,
        /// <summary>3: the session is over, and what is still to be sent has five seconds.</summary>
        End = 3,
    }

    private static readonly byte[] s_gmName = "-GM_NAME\0"u8.ToArray();       // 00B9B968
    private readonly IEnbGameTaskWorld _world;
    // +0x10: on the heap, for the packets read it there.
    private readonly EnbSectorJoinData* _join10;
    private byte* _name80, _password90;
    private long _endsAtA0;
    private bool _logsInAgain;

    /// <summary>+0x68.</summary>
    public Mode Mode68 { get; private set; }
    /// <summary>+0x6C: how often the master server was asked since a sector's server took the client.</summary>
    public int Redirects6C { get; private set; }
    /// <summary>+0x70: the connection to the master server, or null.</summary>
    public EnbConnection* Master70 { get; private set; }
    /// <summary>+0x74: the address of the master server the login gave, or 0.</summary>
    public uint MasterAddress74 { get; private set; }
    /// <summary>+0x78.</summary>
    public EnbSClient? Client78 { get; private set; }

    /// <summary>00765F80(name, password), both C texts.</summary>
    public EnbGameTask(IEnbGameTaskWorld world, byte* name, byte* password)
    {
        _world = world;
        _join10 = EnbRetailHeap.AllocateMemory<EnbSectorJoinData>();
        EnbSectorJoinData.Construct(_join10, 0);
        _name80 = Copy(name);
        _password90 = Copy(password);
    }

    private static byte* Copy(byte* text)
    {
        int length = 0;
        if (text != null) while (text[length] != 0) length++;
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)length + 1);
        new ReadOnlySpan<byte>(text, length).CopyTo(new Span<byte>(copy, length));
        copy[length] = 0;
        return copy;
    }

    /// <summary>00766350(kernel, join, text, address) (RET 0x10): the sclient as it makes itself, with the options of its character and the fonts and the sound they say; then the master server is asked.</summary>
    public void Start(EnbSectorJoinData* join, uint masterAddress)
    {
        var client = MakeClient();
        Client78 = client;
        client.Join12D8 = *join;
        client.AvatarId = (long)join->Id;
        *_join10 = *join;
        client.Options = _world.LoadOptions((long)join->Id);
        EnbTextStyleManager.Options = client.Options;
        EnbTextStyleManager.Instance?.ReadFontOptions();
        if (EnbWWAudio.Engine != null) EnbSoundLibrary.SetVolumes(client.Options);
        client.MakeParts();
        MasterAddress74 = masterAddress;
        SetMode(Mode.Join);
    }

    // SClientCtor 007405E0. 007262FC to 0072636A of its base make the connection that takes everything and does nothing, which it has until a sector's server has been named.
    private EnbSClient MakeClient() => new(this) { Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing()) };

    /// <summary>007661C0: the connection to the master server, the options into their file, the sclient, the texts.</summary>
    public override void Destroy()
    {
        DropMaster();
        if (Client78 is { } client)
        {
            Client78 = null;
            var options = client.Options;
            if (client.Connection1124 != null) EnbConnection.Delete(&client.Connection1124->Base.Base);
            client.Connection1124 = null;
            client.Destroy();
            if (options != null) _world.SaveOptions(options);
        }
        if (_password90 == null) return;
        for (byte* p = _password90; *p != 0; p++) *p = 0;
        EnbRetailHeap.FreeMemory(_password90);
        EnbRetailHeap.FreeMemory(_name80);
        EnbRetailHeap.FreeMemory(_join10);
        _password90 = _name80 = null;
    }

    private void DropMaster()
    {
        if (Master70 != null) EnbConnection.Delete(Master70);
        Master70 = null;
    }

    /// <summary>007665A0 (raw): the pages of the browser are for this character.</summary>
    public override bool ComeToFront()
    {
        IEnbBrowserLinks.Instance?.SetCharacter((long)_join10->Id);
        return true;
    }

    /// <summary>007665F0 (raw).</summary>
    public override bool LeaveFront()
    {
        IEnbBrowserLinks.Instance?.SetCharacter(0);
        return true;
    }

    /// <summary>00766170.</summary>
    public override bool IsKernels => true;

    /// <summary>007671E0: at once while there are pictures, else twice a second.</summary>
    public override int Interval => Kernel04 is { Draws0D: true, DeviceReady0E: true } ? 0 : 500;

    /// <summary>Next's own ("/reconnect"): its next turn is the way back to the characters (00766BD0, case 2), whatever the server says or does not say. Not in the middle of a frame of the sclient, where a command is typed.</summary>
    public void LogInAgain() => _logsInAgain = true;

    /// <summary>00766630.</summary>
    public override void Run()
    {
        if (_logsInAgain)
        {
            ToLogin(true);
            return;
        }
        switch (Mode68)
        {
            case Mode.Join: Join(); break;
            case Mode.WaitForRedirect: WaitForRedirect(); break;
            case Mode.Sector: RunSector(); break;
            case Mode.End:
                if (!_world.EndsAtOnce && _endsAtA0 >= _world.Seconds && _world.Connections != 0) break;
                var kernel = Kernel04!;
                kernel.Remove(this);
                if (kernel.Front04 == null) kernel.Ends0C = true;
                break;
            default: EnbRetailReport.ReportAssertionFailure(False, File, 0x8F); break;
        }
    }

    /// <summary>00766F10: the picture of the sclient while it has a server, or the loading map.</summary>
    public override void Render()
    {
        if (Client78 is not { } client) EnbRetailReport.ReportAssertionFailure(HasClient, File, 0x148);
        else if (Mode68 == Mode.Sector || client.LoadingView is { Byte68: true }) client.UpdatePicture();
    }

    /// <summary>00766F80: what the sclient has made goes (its vt+4).</summary>
    public override bool Shutdown()
    {
        if (Client78 is not { } client) EnbRetailReport.ReportAssertionFailure(HasClient, File, 0x151);
        else
        {
            _world.SessionEnds(client);
            client.ReleaseParts();
        }
        return true;
    }

    /// <summary>007667F0: the master server is asked; a connection that was lost is made again.</summary>
    private void Join()
    {
        if (Mode68 != Mode.Join) EnbRetailReport.ReportAssertionFailure(IsJoin, File, 0x99);
        if (Master70 != null && Master70->Vt->IsLost(Master70)) DropMaster();
        if (Master70 == null) ConnectToMaster();
        // Without a connection retail reads through the null.
        if (Master70 != null)
        {
            EnbMasterJoinPacket packet;
            EnbMasterJoinPacket.Construct(&packet, _join10);
            Master70->Vt->SendPacket(Master70, &packet.Base);
            EnbMasterJoinPacket.Destruct(&packet);
        }
        SetMode(Mode.WaitForRedirect);
    }

    // 007668E0
    private void ConnectToMaster()
    {
        if (Master70 != null) EnbRetailReport.ReportAssertionFailure(HasNoMaster, File, 0xB2);
        Master70 = _world.ConnectToMaster(MasterAddress74);
        if (Master70 == null) EnbRetailReport.ReportAssertionFailure(HasMaster, File, 0xC5);
    }

    /// <summary>007669F0: the picture, then one packet of the master server. When its connection is lost it is asked again.</summary>
    private void WaitForRedirect()
    {
        if (Mode68 != Mode.WaitForRedirect) EnbRetailReport.ReportAssertionFailure(IsWaiting, File, 0xCF);
        Client78?.UpdatePicture();
        if (Master70 != null && !Master70->Vt->IsLost(Master70))
        {
            var packet = Master70->Vt->Receive(Master70);
            if (packet != null)
            {
                try { packet->Vt->ProcessPacket(packet, this); }
                finally { EnbPacket.Delete(packet); }
            }
            if (!Master70->Vt->IsLost(Master70)) return;
            // It is lost with this packet, which may have been the answer.
            DropMaster();
            return;
        }
        SetMode(Mode.Join);
        Join();
    }

    /// <summary>SClientApplySectorServerRedirect 00766AB0(address, port) with 00727F00, from packet 0x36: the sclient has the connection to that server, and shows what it joins with.</summary>
    public void ApplyRedirect(uint address, ushort port)
    {
        if (Mode68 != Mode.WaitForRedirect) EnbRetailReport.ReportAssertionFailure(IsWaiting, File, 0xEE);
        var client = Client78!;
        var connection = EnbPacketCacheConnection.Create((EnbConnection*)EnbTrafficMeterConnection.Create(_world.ConnectTo(address, port)));
        if (client.Connection1124 != null) EnbConnection.Delete(&client.Connection1124->Base.Base);
        client.Connection1124 = connection;
        var arguments = new EnbCommandLineIterator();
        arguments.Reset(0, 0);
        fixed (byte* master = arguments.NextArgMatch(s_gmName))         // the whole argument, as in retail
        {
            EnbSectorJoinPacket packet;
            EnbSectorJoinPacket.Construct(&packet, _join10, master, 0);
            client.SendPacket(&packet.Base);        // 00728150
            EnbSectorJoinPacket.Destruct(&packet);
        }
        SetMode(Mode.Sector);
    }

    /// <summary>00766BD0: the frame of the sclient, and what it ends with. 1: to the login; 2: to the characters; 3: the client ends; 4: the next sector.</summary>
    private void RunSector()
    {
        if (Mode68 != Mode.Sector) EnbRetailReport.ReportAssertionFailure(IsSector, File, 0x107);
        if (Client78 is not { } client)
        {
            EnbRetailReport.ReportAssertionFailure(HasClient, File, 0x108);
            return;
        }
        switch (client.RunFrame(EnbTimerOrigin.GetMilliseconds(), Kernel04?.Front04 == this))      // 00443020
        {
            case EnbSClient.FrameResult.GoOn: break;
            case EnbSClient.FrameResult.End: ToLogin(false); break;
            case EnbSClient.FrameResult.End2: ToLogin(true); break;
            case EnbSClient.FrameResult.End3:
                Mode68 = Mode.End;
                _endsAtA0 = _world.Seconds + 5;
                break;
            case EnbSClient.FrameResult.NextSector:     // 00766D6C..00766DB6
                *_join10 = client.Join12D8;
                SetMode(Mode.Join);
                break;
            default: EnbRetailReport.ReportAssertionFailure(NoResult, File, 0x141); break;
        }
    }

    // The task leaves the kernel, which ends it when its turn is over, and the login comes.
    private void ToLogin(bool again)
    {
        var kernel = Kernel04!;
        kernel.Remove(this);
        if (_world.MakeLogin(_name80, _password90, again) is not { } login)
        {
            kernel.Ends0C = true;
            return;
        }
        kernel.Add(login);
        kernel.BringToFront(login);
    }

    /// <summary>007670A0: the mode; the 51st time in a row that the master server is asked (asserted, line 0x185) ends the session at the login.</summary>
    private void SetMode(Mode mode)
    {
        Mode68 = mode;
        if (mode == Mode.Sector) Redirects6C = 0;
        else if (mode == Mode.WaitForRedirect && ++Redirects6C > 50)
        {
            EnbRetailReport.ReportAssertionFailure(FewRedirects, File, 0x185);
            ToLogin(false);
        }
    }
}
