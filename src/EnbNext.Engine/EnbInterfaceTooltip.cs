using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The tooltip of a view (0x70 bytes, 006AB320; tooltip.cpp): it watches the gadget under the mouse, and shows its text after a while in a dynamic window at the mouse. Every view
/// with an interface has one (+0x30). <para>The parts of the file nothing of the client calls: 006AB850 (hide), 006AB890 (off), 006ABC10, 006AC180, 006AC1C0, 006AC200, 006AC340, 006AC5C0.
/// 006AC280 is the tutorial's.</para> <para>Managed: made once with its view. Shown, each line is a row and an element. Type: +0x70.</para></summary>
public sealed unsafe class EnbInterfaceTooltip
{
    /// <summary>00B91938: tooltip.cpp.</summary>
    private const uint File = 0x00B91938;
    /// <summary>The lines there can be.</summary>
    public const int MaxLines = 20;
    /// <summary>The milliseconds before a tooltip comes, and those of a gadget with the flag 0x40; the option is a part of a hundred of them.</summary>
    private const int Delay = 0x4B0, ShortDelay = 0x4B0 - 0x492;

    /// <summary>00BE8B38 g_OptionsManager, of which only Interface_Tooltip_Delay is asked. None: 0, as for an option it does not have.</summary>
    public static IEnbMainViewOptions? Options;

    /// <summary>+0.</summary>
    private readonly EnbUiView _view00;
    /// <summary>+4: the gadget under the mouse.</summary>
    private EnbGadget? _gadget04;
    /// <summary>+8: when its tooltip comes.</summary>
    private uint _due08;
    /// <summary>+0xC: it is shown.</summary>
    private bool _shown0C;
    /// <summary>+0xD: Alt was down when the mouse came, or <see cref="ShowNow"/>: at once, and it stays while the gadget is held.</summary>
    private bool _forced0D;
    /// <summary>+0xE: the gadget's name in place of the text.</summary>
    private bool _name0E;
    /// <summary>+0x14: the window.</summary>
    private EnbDynamicWindow? _window14;
    /// <summary>+0x18: where the mouse was.</summary>
    private Vector2 _mouse18;
    /// <summary>+0x20: a text for each line, counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _lines20 = new EnbInterfaceTextElementRenderObj?[MaxLines];
    /// <summary>The object on 006ABC60's stack that cuts the text into lines.</summary>
    private readonly EnbTextWrap _wrap = new();

    /// <summary>+0xF: the option for the delay is not asked. The screen of the class (00574F9B) sets it on the view of the characters, for good.</summary>
    public bool NoOption0F;

    // +0x10, the tooltip off, is 0 from the constructor on: only 006AB890, 006AB850 and 006AC1C0, which nothing calls, would write it.

    /// <summary>Next's own, "Tooltips in a fixed position": the middle of a tooltip of that size, in place of one at the mouse; null: as in retail.</summary>
    internal static Func<Vector2, Vector2?>? OwnPlace;

    /// <summary>+4.</summary>
    public EnbGadget? Gadget04 => _gadget04;
    /// <summary>+0xC.</summary>
    public bool IsShown => _shown0C;
    /// <summary>+0x14.</summary>
    public EnbDynamicWindow Window14 => _window14!;
    /// <summary>+0x20: the text of a line.</summary>
    public EnbInterfaceTextElementRenderObj Line(int line) => _lines20[line]!;

    /// <summary>006AB320(view) (RET 4): the window "TOOLTIPS" (00B91924) on level 2, and 20 texts of "TOOLTIP_FONT" (00B91914).</summary>
    public EnbInterfaceTooltip(EnbUiView view)
    {
        _view00 = view;
        _window14 = new EnbDynamicWindow("TOOLTIPS\0"u8);
        _window14.SetSortLevel(2);
        for (int i = 0; i < MaxLines; i++) _lines20[i] = new EnbInterfaceTextElementRenderObj("TOOLTIP_FONT\0"u8, null, null);
    }

    /// <summary>006AB4D0, the destructor.</summary>
    public void Destroy()
    {
        SetGadget(null);
        foreach (ref var line in _lines20.AsSpan())
        {
            line?.ReleaseRef();
            line = null;
        }
        _window14?.ReleaseRef();
        _window14 = null;
        _wrap.Destruct();
    }

