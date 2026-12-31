using EnbNext.Engine.Packets;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the login and the game ask of what is around them: the network of the host, the options, the pictures of the screen; and they make each other (00769E70, 00766BD0).</summary>
public sealed unsafe class EnbClientWorld(EnbHostNetwork network) : IEnbLoginWorld, IEnbGameTaskWorld
{
    /// <summary>The player has seen the tutorial; what changes it keeps it.</summary>
    public Func<bool>? HasDoneTutorial { get; init; }
    public Action<bool>? KeepTutorial { get; init; }
    /// <summary>The page of the account, in the browser of the player.</summary>
    public Action? AccountPage { get; init; }
    /// <summary>A login was made, before its first turn.</summary>
    public Action<EnbLoginTask>? LoginMade { get; init; }
    /// <summary>What Next has of its own on the login screen; null: nothing.</summary>
    public required IEnbNextLogin? NextLogin { get; init; }
    /// <summary>A session begins: its client has all its parts, and no turn yet. What throws here costs that, not the session.</summary>
    public Action<EnbSClient>? SessionMade { get; init; }
    /// <summary>A session ends: its client is still whole.</summary>
    public Action<EnbSClient>? SessionEnds { get; init; }
    public Action<string, Exception>? Failed { get; init; }

    /// <summary>What a thread of the network may know of the ship.</summary>
    public EnbShipPlaceBoard Ship { get; } = new();

    // ---- the login

    public IEnbTicketSource Tickets => network.Tickets;

    /// <summary>True with every network the program can make.</summary>
    public bool ConnectsMeanwhile => true;

    /// <summary>What the server said (it is still starting, another version is needed) when there was no connection.</summary>
    public ReadOnlySpan<byte> WhyNotConnected => network.WhyNotConnected is { Length: > 0 } why ? System.Text.Encoding.Latin1.GetBytes(why + "\0") : default;

    /// <summary>CreateConfiguredServerConnection 00821000; the login asks for "GlobalServer_Client" only.</summary>
    public EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits) => network.ConnectToGlobal();

    /// <summary>The login of the start (0076BDB0) with its mode; with a name, one behind another.</summary>
    public EnbLoginTask MakeLogin(int mode, byte* name = null)
    {
        var login = new EnbLoginTask(this, mode);
        if (name != null) login.SetUserName(name);
        return Told(login);
    }

    // Every login there is comes through here.
    private EnbLoginTask Told(EnbLoginTask login)
    {
        Tell("login", () => LoginMade?.Invoke(login));
        return login;
    }

    public EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector)
    {
        var game = new EnbGameTask(this, name, password);
        try
        {
            game.Start(join, (uint)sector);
        }
        catch
        {
            // The login tries it again with its next turn: nothing of this one may stay.
            try { game.Shutdown(); }
            finally { game.Destroy(); }
            throw;
        }

        Tell("session", () => SessionMade?.Invoke(game.Client78!));
        return game;
    }

    private void Tell(string what, Action action)
    {
        try { action(); }
        catch (Exception fault)
        {
            try { Failed?.Invoke("What Next does with a new " + what + " failed.", fault); }
            catch (Exception) { } // the log must never become the next fault
        }
    }

    public void TakeScreenshot() => EnbSClient.Screenshots?.Take("ScreenShot", 1.3f, 1);

    public bool TutorialCompleted
    {
        get => HasDoneTutorial?.Invoke() == true;
        set => KeepTutorial?.Invoke(value);
    }

    public void OpenAccountPage() => AccountPage?.Invoke();

    // ---- the game

    /// <summary>The address the master server gives is that of the proxy part, which is in this process.</summary>
    public EnbConnection* ConnectTo(uint address, ushort port) => network.ConnectToSector();
    public EnbConnection* ConnectToMaster(uint address) => network.ConnectToMaster();
    public int Connections => network.Connections;
    /// <summary>The network is ended by the host, behind the window that has gone (EnbHostClient.EndNetwork); its lines send what they still have.</summary>
    public bool EndsAtOnce => true;

    void IEnbGameTaskWorld.SessionEnds(EnbSClient client) => Tell("session at its end", () => SessionEnds?.Invoke(client));

    public EnbOptionsManager LoadOptions(long avatar) => EnbClientStart.TakeOptions(avatar);

    /// <summary>They stay g_OptionsManager until those of another character come, as in retail.</summary>
    public void SaveOptions(EnbOptionsManager options) => EnbClientStart.SaveOptions(options);

    public EnbKernelTask? MakeLogin(byte* name, byte* password, bool again) => Told(EnbLoginTask.MakeAgain(this, name, password, again));
}

/// <summary>The place and the heading of the player's ship and the speed the cockpit shows, for the proxy part (<see cref="EnbHostNetwork.Ship"/>), which in retail reads them out of the other process (EnbProxyClientPlace). The game's thread writes them
/// once a turn; another one reads them whole.</summary>
public sealed unsafe class EnbShipPlaceBoard
{
    private struct Place
    {
        public EnbMatrix3D Matrix;
        public uint Speed;
        public bool IsThere;
    }

    private int _version; // odd while it is written
    private Place _now;

    /// <summary>On the game's thread, behind a turn; null or a client without a ship: there is none.</summary>
    public void Write(EnbSClient? client)
    {
        if (client is { IsLoading: false } && client.GetPlayerObject()?.RenderObject is { } ship) Write(in ship.Transform, (uint)((client.MainView1354?.Interface1D0 as EnbCockpitWindow)?.ShownSpeed130 ?? 0));
        else Write(default(Place));
    }

    internal void Write(in EnbMatrix3D matrix, uint speed) => Write(new Place { Matrix = matrix, Speed = speed, IsThere = true });

    private void Write(in Place now)
    {
        Volatile.Write(ref _version, _version + 1);
        Interlocked.MemoryBarrier();
        _now = now;
        Volatile.Write(ref _version, _version + 1);
    }

    /// <summary>From any thread. False: there is no ship.</summary>
    public bool Read(float* matrix, uint* speed)
    {
        var wait = new SpinWait();
        while (true)
        {
            int before = Volatile.Read(ref _version);
            var now = _now;
            Interlocked.MemoryBarrier();
            if ((before & 1) != 0 || before != Volatile.Read(ref _version))
            {
                wait.SpinOnce();
                continue;
            }

            if (!now.IsThere) return false;
            *(EnbMatrix3D*)matrix = now.Matrix;
            *speed = now.Speed;
            return true;
        }
    }
}
