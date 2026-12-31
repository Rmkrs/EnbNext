using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The target that the server names (main_view.cpp).</summary>
public unsafe partial class EnbMainView
{
    private const uint TargetFile = 0x00B762D0;

    /// <summary>RefreshSelectedTargetUi 00512400, first in vt+0x14, once a frame: "TargetGameID" of the player's object. An update of it ends the waiting for the server's answer (<see
    /// cref="EnbTargeting.IsPending10"/>), also when it is the same one; no targeting is asserted (00B765E4, line 0x594). Another one than the scanner shows goes to the chat (a player as who is spoken
    /// to), the radar and the scanner, there with "TargetThreat", "TargetThreatSound" and "TargetThreatLevel"; one of these that is not there is asserted (lines 0x5A4..0x5A6). An object that is not in
    /// the sector is none. Without the scanner nothing at all.</summary>
    internal void RefreshTarget()
    {
        if (Interface1D0 is not IEnbSClientCockpit { ScannerD4: { } scanner } || Client is not EnbSClient client || client.GetPlayerObject() is not { } player || player.AuxDataTree == null) return;
        var tree = player.AuxDataTree;
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.TargetGameID);
        var id = EnbAuxDataTrees.FindValidValue<int>(tree, &name);
        if (id == null) return;
        if (id->Property.State > 1)
        {
            if (client.Targeting12A4 is { } targeting) targeting.IsPending10 = false;
            else EnbRetailReport.ReportAssertionFailure(0x00B765E4, TargetFile, 0x594);
        }
        if ((scanner.Target88?.ObjectId ?? 0) == (uint)id->Value) return;
        name.Construct(EnbAuxDataNames.TargetThreat);
        var danger = FindText(tree, &name, 0x00B76588, 0x5A4);
        name.Construct(EnbAuxDataNames.TargetThreatSound);
        var sound = FindText(tree, &name, 0x00B76570, 0x5A5);
        name.Construct(EnbAuxDataNames.TargetThreatLevel);
        var level = EnbAuxDataTrees.FindValidValue<int>(tree, &name);
        if (level == null) EnbRetailReport.ReportAssertionFailure(0x00B7655C, TargetFile, 0x5A6);
        EnbHeapString dangerText = default, soundText = default;
        dangerText.Construct();
        soundText.Construct();
        if (danger != null) dangerText.Assign(danger->Value);
        if (sound != null) soundText.Assign(sound->Value);
        var target = client.FindClientObjectByObjectId((uint)id->Value);
        var chat = client.ChatPanel;
        if (target == null) chat?.SetTarget(0, false);
        else if (target != scanner.Target88 && chat != null)
        {
            if (target.ObjectType != 1) chat.SetTarget(0, false);
            else if (target.ObjectId != chat.Target118) chat.SetTarget(target.ObjectId, true);
        }
        (Radar80 as EnbRadarSystem)?.SetTarget(target);
        scanner.SetTarget(target, in dangerText, in soundText, target == null || level == null ? -1 : level->Value);
        soundText.Destruct();
        dangerText.Destruct();
    }

    private static EnbAuxDataString* FindText(EnbAuxDataObject* tree, EnbAuxDataName* name, uint text, int line)
    {
        var found = EnbAuxDataTrees.FindString(tree, name);
        if (found != null && found->Property.State != 0) return found;
        EnbRetailReport.ReportAssertionFailure(text, TargetFile, line);
        return null;
    }
}
