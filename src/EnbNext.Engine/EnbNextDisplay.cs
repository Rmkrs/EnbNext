using System.Globalization;
using System.Numerics;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the window and the card, for the pages of the graphics; none: these are retail's, which cannot change them.</summary>
    internal IEnbNextDisplay? OwnDisplay { get; set; }
}

/// <summary>Not in the original client: what the pages Graphics and Advanced Graphics ask of the host. What is chosen between <see cref="Begin"/> and <see cref="Commit"/> is seen at once and kept only then; <see cref="Cancel"/> gives back all of it.</summary>
internal interface IEnbNextDisplay
{
    void Begin();
    void Commit();
    void Cancel();

    /// <summary>The character may have a size and place of his own, and whether he has it now.</summary>
    bool CanChoose { get; }
    bool IsOwn { get; set; }
    string Character { get; }

    EnbDisplayChoice Size { get; set; }
    IReadOnlyList<EnbDisplayChoice> Sizes { get; }

    /// <summary>The scale of the interface; null: as 1, but never smaller than the system says for the screen.</summary>
    double? UiScale { get; set; }
    IReadOnlyList<double?> UiScales { get; }

    /// <summary>The pack of textures: a folder's name, null for the files beside the folders, "" for none.</summary>
    string? Textures { get; set; }
    IReadOnlyList<string?> TexturePacks { get; }

    /// <summary>The graphics card by its key; null: the system's. One that cannot be used leaves the old one, and <see cref="Fault"/> says why.</summary>
    string? Card { get; set; }
    IReadOnlyList<(string? Key, string Name)> Cards { get; }
    bool IsCardAtRestart { get; }
    string? Fault { get; }

    EnbEnhancedGraphicsOptions Enhanced { get; set; }

    /// <summary>The most turns in a second while the game is in front; off: the highest there is (<see cref="EnbNext.Client.EnbFrameRatePolicy.Highest"/>).</summary>
    (bool On, int PerSecond) Foreground { get; set; }

    /// <summary>The most turns in a second while another window is in front.</summary>
    (bool On, int PerSecond) Background { get; set; }
}

/// <summary>Not in the original client: the list a button of a page opens above itself, one line for each choice, the one in use in yellow. Its lines are made with the page and hidden until then.</summary>
internal sealed unsafe class EnbOwnDropdown
{
    private readonly EnbOptionPage _page;
    private readonly EnbAABoxClass _button;
    private readonly int _first;
    private readonly (EnbRenderObjClass Part, EnbInterfaceTextElementRenderObj Word, EnbUiButtonGadget Button)[] _lines;

    public int Count { get; private set; }
    public bool IsOpen => Count > 0;
    internal EnbUiButtonGadget Line(int i) => _lines[i].Button;
    internal EnbInterfaceTextElementRenderObj Word(int i) => _lines[i].Word;

    /// <param name="button">Where the button lies that opens it.</param>
    /// <param name="first">The id of its first line.</param>
    /// <param name="most">So many choices there can be.</param>
    /// <param name="parts">Whoever lets go of what is made here.</param>
    public EnbOwnDropdown(EnbOptionPage page, in EnbAABoxClass button, int first, int most, List<EnbRenderObjClass> parts)
    {
        (_page, _button, _first) = (page, button, first);
        var model = page.Model84!;
        int level = EnbAttachedTexts.Instance!.Get("ok_opt04a\0"u8, model).GetStaticSortLevel();
        _lines = new (EnbRenderObjClass, EnbInterfaceTextElementRenderObj, EnbUiButtonGadget)[most];
        for (int i = 0; i < most; i++)
        {
            var part = EnbOwnParts.CopyTo(model, "resolution", button.Center.X, button.Center.Y, 2 * button.Extent.X, 2 * button.Extent.Y);
            var word = EnbOwnParts.Word(model, "resolution_opt04a\0"u8, default, " ");
            part.SetStaticSortLevel(Math.Max(1, level - 1));
            word.SetStaticSortLevel(Math.Max(1, level - 2));
            parts.AddRange([part, word]);
            page.Objects58.Add(part, null);
            page.Objects58.Add(word, null);
            var gadget = new EnbUiButtonGadget(part, 0x55, 1);
            page.Gadgets64.Add(gadget, first + i, page.View48);
            gadget.SetSort(-2); // over what lies below the list
            _lines[i] = (part, word, gadget);
            Hide(i);
        }
    }

