using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the start of the client asks of the program around it. No member has a default: whoever starts the client gives each of them.</summary>
public interface IEnbClientHost
{
    /// <summary>PTR_00BC77DC with the packages (00526F60, 004E4D10): every file of the game. It was given before the graphics (<see cref="EnbGameFiles.Start"/>).</summary>
    IEnbFileFactory Files { get; }
    /// <summary>The window, for the input module.</summary>
    IEnbInputHost Input { get; }
    /// <summary>The messages, the clock and the waiting of the kernel.</summary>
    IEnbKernelSystem System { get; }
    /// <summary>00526FC7 to 005270D7, 00527212: the asset manager, WW3D and the display in the window's size (<see cref="EnbRetailHost"/>). An exception ends the start, as retail's boxes do.</summary>
    void StartGraphics();
    /// <summary>0043E8D0 (0052730A), with the player's sound card or without one.</summary>
    void StartSound();
    /// <summary>0043E9E0 (0052780E).</summary>
    void EndSound();
    /// <summary>Who plays the film of the start (<see cref="EnbFilmTask.First"/>); null: it is not shown (the player's choice, or somebody is logged in by an argument).</summary>
    IEnbFilmPlayer? Films { get; }
    /// <summary>007675D0, for the menu task.</summary>
    EnbKernelTask MakeLogin();
    /// <summary>What <see cref="IEnbShardTask.TutorialCompleted"/> is: the player has entered the game before, here or in retail.</summary>
    bool TutorialCompleted { get; }
    /// <summary>The pages of the browser (00B08890), or null.</summary>
    IEnbBrowserLinks? Browser { get; }
    /// <summary>Behind the last step that needs the graphics card: 00442FF0.</summary>
    void EndGraphics();
    /// <summary>A step of the end failed, and the others go on.</summary>
    void Failed(string step, Exception fault);
}

/// <summary>The start and the end of the client: RunClient 00526DE0 (main_client.cpp), in its order. What lies between, the turns of the kernel (004436C0), belongs to the host. <para>Left out: the mutex "enb_mutex_lock" (00526E3D), for
/// multibox runs several clients; the texts of the licences (demoEULA.txt, roc.txt); the trial version; EA's registration with its window ("-MENU", 0052704C); the four seconds behind the picture (005272B0); the film made of scripts
/// (0076C670), which is there only with a file moviescript1.txt (005274A1), and no installation has one; the message 0x1C, by which the kernel hears that another window is in front (<see cref="EnbKernel.WindowIsActive"/>).</para>
/// <para>Left out because nothing comes of it: the log lines; the names of the thread and the handler for exceptions (the host has its own); the texts of the version (00445560, 00445590, 00445610), only logged; "-TEST_PATH" and
/// "-ENABLE_MESSAGES" of the makers; the colours of fontpal.pcx (00684E00) and the fonts and the pictures beside them (006832C0, 00683940): 00917660 takes the colours and does not look at them, and the only other readers are these three
/// functions; the lock and the event 00BDC094 and 00BDC098 (004581E0, 00458250), of the threads that the port does not have; WM_PAINT (00442FA0) and the place of the window, which are the host's; the table of 008DF3B0, of which nobody
/// asks.</para></summary>
public sealed class EnbClientStart(IEnbClientHost host)
{
    /// <summary>00BDADBC, from its place in the start on.</summary>
    public EnbKernel? Kernel { get; private set; }

    /// <summary>g_OptionsManager 00BE8B38: made at 005272D8 with what every option is without a choice; each session reads those of its character into it (00766350) and leaves them there.</summary>
    public static EnbOptionsManager? Options { get; private set; }

    private static readonly EnbWindowMessageHandler s_destroy = static (_, _, _) =>
    {
        EnbKernel.WindowIsGone();
        return -1;
    };
    // 004454C0: it says nothing, and the window is destroyed.
    private static readonly EnbWindowMessageHandler s_close = static (_, _, _) => -1;

