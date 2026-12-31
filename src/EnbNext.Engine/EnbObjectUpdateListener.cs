namespace EnbNext.Engine;

/// <summary>What wants to know when a game object goes (retail: 0x10 bytes inside the effect, influence object or window: +4 / +8 the links, +0xC
/// whom to call, null while it listens to nothing). The object's list, +0x8C, is made by 006F5090 for the first listener and has two sentinels
/// (0073FA60, 0x1C bytes); here the list is the chain from <see cref="EnbClientGameObject.FirstListener"/>, so a link allocates
/// nothing.</summary>
public abstract class EnbObjectUpdateListener
{
    private EnbObjectUpdateListener? _previous, _next;
    // +0xC is set. It stays set when the object goes; only the next Listen clears it.
    private bool _listens;

    /// <summary>The object in whose list this is; null when in none.</summary>
    public EnbClientGameObject? Object { get; private set; }

    /// <summary>RebindObjectUpdateListener 0073FDB0: out of the list it is in, then to the front of the other object's (null: into none). The same
    /// object again moves it to the front.</summary>
    public void Listen(EnbClientGameObject? obj)
    {
        if (_listens)
        {
            Unlink();
            _listens = false;
        }
        if (obj is null) return;
        _listens = true;
        Unlink();
        Object = obj;
        _next = obj.FirstListener;
        if (_next is not null) _next._previous = this;
        obj.FirstListener = this;
    }

    // Inline everywhere: only a node with both links, that is one in a list.
    private void Unlink()
    {
        if (Object is not { } obj) return;
        if (_previous is not null) _previous._next = _next;
        else obj.FirstListener = _next;
        if (_next is not null) _next._previous = _previous;
        _previous = _next = null;
        Object = null;
    }

    /// <summary>vt+4 of whom +0xC names: the object goes. The listener is still in its list.</summary>
    protected abstract void ObjectRemoved(EnbClientGameObject obj);

    /// <summary>The destructor of the list 0073FB20 (through vt+0 0073FAF0): each listener from the front is called and then unlinked, if it still is in
    /// a list, which can be another object's by then. The next one is taken before the call. So a call that takes the next listener out ends the
    /// walk there, as that one has no next any more: the others are unlinked by the second loop and not told. What client.exe calls here does
    /// not do that: the effects (006E7690, 006E7ED0) mark themselves and the influence object forgets its object.</summary>
    internal static void TellRemoved(EnbClientGameObject obj)
    {
        for (var listener = obj.FirstListener; listener is not null;)
        {
            var next = listener._next;
            if (listener._listens) listener.ObjectRemoved(obj);
            listener.Unlink();
            listener = next;
        }
        while (obj.FirstListener is { } left) left.Unlink();
    }
}