    /// <summary>UiTooltipControllerUpdate 006AB5B0 (fastcall): each frame. The gadget under the mouse that is enabled, or else any; one without a text is none.</summary>
    public void Update()
    {
        if (_view00.Gadgets2C is not { } gadgets) return;
        var under = EnbGadget.FindUnderMouse(gadgets, false, true) ?? EnbGadget.FindUnderMouse(gadgets, false, false);
        if (under is not null && TextOf(under) == null) under = null;
        if (under != _gadget04)
        {
            SetGadget(under);
            return;
        }
        if (under is null) return;
        if (!_forced0D && (EnbGadget.StickyLeft == under || EnbGadget.StickyRight == under))
        {
            // Held: gone, and twice the time from now on.
            Hide();
            _due08 = EnbTimerOrigin.GetMilliseconds() + DelayOf(under, 2);
        }
        if (_shown0C)
        {
            under.Slot20(0);
            if ((under.Flags2C >> 7 & 1) != 0)
            {
                Hide();
                Show();
            }
            else Place();
            // Its layer is the top one.
            var sort = new EnbLocalInterfaceSort(_view00, true);
            try
            {
                if (_window14!.GetScene() is null) _window14.AddToScene(_view00.GetScene());
            }
            finally
            {
                sort.Close();
            }
        }
        else if (_due08 <= EnbTimerOrigin.GetMilliseconds()) Show();
        under.Flags2C &= 0xFFFFFF7F;
    }

    /// <summary>006AB8C0 (raw): the tooltip of the gadget under the mouse comes with the next step. The window of the buffs asks for it when one is clicked (00561030).</summary>
    public void ShowNow()
    {
        if (_gadget04 is null) return;
        _due08 = EnbTimerOrigin.GetMilliseconds();
        _forced0D = true;
    }

    private byte* TextOf(EnbGadget gadget) => _name0E ? gadget.Name24 : gadget.GetTooltip();

    // OptionsManagerGetFloat 00415E6F("Interface_Tooltip_Delay" 00B83754) * the time * 0.01, cut.
    private uint DelayOf(EnbGadget gadget, int times)
    {
        int time = ((gadget.Flags2C >> 6 & 1) != 0 ? ShortDelay : Delay) * times;
        return NoOption0F ? (uint)time : PartOf(time);
    }

    private static uint PartOf(int time) => unchecked((uint)(int)EnbX87.Ftol((float)((Options?.GetFloat("Interface_Tooltip_Delay") ?? 0f) * time) * 0.01f));

    /// <summary>So many milliseconds it takes now, for the tooltips of Next's own windows: 12 for each step of the option.</summary>
    internal static uint DelayNow => PartOf(Delay);

    /// <summary>What 006AB5B0, 006AB930 and 006AB850 have of their own: the rows let go, out of the scene, the gadget's flag 0x100 clear.</summary>
    private void Hide()
    {
        if (!_shown0C) return;
        _window14!.Clear(false);
        _window14.RemoveFromScene();
        if (_gadget04 is not null) _gadget04.Flags2C &= 0xFFFFFEFF;
        _shown0C = false;
        _forced0D = false;
    }

    /// <summary>006AB930(gadget) (thunk 00410E15, RET 4; raw): another gadget, or none. The client hears of one whose name was shown. A mouse that moved since the last time leaves none: the
    /// next frame asks again. With Alt down (0042EC60(0x12, 0)) it comes at once, and as the gadget's name when the client's byte +0x10 is set.</summary>
    public void SetGadget(EnbGadget? gadget)
    {
        if (_gadget04 is { } before)
        {
            if (_name0E) _view00.AsClientView()?.Client4C?.SendGadgetControl(0x10, before.Name24);
            Hide();
            EnbSignalMap.Interface.Disconnect<EnbDestroyGadgetEvent>(before.SignalKey, this, s_gone);
        }
        _forced0D = false;
        _name0E = false;
        _gadget04 = gadget;
        _due08 = 0;
        if (gadget is null) return;
        gadget.Slot20(1);
        if (_view00.GetMouse() is { } mouse)
        {
            var at = mouse.Place14;
            if (!(_mouse18.Y == at.Y) || !(_mouse18.X == at.X))
            {
                _mouse18 = at;
                _gadget04 = null;
                return;
            }
        }
        _due08 = EnbTimerOrigin.GetMilliseconds() + DelayOf(gadget, 1);
        EnbSignalMap.Interface.Connect(gadget.SignalKey, this, s_gone);
        if (!EnbInputHandlers.KeyboardQuery(0x12, 0)) return;
        if (gadget.Name24 != null && _view00.AsClientView()?.Client4C is { } client) _name0E = client.ShowsGadgetNames10;
        _due08 = EnbTimerOrigin.GetMilliseconds();
        _forced0D = true;
    }

