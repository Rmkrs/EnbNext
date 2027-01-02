using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>What the Modern UI shows of the player's other clients: the window of the first of them that mines what this client looks at, what they know of it, and their buttons for it.</summary>
internal sealed partial class NextMultibox : IEnbOwnFarHarvests
{
    // What is shown, and what it was made of: the other client says nothing new as long as that is the same object.
    private (MultiboxHarvest Of, Guid Pilot, EnbOwnFarHarvest Shown)? _far;

    EnbOwnFarHarvest? IEnbOwnFarHarvests.Open
    {
        get
        {
            if (HarvestWindow is not { Harvest: { } harvest } peer)
            {
                _far = null;
                return null;
            }
            if (_far is { } last && ReferenceEquals(last.Of, harvest) && last.Pilot == peer.Instance && last.Shown.Pilot == peer.Name) return last.Shown;
            var items = new EnbOwnFarItem[harvest.Items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var item = harvest.Items[i];
                items[i] = new(item.Slot, item.TemplateId, item.Name, (int)item.Category, (int)item.Subcategory, (int)item.ItemType, item.Level, item.Icon, item.Count, item.Fits);
            }
            var shown = new EnbOwnFarHarvest(peer.Name, harvest.Open!.Value, items);
            _far = (harvest, peer.Instance, shown);
            return shown;
        }
    }

    private MultiboxHarvest?[] _of = [];
    private EnbOwnFarPilot[] _pilots = [];

    EnbOwnFarPilot[] IEnbOwnFarHarvests.At(uint target)
    {
        var there = HarvestsAt(target);
        bool same = there.Count == _pilots.Length;
        for (int i = 0; same && i < there.Count; i++) same = ReferenceEquals(_of[i], there[i].Harvest) && _pilots[i].Client == there[i].Instance && _pilots[i].Name == there[i].Name;
        if (same) return _pilots;
        (_of, _pilots) = (new MultiboxHarvest?[there.Count], new EnbOwnFarPilot[there.Count]);
        for (int i = 0; i < there.Count; i++)
        {
            var harvest = _of[i] = there[i].Harvest;
            _pilots[i] = new(there[i].Instance, there[i].Name, harvest!.Verb, harvest.TechLevel, harvest.Contents, harvest.HasRoom);
        }

        return _pilots;
    }

    void IEnbOwnFarHarvests.Prospect(EnbOwnFarPilot pilot, uint target) => AskToProspect(pilot.Client, target);
    void IEnbOwnFarHarvests.ProspectAgain(EnbOwnFarPilot pilot, uint target) => AskToProspectAgain(pilot.Client, target);

    bool IEnbOwnFarHarvests.IsHeld(uint target)
    {
        foreach (var peer in _own) if (Shares(peer) && peer.Harvest!.Holds == target) return true;
        return false;
    }

    // Only for what is shown now: the asteroid behind an older one may be another.
    void IEnbOwnFarHarvests.Take(EnbOwnFarHarvest harvest, int slot)
    {
        if (_far is { } far && ReferenceEquals(far.Shown, harvest)) AskToTake(far.Pilot, harvest.Target, slot);
    }

    void IEnbOwnFarHarvests.Close(EnbOwnFarHarvest harvest)
    {
        if (_far is { } far && ReferenceEquals(far.Shown, harvest)) AskToClose(far.Pilot, harvest.Target);
    }
}
