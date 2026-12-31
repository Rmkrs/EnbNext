using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A window with the picture of Megan, who helps (0xA8 bytes, vtable 00AF4F74; ui_petition_avatar_pip.cpp 005D4150..005D46C0). Nobody makes it alone: it is the base of <see cref="EnbHelpWindow"/> and <see
/// cref="EnbComplaintWindow"/>. Both have a page of their own at +0xA8, with the same code apart in retail; that code is here once. Not called: 005D4552. Type: +0xA8.</summary>
public abstract unsafe class EnbHelpPanel : EnbChatPanelBase
{
    /// <summary>00B83E80: ui_petition_avatar_pip.cpp.</summary>
    private const uint File = 0x00B83E80;

    protected readonly EnbSClient Sclient;
    /// <summary>+0xA0: Megan, counted.</summary>
    internal EnbClientAvatarObject? PersonA0 { get; private set; }
    /// <summary>+0xA4: her picture.</summary>
    internal EnbAvatarPip? PictureA4 { get; private set; }
    /// <summary>+0xA8 of both classes: the page that is open over it or in place of it, counted.</summary>
    internal EnbChatPanelBase? PageA8 { get; private protected set; }
    /// <summary>+0xB0 of both classes: the buttons by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsB0;
    internal EnbUiButtonGadget? Button(int id) => _buttonsB0[id - 1];

    /// <summary>005D4150(client) (RET 4).</summary>
    protected EnbHelpPanel(EnbSClient sclient, uint size, int buttons) : base(sclient, size)
    {
        Sclient = sclient;
        _buttonsB0 = new EnbUiButtonGadget?[buttons];
    }

    /// <summary>vt+0 005D3450 and 005D57E0, then 005D41D0.</summary>
    protected override void Destruct()
    {
        PageA8?.Release();
        PageA8 = null;
        PictureA4?.Release();
        PictureA4 = null;
        PersonA0?.ReleaseRef();
        PersonA0 = null;
        base.Destruct();
    }

    /// <summary>In 005D34F0 and 005D5880 (raw): a button that does not flash, and that goes away while it is off instead of being dimmed.</summary>
    protected void AddHelpButton(int id, string part, ReadOnlySpan<byte> text, ReadOnlySpan<byte> tooltips, ReadOnlySpan<byte> tooltip, Vector3? colour)
    {
        var button = _buttonsB0[id - 1] = AddButton(part, id, text);
        if (button is null) return; // retail ends there
        button.SetLocalizedTooltip(tooltips, tooltip);
        button.Flags5C &= 0xF7; // it does not flash
        button.Looks60 = (button.Looks60 & ~(EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff)) | EnbButtonGadget.HidesOff;
        if (colour is { } c) EnbEffectMaterials.SetEmissiveRecursive(button.Object30, c.X, c.Y, c.Z);
    }

    /// <summary>The ends of 005D34F0 and 005D5880 (raw): it is moved by its background, whose middle is that of the part "frame04".</summary>
    protected void AddFrameBack()
    {
        Vector3 middle = default;
        if (Model84!.GetSubObjectByName("frame04") is { } frame) // 00B83DEC
        {
            frame.ValidateTransform();
            middle = new Vector3(frame.Transform.M14, frame.Transform.M24, frame.Transform.M34);
            frame.ReleaseRef();
        }
        AddBack(true, middle);
    }

