using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player has changed a font on this page (the event class 00B7D3B0, "OptionFontInterface").</summary>
public struct EnbFontChangedEvent;

/// <summary>The fonts (0x138 bytes, vtable 00AF4554, model OPT04A; ui_option_font.cpp 005CC350..005CE230): the file, the size and the two spacings of each of the fonts it was made for, alone or all alike. Each change is seen at once; "OK" keeps them in the
/// options, every other way out brings back what was there. Who shows them hears of each change (<see cref="EnbFontChangedEvent"/>). Not as in retail, which has the names and texts on its heap: managed, there are two at most. Not called: 005CDDD0. Type:
/// +0x138.</summary>
public sealed unsafe class EnbOptionFontsWindow : EnbOptionPage
{
    /// <summary>00B833CC: ui_option_font.cpp.</summary>
    private const uint File = 0x00B833CC;
    internal const int Ok = 2, Cancel = 3, Reset = 4, FirstSlider = 6, All = 0xC, Sliders = 5;
    private const int WhichFont = 0, WhichFile = 1, Scale = 2, Letters = 3, Rows = 4;

    /// <summary>00B832D8.</summary>
    private static readonly string[] s_parts = ["exit", "ok", "cancel", "resolution"];

    /// <summary>The rate and the least of the scale (00AF4520, 00AF451C), and what is below 0 of the two spacings.</summary>
    private const float ScaleStep = 0.1f, ScaleLeast = 0.5f;
    private const int LettersBelow = 3, RowsBelow = 0xC;

    /// <summary>What a font was when the page was made (0x10 bytes).</summary>
    private readonly record struct Font(uint File, float Scale, int Spacing, int Leading);

    /// <summary>+0xA0: all alike.</summary>
    internal EnbCheckGadget? AllA0 { get; private set; }
    /// <summary>+0xB4, +0xC8 what they run on, +0xDC their texts, both counted.</summary>
    private readonly EnbSliderGadget?[] _slidersB4 = new EnbSliderGadget?[Sliders];
    private readonly EnbRenderObjClass?[] _tracksC8 = new EnbRenderObjClass?[Sliders];
    private readonly EnbInterfaceTextElementRenderObj?[] _textsDC = new EnbInterfaceTextElementRenderObj?[Sliders];
    /// <summary>+0xF0 the names of the fonts, +0x100 what the player reads for them, +0x110 the title, each a C text; +0x120.</summary>
    private readonly byte[][] _namesF0, _shown100;
    private readonly byte[] _title110;
    private readonly Font[] _before120;
    /// <summary>+0x130: the font that is changed.</summary>
    internal int Font130 { get; private set; }
    /// <summary>+0x134: it closes with "OK".</summary>
    private bool _keeps134;

    internal EnbSliderGadget? Slider(int which) => _slidersB4[which];
    internal EnbRenderObjClass? Track(int which) => _tracksC8[which];
    internal EnbInterfaceTextElementRenderObj? Text(int which) => _textsDC[which];

    // DAT_00BE67B8
    private static EnbTextStyleManager Fonts => EnbTextStyleManager.Instance!;

    /// <summary>005CC350(client, names, texts, title) (RET 0x10): as many as both have.</summary>
    public EnbOptionFontsWindow(EnbSClient sclient, string[] names, string[] shown, string title) : base(sclient, 0x138, s_parts.Length)
    {
        int count = Math.Min(names.Length, shown.Length);
        (_namesF0, _shown100, _before120, _title110) = (new byte[count][], new byte[count][], new Font[count], Latin(title));
        for (int i = 0; i < count; i++)
        {
            (_namesF0[i], _shown100[i]) = (Latin(names[i]), Latin(shown[i]));
            _before120[i] = Now(i);
        }
    }

    private static byte[] Latin(string text) => Encoding.Latin1.GetBytes(text + "\0");

    private Font Now(int font)
    {
        var name = _namesF0[font];
        return new Font((uint)Fonts.GetFontFile(name), Fonts.GetFontScale(name), Fonts.GetFontSpacing(name), Fonts.GetFontLeading(name));
    }

