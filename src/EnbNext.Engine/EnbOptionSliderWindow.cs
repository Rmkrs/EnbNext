namespace EnbNext.Engine;

/// <summary>Graphics, sound and the interface (0xE4 bytes, vtable 00AF4974, model OPT04A; 005CEDD0..005CF950): up to five sliders from 0 to 100, one for each option, and a switch: the graphics as the card wants them (then the sliders are off), or the Doppler
/// effect of the sound. The sound is heard as the sliders stand, in every step, and goes back when it is left without "OK". Type: +0xE4.</summary>
public sealed unsafe partial class EnbOptionSliderWindow : EnbOptionPage
{
    internal const int Graphics = 0, Sound = 1, Interface = 2;
    internal const int Ok = 2, Cancel = 3, Resolution = 4, FirstSlider = 6, SwitchId = 0xC, Sliders = 5;

    /// <summary>+0xA0 and +0xA4.</summary>
    private readonly int _whatA0;
    private readonly bool _fromChatA4;
    /// <summary>+0xBC, and +0xD0: what the options were when it opened.</summary>
    private readonly EnbSliderGadget?[] _slidersBC = new EnbSliderGadget?[Sliders];
    private readonly float[] _beforeD0 = new float[Sliders];
    // How the sliders of the graphics stood when the switch was put on.
    private readonly float[] _chosen = new float[Sliders];

    /// <summary>+0xA8.</summary>
    internal EnbCheckGadget? SwitchA8 { get; private set; }
    internal EnbSliderGadget? Slider(int place) => _slidersBC[place];

    /// <summary>005CEDD0(client, what, from the chat) (RET 0xC).</summary>
    public EnbOptionSliderWindow(EnbSClient sclient, int what, bool fromChat) : base(sclient, 0xE4, Resolution)
    {
        _whatA0 = what;
        _fromChatA4 = fromChat;
    }

    /// <summary>vt+0 005CEE90 -&gt; 005CEEC0: the sliders let go of their parts before the model goes.</summary>
    protected override void Destruct()
    {
        CloseBase();
        foreach (var slider in _slidersBC) slider?.Detach();
        base.Destruct();
        foreach (var part in _own) part.ReleaseRef();
        _own.Clear();
    }

    /// <summary>00B836F8.</summary>
    private ReadOnlySpan<byte> OptionOf(int place) => (_whatA0, place) switch
    {
        (Graphics, 0) => "Graphics_Gamma"u8, (Graphics, 1) => "Graphics_Land_Poly"u8, (Graphics, 2) => "Graphics_Land_Detail"u8, (Graphics, 3) => "Graphics_Space_Poly"u8, (Graphics, 4) => "Graphics_Texture_Size"u8,
        (Sound, 0) => "Sound_Music"u8, (Sound, 1) => "Sound_SFX"u8, (Sound, 2) => "Sound_Dialog"u8,
        (Interface, 0) => "Interface_Tooltip_Delay"u8,
        _ => default,
    };

    /// <summary>00B836EC.</summary>
    private ReadOnlySpan<byte> SwitchOption => _whatA0 switch { Graphics => "Graphics_Default"u8, Sound => "Doppler_Enabled"u8, _ => default };

    private EnbOption<float>* Find(int place)
    {
        var name = OptionOf(place);
        return name.IsEmpty || Options is not { } options ? null : options.FindFloat(name);
    }

    private EnbOption<byte>* FindSwitch() => SwitchOption.IsEmpty || Options is not { } options ? null : options.FindBoolean(SwitchOption);

    /// <summary>vt+0x54 005CEFB0 (raw; the parts 00B8369C, the files 00B836B0, the texts 00B836BC). Escape is not a way out here.</summary>
    public override void Load()
    {
        if (!LoadModel("opt04a\0"u8, _whatA0 switch { Graphics => "fa_opt04a-graphics.ini\0"u8, Sound => "fa_opt04a-sound.ini\0"u8, _ => "fa_opt04a-interface.ini\0"u8 })) return; // 00B83404
        var tooltips = "UI_OPTION_SLIDER\0"u8; // 00B837F4
        AddPageButton(ExitId, "exit", null, tooltips);
        AddPageButton(Ok, "ok", "ok_opt04a", tooltips);
        AddPageButton(Cancel, "cancel", "cancel_opt04a", tooltips);
        AddPageButton(Resolution, "resolution", _whatA0 == Graphics ? "resolution_opt04a" : null, tooltips);
        float line = LineOf(Model84!);
        for (int i = 0; i < Sliders; i++)
        {
            var slider = _slidersBC[i] = AddSlider(i + FirstSlider, false);
            slider.Attach(Model84, true, i);
            WheelOnItsLine(slider, Model84!, line);
            bool there = !OptionOf(i).IsEmpty;
            if (!there)
            {
                var track = Model84!.GetSubObjectByName(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"track{i:00}")); // 00B83344
                track?.SetHidden(true); // retail ends there without one
                track?.ReleaseRef();
            }

            slider.SetEnabled(there);
            slider.SetHidden(!there);
        }

