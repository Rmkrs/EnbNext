using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>To look for a group, and its rules (0xD4 bytes, vtable 00AF1EE0, model TSI24A; ui_groupopt.cpp 0059AD10..0059BC40): "Find / Leave" of the chat opens it (<see cref="EnbChatPanel.MakePage"/>), and it opens the list of those
/// who look for one (<see cref="EnbFoundPlayersWindow"/>). What stands in it is the player's "GroupInfo"; each switch only asks the server (packet 0x2E), whose answer changes that. Not called: 0059B910, 0059BBC0, 0059BC00.
/// Type: +0xD4.</summary>
public sealed unsafe class EnbGroupFinderWindow : EnbChatPanelBase
{
    /// <summary>00B7FF9C: ui_groupopt.cpp.</summary>
    private const uint File = 0x00B7FF9C;
    internal const int Exit = 1, Look = 2, Find = 3, Leave = 4, Disband = 5, InvitesId = 7, SplitId = 8, LootingId = 9, ReleaseId = 10, NobodyId = 11;
    /// <summary>What the packet 0x2C does.</summary>
    private const int DisbandGroup = 0xD, LeaveGroup = 0xE, FindPlayers = 0x10;

    private readonly EnbSClient _sclient;
    /// <summary>+0xA0: the player looks for a group.</summary>
    internal bool LooksA0 { get; private set; }
    /// <summary>+0xA4: the player's object when the list was looked at last.</summary>
    private uint _playerA4;
    /// <summary>+0xA8: who was found, counted.</summary>
    internal EnbFoundPlayersWindow? FoundA8 { get; private set; }
    /// <summary>+0xAC: by their ids from 1; +0xC0: the switches by their ids from 7. The last one has no name in the texts, never works and is hidden.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsAC = new EnbUiButtonGadget?[5];
    private readonly EnbCheckGadget?[] _checksC0 = new EnbCheckGadget?[5];

    internal EnbUiButtonGadget? Button(int id) => _buttonsAC[id - Exit];
    internal EnbCheckGadget? Check(int id) => _checksC0[id - InvitesId];

    /// <summary>ConstructGroupFinderWindow 0059AD10(client) (RET 4).</summary>
    public EnbGroupFinderWindow(EnbSClient sclient) : base(sclient, 0xD4)
    {
        _sclient = sclient;
        FoundA8 = new EnbFoundPlayersWindow(sclient);
    }

