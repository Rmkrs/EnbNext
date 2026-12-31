using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The group (0xF4 bytes, vtable 00AF1C34, model TSI03A; ui_group.cpp 005934A0..00598720): each of the others with his gauges, his name and his buttons, the signs they send, the formation, and what one can do with the group. The
/// main view has one (+0x1D8, <see cref="EnbSClient.MakeMainViewWindows"/>), open with it; the station makes a second one of its own, without the buttons (+0xF1; 0069C8F0), and gives it the group with <see cref="Refill"/>(true). Who is
/// in the group is in the player's tree ("GroupInfo"): the window takes it when a packet has changed it (its state is 2 for the frame after), and is made up anew then and when the object of one of them comes or goes, so not in quiet
/// frames. Not called: 005954C0, 00596040, 00596090, 00596390, 00596560, 005966A0, 00596DB0, 005975D0, 00597820, 005978A0, 005979A0, 00597A60, 00597B00, 00597B70, which stand in line where they are used. Type: +0xF4.</summary>
public sealed unsafe class EnbGroupWindow : EnbMeshWindow, IEnbServerGroup
{
    /// <summary>00B7F758: ui_group.cpp.</summary>
    private const uint File = 0x00B7F758;
    private const uint NoClient = 0x00B76408, NoManager = 0x00B7D218;
    internal const int Most = 5;

    /// <summary>What <see cref="OnAction"/> gets: the nine buttons from 1, then one of a row of five for each kind, and the key "Formation".</summary>
    internal const int FormationId = 1, HelpId = 2, LeaveId = 3, FormUpId = 4, BreakAwayId = 5, DisbandId = 6, SlotBackId = 7, PipeId = 8, BlockId = 9,
        InfoId = 0xB, MenuId = 0x11, SignId = 0x17, HelpHimId = 0x1D, BootId = 0x23, AssistId = 0x29, KeyId = 0x2F;

    /// <summary>What the packet 0xBC asks for.</summary>
    private const int AskSlotBack = 4, AskBlock = 5, AskPipe = 6, AskFormUp = 7, AskBreakAway = 8, AskDisband = 9, AskHelp = 0xC;
    /// <summary>What the packet 0x2C does.</summary>
    private const int AcceptInvitation = 0xB, RefuseInvitation = 0xC, DisbandGroup = 0xD, LeaveGroup = 0xE, Boot = 0xF;

    private static ReadOnlySpan<byte> LayoutFile => "FA_TSI03A.INI\0"u8; // 00B7F814

    private readonly EnbSClient _sclient;
    /// <summary>+0xAC: the signs one can send, counted.</summary>
    internal EnbSymbolChatMenu? SignsAC { get; private set; }
    /// <summary>+0xB0, a vector of pointers in retail: the others of the group, in the order they came; never more than five.</summary>
    private readonly EnbGroupMember[] _membersB4 = new EnbGroupMember[Most];
    internal int Count { get; private set; }
    /// <summary>+0xC0: by their ids from 1.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsC0 = new EnbUiButtonGadget?[9];
    /// <summary>+0xE4: the part "formation_butto" behind the three small buttons, counted.</summary>
    private EnbRenderObjClass? _behindE4;
    /// <summary>+0xE8.</summary>
    internal EnbFormationPicture? PictureE8 { get; private set; }
    /// <summary>+0xEC: for how many seconds the button of the formation flashes.</summary>
    internal float CallsEC { get; private set; }
    /// <summary>+0xF0: the six buttons of the formation are there.</summary>
    internal bool OpenF0 { get; private set; }
    /// <summary>+0xF1: only who is in the group; no button works but the one to leave it. The view of the station sets it.</summary>
    public bool WithoutButtonsF1 { get; set; }

    internal EnbGroupMember Member(int row) => _membersB4[row];
    internal EnbUiButtonGadget Button(int id) => _buttonsC0[id - 1]!;