        SwitchA8 = AddCheck("check00", SwitchId, default); // 00B83380
        if (_whatA0 != Graphics)
        {
            Button(Resolution)?.SetEnabled(false);
            Button(Resolution)?.SetHidden(true);
        }

        LoadOwn();
        LoadMute();
        AddBack(false, default);
    }

    /// <summary>vt+0x58 005CF230, on its own layer.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            Read();
            ShowSliders();
            OpenOwn();
            OpenMute();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x60 005CF2E0.</summary>
    public override void Step()
    {
        if (Value98 == 0) HearSound(false);
        ShowOwn();
    }

    /// <summary>005CF6C0 (raw).</summary>
    private void Read()
    {
        if (SwitchOption.IsEmpty)
        {
            SwitchA8?.SetHidden(true);
            SwitchA8?.SetEnabled(false);
        }
        else if (FindSwitch() is var on && on != null) SwitchA8?.SetOn(on->Value != 0);

        for (int i = 0; i < Sliders; i++)
        {
            if (OptionOf(i).IsEmpty) continue;
            _slidersBC[i]!.SetRange(100f, 1f, true);
            var option = Find(i);
            if (option == null) continue; // retail reads through the null
            // Not as in retail, which shows what is in his file: with the switch on the defaults are used, so they are shown.
            _chosen[i] = _whatA0 == Graphics && SwitchA8 is { On64: true } ? option->Default : option->Value;
            _slidersBC[i]!.SetValue(_chosen[i], false);
            _beforeD0[i] = option->Value;
        }
    }

    /// <summary>005CF580: the sliders of the graphics are off, and their names dim, as long as the card decides.</summary>
    private void ShowSliders()
    {
        if (_whatA0 != Graphics) return;
        bool on = SwitchA8 is { On64: false };
        Span<byte> name = stackalloc byte[0x20];
        for (int i = 0; i < Sliders; i++)
        {
            var text = EnbAttachedTexts.Instance!.Get(Named(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"text{i + 1:00}_opt04a"), name), Model84); // 00B83808
            text.Field2FC = on ? 1f : 0.33f;
            text.Byte4C5 = 0;
            _slidersBC[i]?.SetEnabled(on);
            if (on || _slidersBC[i] is not { } slider) continue;
            // Not as in retail, where the whole slider is gone then: its thumb shows what is used.
            slider.SetHidden(false);
            slider.MinArrow64?.SetHidden(true);
            slider.MaxArrow68?.SetHidden(true);
        }
    }

    // On, the sliders show the defaults, which are in use then; off, what they showed before. Retail leaves them where they are.
    private void ShowDefaults()
    {
        if (_whatA0 != Graphics || SwitchA8 is not { } check) return;
        for (int i = 0; i < Sliders; i++)
        {
            if (Find(i) is not (var option and not null) || _slidersBC[i] is not { } slider) continue;
            if (check.On64) _chosen[i] = slider.Value_D4;
            float value = check.On64 ? option->Default : _chosen[i];
            slider.Notch_D8 = (int)Math.Floor(Math.Clamp(value, 0f, slider.Largest_C4)); // without five times the sound of a slider
            slider.SetValue(value, false);
        }
    }

    /// <summary>005CF880(as before) (RET 4; raw): only the sound.</summary>
    private void HearSound(bool asBefore)
    {
        if (_whatA0 != Sound) return;
        for (int i = 0; i < Sliders; i++)
            if (Find(i) is var option && option != null) option->Value = asBefore ? _beforeD0[i] : _slidersBC[i]!.Value_D4;
    }

    /// <summary>005CF7E0.</summary>
    private void Write()
    {
        if (FindSwitch() is var on && on != null && SwitchA8 is { } check) on->Value = check.On64 ? (byte)1 : (byte)0;
        for (int i = 0; i < Sliders; i++)
            if (Find(i) is var option && option != null) option->Value = _slidersBC[i]!.Value_D4;
    }

    /// <summary>vt+0x68 005CF310(id) (RET 4). The options are saved when the menu of the options is left. The switch of the graphics is only taken with "OK"; what 00514480 reads then is what the options have, so without it nothing changes.</summary>
    public override bool OnAction(int id)
    {
        if (OnOwnAction(id)) return true;
        switch (id)
        {
            case ExitId or Ok or Cancel:
                PlayClick();
                if (id == Ok)
                {
                    Write();
                    KeepMute();
                }
                else HearSound(true);
                CloseOwn(id == Ok);
                Client40!.TakeGraphicsOptions();
                if (id == ExitId || _fromChatA4) Finish();
                else Finish(1);
                return true;
            case Resolution:
                PlayClick();
                Finish(10);
                return true;
            case SwitchId:
                PlaySwitch();
                ShowDefaults();
                ShowSliders();
                Client40!.TakeGraphicsOptions();
                return true;
            default: return false;
        }
    }
}
