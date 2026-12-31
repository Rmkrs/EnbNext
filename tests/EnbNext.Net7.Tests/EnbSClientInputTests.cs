using System.Globalization;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The mouse and the keys of the sclient (00742DC0, 007436A0, 00743380, 00744E70, 00744D80, 00745490), with the client as it makes itself and the installed files.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSClientInputTests : IDisposable
{
    private readonly EnbSClientSequenceTests _globals = new();
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly IEnbFileFactory? _player = EnbCameraModes.PlayerFiles;
    private readonly IEnbScreenshots? _shots = EnbSClient.Screenshots;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enb-input-" + Guid.NewGuid().ToString("N"));

    public EnbSClientInputTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        EnbCameraModes.PlayerFiles = null;
    }

    public void Dispose()
    {
        (EnbInputHandlers.State, EnbCameraModes.PlayerFiles, EnbSClient.Screenshots) = (_state, _player, _shots);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        _globals.Dispose();
    }

    private sealed class Client : EnbSClient, IEnbInterfaceClient, IEnbScreenshots
    {
        public readonly List<string> Log = [];
        public override void AddChatMessage(int kind, byte* text, bool plain)
        {
            Log.Add($"say{(CameraTurnedTime != 0 ? "*" : "")} {kind} {(plain ? 1 : 0)} {Encoding.Latin1.GetString(EnbGadget.TextOf(text))}");
            base.AddChatMessage(kind, text, plain);
        }
        void IEnbInterfaceClient.SendMove(int kind) => Log.Add($"move {PlayerObjectId} {kind}");
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => Log.Add($"action {action} {target} {value}");
        public void Take(string name, float gamma, int format) => Log.Add(string.Create(CultureInfo.InvariantCulture, $"shot {name} {gamma:F3} {format}"));
    }

    // A view that is no EnbView: a station, or a film that takes the keys.
    private sealed class Other : IEnbCockpitView, IEnbKeyView
    {
        public readonly List<ushort> Keys = [];
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
        public void TakeKey(in EnbInputEvent e) => Keys.Add(e.Key);
    }

    private static void With(Action<Client> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var client = new Client { FrameTime = 1000, PlayerObjectId = 9, AvatarId = 77, Options = EnbSClientSequenceTests.OwnOptions() };
        EnbSClient.Screenshots = client;
        client.MakeParts();
        client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
        try { body(client); }
        finally
        {
            var connection = client.Connection1124; // until the end: the windows say goodbye
            EnbSClientSequenceTests.EndClient(client);
            EnbConnection.Delete(&connection->Base.Base);
        }
    });

    // The key the installed control_keys.ini has for the name.
    private static EnbInputEvent KeyOf(EnbSClient client, string name)
    {
        foreach (ref var mapping in EnbControlKeysManager.Find(client)!.Keys)
        {
            if (Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.Definition->Name.CStr())) != name) continue;
            var key = mapping.First.Key != 0 ? mapping.First : mapping.Second;
            Assert.NotEqual(0, key.Key);
            return new() { Key = key.Key, Flags = key.Flags };
        }

        Assert.Fail(name);
        return default;
    }

    private static readonly string[] Names = ["Screenshot", "Toggle Auto Level", "Restore Camera", "First Person", "Save Camera", "Next Camera", "Prev Camera"];

    private const string Modes = "[Mode00]\r\nDistance=1\r\n\r\n[Mode01]\r\nDistance=2\r\n\r\n[Mode02]\r\nDistance=3\r\n\r\n[Mode03]\r\nDistance=4\r\n\r\n";

    private static void Set(EnbCameraModes modes, string name, uint value) => typeof(EnbCameraModes).GetProperty(name)!.SetValue(modes, value);

    /// <summary>Every line of <see cref="EnbSClientKeyTraceTests"/>: what the key does, in which order, and what is left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyDoesWhatRetailsOwnCodeDoes() => With(client =>
    {
        var disk = new EnbControlKeysTests.Disk();
        var modes = client.CameraModes;
        modes.Destroy();
        disk.Files["cam77.ini"] = Encoding.ASCII.GetBytes(Modes);
        EnbCameraModes.PlayerFiles = disk;
        modes.Load(EnbGameFiles.Factory, 77);
        Assert.Equal(4u, modes.Count);
        var camera = (EnbCameraManager)client.Camera!;
        var option = client.Options!.FindBoolean("Bridge_Mode"u8);
        var station = new Other();
        var main = client.MainView1354;
        List<int> reports = [];
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => reports.Add(line);
        int lines = 0;
        foreach (string line in EnbSClientKeyTraceTests.Trace.Split('\n'))
        {
            string[] parts = line.TrimEnd('\r').Split('|');
            int[] g = [.. parts[0].Split(' ').Select(static x => int.Parse(x, CultureInfo.InvariantCulture))];
            client.CockpitView135C = station;
            client.ActiveView1350 = g[1] switch { 0 => null, 1 => main, _ => station };
            Set(modes, "Current", (uint)g[2]);
            Set(modes, "Last", (uint)g[3]);
            client.ShowsBridge1178 = g[4] != 0;
            EnbCameraModes.PlayerFiles = g[5] != 0 ? disk : null;
            option->Value = 7;
            (client.FrameTime, client.CameraTurnedTime, client.CameraTurned12B4) = (5000, 0, 5);
            for (uint i = 0; i < 4; i++) modes[i] = new() { Heading = i * 10 + 0.25f, Distance = i * 10 + 1.25f, Tilt = i * 10 + 2.25f, FieldOfView = i * 10 + 3.25f, ElevationOffset = i * 10 + 4.25f };
            (camera.Heading08, camera.Distance0C, camera.Tilt10, camera.FieldOfView, camera.Chase.ElevationOffset) = (90.5f, 91.5f, 92.5f, 93.5f, 94.5f);
            camera.Chase.SetHides(false);
            var e = g[0] < 0 ? new EnbInputEvent { Key = 0xE7 } : KeyOf(client, Names[g[0]]);
            e.Flags |= (ushort)g[6];
            client.Log.Clear();
            reports.Clear();

            bool done = client.HandleKey(ref e);

            string[] all = parts[1..^1];
            string? turned = all.SingleOrDefault(static x => x.StartsWith("cam ", StringComparison.Ordinal));
            Assert.Equal(parts[0] + "|" + string.Join('|', all.Where(static x => !x.StartsWith("cam ", StringComparison.Ordinal))), parts[0] + "|" + string.Join('|', client.Log));
            Assert.Equal((parts[0], turned != null), (parts[0], client.CameraTurnedTime == 5000));
            Assert.Equal(turned != null ? 0 : 5, client.CameraTurned12B4);
            if (turned != null)
                Assert.Equal(turned, string.Create(CultureInfo.InvariantCulture, $"cam {camera.Heading08} {camera.Distance0C} {camera.Tilt10} {camera.FieldOfView} {camera.Chase.ElevationOffset} {(camera.Chase.Hides ? 1 : 0)}"));
            var mode = modes[(uint)g[2]];
            Assert.Equal((parts[0], parts[^1]), (parts[0], string.Create(CultureInfo.InvariantCulture,
                $"{(done ? 1 : 0)} {modes.Current} {modes.Last} {(client.ShowsBridge1178 ? 1 : 0)} {option->Value} {client.CameraTurnedTime} {reports.Count} {mode.Heading} {mode.Distance} {mode.Tilt} {mode.FieldOfView} {mode.ElevationOffset}")));
            lines++;
        }

        EnbRetailReport.DiagnosticManager = saved;
        Assert.Equal(117, lines);
        client.CockpitView135C = null;
        client.ActiveView1350 = main;
    });

    private static void Press(EnbInputEvent e, bool release = true)
    {
        foreach (ushort up in release ? new ushort[] { 0, 0x1000 } : [0])
        {
            var put = e;
            (put.Flags, put.X, put.Y) = ((ushort)(e.Flags | up), 0.5f, 0.5f);
            EnbInputHandlers.PutEvent(ref put);
        }
    }

    private static void Frame(EnbSClient client, bool hasInput = true)
    {
        if (client.RunFrame(client.FrameTime + 16, hasInput) != EnbSClient.FrameResult.GoOn) Assert.Fail("the client ends");
        client.UpdatePicture();
    }

    private static void Play(Client client)
    {
        client.IsLoading = false;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.SetMode(0);
        for (int i = 0; i < 4; i++) Frame(client);
        client.Log.Clear();
    }

    /// <summary>From the queue of the window through a frame of the client: a key of the sclient's own, one that a window of the view has, Escape, and up to 21 in a frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameTakesWhatThePlayerPressed() => With(client =>
    {
        Play(client);
        var camera = (EnbCameraManager)client.Camera!;
        Assert.Equal(1, client.ViewMode117C);
        Press(KeyOf(client, "Next Camera"));
        Frame(client, false);
        Assert.Empty(client.Log);       // the window has not the player's attention
        Frame(client);
        Frame(client);
        Assert.Equal(["say* 23 0 Camera set to 3rd person mode 2"], client.Log);
        Assert.Equal((2, client.CameraModes[2].Distance), (client.ViewMode117C, camera.Distance0C));
        Press(KeyOf(client, "First Person"));
        Frame(client);
        Frame(client);
        Assert.Equal((0, true, true), (client.ViewMode117C, camera.Chase.Hides, client.Options!.GetBoolean("Bridge_Mode"u8)));
        Assert.Same(client.MainView1354!.Scene120, client.Bridge128C!.Held14);
        Press(KeyOf(client, "Prev Camera"));
        Frame(client);
        Frame(client);
        Assert.Null(client.Bridge128C.Held14);
        Press(KeyOf(client, "First Person"));
        Frame(client);
        Frame(client);
        Assert.Equal((2, false, false), (client.ViewMode117C, camera.Chase.Hides, client.Options.GetBoolean("Bridge_Mode"u8)));

        client.Log.Clear();
        Press(KeyOf(client, "Move Forward"));       // the cockpit has it
        Frame(client);
        Assert.Equal(["say* 17 0 Engine unavailable. Please wait."], client.Log);
        Frame(client);

        // One event in a frame; but while a gadget takes the keys, as when the player types, 21 of them.
        client.Log.Clear();
        for (int i = 0; i < 2; i++) Press(KeyOf(client, "Toggle Auto Level"), false);
        Frame(client);
        Assert.Equal(["move 9 13"], client.Log);
        Frame(client);
        Assert.Equal(["move 9 13", "move 9 13"], client.Log);
        client.Log.Clear();
        var typing = new Typing();
        client.MainView1354.Gadgets2C!.Add(typing);
        for (int i = 0; i < 30; i++) Press(KeyOf(client, "Toggle Auto Level"), false);
        Frame(client);
        Assert.Equal(21, typing.Events);
        Frame(client);
        Assert.Equal(30, typing.Events);
        Assert.Empty(client.Log);
        EnbGadget.Destroy(typing);
        Assert.Null(client.MainView1354.PickWorldObjectAtScreenPoint(0.5f, 0.5f, true));        // nobody's (00512BB0)

        var chat = (EnbChatPanel)client.ChatPanel!;
        Assert.Equal(0, chat.NextPage108);
        var escape = new EnbInputEvent { Key = 0x1B };
        client.HandleEvent(ref escape);     // the page itself is not shown here
        Assert.Equal(2, chat.NextPage108);
        Assert.True(client.HandleKey(ref escape));
        escape.Flags = 0x1000;
        Assert.False(client.HandleKey(ref escape));
        escape = default;
        Assert.False(client.HandleKey(ref escape));
    });

    private sealed class Typing() : EnbGadget(0x100)
    {
        public int Events;
        public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
        {
            Events++;
            return base.OnEvent(ref e, x, y, events);
        }
    }

    /// <summary>A key goes to the sclient's own table first, then to the view, then to a film of a script, and only then to the sclient. A view without gadgets gives one event in a frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoHasAKeyFirst() => With(client =>
    {
        Play(client);
        var level = KeyOf(client, "Toggle Auto Level");
        var film = new Other();
        client.ScriptedFilmView = film;
        Press(level);
        film.Keys.Clear();
        Frame(client);
        Assert.Equal([level.Key], film.Keys);
        Frame(client);
        Assert.Equal([level.Key, level.Key], film.Keys);
        Assert.Empty(client.Log);
        client.ScriptedFilmView = null;

        var own = new Taker();
        client.Keys1270!.Add(in level, own, 5, own);
        var forward = KeyOf(client, "Move Forward");
        client.Keys1270.Add(in forward, own, 6, own);
        Press(level, false);
        Press(forward, false);
        Frame(client);
        Frame(client);
        Assert.Equal([5, 6], own.Done);
        Assert.Empty(client.Log);
        own.Takes = false;
        Press(level, false);
        Frame(client);
        Assert.Equal(["move 9 13"], client.Log);
        client.Keys1270.Remove(in level, own);
        client.Keys1270.Remove(in forward, own);

        client.Log.Clear();
        var bare = new Other();
        client.ShowView(bare);
        Assert.Null(client.InputList);
        EnbInputHandlers.Flush();
        Press(level, false);
        Press(level, false);
        Frame(client);
        Assert.Equal(["move 9 13"], client.Log);
        Frame(client);
        Assert.Equal(2, client.Log.Count);
        Frame(client);
        Assert.Equal(2, client.Log.Count);
        client.ShowView(client.MainView1354);
    });

    private sealed class Taker : IEnbInputAction
    {
        public readonly List<int> Done = [];
        public bool Takes = true;
        public bool Do(int id)
        {
            Done.Add(id);
            return Takes;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameWithInputMakesNothing() => With(client =>
    {
        Play(client);
        for (int i = 0; i < 60; i++) Frame(client);
        EnbAllocations.None(200, () => Frame(client));
    });

    /// <summary>00744E70: to a player the line of the chat opens, any other object hears of it through the server; in a station and for an answer the line opens as it is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AWordWithTheTarget() => With(client =>
    {
        Play(client);
        IEnbInterfaceClient window = client;
        List<int> reports = [];
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => reports.Add(line);
        var line = ((EnbChatPanel)client.ChatPanel!).Window138!;
        window.OpenTell00744E70(false);
        Assert.Equal([0x83E], reports);
        Assert.False(line.IsTyping);
        reports.Clear();
        var scanner = ((EnbCockpitWindow)client.MainView1354!.Interface1D0!).ScannerD4!;
        client.AddGameObject(EnbClientGameObject.Create(client, 0, 40));
        scanner.SetTarget(client.FindClientObjectByObjectId(40));
        window.OpenTell00744E70(false);
        Assert.Equal(["action 2 40 0"], client.Log);
        Assert.False(line.IsTyping);
        client.Log.Clear();
        window.OpenTell00744E70(true);
        Assert.True(line.IsTyping);
        Assert.Empty(client.Log);
        ((EnbChatPanel)client.ChatPanel!).Input140!.SetActive(false);
        Assert.False(line.IsTyping);
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 41));
        scanner.SetTarget(client.FindClientObjectByObjectId(41));
        reports.Clear();
        window.OpenTell00744E70(false);     // its ship says no owner yet: the line, which wants a target now, does not open, the server hears nothing, and it is reported
        Assert.Empty(client.Log);
        Assert.False(line.IsTyping);
        Assert.Equal([0], reports);
        reports.Clear();
        client.CockpitView135C = new Other();
        client.ActiveView1350 = client.CockpitView135C;
        window.OpenTell00744E70(false);
        Assert.True(line.IsTyping);
        client.ActiveView1350 = client.MainView1354;
        client.CockpitView135C = null;
        ((EnbChatPanel)client.ChatPanel!).Input140!.SetActive(false);
        Assert.Empty(reports);
        EnbRetailReport.DiagnosticManager = saved;
        scanner.SetTarget(null);
    });

    // ---- the player's file ----

    private const double Radians = 0.017453293005625408;

    /// <summary>The first the player's file in the folder of Next, then the one of the retail client, then what the game brings.</summary>
    [Fact]
    public void ThePlayersModesAreReadFromNextsFolderFirst()
    {
        Directory.CreateDirectory(_folder);
        var game = new EnbControlKeysTests.Disk();
        game.Files["spacecam.ini"] = "[Mode00]\r\nDistance=1\r\n"u8.ToArray();
        var modes = new EnbCameraModes();
        void Is(float distance)
        {
            modes.Load(game, 77);
            Assert.Equal((1u, distance), (modes.Count, modes[0].Distance));
            modes.Destroy();
        }

        EnbCameraModes.PlayerFiles = new EnbRawFileFactory(_folder);
        Is(1f);
        Assert.Empty(Directory.GetFiles(_folder));      // nothing is written by reading
        game.Files["cam77.ini"] = "[Mode00]\r\nDistance=2\r\n"u8.ToArray();
        Is(2f);
        File.WriteAllText(Path.Combine(_folder, "cam77.ini"), "[Mode00]\r\nDistance=3\r\n");
        Is(3f);
        File.WriteAllText(Path.Combine(_folder, "cam78.ini"), "[Mode00]\r\nDistance=4\r\n");
        Is(3f);
        EnbCameraModes.PlayerFiles = null;
        Is(2f);
    }

    [Fact]
    public void AModeIsSavedInNextsFolderAlone()
    {
        var game = new EnbControlKeysTests.Disk();
        game.Files["cam77.ini"] = "[Mode00]\r\nDistance=1\r\n\r\n[Mode01]\r\nDistance=2\r\nNote=kept\r\n\r\n[Mode02]\r\nDistance=3\r\n"u8.ToArray();
        byte[] before = game.Files["cam77.ini"];
        var modes = new EnbCameraModes();
        modes.Load(game, 77);
        modes.Set(1);
        modes[1] = new() { Heading = (float)(30.0 * Radians), Distance = 250.5f, Tilt = (float)(-12.5 * Radians), FieldOfView = 1.25f, ElevationOffset = (float)(4.0 * Radians) };
        Assert.False(modes.Save(game, 77));     // there is no folder
        EnbCameraModes.PlayerFiles = new EnbRawFileFactory(_folder);
        Assert.True(modes.Save(game, 77));
        Assert.Same(before, game.Files["cam77.ini"]);
        Assert.Single(game.Files);
        Assert.Equal("[Mode00]\r\nDistance=1\r\n\r\n[Mode01]\r\nNote=kept\r\nHeading=30.000000\r\nDistance=250.500000\r\nTilt=-12.500000\r\nFOV=71.619720\r\nElevationOffset=4.000000\r\n\r\n[Mode02]\r\nDistance=3\r\n\r\n",
            File.ReadAllText(Path.Combine(_folder, "cam77.ini")));
        modes.Destroy();
        modes.Load(game, 77);
        Assert.Equal((3u, 250.5f, (float)(30.0 * Radians), (float)(-12.5 * Radians)), (modes.Count, modes[1].Distance, modes[1].Heading, modes[1].Tilt));
        // A mode the file does not have is not saved.
        File.WriteAllText(Path.Combine(_folder, "cam77.ini"), "[Mode00]\r\nDistance=9\r\n");
        Assert.False(modes.Save(game, 77));
        Assert.Equal("[Mode00]\r\nDistance=9\r\n", File.ReadAllText(Path.Combine(_folder, "cam77.ini")));
        modes.Destroy();
    }
}