    private void Hide(int i)
    {
        _lines[i].Button.SetEnabled(false);
        _lines[i].Part.SetHidden(true);
        _lines[i].Word.SetHidden(true);
    }

    public void Close()
    {
        for (int i = 0; i < Count; i++) Hide(i);
        Count = 0;
    }

    public void Open(IReadOnlyList<string> names, int current)
    {
        Close();
        Count = Math.Min(names.Count, _lines.Length);
        // As many as there are find room up to the edge of the screen.
        float high = 2 * _button.Extent.Y, pitch = Math.Min(high + 1f, (240f - EnbOwnParts.Top(_button)) / Math.Max(1, Count));
        for (int i = 0; i < Count; i++)
        {
            var (part, word, button) = _lines[i];
            float y = _button.Center.Y + _button.Extent.Y + (i + .5f) * pitch;
            EnbOwnParts.Place(_page.Model84!, "resolution", part, _button.Center.X, y, 2 * _button.Extent.X, pitch - 1f);
            EnbOwnParts.Say(word, names[i], _button.Center.X, y, 2 * _button.Extent.X - 4f, i == current ? EnbDisplayWords.Yellow : EnbDisplayWords.White);
            part.SetHidden(false);
            word.SetHidden(false);
            button.SetEnabled(true);
            if (i == current) button.Dim();
            else button.Undim();
        }
    }

    /// <summary>Which line that id is; -1: none of its.</summary>
    public int LineOf(int id) => id >= _first && id < _first + Count ? id - _first : -1;
}

/// <summary>Not in the original client: how the pages write the choices, as the earlier client's.</summary>
internal static class EnbDisplayWords
{
    internal static readonly Vector3 Yellow = new(1f, 1f, 0f), White = Vector3.One, Grey = new(.7f), Red = new(1f, .3f, .3f);

    public static string Of(EnbDisplayChoice size) => size.Mode == EnbDisplayMode.BorderlessFullscreen ? "Borderless" : string.Create(CultureInfo.InvariantCulture, $"{size.Width} x {size.Height}");
    public static string Of(double? scale) => scale is { } value ? string.Create(CultureInfo.InvariantCulture, $"{value * 100:0}%") : "System";
    public static string OfPack(string? pack) => pack is null ? "Legacy pack" : pack.Length == 0 ? "Original" : pack;
}

public sealed unsafe partial class EnbOptionSliderWindow
{
    /// <summary>The ids of Next's own on the page of the graphics.</summary>
    internal const int ForAll = 0x20, ForCharacter = 0x21, FirstSize = 0x40, MostSizes = 40;

    private IEnbNextDisplay? _display;
    private EnbOwnDropdown? _sizes;
    private readonly List<EnbRenderObjClass> _own = [];
    private readonly EnbInterfaceTextElementRenderObj?[] _whose = new EnbInterfaceTextElementRenderObj?[2];
    private EnbDisplayChoice? _said;
    private (bool Own, string Name)? _saidWhose;
    private bool _holds;

    internal EnbOwnDropdown? SizeList => _sizes;
    internal EnbInterfaceTextElementRenderObj? Whose(int which) => _whose[which];

    // Next's own, with the window to change: the size of it in place of the note that sends to EBConfig.exe, and whose it is, for all characters or the character's own.
    private void LoadOwn()
    {
        if (_whatA0 != Graphics || Sclient.OwnDisplay is not { } display) return;
        _display = display;
        var model = Model84!;
        _sizes = new(this, EnbOwnParts.BoxOf(model, "resolution"), FirstSize, MostSizes, _own);
        int level = EnbAttachedTexts.Instance!.Get("ok_opt04a\0"u8, model).GetStaticSortLevel();
        foreach (var (which, x, wide) in ((int, float, float)[])[(0, 334f, 55f), (1, 402f, 65f)])
        {
            // From the upper left corner of 640 x 480, as the earlier client's.
            var word = _whose[which] = EnbOwnParts.Word(model, "text00_opt04a\0"u8, default, " ");
            word.SetStaticSortLevel(level);
            _own.Add(word);
            Objects58.Add(word, null);
            var area = new EnbRectGadget((int)x, 136, (int)wide, 15, 0x55);
            Gadgets64.Add(area, ForAll + which, View48);
            area.SetSort(-1);
        }
    }