    private bool _graphics, _input, _sound, _messages;

    /// <summary>To the kernel with its first tasks. When a step throws, <see cref="End"/> lets go of what was made.</summary>
    public void Start()
    {
        _graphics = true;
        host.StartGraphics();
        SetUpGraphics(EnbW3DAssetManager.Instance!);
        _input = true;
        EnbInputHandlers.Initialize(host.Input, host.Files);            // 00527198
        EnbInputHandlers.SetKeyRepeat(false);                           // 0052719E
        EnbSplashScreen.Show(false);                                    // 00527285
        TakeOptions(0);                                                 // 005272D8
        _sound = true;
        host.StartSound();                                              // 0052730A
        EnbSpeechChannels.Start();                                      // 00527332
        EnbPacketFactory.Install();
        var kernel = Kernel = new EnbKernel(host.System);               // 00527366
        kernel.Start();
        kernel.Draws0D = true;
        _messages = true;
        EnbWindowMessages.Register(2, s_destroy);
        EnbWindowMessages.Register(0x10, s_close);
        if (host.Films is { } player)
        {
            var films = new EnbFilmTask(player);                        // 0052738E
            films.Add(EnbFilmTask.First);
            kernel.Add(films);
            kernel.BringToFront(films);
        }

        EnbTextStyleManager.Instance = new EnbTextStyleManager(host.Files);     // 0052742E
        EnbAttachedTexts.Instance = new EnbAttachedTexts();
        EnbTextSoundList.Instance = new EnbTextSoundList();                     // 00527478
        EnbInterfaceLayoutMap.Instance = new EnbInterfaceLayoutMap(host.Files);
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(host.Files)); // 0052752D
        _ = EnbBuffDatabase.Count;                                              // 0052755C
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(host.Files, () => host.TutorialCompleted));      // 00527593
        EnbStarbaseLights.Start(host.Files);                                    // 005275CD (00764480, 00764510)
        IEnbBrowserLinks.Instance = host.Browser;                               // 005275E8
        kernel.Add(new EnbMenuTask(host.MakeLogin));                            // 0052762A
    }

    /// <summary>What RunClient sets for the graphics as soon as they are there. By itself also for the rigs of the tests, which make the graphics without the rest of the client: without it no model knows its sort levels, and what glows is
    /// drawn before what it lies on.</summary>
    public static void SetUpGraphics(EnbW3DAssetManager assets)
    {
        var dx8 = assets.Dx8!;
        EnbWW3D.MeshRenderer!.TriangleSorting = false;                  // 005270E9: 00919050(0); it has no meshes yet that would have to be made anew
        EnbMeshModelClass.ShaderSortLevels = true;                      // 005270F5
        EnbMeshModelClass.PriGradientFix = false;                       // 005270FC
        dx8.SetGamma(1.2f, 0f, 1f, true);                               // 00442CCF
        EnbWW3D.SetNPatchLevel(dx8, 4);                                 // 00442D98
        dx8.InitLargeTextureReduction();                                // 0052723A
    }

    /// <summary>The host's: a character's options were read just now. When his file could not be read, that is what he began with (EnbPlayerFolder.BeganWith).</summary>
    public static Action<EnbOptionsManager>? OptionsRead { get; set; }

    /// <summary>The options of a character, or (0) those without a choice, in place of the ones there are; everything that asks g_OptionsManager gets them.</summary>
    internal static EnbOptionsManager TakeOptions(long avatar)
    {
        var graphics = EnbNextRenderSettings.Current.ClampLikeRetail();
        var defaults = new EnbGraphicsDefaults(graphics.PolyBudget, graphics.LandPolyBudget, graphics.LandLod, graphics.TextureReduction);
        // When they cannot be read the ones there are stay: whoever holds g_OptionsManager goes on asking it.
        var read = avatar == 0 ? EnbOptionsManager.WithoutChoice(defaults) : EnbOptionsManager.Load(avatar, defaults, EnbGameFiles.Factory);
        var before = Options;
        Options = read;
        if (avatar != 0) OptionsRead?.Invoke(Options);
        EnbInterfaceTooltip.Options = Options;
        EnbTextStyleManager.Options = new FontOptions(Options);
        before?.Destroy();
        return Options;
    }

    internal static void EndOptions()
    {
        EnbInterfaceTooltip.Options = null;
        EnbTextStyleManager.Options = null;
        Options?.Destroy();
        Options = null;
    }

    /// <summary>What the fonts want of the options.</summary>
    private sealed unsafe class FontOptions(EnbOptionsManager options) : IEnbFontOptions
    {
        public EnbHeapString* FindOption(ReadOnlySpan<byte> name)
        {
            var option = options.FindString(name);
            return option == null ? null : &option->Value;
        }

        public void Save() => SaveOptions(options);
    }

    /// <summary>007F8EF0, into the player's file. Those without a choice belong to nobody: retail would write them as player0_options.ini, which no character has.</summary>
    internal static void SaveOptions(EnbOptionsManager options)
    {
        if (options.Player78 != 0 && EnbIniClass.WritingFiles is { } writing) options.Save(EnbGameFiles.Factory, writing);
    }

    /// <summary>From 005276F0 on: backwards. Not as in retail: each step is tried by itself, and it can be called behind a start that failed; the task in front goes also when it would not leave (0044330A), for a film or a login that is still
    /// there would keep all it has.</summary>
    public void End()
    {
        if (Kernel is { } kernel)
        {
            Step("the tasks", kernel.LeaveAll);
            Step("the kernel", kernel.Destroy);
            Kernel = null;
        }

        if (_messages)
        {
            EnbWindowMessages.Unregister(2, s_destroy);
            EnbWindowMessages.Unregister(0x10, s_close);
            _messages = false;
        }

        Step("the lights of the stations", EnbStarbaseLights.End);      // 005276E9
        Step("the tutorials", EnbTutorialManager.End);                  // 00527729
        Step("the buffs", EnbBuffDatabase.Forget);
        Step("the personalities", static () => EnbPersonalityManager.SetCurrent(null));
        Step("the sounds of the texts", static () =>
        {
            EnbTextSoundList.Instance?.Destroy();                       // 005277BC
            EnbTextSoundList.Instance = null;
        });
        Step("the layouts", () =>
        {
            EnbInterfaceLayoutMap.Instance?.Destroy(host.Files);
            EnbInterfaceLayoutMap.Instance = null;
        });
        Step("the attached texts", static () =>
        {
            EnbAttachedTexts.Instance?.Destroy();
            EnbAttachedTexts.Instance = null;
        });
        Step("the text styles", static () =>
        {
            EnbTextStyleManager.Instance?.Destroy();
            EnbTextStyleManager.Instance = null;
        });
        if (_sound)
        {
            Step("the speech", EnbSpeechChannels.End);
            Step("the sound", host.EndSound);
            _sound = false;
        }

        Step("the options", EndOptions);
        // Retail frees the assets and ends their manager here (005278BA, 005278E2), before the browser and the display (00527912): the host's EndGraphics does the three in this order, so the pages go first here.
        Step("the browser", () =>
        {
            (IEnbBrowserLinks.Instance as EnbBrowserLinks)?.End();      // 005278FE, 00527908
            IEnbBrowserLinks.Instance = null;
        });
        if (_graphics) Step("the graphics", host.EndGraphics);
        _graphics = false;
        if (!_input) return;
        Step("the input", EnbInputHandlers.Shutdown);
        _input = false;
    }

    private void Step(string name, Action step)
    {
        try { step(); }
        catch (Exception fault)
        {
            try { host.Failed(name, fault); }
            catch (Exception) { }           // who writes it down is no reason to stop
        }
    }
}
