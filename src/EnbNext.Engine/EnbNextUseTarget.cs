namespace EnbNext.Engine;

/// <summary>Not in the original client: one key for what the player would click on for his target. The button of a corpse, an asteroid, a planet, a station or a gate; and while the window of that corpse or asteroid is open, the first item in it.
/// One press does one thing, by the code of the click, so all that the click asks and says holds here too; where a click does nothing, so does the key. Nothing while the interface is hidden.</summary> <param name="others">What his other clients can
/// mine, while their buttons and their window are shown (the Modern UI); null: they are not.</param>
internal sealed class EnbNextUseTarget(EnbSClient client, Func<IEnbOwnFarHarvests?> others, Action<string> sound)
{
    public void Press()
    {
        if (EnbOwnInterface.IsHidden || client.IsLoading || !((IEnbInterfaceClient)client).IsMainViewShown || client.MainView1354?.Interface1D0 is not EnbCockpitWindow { ShownTarget: { } target } cockpit) return;
        uint id = target.ObjectId;
        if ((cockpit.CurrentHarvest114 == target ? cockpit.HarvestCC : cockpit.CurrentHulkF8 == target ? cockpit.HulkC8 : null) is { Open7C: true } window)
        {
            if (EnbNextLootAll.FirstOf(window) is >= 0 and var slot) window.TakeOut(slot);
            return;
        }

        var far = others();
        if (EnbOwnFinds.In(cockpit).Window is null && far?.Open is { } open && open.Target == id)
        {
            if (open.Items.Length == 0) return;
            far.Take(open, open.Items[0].Slot);
            sound("fontclick.wav");
            return;
        }

        if (cockpit.ScannerD4?.Verbs19C is not { } verbs) return;
        bool mines = false;
        foreach (var button in verbs.Buttons)
        {
            uint kind = button.Verb64 & EnbVerbs.KindMask;
            mines |= kind == EnbVerbs.Prospect;
            if (kind is not (EnbVerbs.Loot or EnbVerbs.Prospect or EnbVerbs.Land or EnbVerbs.Dock or EnbVerbs.Gate) || button.Verb64 != kind) continue; // one that is dim does nothing
            verbs.OnAction((int)kind);
            return;
        }

        // As the frame of the target has them: the others' buttons only while he has none of his own.
        if (mines || far is null || target.ObjectType != 0x26) return;
        foreach (var other in far.At(id))
        {
            if (other.Verb != EnbVerbs.Prospect) continue;
            far.Prospect(other, id);
            return;
        }
    }
}