    /// <summary>00593BD0(client) (RET 4).</summary>
    public EnbGroupWindow(EnbSClient sclient) : base(new EnbBridgeInterfaceMesh("TSI03A", 1), sclient, 0xF4) // 00B7F824
    {
        _sclient = sclient;
        for (int i = 0; i < Most; i++) _membersB4[i] = new EnbGroupMember(this);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>00BFAE3C less 00BFAE40, times 00AEDC40.</summary>
    internal static float FrameSeconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
    }

    // 00B7F82C
    private EnbInterfaceTextElementRenderObj NameText(int row) => EnbAttachedTexts.Instance!.Get(row switch
    {
        0 => "NAME00_TSI03A\0"u8, 1 => "NAME01_TSI03A\0"u8, 2 => "NAME02_TSI03A\0"u8, 3 => "NAME03_TSI03A\0"u8, _ => "NAME04_TSI03A\0"u8,
    }, Mesh84.Model1C);

    /// <summary>vt+0 00593D40 -&gt; 00593D70.</summary>
    protected override void Destruct()
    {
        CloseMesh();
        for (int i = 0; i < _buttonsC0.Length; i++)
        {
            EnbGadget.Destroy(_buttonsC0[i]);
            _buttonsC0[i] = null;
        }
        SignsAC?.Release();
        SignsAC = null;
        for (int i = 0; i < Count; i++) _membersB4[i].Destruct();
        Count = 0;
        for (int i = 0; i < Most; i++) NameText(i).SetHidden(true);
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        PictureE8?.Clear();
        PictureE8 = null;
        _behindE4?.ReleaseRef();
        _behindE4 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 00594040 (raw): the menu of the signs, the picture of the formation on its bone, and the nine buttons, which are hidden until there is a group. Not as in retail: a part that is missing is reported, and has a button
    /// without an object, where retail reads through a null.</summary>
    public override void Load()
    {
        SignsAC = new EnbSymbolChatMenu(_sclient);
        SignsAC.Load();
        SignsAC.Fill();
        PictureE8 = new EnbFormationPicture(_sclient);
        for (int id = FormationId; id <= BlockId; id++)
        {
            EnbRenderObjClass? part;
            if (id == FormationId)
            {
                part = PictureE8.Model04;
                part?.AddRef();
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
                if (part is not null) Mesh84.Model1C!.AddSubObjectToBone(part, "formation_bone"); // 00B7F864
            }
            // 00B7F4D0
            else part = FindPart(Mesh84.Model1C!, id switch { HelpId => "target", LeaveId => "disband_icon", FormUpId => "form_up", BreakAwayId => "leave", DisbandId => "disband", SlotBackId => "formation01", PipeId => "formation02", _ => "formation03" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, in Layer88, 0x55, 3);
            _buttonsC0[id - 1] = button;
            // 00B7F4F4, in "UI_FORMATION" 00B7F854.
            button.SetLocalizedTooltip("UI_FORMATION\0"u8, id switch
            {
                FormationId => "FORMATION\0"u8, HelpId => "GROUP_HELP\0"u8, LeaveId => "GRP_LEAVE\0"u8, FormUpId => "FORM\0"u8, BreakAwayId => "LEAVE\0"u8, DisbandId => "BREAK\0"u8, SlotBackId => "SLOT\0"u8, PipeId => "PIPE\0"u8, _ => "BLOCK\0"u8,
            });
            Gadgets64.Add(button, id, View48, true, true);
            AddMeshGadget(button);
            // 00B7F518
            if (id is FormUpId or BreakAwayId or DisbandId)
                button.SetTextElement(EnbAttachedTexts.Instance!.Get(id switch { FormUpId => "FORM_UP_TSI03A\0"u8, BreakAwayId => "LEAVE_TSI03A\0"u8, _ => "DISBAND_TSI03A\0"u8 }, Mesh84.Model1C));
            Show(button, false);
            part?.ReleaseRef();
        }
        _behindE4 = FindPart(Mesh84.Model1C!, "formation_butto"); // 00B7F840
        _behindE4?.SetHidden(true);
    }

    private static EnbRenderObjClass? FindPart(EnbRenderObjClass model, string name)
    {
        var part = model.GetSubObjectByName(name);
        if (part is null) EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0);
        return part;
    }

    // vt+0x40 and vt+0x8C, in line everywhere.
    private static void Show(EnbUiButtonGadget button, bool on)
    {
        button.SetEnabled(on);
        button.SetHidden(!on);
    }

    /// <summary>vt+0x7C 00595480(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        base.SetView(view, open);
        SignsAC?.SetView(view, false);
    }