    /// <summary>vt+0 0059AEB0 -&gt; DestroyGroupFinderWindow 0059AEE0. Not as in retail: one that is still open closes before it lets go of the list, which retail then reads through a null.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            FoundA8?.Close();
            CloseBase();
        }
        FoundA8?.SetView(null, false);
        FoundA8?.Release();
        FoundA8 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 0059AFF0 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi24a\0"u8, "fa_tsi24a.ini\0"u8)) return; // 00B7FF84, 00B7FF8C
        FoundA8!.Load();
        FoundA8.SetView(View48, true);
        for (int id = Exit; id <= Disband; id++)
        {
            // 00B7FD34, 00B7FD4C
            var button = _buttonsAC[id - Exit] = AddButton(id switch { Exit => "exit", Look => "looking", Find => "find", Leave => "leave", _ => "disband" }, id,
                id switch { Exit => default, Look => "LOOKING_opt00\0"u8, Find => "FIND_opt00\0"u8, Leave => "LEAVE_opt00\0"u8, _ => "DISBAND_opt00\0"u8 });
            // 00B7FC34, 00B7FD64
            button?.SetLocalizedTooltip("UI_FIND_LEAVE\0"u8, id switch { Exit => "EXIT\0"u8, Look => "LOOK_FOR_GROUP\0"u8, Find => "AVAILABLE_RECRUITS\0"u8, Leave => "LEAVE_GROUP\0"u8, _ => "DISBAND_GROUP\0"u8 });
            if (id >= Leave) button?.SetEnabled(false);
        }
        for (int id = InvitesId; id <= NobodyId; id++)
        {
            // 00B7FD7C, 00B7FD94
            var check = _checksC0[id - InvitesId] = AddCheck(id switch { InvitesId => "invites_check", SplitId => "non combat_chec", LootingId => "question mark_c", ReleaseId => "auto split_chec", _ => "looting_check" }, id,
                id switch { InvitesId => "INVITES_opt00\0"u8, SplitId => "AUTO_SPLIT_opt00\0"u8, LootingId => "LOOTING_opt00\0"u8, ReleaseId => "AUTO_RELEASE_LOOTING_opt00\0"u8, _ => default });
            if (id > InvitesId) check?.SetEnabled(false);
        }
        AddBack(false, default);
    }

    /// <summary>vt+0x58 0059B150.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            ShowRole();
            OpenPanel();
            _playerA4 = 0;
            ReadSettings();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0059B1F0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        FoundA8!.Close();
        CloseBase();
    }

    /// <summary>vt+0x60 RefreshGroupPanelState 0059B220 (raw): when the last packet has changed the group; the list goes when the player has another object, so in another sector, and in the first frame.</summary>
    public override void Step()
    {
        var group = _sclient.FindGroup();
        if (group != null && group->Object.Property.State > 1)
        {
            ShowRole();
            ReadSettings();
        }
        if (_sclient.GetPlayerObject() is { } player && player.ObjectId != _playerA4)
        {
            FoundA8!.Close();
            _playerA4 = player.ObjectId;
        }
        if (FoundA8!.Open7C) return;
        SetText(Find, "Available Recruits\0"u8); // 00B7FDB8
        Button(Find)?.SetLocalizedTooltip("UI_FIND_LEAVE\0"u8, "AVAILABLE_RECRUITS\0"u8); // 00B7FF04
    }

    private void SetText(int id, ReadOnlySpan<byte> text) => Button(id)?.Text34?.SetTextWidgetText(text, 0);

    // 00B7FDAC
    private void ShowLooks() => SetText(Look, LooksA0 ? "Stop Looking\0"u8 : "Look for new Group\0"u8);

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78

    /// <summary>vt+0x68 HandleGroupFinderAction 0059B380(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                Click();
                Close();
                Value98 = 1;
                return true;
            case Look:
                Click();
                LooksA0 = !LooksA0;
                Client40!.SendOption(0, LooksA0);
                ShowLooks();
                Button(Look)?.SetLocalizedTooltip("UI_FIND_LEAVE\0"u8, LooksA0 ? "STOP_LOOKING\0"u8 : "LOOK_FOR_GROUP\0"u8); // 00B7FFE0, 00B7FF1C
                return true;
            case Find:
                Click();
                if (FoundA8!.Open7C)
                {
                    FoundA8.Close();
                    return true;
                }
                Client40!.SendPlayerAction(FindPlayers, Client40.PlayerId112C, 0);
                FoundA8.Open();
                SetText(Find, "Close List\0"u8); // 00B7FDBC
                Button(Find)?.SetLocalizedTooltip("UI_FIND_LEAVE\0"u8, "CLOSE_LIST\0"u8); // 00B7FFD0
                return true;
            case Leave or Disband:
                Click();
                Client40!.SendPlayerAction(id == Leave ? LeaveGroup : DisbandGroup, Client40.PlayerId112C, 0);
                return true;
            case >= InvitesId and <= ReleaseId:
                EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8
                bool on = Check(id)!.On64;
                Client40!.SendOption(id switch { InvitesId => 1, SplitId => 3, LootingId => 4, _ => 5 }, on);
                // One of these two at most.
                if (on && id is LootingId or ReleaseId) Check(id == LootingId ? ReleaseId : LootingId)!.SetOn(false);
                return true;
            default: return false;
        }
    }

    /// <summary>vt+0x7C 0059B8D0(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (View48 == view) return;
        SetViewBase(view, open);
        FoundA8?.SetView(view, false);
    }

    private static void Set(EnbGadget? gadget, bool on) => gadget?.SetEnabled(on);

    /// <summary>GroupPanelUpdateRoleControls 0059B990 (raw): who is in no group can look for one; the leader can end it and sets its rules, which the others only see. As in retail the button to end it stays on when the leader is none any
    /// more, but is still in the group.</summary>
    private void ShowRole()
    {
        bool grouped = _sclient.IsInGroup(), leads = grouped && _sclient.IsGroupLeader();
        Set(Button(Look), !grouped);
        if (!grouped)
        {
            Set(Button(Leave), false);
            Set(Button(Disband), false);
        }
        else Set(Button(leads ? Disband : Leave), true);
        Set(Check(SplitId), leads);
        Set(Check(LootingId), leads);
        Set(Check(ReleaseId), leads || !grouped);
        Check(SplitId)?.SetHidden(!grouped);
        Check(LootingId)?.SetHidden(!grouped);
        Check(ReleaseId)?.SetHidden(false);
        Set(Check(NobodyId), false);
        Check(NobodyId)?.SetHidden(true);
    }

    /// <summary>0059BC40 (raw). No tree of the player: reported (00B7FFF0, line 0x19E).</summary>
    private void ReadSettings()
    {
        if (_sclient.LocalPlayer.Player == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FFF0, File, 0x19E);
            return;
        }
        var group = _sclient.FindGroup();
        if (group == null) return;
        LooksA0 = group->LookingForGroup.Value != 0;
        ShowLooks();
        Check(InvitesId)?.SetOn(group->AllowGroupInvite.Value != 0);
        Check(SplitId)?.SetOn(group->ForceAutoSplit.Value != 0);
        Check(LootingId)?.SetOn(group->RestrictedLootingRights.Value != 0);
        Check(ReleaseId)?.SetOn(group->AutoReleaseLootingRestrictions.Value != 0);
    }
}
