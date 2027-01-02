using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the pages of the options have in common: they are made by the chat (<see cref="EnbChatPanel.MakePage"/>), do not move, and close with a sound when they have done their work; the chat then lets them go and brings the page that was asked for.
/// Retail has the same lines in each of them.</summary>
public abstract class EnbOptionPage : EnbChatPanelBase
{
    /// <summary>The first button of each page: it leaves it. Escape is the same.</summary>
    internal const int ExitId = 1;

    protected readonly EnbSClient Sclient;
    private readonly EnbUiButtonGadget?[] _buttons;
    internal EnbUiButtonGadget? Button(int id) => _buttons[id - 1];

    protected EnbOptionPage(EnbSClient sclient, uint size, int buttons) : base(sclient, size)
    {
        Sclient = sclient;
        _buttons = new EnbUiButtonGadget?[buttons];
    }

    protected EnbOptionsManager? Options => Sclient.Options;

    /// <summary>A button on that part, with its text and what the mouse on it says, which has the name of the part.</summary>
    protected void AddPageButton(int id, string part, string? text, ReadOnlySpan<byte> tooltips)
    {
        Span<byte> name = stackalloc byte[0x40];
        var button = _buttons[id - 1] = AddButton(part, id, text is null ? default : Named(text, name));
        button?.SetLocalizedTooltip(tooltips, Named(part, name)); // retail goes on without one
    }

    /// <summary>As a C text.</summary>
    protected static ReadOnlySpan<byte> Named(string text, Span<byte> name)
    {
        int length = System.Text.Encoding.ASCII.GetBytes(text, name);
        name[length] = 0;
        return name[..(length + 1)];
    }

    protected void AddPageEnd()
    {
        AddBack(false, Vector3.Zero);
        AddKey(0x1B, 0, ExitId);
    }

    protected void AddKey(ushort key, ushort flags, int id)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        Keys4C.Add(in e, id);
    }

    /// <summary>How far the sliders of a page lie below each other.</summary>
    protected static float LineOf(EnbRenderObjClass model) => MathF.Abs(model.GetBoneTransform(model.GetBoneIndex("slider_00_min")).M24 - model.GetBoneTransform(model.GetBoneIndex("slider_01_min")).M24);

    /// <summary>Not as in the original client: its pages have no region of the wheel for a slider, so each of them took it anywhere on the page, and one always got it. Here a slider has it on its own line, as wide as the window.</summary>
    protected static void WheelOnItsLine(EnbSliderGadget slider, EnbRenderObjClass model, float high)
    {
        ref readonly var window = ref model.GetBoundingBox();
        slider.SetWheelBox(new EnbAABoxClass { Center = new Vector3(window.Center.X, (slider.Top_B0 + slider.Bottom_A8) / 2, 0f), Extent = new Vector3(window.Extent.X, high / 2, 0f) }, true);
    }

    protected static void PlayClick() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
    protected static void PlaySwitch() => EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);      // 00B7A2D8

    /// <summary>It closes and has done its work.</summary>
    protected void Finish()
    {
        Close();
        Value98 = 1;
    }

    /// <summary>The same, and this page of the options comes next.</summary>
    protected void Finish(int next)
    {
        Finish();
        (Sclient.ChatPanel as EnbChatPanel)?.SetNextOptionsPage(next);
    }

    /// <summary>ClientOptionsSaveToIni.</summary>
    protected void SaveOptions()
    {
        if (Options is { } options && EnbIniClass.WritingFiles is { } files) options.Save(EnbGameFiles.Factory, files);
    }
}

/// <summary>The menu of the options (0xC0 bytes, vtable 00AF46B4, model OPT01A; 005CE240..005CE670): the way to each page, and out of it, which saves the options. Not called: 005CE670. Type: +0xC0.</summary>
public sealed partial class EnbOptionsMenuWindow : EnbOptionPage
{
    /// <summary>00B834B0 and 00B834D4: the parts and their texts. The first is the way out.</summary>
    private static readonly (string Part, string? Text)[] s_buttons =
        [("exit", null), ("bttn00", "Camera_opt01a"), ("bttn01", "Control_opt01a"), ("bttn02", "Interface_opt01a"), ("bttn03", "Graphics_opt01a"), ("bttn04", "Sound_opt01a"), ("bttn05", "Credits_opt01a"), ("bttn06", "Fonts_opt01a")];

    /// <summary>What of <see cref="EnbChatPanel.SetNextOptionsPage"/> each button brings (the jump table of 005CE4A0): the cameras, the keys, the interface, the graphics, the sound, the credits, the fonts.</summary>
    private static ReadOnlySpan<byte> Pages => [4, 8, 7, 5, 6, 0xB, 0xC];

    /// <summary>005CE240(client) (RET 4).</summary>
    public EnbOptionsMenuWindow(EnbSClient sclient) : base(sclient, 0xC0, s_buttons.Length) { }

    /// <summary>vt+0x54 005CE350 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("opt01a\0"u8, "fa_opt01a.ini\0"u8)) return; // 00B835D4, 00B835DC
        for (int i = 0; i < s_buttons.Length; i++) AddPageButton(i + 1, s_buttons[i].Part, s_buttons[i].Text, "UI_OPTION_MAIN\0"u8); // 00B835C0
        LoadOwn();
        AddPageEnd();
    }

    /// <summary>vt+0x68 005CE4A0(id) (RET 4). The sound comes whatever the id is.</summary>
    public override bool OnAction(int id)
    {
        PlayClick();
        if (id == ExitId)
        {
            SaveOptions();
            Finish();
            return true;
        }
        if (id == FirstOwn + Setup)
        {
            if (Sclient.OwnOptions is null || Sclient.AskSetup is not { } ask) return false;
            SaveOptions();
            Finish();
            ask();
            return true;
        }

        if (Sclient.OwnOptions is not null && id >= FirstOwn && id < FirstOwn + s_places.Length && (id != FirstOwn + Advanced || Sclient.OwnDisplay is not null))
        {
            Finish(EnbChatPanel.OwnPages + id - FirstOwn);
            return true;
        }

        if (id < ExitId || id > s_buttons.Length) return false;
        Finish(Pages[id - 2]);
        return true;
    }
}

