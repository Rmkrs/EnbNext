using System.Buffers.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the login window has of the login task (tsk_login.cpp, retail's +0x14 of the view with vt+8).</summary>
public unsafe interface IEnbLoginTask : IEnbCharacterViewTask
{
    /// <summary>00769CE0: the connection to the global server is dropped.</summary>
    void Disconnect();
    /// <summary>vt+0x64: it is made anew.</summary>
    void Connect();
    /// <summary>+0x1084: the name of the login before (login.ini), the task's own; null: none.</summary>
    byte* UserName1084 { get; }
    /// <summary>007697A0(name): a copy of it is kept.</summary>
    void SetUserName(byte* name);
    /// <summary>007697E0(password): a copy of it is kept; its bytes are cleared before they are freed.</summary>
    void SetPassword(byte* password);
    /// <summary>vt+0x4C: logs in with the two; true: refused at once; null: the ticket is on its way, ask again in the next frame.</summary>
    bool? LogIn();
    /// <summary>vt+0x54: the screen after this one.</summary>
    void GoNext();
    /// <summary>vt+0x60(mode, 0).</summary>
    void SetMode(int mode);
    /// <summary>+0x1D: the characters of the account have come.</summary>
    bool Answered1D { get; set; }
    /// <summary>+0x98 + the slot times 0x90: the character's number is not 0; five slots.</summary>
    bool HasCharacter(int slot);
    /// <summary>+0x1130: the time of the server in the answer.</summary>
    int ServerTime1130 { get; }
    /// <summary>+0x1100: the day the account ends (month/day/year), or an empty text.</summary>
    ReadOnlySpan<byte> EndsOn1100 { get; }
    /// <summary>Not in the original client: the button "Register" opens the web page of the emulator's accounts, as Next's login screen does (https://www.net-7.org); the window stays as it is.</summary>
    void OpenAccountPage();
}

/// <summary>The login (0xDC bytes, vtable 00AF2BF0; ui_login.cpp 005ACB80..005AFCD0), a window on <see cref="EnbCharacterView"/>: the model FE01A slides in while the narrator walks on; name and
/// password; the way to the characters when the server has answered. Type: base +0x84, +0xDC. <para>THE PASSWORD is in the box's own text only, which shows stars: the copy that is made for the task
/// is cleared before it is freed (retail frees it as it is), and the box is cleared before it goes.</para> <para>Next's own: a name and a password may have 64 characters (retail 20), as in Next's
/// login; the button "Register" opens the emulator's page at once. Retail's menu behind that button is not ported (FE13A: 005AE590, 005AE7F0, 005AE8E0, the actions 005AD768 on, the end of 005ADA50):
/// in the bare client.exe each of its ways leads to EA's accounts, which are gone, and with what the launcher installs (rg_regdata.ini, Auth.ini) to a page of the emulator's own server, /subsxml;
/// "Register" stays the page, as Next has it. Gone too are the trial (005FADE0: its banner) and the links of EA's web pages (007CA2D0, with the key of the session in them). Not called:
/// 005AE000, 005AE120, 005AE320.</para> <para>For what Next has beside it on this screen: <see cref="NameA4"/>, <see cref="PasswordA8"/>, <see cref="ButtonsB4"/>, <see
/// cref="SetReady"/>.</para></summary>
public unsafe class EnbLoginInterface : EnbInterfaceWindow
{
    /// <summary>The most characters of a name or a password; retail 0x14.</summary>
    public const int MostCharacters = 64;
    /// <summary>What a button does; 6 to 8 nothing.</summary>
    public const int ActionName = 1, ActionPassword = 2, ActionLogIn = 3, ActionAccount = 4, ActionQuit = 5, ActionNextBox = 9;

    /// <summary>00AEFBE0 and in the code: how much of a text is seen while the window waits.</summary>
    private const float Dimmed = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "fa_fe01a.ini\0"u8;
    private static ReadOnlySpan<byte> NameText => "Name_fe01a\0"u8;
    private static ReadOnlySpan<byte> PasswordText => "Password_fe01a\0"u8;
    private static ReadOnlySpan<byte> BannerText => "Banner_fe01a\0"u8;

    /// <summary>00B810DC: the buttons, which do 1 to 5.</summary>
    private static readonly string[] s_buttons = ["BUTTON_NAME", "BUTTON_PASSWORD", "BUTTON_NEW", "BUTTON_REGISTRA", "EXIT"];

    /// <summary>00B810F4: their texts.</summary>
    private static ReadOnlySpan<byte> ButtonText(int button) => button switch
    {
        0 => NameText,
        1 => PasswordText,
        2 => "New_fe01a\0"u8,
        3 => "Register_fe01a\0"u8,
        _ => "Quit_fe01a\0"u8,
    };

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => OnFlash(ref e);

    /// <summary>time(0): which of three words a player hears who comes again.</summary>
    internal static Func<long> Seconds = static () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    /// <summary>+0x98.</summary>
    public readonly EnbCharacterView View98;
    /// <summary>+0x9C.</summary>
    public readonly IEnbLoginTask Task9C;
    /// <summary>+0xA0: where the way out leads: 10 the first character is made, else the task's next screen.</summary>
    public int WayOutA0;
    /// <summary>+0xA4, +0xA8: the boxes; the password's shows stars.</summary>
    public EnbTextGadget? NameA4, PasswordA8;
    /// <summary>+0xAC: the password box is left with Enter: that logs in.</summary>
    public bool LogsInAC;
    /// <summary>+0xB0: how often a login was refused.</summary>
    public int RefusedB0;
    /// <summary>+0xB4.</summary>
    public readonly EnbUiButtonGadget?[] ButtonsB4 = new EnbUiButtonGadget?[5];
    /// <summary>+0xC9: it waits for an answer or a question; +0xCA it comes in; +0xCB it goes; +0xCE the narrator still walks off. While one of the first three is on, nothing can be done.
    /// (+0xC8, +0xCC and +0xCD are never set.)</summary>
    public bool WaitsC9, ComesCA, GoesCB, NarratorGoesCE;
    /// <summary>+0xD0: the box Tab came to last: 0 the name, 1 the password, -1 none.</summary>
    public int BoxD0 = -1;
    /// <summary>+0xD9: a login is on its way; +0xDA: the end of the account was looked at.</summary>
    public bool LoggingInD9, EndLookedAtDA;

    /// <summary>005ACB80(view, layer) (RET 8; raw).</summary>
    public EnbLoginInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbLoginTask task) : base(view, scene, 0xDC)
    {
        View98 = view;
        Task9C = task;
        task.Disconnect();
        task.Connect();
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(in layer); }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer)
    {
        var view = View98;
        view.DropMarkedModels();
        view.SetModel(0, "FE01A");
        view.Camera68!.SetClipPlanes(1f, 1000f);
        view.SetModel(3, "comp00a");
        view.SetRace(0, true);
        view.SetModel(4, "FE_NAR_AGG");
        view.ShowNarrator();
        view.ShowPlatform(false);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        ComesCA = true;
        EnbSignalMap.Interface.Connect(0, this, s_onFlash);
        // Not as in retail, which goes on without the model and ends: SetModel has told it, the window stays empty.
        if (view.Models1B8[0] is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        texts.Add(model);
        for (int i = 0; i < s_buttons.Length; i++)
        {
            if (model.GetSubObjectByName(s_buttons[i]) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            ButtonsB4[i] = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(ButtonsB4[i], i + 1, View48, true, true);
            part.ReleaseRef();
        }

        // The flags of 00B08CC4.
        NameA4 = new EnbTextGadget(this, MostCharacters, NameText, model, 0x2C0, null) { Pastes = true };
        NameA4.SetText(Task9C.UserName1084, false);
        NameA4.SetView(in layer);
        Gadgets64.Add(NameA4, 7, View48, true, true);
        PasswordA8 = new EnbTextGadget(this, MostCharacters, PasswordText, model, 0x2C0, null) { AsStars5C = true, Pastes = true };
        PasswordA8.SetText(null, false);
        PasswordA8.SetView(in layer);
        Gadgets64.Add(PasswordA8, 8, View48, true, true);

        AddKey(0x1B, ActionQuit);
        AddKey(0xD, ActionLogIn);
        AddKey(9, ActionNextBox);
        texts.Get(BannerText, model).SetHidden(false);
        texts.Get("DemoBanner_fe01a\0"u8, model).SetHidden(true);
        if (view.SetPlay(0, "FE01A.FE01A-1")) view.PlayOnce(0, false);
        SetReady(false);
        var assets = EnbW3DAssetManager.Instance!;
        view.Reflections3A4?.BuildReflectionTextures(assets.Dx8!, assets, 100000, 1);
        if (EnbWWAudio.Engine != null) EnbWWAudioClass.LeaveRenderGate(EnbWWAudio.Engine);
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>vt+0 005AD350 -> 005AD380 (raw): the narrator is silent, the window closes, its gadgets go, the texts, the layout, the model FE01A.</summary>
    protected override void Destruct()
    {
        View98.Narrator198?.StopTalking();
        CloseBase();
        PasswordA8?.SetText(null, false);
        foreach (ref var button in ButtonsB4.AsSpan())
        {
            if (button is null) continue;
            EnbGadget.Destroy(button);
            button = null;
        }
        if (NameA4 is not null) EnbGadget.Destroy(NameA4);
        if (PasswordA8 is not null) EnbGadget.Destroy(PasswordA8);
        NameA4 = PasswordA8 = null;
        EnbAttachedTexts.Instance!.Remove(View98.Models1B8[0]);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        View98.DropModel(0);
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        base.Destruct();
    }

    // ---- the frame ----

    /// <summary>vt+0x60 005AD540 (raw): the screen, then the boxes: Tab goes from the name to the password and from there nowhere; the password left with Enter logs in, with Escape or Tab not.</summary>
    public override void Step()
    {
        if (_fetches) TakeAnswer();
        StepScreen();
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        name.Update();
        if (name.Tab39)
        {
            name.Tab39 = false;
            if (name.TabsBack) GoBackTo(1);
            else NextBox();
        }
        if (name.Entered)
        {
            name.Entered = false;
            if (EnterInNameLogsIn && !WaitsC9 && !ComesCA && !GoesCB) LogIn();
        }
        bool left = false;
        password.Update();
        if (password.Tab39)
        {
            password.Tab39 = false;
            if (password.TabsBack) GoBackTo(0);
            else
            {
                BoxD0 = -1;
                left = true;
            }
        }
        if (password.Escape3A)
        {
            password.Escape3A = false;
            LogsInAC = false;
        }
        else if (left) LogsInAC = false;
        else if (LogsInAC && !password.Active3C) LogIn();
    }

    // The model's movement is through; one that has none is (retail waits for good).
    private bool IsThrough() => View98.Plays1D4[0].Animation is null || View98.TakeEnded(0);

    /// <summary>005ADA50 (raw): the narrator stands and the model is there: his greeting, and who has heard that gets the password box. The model is away: the screen that follows. The server has
    /// answered: the way out. A question on the screen: the window waits. (Without a narrator nothing waits for him; retail reads through the null.)</summary>
    private void StepScreen()
    {
        var narrator = View98.Narrator198;
        if (ComesCA && (narrator is null || narrator.F220 != 0) && IsThrough())
        {
            ComesCA = false;
            WaitsC9 = false;
            SetReady(true);
            Greet(narrator);
        }
        if (NarratorGoesCE && (narrator is null || narrator.IsBodyHidden())) NarratorGoesCE = false;
        if (!NarratorGoesCE && GoesCB && WayOutA0 != 0 && IsThrough())
        {
            narrator?.StopTalking();
            int way = WayOutA0;
            WayOutA0 = 0; // retail comes here once, for the model tells its end once
            if (way == 10) Task9C.SetMode(3);
            else
            {
                View98.Marked1CC[3] = true;
                View98.Marked1CC[4] = true;
                Task9C.GoNext();
                View98.StopSpeech();
            }
            View98.StopPlay(4);
            View98.DropNarrator();
        }

        var question = View98.Object34 as IEnbViewQuestion;
        if (Task9C.Answered1D)
        {
            if (!EndLookedAtDA)
            {
                EndLookedAtDA = true;
                TellWhenTheAccountEnds(question);
            }
            if (question is not { Open7C: true })
            {
                Task9C.Answered1D = false;
                int empty = 0;
                for (int i = 0; i < 5; i++)
                    if (!Task9C.HasCharacter(i)) empty++;
                WayOutA0 = empty == 5 ? 10 : 0xD;
                Leave();
            }
        }
        if (View98.StepQuitQuestion()) SetReady(true);
        if (question is { Open7C: true } && !EndLookedAtDA)
        {
            if (!WaitsC9)
            {
                WaitsC9 = true;
                SetReady(false);
            }
            LoggingInD9 = false;
        }
        else if (WaitsC9 && !LoggingInD9 && !ComesCA && !_fetches)
        {
            WaitsC9 = false;
            SetReady(true);
        }
    }

    /// <summary>005ADAA7..005ADC78: the first time (or the first time after the registration, mode 9) the whole greeting; later one of three short ones. When one
    /// was said only "ReturningUser2" is said again, for it is not noted down.</summary>
    private void Greet(EnbClientAvatarObject? narrator)
    {
        if (EnbTutorialManager.Current is not { } tutorial) return;
        var greeting = View98.ModeBefore1B0 == 9 ? "WelcomeReg\0"u8 : "Welcome\0"u8;
        if (!tutorial.HasBeenPlayed(greeting))
        {
            narrator?.Narrate(greeting, false);
            tutorial.MarkPlayed("Welcome\0"u8);
            tutorial.MarkPlayed("WelcomeReg\0"u8);
            return;
        }
        Span<byte> again = stackalloc byte[0x10];
        again.Clear();
        "ReturningUser"u8.CopyTo(again);
        again[13] = (byte)('0' + (int)(Seconds() % 3));
        if (!tutorial.HasBeenPlayed(again))
        {
            narrator?.Narrate(again, true);
            tutorial.MarkPlayed("ReturningUser0\0"u8);
            tutorial.MarkPlayed("ReturningUser1\0"u8);
        }
        GoToBox(1);
    }

    /// <summary>005ADE1F..005ADEA0: the narrator walks off, the model slides out, the banner goes.</summary>
    private void Leave()
    {
        View98.SetNarratorAway(true);
        NarratorGoesCE = true;
        bool found = View98.SetPlay(0, "FE01A.FE01A-2");
        View98.PlayOnce(0, !found);
        if (View98.Models1B8[0] is { } model) EnbAttachedTexts.Instance!.Get(BannerText, model).RestartText(2);
        GoesCB = true;
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 005AD610(action) (RET 4; raw): nothing while the window comes, waits or goes; each with a click.</summary>
    public override bool OnAction(int action)
    {
        if (WaitsC9 || ComesCA || GoesCB) return false;
        switch (action)
        {
            case ActionName:
                GoToBox(0);
                break;
            case ActionPassword:
                GoToBox(1);
                break;
            case ActionLogIn:
                LogIn();
                break;
            case ActionAccount:
                Task9C.OpenAccountPage();
                break;
            case ActionQuit:
                SetReady(false);
                View98.AskToQuit();
                break;
            case ActionNextBox:
                NextBox();
                break;
            default:
                return false;
        }
        EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
        return true;
    }

    /// <summary>005AE390 (raw): from no box to the name, from there to the password, from there to none.</summary>
    private void NextBox()
    {
        BoxD0++;
        if (BoxD0 == 2) BoxD0 = -1;
        if (BoxD0 is 0 or 1) GoToBox(BoxD0, BoxD0 == 1 || LogsInAC);
    }

    /// <summary>Not in the original client: Enter in the box of the name logs in, too. In retail it only leaves the box.</summary>
    protected virtual bool EnterInNameLogsIn => false;

    /// <summary>Not in the original client: Shift+Tab, to the other box; what stands there stays.</summary>
    private protected void GoBackTo(int box)
    {
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        var to = box == 0 ? name : password;
        (box == 0 ? password : name).SetActive(false);
        if (new ReadOnlySpan<byte>(to.Text30->Text00, EnbStringEditor.StrLen(to.Text30->Text00) + 1).SequenceEqual(EnbLoginTask.NoName)) to.SetText(null, false);
        to.Typed3B = true; // else its text goes
        to.SetActive(true);
        BoxD0 = box;
        LogsInAC = box == 1;
    }

    private void GoToBox(int box) => GoToBox(box, box == 1);

    // The other box is left first; the text of this one goes.
    private void GoToBox(int box, bool logsIn)
    {
        BoxD0 = box;
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        var to = box == 0 ? name : password;
        (box == 0 ? password : name).SetActive(false);
        to.SetActive(true);
        to.SetText(null, false);
        LogsInAC = logsIn;
    }

    /// <summary>005AE450 (raw): both texts to the task, which logs in; refused at once: the narrator says so, the second time with other words.</summary>
    private void LogIn()
    {
        if (NameA4 is not { } name || PasswordA8 is not { } password) return;
        LoggingInD9 = true;
        WaitsC9 = true;
        LogsInAC = false;
        name.SetActive(false);
        password.SetActive(false);
        SetReady(false);
        byte* first = name.CopyText();
        byte* second = password.CopyText();
        try
        {
            Task9C.SetUserName(first);
            Task9C.SetPassword(second);
        }
        finally
        {
            EnbRetailHeap.FreeMemory(first);
            new Span<byte>(second, EnbStringEditor.StrLen(second)).Clear();
            EnbRetailHeap.FreeMemory(second);
        }
        View98.Narrator198?.StopTalking();
        _fetches = true;
        TakeAnswer();
    }

    // Not as in retail, whose game stands still in vt+0x4C until the ticket is there: the window waits as it does for the characters, and asks once a frame.
    private bool _fetches;
    private protected bool IsFetching => _fetches;

    /// <summary>Not in the original client: false, and the login that was pressed waits with everything dim, and goes on by itself (an update of the game's files).</summary>
    protected virtual bool MayLogIn() => true;

    private void TakeAnswer()
    {
        if (!MayLogIn()) return;
        if (Task9C.LogIn() is not { } refused) return;
        _fetches = false;
        LoggingInD9 = true;
        if (!refused) return;
        View98.Narrator198?.Narrate(RefusedB0 < 1 ? "RejectedOnce\0"u8 : "RejectedTwice\0"u8, true);
        RefusedB0++;
        SetReady(true);
        WaitsC9 = false;
        LoggingInD9 = false;
    }

    /// <summary>005AE160 (on) and 005AE240 (off) (raw): the buttons, and how much of the texts is seen.</summary>
    public void SetReady(bool on)
    {
        if (View98.Models1B8[0] is not { } model) return;
        for (int i = 0; i < ButtonsB4.Length; i++)
        {
            if (ButtonsB4[i] is not { } button) continue;
            button.SetEnabled(on);
            Show(EnbAttachedTexts.Instance!.Get(ButtonText(i), model), on);
        }
        if (NameA4?.Text44 is { } name) Show(name, on);
        if (PasswordA8?.Text44 is { } password) Show(password, on);
    }

    private static void Show(EnbInterfaceTextElementRenderObj text, bool on)
    {
        text.Field2FC = on ? 1f : Dimmed;
        text.Byte4C5 = 0;
    }

    /// <summary>005AE9D0(event, gadget) (RET 8; raw), on the interface's map with the key 0: a sound when a gadget the mouse is on begins to flash. (No gadget: reported, 00B76BEC, line 0x362.)</summary>
    private static void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, 0x00B812D8, 0x362);
            return;
        }
        if (gadget.Flash20.Present && (gadget.Flags2C & 4) != 0) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
    }

    // ---- the end of the account ----

    /// <summary>005AEA60 (raw): seven days or less from the day of the server's time (gmtime 00A2A68F) to the day the account ends, or that is past: it is told. A text that is no day tells
    /// nothing. The proxy takes the copy of gmtime's answer out (005AEBCE), for with a bad time there is none and the bare client.exe crashed; its notice reckons with what lies on the stack then.
    /// Here the day is always the right one, and a time below 0 tells nothing: better on purpose.</summary>
    private void TellWhenTheAccountEnds(IEnbViewQuestion? question)
    {
        var text = Task9C.EndsOn1100;
        int end = text.IndexOf((byte)0);
        if (end >= 0) text = text[..end];
        if (question is null || !TryDay(text, out int ends)) return;
        long now = Task9C.ServerTime1130;
        if (now < 0 || ends - (int)(now / 86400) > 7) return;
        var before = "It appears your Earth & Beyond account will expire on "u8;
        var after = ". Please use the \"Account Management\" menu to update your billing information or add a Game Time code.\0"u8;
        var say = new byte[before.Length + text.Length + after.Length];
        before.CopyTo(say);
        text.CopyTo(say.AsSpan(before.Length));
        after.CopyTo(say.AsSpan(before.Length + text.Length));
        question.Ask("OK_SMALL\0"u8, say, 0x140);
    }

    // sscanf "%d/%d/%d" and mktime, which knows the years 1970 to 2037: the days since 1970.
    private static bool TryDay(ReadOnlySpan<byte> text, out int day)
    {
        day = 0;
        Span<int> parts = stackalloc int[3];
        for (int i = 0; i < 3; i++)
        {
            while (!text.IsEmpty && text[0] is 0x20 or >= 9 and <= 13) text = text[1..];
            if (!Utf8Parser.TryParse(text, out parts[i], out int used)) return false;
            text = text[used..];
            if (i == 2) break;
            if (text.IsEmpty || text[0] != (byte)'/') return false;
            text = text[1..];
        }
        if (parts[2] is < 1970 or > 2037 || parts[0] is < 1 or > 12 || parts[1] is < 0 or > 99) return false;
        day = new DateOnly(parts[2], parts[0], 1).DayNumber - new DateOnly(1970, 1, 1).DayNumber + parts[1] - 1;
        return true;
    }
}