    private void OpenOwn()
    {
        if (_display is not { } display) return;
        display.Begin();
        _holds = true;
        _said = null;
        ShowOwn();
    }

    // Once a frame too: the player may drag the window to another screen meanwhile.
    private void ShowOwn()
    {
        if (_display is not { } display || !_holds) return;
        var size = display.Size;
        bool open = _sizes!.IsOpen;
        if (_said != size)
        {
            _said = size;
            if (Button(Resolution)?.Text34 is { } word) word.SetTextWidgetText(EnbOwnParts.Named(EnbDisplayWords.Of(size) + (open ? "  ^" : "  v")), 0);
        }

        if (_saidWhose == (display.IsOwn, display.Character)) return;
        _saidWhose = (display.IsOwn, display.Character);
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? 334f + 27.5f : 402f + 32.5f;
            string text = i == 0 ? "System" : display.Character.Length > 0 ? display.Character : "Character";
            EnbOwnParts.Say(_whose[i]!, text, x - 320f, 240f - 143.5f, i == 0 ? 53f : 63f, display.IsOwn == (i == 1) ? EnbDisplayWords.Yellow : EnbDisplayWords.Grey);
        }
    }

    private void CloseOwn(bool keeps)
    {
        if (!_holds || _display is not { } display) return;
        _holds = false;
        _sizes!.Close();
        if (keeps) display.Commit();
        else display.Cancel();
    }

    // False: retail's.
    private bool OnOwnAction(int id)
    {
        if (id == Mutes && _mutes is not null)
        {
            PlaySwitch();
            return true;
        }

        if (_display is not { } display) return false;
        if (id == Resolution)
        {
            PlayClick();
            if (_sizes!.IsOpen) _sizes.Close();
            else
            {
                var sizes = display.Sizes;
                int current = 0;
                for (int i = 0; i < sizes.Count; i++) if (sizes[i] == display.Size) current = i;
                _sizes.Open([.. sizes.Select(EnbDisplayWords.Of)], current);
            }

            _said = null;
            ShowOwn();
            return true;
        }

        if (id is ForAll or ForCharacter)
        {
            _sizes!.Close();
            if (display.CanChoose) display.IsOwn = id == ForCharacter;
        }
        else if (_sizes!.LineOf(id) is var line and >= 0)
        {
            var sizes = display.Sizes;
            _sizes.Close();
            if (line < sizes.Count) display.Size = sizes[line];
        }
        else return false;
        _said = null;
        ShowOwn();
        return true;
    }

    public override void Close()
    {
        CloseOwn(false);
        base.Close();
    }
}

/// <summary>Not in the original client: the page Advanced Graphics, on the model of retail's sliders as the earlier client's: the better graphics, with the strength of the bloom on the first slider, the limit for the background on the last one, and at its foot the scale of the interface, the pack of textures and the card, and below them the limit while the game is in front.</summary>
internal sealed unsafe class EnbOptionDisplayWindow : EnbOptionPage
{
    internal const int Ok = 2, Cancel = 3, Resolution = 4, SliderId = 6, StrengthId = 7, FirstRow = 0x20, Glow = 1, Limit = 5, FirstList = 0x30, FirstLine = 0x40, Most = 40;
    internal const int Scale = 0, Textures = 1, Card = 2, Rate = 3;
    /// <summary>What the player can choose while the game is in front.</summary>
    internal static readonly int[] Rates = [.. new[] { 30, 60, 75, 90, 100, 120, 144, 165, 180, 200, 240, 300, 360, 480, 600, 800 }.Where(static r => r < EnbNext.Client.EnbFrameRatePolicy.Highest), EnbNext.Client.EnbFrameRatePolicy.Highest];
    /// <summary>Said where the limit is off, for there is one all the same.</summary>
    internal static readonly string NoLimit = string.Create(CultureInfo.InvariantCulture, $"off (at most {EnbNext.Client.EnbFrameRatePolicy.Highest})");
    private static readonly int?[] s_rates = [null, .. Rates.Select(static r => (int?)r)];
    internal static readonly int[] Caps = [10, 15, 20, 24, 30, 40, 50, 60, 75, 90, 120, 144];
    /// <summary>The strength of the bloom goes from 0 to 100% by so much, in so many places of its slider.</summary>
    internal const int StrengthStep = 5, Strengths = 100 / StrengthStep + 1;
    internal static int StrengthOf(in EnbEnhancedGraphicsOptions its) => (int)MathF.Round(Math.Clamp(its.BloomStrength, 0, 100) / (float)StrengthStep);
    private const float SetIn = 24f, Shorter = 40f, Gap = 8f, Foot = 6f;
    private static readonly string[] s_rows = ["Enhanced Graphics", "Bloom", "HDR & Tone Mapping", "Supersampling (200%)", "Anisotropic Filtering (16x)", "Background FPS cap"];

