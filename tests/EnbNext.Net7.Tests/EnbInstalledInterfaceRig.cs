using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What a window needs, made from the installed client: its models, layout files, text styles and fonts, on a device whose GL answers nothing. For the tests of the
/// windows; the test class stands in <see cref="EnbSharedGlobalsCollection"/>.</summary>
internal sealed unsafe class EnbInstalledInterfaceRig : IDisposable
{
    private readonly bool _sortLevels = EnbMeshModelClass.ShaderSortLevels, _gradientFix = EnbMeshModelClass.PriGradientFix;
    private readonly EnbRetailReport.DiagnosticQueue? _report = EnbRetailReport.DiagnosticManager;
    private readonly EnbTextStyleManager? _styles = EnbTextStyleManager.Instance;
    private readonly EnbInterfaceLayoutMap? _layouts = EnbInterfaceLayoutMap.Instance;
    private readonly EnbAttachedTexts? _texts = EnbAttachedTexts.Instance;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly EnbKeyboardHandler? _keys = EnbInputHandlers.Keyboard;
    private readonly EnbInputState? _input = EnbInputHandlers.State;
    private readonly int _repeats = EnbInputHandlers.KeyRepeatCount;
    private readonly EnbTextSoundList? _sounds = EnbTextSoundList.Instance;
    private readonly EnbTextSoundList _ownSounds = new();
    private readonly EnbTutorialManager? _tutorials = EnbTutorialManager.Current;
    private readonly EnbTutorialManager _ownTutorials;
    private readonly IEnbFileFactory? _effects = EnbEffectFactory.FileFactory;
    private readonly EnbPersonalityManager? _people = EnbPersonalityManager.Current;
    private readonly (IEnbFontOptions?, IEnbMainViewOptions?) _options = (EnbTextStyleManager.Options, EnbInterfaceTooltip.Options);
    private readonly bool _ownOptions;
    private readonly EnbReadFiles _read;
    private readonly IEnbFileFactory? _files = EnbClientGameObject.Files;

    /// <summary>The time all clocks of the client tell.</summary>
    public uint Now = 1000;
    /// <summary>The lines of the reports since the start, with the text of those that have one of their own.</summary>
    public readonly List<string> Said = [];
    public readonly IEnbFileFactory Files;

    /// <summary>What client.exe asks for in vain too, by the address of the text: whichever the model is.</summary>
    private static readonly string[] s_inVain =
    [
        "ATTACH",            // 00B95074: every model that becomes a part of a ship is asked for it, and few have one
        "ROOTTRANSFORM",       // 00B6F8DC: the root is what is meant
    ];

    private readonly EnbRenderObjClass.MissingBone? _missing = EnbRenderObjClass.BoneIsMissing;
    private readonly List<(string Bone, string Model)> _notThere = [];

    // No garbage for the ones that are known: a quiet frame may ask for one each time.
    private void BoneIsMissing(EnbRenderObjClass model, ReadOnlySpan<char> bone)
    {
        foreach (string known in s_inVain)
            if (bone.Equals(known, StringComparison.OrdinalIgnoreCase)) return;
        if (bone.Length > 7 && bone.StartsWith("TRACTOR", StringComparison.Ordinal)) return; // net7proxy.exe writes this name without its 0 (004019E0), so the effect's id is read as more of it; the beam starts at the root, as in retail
        string name = model.GetName() ?? "";
        foreach (var (known, of) in _notThere)
            if (bone.Equals(known, StringComparison.OrdinalIgnoreCase) && name == of) return;
        _notThere.Add((bone.ToString(), name));
    }

    public EnbW3DAssetManager Assets => EnbRetailHost.Current!.Assets;