    /// <summary>vt+0x70 005985A0(keys) (RET 4); none: reported (line 0x763).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x763);
        else if (!WithoutButtonsF1) keys.AddKeys(Keys4C, "Formation"u8, KeyId); // 00B7FB30
    }

    /// <summary>vt+0x74 00598720(keys) (RET 4); none: line 0x76E.</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x76E);
        else if (!WithoutButtonsF1) keys.RemoveKeys(Keys4C, "Formation"u8);
    }

    /// <summary>vt+0x60 005944D0 (raw).</summary>
    public override void Step()
    {
        Refill(false);
        PictureE8!.Step();
        for (int i = 0; i < Count; i++)
        {
            if (_membersB4[i].IsThere1C == (_sclient.FindClientObjectByObjectId(_membersB4[i].Id14) is not null)) continue;
            Rebuild();
            break;
        }
        for (int i = 0; i < Count; i++) _membersB4[i].Step();
        if (SignsAC!.Open7C)
        {
            Span<byte> sign = stackalloc byte[0x20];
            bool context = false;
            if (SignsAC.TakeChosen(sign, ref context) != 0)
            {
                SendSign(sign, context);
                SignsAC.Close();
            }
        }
        TakeAnswers();
        if (CallsEC > 0f)
        {
            CallsEC -= FrameSeconds();
            if (CallsEC < 0f) EndCall();
            else Button(FormationId).StartFlash(false, null);
        }
        base.Step();
    }

    // In line: the button of the formation flashes no more.
    private void EndCall()
    {
        CallsEC = 0f;
        var button = Button(FormationId);
        button.Flags2C &= ~0x800u;
        button.StopFlash();
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8

    private EnbGroupMember? MemberOf(int id, int first) => (uint)(id - first) < (uint)Count ? _membersB4[id - first] : null;

    // Clicked with the menu of the signs open: that closes.
    private bool CloseSigns(bool click)
    {
        if (click) Click();
        SignsAC?.Close();
        return true;
    }

    /// <summary>vt+0x68 005946D0(id) (RET 4; raw). No client: asserted (00B7E5E4, line 0x2DF); no targeting: reported (00B7F900, line 0x2EF). The right button (0x50 of 00BE5F34) does nothing but on the frame of one of the group,
    /// where it opens the menu of the signs.</summary>
    public override bool OnAction(int id)
    {
        bool right = (EnbGadget.EventFlags & 0x50) != 0;
        switch (id)
        {
            case FormationId:
                if (right) return true;
                if (!WithoutButtonsF1) EndCall();
                UpdateFormation();
                OpenFormation(!OpenF0);
                Click();
                return true;
            case HelpId:
                if (!right) AskGroup(AskHelp, uint.MaxValue);
                return true;
            case LeaveId:
                if (right) return true;
                Question?.Ask("GROUP_LEAVE\0"u8, false, _sclient.IsGroupLeader() ? "Are you sure you want to disband this group?\0"u8 : "Are you sure you want to leave this group?\0"u8, 0x140, false, false); // 00B7F8AC, 00B7F8BC, 00B7F878
                return true;
            case FormUpId or BreakAwayId:
                if (right || _sclient.IsGroupLeader()) return true;
                OpenFormation(false);
                AskGroup(id == FormUpId ? AskFormUp : AskBreakAway, 0);
                return true;
            case DisbandId or SlotBackId or PipeId or BlockId:
                if (right || !_sclient.IsGroupLeader()) return true;
                OpenFormation(false);
                AskGroup(id switch { DisbandId => AskDisband, SlotBackId => AskSlotBack, PipeId => AskPipe, _ => AskBlock }, 0);
                return true;
            case >= InfoId and < InfoId + Most:
                if (MemberOf(id, InfoId) is { } shown)
                {
                    if (_sclient.Targeting12A4 is not { } targeting)
                    {
                        EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0x2EF);
                        return false;
                    }
                    targeting.SelectGroupMember((uint)(id - InfoId));
                    PictureE8!.Flash(shown.Place18);
                }
                return CloseSigns(true);
            case >= MenuId and < MenuId + Most:
                SignsAC!.Open();
                Click();
                return true;
            case >= SignId and < SignId + Most:
                if (MemberOf(id, SignId) is { } sender && EnbGadget.TextOf(sender.Sign28).SequenceEqual("G_TARGET"u8)) Client40!.SendTargetsTarget(sender.Id14); // 00B7F8F4
                return CloseSigns(true);
            case >= HelpHimId and < HelpHimId + Most:
                if (right) return CloseSigns(false);
                if (MemberOf(id, HelpHimId) is { } helped) Client40!.SendGroupRequest(helped.Id14, AskHelp);
                return CloseSigns(true);
            case >= BootId and < BootId + Most:
                if (right) return CloseSigns(false);
                if (MemberOf(id, BootId) is { } booted)
                {
                    if (booted.IsThere1C) Client40!.SendPlayerAction(Boot, booted.Id14, 0);
                    else Client40!.SendPlayerActionByName(Boot, booted.Name04.CStr(), 0);
                }
                return CloseSigns(true);
            case >= AssistId and < AssistId + Most:
                if (right) return CloseSigns(false);
                if (MemberOf(id, AssistId) is { } assisted)
                {
                    Client40!.SendTargetsTarget(assisted.Id14);
                    assisted.EndOffer();
                }
                return CloseSigns(true);
            case KeyId:
                if (right || !_sclient.IsInGroup() || _sclient.IsGroupLeader()) return true;
                var group = _sclient.FindGroup();
                if (group == null) return true;
                bool flies = group->Formation.Value != 0;
                if (!flies && !HasFormationName(group)) return true;
                OpenFormation(false);
                AskGroup(flies ? AskBreakAway : AskFormUp, 0);
                return true;
            default: return false;
        }
    }

    private void AskGroup(int what, uint target)
    {
        Client40!.SendGroupRequest(target, what);
        Click();
    }

    private static bool HasFormationName(EnbGroupInfoAuxData* group) => EnbGadget.TextOf(group->FormationName.Value).Length != 0;

    private EnbQuestionWindow? Question => View48?.Object34 as EnbQuestionWindow;

    /// <summary>00597650 (raw): what the player said to an invitation, and whether he leaves the group, or the leader ends it.</summary>
    private void TakeAnswers()
    {
        if (Question is not { Open7C: true } question) return;
        int answer = question.TakeAnswer("GROUP_INVITE\0"u8); // 00B7FB00
        if (answer != 0)
        {
            if (answer is 1 or 2) Client40!.SendPlayerAction(answer == 1 ? AcceptInvitation : RefuseInvitation, Client40.PlayerId112C, 0);
            question.Close();
        }
        answer = question.TakeAnswer("GROUP_LEAVE\0"u8);
        if (answer == 0) return;
        if (answer == 1)
        {
            Client40!.SendPlayerAction(_sclient.IsGroupLeader() ? DisbandGroup : LeaveGroup, Client40.PlayerId112C, 0);
            Click();
        }
        question.Close();
    }

    /// <summary>SendGroupCommandForAvatarOwner 00596E20(sign, about the target) (RET 8; raw): the group gets it as a line of the chat, "&lt;S&gt;1Name`G_TARGET", with what comes after the first blank of the "Owner" of the player's ship. No ship:
    /// reported (00B7FAD4, line 0x56C); no such name: 00B7FAC0, line 0x56F.</summary>
    internal void SendOwnSign(ReadOnlySpan<byte> sign, bool context) => SendSign(sign, context);

    private void SendSign(ReadOnlySpan<byte> sign, bool context)
    {
        if (WithoutButtonsF1) return;
        if (_sclient.GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAD4, File, 0x56C);
            return;
        }
        var owner = player.FindAuxDataText("Owner"u8); // 00B7FACC
        if (owner == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAC0, File, 0x56F);
            return;
        }
        var name = EnbGadget.TextOf(owner->Value);
        name = name[(name.IndexOf((byte)' ') + 1)..];
        Span<byte> line = stackalloc byte[0x80];
        var text = new EnbCrtSnprintf(line, "<S>%d%s`%s"u8); // 00B7FAB0
        text.Int(context ? 1 : 0);
        text.Str(name);
        text.Str(sign[..EnbStringClass.StrLen(sign)]);
        line[Math.Min(text.End(), line.Length - 1)] = 0;
        fixed (byte* start = line) Client40!.SendLine(start, 1, null);
    }

    private int FindRow(ReadOnlySpan<byte> name)
    {
        for (int i = 0; i < Count; i++)
            if (_membersB4[i].Name04.Span.SequenceEqual(name)) return i;
        return -1;
    }

    /// <summary>00596770(any) (RET 4; raw): who is in the group now, when the last packet has changed it, or with <paramref name="any"/> whenever the group's data are valid. Reported: no tree of the player (00B7FAA8, line 0x4F2). A sound tells
    /// whether they are more or less.</summary>
    public void Refill(bool any)
    {
        if (_sclient.LocalPlayer.Player == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAA8, File, 0x4F2);
            return;
        }
        var group = _sclient.FindGroup();
        if (group == null || !any && group->Object.Property.State <= 1) return;
        int before = Count, there = (int)(group->Members.End - group->Members.Begin);
        for (int row = 0; row < Count;)
        {
            var member = _membersB4[row];
            bool stays = false;
            for (int i = 0; i < there && !stays; i++) stays = member.Name04.Span.SequenceEqual(EnbGadget.TextOf(MemberData(group, i)->Name.Value));
            if (stays) row++;
            else Remove(row);
        }
        for (int i = 0; i < there; i++)
        {
            var data = MemberData(group, i);
            byte* name = data->Name.Value;
            if (name == null || *name == 0) break;
            if (data->Position.Value == 0 && data->Formation.Value != 0) _sclient.LooksForGroup13C0 = true;
            int row = FindRow(EnbGadget.TextOf(name));
            if (row >= 0) _membersB4[row].Id14 = (uint)data->GameID.Value;
            else Add(name, (uint)data->GameID.Value, data->Position.Value);
        }
        // 00B7FA9C, 00B7FA8C, 00B7FA78, 00B7FA64
        if (before != Count) EnbRslSoundSystem.LoadAudioResource(Count == Most ? "Group_Max"u8 : Count == 0 ? "Group_Empty"u8 : Count < before ? "Group_Decrease"u8 : "Group_Increase"u8, 2);
        Rebuild();
        if (Count > 0) UpdateFormation();
    }

    private static EnbGroupMemberAuxData* MemberData(EnbGroupInfoAuxData* group, int i) => (EnbGroupMemberAuxData*)group->Members.Begin[i];

    // 00596390 in line.
    private void Remove(int row)
    {
        var member = _membersB4[row];
        uint id = member.Id14;
        member.Destruct();
        Count--;
        for (int i = row; i < Count; i++) _membersB4[i] = _membersB4[i + 1];
        _membersB4[Count] = member;
        TellObject(id);
        if (Count == 0) HideAll();
    }

    /// <summary>00596130(name, object, place) (RET 0xC; raw): one more. More than five: reported (00B7F9F0, line 0x490). (One of the same name, line 0x48D, has been looked for by who calls it.)</summary>
    private void Add(byte* name, uint id, int place)
    {
        if (Count >= Most)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F9F0, File, 0x490);
            return;
        }
        if (Count == 0) ShowAll();
        _membersB4[Count].Construct(name, id, place);
        Count++;
        TellObject(id);
    }

    /// <summary>00597920(object, in the group) (RET 8): its data of the radar and the maps hear that the group has changed.</summary>
    private void TellObject(uint id)
    {
        if (_sclient.FindClientObjectByObjectId(id) is not { } obj) return;
        var e = new EnbClientGroupEvent();
        EnbSignalMap.Game.Emit(obj.Address, obj, ref e);
    }

    /// <summary>InitializeGroupPanelMemberWidgets 00595530 (raw), with the window covered: each of them anew, in his row, with his frame on the bone of that row. Whose object is not in the sector has empty gauges, which lie behind his frame,
    /// not before it. Not as in retail: their buttons are not put into the list of the model (005BB4F0) too, where the pointers of those that are gone stay for good; for this window nobody walks that list.</summary>
    private void Rebuild()
    {
        Cover();
        for (int i = 0; i < Most; i++) NameText(i).SetHidden(true);
        for (int i = 0, row = 0; i < Count; i++)
            if (MakeRow(_membersB4[i], row)) row++;
        EnbRslSoundSystem.LoadAudioResource("SR_ziprollover02.wav"u8, 2); // 00B7F910
        Uncover();
    }

    private EnbUiButtonGadget AddMemberButton(EnbRenderObjClass? part, int id, uint events)
    {
        var button = new EnbUiButtonGadget(part, in Layer88, events, 3);
        button.SetSort(-1);
        Gadgets64.Add(button, id, View48, true, true);
        return button;
    }

    private bool MakeRow(EnbGroupMember member, int row)
    {
        member.RemoveFrame();
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("tsi03a_frame") is not { } frame) return false; // 00B7F98C
        member.Frame34 = frame;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(frame, false);
        Mesh84.Model1C!.AddSubObjectToBone(frame, row switch { 0 => "group00", 1 => "group01", 2 => "group02", 3 => "group03", _ => "group04" }); // 00B7F980

        var part = FindPart(frame, "group"); // 00B7F978
        member.Info40 = AddMemberButton(part, InfoId + row, 5);
        member.Info40.SetLocalizedTooltip("UI_GROUP\0"u8, "INFO\0"u8); // 00B7F7F4, 00B7F970
        member.Menu44 = AddMemberButton(part, MenuId + row, 0x50);
        part?.ReleaseRef();
        member.Assist48 = AddPartButton(frame, "p_intarget01", AssistId + row, "ASSIST\0"u8); // 00B7F960, 00B7F958
        member.Help4C = AddPartButton(frame, "p_outtarget01", HelpHimId + row, "HELP\0"u8); // 00B7F948, 00B7F940
        bool leads = _sclient.IsGroupLeader();
        member.Boot50 = AddPartButton(frame, "p_boot01", BootId + row, leads ? "BOOT\0"u8 : default); // 00B7F934, 00B7F92C
        if (!leads) Show(member.Boot50, false);
        if (WithoutButtonsF1)
        {
            member.Info40.SetEnabled(false);
            member.Menu44.SetEnabled(false);
            member.Assist48.SetEnabled(false);
            member.Help4C.SetEnabled(false);
        }

        member.RemoveSign();
        member.RemoveGauges();
        frame.AddRef();
        member.Shown30?.ReleaseRef();
        member.Shown30 = frame;
        member.Gauges2C = new EnbShipHealthGauges(frame, in Layer88, this, -1);
        var obj = _sclient.FindClientObjectByObjectId(member.Id14);
        if (obj is not null) member.Gauges2C.SetTarget(obj);
        else member.Gauges2C.Reset();
        SortGauges(frame, obj is null);
        member.IsThere1C = obj is not null;
        if (member.Sign28 != null && member.SignLeft24 != 0f) PutSign(member, member.Sign28, member.SignLeft24, row);

        var text = NameText(row);
        var person = _sclient.TakeAvatar(member.Id14);
        if (person is not null)
        {
            // +0x1CC of the person, his first name.
            Span<byte> name = stackalloc byte[EnbClientAvatarData.NameSize + 1];
            name.Clear();
            person.AvatarData.Bytes.AsSpan(0xD4, EnbClientAvatarData.NameSize).CopyTo(name);
            text.SetTextWidgetText(name, 0);
        }
        else text.SetTextWidgetText(new ReadOnlySpan<byte>(member.Name04.CStr(), (int)member.Name04.Length + 1), 0);
        text.SetHidden(false);
        text.SetStaticSortLevel(GetMainSort(frame) - 1);
        person?.ReleaseRef();
        return true;
    }

    private EnbUiButtonGadget AddPartButton(EnbRenderObjClass frame, string name, int id, ReadOnlySpan<byte> tooltip)
    {
        var part = FindPart(frame, name);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
        var button = AddMemberButton(part, id, 0x55);
        if (!tooltip.IsEmpty) button.SetLocalizedTooltip("UI_FORMATION\0"u8, tooltip); // 00B7F854
        part?.ReleaseRef();
        return button;
    }

    private void PutSign(EnbGroupMember member, byte* sign, float seconds, int row)
    {
        member.ShowSign(sign, seconds, row);
        member.SignButton3C?.SetView(in Layer88);
    }

    /// <summary>00597200(frame) (RET 4, takes a reference; raw): the level of its part "main" 00B7FAF8; 0 without one.</summary>
    private static int GetMainSort(EnbRenderObjClass frame)
    {
        if (frame.GetSubObjectByName("main") is not { } part) return 0;
        int level = part.GetStaticSortLevel();
        part.ReleaseRef();
        return level;
    }

    /// <summary>00597310(frame, away) (RET 8; raw): the bars of the hull and the shield (00B7F4B8) two levels and one before the frame, or behind it.</summary>
    private static void SortGauges(EnbRenderObjClass frame, bool away)
    {
        int level = GetMainSort(frame);
        for (int i = 0; i < 4; i++)
        {
            if (frame.GetSubObjectByName(i switch { 0 => "hull_bar0", 1 => "shield_bar0", 2 => "hull_bar1", _ => "shield_bar1" }) is not { } bar) continue;
            int by = i < 2 ? 2 : 1;
            bar.SetStaticSortLevel(away ? level + by : level - by);
            bar.ReleaseRef();
        }
    }

    /// <summary>00597BF0 (raw): there is a group.</summary>
    private void ShowAll()
    {
        _behindE4?.SetHidden(false);
        UpdateFormation();
        for (int id = FormationId; id <= LeaveId; id++)
        {
            Button(id).SetEnabled(!WithoutButtonsF1 || id == LeaveId);
            Button(id).SetHidden(false);
        }
        Button(LeaveId).SetLocalizedTooltip("UI_FORMATION\0"u8, _sclient.IsGroupLeader() ? "GRP_DISBAND\0"u8 : "GRP_LEAVE\0"u8); // 00B7FB10, 00B7F5C0
        OpenFormation(false);
    }

    /// <summary>00597D10: there is none any more. No menu of the signs: reported (00B7FB20, line 0x6B2).</summary>
    private void HideAll()
    {
        if (SignsAC is not { } signs)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FB20, File, 0x6B2);
            return;
        }
        if (signs.Open7C) signs.Close();
        UpdateFormation();
        for (int id = FormationId; id <= LeaveId; id++) Show(Button(id), false);
        EndCall();
        _behindE4?.SetHidden(true);
        OpenFormation(false);
        _sclient.LooksForGroup13C0 = false;
    }

    /// <summary>00597E40(open) (RET 4; raw): the six buttons of the formation, and which of them can be pressed: the leader chooses one of three or ends it; another one joins it, when there is one, or leaves it.</summary>
    private void OpenFormation(bool open)
    {
        if (WithoutButtonsF1) open = false;
        OpenF0 = open;
        for (int id = FormUpId; id <= BlockId; id++) Show(Button(id), open);
        if (!open) return;
        var group = _sclient.FindGroup();
        bool flies = group != null && group->Formation.Value != 0;
        if (_sclient.IsGroupLeader())
        {
            Button(FormUpId).SetEnabled(false);
            Button(BreakAwayId).SetEnabled(false);
            if (!flies) Button(DisbandId).SetEnabled(false);
            return;
        }
        Button(DisbandId).SetEnabled(false);
        Button(SlotBackId).SetEnabled(false);
        Button(BlockId).SetEnabled(false);
        Button(PipeId).SetEnabled(false);
        if (!flies) Button(BreakAwayId).SetEnabled(false);
        if (flies || group == null || !HasFormationName(group)) Button(FormUpId).SetEnabled(false);
    }

    /// <summary>UpdateGroupMemberFormationPositions 00598370 (raw): the picture anew, on its bone and as the object of its button; and the place of each. The row of a member stands for his number in the tree here, as in retail, though they need
    /// not be the same.</summary>
    private void UpdateFormation()
    {
        if (WithoutButtonsF1) return;
        if (_buttonsC0[0] is { } button)
        {
            button.SetObject(null);
            Mesh84.Model1C!.RemoveSubObjectsFromBone("formation_bone");
            PictureE8!.Refresh();
            if (PictureE8.Model04 is { } picture) Mesh84.Model1C.AddSubObjectToBone(picture, "formation_bone");
            button.SetObject(PictureE8.Model04);
        }
        var group = _sclient.FindGroup();
        if (group == null) return;
        for (int i = 0; i < Count && i < group->Members.End - group->Members.Begin; i++) _membersB4[i].Place18 = MemberData(group, i)->Position.Value;
    }

    // ---- what the server sends ----

    /// <summary>005981B0.</summary>
    public void StopLooking()
    {
        if (WithoutButtonsF1) return;
        EndCall();
        OpenFormation(false);
    }

    /// <summary>00598200(1) (RET 4; raw; nobody calls it with 0): the button of the formation flashes for 15 seconds.</summary>
    public void StartLooking()
    {
        if (WithoutButtonsF1) return;
        var button = Button(FormationId);
        button.Flags2C |= 0x800;
        button.StartFlash(false, null);
        CallsEC = 15f;
        OpenFormation(false);
    }

    /// <summary>005982A0(object) (RET 4): one of the group wants help: his button flashes for 15 seconds.</summary>
    public void OfferPlayer(int avatarId)
    {
        if (WithoutButtonsF1) return;
        for (int i = 0; i < Count; i++)
        {
            if (_membersB4[i].Id14 != (uint)avatarId) continue;
            if (_membersB4[i].Assist48 is not { } button) return;
            button.Flags2C |= 0x800;
            button.StartFlash(false, null);
            _membersB4[i].Offers20 = 15f;
            return;
        }
    }

    /// <summary>00597080(sign, name, about his target) (RET 0xC; raw): the sign of the one of that name, for five seconds.</summary>
    public void ShowSign(byte* text, byte* name, int kind)
    {
        if (text == null || name == null || kind < 0) return;
        int row = FindRow(EnbGadget.TextOf(name));
        if (row < 0) return;
        CloseBase();
        _membersB4[row].AboutTarget1D = kind != 0;
        PutSign(_membersB4[row], text, 5f, row);
        OpenBase();
        EnbRslSoundSystem.LoadAudioResource("symbol_chat_1.wav"u8, 2); // 00B7FAE0
    }
}