    private readonly IEnbNextDisplay _display;
    private readonly List<EnbRenderObjClass> _parts = [];
    private readonly EnbCheckGadget?[] _switches = new EnbCheckGadget?[s_rows.Length];
    private readonly EnbInterfaceTextElementRenderObj?[] _words = new EnbInterfaceTextElementRenderObj?[s_rows.Length];
    private readonly (EnbUiButtonGadget Button, EnbInterfaceTextElementRenderObj Word, EnbOwnDropdown List, float X, float Wide)?[] _lists = new (EnbUiButtonGadget, EnbInterfaceTextElementRenderObj, EnbOwnDropdown, float, float)?[4];
    private EnbInterfaceTextElementRenderObj? _fault;
    private EnbSliderGadget? _slider, _strength;
    private bool _holds;
    private (string? Card, string? Fault) _said;

    internal EnbCheckGadget? Switch(int row) => _switches[row];
    internal EnbInterfaceTextElementRenderObj? Word(int row) => _words[row];
    internal EnbSliderGadget? Slide => _slider;
    internal EnbSliderGadget? StrengthSlide => _strength;
    internal EnbInterfaceTextElementRenderObj? Reason => _fault;
    internal EnbOwnDropdown? List(int which) => _lists[which]?.List;
    internal EnbInterfaceTextElementRenderObj? ListWord(int which) => _lists[which]?.Word;
    internal EnbUiButtonGadget? ListButton(int which) => _lists[which]?.Button;

    public EnbOptionDisplayWindow(EnbSClient sclient, IEnbNextDisplay display, bool fromChat = false) : base(sclient, 0xE4, Resolution) => (_display, _fromChat) = (display, fromChat);
    private readonly bool _fromChat;

    protected override void Destruct()
    {
        CloseBase();
        _slider?.Detach();
        _strength?.Detach();
        base.Destruct();
        foreach (var part in _parts) part.ReleaseRef();
        _parts.Clear();
    }