    private EnbInstalledInterfaceRig(EnbNext.Rendering.OpenGL.EnbGlApi gl, int width, int height)
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!));
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => Said.Add(line + (text.Text is { } own ? " " + Encoding.Latin1.GetString(own) : ""));
        if (!EnbRetailHost.Start(gl, Files, EnbOneRetailHostTests.ClientExecutable, null, width, height)) throw new InvalidOperationException(EnbRetailHost.Diagnostic);
        OnDriver?.UseProgram(EnbRetailHost.Program);
        EnbClientStart.SetUpGraphics(Assets);
        EnbTimerOrigin.Reset(() => Now);
        EnbTimerOrigin.GetMilliseconds();
        Assets.AutoLoad = true;
        EnbClientGameObject.Files = Files;
        EnbDynamicBackgroundData.Forget();
        EnbGadget.ForgetTooltips(); // other tests have read theirs
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0f, 0f);
        EnbInputHandlers.Keyboard = new EnbInterfaceTextTestSetup.Keys();
        EnbInputHandlers.KeyRepeatCount = 0; // a line that a test left active has one
        EnbInputHandlers.State ??= new EnbInputState();
        EnbTextSoundList.Instance = _ownSounds;
        EnbEffectFactory.FileFactory = Files;
        _read = new EnbReadFiles();
        EnbReadFiles.Legos = null; // the client asserts that nobody has read it before him
        // cbasset.ini is read when the first object asks (006F39F0 into 00BE6CF0, 007251C0 into 00BE7D00), not at the start: a test before this one can have asked.
        EnbReadFiles.Radii = EnbReadFiles.Mounts = null;
        if (EnbClientStart.Options is null)
        {
            EnbClientStart.TakeOptions(0);
            _ownOptions = true;
        }

        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(Files));
        EnbTextStyleManager.Instance = new EnbTextStyleManager(Files);
        EnbInterfaceLayoutMap.Instance = new EnbInterfaceLayoutMap(Files);
        EnbAttachedTexts.Instance = new EnbAttachedTexts();
        EnbTutorialManager.SetCurrent(_ownTutorials = new EnbTutorialManager(Files));
        Said.Clear();
        EnbRenderObjClass.BoneIsMissing = BoneIsMissing;
    }

    /// <summary>The time goes on, as at the start of a frame.</summary>
    public void Pass(uint milliseconds)
    {
        Now += milliseconds;
        Assets.Dx8!.SetSyncTime(EnbTimerOrigin.GetMilliseconds());
    }

    public static string TextOf(EnbInterfaceTextElementRenderObj element) => Encoding.Latin1.GetString(element.Style.String08.Text);

    /// <summary>The name of the colour a text is drawn in: +0x494, not only that of its style.</summary>
    public static string ColourOf(EnbInterfaceTextElementRenderObj text)
    {
        var (colour, drawn) = (text.Colour1E0!, text.Colour494 * 255f);
        string name = Encoding.Latin1.GetString(colour.Name.Text);
        return MathF.Abs(drawn.X - colour.Red) < 0.51f && MathF.Abs(drawn.Y - colour.Green) < 0.51f && MathF.Abs(drawn.Z - colour.Blue) < 0.51f ? name : FormattableString.Invariant($"{name}, but drawn {drawn.X:F0} {drawn.Y:F0} {drawn.Z:F0}");
    }

    /// <summary>For tests that look at the picture: the driver of the card, whose window has the size of the rig; null: no picture.</summary>
    internal static EnbNext.Rendering.OpenGL.EnbGlApi? OnDriver;

    /// <summary>Runs a test with one.</summary>
    public static void With(Action<EnbInstalledInterfaceRig> body, int width = 1024, int height = 768)
    {
        var gl = OnDriver ?? new EnbNext.Rendering.OpenGL.EnbGlApi(new(EnbNext.Rendering.OpenGL.EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve);
        using var rig = new EnbInstalledInterfaceRig(gl, width, height);
        body(rig);
        /*ASK*/Assert.True(rig._notThere.Count == 0, "asked for, and not in the model, so the root was taken: " + string.Join(", ", rig._notThere));
    }

    public void Dispose()
    {
        EnbRenderObjClass.BoneIsMissing = _missing;
        EnbAttachedTexts.Instance!.Destroy();
        if (EnbTutorialManager.Current == _ownTutorials) EnbTutorialManager.End();
        EnbTutorialManager.SetCurrent(_tutorials);
        EnbInterfaceLayoutMap.Instance!.Destroy(Files);
        EnbTimerOrigin.Reset();
        EnbAttachedTexts.Instance = _texts;
        EnbInterfaceLayoutMap.Instance = _layouts;
        // Its fonts: retail's are there until the process ends, and nothing of the port lets them go.
        var own = EnbTextStyleManager.Instance!;
        foreach (var font in own.Fonts)
        {
            font.Font?.Release();
            font.Font = null;
        }
        EnbTextStyleManager.Instance = _styles;
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.Keyboard = _keys;
        EnbInputHandlers.KeyRepeatCount = _repeats;
        EnbInputHandlers.State = _input;
        _ownSounds.Destroy(); // it holds the sounds whose time is not over
        EnbTextSoundList.Instance = _sounds;
        EnbClientGameObject.Files = _files!;
        EnbEffectFactory.FileFactory = _effects;
        _read.Dispose();
        EnbPersonalityManager.SetCurrent(_people);
        if (_ownOptions) EnbClientStart.EndOptions();
        (EnbTextStyleManager.Options, EnbInterfaceTooltip.Options) = _options;
        EnbDynamicBackgroundData.Forget();
        EnbGadget.ForgetTooltips();
        EnbRetailHost.Stop();
        (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix) = (_sortLevels, _gradientFix);
        EnbRetailReport.DiagnosticManager = _report;
    }
}
