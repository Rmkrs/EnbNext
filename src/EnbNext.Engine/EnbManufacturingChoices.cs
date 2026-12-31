using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The five pictures of one step at the terminal of the manufacturing (0x4C bytes; ui_manu_util.cpp, 005B73C0..005B79C0, decompile i270E, raw where it says so): what can be chosen there comes one after another, a tenth of a second each,
/// and goes in the same way. Managed, as the gadgets it owns.</summary>
public sealed class EnbManufacturingChoices
{
    /// <summary>00B81EB8: ui_manu_util.cpp.</summary>
    private const uint File = 0x00B81EB8;

    public const int Count = 5;
    /// <summary>From one picture to the next (00AE74F8).</summary>
    private const float Pace = 0.1f;

    /// <summary>+0: the buttons; +0x14: their frames, counted.</summary>
    private readonly EnbUiButtonGadget?[] _buttons00 = new EnbUiButtonGadget?[Count];
    private readonly EnbRenderObjClass?[] _frames14 = new EnbRenderObjClass?[Count];
    /// <summary>+0x28: which one each stands for; -1 none.</summary>
    private readonly int[] _choices28 = [-1, -1, -1, -1, -1];
    /// <summary>+0x3C: 1 they come, -1 they go, 0 they stay; +0x40: which is next; +0x44: the time since the last one.</summary>
    public int Way3C { get; private set; }
    private int _next40;
    private float _time44;
    /// <summary>+0x48: how deep it is: 0 the first step.</summary>
    private readonly int _depth48;

    /// <summary>005B73C0(depth) (RET 4).</summary>
    public EnbManufacturingChoices(int depth) => _depth48 = depth;

    public EnbUiButtonGadget? GetButton(int place) => _buttons00[place];
    public EnbRenderObjClass? GetFrame(int place) => _frames14[place];
    public int GetChoice(int place) => _choices28[place];

    internal void SetPlace(int place, EnbUiButtonGadget? button, EnbRenderObjClass? frame) => (_buttons00[place], _frames14[place]) = (button, frame);

    /// <summary>005B7430: the buttons are its own.</summary>
    public void Destroy()
    {
        for (int i = 0; i < Count; i++)
        {
            if (_buttons00[i] is { } button) EnbGadget.Destroy(button);
            _buttons00[i] = null;
            _frames14[i]?.ReleaseRef();
            _frames14[i] = null;
        }
    }

    private void SetShown(int place, bool on)
    {
        _buttons00[place]?.SetHidden(!on);
        _frames14[place]?.SetHidden(!on);
    }

    /// <summary>005B74F0(at once) (RET 4): away, or on their way.</summary>
    public void Hide(bool atOnce)
    {
        if (!atOnce)
        {
            Way3C = -1;
            _time44 = 0f;
            return;
        }
        for (int i = 0; i < Count; i++)
        {
            _buttons00[i]?.SetEnabled(false);
            SetShown(i, false);
        }
    }

    /// <summary>005B7570(absent, first, second) (RET 0xC; the ends raw): the choices that are there, close together, each with its picture; they come from the first one on. A step before it that is not chosen is asserted (lines 0x6B, 0x71, 0x72). A
    /// picture that is not installed leaves the one of before.</summary>
    public void Show(ReadOnlySpan<bool> absent, int first, int second)
    {
        int place = 0;
        for (int i = 0; i < Count; i++)
        {
            if (absent[i] || _buttons00[i] is null) continue;
            if (_depth48 > 0 && first < 0) EnbRetailReport.ReportAssertionFailure(0x00B81EA8, File, _depth48 == 1 ? 0x6B : 0x71);
            if (_depth48 > 1 && second < 0) EnbRetailReport.ReportAssertionFailure(0x00B81E98, File, 0x72);
            // A place whose own button is not there ends the client in retail.
            if (_buttons00[place] is { } button)
            {
                var texture = _depth48 switch { 0 => FindPicture(button, 0, i, 0, 0), 1 => FindPicture(button, 1, first, i, 0), _ => FindPicture(button, 2, first, second, i) };
                if (texture is not null) button.SetTexture(texture);
                texture?.ReleaseRef();
                button.SetEnabled(true);
            }
            _choices28[place] = i;
            SetShown(place++, false);
        }
        for (; place < Count; place++)
        {
            _choices28[place] = -1;
            _buttons00[place]?.SetEnabled(false);
            SetShown(place, false);
        }
        Way3C = 1;
        _next40 = 0;
        _time44 = 0f;
    }

    /// <summary>005B7880 (raw at its start), once a frame.</summary>
    public void Step()
    {
        if (Way3C == 0) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        _time44 = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f) + _time44;
        if (!(_time44 >= Pace)) return;
        _time44 -= Pace;
        if (Way3C == 1)
        {
            if (_next40 < Count && _buttons00[_next40] is { } button && button.IsEnabled()) SetShown(_next40++, true);
            else Way3C = 0;
        }
        else if (--_next40 < 0) Way3C = _next40 = 0;
        else
        {
            _buttons00[_next40]?.SetEnabled(false);
            SetShown(_next40, false);
        }
    }

    /// <summary>In line in 005B7570 and 005B42F0: the picture "IM_%d%d%d.tga" with the tooltip "ICON_%d%d%d" of the section UI_MANUFACTURE, by as many numbers as it is deep; for -1 the one of a step that is open. Counted; null when it is not
    /// installed.</summary>
    internal static EnbTextureClass? FindPicture(EnbGadget button, int depth, int first, int second, int third)
    {
        Span<byte> tooltip = stackalloc byte[0x40];
        tooltip.Clear();
        if (depth < 0) "ICON_DEFAULT"u8.CopyTo(tooltip);
        else
        {
            var line = new EnbCrtSnprintf(tooltip, depth switch { 0 => "ICON_%d\0"u8, 1 => "ICON_%d%d\0"u8, _ => "ICON_%d%d%d\0"u8 });
            line.Int(first);
            if (depth > 0) line.Int(second);
            if (depth > 1) line.Int(third);
            line.End();
        }
        button.Flags2C &= ~0x40u;
        button.SetLocalizedTooltip("UI_MANUFACTURE\0"u8, tooltip);
        var texture = EnbW3DAssetManager.Instance!.GetTexture(depth switch { < 0 => "IM_default.tga", 0 => $"IM_{first}.tga", 1 => $"IM_{first}{second}.tga", _ => $"IM_{first}{second}{third}.tga" }, 0, 0, true);
        if (texture is null) return null;
        if (!texture.Loaded) texture.LoadForeground();
        if (!ReferenceEquals(texture.Surface, texture.Dx8.MissingTexture)) return texture; // 0094BAD0
        texture.ReleaseRef();
        return null;
    }
}
