using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The chat (the sclient's +0x127C; 0x268 bytes, vtable 00AEFF1C; ui_chat_panel.cpp 00561DD0..0056CBE0): the strip with the picture of the person who speaks, the button that changes the window of the lines, five
/// menus and what they open. Here: how it is made, opened and closed, the person, and the window of the lines; the channels, the menus and the lines that come in are in the other file. +0xF0 and +0xF4 are never set.
/// Nobody calls 00565BC0, 00565C00, 00565C40, 00567520, 00567930, 00567970, 00568910, 00568950 and 00565100. Type: +0x268.</summary>
public unsafe partial class EnbChatPanel : EnbChatPanelBase, IEnbChatPanel
{
    /// <summary>00B7CD5C: ui_chat_panel.cpp.</summary>
    private const uint File = 0x00B7CD5C;
    private const int LargerId = 1, SmallerId = 2, SplitId = 3, AcceptId = 4, PersonId = 5, PersonFrameId = 6, MenuId = 8, ChoiceId = 0xF, HelpKeyId = 0x10;
    private const int Menus = 5;
    private static readonly EnbSignalHandler<EnbChatWindowEvent> s_onWindow = static (object target, ref EnbChatWindowEvent e, nuint key, object? _) => ((EnbChatPanel)target).OnWindow(ref e, key);

    private readonly EnbSClient _sclient;
    /// <summary>+0xA8..+0xBC: the person larger and smaller, the next window of lines, "yes", the person, and the frame round a small one.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsA8 = new EnbUiButtonGadget?[6];
    internal ReadOnlySpan<EnbUiButtonGadget?> ButtonsA8 => _buttonsA8;
    /// <summary>+0x110: the picture of the person.</summary>
    internal EnbAvatarPip? Person110 { get; private set; }
    /// <summary>+0x114: the part "cockpit" of the model, counted. It is there while the picture is.</summary>
    internal EnbRenderObjClass? Cockpit114 { get; private set; }
    /// <summary>+0x118: whose picture is there.</summary>
    public uint Target118 { get; private set; }
    /// <summary>+0x11C: the player's target, who is there again when the one who spoke has finished.</summary>
    internal uint Kept11C { get; private set; }
    /// <summary>+0x120: the picture is a large one.</summary>
    internal bool Large120 { get; private set; } = true;
    /// <summary>+0x124: the name below it.</summary>
    private EnbHeapString _name124;
    /// <summary>+0x134: which window of lines, 1..3; 0 none yet.</summary>
    internal int Kind134 { get; private set; }
    /// <summary>+0x138: that window.</summary>
    internal EnbSplitChatWindow? Window138 { get; private set; }
    public float? LowerEdge138 => Window138?.LowerEdgeC8;
    /// <summary>+0x13C: what was said last.</summary>
    internal EnbChatLog? Log13C { get; private set; }
    /// <summary>+0x140: the line that is typed.</summary>
    internal EnbChatGadget? Input140 { get; private set; }
    /// <summary>+0x1E8: the menu of who can be answered.</summary>
    internal EnbChatReplyMenu? Reply1E8 { get; private set; }
    /// <summary>+0x258: the lamp for a bad connection, counted.</summary>
    internal EnbRenderObjClass? Lamp258 { get; private set; }
    /// <summary>+0x25C (0056BA80): it blinks; +0x260 the seconds since it changed.</summary>
    public bool IsTrouble25C { get; private set; }
    private float _blink260;
    /// <summary>+0x264: the server waits for a "yes".</summary>
    public bool IsAsking264 { get; private set; }
    /// <summary>+0x267: the name stands below the picture.</summary>
    internal bool Named267 { get; private set; }

    private EnbOptionsManager? Options => _sclient.Options;

    /// <summary>ConstructChatPanel 00561DD0(sclient) (RET 4).</summary>
    public EnbChatPanel(EnbSClient sclient) : base(sclient, 0x268)
    {
        _sclient = sclient;
        _name124.Construct();
        ConstructTexts();
    }

    /// <summary>vt+0 00562410 -&gt; 00562440.</summary>
    protected override void Destruct()
    {
        _openD4 = null;
        if (Lamp258 is { } lamp)
        {
            Model84?.RemoveSubObject(lamp);
            lamp.RemoveFromScene();
            lamp.ReleaseRef();
            Lamp258 = null;
        }
        for (int i = 0; i < Menus; i++)
        {
            _menusC0[i]?.Release();
            _menusC0[i] = null;
        }
        Person110?.Release();
        Person110 = null;
        LeaveWindow();
        Cockpit114?.ReleaseRef();
        Cockpit114 = null;
        Log13C?.Destruct();
        Log13C = null;
        Reply1E8?.Release();
        Reply1E8 = null;
        EnbGadget.Destroy(Input140);
        Input140 = null;
        PageF8?.Release();
        PageF8 = null;
        Page104?.Release();
        Page104 = null;
        DestructTexts();
        _name124.Destruct();
        base.Destruct();
    }

    /// <summary>vt+0x54 005629E0 (raw from 00562B4A): the model and what stands on it, the menus, the window of the lines the player had last.</summary>
    public override void Load()
    {
        if (!LoadModel("tsi05b\0"u8, "fa_tsi05b.ini\0"u8)) return; // 00B7CCE4, 00B7CCEC
        Cockpit114 = Model84!.GetSubObjectByName("cockpit"); // 00B7CCD8
        Cockpit114?.SetHidden(true);
        Lamp258 = EnbW3DAssetManager.Instance!.CreateRenderObj("connect_break"); // 00B7CCC8
        if (Lamp258 is not null)
        {
            Model84.AddSubObjectToBone(Lamp258, "frame_detail"); // 00B7CCB8
            Lamp258.SetHidden(true);
        }
        IsTrouble25C = false;
        _blink260 = 0f;
        for (int i = 0; i < _buttonsA8.Length; i++)
        {
            // 00B7C284, 00B7C268, 00B7C2A0.
            string part = i switch { 0 => "RESIZE_MAX00", 1 => "RESIZE_MIN00", 2 => "GIZMO_EXPAND", 3 => "B05", 4 => "AVATAR_THEM", _ => "FRAME_DETAIL_MI" };
            var tooltip = i switch { 0 => "RESIZE_MAX\0"u8, 1 => "RESIZE_MIN\0"u8, 2 => "GIZMO_EXPAND\0"u8, 3 => default, _ => "AVATAR_THEM\0"u8 };
            _buttonsA8[i] = AddButton(part, i + LargerId, i + LargerId == AcceptId ? "message_TSI05B\0"u8 : default);
            if (!tooltip.IsEmpty) _buttonsA8[i]?.SetLocalizedTooltip("UI_CHAT_PANEL\0"u8, tooltip);
        }
        if (Button(PersonFrameId) is { } frame && Button(PersonId) is { } person)
        {
            frame.SetSortFrom(-1, person);
            Button(LargerId)?.SetSortFrom(-1, frame);
            Button(SmallerId)?.SetSortFrom(-1, frame);
        }
        Ask(false, default);
        Reply1E8 = new EnbChatReplyMenu(_sclient);
        Reply1E8.Load();
        Person110 = new EnbAvatarPip();
        ShowName(false);
        Log13C = new EnbChatLog(200, Options!);
        Input140 = new EnbChatGadget(_sclient);
        NextWindow();
        LoadChannel();
        for (int i = 0; i < Menus; i++) OpenMenu(i);
        _openD4 = null;
    }

    private EnbUiButtonGadget? Button(int id) => _buttonsA8[id - LargerId];

    /// <summary>vt+0x58 00562F50 (raw).</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Person110!.Init(_sclient, Button(PersonId)?.Object30, false);
            Window138?.Open();
            OpenPanel();
            Reply1E8!.SetView(View48, false);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00563060.</summary>
    public override void Close()
    {
        _openD4 = null;
        Window138?.Close();
        CloseBase();
    }

    /// <summary>vt+0x60 005630B0 (raw): the windows it has open, the answer, the person, the menus; the lamp changes each half second; who comes into a group or a guild or leaves it has other channels.</summary>
    public override void Step()
    {
        StepPage();
        StepOptionsPage();
        StepReply();
        StepPerson();
        if (Window138 is { Value98: not 0 }) NextWindow();
        foreach (var menu in _menusC0) menu?.Step();
        if (!_joined227)
        {
            JoinChannels();
            _joined227 = true;
        }
        if (IsTrouble25C)
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            _blink260 += EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f); // 00AEDC40
            if (_blink260 > 0.5f) // 00AE7930
            {
                _blink260 -= 0.5f;
                Lamp258?.SetHidden(!Lamp258.IsHidden());
            }
        }
        bool group = _sclient.IsInGroup(), guild = _sclient.HasOwnGuild();
        if (group == _inGroup265 && guild == _inGuild266) return;
        (_inGroup265, _inGuild266) = (group, guild);
        OpenMenu(ChannelMenu);
    }

    /// <summary>0056BA40(on) (RET 4): the lamp, first dark.</summary>
    public void SetTrouble(bool on)
    {
        _blink260 = 0f;
        IsTrouble25C = on;
        Lamp258?.SetHidden(true);
    }

    /// <summary>vt+0x68 00563280(id) (RET 4; raw). The button of the window changes it, with the right button it hides the lines.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case LargerId: ShowPerson(true); break;
            case SmallerId: ShowPerson(false); break;
            case SplitId:
                if ((EnbGadget.EventFlags & 0x70) == 0) NextWindow();
                else Window138?.ToggleHidden();
                break;
            case AcceptId: Accept(); break;
            case PersonId or PersonFrameId: TalkToTarget(); break;
            case >= MenuId and < MenuId + Menus:
                EnbRslSoundSystem.LoadAudioResource("SR_scifielectronic42.wav"u8, 2); // 00B7CD10
                _openD4 = _menusC0[id - MenuId];
                if (id == MenuId + ChannelMenu) _openD4?.SelectText(TextOf(in _label1F4));
                break;
            case ChoiceId:
                EnbRslSoundSystem.LoadAudioResource("TextClick03.wav"u8, 2); // 00B7CCFC
                OnChoice();
                _openD4 = null;
                break;
            case HelpKeyId: OpenBrowser(6); break;
            default: return false;
        }
        return true;
    }

    /// <summary>vt+0x70 0056BC10(keys) (RET 4); none: reported (line 0x905).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x905);
        else keys.AddKeys(Keys4C, "Help"u8, HelpKeyId); // 00B7D0E8
    }

    /// <summary>vt+0x74 0056BD80(keys) (RET 4); none: line 0x90D.</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x90D);
        else keys.RemoveKeys(Keys4C, "Help"u8);
    }

    /// <summary>vt+0x7C 00563620(view, open) (RET 8): with all it has; only its lines and its menus open with it.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            SetViewBase(view, open);
            Window138?.SetView(view, true);
            PageF8?.SetView(view, false);
            Page104?.SetView(view, false);
            Reply1E8?.SetView(view, false);
            OpenMenu(EmoteMenu);
            if (_sclient.OwnReport is not null) OpenMenu(HelpMenu); // the client has it after its panel is made
            if (_sclient.OwnOptions is not null) OpenMenu(OptionsMenu);
            foreach (var menu in _menusC0)
            {
                menu?.Shut();
                menu?.SetView(view, true);
            }
        }
        finally { sort.Close(); }
    }

    // ---- the window of the lines ----

    /// <summary>0056C0C0: the window of the option, and after it the next one; that is kept, and the options are saved.</summary>
    private void NextWindow()
    {
        uint kind;
        if (Kind134 == 0) kind = (uint)(Options?.GetInteger("DefaultChatWindow"u8) ?? 0); // 00B7D224
        else
        {
            kind = (uint)Kind134 + 1;
            if (_fontsOpen10D) ClosePage();
        }
        MakeWindow(kind > 3 ? 1 : (int)kind);
        var option = Options != null ? Options.FindInteger("DefaultChatWindow"u8) : null;
        if (option == null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x949);
            return;
        }
        option->Value = Kind134;
        if (EnbIniClass.WritingFiles is { } files) Options!.Save(EnbGameFiles.Factory, files);
    }

    /// <summary>0056C6A0, in line in 00562440 and 0056C180: the window goes, and nobody hears it any more.</summary>
    private void LeaveWindow()
    {
        if (Window138 is not { } window) return;
        EnbSignalMap.Windows.Disconnect(window.Key, this, s_onWindow);
        window.SetView(null, false);
        window.Release();
        Window138 = null;
    }

    /// <summary>0056C180(kind) (RET 4): another window with the same lines and the same typed line, and its picture on the button. A kind that is none: asserted (line 0x964), and no window; the picture is reported
    /// (00B7D23C, line 0x974), or 0x977 when it is not there.</summary>
    private void MakeWindow(int kind)
    {
        bool open = Open7C;
        LeaveWindow();
        Kind134 = kind;
        if (kind is < 1 or > 3)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x964);
            Kind134 = 0;
        }
        else
        {
            var window = Window138 = new EnbSplitChatWindow(_sclient, Log13C, Input140, kind - 1);
            EnbSignalMap.Windows.Connect(window.Key, this, s_onWindow);
            window.JoinWindow(this);
            window.Load();
            window.SetView(View48, open);
            SelectChannel(Channel148);
        }
        // 00B7C2E0.
        string? picture = kind switch { 1 => "if_chat.tga", 2 => "if_chat02.tga", 3 => "if_chat03.tga", _ => null };
        if (picture is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D23C, File, 0x974);
        else if (EnbW3DAssetManager.Instance!.GetTexture(picture, 1, 0, true) is { } texture)
        {
            Button(SplitId)?.SetTexture(texture);
            texture.ReleaseRef();
        }
        else EnbRetailReport.ReportFailIfTriggered(0x00B76BE0, File, 0x977);
    }

    /// <summary>0056C730(event, window) (RET 8), from 00418B24: a press on the button that says where a line goes: the next place. Another window: reported ("chat_int != ChatInt.Peek()" 00B7D24C, line 0x989).</summary>
    private void OnWindow(ref EnbChatWindowEvent e, nuint key)
    {
        if (Window138 is null || key != Window138.Key)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D24C, File, 0x989);
            return;
        }
        if (e.What == 1) PressDestination();
    }

    /// <summary>In line there, and for Next's own chat: the button that says where a line goes.</summary>
    internal void PressDestination()
    {
        EnbRslSoundSystem.LoadAudioResource("TextClick03.wav"u8, 2);
        RebuildDestinations();
        NextDestination(false);
    }

    /// <summary>In line in 00563280, and for Next's own chat: the player says yes.</summary>
    internal void Accept()
    {
        ((IEnbInterfaceClient)_sclient).AcceptPending00750800();
        Button(AcceptId)?.SetEnabled(false);
    }

    /// <summary>What the server asks, as it stands on the button.</summary>
    internal ReadOnlySpan<byte> Asked => EnbAttachedTexts.Instance!.Get("message_TSI05B\0"u8, Model84).Style.String08.Text;

    // ---- who is spoken to ----

    /// <summary>00563910(id, the player's target) (RET 8; raw): the picture and the name of a person. The target stays (+0x11C), and whoever else speaks is there until he has finished (+0x204 of the person: 1 stays, 2
    /// speaks). An object that is not there: nobody, but the picture goes with <see cref="StepPerson"/>. Nothing in a station.</summary>
    public void SetTarget(uint id, bool isPlayer)
    {
        if (_sclient.IsInAvatarPresentation) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var target = _sclient.GetMainViewTarget();
            if (_sclient.FindClientObjectByObjectId(id) is not { } obj)
            {
                Target118 = Kept11C = 0;
                return;
            }
            bool stays = obj == target || isPlayer;
            if (Target118 != id)
            {
                Target118 = id;
                if (stays || Kept11C != 0) Person110!.Leave();
                Person110!.Show(null, id, null);
            }
            else if (!stays) return;
            if (stays) Kept11C = id;
            if (Person110!.Person2C is { } person)
            {
                person.SetF204(stays ? 1 : 2);
                // Its first name; retail reads on where it has no end.
                var name = person.AvatarData.Bytes.AsSpan(0xD4, 0x14);
                int end = name.IndexOf((byte)0);
                Set(ref _name124, end < 0 ? name : name[..end]);
            }
            ShowPerson(Large120);
            if (stays) Named267 = false;
        }
        finally { sort.Close(); }
    }

    /// <summary>00563C50: the person has left or has finished: the player's target is there again, or nobody. The picture of a large one goes on.</summary>
    private void StepPerson()
    {
        var pip = Person110!;
        if (Target118 != 0 && (_sclient.FindClientObjectByObjectId(Target118) is null || pip.Person2C is { F204: 0 }))
        {
            pip.Leave();
            Cockpit114?.SetHidden(true);
            if (Target118 == Kept11C) Kept11C = 0;
            Target118 = Kept11C;
        }
        if (Target118 == 0)
        {
            if (Named267) ShowName(false);
            return;
        }
        if (Large120) pip.Show(null, Target118, null);
        if (!Named267) ShowName(true);
    }

    /// <summary>00563DC0(on) (RET 4; raw): the name, and the parts round a person, large or small; without anybody none of both.</summary>
    private void ShowName(bool on)
    {
        var text = EnbAttachedTexts.Instance!.Hold("avatar_name_TSI05B\0"u8, Model84); // 00B7CDF8
        if (on)
        {
            var name = TextOf(in _name124);
            if (!name[..^1].SequenceEqual(text.Text.Text)) text.SetTextWidgetText(name, 0);
            ShowLarge(Large120);
            ShowSmall(!Large120);
        }
        else
        {
            text.SetTextWidgetText("\0"u8, 0);
            Person110!.Leave();
            Cockpit114?.SetHidden(true);
            ShowLarge(false);
            ShowSmall(false);
            Button(PersonId)?.SetTooltip(default);
            Button(PersonId)?.SetEnabled(false);
        }
        Named267 = on;
        text.ReleaseRef();
    }

    /// <summary>00564030(large) (RET 4; raw): the picture large or small, with two sounds.</summary>
    private void ShowPerson(bool large)
    {
        Large120 = large;
        if (large)
        {
            var sort = new EnbLocalInterfaceSort(this);
            Person110!.Show(null, Target118, null);
            Cockpit114?.SetHidden(false);
            ShowLarge(true);
            ShowSmall(false);
            sort.Close();
        }
        else
        {
            Person110!.Leave();
            Cockpit114?.SetHidden(true);
            ShowLarge(false);
            ShowSmall(true);
        }
        EnbRslSoundSystem.LoadAudioResource("TextClick01.wav"u8, 2); // 00B7CE24
        EnbRslSoundSystem.LoadAudioResource("vidscreen_1.wav"u8, 2); // 00B7CE10
    }

    /// <summary>00564150(on) (RET 4; raw): the frame of a large picture with the button that makes it smaller. A part that is not there: reported (00B7CE48, line 0x30E; 00B7CE38, 0x30F), and nothing changes.</summary>
    private void ShowLarge(bool on)
    {
        if (!ShowParts("FRAME_DETAIL", "RESIZE_MIN01", on, 0x00B7CE48, 0x00B7CE38, 0x30E)) return;
        Button(SmallerId)?.SetHidden(!on);
        Button(SmallerId)?.SetEnabled(on);
        Button(PersonId)?.SetEnabled(on);
        if (on) Button(PersonId)?.SetLocalizedTooltip("UI_CHAT_PANEL\0"u8, "AVATAR_THEM\0"u8);
    }

    /// <summary>00564400(on) (RET 4; raw): the frame of a small one with the button that makes it larger; then the picture itself takes no press.</summary>
    private void ShowSmall(bool on)
    {
        if (!ShowParts("FRAME_DETAIL_MI", "RESIZE_MAX01", on, 0x00B7CE88, 0x00B7CE74, 0x31E)) return;
        Button(LargerId)?.SetHidden(!on);
        Button(LargerId)?.SetEnabled(on);
        Button(PersonId)?.SetEnabled(!on);
        if (on) Button(PersonId)?.SetTooltip(default);
    }

    private bool ShowParts(string frame, string buttonFrame, bool on, uint noFrame, uint noButtonFrame, int line)
    {
        var first = Model84!.GetSubObjectByName(frame);
        var second = Model84.GetSubObjectByName(buttonFrame);
        bool there = first is not null && second is not null;
        if (there)
        {
            first!.SetHidden(!on);
            second!.SetHidden(!on);
        }
        else if (first is null) EnbRetailReport.ReportFailIfTriggered(noFrame, File, line);
        else EnbRetailReport.ReportFailIfTriggered(noButtonFrame, File, line + 1);
        second?.ReleaseRef();
        first?.ReleaseRef();
        return there;
    }

    /// <summary>0056BEF0 (raw): a word to the player's target, when it is a player; nothing in a station. (Without a main view retail asks the name of nobody, and ends.)</summary>
    private void TalkToTarget()
    {
        if (_sclient.IsInAvatarPresentation || _sclient.GetMainViewTarget() is not { } target || !target.IsActivePlayerType()) return;
        EnbHeapString name = default;
        name.Construct();
        target.GetPlainName(ref name);
        SelectPlayer(name.CStr());
        ((IEnbInterfaceClient)_sclient).OpenTell00744E70(true);
        name.Destruct();
    }

    /// <summary>0056BAA0(on, text) (RET 8): the button with which the player says yes to what the server asks (0074E710), and what it asks.</summary>
    public void Ask(bool on, ReadOnlySpan<byte> text)
    {
        if (Button(AcceptId) is not { } button) return;
        button.SetEnabled(on);
        button.SetHidden(!on);
        if (!text.IsEmpty) EnbAttachedTexts.Instance!.Get("message_TSI05B\0"u8, Model84).SetTextWidgetText(text, 0);
        IsAsking264 = on;
    }
}