    /// <summary>vt+0 005CC750 -&gt; 005CC780.</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < Sliders; i++)
        {
            _slidersB4[i]?.Detach();
            _slidersB4[i] = null;
            _tracksC8[i]?.ReleaseRef();
            _tracksC8[i] = null;
            _textsDC[i]?.ReleaseRef();
            _textsDC[i] = null;
        }

        base.Destruct();
    }

    /// <summary>vt+0x54 005CC9D0 (raw from 005CCCC4). One font alone has no choice of it.</summary>
    public override void Load()
    {
        if (!LoadModel("opt04a\0"u8, "fc_option_font.ini\0"u8)) return; // 00B83404, 00B8340C
        AddKey(0x1B, 0, ExitId);
        if (_namesF0.Length == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B833B4, File, 0x82);
            return;
        }

        var texts = EnbAttachedTexts.Instance!;
        texts.Get("title_opt_font\0"u8, Model84).SetTextWidgetText(_title110, 0); // 00B833A0
        for (int i = 0; i < s_parts.Length; i++) AddPageButton(i + 1, s_parts[i], null, "UI_OPTION_FONT\0"u8); // 00B8338C
        AllA0 = AddCheck("check00", All, default); // 00B83380
        bool alike = true;
        for (int i = 1; i < _namesF0.Length && alike; i++) alike = Now(i) == Now(0);
        AllA0!.SetOn(alike);
        if (_namesF0.Length < 2)
        {
            AllA0.SetEnabled(false);
            AllA0.SetHidden(true);
            texts.Get("same_opt_font\0"u8, Model84).SetHidden(true); // 00B83370
        }

        Span<byte> room = stackalloc byte[0x40];
        float line = LineOf(Model84!);
        for (int i = 0; i < Sliders; i++)
        {
            var text = texts.Get(Named(string.Create(CultureInfo.InvariantCulture, $"slider_text_opt_font_{i:00}"), room), Model84); // 00B83350
            text.AddRef();
            _textsDC[i] = text;
            var slider = _slidersB4[i] = AddSlider(i + FirstSlider, false);
            slider.Attach(Model84, true, i);
            WheelOnItsLine(slider, Model84!, line);
            _tracksC8[i] = Model84!.GetSubObjectByName(string.Create(CultureInfo.InvariantCulture, $"track{i:00}")); // 00B83344
            Show(i, true);
        }

        AddBack(true, Vector3.Zero);
    }

    /// <summary>005CD780(which, its range too) (RET 8; raw from 005CD96B): a slider as the font has it, and its text.</summary>
    private void Show(int which, bool range)
    {
        if (_slidersB4[which] is not { } slider)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8348C, File, 0x176);
            return;
        }

        var name = _namesF0[Font130];
        var text = _textsDC[which];
        Span<byte> room = stackalloc byte[0x100];
        switch (which)
        {
            case WhichFont:
                if (range) slider.SetRange(_shown100.Length, 1f, true);
                slider.SetValue(Font130, false);
                bool all = AllA0!.On64;
                if (!all) text?.SetTextWidgetText(_shown100[Font130], 0);
                text?.SetHidden(all);
                slider.SetHidden(all);
                _tracksC8[WhichFont]?.SetHidden(all); // retail goes on without one
                break;
            case WhichFile:
                if (range) slider.SetRange(Fonts.FontNames.Count, 1f, true);
                int file = Fonts.GetFontFile(name);
                slider.SetValue(file, false);
                // "font_" (00B83484) in front, whatever its case, and what is behind the first point are not shown. A font whose file is none ends retail here.
                string shown = Fonts.GetFontName((uint)file) ?? "";
                if (shown.StartsWith("font_", StringComparison.OrdinalIgnoreCase)) shown = shown[5..];
                if (shown.IndexOf('.') is >= 0 and var point) shown = shown[..point];
                Write(string.Create(CultureInfo.InvariantCulture, $"Select Font ({shown})"), room); // 00B83470
                break;
            case Scale:
                if (range) slider.SetRange(16f, 1f, true);
                float scale = Fonts.GetFontScale(name);
                Write($"Scale Font ({EnbTextStyleManager.OneDigit(scale)})", room); // 00B83458
                slider.SetValue((scale - ScaleLeast) / ScaleStep, false);
                break;
            case Letters:
                if (range) slider.SetRange(8f, 1f, true);
                int spacing = Fonts.GetFontSpacing(name);
                Write(string.Create(CultureInfo.InvariantCulture, $"Letter Spacing ({spacing})"), room); // 00B8343C
                slider.SetValue(spacing + LettersBelow, false);
                break;
            case Rows:
                if (range) slider.SetRange(18f, 1f, true);
                int leading = Fonts.GetFontLeading(name);
                Write(string.Create(CultureInfo.InvariantCulture, $"Line Spacing ({leading})"), room); // 00B83424
                slider.SetValue(leading + RowsBelow, false);
                break;
        }

        void Write(string words, Span<byte> to)
        {
            if (text is null) return;
            int length = Encoding.Latin1.GetBytes(words, to[..^1]);
            to[length] = 0;
            text.SetTextWidgetText(to[..(length + 1)], 0);
        }
    }

    private void ShowAll()
    {
        for (int i = 0; i < Sliders; i++) Show(i, false);
    }

    /// <summary>vt+0x5C 005CCFE0: kept, or as they were, which is told.</summary>
    public override void Close()
    {
        base.Close();
        if (_keeps134)
        {
            // Retail has one player and his options; here the fonts go into those of the player whose page it is.
            EnbTextStyleManager.Options = Options;
            Fonts.WriteFontOptions();
            return;
        }

        for (int i = 0; i < _namesF0.Length; i++) Fonts.ChangeFont(_namesF0[i], _before120[i].File, _before120[i].Scale, _before120[i].Spacing, _before120[i].Leading, false);
        Tell();
    }

    private void Tell()
    {
        EnbFontChangedEvent e = default;
        EnbSignalMap.Windows.Emit(Key, this, ref e);
    }

    /// <summary>vt+0x9C 005CD740.</summary>
    protected override void OnMoved()
    {
        foreach (var slider in _slidersB4) slider!.Layout(true);
        Show(WhichFont, false);
    }

    /// <summary>vt+0x68 005CD0C0(id) (RET 4; raw). It has no sound of its own.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId or Ok or Cancel:
                _keeps134 = id == Ok;
                Finish();
                return true;
            case Reset:
                Fonts.RestoreFont(_namesF0[Font130]);
                ShowAll();
                if (AllA0!.On64) MakeAlike();
                break;
            case FirstSlider + WhichFont:
                int font = (int)_slidersB4[WhichFont]!.Value_D4;
                Font130 = (uint)font < (uint)_namesF0.Length ? font : 0;
                ShowAll();
                return false;
            case FirstSlider + WhichFile:
                Change(WhichFile, new Font((uint)(int)_slidersB4[WhichFile]!.Value_D4, EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas));
                break;
            case FirstSlider + Scale:
                Change(Scale, new Font(EnbTextStyleManager.AsItWas, _slidersB4[Scale]!.Value_D4 * ScaleStep + ScaleLeast, EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas));
                break;
            case FirstSlider + Letters:
                Change(Letters, new Font(EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas, (int)_slidersB4[Letters]!.Value_D4 - LettersBelow, EnbTextStyleManager.AsItWas));
                break;
            case FirstSlider + Rows:
                Change(Rows, new Font(EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas, EnbTextStyleManager.AsItWas, (int)_slidersB4[Rows]!.Value_D4 - RowsBelow));
                break;
            case All:
                Show(WhichFont, false);
                if (!AllA0!.On64) return false;
                MakeAlike();
                break;
            default: return false;
        }

        Tell();
        return false;
    }

    // The font, or all of them.
    private void Change(int which, in Font to)
    {
        for (int i = 0; i < _namesF0.Length; i++)
            if (AllA0!.On64 || i == Font130) Fonts.ChangeFont(_namesF0[i], to.File, to.Scale, to.Spacing, to.Leading, false);
        Show(which, false);
    }

    /// <summary>005CDCC0: the others as this one.</summary>
    private void MakeAlike()
    {
        var now = Now(Font130);
        for (int i = 0; i < _namesF0.Length; i++)
            if (i != Font130) Fonts.ChangeFont(_namesF0[i], now.File, now.Scale, now.Spacing, now.Leading, false);
    }
}
