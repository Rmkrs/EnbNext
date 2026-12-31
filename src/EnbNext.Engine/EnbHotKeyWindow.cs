using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The keys of the flight that belong to no other window (the sclient's +0x1290, 0x84 bytes, vtable 00AF20D0; ui_hot_keys.cpp 0059C6F0..0059DE90): to follow the target, to fire all
/// weapons, and the choice of a target. A window without anything to see; the sclient makes it (00741180) and gives it to the view that is shown (00742530). Type: +0x84.</summary>
public sealed class EnbHotKeyWindow : EnbInterfaceWindow
{
    /// <summary>00B80268: ui_hot_keys.cpp.</summary>
    private const uint File = 0x00B80268;
    /// <summary>The numbers of the keys that are asked for below.</summary>
    private const int Autofollow = 0, FireAll = 1, NextOfKind = 2, PreviousOfKind = 3, Next = 4, Previous = 5, FirstOfGroup = 6, LastOfGroup = 10, NearPlayer = 0xB, NearAttacker = 0xC, NearEnemy = 0xD,
        NearFriendly = 0xE, NearNavigation = 0xF, NearObject = 0x10, Self = 0x11;
    private const int Count = 0x12;

    // The names in control_keys.ini, each at its number (00B80258 back to 00B800E4).
    private static ReadOnlySpan<byte> NameOf(int id) => id switch
    {
        Autofollow => "Autofollow"u8,
        FireAll => "Fire All Weapons"u8,
        NextOfKind => "Next Context Target"u8,
        PreviousOfKind => "Prev Context Target"u8,
        Next => "Next Target"u8,
        Previous => "Prev Target"u8,
        FirstOfGroup => "Target Group 1"u8,
        FirstOfGroup + 1 => "Target Group 2"u8,
        FirstOfGroup + 2 => "Target Group 3"u8,
        FirstOfGroup + 3 => "Target Group 4"u8,
        LastOfGroup => "Target Group 5"u8,
        NearPlayer => "Target Near Player"u8,
        NearAttacker => "Target Near Attacker"u8,
        NearEnemy => "Target Near Enemy"u8,
        NearFriendly => "Target Near Friendly"u8,
        NearNavigation => "Target Near Navigation"u8,
        NearObject => "Target Near Object"u8,
        _ => "Target Self"u8,
    };

    /// <summary>ConstructClientSubsystem1290 0059C6F0(client) (RET 4).</summary>
    public EnbHotKeyWindow(IEnbInterfaceClient? client) : base(client, 0x84) { }

    /// <summary>vt+0x70 TargetingController_RegisterConfiguredBindings 0059C790(keys) (RET 4).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        for (int id = 0; id < Count; id++) keys?.AddKeys(Keys4C, NameOf(id), id);
    }

    /// <summary>vt+0x74 0059D180(keys) (RET 4): the same names.</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        for (int id = 0; id < Count; id++) keys?.RemoveKeys(Keys4C, NameOf(id));
    }

    /// <summary>vt+0x68 TargetingController_HandleHotkeyCommand 0059DB10(id) (RET 4; raw): only while the main view is shown. No client, no sclient and no targeting are reported (lines 0x6A,
    /// 0x6C, 0x6F). What it asks for goes to the server without a sound.</summary>
    public override bool OnAction(int id)
    {
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7C16C, File, 0x6A);
            return false;
        }
        if (client.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x6C);
            return false;
        }
        if (sclient.Targeting12A4 is not { } targeting)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0x6F);
            return false;
        }
        if (!sclient.IsMainViewShown) return false;
        switch (id)
        {
            case Autofollow: client.SendMove(0xC); break;
            case FireAll: client.SendPlayerAction(9, client.PlayerId112C, 0); break;
            case NextOfKind: targeting.SelectNextOfKind(); break;
            case PreviousOfKind: targeting.SelectPreviousOfKind(); break;
            case Next: targeting.SelectNext(); break;
            case Previous: targeting.SelectPrevious(); break;
            case >= FirstOfGroup and <= LastOfGroup: targeting.SelectGroupMember((uint)(id - FirstOfGroup)); break;
            case NearPlayer: targeting.SelectNearestPlayer(); break;
            case NearAttacker: targeting.SelectNearest(EnbTargetKinds.Attacking); break;
            case NearEnemy: targeting.SelectNearest(EnbTargetKinds.Enemy); break;
            case NearFriendly: targeting.SelectNearest(EnbTargetKinds.FriendlyMob); break;
            case NearNavigation: targeting.SelectNearest(EnbTargetKinds.Navigation); break;
            case NearObject: targeting.SelectNearest(EnbTargetKinds.Object); break;
            case Self: targeting.SelectSelf(); break;
            default: return false;
        }
        return true;
    }
}