    private static readonly EnbSignalHandler<EnbDestroyGadgetEvent> s_gone = OnGadgetGone;

    /// <summary>006AB8F0(event, gadget) (thunk 00405CC7, RET 8): the gadget goes; another one than its own is reported ("CurGadget == gadget" 00B91968, line 0xD2).</summary>
    private static void OnGadgetGone(object target, ref EnbDestroyGadgetEvent e, nuint key, object? sender)
    {
        var tooltip = (EnbInterfaceTooltip)target;
        if (tooltip._gadget04 != e.Gadget) EnbRetailReport.ReportFailIfTriggered(0x00B91968, File, 0xD2);
        else tooltip.SetGadget(null);
    }

    /// <summary>006ABC60 (thunk 00402ED2; raw): the text in lines: 100 wide, and 50 more each time up to 600, until there are not more lines than tries, or than line breaks of its own and
    /// one. More than 20 are reported ("lines &gt; MAX_LINES" 00B91980, line 0x14B) and left out. A gadget that is not enabled has the other colour.</summary>
    private void Show()
    {
        if (_shown0C || _gadget04 is not { } gadget) return;
        _wrap.Font28 = _lines20[0]!.Font;
        byte* text = TextOf(gadget);
        int width = 100, tries = 0, lines;
        while (true)
        {
            _wrap.Wrap(text, width, 0);
            lines = _wrap.LineCount;
            tries++;
            if (lines <= tries || lines <= _wrap.Breaks20 + 1)
            {
                if (lines <= MaxLines) break;
                EnbRetailReport.ReportFailIfTriggered(0x00B91980, File, 0x14B);
                lines = MaxLines;
                break;
            }
            if (width < 600) width += 50;
            if (tries < MaxLines) continue;
            lines = MaxLines;
            break;
        }
        for (int i = 0; i < lines; i++)
        {
            var element = _lines20[i]!;
            byte* line = _wrap.Line(i);
            element.SetTextWidgetText(line == null ? default : new ReadOnlySpan<byte>(line, EnbStringEditor.StrLen(line) + 1), 2);
            element.SetActiveColour(!gadget.IsEnabled());
            var made = new EnbDynamicObject(element, EnbDynamicElement.GrowX | EnbDynamicElement.GrowY);
            _window14!.Add(made, i);
            made.ReleaseRef();
        }
        Place();
        _shown0C = true;
        gadget.Flags2C |= 0x100;
        _wrap.Destruct();
    }

    /// <summary>006ABE90 (thunk 00410663; raw): with its lower left corner 3 units beside the mouse; without a mouse, once, on the gadget's box.</summary>
    private void Place()
    {
        var window = _window14!;
        Vector2 middle;
        if (OwnPlace is { } own && own(window.GetSize()) is { } fixedPlace)
        {
            window.LayOut(window.GetSize());
            middle = fixedPlace;
        }
        else if (_view00.GetMouse() is { } mouse)
        {
            middle = _view00.ToInterface(mouse.Place14);
            var size = window.GetSize();
            window.LayOut(size);
            middle = new Vector2((float)(size.X * 0.5f + middle.X) - 3f, (float)(size.Y * 0.5f + middle.Y) - 3f);
        }
        else
        {
            if (window.GetScene() is not null) return;
            _gadget04!.GetBox(out var box);
            var size = window.GetSize();
            window.LayOut(size);
            middle = new Vector2(box.Center.X, (float)(size.Y * 0.5f + box.Extent.Y) + box.Center.Y);
        }
        window.CentreOn(ref middle);
    }
}
