using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the last screen has of the login task (tsk_login.cpp).</summary>
public interface IEnbEndScreenTask : IEnbCharacterViewTask
{
    /// <summary>007693E0: the client ends (+0x24 = 0x11).</summary>
    void End();
}

/// <summary>The last screen of the client (0xD4 bytes, vtable 00AF5B70; ui_popupmsg.cpp 005DB670..005DBFA0), the login task's screen 0, a window on <see cref="EnbCharacterView"/>: five shops and the
/// site of the game to look at, and the way out, which it takes by itself after half a minute. Its model is end_screen00. Type: base +0x84, +0xD4. <para>Not called and not ported: 005DBEB0, the
/// address of a site, which stands inlined in 005DBD50.</para></summary>
public sealed class EnbEndScreen : EnbInterfaceWindow
{
    /// <summary>00B849A8: ui_popupmsg.cpp.</summary>
    private const uint File = 0x00B849A8;
    public const int SiteCount = 6, ActionExit = 7;
    /// <summary>How long it stays, in seconds (00AF5C14).</summary>
    private const float Stays = 30f;
    /// <summary>The longest frame that counts, in seconds (00AE7930).</summary>
    private const double LongestFrame = 0.5;

    private static ReadOnlySpan<byte> LayoutFile => "end_screen00.ini\0"u8;
    /// <summary>00B846BC.</summary>
    private static readonly string[] s_buttons = ["logo00", "logo01", "logo02", "logo03", "logo04", "ebweb", "exit"];

    /// <summary>00B846DC.</summary>
    private static ReadOnlySpan<byte> Site(int site) => site switch
    {
        0 => "http://www.ebgames.com/ebx/categories/products/product.asp?pf_id=224120\0"u8,
        1 => "http://www.gamestop.com/product.asp?product%5Fid=644886\0"u8,
        2 => "http://www.amazon.com/exec/obidos/ASIN/B000067O0P/qid=1027574831/sr=8-154/ref=sr_8_154/103-3882812-1780658\0"u8,
        _ => "http://www.enb-emulator.com\0"u8,
    };

    /// <summary>+0x84: the scene and the camera of the interface.</summary>
    private EnbRenderLayer _layer84 = new();
    /// <summary>+0xA8: the task; +0xAC: the view it stands on.</summary>
    private readonly IEnbEndScreenTask? _taskA8;
    /// <summary>+0xB0: the model, counted.</summary>
    public EnbRenderObjClass? ModelB0 { get; private set; }
    /// <summary>+0xB4: how long it is there, in seconds; below 0 before its first frame.</summary>
    public float TimeB4 { get; private set; } = -1f;
    /// <summary>+0xB8: the seven buttons, the list's.</summary>
    internal readonly EnbUiButtonGadget?[] ButtonsB8 = new EnbUiButtonGadget?[SiteCount + 1];

    /// <summary>EndScreenControllerCtor 005DB670(view, layer) (RET 8; raw).</summary>
    public EnbEndScreen(EnbCharacterView view, in EnbRenderLayer layer) : base(view, layer.Scene1C, 0xD4)
    {
        _layer84.Assign(in layer);
        _taskA8 = view.Task14 as IEnbEndScreenTask;
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(view); }
        finally { sort.Close(); }
    }

    private void Make(EnbCharacterView view)
    {
        view.DropMarkedModels();
        ModelB0 = EnbW3DAssetManager.Instance!.CreateRenderObj("end_screen00");
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        if (ModelB0 is { } model)
        {
            model.AddToScene(_layer84.Scene1C!);
            EnbAttachedTexts.Instance!.Add(model);
            for (int i = 0; i < s_buttons.Length; i++)
            {
                // The installed model has not all of them any more: such a button has no object, and nothing hits it.
                var part = model.GetSubObjectByName(s_buttons[i]);
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
                EnbEffectMaterials.SetEmissiveRecursive(part, 0.85f, 0.85f, 0.85f);
                ButtonsB8[i] = new EnbUiButtonGadget(part, in _layer84, 5, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
                Gadgets64.Add(ButtonsB8[i], i + 1, View48);
                part?.ReleaseRef();
            }
        }
        // Not as in retail, which goes on without the model and ends: the window stays empty and leads out.
        else EnbRetailReport.ReportFailIfTriggered(0x00B84948, File, 0);
        var e = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in e, ActionExit);
    }

    /// <summary>vt+0 005DB9C0 -&gt; 005DB9F0 (raw).</summary>
    protected override void Destruct()
    {
        CloseBase();
        EnbAttachedTexts.Instance!.Remove(ModelB0);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        ModelB0?.ReleaseRef();
        ModelB0 = null;
        _layer84.Release();
        base.Destruct();
    }

    /// <summary>vt+0x7C 005DBB00(view, open) (RET 8; raw): the model leaves the scene with the old view and comes back with the new one.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 is not null) ModelB0?.RemoveFromScene();
        SetViewBase(view, open);
        if (View48 is not null) ModelB0?.AddToScene(_layer84.Scene1C!);
    }

    /// <summary>vt+0x60 005DBB70 (raw), once a frame: how long it still stays. The first frame does not count.</summary>
    public override void Step()
    {
        if (TimeB4 < 0f) TimeB4 = 0f;
        else
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            double seconds = (dx8.TextureClock - dx8.PreviousTextureClock) * (double)0.001f;
            if (!(seconds < LongestFrame)) seconds = LongestFrame;
            TimeB4 = (float)(seconds + TimeB4);
            if (TimeB4 > Stays) _taskA8?.End();
        }
        if (ModelB0 is not { } model) return;
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var line = new EnbCrtSnprintf(text, "Exit in %d sec"u8);
        line.Int((int)((double)Stays - TimeB4 + 0.5));
        line.End();
        EnbAttachedTexts.Instance!.Get("EXIT_end_screen00\0"u8, model).SetTextWidgetText(text, 0);
    }

    /// <summary>vt+0x68 005DBD00(id) (RET 4; raw) with 005DBD50(site): the browser shows that site, and the client ends.</summary>
    public override bool OnAction(int id)
    {
        if (id is < 1 or > ActionExit) return false;
        if (id != ActionExit) IEnbBrowserLinks.Instance?.Show(Site(id - 1), false);
        _taskA8?.End();
        return true;
    }
}
