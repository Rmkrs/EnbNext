using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The client started and ended by itself, as RunClient does it: no rig makes anything for it. The graphics card answers nothing, the sound card is none.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientStartTests
{
    internal sealed class Host : IEnbClientHost, IEnbKernelSystem
    {
        public readonly List<string> Did = [];
        public string? Throws;
        public int Now = 1000;
        public IEnbFilmPlayer? Films { get; init; }
        public Func<EnbKernelTask>? Login;
        public Action<string>? At;

        private static readonly Lazy<IEnbFileFactory> s_files = new(static () =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            return new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!), readOnly: true);
        });

        public IEnbFileFactory? OwnFiles { get; init; }
        public IEnbFileFactory Files => OwnFiles ?? s_files.Value;
        public IEnbInputHost Input { get; } = new NextModernWindowsTests.Host();
        public IEnbKernelSystem System => this;
        public bool TutorialCompleted { get; set; }
        public IEnbBrowserLinks? Browser => null;

        private void Do(string what)
        {
            Did.Add(what);
            At?.Invoke(what);
            if (Throws == what) throw new InvalidOperationException(what);
        }

        public void StartGraphics()
        {
            var gl = new EnbNext.Rendering.OpenGL.EnbGlApi(new(EnbNext.Rendering.OpenGL.EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
            Assert.True(EnbRetailHost.Start(gl, Files, EnbOneRetailHostTests.ClientExecutable, null, 1024, 768), EnbRetailHost.Diagnostic);
            Do("graphics");
        }

        public void StartSound()
        {
            EnbMiles.Device = new EnbMilesSoftwareDevice();
            EnbSoundLibrary.Startup();
            Do("sound");
        }

        public void EndSound()
        {
            EnbSoundLibrary.Shutdown();
            Do("no sound");
        }

        public EnbKernelTask MakeLogin()
        {
            Do("login");
            return Login?.Invoke() ?? new PlainTask();
        }

        public void EndGraphics()
        {
            EnbRetailHost.Stop();
            Do("no graphics");
        }

        public void Failed(string step, Exception fault) => Did.Add(step + ": " + fault.Message);

        public bool DealWithMessages() => false;
        public int Milliseconds => Now;
        public void Sleep(int milliseconds) => Now += milliseconds;
    }

    internal sealed class PlainTask : EnbKernelTask
    {
        public int Turns;
        public bool Ended;
        public override int Interval => 100;
        public override bool IsKernels => true;
        public override bool ComeToFront() => true;
        public override bool LeaveFront() => false;
        public override void Run() => Turns++;
        public override void Destroy() => Ended = true;
    }

    /// <summary>The process as other tests want to find it again.</summary>
    internal static void Alone(Host host, Action body)
    {
        var saved = (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbMiles.Device, EnbTutorialManager.Current, EnbPersonalityManager.Current,
            EnbInputHandlers.Host, EnbInputHandlers.State, EnbInputHandlers.Keyboard, EnbInputHandlers.Mouse, EnbInputHandlers.KeyRepeatCount, EnbMeshModelClass.ShaderSortLevels);
        var texts = (EnbTextStyleManager.Instance, EnbAttachedTexts.Instance, EnbTextSoundList.Instance, EnbInterfaceLayoutMap.Instance, EnbTextStyleManager.Options, EnbInterfaceTooltip.Options, IEnbBrowserLinks.Instance);
        var sounds = (EnbSoundDefinition.DefaultDropOffRadius, EnbSoundDefinition.DefaultMaxVolumeRadius, EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultVolume, EnbSoundDefinition.DefaultDialogVolume, EnbSoundDefinition.DefaultMaxInstances);
        // What the clients of a process share of the files: the tests before this one had others, with other bones and other parts.
        var shared = EnbSClientSharedResources.RefCount;
        Assert.Null(EnbRetailHost.Current);
        Assert.Null(EnbKernel.Instance);
        using var read = new EnbReadFiles();
        EnbReadFiles.Legos = EnbReadFiles.Basset = EnbReadFiles.Radii = EnbReadFiles.Mounts = EnbReadFiles.Looks = null;
        EnbLegoDefinition.Registry.Clear();
        EnbSClientSharedResources.RefCount = 0;
        (EnbTextStyleManager.Instance, EnbAttachedTexts.Instance, EnbTextSoundList.Instance, EnbInterfaceLayoutMap.Instance, EnbTutorialManager.Current, EnbPersonalityManager.Current) = (null, null, null, null, null, null);
        EnbInputHandlers.TrackMouseCounter = 0;
        EnbStarbaseLights.End();        // a test before this one can have read them
        EnbGameFiles.Start(host.Files);
        EnbClientGameObject.Files = EnbEffectFactory.FileFactory = host.Files;
        EnbWWAudioClass.OwnFiles = null;
        EnbTimerOrigin.Reset(() => (uint)host.Now);
        EnbTimerOrigin.GetMilliseconds();
        try { body(); }
        finally
        {
            EnbTimerOrigin.Reset();
            EnbGameFiles.StartOver();
            read.Dispose();
            EnbSClientSharedResources.RefCount = shared;
            (EnbClientGameObject.Files, EnbEffectFactory.FileFactory, EnbWWAudioClass.OwnFiles, EnbIniClass.WritingFiles, EnbMiles.Device, EnbTutorialManager.Current, EnbPersonalityManager.Current,
                EnbInputHandlers.Host, EnbInputHandlers.State, EnbInputHandlers.Keyboard, EnbInputHandlers.Mouse, EnbInputHandlers.KeyRepeatCount, EnbMeshModelClass.ShaderSortLevels) = saved;
            (EnbTextStyleManager.Instance, EnbAttachedTexts.Instance, EnbTextSoundList.Instance, EnbInterfaceLayoutMap.Instance, EnbTextStyleManager.Options, EnbInterfaceTooltip.Options, IEnbBrowserLinks.Instance) = texts;
            (EnbSoundDefinition.DefaultDropOffRadius, EnbSoundDefinition.DefaultMaxVolumeRadius, EnbSoundDefinition.DefaultPriority, EnbSoundDefinition.DefaultVolume, EnbSoundDefinition.DefaultDialogVolume, EnbSoundDefinition.DefaultMaxInstances) = sounds;
        }
    }

    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static void NothingIsThere(Host host)
    {
        Assert.True(EnbKernel.Instance is null && EnbRetailHost.Current is null && EnbClientStart.Options is null, string.Join(", ", host.Did));
        Assert.True(EnbTextStyleManager.Instance is null && EnbAttachedTexts.Instance is null && EnbTextSoundList.Instance is null && EnbInterfaceLayoutMap.Instance is null);
        Assert.True(EnbTutorialManager.Current is null && EnbPersonalityManager.Current is null && EnbSpeechChannels.Current == null && EnbWWAudio.Engine == null);
        Assert.True(EnbTextStyleManager.Options is null && EnbInterfaceTooltip.Options is null && !EnbStarbaseLights.IsThere);
        Assert.Equal((0u, 0u), (EnbDazzleTables.TypeCount, EnbDazzleTables.LensflareCount));
    }

    private static void Turns(EnbClientStart client, int count)
    {
        for (int i = 0; i < count; i++) Assert.True(client.Kernel!.ProcessMessages() && client.Kernel.Tick());
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItStartsByItselfAndNothingIsLeftBehindIt()
    {
        uint before = 0;
        for (int round = 0; round < 3; round++)
        {
            var host = new Host();
            PlainTask? login = null;
            EnbNext.Net7.Retail.EnbStreamConnection.PacketFromFrame = null;
            host.Login = () => login = new PlainTask();
            Alone(host, () =>
            {
                if (round == 2) before = Blocks; // the runs before made the tables that stay
                host.At = what =>
                {
                    // In RunClient's order: what is there when the next one comes, and what is not.
                    if (what == "graphics") EnbWW3D.MeshRenderer!.TriangleSorting = true;
                    if (what == "sound") EnbW3DAssetManager.Instance!.AutoLoad = false;
                    if (what == "sound") Assert.True(EnbClientStart.Options is not null && EnbKernel.Instance is null && EnbSpeechChannels.Current == null && EnbInputHandlers.State is not null);
                    if (what == "login")
                        Assert.True(EnbStarbaseLights.IsThere && EnbTutorialManager.Current is not null && EnbPersonalityManager.Current!.Entries.Count > 0 && EnbTextSoundList.Instance is not null && EnbTextStyleManager.Instance!.Resolutions.Count > 0
                            && EnbInterfaceLayoutMap.Instance is not null && EnbAttachedTexts.Instance is not null && EnbBuffDatabase.Count > 0 && EnbSpeechChannels.Current != null);
                    if (what == "no sound") Assert.True(EnbKernel.Instance is null && EnbTextStyleManager.Instance is null && EnbSpeechChannels.Current == null && EnbClientStart.Options is not null);
                    if (what == "no graphics") Assert.True(EnbClientStart.Options is null);
                };
                int pictures = EnbWW3D.FrameCount;
                var client = new EnbClientStart(host);
                client.Start();
                Assert.Equal(["graphics", "sound"], host.Did);
                Assert.Equal(pictures + 2, EnbWW3D.FrameCount); // the picture of the start, in both
                var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
                Assert.Equal((4u, true, false, !dx8.Caps!.Dxt), (dx8.PatchSegments, EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix, dx8.LargeTextureReduction));
                Assert.False(EnbWW3D.MeshRenderer!.TriangleSorting);
                Assert.Equal(0, EnbInputHandlers.KeyRepeatCount);
                Assert.True(EnbW3DAssetManager.Instance.AutoLoad && EnbNext.Net7.Retail.EnbStreamConnection.PacketFromFrame != null);
                Assert.Equal((byte)Math.Round(Math.Pow(0.5, 1 / 1.2) * 255), ((EnbOpenGlDX8Device)dx8.Device).Brightness![128]);
                Assert.True(client.Kernel!.Draws0D);
                Assert.IsType<EnbMenuTask>(client.Kernel.Front04);
                Turns(client, 3);
                Assert.Same(login, client.Kernel.Front04);
                Assert.True(login!.Turns >= 2);
                client.End();
                Assert.True(login.Ended); // the task in front did not leave, and went all the same
                Assert.Null(client.Kernel);
                NothingIsThere(host);
                Assert.Equal(["graphics", "sound", "login", "no sound", "no graphics"], host.Did);
                client.End();
                Assert.Equal(5, host.Did.Count);
                if (round == 2) Assert.Equal(before, Blocks);
            });
        }
    }

    /// <summary>What the start has to give, seen where it is used: a client in it has the filter of its settings, the lights of its sector, and ships with jets. No test gives it anything beside the files.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientInItHasItsFilterItsLightsAndItsJets()
    {
        var host = new Host();
        var (settings, keys) = (EnbNextRenderSettings.Current, EnbChatGadget.Keys);
        try
        {
            Alone(host, () =>
            {
                Assert.Equal(2, settings.TextureFilter);
                foreach (int filter in new[] { 2, 1 })
                {
                    EnbNextRenderSettings.Current = settings with { TextureFilter = filter };
                    var start = new EnbClientStart(host);
                    start.Start();
                    Turns(start, 2);
                    var client = new EnbSClient();
                    Assert.Equal(filter, EnbW3DAssetManager.Instance!.Dx8!.TextureFilterMode);
                    EnbSClientSequenceTests.GiveNobody(client);
                    client.FrameTime = 1000;
                    client.PlayerObjectId = 9;
                    client.Options = EnbClientStart.Options;
                    client.MakeParts();
                    client.EnterSector(-1, 1070);
                    Assert.Equal(1.369118f, client.MainView1354!.OrbitalManager!.GetLightColor(1)[3]);
                    var ship = EnbClientGameObject.Create(client, 0, 77);
                    var shown = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(EnbBaseAssetRenderObjectFactory.Basset!, 1600, client, 1f, [0f, 0f, 0f])!;
                    ship.SetRenderObj(shown, 1600, 1f);
                    shown.ReleaseRef();
                    Assert.True(ship.ThrustJetsReady);
                    Assert.All(((ReadOnlySpan<EnbRenderObjClass?>)ship.ThrustJets).ToArray(), Assert.NotNull);
                    ship.Destroy();
                    client.ReleaseParts();
                    client.Destroy();
                    start.End();
                    NothingIsThere(host);
                }
            });
        }
        finally { (EnbNextRenderSettings.Current, EnbChatGadget.Keys) = (settings, keys); }
    }

    private sealed class Player : IEnbFilmPlayer
    {
        public readonly List<string> Log = [];
        public bool IsOver { get; private set; } = true;
        public void Open(string name) { Log.Add(name); IsOver = false; }
        public void Step() => Log.Add("step");
        public void Draw() => Log.Add("draw");
        public void Close() { Log.Add("close"); IsOver = true; }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheFilmIsInFrontWhileTheLoginIsMadeAndGoesWithTheClient()
    {
        var player = new Player();
        var host = new Host { Films = player };
        Alone(host, () =>
        {
            var client = new EnbClientStart(host);
            client.Start();
            Turns(client, 2);
            Assert.IsType<EnbFilmTask>(client.Kernel!.Front04);
            Assert.Equal([EnbFilmTask.First, "step", "draw", "step", "draw"], player.Log);
            Assert.Contains("login", host.Did); // behind the film
            Assert.Equal(2, client.Kernel.Count18);
            client.End();
            Assert.Equal("close", player.Log[^1]);
            NothingIsThere(host);
        });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AStartThatFailsAndAnEndThatFailsLeaveNothing()
    {
        uint before = 0;
        foreach (string step in new[] { "graphics", "sound", "graphics", "sound" })
        {
            var host = new Host { Throws = step };
            Alone(host, () =>
            {
                uint blocks = Blocks;
                var client = new EnbClientStart(host);
                Assert.Throws<InvalidOperationException>(client.Start);
                client.End();
                NothingIsThere(host);
                before = blocks;
                if (step == "sound" && host.Did.Count != 0) Assert.Contains("no sound", host.Did);
                Assert.Contains("no graphics", host.Did);
            });
        }

        var failing = new Host { Throws = "no sound", Login = static () => new Bad() };
        Alone(failing, () =>
        {
            uint blocks = Blocks;
            var client = new EnbClientStart(failing);
            client.Start();
            Turns(client, 2);
            var bad = Assert.IsType<Bad>(client.Kernel!.Front04);
            var behind = new PlainTask();
            client.Kernel.Add(behind);
            client.End();
            Assert.True(bad.Ended && behind.Ended);
            NothingIsThere(failing);
            Assert.Equal(["graphics", "sound", "login", "the tasks: it does not end", "no sound", "the sound: no sound", "no graphics"], failing.Did);
            Assert.True(Blocks <= blocks);
        });
        Assert.NotEqual(0u, before);
    }

    private sealed class Bad : EnbKernelTask
    {
        public bool Ended;
        public override void Destroy() => Ended = true;
        public override int Interval => 100;
        public override bool IsKernels => true;
        public override bool ComeToFront() => true;
        public override bool Shutdown() => throw new InvalidOperationException("it does not end");
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMessagesOfTheWindow()
    {
        var host = new Host();
        Alone(host, () =>
        {
            var client = new EnbClientStart(host);
            client.Start();
            Assert.Equal(-1, EnbWindowMessages.Dispatch(0x1C, 0, 0));
            Assert.True(client.Kernel!.Draws0D); // that another window is in front is the host's to know
            Assert.Equal(-1, EnbWindowMessages.Dispatch(0x10, 0, 0));
            Assert.False(client.Kernel.Ends0C);
            Assert.Equal(-1, EnbWindowMessages.Dispatch(2, 0, 0));
            Assert.True(client.Kernel.Ends0C && !client.Kernel.Draws0D);
            client.End();
            Assert.Equal(-1, EnbWindowMessages.Dispatch(2, 0, 0)); // nobody hears it any more
            Assert.Null(EnbWindowMessages.Head);
        });
    }

    /// <summary>0096B910 and 00995BD0, at the end of the graphics: the textures of the dazzles, and what waited for a lost device.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWW3DHoldsGoesWithIt()
    {
        var host = new Host();
        Alone(host, () =>
        {
            host.StartGraphics();
            var assets = EnbW3DAssetManager.Instance!;
            var dx8 = assets.Dx8!;
            Assert.True(EnbDazzleTables.TypeCount > 1 && EnbDazzleTables.LensflareCount > 0);
            var made = Enumerable.Range(0, 3).Select(i => new EnbTextureClass(dx8, "none" + i + ".tga", 1, 0, false)).ToArray();
            foreach (var texture in made) texture.AddRef();
            EnbDazzleTables.Types[1]!.DazzleTexture = made[0];
            EnbDazzleTables.Types[1]!.HaloTexture = made[1];
            EnbDazzleTables.Lensflares[0]!.Texture = made[2];
            var target = EnbTextureClass.CreateBlank(dx8, 32, 32, 2, 1, 0, true);
            Assert.NotNull(dx8.TextureRecovery.First);
            host.EndGraphics();
            Assert.Equal([1, 1, 1], made.Select(t => t.RefCount));
            Assert.Equal((0u, 0u, 0, 0), (EnbDazzleTables.TypeCount, EnbDazzleTables.LensflareCount, EnbDazzleTables.Types.Length, EnbDazzleTables.Lensflares.Length));
            Assert.Null(dx8.TextureRecovery.First);
            foreach (var texture in made) texture.ReleaseRef();
            target?.ReleaseRef();
        });
    }

    internal sealed class Mine(IEnbFileFactory rest) : IEnbFileFactory
    {
        public IEnbFileFactory Rest => rest;
        public readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase);
        public string? Throws;
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return name.Equals(Throws, StringComparison.OrdinalIgnoreCase) ? throw new IOException(name) : Find(name);
        }

        private IEnbFileClass? Find(string name) => Files.TryGetValue(name, out string? text) ? new EnbIniTestDocs.TextFiles(text).GetFile(name) : rest.GetFile(name);
        public void ReturnFile(IEnbFileClass file) { }
    }

    /// <summary>A file of the installation that cannot be read, whichever: the start fails or goes on without it, and the end finds its way through whatever is there. (Blocks of a constructor that throws can stay: behind such a start the process ends.)</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhicheverFileFailsNothingIsLeft()
    {
        var all = new Mine(new Host().Files);
        bool Run(Mine files)
        {
            var host = new Host { OwnFiles = files };
            bool throws = false;
            Alone(host, () =>
            {
                var client = new EnbClientStart(host);
                try
                {
                    client.Start();
                    Turns(client, 2);
                }
                catch (Exception fault) when (fault is IOException || host.Did.Count == 0) { throws = true; }
                client.End();
                NothingIsThere(host);
                Assert.Null(EnbWindowMessages.Head);
                Assert.DoesNotContain(host.Did, what => what.Contains(": ", StringComparison.Ordinal));
            });
            return throws;
        }

        Assert.False(Run(all));
        var again = new Mine(all.Rest);
        Assert.False(Run(again));
        Assert.Contains("buffdef.ini", again.Asked); // the buffs of the start before are forgotten
        var names = all.Asked.Distinct(StringComparer.OrdinalIgnoreCase).Where(n => n.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Contains("..\\data\\input.ini", names);
        int ends = 0;
        foreach (string name in names)
        {
            if (Run(new Mine(all.Rest) { Throws = name })) ends++;
        }

        Assert.True(ends > 3, ends + " of " + string.Join(", ", names));
    }

    /// <summary>One g_OptionsManager, as in retail: without a choice at the start, a character's from his session on, and still those at the login behind it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOptionsAreOneForAll()
    {
        var host = new Host();
        Alone(host, () =>
        {
            var client = new EnbClientStart(host);
            client.Start();
            var first = EnbClientStart.Options!;
            Assert.Equal(0, first.Player78);
            Assert.Same(first, EnbInterfaceTooltip.Options);
            Assert.Equal(50f, first.GetFloat("Interface_Tooltip_Delay"u8));
            Assert.True(EnbTextStyleManager.Options!.FindOption("FONT_CHAT_LINE_00"u8) != null);
            Assert.True(EnbTextStyleManager.Options.FindOption("NOT_THERE"u8) == null);

            var files = new Mine(host.Files);
            files.Files["player77_options.ini"] = "[FLOAT-000]\r\nOptionName=Interface_Tooltip_Delay\r\nOptionValue=12.5\r\n\r\n[STRING-000]\r\nOptionName=FONT_CHAT_LINE_00\r\nOptionValue=mine\r\n";
            EnbGameFiles.StartOver();
            EnbGameFiles.Start(files);
            var his = EnbClientStart.TakeOptions(5_000_000_077);
            Assert.Same(his, EnbClientStart.Options);
            Assert.Same(his, EnbInterfaceTooltip.Options);
            Assert.Equal((77, 12.5f), (his.Player78, his.GetFloat("Interface_Tooltip_Delay"u8)));
            Assert.Equal("mine", EnbTextStyleManager.Options.FindOption("FONT_CHAT_LINE_00"u8)->ToString());

            // His file cannot be read: the ones there are stay, and nothing of the others does.
            files.Throws = "player77_options.ini";
            uint without = Blocks;
            Assert.Throws<IOException>(() => EnbClientStart.TakeOptions(5_000_000_077));
            Assert.Equal(without, Blocks);
            Assert.Same(his, EnbClientStart.Options);
            Assert.Same(his, EnbInterfaceTooltip.Options);
            Assert.Equal(12.5f, his.GetFloat("Interface_Tooltip_Delay"u8));
            Assert.Equal("mine", EnbTextStyleManager.Options.FindOption("FONT_CHAT_LINE_00"u8)->ToString());
            files.Throws = null;

            string folder = Path.Combine(Path.GetTempPath(), "enb-client-start-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                EnbIniClass.WritingFiles = new EnbRawFileFactory(folder);
                EnbTextStyleManager.Options.Save();
                Assert.Contains("OptionValue=12.500000", File.ReadAllText(Path.Combine(folder, "player77_options.ini"), Encoding.Latin1));
                EnbClientStart.TakeOptions(0);
                EnbClientStart.SaveOptions(EnbClientStart.Options!);
                Assert.Single(Directory.GetFiles(folder)); // those without a choice are nobody's
            }
            finally
            {
                EnbIniClass.WritingFiles = null;
                Directory.Delete(folder, true);
            }

            EnbClientStart.TakeOptions(0);
            uint blocks = Blocks;
            for (int i = 0; i < 3; i++) EnbClientStart.TakeOptions(0);
            Assert.Equal(blocks, Blocks); // nothing of the ones before is left
            client.End();
            NothingIsThere(host);
        });
    }
}