    /// <summary>vt+0x54 005D4310 (raw): Megan of avatardef.ini, in the part "Avatar". No model (00B7D754, line 0x47) is reported, no such part asserted ("avatar_vp" 00B83E64, line 0x52).</summary>
    public override void Load()
    {
        if (Model84 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D754, File, 0x47);
            return;
        }
        var place = model.GetSubObjectByName("Avatar"); // 00B83E78
        if (place is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B83E64, File, 0x52);
            return;
        }
        PersonA0?.ReleaseRef();
        PersonA0 = null;
        PersonA0 = new EnbClientAvatarObject(EnbClientAvatarData.Create(2, "Megan"), 1, 0, null); // 00B83E70
        PictureA4 = new EnbAvatarPip();
        PictureA4.Init(Client40!.GetSClient(), place, false);
        place.ReleaseRef();
    }

    /// <summary>vt+0x58 005D45D0, on its own layer.</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ShowPerson();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005D42E0.</summary>
    public override void Close()
    {
        CloseBase();
        PictureA4?.Leave();
    }

    /// <summary>005D4660.</summary>
    protected void ShowPerson() => PictureA4?.Show(null, 0, PersonA0);

    /// <summary>vt+0x7C 005D36D0 and 005D5EC0(view, open) (RET 8; raw): its page goes with it.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        PageA8?.SetView(view, open);
    }

    /// <summary>In 005D3710, 005D3800 and 005D5A90 (raw): a page that has done its work goes. When it has said 2 the window closes and says the same. The buttons work again.</summary>
    protected bool StepPage(bool opensAgain)
    {
        if (PageA8 is not { Value98: not 0 } page) return false;
        page.SetView(null, false);
        if (page.Value98 == 2)
        {
            Close();
            Value98 = 2;
        }
        else if (opensAgain && !Open7C) Open();
        page.Release();
        PageA8 = null;
        for (int id = 2; id <= _buttonsB0.Length; id++) Button(id)?.SetEnabled(true);
        return true;
    }

    /// <summary>In 005D38F0 and 005D5B70 (raw): the page lies on the window, on the bone "TRANS_BONE", and of the buttons only the one that was pressed is left.</summary>
    protected void OpenOver(EnbChatPanelBase page)
    {
        PageA8 = page;
        page.JoinWindow(this);
        page.Load();
        page.AttachTo(Model84, "TRANS_BONE"); // 00B83E20
        page.SetView(View48, true);
    }

    /// <summary>The ends of 005D38F0 and 005D5B70.</summary>
    protected void LeaveOnly(int pressed)
    {
        for (int id = 2; id <= _buttonsB0.Length; id++) Button(id)?.SetEnabled(id == pressed);
    }

    /// <summary>The first cases of 005D38F0 and 005D5B70: the page is asked to go, or without one the window closes and has done its work.</summary>
    protected void Leave()
    {
        PlayClick();
        if (PageA8 is { } page)
        {
            page.AskToLeave();
            return;
        }
        Close();
        Value98 = 2;
    }

    protected static void PlayClick() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
}

/// <summary>"Get Help" of the chat (0xCC bytes, vtable 00AF4E14, model HSI01A; 005D33B0..005D3F80): what the player needs. The knowledge base, a bug and the account are pages of the browser, a question about the game and a player who is stuck an
/// <see cref="EnbPetitionWindow"/> over it, another player an <see cref="EnbComplaintWindow"/> in its place. Not called: 005D3F80, 005D4070, 005D40B0. Type: +0xCC.</summary>
public sealed class EnbHelpWindow : EnbHelpPanel
{
    internal const int Exit = 1, Knowledge = 2, Bug = 3, Billing = 4, GamePlay = 5, Stuck = 6, Player = 7;

    /// <summary>005D33B0(client) (RET 4).</summary>
    public EnbHelpWindow(EnbSClient sclient) : base(sclient, 0xCC, Player) { }

    /// <summary>vt+0x54 005D34F0 (raw). The colours are set by 005D3320, 005D3350 and 005D3380.</summary>
    public override void Load()
    {
        if (!LoadModel("hsi01a\0"u8, "fa_hsi01a.ini\0"u8)) return; // 00B83E08, 00B83E10
        var green = new Vector3(0f, 0.66f, 0f);
        var yellow = new Vector3(0.99f, 0.99f, 0.33f);
        var red = new Vector3(0.66f, 0f, 0f);
        // 00B83CD0, 00B83CF0 and 00B83D10
        Add(Exit, "EXIT2", default, "EXIT2\0"u8, null);
        Add(Knowledge, "KNOWLEDGE", "KNOWLEDGE_hsi01a\0"u8, "KNOWLEDGE\0"u8, green);
        Add(Bug, "BUG", "BUG_hsi01a\0"u8, "BUG\0"u8, yellow);
        Add(Billing, "BILLING", "BILLING_hsi01a\0"u8, "BILLING\0"u8, yellow);
        Add(GamePlay, "GAMEPLAY", "GAMEPLAY_hsi01a\0"u8, "GAMEPLAY\0"u8, red);
        Add(Stuck, "STUCK", "STUCK_hsi01a\0"u8, "STUCK\0"u8, red);
        Add(Player, "PLAYER", "PLAYER_hsi01a\0"u8, "PLAYER\0"u8, red);
        AddFrameBack();
        base.Load();
    }

    private void Add(int id, string part, ReadOnlySpan<byte> text, ReadOnlySpan<byte> tooltip, Vector3? colour) => AddHelpButton(id, part, text, "UI_PETITION\0"u8, tooltip, colour); // 00B83DF8

