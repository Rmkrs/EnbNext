namespace EnbNext.Engine;

/// <summary>Not in the original client: "Loot all", one thing after the other out of a wreck or of what is mined, as if the first slot were pressed each time: the server moves the rest up, and the tractor beam is busy until the thing is in the hold. For the window
/// of the Modern UI and the original one: what is sent, the order and the limits are here alone. Whoever has the button calls <see cref="Step"/> once a frame.</summary>
public sealed unsafe class EnbNextLootAll
{
    /// <summary>How long the server may take to take a thing out, how long it may be on its way into the hold, and the pause before the next one, in milliseconds.</summary>
    internal const uint ForServer = 2000, ForBeam = 15000, Pause = 250;

    private enum Waits { Nothing, Server, Beam, Next }

    private EnbCockpitItemsWindow? _window;
    private uint _target, _since;
    private int _left, _hold;
    private Waits _waits;

    /// <summary>It is at work; the button can not be pressed meanwhile.</summary>
    public bool IsRunning => _waits != Waits.Nothing;

    /// <summary>The button. <paramref name="target"/>: the wreck or the asteroid the window is about.</summary>
    public void Begin(EnbCockpitItemsWindow window, uint target, uint now)
    {
        if (IsRunning || target == 0 || !window.Open7C || window.IsMoving) return;
        (_window, _target, _left) = (window, target, CountIn(window));
        if (_left > 0) Take(now);
    }

    public void Stop()
    {
        _waits = Waits.Nothing;
        _window = null;
    }

    /// <summary>Once a frame, with the window that is open now and what it is about.</summary>
    public void Step(EnbCockpitItemsWindow? window, uint target, uint now)
    {
        if (!IsRunning) return;
        if (window != _window || target != _target || window is not { Open7C: true })
        {
            Stop();
            return;
        }
        uint waited = unchecked(now - _since);
        if (_waits == Waits.Server)
        {
            int left = CountIn(window);
            if (left < _left)
            {
                _left = left;
                if (left == 0) Stop();
                else (_waits, _since) = (Waits.Beam, now);
            }
            else if (waited >= ForServer) Stop();
        }
        else if (_waits == Waits.Beam)
        {
            if (HashOfHold(window) != _hold) (_waits, _since) = (Waits.Next, now);
            else if (waited >= ForBeam) Stop();
        }
        else if (waited >= Pause)
        {
            _left = CountIn(window);
            if (_left == 0) Stop();
            else Take(now);
        }
    }

    private void Take(uint now)
    {
        var window = _window!;
        _hold = HashOfHold(window);
        // Something of the window is on its way yet, or the client cannot send.
        if (window.IsMoving || !window.TakeOut(FirstOf(window))) Stop();
        else (_waits, _since) = (Waits.Server, now);
    }

    private static int CountIn(EnbCockpitItemsWindow window)
    {
        int count = 0;
        var items = window.Items;
        for (int i = 0; i < items.GetSlotCount(); i++) if (items.Items54.GetItemId(items.GetKey(i)) is not (-1 or -2)) count++;
        return count;
    }

    /// <summary>The first slot with something in it; -1: there is nothing.</summary>
    internal static int FirstOf(EnbCockpitItemsWindow window)
    {
        int first = -1;
        var items = window.Items;
        for (int i = 0; i < items.GetSlotCount(); i++)
        {
            int slot = items.GetKey(i);
            if (items.Items54.GetItemId(slot) is not (-1 or -2) && (first < 0 || slot < first)) first = slot;
        }
        return first;
    }

    // What lies in the hold: each slot with its kind and how many.
    private static int HashOfHold(EnbCockpitItemsWindow window)
    {
        if (window.Client40?.GetSClient()?.GetObject1130() is not { } ship || ship.AuxDataTree == null) return 0;
        EnbInventoryPeek hold = default;
        hold.Construct(window.Client40, EnbInventoryData.NameOfHold, false);
        hold.Bind(ship.AuxDataTree);
        var hash = new HashCode();
        for (int i = 0; i < hold.Count44; i++)
        {
            int id = hold.GetItemId(i);
            if (id is -1 or -2) continue;
            hash.Add(i);
            hash.Add(id);
            hash.Add(hold.GetStackCount(i));
        }
        hold.Destruct();
        return hash.ToHashCode();
    }
}