    public override void Load()
    {
        if (!LoadModel("opt04a\0"u8, "fa_opt04a-graphics.ini\0"u8)) return;
        var tooltips = "UI_OPTION_SLIDER\0"u8;
        AddPageButton(ExitId, "exit", null, tooltips);
        AddPageButton(Ok, "ok", "ok_opt04a", tooltips);
        AddPageButton(Cancel, "cancel", "cancel_opt04a", tooltips);
        AddPageButton(Resolution, "resolution", null, tooltips);
        var model = Model84!;
        var texts = EnbAttachedTexts.Instance!.Peek(model)!;
        texts.SetText("title_opt04a\0"u8, "Advanced Graphics\0"u8, 0);
        foreach (string name in (string[])["text00", "text01", "text02", "text03", "text04", "text05", "low", "high", "resolution"]) texts.SetHidden(EnbOwnParts.Named(name + "_opt04a"), true);
        int level = EnbAttachedTexts.Instance.Get("ok_opt04a\0"u8, model).GetStaticSortLevel();
        var (check, ok, cancel, face) = (EnbOwnParts.BoxOf(model, "check00"), EnbOwnParts.BoxOf(model, "ok"), EnbOwnParts.BoxOf(model, "cancel"), EnbOwnParts.BoxOf(model, "resolution"));
        float text = model.GetBoneTransform(model.GetBoneIndex("text00")).M14 - check.Center.X;
        for (int i = 0; i < s_rows.Length; i++)
        {
            // The first stands where retail's switch does, the others beside its sliders.
            float x = i is 0 or Limit ? 0f : SetIn, y = i == 0 ? 0f : model.GetBoneTransform(model.GetBoneIndex(string.Create(CultureInfo.InvariantCulture, $"slider_{i - 1:00}_min"))).M24 - check.Center.Y;
            var part = EnbOwnParts.Copy(model, "check00", x, y);
            _parts.Add(part);
            Objects58.Add(part, null);
            var its = _switches[i] = new EnbCheckGadget(part, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(its, FirstRow + i, View48);
            its.SetSort(-1);
            var word = _words[i] = EnbOwnParts.Word(model, "text00_opt04a\0"u8, "text01_opt04a\0"u8, RowText(i));
            word.SetStaticSortLevel(level);
            _parts.Add(word);
            Objects58.Add(word, null);
            EnbOwnParts.Put(word, check.Center.X + x + text, check.Center.Y + y);
        }

        // The slider of the bloom stands where retail's first one does and that of the limit where its last one does, their names before them.
        foreach (string place in (string[])["00", "04"])
        {
            EnbOwnParts.Shorten(model, "track" + place, Shorter, 0f);
            EnbOwnParts.Move(model, "slider_" + place + "_min", Shorter, 0f);
        }

        for (int i = 1; i < 4; i++) Hide(string.Create(CultureInfo.InvariantCulture, $"track{i:00}"));
        Hide("check00");
        Hide("resolution");
        _slider = AddSlider(SliderId, false);
        _slider.Attach(model, true, 4);
        _strength = AddSlider(StrengthId, false);
        _strength.Attach(model, true, 0);
        // Retail's lie over everything; an open list lies over these.
        foreach (var part in (EnbRenderObjClass?[])[_slider.MinArrow64, _slider.MaxArrow68, _slider.Thumb6C, _strength.MinArrow64, _strength.MaxArrow68, _strength.Thumb6C]) if (part is not null) EnbOwnParts.SetLevel(part, level);

        // The foot: where "Ok" and "Cancel" stood, which go down by as much.
        float high = 2 * face.Extent.Y, line = high + Foot, down = 2 * line, left = EnbOwnParts.Left(ok), all = EnbOwnParts.Right(cancel) - left, y0 = EnbOwnParts.Top(ok) - face.Extent.Y;
        EnbOwnParts.Lengthen(model, "frame", down);
        EnbOwnParts.Move(model, "ok", 0f, -down);
        EnbOwnParts.Move(model, "cancel", 0f, -down);
        bool cards = _display.Cards.Count > 2;
        float scale = cards ? (all - 2 * Gap) / 3 : (all - Gap) * .45f, pack = cards ? scale : all - scale - Gap;
        AddList(Scale, left, scale, 8);
        AddList(Textures, left + scale + Gap, pack, Math.Max(1, _display.TexturePacks.Count));
        if (cards) AddList(Card, left + scale + pack + 2 * Gap, all - scale - pack - 2 * Gap, _display.Cards.Count);
        _foot = y0;
        _rateAt = y0 -= Longer = line;
        AddList(Rate, left, all, s_rates.Length);
        Button(Resolution)?.SetEnabled(false); // it dims, so behind the copies of it
        var fault = _fault = EnbOwnParts.Word(model, "text00_opt04a\0"u8, default, " ");
        fault.SetStaticSortLevel(level);
        _parts.Add(fault);
        Objects58.Add(fault, null);
        AddBack(false, default);

        void AddList(int which, float x, float wide, int most)
        {
            var part = EnbOwnParts.CopyTo(model, "resolution", x + wide / 2, y0, wide, high);
            var word = EnbOwnParts.Word(model, "resolution_opt04a\0"u8, default, " ");
            word.SetStaticSortLevel(level);
            _parts.AddRange([part, word]);
            Objects58.Add(part, null);
            Objects58.Add(word, null);
            var button = new EnbUiButtonGadget(part, 0x55, 3);
            Gadgets64.Add(button, FirstList + which, View48);
            EnbAABoxClass at = default;
            (at.Center, at.Extent) = (new(x + wide / 2, y0, 0f), new(wide / 2, high / 2, 0f));
            _lists[which] = (button, word, new(this, at, FirstLine + which * Most, Math.Min(most, Most), _parts), x + wide / 2, wide);
        }
    }

    private float _foot, _rateAt;

    /// <summary>How much lower the page ends than the earlier client's, for the line of <see cref="Rate"/>.</summary>
    internal float Longer { get; private set; }

    private void Hide(string name)
    {
        var part = Model84!.GetSubObjectByName(name);
        part?.SetHidden(true);
        part?.ReleaseRef();
    }

    private string RowText(int row) => row == Limit ? string.Create(CultureInfo.InvariantCulture, $"{s_rows[row]} ({Caps[CapOf(_display.Background.PerSecond)]})") : row == Glow ? string.Create(CultureInfo.InvariantCulture, $"{s_rows[row]} ({StrengthOf(_display.Enhanced) * StrengthStep}%)") : s_rows[row];

    // The nearest of the limits there are.
    internal static int CapOf(int perSecond)
    {
        if (perSecond <= 0) perSecond = 60;
        int nearest = 0;
        for (int i = 1; i < Caps.Length; i++) if (Math.Abs(Caps[i] - perSecond) < Math.Abs(Caps[nearest] - perSecond)) nearest = i;
        return nearest;
    }

    private bool IsOn(int row)
    {
        var its = _display.Enhanced;
        return row switch { 0 => its.Enabled, 1 => its.Bloom, 2 => its.Hdr, 3 => its.Supersampling, 4 => its.AnisotropicFiltering, _ => _display.Background.On };
    }

    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _display.Begin();
            _holds = true;
            OpenPanel();
            for (int i = 0; i < s_rows.Length; i++) _switches[i]?.SetOn(IsOn(i));
            _slider?.SetRange(Caps.Length, 1f, true);
            _slider?.SetValue(CapOf(_display.Background.PerSecond), true);
            _strength?.SetRange(Strengths, 1f, true);
            _strength?.SetValue(StrengthOf(_display.Enhanced), true);
            Show();
        }
        finally { sort.Close(); }
    }

    public override void Close()
    {
        if (_holds)
        {
            _holds = false;
            CloseLists(-1);
            _display.Cancel();
        }

        base.Close();
    }

    private void CloseLists(int but)
    {
        for (int i = 0; i < _lists.Length; i++) if (i != but) _lists[i]?.List.Close();
    }

    private void Show()
    {
        _said = (_display.Card, _display.Fault);
        bool better = _display.Enhanced.Enabled, limited = _display.Background.On;
        for (int i = 0; i < s_rows.Length; i++)
        {
            bool on = i is 0 or Limit || better;
            if (_switches[i] is { } its && its.IsEnabled() != on) its.SetEnabled(on);
            if (_words[i] is not { } word) continue;
            word.Field2FC = on ? 1f : .33f;
            word.Byte4C5 = 0;
        }

        if (_slider is { } slider && slider.IsEnabled() != limited) slider.SetEnabled(limited);
        bool glows = better && _display.Enhanced.Bloom;
        if (_strength is { } strength && strength.IsEnabled() != glows) strength.SetEnabled(glows);
        for (int i = 0; i < _lists.Length; i++)
        {
            if (_lists[i] is not { } list) continue;
            string says = i switch
            {
                Scale => "UI Scale: " + EnbDisplayWords.Of(_display.UiScale),
                Textures => "Textures: " + EnbDisplayWords.OfPack(_display.Textures) + "  v",
                Rate => "Frame rate cap: " + RateText(_display.Foreground.On ? _display.Foreground.PerSecond : null) + "  v",
                _ => "Card: " + CardName(_display.Card) + (_display.IsCardAtRestart ? " (after restart)" : "") + "  v",
            };
            EnbOwnParts.Say(list.Word, says, list.X, i == Rate ? _rateAt : _foot, list.Wide - 4f, EnbDisplayWords.White);
        }

        EnbOwnParts.Say(_fault!, _display.Fault ?? " ", 0f, 240f - 480f * .47f, 600f, EnbDisplayWords.Red);
    }

    private static string RateText(int? perSecond) => perSecond is { } number ? number.ToString(CultureInfo.InvariantCulture) : NoLimit;

    /// <summary>The nearest of the rates there are.</summary>
    internal static int RateOf(int perSecond)
    {
        int nearest = 0;
        for (int i = 1; i < Rates.Length; i++) if (Math.Abs(Rates[i] - perSecond) < Math.Abs(Rates[nearest] - perSecond)) nearest = i;
        return nearest;
    }

    // Automatic when the one that was chosen is gone.
    private string CardName(string? key)
    {
        foreach (var (its, name) in _display.Cards) if (its == key) return name;
        return _display.Cards.Count > 0 ? _display.Cards[0].Name : "";
    }

    public override void Step()
    {
        base.Step();
        if (Value98 == 0 && _said != (_display.Card, _display.Fault)) Show();   // another card is taken between two turns, or not
        if (Value98 != 0) return;
        if (_strength is { } strength && strength.IsEnabled() && Math.Clamp((int)MathF.Round(strength.Value_D4), 0, Strengths - 1) is var part && part != StrengthOf(_display.Enhanced))
        {
            _display.Enhanced = _display.Enhanced with { BloomStrength = part * StrengthStep };
            _words[Glow]!.SetTextWidgetText(EnbOwnParts.Named(RowText(Glow)), 0);
        }

        if (_slider is not { } slider || !slider.IsEnabled()) return;
        int now = Caps[Math.Clamp((int)MathF.Round(slider.Value_D4), 0, Caps.Length - 1)];
        if (now == Caps[CapOf(_display.Background.PerSecond)]) return;
        _display.Background = (_display.Background.On, now);
        _words[Limit]!.SetTextWidgetText(EnbOwnParts.Named(RowText(Limit)), 0);
    }

    public override bool OnAction(int id)
    {
        switch (id)
        {
            case ExitId or Ok or Cancel:
                PlayClick();
                if (id == Ok && _holds)
                {
                    _holds = false;
                    CloseLists(-1);
                    _display.Commit();
                }

                if (id == ExitId || _fromChat) Finish();
                else Finish(1);
                return true;
            case >= FirstRow and < FirstRow + 6:
                int row = id - FirstRow;
                CloseLists(-1);
                PlaySwitch();
                if (row == Limit) _display.Background = (!_display.Background.On, Caps[CapOf(_display.Background.PerSecond)]);
                else
                {
                    var its = _display.Enhanced;
                    _display.Enhanced = row switch
                    {
                        0 => its with { Enabled = !its.Enabled }, 1 => its with { Bloom = !its.Bloom }, 2 => its with { Hdr = !its.Hdr },
                        3 => its with { Supersampling = !its.Supersampling }, _ => its with { AnisotropicFiltering = !its.AnisotropicFiltering },
                    };
                }

                Show();
                return true;
            case >= FirstList and < FirstList + 4 when _lists[id - FirstList] is { } list:
                PlayClick();
                CloseLists(id - FirstList);
                if (list.List.IsOpen) list.List.Close();
                else
                    switch (id - FirstList)
                    {
                        case Scale: Lines(list.List, _display.UiScales, EnbDisplayWords.Of, _display.UiScale); break;
                        case Textures: Lines(list.List, _display.TexturePacks, EnbDisplayWords.OfPack, _display.Textures); break;
                        case Rate: Lines(list.List, s_rates, RateText, _display.Foreground.On ? Rates[RateOf(_display.Foreground.PerSecond)] : null); break;
                        default: Lines(list.List, [.. _display.Cards.Select(static c => c.Key)], CardName, _display.Card); break;
                    }

                return true;
        }

        for (int i = 0; i < _lists.Length; i++)
        {
            if (_lists[i] is not { } list || list.List.LineOf(id) is not (>= 0 and var line)) continue;
            list.List.Close();
            if (i == Scale && line < _display.UiScales.Count) _display.UiScale = _display.UiScales[line];
            else if (i == Textures && line < _display.TexturePacks.Count) _display.Textures = _display.TexturePacks[line];
            else if (i == Card && line < _display.Cards.Count) _display.Card = _display.Cards[line].Key;
            else if (i == Rate && line < s_rates.Length) _display.Foreground = (s_rates[line] is not null, s_rates[line] ?? _display.Foreground.PerSecond);
            Show();
            return true;
        }

        return false;
    }

    private static void Lines<T>(EnbOwnDropdown list, IReadOnlyList<T> all, Func<T, string> says, T current)
    {
        int at = 0;
        for (int i = 0; i < all.Count; i++) if (EqualityComparer<T>.Default.Equals(all[i], current)) at = i;
        list.Open([.. all.Select(says)], at);
    }
}
