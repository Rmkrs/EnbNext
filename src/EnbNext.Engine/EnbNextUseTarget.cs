namespace EnbNext.Engine;

/// <summary>Not in the original client: one key for what the player would click on for his target. The button of a corpse, an asteroid, a planet, a station or a gate; and while the window of that corpse or asteroid is open, the first item in it.
/// One press does one thing, by the code of the click, so all that the click asks and says holds here too; where a click does nothing, so does the key. Nothing while the interface is hidden.
/// Of several clients that can mine the best with room in its hold does it, this one before the others. Whoever has the window of an asteroid open has it alone: when nothing that is left goes into his hold, a press closes that window, and the next one opens it
/// when the server has let go of it, if there is a next one. A refusal sends nobody else there.</summary>
/// <param name="others">What his other clients can mine, while their buttons and their window are shown (the Modern UI); null: they are not.</param>
internal sealed class EnbNextUseTarget(EnbSClient client, Func<IEnbOwnFarHarvests?> others, Action<string> sound)
{
    /// <summary>Between two that mine one asteroid (milliseconds): so long after the server has closed the one window the other is asked for, so long later once more when it has not come, and so long the change waits for the closing.</summary>
    internal const uint Pause = 200, Again = 1500, Longest = 5000;

    // The asteroid whose window was closed for the next one and since when; since when the server has let go of it; who was asked then, and when.
    private readonly record struct Change(uint Target, uint Since, uint? Closed = null, uint? Asked = null, EnbOwnFarPilot? By = null);

    private readonly EnbNextHoldRoom _hold = new();
    private Change? _change;

    private EnbCockpitWindow? Cockpit
        => EnbOwnInterface.IsHidden || client.IsLoading || !((IEnbInterfaceClient)client).IsMainViewShown ? null : client.MainView1354?.Interface1D0 as EnbCockpitWindow;

    public void Press()
    {
        if (_change is not null || Cockpit is not { ShownTarget: { } target } cockpit) return;
        uint id = target.ObjectId;
        var far = others();
        if (cockpit.CurrentHarvest114 == target && cockpit.HarvestCC is { Open7C: true } mined)
        {
            _hold.Look(client);
            int fits = FirstThatFits(mined), first = EnbNextLootAll.FirstOf(mined);
            if (fits < 0 && first >= 0 && Best(far, target, null) is not null)
            {
                cockpit.LeaveHarvest();
                _change = new(id, client.FrameTime);
            }
            else if (first >= 0) mined.TakeOut(fits >= 0 ? fits : first);
            return;
        }

        if (cockpit.CurrentHulkF8 == target && cockpit.HulkC8 is { Open7C: true } hulk)
        {
            if (EnbNextLootAll.FirstOf(hulk) is >= 0 and var slot) hulk.TakeOut(slot);
            return;
        }

        if (EnbOwnFinds.In(cockpit).Window is null && far?.Open is { } open && open.Target == id)
        {
            if (open.Items.Length == 0) return;
            int fits = Array.FindIndex(open.Items, static item => item.Fits);
            if (fits < 0 && (Best(far, target, open.Pilot) is not null || CanMine(cockpit) && HasRoom(target)))
            {
                far.Close(open);
                sound("TextClick01.wav");
                _change = new(id, client.FrameTime);
                return;
            }

            far.Take(open, open.Items[Math.Max(0, fits)].Slot);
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
            if (kind == EnbVerbs.Prospect && !HasRoom(target) && Best(far, target, null) is { } better) far!.Prospect(better, id);
            else verbs.OnAction((int)kind);
            return;
        }

        // As the frame of the target has them: the others' buttons only while he has none of his own.
        if (mines || far is null || target.ObjectType != 0x26) return;
        // All are full: the server says so.
        if ((Best(far, target, null) ?? Array.Find(far.At(id), static other => other.Verb == EnbVerbs.Prospect)) is { } one) far.Prospect(one, id);
    }

    /// <summary>Once a frame: the next one begins when the server has closed the window before it.</summary>
    public void Step()
    {
        if (_change is not { } change) return;
        uint now = client.FrameTime;
        if (Cockpit is not { ShownTarget: { } target } cockpit || target.ObjectId != change.Target || change.Asked is null && now - change.Since > Longest)
        {
            _change = null;
            return;
        }

        var far = others();
        bool isOpen = cockpit.HarvestCC is { Open7C: true } || far?.Open is { } open && open.Target == change.Target || far?.IsHeld(change.Target) == true;
        if (change.Asked is { } asked)
        {
            if (!isOpen && now - asked < Again) return;
            _change = null;
            if (isOpen) return;
            // It may have come a moment too early. Once more, and then it is as the server says.
            if (change.By is { } by) far?.ProspectAgain(by, change.Target);
            else if (CanMine(cockpit)) cockpit.ScannerD4!.Verbs19C!.OnAction((int)EnbVerbs.Prospect);
        }
        else if (isOpen) _change = change with { Closed = null };
        else if (change.Closed is not { } closed) _change = change with { Closed = now };
        else if (now - closed >= Pause)
        {
            var next = CanMine(cockpit) && HasRoom(target) ? null : Best(far, target, null);
            if (next is not null) far!.Prospect(next, change.Target);
            else if (CanMine(cockpit) && HasRoom(target)) cockpit.ScannerD4!.Verbs19C!.OnAction((int)EnbVerbs.Prospect);
            else
            {
                _change = null;
                return;
            }

            _change = change with { Asked = now, By = next };
        }
    }

    private bool HasRoom(EnbClientGameObject target)
    {
        _hold.Look(client);
        return _hold.HasRoomFor(client, target) != false;
    }

    private static bool CanMine(EnbCockpitWindow cockpit)
    {
        if (cockpit.ScannerD4?.Verbs19C is { } verbs) foreach (var button in verbs.Buttons) if (button.Verb64 == EnbVerbs.Prospect) return true;
        return false;
    }

    // They stand there best first.
    private static EnbOwnFarPilot? Best(IEnbOwnFarHarvests? far, EnbClientGameObject target, string? but)
    {
        if (far is null || target.ObjectType != 0x26) return null;
        foreach (var other in far.At(target.ObjectId)) if (other.Verb == EnbVerbs.Prospect && other.HasRoom != false && other.Name != but) return other;
        return null;
    }

    private int FirstThatFits(EnbCockpitItemsWindow window)
    {
        int first = -1;
        var items = window.Items;
        for (int i = 0; i < items.GetSlotCount(); i++)
        {
            int slot = items.GetKey(i), id = items.Items54.GetItemId(slot);
            if (id is not (-1 or -2) && (first < 0 || slot < first) && _hold.Takes(client, id, items.Items54.GetStackCount(slot))) first = slot;
        }

        return first;
    }
}