/// <summary>The way out of the game (0xB8 bytes, vtable 00AF4814, model OPT02A; 005CE700..005CECB0): out of it, to the login or to the characters, or not. Control with Q, L and C are the same. In a station nothing has to be said about the time it takes.
/// Not called: 005CEC70. Type: +0xB8.</summary>
public sealed unsafe partial class EnbQuitWindow : EnbOptionPage
{
    internal const int Stay = 2, Quit = 3, Characters = 4, Login = 5;

    /// <summary>+0xB4: it was asked for outside the menu of the options, and does not go back to it.</summary>
    private readonly bool _aloneB4;

    /// <summary>005CE700(client, alone) (RET 8).</summary>
    public EnbQuitWindow(EnbSClient sclient, bool alone) : base(sclient, 0xB8, Login) => _aloneB4 = alone;

    /// <summary>vt+0x54 005CE830 (raw; the parts 00B835F0, the texts 00B83608).</summary>
    public override void Load()
    {
        if (!LoadModel("opt02a\0"u8, "fa_opt02a.ini\0"u8)) return; // 00B83670, 00B83678
        var tooltips = "UI_OPTION_QUIT\0"u8; // 00B8365C
        AddPageButton(ExitId, "exit", null, tooltips);
        AddPageButton(Stay, "bttn03", "cancel_opt02a", tooltips);
        AddPageButton(Quit, "bttn00", "Quit_opt02a", tooltips);
        AddPageButton(Characters, "bttn01", "Login_opt02a", tooltips);
        AddPageButton(Login, "bttn02", null, tooltips);
        LoadOwn();
        AddPageEnd();
        AddKey('Q', 0x400, Quit);
        AddKey('C', 0x400, Characters);
        AddKey('L', 0x400, Login);
    }

    /// <summary>vt+0x58 005CE9C0, on its own layer.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ShowNote();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x7C 005CEC30(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (view == View48) return;
        SetViewBase(view, open);
        ShowNote();
    }

    /// <summary>Not in the original client: to the menu of the options, also when it was not asked for there.</summary>
    internal void GoToOptions()
    {
        PlayClick();
        Finish(1);
    }

    /// <summary>005CECB0: the note is hidden in a station.</summary>
    private void ShowNote() => EnbAttachedTexts.Instance!.Get("Note_opt02a\0"u8, Model84).SetHidden(Client40!.IsStationShown); // 00B83688

    /// <summary>vt+0x68 005CEB00(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        PlayClick();
        switch (id)
        {
            case ExitId:
                Finish();
                return true;
            case Stay:
                if (_aloneB4) Finish();
                else Finish(1);
                return true;
            case Quit or Characters or Login:
                SaveOptions();
                Client40!.LogOff0074BB50(id switch { Quit => 1, Characters => 3, _ => 2 });
                Finish();
                return true;
            case Edit: return PressOwn();
            default: return false;
        }
    }
}

/// <summary>What cannot be changed in the game (0xAC bytes, vtable 00AF3FCC, model OPT05A; ui_option_account 005C8870..005C8CB0): the account, or the resolution of the screen, for which the player is sent to the program of the settings. "OK" goes back to
/// where it was asked for. Type: +0xAC.</summary>
public sealed class EnbOptionsQuestionWindow : EnbOptionPage
{
    internal const int Ok = 2;

    /// <summary>+0xA8: 1 the resolution.</summary>
    private readonly int _whatA8;

    /// <summary>005C8870(client, what) (RET 8).</summary>
    public EnbOptionsQuestionWindow(EnbSClient sclient, int what) : base(sclient, 0xAC, Ok) => _whatA8 = what;

    /// <summary>vt+0x54 005C8980 (raw) with 005C8B90.</summary>
    public override void Load()
    {
        if (!LoadModel("opt05a\0"u8, "fa_opt05a.ini\0"u8)) return; // 00B82BC0, 00B82BC8
        AddPageButton(ExitId, "exit", null, "UI_OPTION_ACCOUNT\0"u8); // 00B82BA8; the parts 00B82B7C, the texts 00B82B88
        AddPageButton(Ok, "ok", "ok_opt05a", "UI_OPTION_ACCOUNT\0"u8);
        AddBack(false, Vector3.Zero);
        if (_whatA8 == 1)
        {
            var texts = EnbAttachedTexts.Instance!.Peek(Model84);
            texts?.SetText("title_opt05a\0"u8, "Screen Resolution Info\0"u8, 0); // 00B82C80, 00B82C64
            texts?.SetLines("WRAP_message_opt05a\0"u8, "Please exit the game and run EBConfig.exe to reconfigure the resolution settings for the game.\0"u8); // 00B82BD8, 00B82BF0
        }
        AddKey(0x1B, 0, ExitId);
    }

    /// <summary>vt+0x68 005C8AD0(id) (RET 4): back to the graphics, or to the menu.</summary>
    public override bool OnAction(int id)
    {
        PlayClick();
        switch (id)
        {
            case ExitId:
                Finish();
                return true;
            case Ok:
                Finish(_whatA8 == 1 ? 5 : 1);
                return true;
            default: return false;
        }
    }
}
