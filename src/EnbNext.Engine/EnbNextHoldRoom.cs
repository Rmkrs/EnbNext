using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>Whether what is mined still goes into the hold of this client: into a free slot, or whole onto the stacks of its kind.</summary>
internal sealed unsafe class EnbNextHoldRoom
{
    private static readonly byte* s_resources = EnbInternedText.Intern("HarvestableResources"u8);
    private readonly List<(int Id, int Count)> _stacks = [];
    private bool _isKnown, _hasFree;

    /// <summary>The hold as it is now. Before the server has told of it everything goes in.</summary>
    public void Look(EnbSClient client)
    {
        _stacks.Clear();
        (_isKnown, _hasFree) = (false, false);
        if (client.GetShipObject() is not { } ship || ship.AuxDataTree == null) return;
        EnbInventoryPeek hold = default;
        hold.Construct(client, EnbInventoryData.NameOfHold, false);
        hold.Bind(ship.AuxDataTree);
        _isKnown = hold.Count44 > 0 && hold.List38->Property.State != 0;
        for (int slot = 0; _isKnown && slot < hold.Count44; slot++)
        {
            int id = hold.GetItemId(slot);
            if (id == -1) _hasFree = true;
            else if (id != -2) _stacks.Add((id, hold.GetStackCount(slot)));
        }

        hold.Destruct();
    }

    /// <summary>So many of that kind go in.</summary>
    public bool Takes(EnbSClient client, int id, int count)
    {
        if (!_isKnown || _hasFree) return true;
        int most = ((IEnbInterfaceClient)client).FindItem((uint)id)?.MaxStack50 ?? 1, room = 0;
        foreach (var (kind, there) in _stacks) if (kind == id) room += Math.Max(0, most - there);
        return room >= count;
    }

    /// <summary>After <see cref="Look"/>: something of that asteroid goes in; of one that was not scanned only a free slot takes something for sure. Null: nobody knows.</summary>
    public bool? HasRoomFor(EnbSClient client, EnbClientGameObject asteroid)
    {
        if (!_isKnown) return null;
        if (_hasFree) return true;
        EnbInventoryPeek there = default;
        there.Construct(client, s_resources, false);
        there.Bind(asteroid.AuxDataTree);
        bool some = false;
        for (int slot = 0; !some && slot < there.Count44; slot++)
            some = there.GetItemId(slot) is not (-1 or -2) and var id && there.GetStackCount(slot) is > 0 and var count && Takes(client, id, count);
        there.Destruct();
        return some;
    }
}
