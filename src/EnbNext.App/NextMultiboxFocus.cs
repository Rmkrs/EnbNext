using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>What focus mode asks of the window of this client; the host has it.</summary>
internal interface INextFocusWindow
{
    /// <summary>The monitor the window is on, without the bar of the system.</summary>
    EnbFocusModePlacement.Area WorkArea { get; }
    /// <summary>To that place, without a frame around it; the first time what the window was like before is kept. A thumbnail draws the whole interface small.</summary>
    void Place(EnbFocusModePlacement.Area area, bool isThumbnail);
    /// <summary>Back to what it was before.</summary>
    void Restore();
    void Raise();
}

/// <summary>What happens to a window that focus mode may keep from the game.</summary>
internal enum NextFocusEvent { Other, Activated, ButtonDown, ButtonUp, Moved, Wheel }

/// <summary>Focus mode of several clients (Next's own), without a window: one client fills the monitor above a band with a small picture of every other one; a click on one of these changes the two, and is never a click in the game. The layout goes with what
/// the clients say of themselves, and the newest counts. Every client works out its own place, so all come to the same.</summary>
internal sealed class NextMultiboxFocus(Guid instance, string name, INextFocusWindow window, int nameSize = NextMultiboxFocus.SmallestName, bool hidesInterface = false) : IEnbOwnFocus
{
    public const int SmallestName = IEnbOwnFocus.SmallestName, BiggestName = IEnbOwnFocus.BiggestName;
    /// <summary>So long after a change the rest of the click that brought it is kept from the game (milliseconds).</summary>
    public const long ClickTime = 400;

    private MultiboxFocusLayout? _layout;
    private EnbFocusModePlacement.Area? _place;
    private long _keepsUntil;
    private int _nameSize = Math.Clamp(nameSize, SmallestName, BiggestName);
    private bool _hidesInterface = hidesInterface;

    /// <summary>The pipe to the others; null: he plays with one, and the window goes back.</summary>
    public MultiboxPeer? Bus { get; set; }
    /// <summary>The time a layout is made at; the newest counts for all.</summary>
    public Func<long> Clock { get; set; } = static () => DateTime.UtcNow.Ticks;
    /// <summary>The player has chosen another size for the names: it is kept for the next time.</summary>
    public Action<int>? KeepNameSize { get; init; }
    public Action<bool>? KeepHidesInterface { get; init; }

    public bool IsOn => _layout is { On: true } && Bus != null;
    /// <summary>This client is one of the small pictures now.</summary>
    public bool IsThumbnail { get; private set; }
    public string Name => name;

    /// <summary>How big the names in the small pictures are: while it runs what the layout says, else this client's own option.</summary>
    public int NameSize => Math.Clamp(_layout is { On: true, NameSize: > 0 } layout ? layout.NameSize : _nameSize, SmallestName, BiggestName);

    /// <summary>One choice for all: it goes with every layout, also with one that is off, and each client remembers it.</summary>
    public bool HidesInterface => _hidesInterface;
    public bool IsHidden => IsThumbnail && HidesInterface;

    public void SetHidesInterface(bool on)
    {
        _hidesInterface = on;
        if (Bus != null) Tell((_layout ?? None) with { Revision = Clock(), HidesInterface = on });
        KeepHidesInterface?.Invoke(on);
    }

    public void SetNameSize(int size)
    {
        ShowNameSize(size);
        KeepSize();
    }

    public void ShowNameSize(int size)
    {
        _nameSize = Math.Clamp(size, SmallestName, BiggestName);
        if (IsOn) Tell(_layout! with { Revision = Clock(), NameSize = _nameSize });
    }

    public void KeepSize() => KeepNameSize?.Invoke(_nameSize);

    /// <summary>On: this client is the big one, on the monitor it is on. Off: for all.</summary>
    public void Set(bool on)
    {
        if (Bus == null) return;
        if (on)
        {
            var area = window.WorkArea;
            Tell(new(Clock(), true, instance, area.X, area.Y, area.Width, area.Height, NameSize, HidesInterface));
        }
        else Tell((_layout ?? None) with { Revision = Clock(), On = false });
    }

    private MultiboxFocusLayout None => new(0, false, instance, 0, 0, 0, 0, HidesInterface: _hidesInterface);

    private void Tell(MultiboxFocusLayout layout)
    {
        _layout = layout;
        Bus!.PublishFocus(layout);
        _ = Bus.AnnounceAsync(); // those that are not there any more are left out by it
    }

    private void SwapIn()
    {
        if (!IsOn) return;
        Tell(_layout! with { Revision = Clock(), Main = instance });
        Step();
    }

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        EnbFocusModePlacement.Area? place = null;
        if (Bus is { } bus)
        {
            var peers = bus.Peers;
            foreach (var peer in peers)
                if (peer.Focus is { } other && (_layout is null || other.Revision > _layout.Revision)) (_layout, _hidesInterface) = (other, other.HidesInterface);
            if (_layout is { On: true } layout) place = PlaceIn(layout, peers);
        }
        if (place == _place) return;
        _place = place;
        IsThumbnail = place != null && _layout!.Main != instance;
        if (place is { } area) window.Place(area, IsThumbnail);
        else window.Restore();
    }

    // The small ones stand in the order of their names, and of their numbers where two have one name. While the big one is not there, everybody is as he was.
    private EnbFocusModePlacement.Area? PlaceIn(MultiboxFocusLayout layout, MultiboxState[] peers)
    {
        var monitor = new EnbFocusModePlacement.Area(layout.X, layout.Y, layout.Width, layout.Height);
        bool isMain = layout.Main == instance, hasMain = isMain;
        int count = isMain ? 0 : 1, before = 0;
        foreach (var peer in peers)
        {
            if (peer.Instance == layout.Main)
            {
                hasMain = true;
                continue;
            }
            count++;
            int order = StringComparer.OrdinalIgnoreCase.Compare(peer.Name, name);
            if (order < 0 || order == 0 && peer.Instance.CompareTo(instance) < 0) before++;
        }
        return isMain ? EnbFocusModePlacement.Main(monitor, count) : hasMain ? EnbFocusModePlacement.Thumbnail(monitor, before, count) : null;
    }

    /// <summary>True: this is not for the game. A small picture takes nothing of the mouse; a click on it, or the window that comes to the front, makes it the big one.</summary>
    public bool Takes(NextFocusEvent e, long now)
    {
        // The click that brought the window to the front comes after the change.
        if (e is NextFocusEvent.ButtonDown or NextFocusEvent.ButtonUp && now < _keepsUntil) return true;
        if (!IsThumbnail) return false;
        switch (e)
        {
            case NextFocusEvent.Activated:
                SwapIn();
                _keepsUntil = now + ClickTime;
                return false;
            case NextFocusEvent.ButtonDown:
                SwapIn();
                window.Raise();
                return true;
            default: return e != NextFocusEvent.Other;
        }
    }
}