    /// <summary>vt+0x60 005D3710 (raw).</summary>
    public override void Step()
    {
        StepClosed();
        ShowPerson();
    }

    /// <summary>vt+0x64 005D3800: also while one of its pages is there in its place.</summary>
    public override void StepClosed()
    {
        if (StepPage(true)) SayGamePlay("GAMEPLAY\0"u8);
    }

    private void SayGamePlay(ReadOnlySpan<byte> tooltip) => Button(GamePlay)?.SetLocalizedTooltip("UI_PETITION\0"u8, tooltip);

    /// <summary>vt+0x68 005D38F0(id) (RET 4; raw). While there is a page nothing but the way out works.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                Leave();
                return true;
            case Knowledge or Bug or Billing:
                if (PageA8 is not null) return true;
                Close();
                PageA8 = id switch
                {
                    Knowledge => new EnbPopupBrowserWindow(Sclient, EnbWebLinks.News, "Knowledgebase\0"u8, default), // 00B7D1C4
                    Bug => new EnbPopupBrowserWindow(Sclient, 2, "Bug Submission\0"u8, default),                     // 00B83E4C
                    _ => new EnbPopupBrowserWindow(Sclient, 1, "Tech Support\0"u8, default),                         // 00B83E3C
                };
                Show(PageA8);
                return true;
            case GamePlay or Stuck:
                if (id == GamePlay) SayGamePlay("GAMEPLAY2\0"u8); // 00B83E30
                if (PageA8 is not null) return true;
                OpenOver(new EnbStuckPetitionWindow(Sclient, id == Stuck ? 2 : 1));
                PlayClick();
                LeaveOnly(id);
                return true;
            case Player:
                if (PageA8 is not null) return true;
                Close();
                PageA8 = new EnbComplaintWindow(Sclient);
                PageA8.JoinWindow(this);
                Show(PageA8);
                return true;
            default: return false;
        }
    }

    private void Show(EnbChatPanelBase page)
    {
        page.Load();
        page.SetView(View48, true);
        PlayClick();
    }
}

/// <summary>What another player has done (0xC8 bytes, vtable 00AF5248, model HSI04A; 005D5740..005D6010): each of the five goes on with an <see cref="EnbPlayerPetitionWindow"/>. Not called: 005D5E72, 005D5F00, 005D5F40, 005D5FA0, 005D6000.
/// Type: +0xC8.</summary>
public sealed class EnbComplaintWindow : EnbHelpPanel
{
    internal const int Exit = 1, Name = 2, Harass = 3, Game = 4, Spam = 5, Cheating = 6;

    /// <summary>005D5740(client) (RET 4).</summary>
    public EnbComplaintWindow(EnbSClient sclient) : base(sclient, 0xC8, Cheating) { }

    /// <summary>vt+0x54 005D5880 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("hsi04a\0"u8, "fa_hsi04a.ini\0"u8)) return; // 00B84248, 00B84250
        // 00B840FC, 00B84118 and 00B84134
        Add(Exit, "exit2", default, "EXIT\0"u8);
        Add(Name, "button_01", "BAD_NAME_hsi04a\0"u8, "NAME\0"u8);
        Add(Harass, "button_02", "CHAT_HARASS_hsi04a\0"u8, "HARASS\0"u8);
        Add(Game, "button_03", "GAME_HARASS_hsi04a\0"u8, "GAME\0"u8);
        Add(Spam, "button_04", "SPAM_hsi04a\0"u8, "SPAM\0"u8);
        Add(Cheating, "button_05", "CHEATING_hsi04a\0"u8, "CHEATING\0"u8);
        AddFrameBack();
        base.Load();
    }

    private void Add(int id, string part, ReadOnlySpan<byte> text, ReadOnlySpan<byte> tooltip) => AddHelpButton(id, part, text, "UI_PETITION_PLAYER\0"u8, tooltip, new Vector3(0.33f, 0.33f, 0.99f)); // 00B84230

    /// <summary>vt+0x60 005D5A90 (raw).</summary>
    public override void Step()
    {
        StepPage(false);
        ShowPerson();
    }

    /// <summary>vt+0x64 005D5B50: nothing.</summary>
    public override void StepClosed() { }

    /// <summary>vt+0x68 005D5B70(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                Leave();
                return true;
            case >= Name and <= Cheating:
                if (PageA8 is not null) return true;
                OpenOver(new EnbPlayerPetitionWindow(Sclient, id + 1));
                LeaveOnly(id);
                return true;
            default: return false;
        }
    }
}
